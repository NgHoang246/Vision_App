using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Runtime;

namespace VisionApp.Devices
{
    /// <summary>Điểm vào cho UI: tạo camera theo cấu hình, quét camera MVS (biên dịch được cả khi không có MVS/VisionPro).</summary>
    public static class DeviceFactory
    {
#if HAS_MVS
        public const bool MvsBuilt = true;
#else
        public const bool MvsBuilt = false;
#endif

        /// <summary>Camera MVS cho cấu hình; null khi bản build không có MVS (thiếu VisionPro hoặc MvCameraControl.Net.dll).</summary>
        public static ICamera CreateMvs(CameraSettings cfg, Action<string, string> log)
        {
#if HAS_MVS
            return new MvsCamera(cfg) { Log = log ?? ((_, __) => { }) };
#else
            return null;
#endif
        }

        /// <summary>Danh sách camera MVS đang cắm: (serial, mô tả). Ném lỗi có thông báo dễ hiểu khi chưa cài MVS runtime.</summary>
        public static IReadOnlyList<(string Serial, string Text)> ScanMvs()
        {
#if HAS_MVS
            try { return MvsCamera.Enumerate().Select(d => (d.Serial, d.ToString())).ToList(); }
            catch (DllNotFoundException) { throw new InvalidOperationException("Chưa cài MVS runtime (Hikrobot MVS) trên máy này."); }
#else
            throw new InvalidOperationException("Bản build này không có hỗ trợ camera MVS (cần VisionPro + MvCameraControl.Net.dll).");
#endif
        }
    }
}
