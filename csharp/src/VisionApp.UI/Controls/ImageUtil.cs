using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media.Imaging;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.UI.Controls
{
    /// <summary>Đổi ảnh / giá trị của engine sang dạng hiển thị (dùng chung cho màn VisionMaster, gửi máy chủ).</summary>
    public static class ImageUtil
    {
        /// <summary>Ảnh của FrameInput (ICogImage…) → BitmapSource để hiển thị; null với ảnh giả lập.</summary>
        public static BitmapSource ToBitmapSource(FrameInput frame)
        {
            var bmp = FrameImaging.ToBitmap?.Invoke(frame?.Image);
            if (bmp == null) return null;
            using (bmp)
            {
                var h = bmp.GetHbitmap();
                try
                {
                    var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally { DeleteObject(h); }
            }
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
