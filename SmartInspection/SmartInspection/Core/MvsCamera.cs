using Cognex.VisionPro;
using MvCamCtrl.NET;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using static MvCamCtrl.NET.MyCamera;

namespace SmartInspection
{
    public interface IGrabber : IDisposable
    {
        string Name { get; }
        bool IsConnected { get; }
        bool IsLive { get; }
        event Action<ICogImage> LiveImage;
        bool Open();
        void Close();
        ICogImage Grab(double exposureUs, double gain);
        bool StartLive();
        void StopLive();
    }

    public class CameraDeviceInfo
    {
        public string Serial;
        public string Model;
        public string Interface;
        public string UserName;
        public override string ToString() { return $"{Interface}: {Model} ({Serial}) {UserName}".Trim(); }
    }

    // =========================================================================
    // Camera MVS (Hikrobot) -> ảnh VisionPro. Dựa trên MvsCognex của SmartDelta,
    // kết nối theo Serial và chụp đồng bộ bằng Software Trigger.
    // =========================================================================
    public class MvsCamera : IGrabber
    {
        [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory", SetLastError = false)]
        private static extern void CopyMemory(IntPtr dest, IntPtr src, uint count);

        private readonly CameraConfig cfg;
        private readonly MyCamera cam = new MyCamera();
        private cbOutputExdelegate imageCallback;
        private readonly object grabLock = new object();
        private readonly AutoResetEvent frameEvent = new AutoResetEvent(false);
        private volatile bool waitingFrame;
        private ICogImage lastFrame;
        private IntPtr convertBuffer = IntPtr.Zero;
        private uint convertBufferSize;
        private double currentExposure = double.NaN;
        private double currentGain = double.NaN;

        public string Name => cfg.Name;
        public bool IsConnected { get; private set; }
        public bool IsLive { get; private set; }
        public event Action<ICogImage> LiveImage;

        public MvsCamera(CameraConfig config) { cfg = config; }

        public static List<CameraDeviceInfo> Enumerate()
        {
            var list = new List<CameraDeviceInfo>();
            MV_CC_DEVICE_INFO_LIST devList = new MV_CC_DEVICE_INFO_LIST();
            if (MyCamera.MV_CC_EnumDevices_NET(MV_GIGE_DEVICE | MV_USB_DEVICE, ref devList) != MV_OK) return list;
            for (int i = 0; i < devList.nDeviceNum; i++)
            {
                var info = (MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devList.pDeviceInfo[i], typeof(MV_CC_DEVICE_INFO));
                list.Add(Describe(info));
            }
            return list;
        }

        private static CameraDeviceInfo Describe(MV_CC_DEVICE_INFO info)
        {
            if (info.nTLayerType == MV_GIGE_DEVICE)
            {
                var g = (MV_GIGE_DEVICE_INFO)MyCamera.ByteToStruct(info.SpecialInfo.stGigEInfo, typeof(MV_GIGE_DEVICE_INFO));
                return new CameraDeviceInfo { Interface = "GigE", Serial = g.chSerialNumber.Trim('\0'), Model = g.chModelName.Trim('\0'), UserName = g.chUserDefinedName.Trim('\0') };
            }
            if (info.nTLayerType == MV_USB_DEVICE)
            {
                var u = (MV_USB3_DEVICE_INFO)MyCamera.ByteToStruct(info.SpecialInfo.stUsb3VInfo, typeof(MV_USB3_DEVICE_INFO));
                return new CameraDeviceInfo { Interface = "USB", Serial = u.chSerialNumber.Trim('\0'), Model = u.chModelName.Trim('\0'), UserName = u.chUserDefinedName.Trim('\0') };
            }
            return new CameraDeviceInfo { Interface = "?", Serial = "", Model = "Unknown" };
        }

        public bool Open()
        {
            lock (grabLock)
            {
                if (IsConnected) return true;
                MV_CC_DEVICE_INFO_LIST devList = new MV_CC_DEVICE_INFO_LIST();
                int nRet = MyCamera.MV_CC_EnumDevices_NET(MV_GIGE_DEVICE | MV_USB_DEVICE, ref devList);
                if (nRet != MV_OK || devList.nDeviceNum == 0)
                {
                    AppLog.Error(L.F("{0}: không tìm thấy camera nào.", "{0}: no camera found.", Name));
                    return false;
                }

                int index = -1;
                for (int i = 0; i < devList.nDeviceNum; i++)
                {
                    var info = (MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devList.pDeviceInfo[i], typeof(MV_CC_DEVICE_INFO));
                    if (string.IsNullOrWhiteSpace(cfg.SerialNumber) || Describe(info).Serial == cfg.SerialNumber.Trim())
                    {
                        index = i;
                        break;
                    }
                }
                if (index < 0)
                {
                    AppLog.Error(L.F("{0}: không tìm thấy camera serial {1}.", "{0}: camera serial {1} not found.", Name, cfg.SerialNumber));
                    return false;
                }

                var devInfo = (MV_CC_DEVICE_INFO)Marshal.PtrToStructure(devList.pDeviceInfo[index], typeof(MV_CC_DEVICE_INFO));
                nRet = cam.MV_CC_CreateDevice_NET(ref devInfo);
                if (nRet != MV_OK) { AppLog.Error(L.F("{0}: CreateDevice lỗi 0x{1:X8}", "{0}: CreateDevice error 0x{1:X8}", Name, nRet)); return false; }
                nRet = cam.MV_CC_OpenDevice_NET();
                if (nRet != MV_OK)
                {
                    cam.MV_CC_DestroyDevice_NET();
                    AppLog.Error(L.F("{0}: OpenDevice lỗi 0x{1:X8} (camera đang bị phần mềm khác mở?)", "{0}: OpenDevice error 0x{1:X8} (camera opened by another program?)", Name, nRet));
                    return false;
                }

                if (devInfo.nTLayerType == MV_GIGE_DEVICE)
                {
                    int packet = cam.MV_CC_GetOptimalPacketSize_NET();
                    cam.MV_CC_SetIntValue_NET("GevSCPSPacketSize", packet > 0 ? (uint)packet : 1500);
                }

                // Camera có thể đang lưu AcquisitionMode = SingleFrame (chỉ thu 1 ảnh rồi dừng)
                // -> các lần trigger sau không có ảnh. Luôn ép về Continuous.
                int acq = cam.MV_CC_SetEnumValue_NET("AcquisitionMode", (uint)MV_CAM_ACQUISITION_MODE.MV_ACQ_MODE_CONTINUOUS);
                if (acq != MV_OK) acq = cam.MV_CC_SetEnumValueByString_NET("AcquisitionMode", "Continuous");
                if (acq != MV_OK) AppLog.Error(L.F("{0}: không cài được AcquisitionMode=Continuous (0x{1:X8})", "{0}: cannot set AcquisitionMode=Continuous (0x{1:X8})", Name, acq));

                SetTriggerSoftware(true);
                SetExposure(cfg.ExposureUs);
                SetGain(cfg.Gain);
                foreach (int line in cfg.GetLightLines()) SetOutputState(line, false);

                imageCallback = new cbOutputExdelegate(ImageCallBack);
                cam.MV_CC_RegisterImageCallBackEx_NET(imageCallback, IntPtr.Zero);
                nRet = cam.MV_CC_StartGrabbing_NET();
                if (nRet != MV_OK)
                {
                    AppLog.Error(L.F("{0}: StartGrabbing lỗi 0x{1:X8}", "{0}: StartGrabbing error 0x{1:X8}", Name, nRet));
                    cam.MV_CC_CloseDevice_NET();
                    cam.MV_CC_DestroyDevice_NET();
                    return false;
                }
                IsConnected = true;
                AppLog.Info(L.F("{0}: đã kết nối camera {1}", "{0}: camera connected {1}", Name, Describe(devInfo)));
                return true;
            }
        }

        public void Close()
        {
            lock (grabLock)
            {
                if (!IsConnected) return;
                IsConnected = false;
                IsLive = false;
                cam.MV_CC_StopGrabbing_NET();
                cam.MV_CC_CloseDevice_NET();
                cam.MV_CC_DestroyDevice_NET();
                if (convertBuffer != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(convertBuffer);
                    convertBuffer = IntPtr.Zero;
                    convertBufferSize = 0;
                }
            }
        }

        public void Dispose() { Close(); }

        public ICogImage Grab(double exposureUs, double gain)
        {
            lock (grabLock)
            {
                if (!IsConnected && !Open()) throw new InvalidOperationException(L.F("{0}: camera chưa kết nối.", "{0}: camera not connected.", Name));
                if (IsLive) StopLiveInternal();

                SetExposure(exposureUs > 0 ? exposureUs : cfg.ExposureUs);
                SetGain(gain >= 0 ? gain : cfg.Gain);

                int[] lights = cfg.GetLightLines();
                foreach (int line in lights) SetOutputState(line, true);
                if (lights.Length > 0 && cfg.LightDelayMs > 0) Thread.Sleep(cfg.LightDelayMs);

                try
                {
                    lastFrame = null;
                    frameEvent.Reset();
                    waitingFrame = true;
                    int nRet = cam.MV_CC_SetCommandValue_NET("TriggerSoftware");
                    if (nRet != MV_OK) throw new InvalidOperationException(L.F("{0}: TriggerSoftware lỗi 0x{1:X8}", "{0}: TriggerSoftware error 0x{1:X8}", Name, nRet));
                    if (!frameEvent.WaitOne(Math.Max(100, cfg.GrabTimeoutMs)))
                        throw new TimeoutException(L.F("{0}: hết thời gian chờ ảnh ({1} ms).", "{0}: image timeout ({1} ms).", Name, cfg.GrabTimeoutMs));
                    if (lastFrame == null) throw new InvalidOperationException(L.F("{0}: không chuyển đổi được ảnh.", "{0}: image conversion failed.", Name));
                    return lastFrame;
                }
                finally
                {
                    waitingFrame = false;
                    foreach (int line in lights) SetOutputState(line, false);
                }
            }
        }

        public bool StartLive()
        {
            lock (grabLock)
            {
                if (!IsConnected && !Open()) return false;
                foreach (int line in cfg.GetLightLines()) SetOutputState(line, true);
                IsLive = SetTriggerSoftware(false);
                return IsLive;
            }
        }

        public void StopLive()
        {
            lock (grabLock) StopLiveInternal();
        }

        private void StopLiveInternal()
        {
            if (!IsLive) return;
            IsLive = false;
            SetTriggerSoftware(true);
            foreach (int line in cfg.GetLightLines()) SetOutputState(line, false);
        }

        // ------------------------------------------------------------------
        // Tham số camera (thử nhiều tên node để hỗ trợ cả Hikrobot và Basler)
        // ------------------------------------------------------------------
        private bool SetTriggerSoftware(bool triggerOn)
        {
            cam.MV_CC_SetEnumValueByString_NET("TriggerSelector", "FrameStart");
            int r = cam.MV_CC_SetEnumValue_NET("TriggerMode", (uint)(triggerOn ? MV_CAM_TRIGGER_MODE.MV_TRIGGER_MODE_ON : MV_CAM_TRIGGER_MODE.MV_TRIGGER_MODE_OFF));
            if (r != MV_OK) r = cam.MV_CC_SetEnumValueByString_NET("TriggerMode", triggerOn ? "On" : "Off");
            if (r == MV_OK && triggerOn)
            {
                int s = cam.MV_CC_SetEnumValue_NET("TriggerSource", (uint)MV_CAM_TRIGGER_SOURCE.MV_TRIGGER_SOURCE_SOFTWARE);
                if (s != MV_OK) s = cam.MV_CC_SetEnumValueByString_NET("TriggerSource", "Software");
                r = s;
            }
            if (r != MV_OK) AppLog.Error(L.F("{0}: cài TriggerMode lỗi 0x{1:X8}", "{0}: set TriggerMode error 0x{1:X8}", Name, r));
            return r == MV_OK;
        }

        private void SetExposure(double us)
        {
            if (us <= 0 || us == currentExposure) return;
            cam.MV_CC_SetEnumValueByString_NET("ExposureAuto", "Off");
            int r = cam.MV_CC_SetFloatValue_NET("ExposureTime", (float)us);
            if (r != MV_OK) r = cam.MV_CC_SetFloatValue_NET("ExposureTimeAbs", (float)us);
            if (r != MV_OK) r = cam.MV_CC_SetIntValue_NET("ExposureTimeRaw", (uint)us);
            if (r == MV_OK) currentExposure = us;
            else AppLog.Error(L.F("{0}: cài Exposure lỗi 0x{1:X8}", "{0}: set Exposure error 0x{1:X8}", Name, r));
        }

        private void SetGain(double gain)
        {
            if (gain < 0 || gain == currentGain) return;
            cam.MV_CC_SetEnumValueByString_NET("GainAuto", "Off");
            int r = cam.MV_CC_SetFloatValue_NET("Gain", (float)gain);
            if (r != MV_OK) r = cam.MV_CC_SetIntValue_NET("GainRaw", (uint)gain);
            if (r != MV_OK) r = cam.MV_CC_SetFloatValue_NET("GainAbs", (float)gain);
            if (r == MV_OK) currentGain = gain;
            else AppLog.Error(L.F("{0}: cài Gain lỗi 0x{1:X8}", "{0}: set Gain error 0x{1:X8}", Name, r));
        }

        private void SetOutputState(int lineIndex, bool isOn)
        {
            cam.MV_CC_SetEnumValue_NET("LineSelector", (uint)lineIndex);
            cam.MV_CC_SetEnumValue_NET("LineSource", 5);
            cam.MV_CC_SetBoolValue_NET("StrobeEnable", false);
            cam.MV_CC_SetBoolValue_NET("LineInverter", isOn);
        }

        // ------------------------------------------------------------------
        // Callback ảnh -> ICogImage
        // ------------------------------------------------------------------
        private void ImageCallBack(IntPtr pData, ref MV_FRAME_OUT_INFO_EX frameInfo, IntPtr pUser)
        {
            bool forGrab = waitingFrame;
            if (!forGrab && !IsLive) return;
            ICogImage image = null;
            try
            {
                image = Convert(pData, ref frameInfo);
            }
            catch (Exception ex)
            {
                AppLog.Error(L.F("{0}: lỗi chuyển ảnh: {1}", "{0}: image conversion error: {1}", Name, ex.Message));
            }

            if (forGrab)
            {
                lastFrame = image;
                waitingFrame = false;
                frameEvent.Set();
            }
            else if (image != null)
            {
                var handler = LiveImage;
                if (handler != null) handler(image);
            }
        }

        private void EnsureBuffer(uint size)
        {
            if (convertBuffer != IntPtr.Zero && convertBufferSize >= size) return;
            if (convertBuffer != IntPtr.Zero) Marshal.FreeHGlobal(convertBuffer);
            convertBuffer = Marshal.AllocHGlobal((int)size);
            convertBufferSize = size;
        }

        private bool ConvertPixels(IntPtr src, ref MV_FRAME_OUT_INFO_EX info, MvGvspPixelType dst, uint dstSize)
        {
            EnsureBuffer(dstSize);
            var p = new MV_PIXEL_CONVERT_PARAM
            {
                nWidth = info.nWidth,
                nHeight = info.nHeight,
                pSrcData = src,
                nSrcDataLen = info.nFrameLen,
                enSrcPixelType = info.enPixelType,
                enDstPixelType = dst,
                pDstBuffer = convertBuffer,
                nDstBufferSize = convertBufferSize
            };
            return cam.MV_CC_ConvertPixelType_NET(ref p) == MV_OK;
        }

        private static bool IsMono(MvGvspPixelType t)
        {
            return t == MvGvspPixelType.PixelType_Gvsp_Mono8 || t == MvGvspPixelType.PixelType_Gvsp_Mono10 ||
                   t == MvGvspPixelType.PixelType_Gvsp_Mono10_Packed || t == MvGvspPixelType.PixelType_Gvsp_Mono12 ||
                   t == MvGvspPixelType.PixelType_Gvsp_Mono12_Packed || t == MvGvspPixelType.PixelType_Gvsp_Mono16;
        }

        private ICogImage Convert(IntPtr pData, ref MV_FRAME_OUT_INFO_EX info)
        {
            int width = info.nWidth, height = info.nHeight;

            if (info.enPixelType == MvGvspPixelType.PixelType_Gvsp_Mono8)
                return ToGrey(pData, width, height);

            if (IsMono(info.enPixelType) || cfg.ForceMono8)
            {
                if (!ConvertPixels(pData, ref info, MvGvspPixelType.PixelType_Gvsp_Mono8, (uint)(width * height))) return null;
                return ToGrey(convertBuffer, width, height);
            }

            uint size = (uint)(width * height * 3);
            if (!ConvertPixels(pData, ref info, MvGvspPixelType.PixelType_Gvsp_BGR8_Packed, size)) return null;
            using (var bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb))
            {
                BitmapData bd = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bmp.PixelFormat);
                int stride = width * 3;
                if (bd.Stride == stride) CopyMemory(bd.Scan0, convertBuffer, size);
                else
                    for (int y = 0; y < height; y++)
                        CopyMemory(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), new IntPtr(convertBuffer.ToInt64() + (long)y * stride), (uint)stride);
                bmp.UnlockBits(bd);
                return new CogImage24PlanarColor(bmp);
            }
        }

        private static ICogImage ToGrey(IntPtr src, int width, int height)
        {
            var img = new CogImage8Grey(width, height);
            ICogImage8PixelMemory mem = img.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, width, height);
            try
            {
                if (mem.Stride == width) CopyMemory(mem.Scan0, src, (uint)(width * height));
                else
                    for (int y = 0; y < height; y++)
                        CopyMemory(new IntPtr(mem.Scan0.ToInt64() + (long)y * mem.Stride), new IntPtr(src.ToInt64() + (long)y * width), (uint)width);
            }
            finally { mem.Dispose(); }
            return img;
        }
    }

    // =========================================================================
    // Camera mô phỏng: lấy lần lượt ảnh trong thư mục (chạy thử không cần camera)
    // =========================================================================
    public class SimulationCamera : IGrabber
    {
        private readonly CameraConfig cfg;
        private int index;
        public string Name => cfg.Name;
        public bool IsConnected { get; private set; }
        public bool IsLive => false;
        public event Action<ICogImage> LiveImage { add { } remove { } }

        public SimulationCamera(CameraConfig config) { cfg = config; }

        public bool Open()
        {
            IsConnected = Directory.Exists(cfg.SimulationFolder);
            if (!IsConnected) AppLog.Error(L.F("{0}: thư mục mô phỏng không tồn tại: {1}", "{0}: simulation folder does not exist: {1}", Name, cfg.SimulationFolder));
            return IsConnected;
        }

        public void Close() { IsConnected = false; }
        public void Dispose() { }
        public bool StartLive() { return false; }
        public void StopLive() { }

        public ICogImage Grab(double exposureUs, double gain)
        {
            if (!Directory.Exists(cfg.SimulationFolder))
                throw new DirectoryNotFoundException(L.F("{0}: thư mục mô phỏng không tồn tại.", "{0}: simulation folder does not exist.", Name));
            string[] files = ImageUtil.ListImages(cfg.SimulationFolder);
            if (files.Length == 0) throw new FileNotFoundException(L.F("{0}: thư mục mô phỏng không có ảnh.", "{0}: simulation folder has no images.", Name));
            string file = files[index % files.Length];
            index++;
            return ImageUtil.LoadImage(file);
        }
    }
}
