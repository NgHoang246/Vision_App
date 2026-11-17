using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.UI.Controls
{
    /// <summary>Đổi ảnh / giá trị của engine sang dạng hiển thị (dùng chung cho màn VisionMaster, gửi máy chủ).</summary>
    public static class ImageUtil
    {
        /// <summary>Ảnh của FrameInput (ICogImage…) → BitmapSource để hiển thị; null với ảnh giả lập.</summary>
        // Ảnh engine (ICogImage, Bitmap…) không đổi sau khi tạo → nhớ ảnh hiển thị theo đối tượng ảnh: chọn lại module / vẽ lại
        // không đổi ảnh lần nữa. Bảng yếu: ảnh engine bị thu hồi thì ảnh hiển thị cũng được thu hồi.
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, BitmapSource> Cache =
            new System.Runtime.CompilerServices.ConditionalWeakTable<object, BitmapSource>();

        /// <param name="cache">Chỉ ảnh nguồn (camera / tệp — đối tượng mới mỗi lần chụp); ảnh ra của tool có thể bị ghi đè lần chạy sau.</param>
        public static BitmapSource ToBitmapSource(FrameInput frame, bool cache = false)
        {
            if (frame?.Image is SimulatedPart part) return RenderPart(part);
            var key = frame?.Image;
            if (key == null) return null;
            if (cache && Cache.TryGetValue(key, out var hit)) return hit;
            BitmapSource src;
            var g8 = FrameImaging.ToGray8?.Invoke(key);
            if (g8 != null)
            {
                // Ảnh xám VisionPro: chép thẳng điểm ảnh sang Gray8 (3840² = 15 MB), không qua Bitmap 24 bit
                src = BitmapSource.Create(g8.Item1, g8.Item2, 96, 96, PixelFormats.Gray8, null, g8.Item3, g8.Item1);
                src.Freeze();
                if (cache) try { Cache.Add(key, src); } catch (ArgumentException) { }
                return src;
            }
            var bmp = key is System.Drawing.Bitmap own ? (System.Drawing.Bitmap)own.Clone() : FrameImaging.ToBitmap?.Invoke(key);
            if (bmp == null) return null;
            using (bmp) src = FromBitmap(bmp);
            if (cache) try { Cache.Add(key, src); } catch (ArgumentException) { /* luồng khác vừa thêm */ }
            return src;
        }

        /// <summary>
        /// Bitmap → BitmapSource giữ nguyên số bit: ảnh xám 8 bit vẫn là Gray8 (ảnh 3840² = 15 MB thay vì 59 MB khi đi qua HBITMAP 32 bit).
        /// </summary>
        public static BitmapSource FromBitmap(System.Drawing.Bitmap bmp)
        {
            PixelFormat fmt;
            switch (bmp.PixelFormat)
            {
                case System.Drawing.Imaging.PixelFormat.Format8bppIndexed: fmt = IsGreyPalette(bmp) ? PixelFormats.Gray8 : default(PixelFormat); break;
                case System.Drawing.Imaging.PixelFormat.Format24bppRgb: fmt = PixelFormats.Bgr24; break;
                case System.Drawing.Imaging.PixelFormat.Format32bppRgb: fmt = PixelFormats.Bgr32; break;
                case System.Drawing.Imaging.PixelFormat.Format32bppArgb: fmt = PixelFormats.Bgra32; break;
                default: fmt = default(PixelFormat); break;
            }
            if (fmt == default(PixelFormat))
            {
                var h = bmp.GetHbitmap();
                try
                {
                    var s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    s.Freeze(); return s;
                }
                finally { DeleteObject(h); }
            }
            var rect = new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
            try
            {
                var src = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, fmt, null, data.Scan0, Math.Abs(data.Stride) * bmp.Height, Math.Abs(data.Stride));
                src.Freeze();
                return src;
            }
            finally { bmp.UnlockBits(data); }
        }

        private static bool IsGreyPalette(System.Drawing.Bitmap b)
        {
            var e = b.Palette.Entries;
            if (e.Length < 256) return false;
            for (var i = 0; i < 256; i += 15) if (e[i].R != i || e[i].G != i || e[i].B != i) return false;
            return true;
        }

        /// <summary>
        /// Ảnh giả lập của engine (chi tiết 2448×2048, tool giả lập đo trên đúng hình này) → ảnh xám cùng kích thước, để đồ họa
        /// kết quả (tọa độ ảnh 2448×2048) nằm đúng chỗ. Không có ảnh này thì khung ảnh vẽ tấm demo khác hẳn, đồ họa lệch.
        /// </summary>
        public static BitmapSource RenderPart(SimulatedPart p)
        {
            int w = (int)SimulatedPart.ImageW, h = (int)SimulatedPart.ImageH;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new RadialGradientBrush(Color.FromRgb(0x3A, 0x3A, 0x3D), Color.FromRgb(0x1C, 0x1C, 0x1E)), null, new Rect(0, 0, w, h));
                Point P(PointD q) => new Point(q.X, q.Y);
                if (p.Found)
                {
                    var body = Poly(new[] { p.Map(0, 0), p.Map(1, 0), p.Map(1, 1), p.Map(0, 1) }, P);
                    var grad = new LinearGradientBrush
                    {
                        StartPoint = new Point(0, 0), EndPoint = new Point(0, 1),
                        GradientStops = { new GradientStop(Color.FromRgb(0x8E, 0x97, 0x9F), 0), new GradientStop(Color.FromRgb(0xCF, 0xD5, 0xDA), 0.45), new GradientStop(Color.FromRgb(0x7F, 0x88, 0x90), 1) },
                    };
                    dc.DrawGeometry(grad, null, body);
                    dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x26, 0, 0, 0)), null, Poly(new[] { p.Map(0, 0), p.Map(0.3, 0), p.Map(0.3, 1), p.Map(0, 1) }, P));
                    var hole = P(p.Map(0.75, 0.5));
                    var holeR = Math.Abs(P(p.Map(0.75, 0.67)).Y - hole.Y);
                    dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x28)), null, hole, holeR, holeR);
                    var scratch = new Pen(new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x28)), 5);
                    foreach (var m in p.Scratches) dc.DrawLine(scratch, P(p.Map(m.U, m.V)), P(p.Map(m.EndU, m.EndV)));
                    if (p.Dust != null) dc.DrawEllipse(scratch.Brush, null, P(p.Map(p.Dust.U, p.Dust.V)), 6, 6);
                }
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            // Ảnh xám 8 bit (5 MB) thay vì 32 bit (20 MB) — giữ trong lịch sử như ảnh camera Mono8
            var gray = new FormatConvertedBitmap(rtb, PixelFormats.Gray8, null, 0);
            var px = new byte[w * h];
            gray.CopyPixels(px, w, 0);
            var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Gray8, null, px, w);
            src.Freeze();
            return src;
        }

        private static StreamGeometry Poly(PointD[] pts, Func<PointD, Point> P)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(P(pts[0]), true, true);
                for (var i = 1; i < pts.Length; i++) c.LineTo(P(pts[i]), false, false);
            }
            g.Freeze();
            return g;
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>Giá trị cổng ra → chữ hiển thị trong bảng kết quả.</summary>
        public static string Format(object v, PortType t)
        {
            if (v == null) return "chưa có dữ liệu";
            switch (t)
            {
                case PortType.Image: return v is FrameInput f ? $"Ảnh {f.Width}×{f.Height}" : "Ảnh";
                case PortType.List: return v is System.Collections.ICollection c ? $"{c.Count} phần tử" : "Danh sách";
                case PortType.Flow: return v is bool fb && fb ? "nhánh này chạy" : "nhánh này không chạy";
                case PortType.Bool: return v is bool b && b ? "đúng" : "sai";
                case PortType.Pose:
                    // Pose VisionPro (CogTransform2DLinear): đọc qua reflection để UI không phụ thuộc Cognex
                    var pt = v.GetType();
                    var tx = pt.GetProperty("TranslationX"); var ty = pt.GetProperty("TranslationY"); var rot = pt.GetProperty("Rotation");
                    if (tx == null || ty == null) return v.ToString();
                    return string.Format(CultureInfo.InvariantCulture, "X {0:0.00} · Y {1:0.00}{2}", tx.GetValue(v), ty.GetValue(v),
                        rot == null ? "" : string.Format(CultureInfo.InvariantCulture, " · {0:0.00}°", Convert.ToDouble(rot.GetValue(v)) * 180 / Math.PI));
                case PortType.Number:
                    var d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    return d == Math.Floor(d) ? d.ToString("0", CultureInfo.InvariantCulture) : d.ToString("0.000", CultureInfo.InvariantCulture);
                default: return v.ToString();
            }
        }
    }
}
