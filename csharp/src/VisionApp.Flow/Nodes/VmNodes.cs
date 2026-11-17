using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Vm;

namespace VisionApp.Flow.Nodes
{
    // Module của giao diện kiểu VisionMaster chạy ngay trong app (không cần thư viện xử lý ảnh):
    // tạo hình học, tính toán, hiệu chuẩn theo điểm, logic, giao tiếp. Khóa trùng khóa module trong DemoCatalog.

    /// <summary>Khung chung cho module của app: khai báo gọn khóa / nhãn / cổng / tham số.</summary>
    public abstract class AppNode : NodeType
    {
        private readonly string _key, _cat, _label, _icon;
        protected AppNode(string key, string category, string label, string icon) { _key = key; _cat = category; _label = label; _icon = icon; }
        public override string Key => _key;
        public override string Category => _cat;
        public override string Label => _label;
        public override string Icon => _icon;
        public override string ToolName => "Trong app";

        protected static PortSpec In(string id, string label, PortType t, bool optional = false) => new PortSpec(id, label, t, optional);
        protected static PortSpec Out(string id, string label, PortType t) => new PortSpec(id, label, t);
        protected static ParamSpec Num(string id, string label, string def, string unit = null) => new ParamSpec(id, label, ParamKind.Number, def, unit);
        protected static ParamSpec Txt(string id, string label, string def) => new ParamSpec(id, label, ParamKind.Text, def);
        protected static ParamSpec Pick(string id, string label, params string[] options) => new ParamSpec(id, label, ParamKind.Choice, options[0], null, options);

        protected static NodeResult Err(string msg) => NodeResult.Of(NodeStatus.Error, msg);
        protected static string N(double v) => Fmt.N(v);
        protected static string S(object v) => v is double d ? Fmt.N(d) : v is bool b ? (b ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        protected static OverlayGraphic Cross(double x, double y, GraphicColor c) => new OverlayGraphic { Kind = GraphicKind.Cross, Points = { new PointD(x, y) }, Color = c };
        protected static OverlayGraphic Seg(PointD a, PointD b, GraphicColor c) => new OverlayGraphic { Kind = GraphicKind.Line, Points = { a, b }, Color = c };
        protected static OverlayGraphic Tag(string text, GraphicColor c) => new OverlayGraphic { Kind = GraphicKind.Label, Text = text, Color = c };

        /// <summary>Vòng tròn vẽ bằng đa giác 48 cạnh.</summary>
        protected static OverlayGraphic Ring(double cx, double cy, double r, GraphicColor c) => new OverlayGraphic
        {
            Kind = GraphicKind.Polygon, Color = c,
            Points = Enumerable.Range(0, 48).Select(i => new PointD(cx + r * Math.Cos(i * Math.PI / 24), cy + r * Math.Sin(i * Math.PI / 24))).ToList(),
        };

        /// <summary>Đoạn dài biểu diễn đường thẳng vô hạn quanh điểm gốc.</summary>
        protected static OverlayGraphic LineOf(LineG l, GraphicColor c, double half = 600) => Seg(
            new PointD(l.X - half * Math.Cos(l.AngleRad), l.Y - half * Math.Sin(l.AngleRad)),
            new PointD(l.X + half * Math.Cos(l.AngleRad), l.Y + half * Math.Sin(l.AngleRad)), c);

        /// <summary>Các điểm ở những cổng đã nối (bỏ cổng trống).</summary>
        protected static List<PointG> Points(NodeContext ctx, params string[] ports) =>
            ports.Select(p => GeometryMath.AsPoint(ctx.In(p))).Where(p => p != null).ToList();

        /// <summary>Vị trí + góc (độ) từ Pose của PatMax (thật: CogTransform2DLinear; giả lập: Pose) hoặc từ điểm / tâm đường tròn.</summary>
        public static (double X, double Y, double AngleDeg)? PoseOf(object v)
        {
            switch (v)
            {
                case null: return null;
                case Simulated.Pose p: return (p.X, p.Y, p.AngleDeg);
                case LineG l: return (l.X, l.Y, l.AngleDeg);
            }
            var g = GeometryMath.AsPoint(v);
            if (g != null) return (g.X, g.Y, 0);
            var t = v.GetType();
            var tx = t.GetProperty("TranslationX"); var ty = t.GetProperty("TranslationY"); var rot = t.GetProperty("Rotation");
            if (tx == null || ty == null) return null;
            return (Convert.ToDouble(tx.GetValue(v)), Convert.ToDouble(ty.GetValue(v)), rot == null ? 0 : Convert.ToDouble(rot.GetValue(v)) * 180 / Math.PI);
        }
    }

    // ================= Tạo hình học =================

    /// <summary>Khớp đường tròn (bình phương tối thiểu) qua 3–6 điểm lấy từ các module khác.</summary>
    public sealed class CircleFitNode : AppNode
    {
        public CircleFitNode() : base("circlefit", "Tạo hình học", "Khớp đường tròn", "◯") { }
        private static readonly string[] Ports = { "p1", "p2", "p3", "p4", "p5", "p6" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select((p, i) => In(p, "Điểm " + (i + 1), PortType.Geometry, i >= 3)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("circle", "Đường tròn", PortType.Geometry), Out("r", "Bán kính", PortType.Number),
            Out("cx", "Tâm X", PortType.Number), Out("cy", "Tâm Y", PortType.Number), Out("err", "Sai số khớp", PortType.Number),
        };
        public override string Describe(FlowNode n) => "Từ 3–6 điểm";

        /// <summary>Khớp đường tròn đại số (Kåsa). null nếu các điểm thẳng hàng.</summary>
        public static CircleG Fit(IList<PointG> pts, out double rms)
        {
            rms = 0;
            if (pts.Count < 3) return null;
            double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y);
            double suu = 0, suv = 0, svv = 0, suuu = 0, svvv = 0, suvv = 0, svuu = 0;
            foreach (var p in pts)
            {
                double u = p.X - mx, v = p.Y - my;
                suu += u * u; suv += u * v; svv += v * v; suuu += u * u * u; svvv += v * v * v; suvv += u * v * v; svuu += v * u * u;
            }
            var det = suu * svv - suv * suv;
            if (Math.Abs(det) < 1e-9) return null;
            double bu = (suuu + suvv) / 2, bv = (svvv + svuu) / 2;
            double uc = (bu * svv - bv * suv) / det, vc = (suu * bv - suv * bu) / det;
            var r = Math.Sqrt(uc * uc + vc * vc + (suu + svv) / pts.Count);
            var c = new CircleG(mx + uc, my + vc, r);
            rms = Math.Sqrt(pts.Average(p => Math.Pow(Math.Sqrt((p.X - c.X) * (p.X - c.X) + (p.Y - c.Y) * (p.Y - c.Y)) - r, 2)));
            return c;
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var pts = Points(ctx, Ports);
            var c = Fit(pts, out var rms);
            if (c == null) return Err(pts.Count < 3 ? "Cần ít nhất 3 điểm" : "Các điểm thẳng hàng — không khớp được đường tròn");
            var res = NodeResult.Of(NodeStatus.Ok, $"Tâm ({N(c.X)}; {N(c.Y)}) · R {N(c.R)}", 0.05);
            res.Outputs["circle"] = c; res.Outputs["r"] = c.R; res.Outputs["cx"] = c.X; res.Outputs["cy"] = c.Y; res.Outputs["err"] = rms;
            res.Graphics.Add(Ring(c.X, c.Y, c.R, GraphicColor.Ok));
            res.Graphics.Add(Cross(c.X, c.Y, GraphicColor.Ok));
            foreach (var p in pts) res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Info));
            return res;
        }
    }

    /// <summary>Khớp đường thẳng qua 2–6 điểm.</summary>
    public sealed class LineFitNode : AppNode
    {
        public LineFitNode() : base("linefit", "Tạo hình học", "Khớp đường thẳng", "╱") { }
        private static readonly string[] Ports = { "p1", "p2", "p3", "p4", "p5", "p6" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select((p, i) => In(p, "Điểm " + (i + 1), PortType.Geometry, i >= 2)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("line", "Đường", PortType.Geometry), Out("ang", "Góc (°)", PortType.Number), Out("err", "Sai số khớp", PortType.Number),
        };
        public override string Describe(FlowNode n) => "Từ 2–6 điểm";

        /// <summary>Đường khớp theo hướng phương sai lớn nhất (bình phương tối thiểu vuông góc).</summary>
        public static LineG Fit(IList<PointG> pts, out double rms)
        {
            rms = 0;
            if (pts.Count < 2) return null;
            double mx = pts.Average(p => p.X), my = pts.Average(p => p.Y), sxx = 0, sxy = 0, syy = 0;
            foreach (var p in pts) { sxx += (p.X - mx) * (p.X - mx); sxy += (p.X - mx) * (p.Y - my); syy += (p.Y - my) * (p.Y - my); }
            if (sxx + syy < 1e-12) return null;
            var ang = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
            var l = new LineG(mx, my, ang);
            rms = Math.Sqrt(pts.Average(p => Math.Pow(GeometryMath.Distance(p, l), 2)));
            return l;
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var pts = Points(ctx, Ports);
            var l = Fit(pts, out var rms);
            if (l == null) return Err(pts.Count < 2 ? "Cần ít nhất 2 điểm" : "Các điểm trùng nhau");
            var res = NodeResult.Of(NodeStatus.Ok, $"Góc {N(l.AngleDeg)}° · sai số {N(rms)}", 0.05);
            res.Outputs["line"] = l; res.Outputs["ang"] = l.AngleDeg; res.Outputs["err"] = rms;
            res.Graphics.Add(LineOf(l, GraphicColor.Ok));
            foreach (var p in pts) res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Info));
            return res;
        }
    }

    /// <summary>Tạo điểm / đường / đường tròn từ số nhập tay hoặc từ giá trị của module khác.</summary>
    public sealed class GeoGenNode : AppNode
    {
        public GeoGenNode() : base("geogen", "Tạo hình học", "Tạo hình học", "✚") { }
        public const string KPoint = "Điểm", KLine = "Đường thẳng", KCircle = "Đường tròn";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            In("x", "X (thay tham số)", PortType.Number, true), In("y", "Y (thay tham số)", PortType.Number, true), In("v", "Góc / bán kính (thay tham số)", PortType.Number, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("geo", "Hình", PortType.Geometry) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Pick("kind", "Loại hình", KPoint, KLine, KCircle), Num("x", "X", "100", "px"), Num("y", "Y", "100", "px"), Num("v", "Góc (°) / bán kính", "0"),
        };
        public override string Describe(FlowNode n) => ParamDisplay(n, "kind");

        public override NodeResult Execute(NodeContext ctx)
        {
            double V(string id) => Fmt.D(ctx.In(id)) ?? ctx.Number(id);
            double x = V("x"), y = V("y"), v = V("v");
            var kind = ctx.Text("kind");
            object geo; var res = new NodeResult { Status = NodeStatus.Ok, Ms = 0.02 };
            if (kind == KLine) { var l = new LineG(x, y, v * Math.PI / 180); geo = l; res.Graphics.Add(LineOf(l, GraphicColor.Info)); }
            else if (kind == KCircle)
            {
                if (v <= 0) return Err("Bán kính phải lớn hơn 0");
                geo = new CircleG(x, y, v); res.Graphics.Add(Ring(x, y, v, GraphicColor.Info));
            }
            else { geo = new PointG(x, y); res.Graphics.Add(Cross(x, y, GraphicColor.Info)); }
            res.Summary = geo.ToString();
            res.Outputs["geo"] = geo;
            return res;
        }
    }

    /// <summary>Giao điểm của hai đường thẳng (vd hai cạnh tìm được) — góc của chi tiết.</summary>
    public sealed class LineIntersectNode : AppNode
    {
        public LineIntersectNode() : base("edgex", "Định vị", "Giao điểm cạnh", "✕") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("a", "Đường 1", PortType.Geometry), In("b", "Đường 2", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("pt", "Giao điểm", PortType.Geometry), Out("x", "X", PortType.Number), Out("y", "Y", PortType.Number),
            Out("ang", "Góc giữa hai đường (°)", PortType.Number), Out("found", "Có giao điểm", PortType.Bool),
        };
        public override string Describe(FlowNode n) => "Hai đường → điểm";

        public static PointG Intersect(LineG a, LineG b)
        {
            double ax = Math.Cos(a.AngleRad), ay = Math.Sin(a.AngleRad), bx = Math.Cos(b.AngleRad), by = Math.Sin(b.AngleRad);
            var d = ax * by - ay * bx;
            if (Math.Abs(d) < 1e-9) return null;
            var t = ((b.X - a.X) * by - (b.Y - a.Y) * bx) / d;
            return new PointG(a.X + t * ax, a.Y + t * ay);
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("a") is LineG a) || !(ctx.In("b") is LineG b)) return Err("Hai đầu vào phải là đường thẳng (Tìm đường thẳng / Khớp đường thẳng)");
            var p = Intersect(a, b);
            var res = new NodeResult { Ms = 0.02, Status = p != null ? NodeStatus.Ok : NodeStatus.Ng };
            res.Outputs["found"] = p != null;
            res.Outputs["ang"] = GeometryMath.AngleDeg(a, b);
            if (p == null) { res.Summary = "Hai đường song song"; return res; }
            res.Outputs["pt"] = p; res.Outputs["x"] = p.X; res.Outputs["y"] = p.Y;
            res.Summary = $"({N(p.X)}; {N(p.Y)}) · góc {N(GeometryMath.AngleDeg(a, b))}°";
            res.Graphics.Add(LineOf(a, GraphicColor.Info)); res.Graphics.Add(LineOf(b, GraphicColor.Info)); res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    // ================= Tính toán =================

    /// <summary>Căn chỉnh 1 điểm: độ lệch vị trí / góc của chi tiết so với vị trí chuẩn (cho robot / bàn XYθ bù).</summary>
    public sealed class AlignNode : AppNode
    {
        public AlignNode() : base("align", "Tính toán", "Căn chỉnh 1 điểm", "⌖") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("pose", "Vị trí hiện tại (Pose)", PortType.Pose), In("cal", "Hiệu chuẩn (đổi sang mm)", PortType.Calib, true) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("dx", "Lệch X", PortType.Number), Out("dy", "Lệch Y", PortType.Number), Out("da", "Lệch góc (°)", PortType.Number), Out("dist", "Độ lệch", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Num("refX", "Chuẩn X", "0"), Num("refY", "Chuẩn Y", "0"), Num("refA", "Chuẩn góc", "0", "°"),
            Num("tolXY", "Dung sai vị trí (0 = không kiểm)", "0"), Num("tolA", "Dung sai góc (0 = không kiểm)", "0", "°"),
        };
        public override string Describe(FlowNode n) => $"Chuẩn ({ParamDisplay(n, "refX")}; {ParamDisplay(n, "refY")}; {ParamDisplay(n, "refA")}°)";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = PoseOf(ctx.In("pose"));
            if (p == null) return Err("Đầu vào không phải Pose / điểm");
            double x = p.Value.X, y = p.Value.Y, rx = ctx.Number("refX"), ry = ctx.Number("refY");
            var unit = "px";
            if (ctx.In("cal") is CalibG cal)
            {
                var a = cal.Map(x, y); var b = cal.Map(rx, ry);
                x = a.X; y = a.Y; rx = b.X; ry = b.Y; unit = cal.Unit;
            }
            double dx = x - rx, dy = y - ry, da = p.Value.AngleDeg - ctx.Number("refA");
            while (da > 180) da -= 360; while (da < -180) da += 360;
            var dist = Math.Sqrt(dx * dx + dy * dy);
            double tolXY = ctx.Number("tolXY"), tolA = ctx.Number("tolA");
            var ng = (tolXY > 0 && dist > tolXY) || (tolA > 0 && Math.Abs(da) > tolA);
            var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, $"ΔX {N(dx)} · ΔY {N(dy)} {unit} · Δθ {N(da)}°", 0.02);
            res.Outputs["dx"] = dx; res.Outputs["dy"] = dy; res.Outputs["da"] = da; res.Outputs["dist"] = dist;
            res.Graphics.Add(Cross(ctx.Number("refX"), ctx.Number("refY"), GraphicColor.Muted));
            res.Graphics.Add(Seg(new PointD(ctx.Number("refX"), ctx.Number("refY")), new PointD(p.Value.X, p.Value.Y), ng ? GraphicColor.Ng : GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>
    /// Tính tâm xoay: gom vị trí của cùng một dấu qua các lần chạy (mỗi lần xoay bàn một góc) rồi khớp đường tròn;
    /// tâm đường tròn là tâm xoay. Đủ số điểm thì xuất tâm; lần chạy kế tiếp bắt đầu bộ điểm mới.
    /// </summary>
    public sealed class RotCenterNode : AppNode
    {
        public RotCenterNode() : base("rotc", "Tính toán", "Tính tâm xoay", "⟳") { }
        private static readonly ConcurrentDictionary<string, List<PointG>> Buf = new ConcurrentDictionary<string, List<PointG>>();
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("pt", "Vị trí dấu (mỗi lần xoay)", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("center", "Tâm xoay", PortType.Geometry), Out("cx", "Tâm X", PortType.Number), Out("cy", "Tâm Y", PortType.Number),
            Out("r", "Bán kính", PortType.Number), Out("n", "Số điểm đã gom", PortType.Number), Out("done", "Đã tính xong", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("count", "Số vị trí cần gom", "3") };

        public static void Reset() => Buf.Clear();

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = GeometryMath.AsPoint(ctx.In("pt"));
            if (p == null) return Err("Đầu vào không phải điểm");
            var need = Math.Max(3, (int)ctx.Number("count"));
            var list = Buf.GetOrAdd(ctx.Document.CameraId + "|" + ctx.Node.Id, _ => new List<PointG>());
            lock (list)
            {
                if (!ctx.HoldImage)
                {
                    if (list.Count >= need) list.Clear();
                    if (list.Count == 0 || GeometryMath.Distance(list[list.Count - 1], p) > 1e-6) list.Add(p);
                }
                var res = new NodeResult { Ms = 0.05, Status = NodeStatus.Ok };
                res.Outputs["n"] = (double)list.Count;
                foreach (var q in list) res.Graphics.Add(Cross(q.X, q.Y, GraphicColor.Info));
                var done = list.Count >= need;
                res.Outputs["done"] = done;
                if (!done) { res.Summary = $"Đã gom {list.Count}/{need} vị trí — xoay bàn rồi chạy tiếp"; return res; }
                var c = CircleFitNode.Fit(list, out _);
                if (c == null) { res.Status = NodeStatus.Error; res.Summary = "Các vị trí thẳng hàng — xoay góc lớn hơn"; return res; }
                res.Outputs["center"] = new PointG(c.X, c.Y); res.Outputs["cx"] = c.X; res.Outputs["cy"] = c.Y; res.Outputs["r"] = c.R;
                res.Summary = $"Tâm xoay ({N(c.X)}; {N(c.Y)}) · R {N(c.R)}";
                res.Graphics.Add(Ring(c.X, c.Y, c.R, GraphicColor.Ok)); res.Graphics.Add(Cross(c.X, c.Y, GraphicColor.Ok));
                return res;
            }
        }
    }

    /// <summary>Chuyển đổi hiệu chuẩn: điểm / đường tròn theo pixel → tọa độ thực (mm) theo hiệu chuẩn.</summary>
    public sealed class CoordConvertNode : AppNode
    {
        public CoordConvertNode() : base("coord", "Tính toán", "Chuyển đổi hiệu chuẩn", "⇄") { }
        public const string ToWorld = "Pixel → thực", ToPixel = "Thực → pixel";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("geo", "Điểm / đường tròn", PortType.Geometry), In("cal", "Hiệu chuẩn", PortType.Calib) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("geo", "Hình đã đổi", PortType.Geometry), Out("x", "X", PortType.Number), Out("y", "Y", PortType.Number), Out("r", "Bán kính", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Pick("dir", "Chiều đổi", ToWorld, ToPixel) };

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("cal") is CalibG cal)) return Err("Chưa có hiệu chuẩn");
            var p = GeometryMath.AsPoint(ctx.In("geo"));
            if (p == null) return Err("Đầu vào không phải điểm / đường tròn");
            CalibG m;
            try { m = ctx.Text("dir") == ToPixel ? cal.Invert() : cal; } catch (Exception ex) { return Err(ex.Message); }
            var q = m.Map(p.X, p.Y);
            var res = NodeResult.Of(NodeStatus.Ok, $"({N(p.X)}; {N(p.Y)}) → ({N(q.X)}; {N(q.Y)}) {m.Unit}", 0.02);
            res.Outputs["x"] = q.X; res.Outputs["y"] = q.Y;
            if (ctx.In("geo") is CircleG c)
            {
                var r = c.R * m.ScaleAt(c.X, c.Y);
                res.Outputs["geo"] = new CircleG(q.X, q.Y, r); res.Outputs["r"] = r;
            }
            else res.Outputs["geo"] = new PointG(q.X, q.Y);
            return res;
        }
    }

    /// <summary>Chuyển đổi tỷ lệ: giá trị đo theo pixel × hệ số (mm/px) — hệ số nhập tay hoặc lấy từ hiệu chuẩn.</summary>
    public sealed class ScaleConvertNode : AppNode
    {
        public ScaleConvertNode() : base("scale", "Tính toán", "Chuyển đổi tỷ lệ", "×") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("val", "Giá trị (pixel)", PortType.Number), In("cal", "Hiệu chuẩn (thay hệ số)", PortType.Calib, true) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("out", "Giá trị đã đổi", PortType.Number), Out("k", "Hệ số dùng", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("k", "Hệ số (đơn vị / pixel)", "1"), Num("offset", "Cộng thêm", "0") };

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = Fmt.D(ctx.In("val"));
            if (v == null) return Err("Giá trị vào không phải số");
            var k = ctx.In("cal") is CalibG cal ? cal.Scale : ctx.Number("k");
            var o = v.Value * k + ctx.Number("offset");
            var res = NodeResult.Of(NodeStatus.Ok, $"{N(v.Value)} × {N(k)} = {N(o)}", 0.01);
            res.Outputs["out"] = o; res.Outputs["k"] = k;
            return res;
        }
    }

    // ================= Hiệu chuẩn (không cần xử lý ảnh) =================

    /// <summary>
    /// Hiệu chuẩn N điểm: các cặp "pixel X, pixel Y, thực X, thực Y" (mỗi cặp một dòng hoặc cách nhau dấu ;) → phép biến đổi
    /// pixel → mm. Điểm pixel có thể lấy từ module khác (cổng Điểm 1…4) thay cho số nhập tay.
    /// </summary>
    public sealed class CalibNPointNode : AppNode
    {
        public CalibNPointNode() : base("caln", "Hiệu chuẩn", "Hiệu chuẩn N điểm", "⁙") { }
        private static readonly string[] Ports = { "p1", "p2", "p3", "p4" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select((p, i) => In(p, $"Điểm pixel {i + 1} (thay cột pixel)", PortType.Geometry, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("cal", "Hiệu chuẩn", PortType.Calib), Out("scale", "Tỉ lệ (mm/px)", PortType.Number), Out("rms", "Sai số khớp (mm)", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Txt("pairs", "Cặp điểm: px,py,mmX,mmY ; …", "0,0,0,0; 1000,0,100,0; 0,1000,0,100"),
            Num("maxRms", "Sai số tối đa (0 = không kiểm)", "0", "mm"),
        };
        public override string Describe(FlowNode n) => "px,py,mmX,mmY ; …";

        public static List<(double px, double py, double wx, double wy)> Parse(string text)
        {
            var list = new List<(double, double, double, double)>();
            foreach (var row in (text ?? "").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var f = row.Split(new[] { ',', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length == 0) continue;
                if (f.Length != 4) throw new FormatException($"Dòng \"{row.Trim()}\" phải có 4 số: px, py, mmX, mmY");
                var v = f.Select(s => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
                list.Add((v[0], v[1], v[2], v[3]));
            }
            return list;
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            CalibG cal;
            try
            {
                var pairs = Parse(ctx.Text("pairs"));
                for (var i = 0; i < Ports.Length && i < pairs.Count; i++)
                {
                    var p = GeometryMath.AsPoint(ctx.In(Ports[i]));
                    if (p != null) pairs[i] = (p.X, p.Y, pairs[i].wx, pairs[i].wy);
                }
                cal = CalibG.FitAffine(pairs);
                cal.Note = $"N điểm ({pairs.Count})";
            }
            catch (Exception ex) { return Err(ex.Message); }
            var max = ctx.Number("maxRms");
            var res = NodeResult.Of(max > 0 && cal.Rms > max ? NodeStatus.Ng : NodeStatus.Ok, $"{N(cal.Scale)} mm/px · sai số {N(cal.Rms)} mm", 0.05);
            res.Outputs["cal"] = cal; res.Outputs["scale"] = cal.Scale; res.Outputs["rms"] = cal.Rms;
            return res;
        }
    }

    /// <summary>Nạp hiệu chuẩn đã lưu (file .calib do "Hiệu chuẩn bàn cờ" ghi, hoặc chép từ trạm khác).</summary>
    public sealed class LoadCalibNode : AppNode
    {
        public LoadCalibNode() : base("loadcal", "Hiệu chuẩn", "Nạp hiệu chuẩn", "📂") { }
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("cal", "Hiệu chuẩn", PortType.Calib), Out("scale", "Tỉ lệ (mm/px)", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("path", "File hiệu chuẩn", ParamKind.Text, "") { Browse = "file:Hiệu chuẩn (*.calib)|*.calib" } };

        public override NodeResult Execute(NodeContext ctx)
        {
            var path = ctx.Text("path").Trim().Trim('"');
            if (path.Length == 0) return Err("Chưa chọn file hiệu chuẩn (.calib)");
            if (!File.Exists(path)) return Err("Không có file: " + path);
            CalibG cal;
            try { cal = CalibG.Load(path); } catch (Exception ex) { return Err("File hiệu chuẩn lỗi: " + ex.Message); }
            if (cal?.H == null || cal.H.Length != 9) return Err("File hiệu chuẩn không hợp lệ");
            var res = NodeResult.Of(NodeStatus.Ok, $"{Path.GetFileName(path)} · {N(cal.Scale)} {cal.Unit}/px", 0.2);
            res.Outputs["cal"] = cal; res.Outputs["scale"] = cal.Scale;
            return res;
        }
    }

    /// <summary>Ánh xạ camera: điểm theo pixel camera A → pixel camera B, qua tọa độ thực chung của hai hiệu chuẩn.</summary>
    public sealed class CameraMapNode : AppNode
    {
        public CameraMapNode() : base("cammap", "Hiệu chuẩn", "Ánh xạ camera", "⇆") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            In("pt", "Điểm (pixel camera A)", PortType.Geometry), In("calA", "Hiệu chuẩn camera A", PortType.Calib), In("calB", "Hiệu chuẩn camera B", PortType.Calib, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("pt", "Điểm đã ánh xạ", PortType.Geometry), Out("x", "X", PortType.Number), Out("y", "Y", PortType.Number),
        };
        public override string Describe(FlowNode n) => "A → thực → B";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = GeometryMath.AsPoint(ctx.In("pt"));
            if (p == null) return Err("Đầu vào không phải điểm");
            if (!(ctx.In("calA") is CalibG a)) return Err("Chưa có hiệu chuẩn camera A");
            var w = a.Map(p.X, p.Y);
            var q = w; var note = a.Unit;
            if (ctx.In("calB") is CalibG b)
            {
                try { q = b.Invert().Map(w.X, w.Y); } catch (Exception ex) { return Err(ex.Message); }
                note = "px camera B";
            }
            var res = NodeResult.Of(NodeStatus.Ok, $"({N(p.X)}; {N(p.Y)}) → ({N(q.X)}; {N(q.Y)}) {note}", 0.02);
            res.Outputs["pt"] = q; res.Outputs["x"] = q.X; res.Outputs["y"] = q.Y;
            return res;
        }
    }

    // ================= Logic =================

    /// <summary>Kết hợp các giá trị đúng / sai: AND, OR, XOR, NOT… Kết quả sai → module NG.</summary>
    public sealed class LogicOpNode : AppNode
    {
        public LogicOpNode() : base("logicop", "Logic", "Logic", "&") { }
        private static readonly string[] Ports = { "a", "b", "c", "d" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select((p, i) => In(p, p.ToUpperInvariant(), PortType.Bool, i > 0)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("out", "Kết quả", PortType.Bool), Out("n", "Số giá trị đúng", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Pick("op", "Phép toán", "AND", "OR", "XOR", "NAND", "NOR", "NOT (A)") };
        public override string Describe(FlowNode n) => ParamDisplay(n, "op");

        public override NodeResult Execute(NodeContext ctx)
        {
            var vals = Ports.Select(ctx.In).OfType<bool>().ToList();
            if (vals.Count == 0) return Err("Chưa nối giá trị nào");
            var t = vals.Count(v => v);
            bool o;
            switch (ctx.Text("op"))
            {
                case "OR": o = t > 0; break;
                case "XOR": o = t % 2 == 1; break;
                case "NAND": o = t < vals.Count; break;
                case "NOR": o = t == 0; break;
                case "NOT (A)": o = !vals[0]; break;
                default: o = t == vals.Count; break;
            }
            var res = NodeResult.Of(o ? NodeStatus.Ok : NodeStatus.Ng, $"{ctx.Text("op")} ({string.Join(", ", vals.Select(v => v ? "đúng" : "sai"))}) = {(o ? "đúng" : "sai")}", 0.01);
            res.Outputs["out"] = o; res.Outputs["n"] = (double)t;
            return res;
        }
    }

    /// <summary>Ghép chuỗi theo mẫu: {a} {b} {c} {d}, {a:0.00} (định dạng số), {Var.Ten} (biến toàn cục), {time:HH:mm:ss}.</summary>
    public sealed class FormatNode : AppNode
    {
        public FormatNode() : this("format", "Logic", "Định dạng chuỗi", "❝") { }
        protected FormatNode(string key, string cat, string label, string icon) : base(key, cat, label, icon) { }
        internal static readonly string[] Ports = { "a", "b", "c", "d" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select(p => In(p, p, PortType.Value, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("text", "Chuỗi", PortType.String), Out("len", "Độ dài", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Txt("fmt", "Mẫu", "{a};{b}") };
        public override string Describe(FlowNode n) => ParamDisplay(n, "fmt");

        /// <summary>Thay {tên} / {tên:định dạng} trong mẫu. Tên lạ giữ nguyên để người dùng thấy lỗi gõ.</summary>
        public static string Fill(string template, NodeContext ctx)
        {
            var sb = new StringBuilder(); var s = template ?? "";
            for (var i = 0; i < s.Length; i++)
            {
                var close = s[i] == '{' ? s.IndexOf('}', i) : -1;
                if (close < 0) { sb.Append(s[i]); continue; }
                var body = s.Substring(i + 1, close - i - 1);
                var colon = body.IndexOf(':'); var name = (colon < 0 ? body : body.Substring(0, colon)).Trim(); var f = colon < 0 ? null : body.Substring(colon + 1);
                object v;
                if (name == "time") v = DateTime.Now;
                else if (name.StartsWith("Var.", StringComparison.Ordinal)) v = ctx.Global(name.Substring(4));
                else if (Ports.Contains(name)) v = ctx.In(name) ?? "";
                else { sb.Append(s, i, close - i + 1); i = close; continue; }
                if (f != null && v is string str && double.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) v = parsed;
                sb.Append(v is IFormattable fo && f != null ? fo.ToString(f, CultureInfo.InvariantCulture) : v is DateTime dt ? dt.ToString("yyyy-MM-dd HH:mm:ss") : S(v));
                i = close;
            }
            return sb.ToString();
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            string text;
            try { text = Fill(ctx.Text("fmt"), ctx); } catch (FormatException ex) { return Err("Mẫu lỗi: " + ex.Message); }
            var res = NodeResult.Of(NodeStatus.Ok, "\"" + text + "\"", 0.02);
            res.Outputs["text"] = text; res.Outputs["len"] = (double)text.Length;
            return res;
        }
    }

    /// <summary>
    /// Script dạng biểu thức: mỗi dòng "tên = biểu thức" (cách nhau bằng xuống dòng hoặc ;). Dùng a, b, c, d (đầu vào số),
    /// Var.Ten (biến toàn cục) và các tên đã gán ở dòng trên. y1…y4 và ok đưa ra cổng ra; ok = 0 → module NG.
    /// </summary>
    public sealed class ScriptNode : AppNode
    {
        public ScriptNode() : base("script", "Logic", "Script", "{ }") { }
        private static readonly string[] Ports = { "a", "b", "c", "d" };
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select(p => In(p, p, PortType.Number, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("y1", "y1", PortType.Number), Out("y2", "y2", PortType.Number), Out("y3", "y3", PortType.Number), Out("y4", "y4", PortType.Number), Out("ok", "ok", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Txt("code", "Lệnh (tên = biểu thức ; …)", "y1 = a * 2; ok = y1 > 0") };
        public override string Describe(FlowNode n) => ParamDisplay(n, "code");

        public override NodeResult Execute(NodeContext ctx)
        {
            var vars = new Dictionary<string, double>();
            foreach (var p in Ports) { var v = Fmt.D(ctx.In(p)); if (v.HasValue) vars[p] = v.Value; }
            var res = new NodeResult { Status = NodeStatus.Ok, Ms = 0.05 };
            var line = 0;
            foreach (var raw in ctx.Text("code").Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var st = raw.Trim(); line++;
                if (st.Length == 0 || st.StartsWith("//")) continue;
                var eq = st.IndexOf('=');
                // "==" là so sánh, không phải gán
                if (eq <= 0 || (eq + 1 < st.Length && st[eq + 1] == '=') || "<>!".IndexOf(st[eq - 1]) >= 0) return Err($"Dòng {line}: cần dạng \"tên = biểu thức\"");
                var name = st.Substring(0, eq).Trim();
                if (name.Length == 0 || !name.All(ch => char.IsLetterOrDigit(ch) || ch == '_') || char.IsDigit(name[0])) return Err($"Dòng {line}: tên biến \"{name}\" không hợp lệ");
                double y;
                try { y = Expression.Evaluate(st.Substring(eq + 1), id => vars.TryGetValue(id, out var x) ? x : ctx.GlobalNumber(id)); }
                catch (Exception ex) { return Err($"Dòng {line}: {ex.Message}"); }
                vars[name] = y;
                res.Details.Add(new DetailLine(null, $"{name} = {N(y)}"));
            }
            foreach (var o in new[] { "y1", "y2", "y3", "y4" }) if (vars.TryGetValue(o, out var v)) res.Outputs[o] = v;
            var ok = !vars.TryGetValue("ok", out var okv) || Math.Abs(okv) > 1e-12;
            res.Outputs["ok"] = ok;
            if (!ok) res.Status = NodeStatus.Ng;
            res.Summary = string.Join(" · ", res.Details.Select(d => d.Text).Take(4));
            return res;
        }
    }

    /// <summary>Nhóm: mốc chia luồng thành từng phần cho dễ đọc; không xử lý gì.</summary>
    public sealed class GroupNode : AppNode
    {
        public GroupNode() : base("group", "Logic", "Nhóm", "▣") { }
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Txt("note", "Ghi chú", "") };
        public override NodeResult Execute(NodeContext ctx) => NodeResult.Of(NodeStatus.Ok, ctx.Text("note").Length > 0 ? ctx.Text("note") : "Mốc nhóm", 0);
    }

    /// <summary>Đo thời gian: chu kỳ giữa hai lần chạy liên tiếp của luồng (ms) và số lần chạy mỗi phút.</summary>
    public sealed class TimerNode : AppNode
    {
        public TimerNode() : base("timer", "Logic", "Đo thời gian", "⏱") { }
        private static readonly ConcurrentDictionary<string, DateTime> Last = new ConcurrentDictionary<string, DateTime>();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("ms", "Chu kỳ (ms)", PortType.Number), Out("rate", "Lần / phút", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("maxMs", "Chu kỳ tối đa (0 = không kiểm)", "0", "ms") };

        public override NodeResult Execute(NodeContext ctx)
        {
            var key = ctx.Document.CameraId + "|" + ctx.Node.Id; var now = DateTime.UtcNow;
            var has = Last.TryGetValue(key, out var prev);
            if (!ctx.HoldImage) Last[key] = now;
            var ms = has ? (now - prev).TotalMilliseconds : 0;
            var max = ctx.Number("maxMs");
            var res = NodeResult.Of(has && max > 0 && ms > max ? NodeStatus.Ng : NodeStatus.Ok, has ? $"Chu kỳ {ms:0} ms" : "Lần chạy đầu", 0.01);
            res.Outputs["ms"] = Math.Round(ms, 1); res.Outputs["rate"] = ms > 0 ? Math.Round(60000 / ms, 1) : 0.0;
            return res;
        }
    }

    /// <summary>Tập dữ liệu: gom giá trị của các lần chạy gần nhất (để xem xu hướng) — trung bình, nhỏ nhất, lớn nhất, độ lệch chuẩn.</summary>
    public sealed class DataSetNode : AppNode
    {
        public DataSetNode() : base("dataset", "Logic", "Tập dữ liệu", "▤") { }
        private static readonly ConcurrentDictionary<string, List<double>> Buf = new ConcurrentDictionary<string, List<double>>();
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("val", "Giá trị", PortType.Number) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("list", "Các giá trị", PortType.List), Out("n", "Số mẫu", PortType.Number), Out("mean", "Trung bình", PortType.Number),
            Out("min", "Nhỏ nhất", PortType.Number), Out("max", "Lớn nhất", PortType.Number), Out("std", "Độ lệch chuẩn", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("size", "Số mẫu giữ lại", "50") };

        public static void Reset() => Buf.Clear();

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = Fmt.D(ctx.In("val"));
            if (v == null) return Err("Giá trị vào không phải số");
            var size = Math.Max(1, (int)ctx.Number("size"));
            var list = Buf.GetOrAdd(ctx.Document.CameraId + "|" + ctx.Node.Id, _ => new List<double>());
            List<double> snap;
            lock (list)
            {
                if (!ctx.HoldImage || list.Count == 0) list.Add(v.Value);
                while (list.Count > size) list.RemoveAt(0);
                snap = list.ToList();
            }
            var mean = snap.Average(); var std = Math.Sqrt(snap.Average(x => (x - mean) * (x - mean)));
            var res = NodeResult.Of(NodeStatus.Ok, $"{snap.Count} mẫu · TB {N(mean)} · [{N(snap.Min())}; {N(snap.Max())}]", 0.02);
            res.Outputs["list"] = snap; res.Outputs["n"] = (double)snap.Count; res.Outputs["mean"] = mean;
            res.Outputs["min"] = snap.Min(); res.Outputs["max"] = snap.Max(); res.Outputs["std"] = std;
            return res;
        }
    }

    /// <summary>Lưu văn bản: ghi thêm một dòng vào file CSV theo ngày (thời gian + các giá trị).</summary>
    public sealed class SaveTextNode : AppNode
    {
        public SaveTextNode() : base("savetext", "Logic", "Lưu văn bản", "⤓") { }
        private static readonly object FileLock = new object();
        public override IReadOnlyList<PortSpec> Inputs { get; } = FormatNode.Ports.Select(p => In(p, p, PortType.Value, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("line", "Dòng đã ghi", PortType.String) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("folder", "Thư mục", ParamKind.Text, @"D:\VisionApp\Log") { Browse = "folder" },
            Txt("name", "Tên file (thêm ngày + .csv)", "ketqua"), Txt("fmt", "Mẫu dòng", "{time:HH:mm:ss};{a};{b};{c};{d}"),
            Pick("when", "Ghi khi", "Chạy sản xuất", "Mọi lần chạy"),
        };
        public override string Describe(FlowNode n) => ParamDisplay(n, "name") + ".csv";

        public override NodeResult Execute(NodeContext ctx)
        {
            string line;
            try { line = FormatNode.Fill(ctx.Text("fmt"), ctx); } catch (FormatException ex) { return Err("Mẫu lỗi: " + ex.Message); }
            var res = new NodeResult { Status = NodeStatus.Ok, Ms = 0.3 };
            res.Outputs["line"] = line;
            // Chạy thử trong màn chỉnh không ghi file (tránh lẫn dữ liệu thử vào dữ liệu sản xuất), trừ khi chọn "Mọi lần chạy"
            if (ctx.Text("when") != "Mọi lần chạy" && !PlcHooks.InProduction) { res.Summary = $"\"{line}\" (chỉ ghi khi chạy sản xuất)"; return res; }
            if (ctx.HoldImage) { res.Summary = $"\"{line}\" (chạy lại — không ghi)"; return res; }
            try
            {
                var dir = ctx.Text("folder").Trim().Trim('"');
                if (dir.Length == 0) return Err("Chưa chọn thư mục");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"{ctx.Text("name")}_{DateTime.Now:yyyyMMdd}.csv");
                lock (FileLock) File.AppendAllText(file, line + Environment.NewLine, new UTF8Encoding(true));
                res.Summary = "Đã ghi " + Path.GetFileName(file);
            }
            catch (Exception ex) { return Err("Không ghi được file: " + ex.Message); }
            return res;
        }
    }

    // ================= Giao tiếp =================

    /// <summary>Phân tích giao thức: tách chuỗi nhận được theo ký tự phân cách thành các trường.</summary>
    public sealed class ParseNode : AppNode
    {
        public ParseNode() : base("parse", "Giao tiếp", "Phân tích giao thức", "⋯") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("text", "Chuỗi", PortType.String) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("f1", "Trường 1", PortType.String), Out("f2", "Trường 2", PortType.String), Out("f3", "Trường 3", PortType.String), Out("f4", "Trường 4", PortType.String),
            Out("n1", "Trường 1 (số)", PortType.Number), Out("n2", "Trường 2 (số)", PortType.Number), Out("count", "Số trường", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Txt("sep", "Ký tự phân cách", ";"), Txt("prefix", "Bỏ tiền tố", ""), Txt("suffix", "Bỏ hậu tố", ""), Num("minCount", "Số trường tối thiểu (0 = không kiểm)", "0"),
        };
        public override string Describe(FlowNode n) => $"Tách theo \"{ParamDisplay(n, "sep")}\"";

        public override NodeResult Execute(NodeContext ctx)
        {
            var s = Convert.ToString(ctx.In("text"), CultureInfo.InvariantCulture) ?? "";
            string pre = ctx.Text("prefix"), suf = ctx.Text("suffix"), sep = ctx.Text("sep");
            if (pre.Length > 0 && s.StartsWith(pre, StringComparison.Ordinal)) s = s.Substring(pre.Length);
            if (suf.Length > 0 && s.EndsWith(suf, StringComparison.Ordinal)) s = s.Substring(0, s.Length - suf.Length);
            var f = sep.Length == 0 ? new[] { s } : s.Split(new[] { sep }, StringSplitOptions.None).Select(x => x.Trim()).ToArray();
            var min = (int)ctx.Number("minCount");
            var res = NodeResult.Of(min > 0 && f.Length < min ? NodeStatus.Ng : NodeStatus.Ok, $"{f.Length} trường: {string.Join(" | ", f.Take(4))}", 0.02);
            for (var i = 0; i < 4 && i < f.Length; i++) res.Outputs["f" + (i + 1)] = f[i];
            for (var i = 0; i < 2 && i < f.Length; i++) { var d = Fmt.D(f[i]); if (d.HasValue) res.Outputs["n" + (i + 1)] = d.Value; }
            res.Outputs["count"] = (double)f.Length;
            return res;
        }
    }

    /// <summary>Đóng gói giao thức: ghép các giá trị thành một khung chuỗi (tiền tố, phân cách, hậu tố, mã kiểm tra).</summary>
    public sealed class AssembleNode : AppNode
    {
        public AssembleNode() : base("assemble", "Giao tiếp", "Đóng gói giao thức", "⧉") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = FormatNode.Ports.Select(p => In(p, p, PortType.Value, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("text", "Khung", PortType.String), Out("len", "Độ dài", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Txt("prefix", "Tiền tố", ""), Txt("sep", "Phân cách", ";"), Txt("suffix", "Hậu tố (\\r \\n dùng được)", "\\r\\n"),
            Pick("check", "Mã kiểm tra", "Không", "Tổng 8 bit (hex)", "XOR (hex)"),
        };

        public static string Unescape(string s) => (s ?? "").Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");

        public override NodeResult Execute(NodeContext ctx)
        {
            var vals = FormatNode.Ports.Select(ctx.In).Where(v => v != null).Select(S).ToList();
            if (vals.Count == 0) return Err("Chưa nối giá trị nào");
            var body = Unescape(ctx.Text("prefix")) + string.Join(Unescape(ctx.Text("sep")), vals);
            var bytes = Encoding.ASCII.GetBytes(body);
            switch (ctx.Text("check"))
            {
                case "Tổng 8 bit (hex)": body += (bytes.Sum(b => b) & 0xFF).ToString("X2"); break;
                case "XOR (hex)": body += bytes.Aggregate(0, (x, b) => x ^ b).ToString("X2"); break;
            }
            var text = body + Unescape(ctx.Text("suffix"));
            var res = NodeResult.Of(NodeStatus.Ok, "\"" + text.Replace("\r", "\\r").Replace("\n", "\\n") + "\"", 0.02);
            res.Outputs["text"] = text; res.Outputs["len"] = (double)text.Length;
            return res;
        }
    }

    /// <summary>
    /// Gửi dữ liệu (VisionMaster: Send Data): gửi tới máy khác qua TCP (chỉ khi chạy sản xuất), tới thiết bị giao tiếp,
    /// vào hàng đợi dữ liệu hoặc biến toàn cục. Hàng đợi / biến: tên thứ k nhận giá trị cổng thứ k (a, b, c, d);
    /// không nối cổng nào thì nhận chuỗi theo mẫu. Chạy lại để chỉnh tham số không ghi.
    /// </summary>
    public sealed class SendNode : AppNode
    {
        public SendNode() : base("send", "Giao tiếp", "Gửi dữ liệu", "➤") { }
        public const string ToTcp = "TCP (IP / cổng)", ToDevice = "Thiết bị giao tiếp", ToQueue = "Hàng đợi dữ liệu", ToGlobal = "Biến toàn cục";
        public override IReadOnlyList<PortSpec> Inputs { get; } = FormatNode.Ports.Select(p => In(p, p, PortType.Value, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("text", "Chuỗi đã gửi", PortType.String), Out("sent", "Đã gửi", PortType.Bool) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Pick("dest", "Gửi tới", ToTcp, ToDevice, ToQueue, ToGlobal),
            Txt("fmt", "Dữ liệu gửi", "{a};{b}\\r\\n"), Txt("host", "IP đích", "192.168.1.30"), Num("port", "Cổng", "8000"), Num("timeout", "Timeout", "500", "ms"),
            Txt("target", "Tên thiết bị / hàng đợi / biến (cách nhau dấu phẩy)", ""),
        };
        public override string Describe(FlowNode n)
        {
            var dest = ParamDisplay(n, "dest");
            return dest.Length == 0 || dest == ToTcp ? $"TCP {ParamDisplay(n, "host")}:{ParamDisplay(n, "port")}" : $"{dest}: {ParamDisplay(n, "target")}";
        }

        /// <summary>Gửi chuỗi tới thiết bị giao tiếp theo tên (app gán khi có Quản lý giao tiếp); trả lỗi hoặc null.</summary>
        public static Func<string, string, string> SendDevice;

        public override NodeResult Execute(NodeContext ctx)
        {
            string text;
            try { text = AssembleNode.Unescape(FormatNode.Fill(ctx.Text("fmt"), ctx)); } catch (FormatException ex) { return Err("Mẫu lỗi: " + ex.Message); }
            var shown = text.Replace("\r", "\\r").Replace("\n", "\\n");
            var res = new NodeResult { Status = NodeStatus.Ok, Ms = 0.1 };
            res.Outputs["text"] = text; res.Outputs["sent"] = false;
            var dest = ctx.Text("dest");
            if (dest == ToQueue || dest == ToGlobal || dest == ToDevice) return SendInternal(ctx, dest, text, shown, res);
            if (!PlcHooks.InProduction) { res.Summary = $"\"{shown}\" (chỉ gửi khi chạy sản xuất)"; return res; }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                var timeout = Math.Max(50, (int)ctx.Number("timeout"));
                using (var c = new System.Net.Sockets.TcpClient())
                {
                    var ar = c.BeginConnect(ctx.Text("host").Trim(), (int)ctx.Number("port"), null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeout) || !c.Connected) return Err($"Không kết nối được {ctx.Text("host")}:{N(ctx.Number("port"))}");
                    c.EndConnect(ar);
                    c.SendTimeout = timeout;
                    var data = Encoding.UTF8.GetBytes(text);
                    c.GetStream().Write(data, 0, data.Length);
                }
            }
            catch (Exception ex) { return Err("Gửi lỗi: " + ex.Message); }
            res.Ms = sw.Elapsed.TotalMilliseconds;
            res.Outputs["sent"] = true;
            res.Summary = $"Đã gửi \"{shown}\"";
            return res;
        }

        private static NodeResult SendInternal(NodeContext ctx, string dest, string text, string shown, NodeResult res)
        {
            var names = RecvNode.Names(ctx.Text("target"));
            if (names.Count == 0) return Err("Chưa nhập tên " + (dest == ToQueue ? "hàng đợi" : dest == ToGlobal ? "biến toàn cục" : "thiết bị"));
            if (ctx.HoldImage) { res.Summary = $"{dest} {string.Join(", ", names)} ← \"{shown}\" (chạy lại để chỉnh: không gửi)"; return res; }
            if (dest == ToDevice)
            {
                if (SendDevice == null) return Err("Chưa có thiết bị giao tiếp (Quản lý giao tiếp)");
                foreach (var n in names) { var e = SendDevice(n, text); if (e != null) return Err($"{n}: {e}"); }
                res.Outputs["sent"] = true; res.Summary = $"Đã gửi {string.Join(", ", names)}: \"{shown}\"";
                return res;
            }
            // Tên thứ k ← cổng thứ k; không nối cổng nào → chuỗi theo mẫu cho mọi tên
            var linked = FormatNode.Ports.Where(p => ctx.In(p) != null).ToList();
            var parts = new List<string>();
            for (var k = 0; k < names.Count; k++)
            {
                object v = linked.Count == 0 ? text : k < FormatNode.Ports.Length ? ctx.In(FormatNode.Ports[k]) : null;
                if (v == null) return Err($"Tên \"{names[k]}\" ứng với cổng {(k < FormatNode.Ports.Length ? FormatNode.Ports[k] : "?")} chưa nối");
                if (dest == ToQueue) { if (!DataQueues.Enqueue(names[k], v, out var e)) return Err(e); }
                else if (!ctx.SetGlobal(names[k], S(v))) return Err($"Chưa có biến toàn cục \"{names[k]}\"");
                parts.Add($"{names[k]} ← {S(v)}");
            }
            res.Outputs["sent"] = true; res.Summary = string.Join(" · ", parts);
            return res;
        }
    }
}
