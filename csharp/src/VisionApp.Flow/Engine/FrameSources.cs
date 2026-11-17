using System;
using VisionApp.Flow.Nodes.Simulated;

namespace VisionApp.Flow.Engine
{
    /// <summary>Nguồn ảnh thử cho flow editor: thư mục ảnh giả lập, thư mục ảnh thật, golden set…</summary>
    public interface IFrameSource
    {
        string Name { get; }
        int Count { get; }
        /// <param name="index">1..Count</param>
        FrameInput Get(int index);
    }

    /// <summary>Ảnh giả lập có nhãn sẵn (chi tiết lỗi thật = NG; bụi không phải lỗi) — dùng như golden set khi so sánh.</summary>
    public sealed class SimulatedFrameSource : Versioning.ILabeledFrameSource
    {
        public string Name => "Ảnh giả lập";
        public int Count => SimulatedImages.Count;
        public FrameInput Get(int index) => SimulatedImages.Frame(index);
        public string Label(int index) => SimulatedImages.Part(index).IsDefective ? "NG" : "OK";
    }

    /// <summary>Điểm nối để module VisionPro chuyển ICogImage → Bitmap cho control hiển thị (thư viện này không tham chiếu VisionPro).</summary>
    public static class FrameImaging
    {
        public static Func<object, System.Drawing.Bitmap> ToBitmap { get; set; }
        /// <summary>
        /// Ảnh xám 8 bit → (rộng, cao, điểm ảnh theo hàng) không qua Bitmap (ToBitmap của VisionPro trả ảnh 24 bit, gấp 3 bộ nhớ);
        /// null nếu không phải ảnh xám 8 bit.
        /// </summary>
        public static Func<object, Tuple<int, int, byte[]>> ToGray8 { get; set; }
        /// <summary>Đọc 1 file ảnh thành FrameInput (null nếu bản build không có VisionPro) — dùng cho node "Ảnh từ file".</summary>
        public static Func<string, FrameInput> LoadFile { get; set; }
        /// <summary>
        /// Chụp một ảnh từ camera theo mã (CAM1…CAM4) — node "Nguồn ảnh" chọn camera. App gán (camera thật / giả lập);
        /// null thì node dùng ảnh của lần chạy (FrameInput truyền vào engine).
        /// </summary>
        public static Func<string, FrameInput> Grab { get; set; }
        /// <summary>Bật / tắt line output của camera theo mã (CAM1…), module "IO camera". App gán; null = chưa có camera.</summary>
        public static Action<string, int, bool> SetOutput { get; set; }
    }
}
