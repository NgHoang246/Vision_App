using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VisionApp.Flow.Engine;

namespace VisionApp.UI.Controls
{
    /// <summary>Lấy ảnh gốc (không có đồ họa) dạng PNG để gửi backend.</summary>
    public static class ImageExport
    {
        public static byte[] ToPng(FrameInput frame, BitmapSource realImage)
        {
            BitmapSource src = realImage;
            if (src == null)
            {
                // Ảnh giả lập: vẽ lại bằng VisionImageView ở độ phân giải 1/2 ảnh gốc, không có đồ họa
                var w = frame.Width / 2; var h = frame.Height / 2;
                var view = new VisionImageView { Frame = frame, Width = w, Height = h };
                view.Measure(new Size(w, h));
                view.Arrange(new Rect(0, 0, w, h));
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(view);
                src = rtb;
            }
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using (var ms = new MemoryStream())
            {
                enc.Save(ms);
                return ms.ToArray();
            }
        }
    }
}
