using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace VisionApp.UI.Controls
{
    /// <summary>
    /// Icon nét vẽ từ Geometry "Ic.{Kind}" trong Themes/Icons.xaml (hộp 24×24, nét 1.6 như demo).
    /// Màu lấy theo Foreground kế thừa (TextElement.Foreground) nên tự đổi theo nút / trạng thái.
    /// </summary>
    public sealed class IconView : FrameworkElement
    {
        public static readonly DependencyProperty KindProperty = DependencyProperty.Register(nameof(Kind), typeof(string), typeof(IconView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FilledProperty = DependencyProperty.Register(nameof(Filled), typeof(bool), typeof(IconView),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty BrushProperty = DependencyProperty.Register(nameof(Brush), typeof(Brush), typeof(IconView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>Màu nét; kế thừa từ phần tử cha (Button, TextBlock…) như chữ.</summary>
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(IconView),
            new FrameworkPropertyMetadata(SystemColors.ControlTextBrush, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

        static IconView()
        {
            WidthProperty.OverrideMetadata(typeof(IconView), new FrameworkPropertyMetadata(16.0));
            HeightProperty.OverrideMetadata(typeof(IconView), new FrameworkPropertyMetadata(16.0));
            SnapsToDevicePixelsProperty.OverrideMetadata(typeof(IconView), new FrameworkPropertyMetadata(true));
        }

        public string Kind { get => (string)GetValue(KindProperty); set => SetValue(KindProperty, value); }
        /// <summary>Tô kín (nút Chạy, Dừng).</summary>
        public bool Filled { get => (bool)GetValue(FilledProperty); set => SetValue(FilledProperty, value); }
        /// <summary>Màu riêng; để trống thì dùng Foreground kế thừa.</summary>
        public Brush Brush { get => (Brush)GetValue(BrushProperty); set => SetValue(BrushProperty, value); }

        protected override void OnRender(DrawingContext dc)
        {
            if (string.IsNullOrEmpty(Kind) || !(TryFindResource("Ic." + Kind) is Geometry g)) return;
            var brush = Brush ?? Foreground ?? Brushes.Gray;
            var s = System.Math.Min(ActualWidth, ActualHeight) / 24.0;
            if (s <= 0) return;
            dc.PushTransform(new TranslateTransform((ActualWidth - 24 * s) / 2, (ActualHeight - 24 * s) / 2));
            dc.PushTransform(new ScaleTransform(s, s));
            var pen = new Pen(brush, 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawGeometry(Filled ? brush : null, pen, g);
            if (TryFindResource("Ic." + Kind + ".f") is Geometry f) dc.DrawGeometry(brush, null, f);
            dc.Pop(); dc.Pop();
        }
    }
}
