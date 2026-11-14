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
            BitmapSource src = realImage ?? ImageUtil.ToBitmapSource(frame);
            if (src == null)
            {
                // Ảnh giả lập (không có ảnh thật): ảnh xám nhỏ cùng tỉ lệ để máy chủ vẫn nhận đủ bản ghi
                var w = System.Math.Max(64, (frame?.Width ?? 1280) / 8); var h = System.Math.Max(48, (frame?.Height ?? 960) / 8);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(60, 60, 64)), null, new Rect(0, 0, w, h));
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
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
