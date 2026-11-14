using System;
using System.Collections;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Nodify;
using VisionApp.Flow.Engine;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Controls
{
    /// <summary>
    /// Bản đồ thu nhỏ của khu vực luồng (vùng 9 trong demo): vẽ node theo trạng thái và khung nhìn hiện tại;
    /// bấm / kéo để di chuyển khung nhìn của NodifyEditor.
    /// </summary>
    public sealed class FlowMinimap : FrameworkElement
    {
        public static readonly DependencyProperty EditorProperty = DependencyProperty.Register(nameof(Editor), typeof(NodifyEditor), typeof(FlowMinimap),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public NodifyEditor Editor { get => (NodifyEditor)GetValue(EditorProperty); set => SetValue(EditorProperty, value); }

        private readonly DispatcherTimer _timer;
        private double _s = 1, _ox, _oy;
        private bool _dragging;

        public FlowMinimap()
        {
            Cursor = Cursors.Hand;
            ClipToBounds = true;
            // Nodify không báo sự kiện khi node di chuyển: vẽ lại định kỳ khi đang hiển thị (rẻ: vài chục hình chữ nhật)
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
            _timer.Tick += (_, __) => InvalidateVisual();
            IsVisibleChanged += (_, __) => { if (IsVisible) _timer.Start(); else _timer.Stop(); };
        }

        protected override void OnRender(DrawingContext dc)
        {
            var bg = (Brush)TryFindResource("BgBrush") ?? Brushes.Black;
            var line = (Brush)TryFindResource("Line2Brush") ?? Brushes.Gray;
            dc.DrawRectangle(bg, new Pen(line, 1), new Rect(0, 0, ActualWidth, ActualHeight));
            var ed = Editor;
            if (ed == null || ActualWidth < 4 || ActualHeight < 4) return;

            var view = new Rect(ed.ViewportLocation, ed.ViewportSize);
            var bounds = view;
            var items = ed.ItemsSource as IEnumerable;
            if (items != null)
                foreach (var it in items)
                    if (it is NodeViewModel n) bounds.Union(NodeRect(ed, n));
            bounds.Inflate(20, 20);
            _s = Math.Min(ActualWidth / bounds.Width, ActualHeight / bounds.Height);
            _ox = (ActualWidth - bounds.Width * _s) / 2 - bounds.X * _s;
            _oy = (ActualHeight - bounds.Height * _s) / 2 - bounds.Y * _s;

            if (items != null)
                foreach (var it in items)
                {
                    if (!(it is NodeViewModel n)) continue;
                    var r = NodeRect(ed, n);
                    dc.DrawRectangle(StatusBrush(n), null, new Rect(r.X * _s + _ox, r.Y * _s + _oy, Math.Max(3, r.Width * _s), Math.Max(2, r.Height * _s)));
                }
            var accent = (Brush)TryFindResource("AccentBrush") ?? Brushes.DodgerBlue;
            dc.DrawRectangle(null, new Pen(accent, 1.5), new Rect(view.X * _s + _ox, view.Y * _s + _oy, view.Width * _s, view.Height * _s));
        }

        private static Rect NodeRect(NodifyEditor ed, NodeViewModel n)
        {
            var c = ed.ItemContainerGenerator.ContainerFromItem(n) as FrameworkElement;
            var w = c != null && c.ActualWidth > 0 ? c.ActualWidth : 230;
            var h = c != null && c.ActualHeight > 0 ? c.ActualHeight : 90;
            return new Rect(n.Location.X, n.Location.Y, w, h);
        }

        private Brush StatusBrush(NodeViewModel n)
        {
            switch (n.Status)
            {
                case NodeStatus.Ok: return (Brush)TryFindResource("OkBrush");
                case NodeStatus.Ng: return (Brush)TryFindResource("NgBrush");
                case NodeStatus.Error: return (Brush)TryFindResource("ErrBrush");
                case NodeStatus.Running: return (Brush)TryFindResource("AccentBrush");
                default: return n.IsSelected ? Brushes.Gainsboro : new SolidColorBrush(Color.FromRgb(0x6A, 0x6A, 0x72));
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            _dragging = true; CaptureMouse(); Pan(e.GetPosition(this)); e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) Pan(e.GetPosition(this)); }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { _dragging = false; ReleaseMouseCapture(); }

        /// <summary>Đặt tâm khung nhìn tại điểm bấm.</summary>
        private void Pan(Point p)
        {
            var ed = Editor;
            if (ed == null || _s <= 0) return;
            var world = new Point((p.X - _ox) / _s, (p.Y - _oy) / _s);
            ed.ViewportLocation = new Point(world.X - ed.ViewportSize.Width / 2, world.Y - ed.ViewportSize.Height / 2);
            InvalidateVisual();
        }
    }
}
