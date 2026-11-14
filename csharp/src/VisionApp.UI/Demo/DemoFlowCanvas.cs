using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace VisionApp.UI.Demo
{
    /// <summary>
    /// Khu vực luồng (vùng 3 trong demo): module 196×34 có khối icon đổi màu theo trạng thái, cổng vào trên / cổng ra dưới,
    /// dây vuông góc có mũi tên chạy từ trên xuống. Kéo module, kéo từ cổng ra để nối, kéo nền / chuột giữa để di chuyển, con lăn zoom.
    /// </summary>
    public sealed class DemoFlowCanvas : FrameworkElement
    {
        public const double NW = 196, NH = 34;
        public DemoApp App;

        private enum Mode { None, Pan, Move, Link }
        private Mode _mode;
        private Point _start, _origin, _tmp;
        private DNode _dragNode, _linkFrom, _hoverOut;
        private bool _moved;
        private readonly DispatcherTimer _anim;
        private double _pulse;

        public DemoFlowCanvas()
        {
            ClipToBounds = true; Focusable = true; AllowDrop = true;
            _anim = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _anim.Tick += (_, __) =>
            {
                _pulse = (_pulse + .1) % 2;
                if (App?.Sol != null && App.Sol.F.Nodes.Any(n => n.St == DStatus.Run)) InvalidateVisual();
            };
            _anim.Start();
            SizeChanged += (_, __) => { if (App?.Sol != null && App.Sol.F.View == null) Fit(); InvalidateVisual(); App?.Mini?.InvalidateVisual(); };
        }

        private DFlow Fl => App.Sol.F;
        private DView V => Fl.View ?? (Fl.View = new DView { X = 40, Y = 30, S = 1 });

        public Point World(Point p) => new Point((p.X - V.X) / V.S, (p.Y - V.Y) / V.S);

        public void Fit()
        {
            var fl = Fl; if (ActualWidth <= 0) return;
            if (fl.Nodes.Count == 0) { fl.View = new DView { X = 40, Y = 30, S = 1 }; Changed(); return; }
            double x1 = fl.Nodes.Min(n => n.X), y1 = fl.Nodes.Min(n => n.Y), x2 = fl.Nodes.Max(n => n.X) + NW, y2 = fl.Nodes.Max(n => n.Y) + NH;
            var s = Math.Max(.3, Math.Min(1.15, Math.Min((ActualWidth - 60) / (x2 - x1), (ActualHeight - 160) / (y2 - y1))));
            fl.View = new DView { S = s, X = (ActualWidth - (x2 - x1) * s) / 2 - x1 * s, Y = Math.Max(24, (ActualHeight - 130 - (y2 - y1) * s) / 2) - y1 * s };
            Changed();
        }

        public void ZoomBy(double k, Point? at = null)
        {
            var c = at ?? new Point(ActualWidth / 2, ActualHeight / 2);
            var v = V; var ns = Math.Max(.3, Math.Min(2, v.S * k));
            v.X = c.X - (c.X - v.X) * ns / v.S; v.Y = c.Y - (c.Y - v.Y) * ns / v.S; v.S = ns; Changed();
        }

        public void SetZoom(double s) => ZoomBy(s / V.S);

        public void CenterOn(DNode n)
        {
            var v = V; double sx = n.X * v.S + v.X, sy = n.Y * v.S + v.Y;
            if (sx < 10 || sy < 10 || sx + NW * v.S > ActualWidth - 10 || sy + NH * v.S > ActualHeight - 10)
            { v.X = ActualWidth / 2 - (n.X + NW / 2) * v.S; v.Y = ActualHeight / 2 - (n.Y + NH / 2) * v.S; Changed(); }
        }

        private void Changed() { InvalidateVisual(); App?.OnViewChanged(); }

        // ---------------- hình học ----------------

        public static PathGeometry EdgePath(double x1, double y1, double x2, double y2)
        {
            var g = new PathGeometry(); var f = new PathFigure { StartPoint = new Point(x1, y1), IsClosed = false };
            if (Math.Abs(x1 - x2) < 2 && y2 > y1) f.Segments.Add(new LineSegment(new Point(x2, y2), true));
            else if (y2 > y1 + 16)
            {
                double my = (y1 + y2) / 2, sx = Math.Sign(x2 - x1);
                f.Segments.Add(new LineSegment(new Point(x1, my - 6), true));
                f.Segments.Add(new QuadraticBezierSegment(new Point(x1, my), new Point(x1 + sx * 6, my), true));
                f.Segments.Add(new LineSegment(new Point(x2 - sx * 6, my), true));
                f.Segments.Add(new QuadraticBezierSegment(new Point(x2, my), new Point(x2, my + 6), true));
                f.Segments.Add(new LineSegment(new Point(x2, y2), true));
            }
            else f.Segments.Add(new BezierSegment(new Point(x1, y1 + 70), new Point(x2, y2 - 70), new Point(x2, y2), true));
            g.Figures.Add(f);
            return g;
        }

        private PathGeometry EdgeGeo(DEdge e)
        {
            var a = Fl.Node(e.From); var b = Fl.Node(e.To);
            if (a == null || b == null) return null;
            return EdgePath(a.X + NW / 2, a.Y + NH + 4, b.X + NW / 2, b.Y - 6);
        }

        private DNode NodeAt(Point w) => Fl.Nodes.LastOrDefault(n => w.X >= n.X && w.X <= n.X + NW && w.Y >= n.Y && w.Y <= n.Y + NH);
        private DNode OutPortAt(Point w) => Fl.Nodes.LastOrDefault(n => (w - new Point(n.X + NW / 2, n.Y + NH + 1)).Length <= 8);
        private DEdge EdgeAt(Point w)
        {
            var pen = new Pen(Brushes.Black, 12 / V.S);
            return Fl.Edges.LastOrDefault(e => EdgeGeo(e)?.StrokeContains(pen, w) == true);
        }

        // ---------------- chuột ----------------

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus(); App.HideMenus();
            var p = e.GetPosition(this); var w = World(p);
            if (e.ChangedButton == MouseButton.Right)
            {
                var n = NodeAt(w);
                if (n != null) { App.Select(n); App.NodeMenu(n); } else App.CanvasMenu();
                e.Handled = true; return;
            }
            if (e.ChangedButton == MouseButton.Middle) { StartPan(p); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left) return;

            var port = OutPortAt(w);
            if (port != null && App.CanEdit(prompt: false))
            {
                _mode = Mode.Link; _linkFrom = port; _tmp = w; CaptureMouse(); InvalidateVisual(); e.Handled = true; return;
            }
            var node = NodeAt(w);
            if (node != null)
            {
                App.Select(node);
                if (e.ClickCount == 2) { App.OpenPanel(node); e.Handled = true; return; }
                if (App.EditAllowed) { _mode = Mode.Move; _dragNode = node; _start = p; _origin = new Point(node.X, node.Y); _moved = false; CaptureMouse(); }
                e.Handled = true; return;
            }
            var edge = EdgeAt(w);
            if (edge != null) { App.SelectEdge(edge); e.Handled = true; return; }
            App.Select(null);
            StartPan(p);
            e.Handled = true;
        }

        private void StartPan(Point p) { _mode = Mode.Pan; _start = p; _origin = new Point(V.X, V.Y); Cursor = Cursors.SizeAll; CaptureMouse(); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            switch (_mode)
            {
                case Mode.Pan:
                    V.X = _origin.X + p.X - _start.X; V.Y = _origin.Y + p.Y - _start.Y; Changed(); break;
                case Mode.Move:
                {
                    double dx = (p.X - _start.X) / V.S, dy = (p.Y - _start.Y) / V.S;
                    if (!_moved && Math.Sqrt(dx * dx + dy * dy) < 3) return;
                    if (!_moved) { App.PushUndo(); _moved = true; }
                    _dragNode.X = Math.Round((_origin.X + dx) / 10) * 10; _dragNode.Y = Math.Round((_origin.Y + dy) / 10) * 10;
                    InvalidateVisual(); App.Mini?.InvalidateVisual(); break;
                }
                case Mode.Link: _tmp = World(p); InvalidateVisual(); break;
                default:
                {
                    var h = OutPortAt(World(p));
                    if (h != _hoverOut) { _hoverOut = h; InvalidateVisual(); }
                    Cursor = h != null ? Cursors.Cross : Cursors.Arrow;
                    break;
                }
            }
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            if (_mode == Mode.Link)
            {
                var to = NodeAt(World(e.GetPosition(this)));
                var from = _linkFrom; _linkFrom = null;
                if (to != null && to != from) App.ConnectUi(from, to);
            }
            _mode = Mode.None; _dragNode = null; Cursor = Cursors.Arrow;
            ReleaseMouseCapture(); InvalidateVisual();
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e) { ZoomBy(e.Delta > 0 ? 1.1 : 1 / 1.1, e.GetPosition(this)); e.Handled = true; }

        protected override void OnDragOver(DragEventArgs e) { e.Effects = e.Data.GetDataPresent(DemoApp.ToolFormat) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; }

        protected override void OnDrop(DragEventArgs e)
        {
            if (e.Data.GetData(DemoApp.ToolFormat) is string k) App.DropTool(k, World(e.GetPosition(this)));
            e.Handled = true;
        }

        // ---------------- vẽ ----------------

        private static readonly Typeface Tf = new Typeface("Segoe UI");
        private static readonly Typeface TfB = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface TfM = new Typeface("Consolas");

        private static FormattedText Ft(string s, Typeface tf, double size, Brush b, double maxW = 0)
        {
            var ft = new FormattedText(s ?? "", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, tf, size, b, 1.0);
            if (maxW > 0) { ft.MaxTextWidth = maxW; ft.MaxLineCount = 1; ft.Trimming = TextTrimming.CharacterEllipsis; }
            return ft;
        }

        public static Brush WireBrush
        {
            get
            {
                var a = ((SolidColorBrush)DemoUi.Accent).Color;
                return new SolidColorBrush(Color.FromRgb((byte)(a.R * .75 + 0x88 * .25), (byte)(a.G * .75 + 0x88 * .25), (byte)(a.B * .75 + 0x88 * .25)));
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(DemoUi.Hex("#1A1A1B"), null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (App?.Sol == null) return;
            var v = V;
            // lưới chấm
            var step = 20 * v.S;
            if (step > 4)
            {
                var dot = new DrawingBrush(new GeometryDrawing(DemoUi.Hex("#353538"), null, new EllipseGeometry(new Point(0, 0), 1, 1)))
                { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(v.X % step - step, v.Y % step - step, step, step), Viewbox = new Rect(-step / 2, -step / 2, step, step), ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
                dc.DrawRectangle(dot, null, new Rect(0, 0, ActualWidth, ActualHeight));
            }
            dc.PushTransform(new TranslateTransform(v.X, v.Y));
            dc.PushTransform(new ScaleTransform(v.S, v.S));

            var wire = WireBrush;
            foreach (var e in Fl.Edges)
            {
                var g = EdgeGeo(e); if (g == null) continue;
                var sel = App.SelEdge == e;
                var b = sel ? Brushes.White : wire;
                dc.DrawGeometry(null, new Pen(b, sel ? 2.2 : 1.6), g);
                var to = Fl.Node(e.To);
                Arrow(dc, new Point(to.X + NW / 2, to.Y - 6), Math.PI / 2, b);
            }
            if (_mode == Mode.Link && _linkFrom != null)
            {
                var a = new Point(_linkFrom.X + NW / 2, _linkFrom.Y + NH + 4);
                var g = new PathGeometry(new[] { new PathFigure(a, new[] { new BezierSegment(new Point(a.X, a.Y + 60), new Point(_tmp.X, _tmp.Y - 60), _tmp, true) }, false) });
                dc.DrawGeometry(null, new Pen(DemoUi.Accent, 1.6) { DashStyle = new DashStyle(new double[] { 3, 2.5 }, 0) }, g);
                Arrow(dc, _tmp, Math.PI / 2, DemoUi.Accent);
            }
            foreach (var n in Fl.Nodes) DrawNode(dc, n);
            dc.Pop(); dc.Pop();
        }

        private static void Arrow(DrawingContext dc, Point tip, double ang, Brush b)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(tip, true, true);
                c.LineTo(new Point(tip.X - 10 * Math.Cos(ang - .45), tip.Y - 10 * Math.Sin(ang - .45)), true, false);
                c.LineTo(new Point(tip.X - 10 * Math.Cos(ang + .45), tip.Y - 10 * Math.Sin(ang + .45)), true, false);
            }
            dc.DrawGeometry(b, null, g);
        }

        private void DrawNode(DrawingContext dc, DNode n)
        {
            var t = DemoCatalog.Tool[n.K];
            var r = new Rect(n.X, n.Y, NW, NH);
            if (!n.Enabled) dc.PushOpacity(.45);
            Brush border = n.St == DStatus.Ok ? DemoUi.Ok : n.St == DStatus.Ng ? DemoUi.Ng : n.St == DStatus.Run ? DemoUi.Accent : DemoUi.Hex("#55555C");
            if (n.St == DStatus.Run)
            {
                var k = _pulse < 1 ? _pulse : 2 - _pulse;
                var glow = new Rect(r.X - 1 - 3 * k, r.Y - 1 - 3 * k, r.Width + 2 + 6 * k, r.Height + 2 + 6 * k);
                dc.DrawRoundedRectangle(null, new Pen(DemoUi.AccentSoft, 1 + 3 * k), glow, 6, 6);
            }
            // bóng
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(90, 0, 0, 0)), null, new Rect(r.X, r.Y + 2, r.Width, r.Height), 4, 4);
            dc.DrawRoundedRectangle(DemoUi.Hex("#38383D"), null, r, 4, 4);
            // khối icon
            var iconBg = n.St == DStatus.Ok ? DemoUi.Ok : n.St == DStatus.Ng ? DemoUi.Ng : n.St == DStatus.Run ? DemoUi.Accent : DemoUi.Hex("#4A4A52");
            dc.PushClip(new RectangleGeometry(r, 4, 4));
            dc.DrawRectangle(iconBg, null, new Rect(r.X, r.Y, 32, NH));
            dc.Pop();
            if (Application.Current.TryFindResource("Ic." + t.I) is Geometry ig)
            {
                var col = n.St == DStatus.Idle ? t.G.Brush : Brushes.White;
                dc.PushTransform(new TranslateTransform(r.X + 16 - 8.5, r.Y + 17 - 8.5));
                dc.PushTransform(new ScaleTransform(17 / 24.0, 17 / 24.0));
                dc.DrawGeometry(null, new Pen(col, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, ig);
                if (Application.Current.TryFindResource("Ic." + t.I + ".f") is Geometry fg) dc.DrawGeometry(col, null, fg);
                dc.Pop(); dc.Pop();
            }
            dc.DrawRoundedRectangle(null, new Pen(border, 1), new Rect(r.X + .5, r.Y + .5, r.Width - 1, r.Height - 1), 4, 4);
            // chữ
            var time = n.Res != null && n.St != DStatus.Run ? n.Res.Ms.ToString("0.00", CultureInfo.InvariantCulture) : "";
            var tft = Ft(time, TfM, 10.5, n.St == DStatus.Ok ? DemoUi.Ok : n.St == DStatus.Ng ? DemoUi.Ng : DemoUi.Muted);
            var x = r.X + 40;
            var no = Ft(n.No.ToString(), Tf, 12, DemoUi.Muted);
            dc.DrawText(no, new Point(x, r.Y + (NH - no.Height) / 2)); x += no.Width + 6;
            var name = Ft(n.Name, TfB, 12, DemoUi.Hex("#EEEEEE"), Math.Max(10, r.Right - x - tft.Width - 12));
            dc.DrawText(name, new Point(x, r.Y + (NH - name.Height) / 2));
            if (time.Length > 0) dc.DrawText(tft, new Point(r.Right - 7 - tft.Width, r.Y + (NH - tft.Height) / 2));
            // chọn
            if (App.Sel == n) dc.DrawRoundedRectangle(null, new Pen(DemoUi.Accent, 2), new Rect(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), 6, 6);
            // cổng
            var linking = _mode == Mode.Link;
            Port(dc, new Point(r.X + NW / 2, r.Y - 1), linking ? DemoUi.AccentSoft : DemoUi.Hex("#1E1E1E"), linking ? DemoUi.Accent : DemoUi.Hex("#8A8A92"), linking ? 6.5 : 5);
            var hover = _hoverOut == n;
            Port(dc, new Point(r.X + NW / 2, r.Bottom + 1), hover ? DemoUi.Accent : DemoUi.Hex("#1E1E1E"), hover ? DemoUi.Accent : DemoUi.Hex("#8A8A92"), hover ? 6.5 : 5);
            if (!n.Enabled) dc.Pop();
        }

        private static void Port(DrawingContext dc, Point c, Brush fill, Brush stroke, double r) => dc.DrawEllipse(fill, new Pen(stroke, 1.5), c, r, r);
    }

    /// <summary>Bản đồ thu nhỏ (vùng 9): bấm / kéo để di chuyển khung nhìn.</summary>
    public sealed class DemoMinimap : FrameworkElement
    {
        public DemoApp App;
        private double _s = 1, _ox, _oy;
        private bool _drag;

        public DemoMinimap() { Cursor = Cursors.Hand; ClipToBounds = true; }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(235, 24, 24, 26)), new Pen(DemoUi.Line2, 1), new Rect(0, 0, ActualWidth, ActualHeight));
            var cv = App?.Canvas; if (cv == null || App.Sol == null) return;
            var fl = App.Sol.F; var v = fl.View; if (v == null) return;
            var vw = new Rect(-v.X / v.S, -v.Y / v.S, cv.ActualWidth / v.S, cv.ActualHeight / v.S);
            var b = vw;
            foreach (var n in fl.Nodes) b.Union(new Rect(n.X - 20, n.Y - 20, DemoFlowCanvas.NW + 40, DemoFlowCanvas.NH + 40));
            _s = Math.Min(ActualWidth / b.Width, ActualHeight / b.Height);
            _ox = (ActualWidth - b.Width * _s) / 2 - b.X * _s; _oy = (ActualHeight - b.Height * _s) / 2 - b.Y * _s;
            foreach (var n in fl.Nodes)
            {
                var c = n.St == DStatus.Ok ? DemoUi.Hex("#2ecc71") : n.St == DStatus.Ng ? DemoUi.Hex("#ff4d4f") : App.Sel == n ? DemoUi.Hex("#dddddd") : DemoUi.Hex("#6a6a72");
                dc.DrawRectangle(c, null, new Rect(n.X * _s + _ox, n.Y * _s + _oy, Math.Max(3, DemoFlowCanvas.NW * _s), Math.Max(2, DemoFlowCanvas.NH * _s)));
            }
            dc.DrawRectangle(null, new Pen(DemoUi.Accent, 1.5), new Rect(vw.X * _s + _ox, vw.Y * _s + _oy, vw.Width * _s, vw.Height * _s));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { _drag = true; CaptureMouse(); Go(e.GetPosition(this)); e.Handled = true; }
        protected override void OnMouseMove(MouseEventArgs e) { if (_drag) Go(e.GetPosition(this)); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { _drag = false; ReleaseMouseCapture(); }

        private void Go(Point p)
        {
            var cv = App?.Canvas; if (cv == null || _s <= 0) return;
            var v = App.Sol.F.View; if (v == null) return;
            double wx = (p.X - _ox) / _s, wy = (p.Y - _oy) / _s;
            v.X = cv.ActualWidth / 2 - wx * v.S; v.Y = cv.ActualHeight / 2 - wy * v.S;
            cv.InvalidateVisual(); InvalidateVisual(); App.OnViewChanged();
        }
    }
}
