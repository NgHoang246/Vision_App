using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Settings;

namespace VisionApp.UI.Controls
{
    /// <summary>
    /// Control hiển thị ảnh tự viết bằng WPF (đã chốt, Plan.md mục 10.1): ảnh + đồ họa dạng dữ liệu (OverlayGraphic).
    /// Ảnh thật: gán <see cref="Source"/> (BitmapSource chuyển từ ICogImage). Không có Source thì vẽ ảnh giả lập.
    /// Con lăn: zoom quanh con trỏ · kéo nền (chuột trái / giữa): di chuyển · bấm đúp: vừa khung.
    /// <see cref="Rois"/>: ROI sửa được — kéo thân để di chuyển, kéo góc để đổi cỡ, kéo chấm tròn để xoay (Shift: bước 15°).
    /// </summary>
    public sealed class VisionImageView : FrameworkElement
    {
        public static readonly DependencyProperty FrameProperty = Dp(nameof(Frame), typeof(FrameInput));
        public static readonly DependencyProperty SourceProperty = Dp(nameof(Source), typeof(BitmapSource));
        public static readonly DependencyProperty GraphicsProperty = Dp(nameof(Graphics), typeof(IReadOnlyList<OverlayGraphic>));
        public static readonly DependencyProperty VerdictProperty = Dp(nameof(Verdict), typeof(FlowVerdict), FlowVerdict.None);
        public static readonly DependencyProperty CaptionProperty = Dp(nameof(Caption), typeof(string));
        public static readonly DependencyProperty RoisProperty = DependencyProperty.Register(nameof(Rois), typeof(IEnumerable), typeof(VisionImageView),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, e) => ((VisionImageView)d).OnRoisChanged(e.OldValue as IEnumerable, e.NewValue as IEnumerable)));

        private static DependencyProperty Dp(string name, Type t, object def = null) =>
            DependencyProperty.Register(name, t, typeof(VisionImageView), new FrameworkPropertyMetadata(def, FrameworkPropertyMetadataOptions.AffectsRender));

        public FrameInput Frame { get => (FrameInput)GetValue(FrameProperty); set => SetValue(FrameProperty, value); }
        public BitmapSource Source { get => (BitmapSource)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
        public IReadOnlyList<OverlayGraphic> Graphics { get => (IReadOnlyList<OverlayGraphic>)GetValue(GraphicsProperty); set => SetValue(GraphicsProperty, value); }
        public FlowVerdict Verdict { get => (FlowVerdict)GetValue(VerdictProperty); set => SetValue(VerdictProperty, value); }
        public string Caption { get => (string)GetValue(CaptionProperty); set => SetValue(CaptionProperty, value); }
        /// <summary>Danh sách <see cref="IRoiItem"/> sửa được trên ảnh (null = chỉ xem).</summary>
        public IEnumerable Rois { get => (IEnumerable)GetValue(RoisProperty); set => SetValue(RoisProperty, value); }

        public VisionImageView()
        {
            Focusable = true;
            ClipToBounds = true;
        }

        // Màu đồ họa cố định (nằm trên ảnh camera, không đổi theo theme)
        private static readonly Brush Ok = Freeze(new SolidColorBrush(Color.FromRgb(0x3F, 0xCF, 0x86)));
        private static readonly Brush Ng = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x64, 0x64)));
        private static readonly Brush Roi = Freeze(new SolidColorBrush(Color.FromRgb(0xF3, 0x9A, 0x4E)));
        private static readonly Brush Info = Freeze(new SolidColorBrush(Color.FromRgb(0x56, 0xC2, 0xF0)));
        private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x8B, 0x98, 0xA5)));
        private static readonly Brush Active = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xD2, 0x4A)));
        private static readonly Brush ActiveFill = Freeze(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xD2, 0x4A)));
        private static readonly Brush HandleFill = Freeze(new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x17)));
        private static readonly Brush LabelBg = Freeze(new SolidColorBrush(Color.FromArgb(0xD0, 0x08, 0x0A, 0x0D)));
        private static readonly Brush Background = Freeze(new SolidColorBrush(Color.FromRgb(0x0B, 0x0D, 0x10)));
        private static readonly Typeface Mono = new Typeface("Consolas");
        private const double HandleSize = 8;
        private const double RotateOffset = 24;

        private static Brush Freeze(SolidColorBrush b) { b.Freeze(); return b; }

        // ---------------- zoom / pan ----------------

        private double _zoom = 1;
        private Vector _pan;
        private Size _imageSize;

        private Size ImageSize => new Size(Frame?.Width ?? 2448, Frame?.Height ?? 2048);

        private (double S, double Ox, double Oy) View()
        {
            var w = ActualWidth; var h = ActualHeight;
            var size = ImageSize;
            if (size != _imageSize) { _imageSize = size; _zoom = 1; _pan = new Vector(); } // ảnh khác cỡ → về vừa khung
            var s = Math.Min(w / size.Width, h / size.Height) * _zoom;
            return (s, (w - size.Width * s) / 2 + _pan.X, (h - size.Height * s) / 2 + _pan.Y);
        }

        private Point ToScreen(PointD p) { var (s, ox, oy) = View(); return new Point(ox + p.X * s, oy + p.Y * s); }
        private PointD ToImage(Point p) { var (s, ox, oy) = View(); return new PointD((p.X - ox) / s, (p.Y - oy) / s); }

        public void ResetView() { _zoom = 1; _pan = new Vector(); InvalidateVisual(); }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            var at = e.GetPosition(this);
            var before = ToImage(at);
            _zoom = Math.Max(1, Math.Min(40, _zoom * (e.Delta > 0 ? 1.25 : 0.8)));
            if (_zoom <= 1.0001) _pan = new Vector();
            else
            {
                var after = ToScreen(before); // giữ điểm dưới con trỏ đứng yên
                _pan += at - after;
            }
            InvalidateVisual();
            e.Handled = true;
        }

        // ---------------- ROI ----------------

        private readonly List<IRoiItem> _rois = new List<IRoiItem>();

        private void OnRoisChanged(IEnumerable oldValue, IEnumerable newValue)
        {
            foreach (var r in _rois) r.PropertyChanged -= OnRoiPropertyChanged;
            if (oldValue is INotifyCollectionChanged oc) oc.CollectionChanged -= OnRoiCollectionChanged;
            _rois.Clear();
            if (newValue != null) _rois.AddRange(newValue.OfType<IRoiItem>());
            foreach (var r in _rois) r.PropertyChanged += OnRoiPropertyChanged;
            if (newValue is INotifyCollectionChanged nc) nc.CollectionChanged += OnRoiCollectionChanged;
            _drag = null;
            InvalidateVisual();
        }

        private void OnRoiCollectionChanged(object sender, NotifyCollectionChangedEventArgs e) => OnRoisChanged(null, Rois);
        private void OnRoiPropertyChanged(object sender, PropertyChangedEventArgs e) { if (_drag == null) InvalidateVisual(); }

        private enum Part { None, Body, Corner, Edge, Rotate, Radius, Pan }
        private const double HitSize = 11; // vùng bắt tay nắm rộng hơn hình vẽ cho dễ kéo

        /// <summary>Trung điểm 4 cạnh (trên, phải, dưới, trái) theo thứ tự góc của Corners().</summary>
        private static PointD[] EdgeMids(RoiGeometry g)
        {
            var k = g.Corners();
            return Enumerable.Range(0, 4).Select(i => new PointD((k[i].X + k[(i + 1) % 4].X) / 2, (k[i].Y + k[(i + 1) % 4].Y) / 2)).ToArray();
        }

        private sealed class DragState
        {
            public Part Part;
            public IRoiItem Item;
            public RoiGeometry Start;
            public RoiGeometry Current;
            public int Corner;
            public Point StartScreen;
            public PointD StartImage;
            public Vector StartPan;
        }

        private DragState _drag;

        private RoiGeometry GeometryOf(IRoiItem r) => _drag != null && _drag.Item == r && _drag.Current != null ? _drag.Current : r.Geometry;

        /// <summary>Phần ROI dưới con trỏ: tay nắm của ROI đang chọn trước, rồi thân các ROI (ROI đang chọn ưu tiên).</summary>
        private (IRoiItem Item, Part Part, int Corner) HitTest(Point at)
        {
            var sel = _rois.FirstOrDefault(r => r.IsSelected && r.Editable && r.Geometry != null);
            if (sel != null)
            {
                var g = sel.Geometry;
                if (g.Shape == RoiShape.Rectangle)
                {
                    var k = g.Corners().Select(ToScreen).ToArray();
                    if ((RotateHandle(g) - at).Length <= HitSize) return (sel, Part.Rotate, -1);
                    for (var i = 0; i < 4; i++) if ((k[i] - at).Length <= HitSize) return (sel, Part.Corner, i);
                    var m = EdgeMids(g).Select(ToScreen).ToArray();
                    for (var i = 0; i < 4; i++) if ((m[i] - at).Length <= HitSize) return (sel, Part.Edge, i);
                }
                else if (g.Shape == RoiShape.Circle && (ToScreen(new PointD(g.CX + g.R, g.CY)) - at).Length <= HitSize)
                    return (sel, Part.Radius, -1);
            }
            var p = ToImage(at);
            foreach (var r in _rois.OrderByDescending(r => r.IsSelected))
                if (r.Editable && r.Geometry != null && Inside(r.Geometry, p)) return (r, Part.Body, -1);
            return (null, Part.None, -1);
        }

        private static bool Inside(RoiGeometry g, PointD p)
        {
            switch (g.Shape)
            {
                case RoiShape.Rectangle:
                    var c = Math.Cos(g.Angle); var s = Math.Sin(g.Angle);
                    var dx = p.X - g.CX; var dy = p.Y - g.CY;
                    var u = dx * c + dy * s; var v = -dx * s + dy * c;
                    return Math.Abs(u) <= g.W / 2 && Math.Abs(v) <= g.H / 2;
                case RoiShape.Circle:
                    return (p.X - g.CX) * (p.X - g.CX) + (p.Y - g.CY) * (p.Y - g.CY) <= g.R * g.R;
                default: return false;
            }
        }

        private Point RotateHandle(RoiGeometry g)
        {
            var mid = ToScreen(new PointD(g.CX + Math.Cos(g.Angle) * g.W / 2, g.CY + Math.Sin(g.Angle) * g.W / 2));
            return mid + new Vector(Math.Cos(g.Angle), Math.Sin(g.Angle)) * RotateOffset;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus();
            var at = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2) { ResetView(); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left && e.ChangedButton != MouseButton.Middle) return;
            var (item, part, corner) = e.ChangedButton == MouseButton.Left ? HitTest(at) : (null, Part.None, -1);
            if (item != null && !item.IsSelected) item.Select();
            _drag = new DragState
            {
                Part = item == null ? Part.Pan : part, Item = item, Corner = corner,
                Start = item?.Geometry?.Clone(), StartScreen = at, StartImage = ToImage(at), StartPan = _pan,
            };
            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var at = e.GetPosition(this);
            if (_drag == null)
            {
                var (_, part, _) = HitTest(at);
                Cursor = part == Part.Body ? Cursors.SizeAll : part == Part.Corner || part == Part.Radius ? Cursors.Cross
                       : part == Part.Edge ? Cursors.SizeNESW : part == Part.Rotate ? Cursors.Hand : null;
                return;
            }
            if (_drag.Part == Part.Pan)
            {
                if (_zoom > 1.0001) { _pan = _drag.StartPan + (at - _drag.StartScreen); InvalidateVisual(); }
                return;
            }
            var p = ToImage(at);
            var g = _drag.Start.Clone();
            switch (_drag.Part)
            {
                case Part.Body:
                    g.CX += p.X - _drag.StartImage.X; g.CY += p.Y - _drag.StartImage.Y;
                    break;
                case Part.Corner:
                {
                    // Góc đối diện đứng yên; kích thước theo trục của hình (giữ góc xoay)
                    var opp = _drag.Start.Corners()[(_drag.Corner + 2) % 4];
                    var c = Math.Cos(g.Angle); var s = Math.Sin(g.Angle);
                    var dx = p.X - opp.X; var dy = p.Y - opp.Y;
                    var du = dx * c + dy * s; var dv = -dx * s + dy * c;
                    if (Math.Abs(du) < 2) du = du < 0 ? -2 : 2;
                    if (Math.Abs(dv) < 2) dv = dv < 0 ? -2 : 2;
                    g.W = Math.Abs(du); g.H = Math.Abs(dv);
                    g.CX = opp.X + (du * c - dv * s) / 2; g.CY = opp.Y + (du * s + dv * c) / 2;
                    break;
                }
                case Part.Edge:
                {
                    // Kéo một cạnh: cạnh đối diện đứng yên, chỉ đổi một chiều (như editor VisionPro)
                    var s0 = _drag.Start;
                    var c = Math.Cos(s0.Angle); var s = Math.Sin(s0.Angle);
                    var dx = p.X - s0.CX; var dy = p.Y - s0.CY;
                    var u = dx * c + dy * s; var v = -dx * s + dy * c;
                    double uLo = -s0.W / 2, uHi = s0.W / 2, vLo = -s0.H / 2, vHi = s0.H / 2;
                    switch (_drag.Corner)
                    {
                        case 0: vLo = Math.Min(v, vHi - 2); break; // trên
                        case 1: uHi = Math.Max(u, uLo + 2); break; // phải
                        case 2: vHi = Math.Max(v, vLo + 2); break; // dưới
                        default: uLo = Math.Min(u, uHi - 2); break; // trái
                    }
                    var cu = (uLo + uHi) / 2; var cv = (vLo + vHi) / 2;
                    g.W = uHi - uLo; g.H = vHi - vLo;
                    g.CX = s0.CX + cu * c - cv * s; g.CY = s0.CY + cu * s + cv * c;
                    break;
                }
                case Part.Rotate:
                {
                    var a = Math.Atan2(p.Y - g.CY, p.X - g.CX);
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) a = Math.Round(a / (Math.PI / 12)) * (Math.PI / 12);
                    g.Angle = a;
                    break;
                }
                case Part.Radius:
                    g.R = Math.Max(2, Math.Sqrt((p.X - g.CX) * (p.X - g.CX) + (p.Y - g.CY) * (p.Y - g.CY)));
                    break;
            }
            _drag.Current = g;
            InvalidateVisual();
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if (_drag == null) return;
            var d = _drag;
            _drag = null;
            ReleaseMouseCapture();
            if (d.Item != null && d.Current != null) d.Item.Commit(d.Current);
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_drag != null) { _drag = null; InvalidateVisual(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            // Mũi tên: dịch ROI đang chọn 1 px (Shift: 10 px)
            var sel = _rois.FirstOrDefault(r => r.IsSelected && r.Editable && r.Geometry != null && r.Geometry.Shape != RoiShape.Whole);
            if (sel == null) return;
            var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
            double dx = 0, dy = 0;
            switch (e.Key)
            {
                case Key.Left: dx = -step; break;
                case Key.Right: dx = step; break;
                case Key.Up: dy = -step; break;
                case Key.Down: dy = step; break;
                default: return;
            }
            var g = sel.Geometry.Clone();
            g.CX += dx; g.CY += dy;
            sel.Commit(g);
            e.Handled = true;
        }

        // ---------------- render ----------------

        protected override void OnRender(DrawingContext dc)
        {
            var w = ActualWidth; var h = ActualHeight;
            dc.DrawRectangle(Background, null, new Rect(0, 0, w, h));
            var (s, ox, oy) = View();
            var size = ImageSize;
            Point P(PointD p) => new Point(ox + p.X * s, oy + p.Y * s);

            if (Source != null) dc.DrawImage(Source, new Rect(ox, oy, size.Width * s, size.Height * s));
            else if (Frame?.Image is SimulatedPart part) DrawPart(dc, part, P);

            var labelY = 6.0;
            foreach (var g in Graphics ?? Array.Empty<OverlayGraphic>())
            {
                var brush = BrushOf(g.Color);
                var pen = new Pen(brush, 1.6);
                if (g.Dashed) pen.DashStyle = new DashStyle(new double[] { 3, 2.5 }, 0);
                switch (g.Kind)
                {
                    case GraphicKind.Polygon when g.Points.Count > 1:
                        var geo = new StreamGeometry();
                        using (var ctx = geo.Open())
                        {
                            ctx.BeginFigure(P(g.Points[0]), false, true);
                            for (var i = 1; i < g.Points.Count; i++) ctx.LineTo(P(g.Points[i]), true, false);
                        }
                        dc.DrawGeometry(null, pen, geo);
                        break;
                    case GraphicKind.Line when g.Points.Count > 1:
                        dc.DrawLine(pen, P(g.Points[0]), P(g.Points[1]));
                        break;
                    case GraphicKind.Cross when g.Points.Count > 0:
                        var c = P(g.Points[0]);
                        dc.DrawLine(pen, new Point(c.X - 9, c.Y), new Point(c.X + 9, c.Y));
                        dc.DrawLine(pen, new Point(c.X, c.Y - 9), new Point(c.X, c.Y + 9));
                        break;
                    case GraphicKind.Label:
                        DrawTag(dc, g.Text, brush, new Point(6, labelY));
                        labelY += 20;
                        break;
                }
            }

            foreach (var r in _rois.OrderBy(r => r.IsSelected)) DrawRoi(dc, r);

            if (Verdict != FlowVerdict.None)
            {
                var text = Verdict == FlowVerdict.Ok ? "OK" : Verdict == FlowVerdict.Ng ? "NG" : "LỖI";
                var bg = Verdict == FlowVerdict.Ok ? Color.FromRgb(0x2E, 0x9E, 0x5B) : Verdict == FlowVerdict.Ng ? Color.FromRgb(0xD6, 0x45, 0x45) : Color.FromRgb(0xC2, 0x61, 0x1C);
                var ft = Text(text, Brushes.White, 18, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal));
                var r = new Rect(w - ft.Width - 26, 6, ft.Width + 20, ft.Height + 4);
                dc.DrawRectangle(new SolidColorBrush(bg), null, r);
                dc.DrawText(ft, new Point(r.X + 10, r.Y + 2));
            }
            if (_zoom > 1.0001) DrawTag(dc, $"×{_zoom:0.#}", Muted, new Point(w - 52, h - 24));
            if (!string.IsNullOrEmpty(Caption)) DrawTag(dc, Caption, Muted, new Point(6, h - 24));
        }

        private void DrawRoi(DrawingContext dc, IRoiItem r)
        {
            var g = GeometryOf(r);
            if (g == null || g.Shape == RoiShape.Whole) return;
            var sel = r.IsSelected;
            var pen = new Pen(sel ? Active : Roi, sel ? 1.8 : 1.4);
            if (!sel || !r.Editable) pen.DashStyle = new DashStyle(new double[] { 4, 3 }, 0);
            Point tagAt;
            if (g.Shape == RoiShape.Rectangle)
            {
                var k = g.Corners().Select(ToScreen).ToArray();
                var geo = new StreamGeometry();
                using (var c = geo.Open())
                {
                    c.BeginFigure(k[0], true, true);
                    for (var i = 1; i < 4; i++) c.LineTo(k[i], true, false);
                }
                dc.DrawGeometry(sel ? ActiveFill : null, pen, geo);
                if (r.ShowDirection) DrawArrow(dc, g, pen.Brush);
                if (sel && r.Editable)
                {
                    foreach (var p in k) Handle(dc, p);
                    foreach (var p in EdgeMids(g).Select(ToScreen)) Handle(dc, p, small: true);
                    var mid = ToScreen(new PointD(g.CX + Math.Cos(g.Angle) * g.W / 2, g.CY + Math.Sin(g.Angle) * g.W / 2));
                    var rh = RotateHandle(g);
                    dc.DrawLine(new Pen(Active, 1), mid, rh);
                    dc.DrawEllipse(HandleFill, new Pen(Active, 1.5), rh, HandleSize / 2 + 1, HandleSize / 2 + 1);
                }
                tagAt = k.OrderBy(p => p.Y).ThenBy(p => p.X).First();
            }
            else
            {
                var c = ToScreen(new PointD(g.CX, g.CY));
                var rad = (ToScreen(new PointD(g.CX + g.R, g.CY)) - c).Length;
                dc.DrawEllipse(sel ? ActiveFill : null, pen, c, rad, rad);
                if (sel && r.Editable) { Handle(dc, new Point(c.X + rad, c.Y)); dc.DrawLine(new Pen(Active, 1), new Point(c.X - 5, c.Y), new Point(c.X + 5, c.Y)); dc.DrawLine(new Pen(Active, 1), new Point(c.X, c.Y - 5), new Point(c.X, c.Y + 5)); }
                tagAt = new Point(c.X - rad, c.Y - rad);
            }
            var text = r.Label;
            if (_drag != null && _drag.Item == r)
                text += g.Shape == RoiShape.Rectangle ? $"  {g.W:0}×{g.H:0} · {g.Angle * 180 / Math.PI:0.#}°" : $"  R {g.R:0.#}";
            var ft = Text(text, sel ? Active : Roi, 10.5, Mono);
            var at = new Point(tagAt.X, tagAt.Y - ft.Height - 6);
            dc.DrawRectangle(LabelBg, null, new Rect(at.X, at.Y, ft.Width + 8, ft.Height + 2));
            dc.DrawText(ft, new Point(at.X + 4, at.Y + 1));
        }

        /// <summary>Mũi tên hướng tìm cạnh (trục X của hình chữ nhật, như Caliper VisionPro).</summary>
        private void DrawArrow(DrawingContext dc, RoiGeometry g, Brush brush)
        {
            var c = Math.Cos(g.Angle); var s = Math.Sin(g.Angle);
            var a = ToScreen(new PointD(g.CX - c * g.W * 0.35, g.CY - s * g.W * 0.35));
            var b = ToScreen(new PointD(g.CX + c * g.W * 0.35, g.CY + s * g.W * 0.35));
            var pen = new Pen(brush, 1.4);
            dc.DrawLine(pen, a, b);
            var dir = b - a;
            if (dir.Length < 1) return;
            dir.Normalize();
            var n = new Vector(-dir.Y, dir.X);
            dc.DrawLine(pen, b, b - dir * 9 + n * 5);
            dc.DrawLine(pen, b, b - dir * 9 - n * 5);
        }

        private static void Handle(DrawingContext dc, Point p, bool small = false)
        {
            var size = small ? HandleSize - 2 : HandleSize;
            dc.DrawRectangle(HandleFill, new Pen(Active, 1.5), new Rect(p.X - size / 2, p.Y - size / 2, size, size));
        }

        private static void DrawPart(DrawingContext dc, SimulatedPart p, Func<PointD, Point> P)
        {
            var body = Poly(new[] { p.Map(0, 0), p.Map(1, 0), p.Map(1, 1), p.Map(0, 1) }, P);
            var grad = new LinearGradientBrush
            { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = { new GradientStop(Color.FromRgb(0x8E, 0x97, 0x9F), 0), new GradientStop(Color.FromRgb(0xCF, 0xD5, 0xDA), 0.45), new GradientStop(Color.FromRgb(0x7F, 0x88, 0x90), 1) } };
            dc.DrawGeometry(grad, null, body);
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(0x26, 0, 0, 0)), null, Poly(new[] { p.Map(0, 0), p.Map(0.3, 0), p.Map(0.3, 1), p.Map(0, 1) }, P));
            var hole = P(p.Map(0.75, 0.5));
            var holeR = Math.Abs(P(p.Map(0.75, 0.67)).Y - hole.Y);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x28)), null, hole, holeR, holeR);
            var scratch = new Pen(new SolidColorBrush(Color.FromArgb(0xE6, 0x1E, 0x22, 0x28)), 1.6);
            foreach (var m in p.Scratches) dc.DrawLine(scratch, P(p.Map(m.U, m.V)), P(p.Map(m.EndU, m.EndV)));
            if (p.Dust != null) dc.DrawEllipse(scratch.Brush, null, P(p.Map(p.Dust.U, p.Dust.V)), 2.2, 2.2);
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

        private void DrawTag(DrawingContext dc, string text, Brush fg, Point at)
        {
            var ft = Text(text, fg, 11, Mono);
            dc.DrawRectangle(LabelBg, null, new Rect(at.X, at.Y, ft.Width + 10, ft.Height + 4));
            dc.DrawText(ft, new Point(at.X + 5, at.Y + 2));
        }

        private FormattedText Text(string s, Brush b, double size, Typeface tf) =>
            new FormattedText(s ?? "", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, tf, size, b,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);

        private static Brush BrushOf(GraphicColor c)
        {
            switch (c)
            {
                case GraphicColor.Ok: return Ok;
                case GraphicColor.Ng: return Ng;
                case GraphicColor.Roi: return Roi;
                case GraphicColor.Muted: return Muted;
                default: return Info;
            }
        }
    }
}
