using System;
using System.Windows;
using System.Windows.Controls;

namespace VisionApp.UI.Demo
{
    /// <summary>
    /// Hàng ngang: xếp các phần tử từ trái sang, phần tử nào không vừa trọn chỗ còn lại thì ẩn hẳn (cùng mọi phần tử sau nó)
    /// — không bao giờ cắt nửa chữ hay vẽ đè ra ngoài. Dùng cho các thanh thông tin khi cửa sổ hẹp.
    /// </summary>
    public sealed class FitRow : Panel
    {
        protected override Size MeasureOverride(Size avail)
        {
            double w = 0, h = 0;
            var inf = new Size(double.PositiveInfinity, avail.Height);
            foreach (UIElement c in InternalChildren)
            {
                c.Measure(inf);
                if (w + c.DesiredSize.Width > avail.Width) break;
                w += c.DesiredSize.Width; h = Math.Max(h, c.DesiredSize.Height);
            }
            return new Size(w, h);
        }

        protected override Size ArrangeOverride(Size final)
        {
            double x = 0; var full = true;
            foreach (UIElement c in InternalChildren)
            {
                full = full && x + c.DesiredSize.Width <= final.Width + 0.5;
                if (!full) { c.Arrange(new Rect(0, 0, 0, 0)); continue; }
                c.Arrange(new Rect(x, 0, c.DesiredSize.Width, final.Height));
                x += c.DesiredSize.Width;
            }
            return final;
        }
    }
}
