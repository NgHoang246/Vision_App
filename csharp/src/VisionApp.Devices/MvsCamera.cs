#if HAS_MVS
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using Cognex.VisionPro;
using MvCamCtrl.NET;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;
using static MvCamCtrl.NET.MyCamera;

namespace VisionApp.Devices
{
    /// <summary>
    /// Camera Hikrobot MVS → ảnh VisionPro. Port từ MvsCamera của SmartInspection: nối theo Serial, chụp đồng bộ bằng
    /// Software Trigger, đèn qua line output. Thêm so với bản gốc: trigger lại khi hết thời gian chờ ảnh (GrabRetries),
    /// tự mở lại camera sau 2 lần hết thời gian liên tiếp, Live gọi callback, trạng thái hiển thị trên màn Run.
    /// Cần MVS runtime (MvCameraControl.dll gốc) trên máy chạy.
    /// </summary>
    public sealed class MvsCamera : ICamera, ICameraIo
    {
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", SetLastError = false)]
        private static extern void CopyMemory(IntPtr dest, IntPtr src, uint count);

        private readonly CameraSettings _cfg;
        private readonly MyCamera _cam = new MyCamera();
        private readonly object _lock = new object();
        private readonly AutoResetEvent _frameEvent = new AutoResetEvent(false);
        private cbOutputExdelegate _callback; // giữ tham chiếu để GC không thu callback
        private volatile bool _waiting;
        private ICogImage _lastFrame;
        private IntPtr _buffer = IntPtr.Zero;
        private uint _bufferSize;
        private double _exposure = double.NaN, _gain = double.NaN;
        private Action<FrameInput> _onLive;
        private int _frameIndex, _timeouts;
        private string _status = "Chưa mở";

        public MvsCamera(CameraSettings cfg) { _cfg = cfg; }

        public string Name => _cfg.CameraId;
        public bool IsConnected { get; private set; }
        public bool IsLive { get; private set; }
        public string StatusText => _status;
        public Action<string, string> Log { get; set; } = (_, __) => { };

        public sealed class DeviceInfo
        {
            public string Serial, Model, Interface, UserName;
            public override string ToString() => $"{Interface}: {Model} ({Serial}) {UserName}".Trim();
        }

        /// <summary>Quét camera MVS (GigE + USB). Ném DllNotFoundException khi chưa cài MVS runtime.</summary>
        public static List<DeviceInfo> Enumerate()
        {
            var list = new List<DeviceInfo>();
            var devs = new MV_CC_DEVICE_INFO_LIST();
            if (MV_CC_EnumDevices_NET(MV_GIGE_DEVICE | MV_USB_DEVICE, ref devs) != MV_OK) return list;
            for (var i = 0; i < devs.nDeviceNum; i++)
                list.Add(Describe((MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devs.pDeviceInfo[i], typeof(MV_CC_DEVICE_INFO))));
            return list;
        }

        private static DeviceInfo Describe(MV_CC_DEVICE_INFO info)
        {
            if (info.nTLayerType == MV_GIGE_DEVICE)
            {
                var g = (MV_GIGE_DEVICE_INFO)ByteToStruct(info.SpecialInfo.stGigEInfo, typeof(MV_GIGE_DEVICE_INFO));
                return new DeviceInfo { Interface = "GigE", Serial = g.chSerialNumber.Trim('\0'), Model = g.chModelName.Trim('\0'), UserName = g.chUserDefinedName.Trim('\0') };
            }
            if (info.nTLayerType == MV_USB_DEVICE)
            {
                var u = (MV_USB3_DEVICE_INFO)ByteToStruct(info.SpecialInfo.stUsb3VInfo, typeof(MV_USB3_DEVICE_INFO));
                return new DeviceInfo { Interface = "USB", Serial = u.chSerialNumber.Trim('\0'), Model = u.chModelName.Trim('\0'), UserName = u.chUserDefinedName.Trim('\0') };
            }
            return new DeviceInfo { Interface = "?", Serial = "", Model = "Unknown" };
        }

        public bool Open()
        {
            lock (_lock)
            {
                if (IsConnected) return true;
                try { return OpenCore(); }
                catch (DllNotFoundException) { return Fail("Chưa cài MVS runtime (thiếu MvCameraControl.dll)"); }
                catch (BadImageFormatException) { return Fail("MVS runtime sai kiến trúc (cần x64)"); }
            }
        }

        private bool Fail(string msg) { _status = "Lỗi: " + msg; Log("err", $"{Name}: {msg}"); return false; }

        private bool OpenCore()
        {
            var devs = new MV_CC_DEVICE_INFO_LIST();
            var ret = MV_CC_EnumDevices_NET(MV_GIGE_DEVICE | MV_USB_DEVICE, ref devs);
            if (ret != MV_OK || devs.nDeviceNum == 0) return Fail("không tìm thấy camera MVS nào");

            var index = -1;
            for (var i = 0; i < devs.nDeviceNum; i++)
            {
                var info = (MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devs.pDeviceInfo[i], typeof(MV_CC_DEVICE_INFO));
                if (string.IsNullOrWhiteSpace(_cfg.Serial) || Describe(info).Serial == _cfg.Serial.Trim()) { index = i; break; }
            }
            if (index < 0) return Fail($"không tìm thấy camera serial {_cfg.Serial}");

            var dev = (MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devs.pDeviceInfo[index], typeof(MV_CC_DEVICE_INFO));
            ret = _cam.MV_CC_CreateDevice_NET(ref dev);
            if (ret != MV_OK) return Fail($"CreateDevice lỗi 0x{ret:X8}");
            ret = _cam.MV_CC_OpenDevice_NET();
            if (ret != MV_OK) { _cam.MV_CC_DestroyDevice_NET(); return Fail($"OpenDevice lỗi 0x{ret:X8} (camera đang bị phần mềm khác mở?)"); }

            if (dev.nTLayerType == MV_GIGE_DEVICE)
            {
                var packet = _cam.MV_CC_GetOptimalPacketSize_NET();
                _cam.MV_CC_SetIntValue_NET("GevSCPSPacketSize", packet > 0 ? (uint)packet : 1500);
            }
            // Camera có thể đang lưu AcquisitionMode = SingleFrame → các lần trigger sau không ra ảnh. Luôn ép Continuous.
            var acq = _cam.MV_CC_SetEnumValue_NET("AcquisitionMode", (uint)MV_CAM_ACQUISITION_MODE.MV_ACQ_MODE_CONTINUOUS);
            if (acq != MV_OK) acq = _cam.MV_CC_SetEnumValueByString_NET("AcquisitionMode", "Continuous");
            if (acq != MV_OK) Log("warn", $"{Name}: không đặt được AcquisitionMode=Continuous (0x{acq:X8})");

            _exposure = _gain = double.NaN;
            SetTrigger(true);
            SetExposure(_cfg.ExposureUs);
            SetGain(_cfg.Gain);
            foreach (var line in _cfg.GetLightLines()) SetOutput(line, false);

            _callback = OnImage;
            _cam.MV_CC_RegisterImageCallBackEx_NET(_callback, IntPtr.Zero);
            ret = _cam.MV_CC_StartGrabbing_NET();
            if (ret != MV_OK)
            {
                _cam.MV_CC_CloseDevice_NET(); _cam.MV_CC_DestroyDevice_NET();
                return Fail($"StartGrabbing lỗi 0x{ret:X8}");
            }
            IsConnected = true;
            _timeouts = 0;
            var d = Describe(dev);
            _status = $"MVS {d.Model} · {d.Serial}";
            Log("info", $"{Name}: đã kết nối {d}");
            return true;
        }

        public void Close()
        {
            lock (_lock) CloseCore();
        }

        private void CloseCore()
        {
            if (!IsConnected) return;
            IsConnected = false; IsLive = false; _onLive = null;
            try { _cam.MV_CC_StopGrabbing_NET(); _cam.MV_CC_CloseDevice_NET(); _cam.MV_CC_DestroyDevice_NET(); } catch { }
            if (_buffer != IntPtr.Zero) { Marshal.FreeHGlobal(_buffer); _buffer = IntPtr.Zero; _bufferSize = 0; }
            _status = "Đã đóng";
        }

        public void Dispose() => Close();

        public FrameInput Grab()
        {
            lock (_lock)
            {
                if (!IsConnected && !Open()) throw new InvalidOperationException($"{Name}: {_status}");
                if (IsLive) StopLiveCore();
                SetExposure(_cfg.ExposureUs);
                SetGain(_cfg.Gain);
                var lights = _cfg.GetLightLines();
                foreach (var line in lights) SetOutput(line, true);
                if (lights.Length > 0 && _cfg.LightDelayMs > 0) Thread.Sleep(_cfg.LightDelayMs);
                try
                {
                    for (var attempt = 0; ; attempt++)
                    {
                        _lastFrame = null;
                        _frameEvent.Reset();
                        _waiting = true;
                        var ret = _cam.MV_CC_SetCommandValue_NET("TriggerSoftware");
                        if (ret != MV_OK) throw new InvalidOperationException($"{Name}: TriggerSoftware lỗi 0x{ret:X8}");
                        if (_frameEvent.WaitOne(Math.Max(100, _cfg.GrabTimeoutMs)))
                        {
                            _timeouts = 0;
                            if (_lastFrame == null) throw new InvalidOperationException($"{Name}: không chuyển đổi được ảnh");
                            var img = _lastFrame;
                            return new FrameInput(Interlocked.Increment(ref _frameIndex), img, img.Width, img.Height);
                        }
                        _waiting = false;
                        if (attempt < Math.Max(0, _cfg.GrabRetries)) { Log("warn", $"{Name}: hết thời gian chờ ảnh, trigger lại ({attempt + 1})"); continue; }
                        // Hết thời gian liên tiếp → thường do camera treo trạng thái trigger: mở lại ở lần chụp sau
                        if (++_timeouts >= 2) { Log("warn", $"{Name}: hết thời gian chờ ảnh {_timeouts} lần liên tiếp → mở lại camera"); CloseCore(); }
                        throw new TimeoutException($"{Name}: hết thời gian chờ ảnh ({_cfg.GrabTimeoutMs} ms)");
                    }
                }
                finally
                {
                    _waiting = false;
                    if (IsConnected) foreach (var line in lights) SetOutput(line, false);
                }
            }
        }

        public bool StartLive(Action<FrameInput> onFrame)
        {
            lock (_lock)
            {
                if (!IsConnected && !Open()) return false;
                foreach (var line in _cfg.GetLightLines()) SetOutput(line, true);
                _onLive = onFrame;
                IsLive = SetTrigger(false);
                return IsLive;
            }
        }

        public void StopLive() { lock (_lock) StopLiveCore(); }

        private void StopLiveCore()
        {
            if (!IsLive) return;
            IsLive = false; _onLive = null;
            SetTrigger(true);
            foreach (var line in _cfg.GetLightLines()) SetOutput(line, false);
        }

        // ---------- tham số (thử nhiều tên node: Hikrobot / Basler) ----------

        private bool SetTrigger(bool on)
        {
            _cam.MV_CC_SetEnumValueByString_NET("TriggerSelector", "FrameStart");
            var r = _cam.MV_CC_SetEnumValue_NET("TriggerMode", (uint)(on ? MV_CAM_TRIGGER_MODE.MV_TRIGGER_MODE_ON : MV_CAM_TRIGGER_MODE.MV_TRIGGER_MODE_OFF));
            if (r != MV_OK) r = _cam.MV_CC_SetEnumValueByString_NET("TriggerMode", on ? "On" : "Off");
            if (r == MV_OK && on)
            {
                var s = _cam.MV_CC_SetEnumValue_NET("TriggerSource", (uint)MV_CAM_TRIGGER_SOURCE.MV_TRIGGER_SOURCE_SOFTWARE);
                if (s != MV_OK) s = _cam.MV_CC_SetEnumValueByString_NET("TriggerSource", "Software");
                r = s;
            }
            if (r != MV_OK) Log("err", $"{Name}: đặt TriggerMode lỗi 0x{r:X8}");
            return r == MV_OK;
        }

        private void SetExposure(double us)
        {
            if (us <= 0 || us == _exposure) return;
            _cam.MV_CC_SetEnumValueByString_NET("ExposureAuto", "Off");
            var r = _cam.MV_CC_SetFloatValue_NET("ExposureTime", (float)us);
            if (r != MV_OK) r = _cam.MV_CC_SetFloatValue_NET("ExposureTimeAbs", (float)us);
            if (r != MV_OK) r = _cam.MV_CC_SetIntValue_NET("ExposureTimeRaw", (uint)us);
            if (r == MV_OK) _exposure = us; else Log("err", $"{Name}: đặt Exposure lỗi 0x{r:X8}");
        }

        private void SetGain(double gain)
        {
            if (gain < 0 || gain == _gain) return;
            _cam.MV_CC_SetEnumValueByString_NET("GainAuto", "Off");
            var r = _cam.MV_CC_SetFloatValue_NET("Gain", (float)gain);
            if (r != MV_OK) r = _cam.MV_CC_SetIntValue_NET("GainRaw", (uint)gain);
            if (r != MV_OK) r = _cam.MV_CC_SetFloatValue_NET("GainAbs", (float)gain);
            if (r == MV_OK) _gain = gain; else Log("err", $"{Name}: đặt Gain lỗi 0x{r:X8}");
        }

        /// <summary>Bật / tắt line output (module "IO camera"). Ném lỗi khi camera chưa mở.</summary>
        void ICameraIo.SetOutput(int line, bool on)
        {
            lock (_lock)
            {
                if (!IsConnected || _cam == null) throw new InvalidOperationException($"{Name}: camera chưa mở");
                SetOutput(line, on);
            }
        }

        private void SetOutput(int line, bool on)
        {
            _cam.MV_CC_SetEnumValue_NET("LineSelector", (uint)line);
            _cam.MV_CC_SetEnumValue_NET("LineSource", 5);
            _cam.MV_CC_SetBoolValue_NET("StrobeEnable", false);
            _cam.MV_CC_SetBoolValue_NET("LineInverter", on);
        }

        // ---------- callback ảnh → ICogImage ----------

        private void OnImage(IntPtr data, ref MV_FRAME_OUT_INFO_EX info, IntPtr user)
        {
            var forGrab = _waiting;
            var live = _onLive;
            if (!forGrab && live == null) return;
            ICogImage img = null;
            try { img = Convert(data, ref info); }
            catch (Exception ex) { Log("err", $"{Name}: lỗi chuyển ảnh: {ex.Message}"); }
            if (forGrab)
            {
                _lastFrame = img;
                _waiting = false;
                _frameEvent.Set();
            }
            else if (img != null)
            {
                try { live(new FrameInput(Interlocked.Increment(ref _frameIndex), img, img.Width, img.Height)); } catch { }
            }
        }

        private void EnsureBuffer(uint size)
        {
            if (_buffer != IntPtr.Zero && _bufferSize >= size) return;
            if (_buffer != IntPtr.Zero) Marshal.FreeHGlobal(_buffer);
            _buffer = Marshal.AllocHGlobal((int)size);
            _bufferSize = size;
        }

        private bool ConvertPixels(IntPtr src, ref MV_FRAME_OUT_INFO_EX info, MvGvspPixelType dst, uint size)
        {
            EnsureBuffer(size);
            var p = new MV_PIXEL_CONVERT_PARAM
            {
                nWidth = info.nWidth, nHeight = info.nHeight, pSrcData = src, nSrcDataLen = info.nFrameLen,
                enSrcPixelType = info.enPixelType, enDstPixelType = dst, pDstBuffer = _buffer, nDstBufferSize = _bufferSize,
            };
            return _cam.MV_CC_ConvertPixelType_NET(ref p) == MV_OK;
        }

        private static bool IsMono(MvGvspPixelType t) =>
            t == MvGvspPixelType.PixelType_Gvsp_Mono8 || t == MvGvspPixelType.PixelType_Gvsp_Mono10 ||
            t == MvGvspPixelType.PixelType_Gvsp_Mono10_Packed || t == MvGvspPixelType.PixelType_Gvsp_Mono12 ||
            t == MvGvspPixelType.PixelType_Gvsp_Mono12_Packed || t == MvGvspPixelType.PixelType_Gvsp_Mono16;

        private ICogImage Convert(IntPtr data, ref MV_FRAME_OUT_INFO_EX info)
        {
            int w = info.nWidth, h = info.nHeight;
            if (info.enPixelType == MvGvspPixelType.PixelType_Gvsp_Mono8) return ToGrey(data, w, h);
            if (IsMono(info.enPixelType) || _cfg.ForceMono8)
                return ConvertPixels(data, ref info, MvGvspPixelType.PixelType_Gvsp_Mono8, (uint)(w * h)) ? ToGrey(_buffer, w, h) : null;

            var size = (uint)(w * h * 3);
            if (!ConvertPixels(data, ref info, MvGvspPixelType.PixelType_Gvsp_BGR8_Packed, size)) return null;
            using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
                var stride = w * 3;
                if (bd.Stride == stride) CopyMemory(bd.Scan0, _buffer, size);
                else
                    for (var y = 0; y < h; y++)
                        CopyMemory(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), new IntPtr(_buffer.ToInt64() + (long)y * stride), (uint)stride);
                bmp.UnlockBits(bd);
                return new CogImage24PlanarColor(bmp);
            }
        }

        private static ICogImage ToGrey(IntPtr src, int w, int h)
        {
            var img = new CogImage8Grey(w, h);
            var mem = img.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, w, h);
            try
            {
                if (mem.Stride == w) CopyMemory(mem.Scan0, src, (uint)(w * h));
                else
                    for (var y = 0; y < h; y++)
                        CopyMemory(new IntPtr(mem.Scan0.ToInt64() + (long)y * mem.Stride), new IntPtr(src.ToInt64() + (long)y * w), (uint)w);
            }
            finally { mem.Dispose(); }
            return img;
        }
    }
}
#endif
