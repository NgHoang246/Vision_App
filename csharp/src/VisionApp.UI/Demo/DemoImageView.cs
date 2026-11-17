using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace VisionApp.UI.Demo
{
    /// <summary>Đối tượng có ROI sửa được trên khung ảnh (module hoặc vùng mẫu).</summary>
    public interface IDRoiHolder { DRoi Roi { get; set; } string RoiMode { get; } string RoiName { get; } }

    public sealed class NodeRoi : IDRoiHolder
    {
        public NodeRoi(DNode n) { Node = n; }
        public DNode Node { get; }
        public DRoi Roi { get => Node.Roi; set => Node.Roi = value; }
        public string RoiMode => Node.RoiMode;
        public string RoiName => Node.Name;
    }

    /// <summary>
    /// Khung ảnh (chép từ demo): zoom con lăn, kéo nền / chuột giữa để di chuyển, bấm đúp vừa khung;
    /// vẽ / di chuyển / đổi cỡ ROI (chữ nhật hoặc tròn); vẽ kết quả chồng lên ảnh.
    /// </summary>
    public sealed class DemoImageView : FrameworkElement
    {
        public Func<IEnumerable<DShape>> GetOverlays = () => Enumerable.Empty<DShape>();
        public Func<IDRoiHolder> GetRoiNode = () => null;
        public Action<int, int, (byte R, byte G, byte B)?> OnInfo;
        public Action<double> OnZoom;
        public Action<string, string> OnTool;
        public Action OnRoi;
        public Action<IDRoiHolder, DRoi> OnRoiDone;
        /// <summary>Được sửa ROI không (null: luôn được). Không được thì kéo trên ảnh chỉ di chuyển ảnh.</summary>
        public Func<bool> CanEditRoi;
        private bool RoiEditable => CanEditRoi == null || CanEditRoi();

        public double S = 1, Ox, Oy;
        public string Tool = "pointer", NewShape = "rect";
        public bool ShowOv = true;
        private bool _zoomed;
        private Drag _drag;

        private sealed class Drag { public string K; public Point S0; public double Ox, Oy; public Point A, B; public object H; public Point St; public DRoi R0; public IDRoiHolder N; }

        public DemoImageView()
        {
            ClipToBounds = true; Focusable = true;
            SizeChanged += (_, __) => { if (!_zoomed) Fit(); else InvalidateVisual(); };
        }

        private static Brush Res(string key, string fallback) =>
            Application.Current?.TryFindResource(key) as Brush ?? (Brush)new BrushConverter().ConvertFromString(fallback);

        public void Fit()
        {
            _zoomed = false;
            if (ActualWidth <= 0 || ActualHeight <= 0) return;
            S = Math.Min(ActualWidth / DemoFrame.W, ActualHeight / DemoFrame.H) * .97;
            Ox = (ActualWidth - DemoFrame.W * S) / 2; Oy = (ActualHeight - DemoFrame.H * S) / 2;
            Changed();
        }
        public void One() => ZoomAt(ActualWidth / 2, ActualHeight / 2, 1 / S);
        public void ZoomAt(double px, double py, double k)
        {
            var ns = Math.Max(.05, Math.Min(20, S * k));
            Ox = px - (px - Ox) * ns / S; Oy = py - (py - Oy) * ns / S; S = ns; _zoomed = true; Changed();
        }
        private void Changed() { InvalidateVisual(); OnZoom?.Invoke(S); }
        public void Redraw() => InvalidateVisual();

        public Point ToImg(Point p) => new Point((p.X - Ox) / S, (p.Y - Oy) / S);
        public Point ToScr(double x, double y) => new Point(x * S + Ox, y * S + Oy);

        private IDRoiHolder RoiNode() { var n = GetRoiNode(); return n != null && n.RoiMode != "inherit" ? n : null; }

        public void SetTool(string t, string shape = null)
        {
            Tool = t; if (shape != null) NewShape = shape;
            Cursor = t == "roi" ? Cursors.Cross : t == "pan" ? Cursors.Hand : Cursors.Arrow;
            OnTool?.Invoke(t, NewShape);
        }

        // ---- vùng loại trừ (đa giác) ----
        /// <summary>Vẽ xong một đa giác vùng loại trừ (tọa độ ảnh).</summary>
        public Action<List<Point>> OnPolyDone;
        /// <summary>Vùng loại trừ của module đang sửa (vẽ nét đứt đỏ).</summary>
        public Func<IEnumerable<IList<Point>>> GetMasks = () => Enumerable.Empty<IList<Point>>();
        private readonly List<Point> _poly = new List<Point>();
        private Point? _polyHover;
        public const int MaxPolyVertices = 32;

        private void FinishPoly()
        {
            var pts = _poly.ToList(); _poly.Clear(); _polyHover = null;
            SetTool("pointer"); InvalidateVisual();
            if (pts.Count >= 3) OnPolyDone?.Invoke(pts); else DemoApp.Toast("Vùng loại trừ cần ít nhất 3 đỉnh");
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Tool == "poly" && e.Key == Key.Escape) { _poly.Clear(); _polyHover = null; SetTool("pointer"); InvalidateVisual(); e.Handled = true; return; }
            if (Tool == "poly" && e.Key == Key.Enter) { FinishPoly(); e.Handled = true; return; }
            base.OnKeyDown(e);
        }

        // ---- ROI chữ nhật xoay: điểm ↔ hệ tọa độ riêng của ROI (gốc ở tâm, trục theo góc A) ----
        private static Point Center(DRoi r) => new Point(r.X + r.W / 2.0, r.Y + r.H / 2.0);
        private static double Rad(DRoi r) => r.Shape == "circle" ? 0 : r.A * Math.PI / 180;
        private static Point ToLocal(DRoi r, Point img)
        {
            var c = Center(r); double t = -Rad(r), dx = img.X - c.X, dy = img.Y - c.Y;
            return new Point(dx * Math.Cos(t) - dy * Math.Sin(t), dx * Math.Sin(t) + dy * Math.Cos(t));
        }
        private static Point FromLocal(DRoi r, Point l)
        {
            var c = Center(r); var t = Rad(r);
            return new Point(c.X + l.X * Math.Cos(t) - l.Y * Math.Sin(t), c.Y + l.X * Math.Sin(t) + l.Y * Math.Cos(t));
        }
        /// <summary>Tay nắm xoay: phía trên cạnh trên, cách 24 px màn hình.</summary>
        private Point RotHandle(DRoi r) => FromLocal(r, new Point(0, -r.H / 2.0 - 24 / S));

        private object HitRoi(Point p)
        {
            var n = RoiNode(); if (n?.Roi == null) return null;
            var r = n.Roi;
            if (r.Shape != "circle") { var h = ToScr(RotHandle(r).X, RotHandle(r).Y); if (Math.Abs(p.X - h.X) < 8 && Math.Abs(p.Y - h.Y) < 8) return "rot"; }
            var corners = new[] { new Point(-r.W / 2.0, -r.H / 2.0), new Point(r.W / 2.0, -r.H / 2.0), new Point(r.W / 2.0, r.H / 2.0), new Point(-r.W / 2.0, r.H / 2.0) };
            for (var i = 0; i < 4; i++) { var w = FromLocal(r, corners[i]); var c = ToScr(w.X, w.Y); if (Math.Abs(p.X - c.X) < 7 && Math.Abs(p.Y - c.Y) < 7) return i; }
            var l = ToLocal(r, ToImg(p));
            return Math.Abs(l.X) <= r.W / 2.0 && Math.Abs(l.Y) <= r.H / 2.0 ? "move" : null;
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            var p = e.GetPosition(this); ZoomAt(p.X, p.Y, e.Delta > 0 ? 1.15 : 1 / 1.15); e.Handled = true;
        }

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            Focus();
            var p = e.GetPosition(this);
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2 && Tool == "pointer") { Fit(); return; }
            if (Tool == "poly" && (e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Right))
            {
                // Bấm trái thêm đỉnh; bấm đúp / chuột phải / Enter kết thúc; Esc hủy
                if (e.ChangedButton == MouseButton.Right || e.ClickCount == 2) { FinishPoly(); e.Handled = true; return; }
                var q = ToImg(p);
                _poly.Add(new Point(Math.Max(0, Math.Min(DemoFrame.W, q.X)), Math.Max(0, Math.Min(DemoFrame.H, q.Y))));
                if (_poly.Count >= MaxPolyVertices) FinishPoly();
                InvalidateVisual(); e.Handled = true; return;
            }
            var n = RoiNode();
            Drag d = null;
            var pan = new Drag { K = "pan", S0 = p, Ox = Ox, Oy = Oy };
            if (e.ChangedButton == MouseButton.Middle || e.ChangedButton == MouseButton.Right || Tool == "pan") d = pan;
            else if (e.ChangedButton == MouseButton.Left && Tool == "roi")
            {
                if (n == null) { DemoApp.Toast("Chọn một module có ROI (và đang ở chế độ Vẽ) trước"); return; }
                if (!RoiEditable) { DemoApp.Toast(DemoApp.I?.ReadOnlyReason ?? "Chỉ xem"); SetTool("pointer"); return; }
                var a = ToImg(p); d = new Drag { K = "new", A = a, B = a, N = n };
            }
            else if (e.ChangedButton == MouseButton.Left)
            {
                var h = RoiEditable ? HitRoi(p) : null;
                d = h != null ? new Drag { K = "roi", H = h, St = ToImg(p), R0 = n.Roi.Clone(), N = n } : pan;
            }
            if (d == null) return;
            _drag = d; CaptureMouse();
            if (d.K == "pan") Cursor = Cursors.SizeAll;
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var p = e.GetPosition(this);
            var d = _drag;
            if (d == null)
            {
                if (Tool == "poly" && _poly.Count > 0) { _polyHover = ToImg(p); InvalidateVisual(); }
                if (Tool == "pointer")
                {
                    var h = RoiEditable ? HitRoi(p) : null;
                    Cursor = h as string == "move" ? Cursors.SizeAll : h as string == "rot" ? Cursors.Hand : h is int i ? (i == 0 || i == 2 ? Cursors.SizeNWSE : Cursors.SizeNESW) : Cursors.Arrow;
                }
                var a = ToImg(p);
                if (a.X >= 0 && a.Y >= 0 && a.X < DemoFrame.W && a.Y < DemoFrame.H) OnInfo?.Invoke((int)a.X, (int)a.Y, DemoFrame.Pixel((int)a.X, (int)a.Y));
                else OnInfo?.Invoke(0, 0, null);
                return;
            }
            if (d.K == "pan") { Ox = d.Ox + p.X - d.S0.X; Oy = d.Oy + p.Y - d.S0.Y; _zoomed = true; }
            else if (d.K == "new") { var b = ToImg(p); d.B = new Point(Math.Max(0, Math.Min(DemoFrame.W, b.X)), Math.Max(0, Math.Min(DemoFrame.H, b.Y))); }
            else
            {
                var q = ToImg(p); double dx = q.X - d.St.X, dy = q.Y - d.St.Y; var r = d.R0;
                if (d.H as string == "rot")
                {
                    var c = Center(r);
                    var a = Math.Atan2(q.Y - c.Y, q.X - c.X) * 180 / Math.PI + 90;
                    if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) a = Math.Round(a / 15) * 15; // Shift: bước 15°
                    a = Math.Round(Math.IEEERemainder(a, 360), 1);
                    var nr = r.Clone(); nr.A = a; d.N.Roi = nr;
                }
                else if (d.H as string == "move")
                {
                    var c = Center(r);
                    var mx = Math.Max(-c.X, Math.Min(DemoFrame.W - c.X, dx)); var my = Math.Max(-c.Y, Math.Min(DemoFrame.H - c.Y, dy));
                    var nr = r.Clone(); nr.X = (int)Math.Round(r.X + mx); nr.Y = (int)Math.Round(r.Y + my); d.N.Roi = nr;
                }
                else
                {
                    // Kéo góc trong hệ tọa độ riêng của ROI (đúng cả khi xoay); tâm mới đổi về tọa độ ảnh
                    var hi = (int)d.H;
                    Point ls = ToLocal(r, d.St), lq = ToLocal(r, q);
                    double ldx = lq.X - ls.X, ldy = lq.Y - ls.Y;
                    double x1 = -r.W / 2.0, y1 = -r.H / 2.0, x2 = r.W / 2.0, y2 = r.H / 2.0;
                    if (hi == 0 || hi == 3) x1 += ldx; else x2 += ldx;
                    if (hi < 2) y1 += ldy; else y2 += ldy;
                    var c = FromLocal(r, new Point((x1 + x2) / 2, (y1 + y2) / 2));
                    double w = Math.Abs(x2 - x1), h = Math.Abs(y2 - y1);
                    d.N.Roi = new DRoi((int)Math.Round(c.X - w / 2), (int)Math.Round(c.Y - h / 2), (int)Math.Round(w), (int)Math.Round(h), r.Shape) { A = r.A };
                }
                OnRoi?.Invoke();
            }
            InvalidateVisual();
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            var d = _drag; if (d == null) return;
            _drag = null; ReleaseMouseCapture();
            if (d.K == "roi") OnRoiDone?.Invoke(d.N, d.R0);
            if (d.K == "new")
            {
                var r = Norm(d.A.X, d.A.Y, d.B.X, d.B.Y, NewShape);
                if (r.W > 4 && r.H > 4) { var old = d.N.Roi?.Clone(); d.N.Roi = r; OnRoi?.Invoke(); OnRoiDone?.Invoke(d.N, old); }
                Tool = "pointer";
            }
            SetTool(Tool);
            InvalidateVisual();
        }

        public static DRoi Norm(double x1, double y1, double x2, double y2, string shape) =>
            new DRoi((int)Math.Round(Math.Min(x1, x2)), (int)Math.Round(Math.Min(y1, y2)), (int)Math.Round(Math.Abs(x2 - x1)), (int)Math.Round(Math.Abs(y2 - y1)), shape ?? "rect");

        // ---------------- vẽ ----------------

        private static readonly Typeface Tf = new Typeface("Segoe UI");
        private static Brush ColorOf(string c) => c == "ng" ? DemoUi.Hex("#ff4d4f") : c == "info" ? DemoUi.Hex("#ffd54f") : c == "blue" ? DemoUi.Hex("#4f8cff") : DemoUi.Hex("#2ecc71");

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(DemoUi.Hex("#141414"), null, new Rect(0, 0, ActualWidth, ActualHeight));
            var img = DemoFrame.Image;
            if (img != null)
            {
                RenderOptions.SetBitmapScalingMode(this, S < 2 ? BitmapScalingMode.HighQuality : BitmapScalingMode.NearestNeighbor);
                dc.DrawImage(img, new Rect(Ox, Oy, DemoFrame.W * S, DemoFrame.H * S));
            }
            if (ShowOv) foreach (var o in GetOverlays()) Shape(dc, o);
            var red = DemoUi.Hex("#ff4d4f");
            var maskPen = new Pen(red, 1.4) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
            var maskFill = new SolidColorBrush(Color.FromArgb(40, 255, 77, 79));
            foreach (var m in GetMasks()) PolyLine(dc, m, maskPen, maskFill, true);
            if (_poly.Count > 0)
            {
                var pts = _polyHover != null ? _poly.Concat(new[] { _polyHover.Value }).ToList() : _poly;
                PolyLine(dc, pts, maskPen, maskFill, false);
                foreach (var v in _poly) { var c = ToScr(v.X, v.Y); dc.DrawRectangle(red, null, new Rect(c.X - 3, c.Y - 3, 6, 6)); }
                var a0 = ToScr(_poly[0].X, _poly[0].Y);
                Label(dc, $"Vùng loại trừ · {_poly.Count}/{MaxPolyVertices} đỉnh · bấm đúp / chuột phải để xong, Esc hủy", a0.X, a0.Y - 6, red);
            }
            var n = RoiNode();
            if (n?.Roi != null) RoiRect(dc, n.Roi, n.RoiName, true);
            if (_drag?.K == "new") RoiRect(dc, Norm(_drag.A.X, _drag.A.Y, _drag.B.X, _drag.B.Y, NewShape), "ROI mới", false);
        }

        private void PolyLine(DrawingContext dc, IList<Point> pts, Pen pen, Brush fill, bool closed)
        {
            if (pts.Count < 2) return;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(ToScr(pts[0].X, pts[0].Y), closed, closed);
                foreach (var p in pts.Skip(1)) c.LineTo(ToScr(p.X, p.Y), true, false);
            }
            dc.DrawGeometry(closed ? fill : null, pen, g);
        }

        private void RoiRect(DrawingContext dc, DRoi r, string label, bool handles)
        {
            var a = ToScr(r.X, r.Y); double w = r.W * S, h = r.H * S;
            var ac = DemoUi.Accent;
            var pen = new Pen(ac, 1.3) { DashStyle = new DashStyle(new double[] { 6 / 1.3, 4 / 1.3 }, 0) };
            var rect = new Rect(a.X, a.Y, w, h);
            var rot = r.Shape != "circle" && Math.Abs(r.A) > 1e-6;
            if (rot) dc.PushTransform(new RotateTransform(r.A, a.X + w / 2, a.Y + h / 2));
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(15, ((SolidColorBrush)ac).Color.R, ((SolidColorBrush)ac).Color.G, ((SolidColorBrush)ac).Color.B)), null, rect);
            if (r.Shape == "circle")
            {
                dc.DrawEllipse(null, pen, new Point(a.X + w / 2, a.Y + h / 2), w / 2, h / 2);
                dc.PushOpacity(.35); dc.DrawRectangle(null, new Pen(ac, 1), rect); dc.Pop();
            }
            else dc.DrawRectangle(null, pen, rect);
            if (handles) foreach (var p in new[] { rect.TopLeft, rect.TopRight, rect.BottomRight, rect.BottomLeft }) dc.DrawRectangle(ac, null, new Rect(p.X - 3.5, p.Y - 3.5, 7, 7));
            if (handles && r.Shape != "circle")
            {
                // Tay nắm xoay (kéo để xoay ROI, giữ Shift: bước 15°) và mũi tên chiều X của ROI
                var top = new Point(rect.X + w / 2, rect.Y);
                dc.DrawLine(new Pen(ac, 1), top, new Point(top.X, top.Y - 24));
                dc.DrawEllipse(null, new Pen(ac, 1.6), new Point(top.X, top.Y - 24), 5, 5);
                var mid = new Point(rect.X + w / 2, rect.Y + h / 2);
                var arrow = new Pen(ac, 1.2);
                dc.DrawLine(arrow, mid, new Point(mid.X + Math.Min(40, w / 3), mid.Y));
                dc.DrawLine(arrow, new Point(mid.X + Math.Min(40, w / 3), mid.Y), new Point(mid.X + Math.Min(40, w / 3) - 6, mid.Y - 4));
                dc.DrawLine(arrow, new Point(mid.X + Math.Min(40, w / 3), mid.Y), new Point(mid.X + Math.Min(40, w / 3) - 6, mid.Y + 4));
            }
            if (rot) dc.Pop();
            Label(dc, "ROI · " + label + (rot ? $" · {r.A:0.#}°" : ""), a.X, a.Y - 4, ac);
        }

        private void Label(DrawingContext dc, string s, double a, double b, Brush col)
        {
            var ft = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Tf, 12, col, 1.0);
            dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(166, 0, 0, 0)), null, new Rect(a, b - 15, ft.Width + 8, 16));
            dc.DrawText(ft, new Point(a + 4, b - 15 + (16 - ft.Height) / 2));
        }

        private void Shape(DrawingContext dc, DShape o)
        {
            var col = ColorOf(o.C);
            var pen = new Pen(col, 1.6);
            switch (o.T)
            {
                case "poly":
                {
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        c.BeginFigure(ToScr(o.Pts[0].X, o.Pts[0].Y), false, true);
                        foreach (var p in o.Pts.Skip(1)) c.LineTo(ToScr(p.X, p.Y), true, false);
                    }
                    dc.DrawGeometry(null, pen, g);
                    break;
                }
                case "circle": dc.DrawEllipse(null, pen, ToScr(o.X, o.Y), o.R * S, o.R * S); break;
                case "cross":
                {
                    var c = ToScr(o.X, o.Y); var k = o.Size > 0 ? o.Size : 8;
                    dc.DrawLine(pen, new Point(c.X - k, c.Y), new Point(c.X + k, c.Y)); dc.DrawLine(pen, new Point(c.X, c.Y - k), new Point(c.X, c.Y + k));
                    break;
                }
                case "line":
                {
                    Point a = ToScr(o.X1, o.Y1), b = ToScr(o.X2, o.Y2);
                    dc.DrawLine(pen, a, b);
                    if (o.Arrow)
                    {
                        var t = Math.Atan2(b.Y - a.Y, b.X - a.X);
                        void Head(Point p, double s)
                        {
                            var g = new StreamGeometry();
                            using (var c = g.Open())
                            {
                                c.BeginFigure(p, true, true);
                                c.LineTo(new Point(p.X - s * 9 * Math.Cos(t - .4), p.Y - s * 9 * Math.Sin(t - .4)), true, false);
                                c.LineTo(new Point(p.X - s * 9 * Math.Cos(t + .4), p.Y - s * 9 * Math.Sin(t + .4)), true, false);
                            }
                            dc.DrawGeometry(col, null, g);
                        }
                        Head(b, 1); if (o.Both) Head(a, -1);
                    }
                    break;
                }
                case "pts":
                    foreach (var p in o.Pts) { var c = ToScr(p.X, p.Y); dc.DrawLine(pen, new Point(c.X - 3, c.Y), new Point(c.X + 3, c.Y)); dc.DrawLine(pen, new Point(c.X, c.Y - 3), new Point(c.X, c.Y + 3)); }
                    break;
                case "text": { var c = ToScr(o.X, o.Y); Label(dc, o.S, c.X, c.Y, col); break; }
            }
        }
    }
}
