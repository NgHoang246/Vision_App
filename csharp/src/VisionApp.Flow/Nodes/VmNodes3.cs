using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    // Tool theo hướng dẫn VisionMaster / DobotVisionStudio còn thiếu (nhóm D): hình học (phân giác, đường giữa, song song,
    // vuông góc, điểm–tròn, tập điểm), căn chỉnh tập điểm / đường thẳng, so sánh chuỗi. Tính trong app, không cần thư viện ảnh.

    internal static class G2
    {
        public static (double X, double Y) Dir(LineG l) => (Math.Cos(l.AngleRad), Math.Sin(l.AngleRad));

        /// <summary>Chân đường vuông góc hạ từ điểm xuống đường.</summary>
        public static PointG Foot(PointG p, LineG l)
        {
            var (dx, dy) = Dir(l);
            var t = (p.X - l.X) * dx + (p.Y - l.Y) * dy;
            return new PointG(l.X + t * dx, l.Y + t * dy);
        }

        /// <summary>Góc của b đưa về cùng chiều với a (lệch không quá 90°).</summary>
        public static double Aligned(double a, double b)
        {
            var d = b - a;
            while (d > Math.PI / 2) d -= Math.PI;
            while (d < -Math.PI / 2) d += Math.PI;
            return a + d;
        }

        public static double Norm180(double deg) { while (deg > 180) deg -= 360; while (deg <= -180) deg += 360; return deg; }
    }

    /// <summary>Tìm phân giác: hai đường → giao điểm và đường phân giác của góc nhọn giữa chúng.</summary>
    public sealed class AngleBisectorNode : AppNode
    {
        public AngleBisectorNode() : base("anglebis", "Định vị", "Tìm phân giác", "∡") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("a", "Đường 1", PortType.Geometry), In("b", "Đường 2", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("line", "Đường phân giác", PortType.Geometry), Out("pt", "Giao điểm", PortType.Geometry), Out("ang", "Góc phân giác (°)", PortType.Number),
        };
        public override string Describe(FlowNode n) => "Hai đường → phân giác";

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("a") is LineG a) || !(ctx.In("b") is LineG b)) return Err("Hai đầu vào phải là đường thẳng");
            var p = LineIntersectNode.Intersect(a, b);
            if (p == null) return NodeResult.Of(NodeStatus.Ng, "Hai đường song song – dùng Tìm đường giữa", 0.01);
            var ang = (a.AngleRad + G2.Aligned(a.AngleRad, b.AngleRad)) / 2;
            var line = new LineG(p.X, p.Y, ang);
            var res = NodeResult.Of(NodeStatus.Ok, $"Qua ({N(p.X)}; {N(p.Y)}) · {N(line.AngleDeg)}°", 0.02);
            res.Outputs["line"] = line; res.Outputs["pt"] = p; res.Outputs["ang"] = line.AngleDeg;
            res.Graphics.Add(LineOf(a, GraphicColor.Info)); res.Graphics.Add(LineOf(b, GraphicColor.Info)); res.Graphics.Add(LineOf(line, GraphicColor.Ok)); res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tìm đường giữa: hai đường (gần song song) → đường trung bình ở giữa và khoảng cách giữa hai đường.</summary>
    public sealed class MedianLineNode : AppNode
    {
        public MedianLineNode() : base("medianline", "Định vị", "Tìm đường giữa", "≡") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("a", "Đường 1", PortType.Geometry), In("b", "Đường 2", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("line", "Đường giữa", PortType.Geometry), Out("dist", "Khoảng cách hai đường", PortType.Number), Out("ang", "Góc lệch hai đường (°)", PortType.Number),
        };
        public override string Describe(FlowNode n) => "Hai đường → đường giữa";

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("a") is LineG a) || !(ctx.In("b") is LineG b)) return Err("Hai đầu vào phải là đường thẳng");
            var origin = new PointG(a.X, a.Y);
            var foot = G2.Foot(origin, b);
            var mid = new PointG((origin.X + foot.X) / 2, (origin.Y + foot.Y) / 2);
            var line = new LineG(mid.X, mid.Y, (a.AngleRad + G2.Aligned(a.AngleRad, b.AngleRad)) / 2);
            var dist = GeometryMath.Distance(origin, foot);
            var res = NodeResult.Of(NodeStatus.Ok, $"Khoảng cách {N(dist)} · lệch {N(GeometryMath.AngleDeg(a, b))}°", 0.02);
            res.Outputs["line"] = line; res.Outputs["dist"] = dist; res.Outputs["ang"] = GeometryMath.AngleDeg(a, b);
            res.Graphics.Add(LineOf(a, GraphicColor.Info)); res.Graphics.Add(LineOf(b, GraphicColor.Info)); res.Graphics.Add(LineOf(line, GraphicColor.Ok));
            res.Graphics.Add(Seg(new PointD(origin.X, origin.Y), new PointD(foot.X, foot.Y), GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tính đường song song: qua một điểm (nếu nối) hoặc cách đường gốc một khoảng (dương = bên trái theo chiều đường).</summary>
    public sealed class ParallelLineNode : AppNode
    {
        public ParallelLineNode() : base("parline", "Định vị", "Tính đường song song", "∥") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("line", "Đường gốc", PortType.Geometry), In("pt", "Đi qua điểm", PortType.Geometry, true) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("line", "Đường song song", PortType.Geometry), Out("dist", "Khoảng cách", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("offset", "Khoảng cách (khi không nối điểm)", "50", "px") };
        public override string Describe(FlowNode n) => "Cách " + ParamDisplay(n, "offset") + " px";

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("line") is LineG l)) return Err("Đầu vào phải là đường thẳng");
            var (dx, dy) = G2.Dir(l);
            LineG res; double dist;
            var p = GeometryMath.AsPoint(ctx.In("pt"));
            if (p != null)
            {
                res = new LineG(p.X, p.Y, l.AngleRad);
                dist = (p.X - l.X) * dy - (p.Y - l.Y) * dx; // có dấu
            }
            else
            {
                dist = ctx.Number("offset");
                res = new LineG(l.X + dist * dy, l.Y - dist * dx, l.AngleRad);
                dist = -dist;
            }
            var r = NodeResult.Of(NodeStatus.Ok, $"Song song, cách {N(Math.Abs(dist))}", 0.01);
            r.Outputs["line"] = res; r.Outputs["dist"] = Math.Abs(dist);
            r.Graphics.Add(LineOf(l, GraphicColor.Info)); r.Graphics.Add(LineOf(res, GraphicColor.Ok));
            return r;
        }
    }

    /// <summary>Tìm đường vuông góc: đường + điểm → đường vuông góc qua điểm, chân đường vuông góc, khoảng cách.</summary>
    public sealed class PerpendicularNode : AppNode
    {
        public PerpendicularNode() : base("perpline", "Định vị", "Tìm đường vuông góc", "⊥") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("line", "Đường", PortType.Geometry), In("pt", "Điểm", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("line", "Đường vuông góc", PortType.Geometry), Out("foot", "Chân đường vuông góc", PortType.Geometry), Out("dist", "Khoảng cách", PortType.Number),
        };
        public override string Describe(FlowNode n) => "Điểm → đường vuông góc";

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("line") is LineG l)) return Err("Đầu vào 1 phải là đường thẳng");
            var p = GeometryMath.AsPoint(ctx.In("pt"));
            if (p == null) return Err("Đầu vào 2 phải là điểm / tâm");
            var f = G2.Foot(p, l);
            var line = new LineG(p.X, p.Y, l.AngleRad + Math.PI / 2);
            var d = GeometryMath.Distance(p, f);
            var res = NodeResult.Of(NodeStatus.Ok, $"Chân ({N(f.X)}; {N(f.Y)}) · {N(d)}", 0.01);
            res.Outputs["line"] = line; res.Outputs["foot"] = f; res.Outputs["dist"] = d;
            res.Graphics.Add(LineOf(l, GraphicColor.Info)); res.Graphics.Add(Seg(new PointD(p.X, p.Y), new PointD(f.X, f.Y), GraphicColor.Ok)); res.Graphics.Add(Cross(f.X, f.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Đo điểm – đường tròn: khoảng cách tới tâm, tới đường tròn, điểm nằm trong hay ngoài.</summary>
    public sealed class PointCircleNode : AppNode
    {
        public PointCircleNode() : base("p2c", "Đo lường", "Đo điểm–tròn", "◉") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("pt", "Điểm", PortType.Geometry), In("c", "Đường tròn", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("d", "Khoảng cách tới đường tròn", PortType.Number), Out("dc", "Khoảng cách tới tâm", PortType.Number), Out("inside", "Nằm trong", PortType.Bool),
        };
        public override string Describe(FlowNode n) => "Điểm ↔ đường tròn";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = GeometryMath.AsPoint(ctx.In("pt"));
            if (p == null) return Err("Đầu vào 1 phải là điểm");
            if (!(ctx.In("c") is CircleG c)) return Err("Đầu vào 2 phải là đường tròn");
            var dc = GeometryMath.Distance(p, new PointG(c.X, c.Y)); var d = Math.Abs(dc - c.R);
            var res = NodeResult.Of(NodeStatus.Ok, $"Tới đường tròn {N(d)} · tới tâm {N(dc)}" + (dc < c.R ? " · trong" : " · ngoài"), 0.01);
            res.Outputs["d"] = d; res.Outputs["dc"] = dc; res.Outputs["inside"] = dc < c.R;
            res.Graphics.Add(Ring(c.X, c.Y, c.R, GraphicColor.Info)); res.Graphics.Add(Seg(new PointD(c.X, c.Y), new PointD(p.X, p.Y), GraphicColor.Ok)); res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tập điểm: gom tối đa 8 điểm thành danh sách (cho Căn chỉnh tập điểm, Khớp đường…), kèm trọng tâm.</summary>
    public sealed class PointSetNode : AppNode
    {
        public PointSetNode() : base("ptset", "Logic", "Tập điểm", "⁘") { }
        private static readonly string[] Ports = Enumerable.Range(1, 8).Select(i => "p" + i).ToArray();
        public override IReadOnlyList<PortSpec> Inputs { get; } = Ports.Select((p, i) => In(p, "Điểm " + (i + 1), PortType.Geometry, true)).ToArray();
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("pts", "Tập điểm", PortType.List), Out("n", "Số điểm", PortType.Number), Out("c", "Trọng tâm", PortType.Geometry) };
        public override string Describe(FlowNode n) => "Điểm 1…8 → danh sách";

        public override NodeResult Execute(NodeContext ctx)
        {
            var pts = Points(ctx, Ports);
            if (pts.Count == 0) return Err("Chưa nối điểm nào");
            var c = new PointG(pts.Average(p => p.X), pts.Average(p => p.Y));
            var res = NodeResult.Of(NodeStatus.Ok, $"{pts.Count} điểm · trọng tâm ({N(c.X)}; {N(c.Y)})", 0.01);
            res.Outputs["pts"] = pts.Cast<object>().ToList(); res.Outputs["n"] = (double)pts.Count; res.Outputs["c"] = c;
            foreach (var p in pts) res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>
    /// Căn chỉnh tập điểm: phép dời hình (quay + tịnh tiến, bình phương tối thiểu) đưa tập điểm chuẩn tới tập điểm hiện tại
    /// → lệch X / Y / góc và sai số. Điểm chuẩn nhập "x,y; x,y; …" theo đúng thứ tự điểm vào.
    /// </summary>
    public sealed class PointSetAlignNode : AppNode
    {
        public PointSetAlignNode() : base("ptalign", "Tính toán", "Căn chỉnh tập điểm", "⁙") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("pts", "Tập điểm hiện tại", PortType.List) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("dx", "Lệch X", PortType.Number), Out("dy", "Lệch Y", PortType.Number), Out("da", "Lệch góc (°)", PortType.Number), Out("rms", "Sai số (RMS)", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Txt("ref", "Điểm chuẩn: x,y ; x,y ; …", "0,0; 100,0; 0,100"), Num("maxRms", "Sai số tối đa (0 = không kiểm)", "0") };
        public override string Describe(FlowNode n) => "Chuẩn ↔ hiện tại";

        public static List<PointG> ParsePoints(string s) =>
            (s ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(t => t.Split(','))
                .Where(a => a.Length >= 2)
                .Select(a => new PointG(double.Parse(a[0].Trim(), CultureInfo.InvariantCulture), double.Parse(a[1].Trim(), CultureInfo.InvariantCulture))).ToList();

        /// <summary>Phép dời hình 2D tốt nhất ref → cur: góc θ (rad), tịnh tiến (tx, ty) sao cho cur ≈ R·ref + t; trả cả sai số RMS.</summary>
        public static (double Theta, double Tx, double Ty, double Rms) Fit(IList<PointG> refPts, IList<PointG> cur)
        {
            int n = refPts.Count;
            double ax = refPts.Average(p => p.X), ay = refPts.Average(p => p.Y), bx = cur.Average(p => p.X), by = cur.Average(p => p.Y);
            double sxx = 0, sxy = 0;
            for (var i = 0; i < n; i++)
            {
                double px = refPts[i].X - ax, py = refPts[i].Y - ay, qx = cur[i].X - bx, qy = cur[i].Y - by;
                sxx += px * qx + py * qy; sxy += px * qy - py * qx;
            }
            var th = Math.Atan2(sxy, sxx);
            double c = Math.Cos(th), s = Math.Sin(th);
            double tx = bx - (c * ax - s * ay), ty = by - (s * ax + c * ay);
            var err = 0.0;
            for (var i = 0; i < n; i++)
            {
                double x = c * refPts[i].X - s * refPts[i].Y + tx - cur[i].X, y = s * refPts[i].X + c * refPts[i].Y + ty - cur[i].Y;
                err += x * x + y * y;
            }
            return (th, tx, ty, Math.Sqrt(err / n));
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var cur = (ctx.In("pts") as System.Collections.IEnumerable)?.Cast<object>().Select(GeometryMath.AsPoint).Where(p => p != null).ToList();
            if (cur == null || cur.Count == 0) return Err("Đầu vào phải là tập điểm (module Tập điểm)");
            List<PointG> refPts;
            try { refPts = ParsePoints(ctx.Text("ref")); } catch (FormatException) { return Err("Điểm chuẩn sai định dạng (x,y ; x,y …)"); }
            if (refPts.Count != cur.Count) return Err($"Số điểm chuẩn ({refPts.Count}) khác số điểm hiện tại ({cur.Count})");
            if (cur.Count < 2) return Err("Cần ít nhất 2 điểm");
            var f = Fit(refPts, cur);
            // Lệch theo trọng tâm: dời trọng tâm chuẩn tới trọng tâm hiện tại
            var dx = cur.Average(p => p.X) - refPts.Average(p => p.X); var dy = cur.Average(p => p.Y) - refPts.Average(p => p.Y);
            var da = G2.Norm180(f.Theta * 180 / Math.PI);
            var max = ctx.Number("maxRms");
            var res = NodeResult.Of(max > 0 && f.Rms > max ? NodeStatus.Ng : NodeStatus.Ok, $"ΔX {N(dx)} · ΔY {N(dy)} · Δθ {N(da)}° · RMS {N(f.Rms)}", 0.02);
            res.Outputs["dx"] = dx; res.Outputs["dy"] = dy; res.Outputs["da"] = da; res.Outputs["rms"] = f.Rms;
            foreach (var p in refPts) res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Muted));
            foreach (var p in cur) res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Căn chỉnh đường thẳng: đường hiện tại so với đường chuẩn (điểm + góc) → lệch góc và khoảng cách từ điểm chuẩn tới đường.</summary>
    public sealed class LineAlignNode : AppNode
    {
        public LineAlignNode() : base("linealign", "Tính toán", "Căn chỉnh đường thẳng", "⫽") { }
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("line", "Đường hiện tại", PortType.Geometry) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("da", "Lệch góc (°)", PortType.Number), Out("dist", "Lệch khoảng cách", PortType.Number), Out("dx", "Lệch X", PortType.Number), Out("dy", "Lệch Y", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("refX", "Chuẩn X", "0"), Num("refY", "Chuẩn Y", "0"), Num("refA", "Chuẩn góc", "0", "°") };
        public override string Describe(FlowNode n) => $"Chuẩn ({ParamDisplay(n, "refX")}; {ParamDisplay(n, "refY")}; {ParamDisplay(n, "refA")}°)";

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("line") is LineG l)) return Err("Đầu vào phải là đường thẳng");
            var refP = new PointG(ctx.Number("refX"), ctx.Number("refY"));
            var refA = ctx.Number("refA") * Math.PI / 180;
            var da = (G2.Aligned(refA, l.AngleRad) - refA) * 180 / Math.PI;
            var f = G2.Foot(refP, l);
            double dx = f.X - refP.X, dy = f.Y - refP.Y, dist = Math.Sqrt(dx * dx + dy * dy);
            var res = NodeResult.Of(NodeStatus.Ok, $"Δθ {N(da)}° · lệch {N(dist)}", 0.01);
            res.Outputs["da"] = da; res.Outputs["dist"] = dist; res.Outputs["dx"] = dx; res.Outputs["dy"] = dy;
            res.Graphics.Add(LineOf(new LineG(refP.X, refP.Y, refA), GraphicColor.Muted)); res.Graphics.Add(LineOf(l, GraphicColor.Ok));
            res.Graphics.Add(Seg(new PointD(refP.X, refP.Y), new PointD(f.X, f.Y), GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>So sánh chuỗi: so chuỗi vào với danh sách chuỗi chuẩn → khớp chuẩn thứ mấy (VisionMaster: String Comparison).</summary>
    public sealed class StringCompareNode : AppNode
    {
        public StringCompareNode() : base("strcmp", "Logic", "So sánh chuỗi", "≟") { }
        public const string Exact = "Khớp hoàn toàn", Contains = "Chứa", StartsWith = "Bắt đầu bằng";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("text", "Chuỗi vào", PortType.Value) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("ok", "Khớp", PortType.Bool), Out("index", "Chuẩn khớp thứ (0 = không)", PortType.Number), Out("text", "Chuỗi vào", PortType.String),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Txt("ref", "Chuỗi chuẩn (cách nhau dấu ;)", "OK"), Pick("mode", "Kiểu so", Exact, Contains, StartsWith), Pick("case", "Phân biệt hoa thường", "Có", "Không"),
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "mode")}: {ParamDisplay(n, "ref")}";

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = ctx.In("text"); if (v == null) return Err("Chưa có chuỗi vào");
            var s = S(v).Trim();
            var cmp = ctx.Text("case") == "Không" ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var refs = ctx.Text("ref").Split(';').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
            var mode = ctx.Text("mode");
            var idx = refs.FindIndex(r => mode == Contains ? s.IndexOf(r, cmp) >= 0 : mode == StartsWith ? s.StartsWith(r, cmp) : string.Equals(s, r, cmp)) + 1;
            var res = NodeResult.Of(idx > 0 ? NodeStatus.Ok : NodeStatus.Ng, idx > 0 ? $"\"{s}\" khớp chuẩn {idx} ({refs[idx - 1]})" : $"\"{s}\" không khớp", 0.01);
            res.Outputs["ok"] = idx > 0; res.Outputs["index"] = (double)idx; res.Outputs["text"] = s;
            return res;
        }
    }

    /// <summary>Bộ đệm ảnh (VisionMaster: Image Buffer): giữ N ảnh gần nhất của module, xuất ảnh hiện tại và ảnh của lần chạy trước.</summary>
    public sealed class ImageBufferNode : AppNode
    {
        public ImageBufferNode() : base("imgbuffer", "Thu nhận ảnh", "Bộ đệm ảnh", "▤") { }
        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, List<object>> Buf = new System.Collections.Concurrent.ConcurrentDictionary<string, List<object>>();
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("img", "Ảnh vào", PortType.Image) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("img", "Ảnh hiện tại", PortType.Image), Out("prev", "Ảnh lần trước", PortType.Image), Out("first", "Ảnh cũ nhất trong bộ đệm", PortType.Image), Out("count", "Số ảnh trong bộ đệm", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { Num("n", "Số ảnh giữ lại", "2") };
        public override string Describe(FlowNode n) => "Giữ " + ParamDisplay(n, "n") + " ảnh";

        public static void Reset() => Buf.Clear();

        public override NodeResult Execute(NodeContext ctx)
        {
            var img = ctx.In("img"); if (img == null) return Err("Chưa có ảnh vào");
            var size = Math.Max(1, Math.Min(50, (int)ctx.Number("n")));
            var list = Buf.GetOrAdd(ctx.Document.CameraId + "|" + ctx.Node.Id, _ => new List<object>());
            object prev, first; int count;
            lock (list)
            {
                // Chạy lại để chỉnh tham số: không đẩy ảnh mới vào (ảnh trước vẫn là của lần chạy thật trước)
                if (!ctx.HoldImage || list.Count == 0) { list.Add(img); while (list.Count > size) list.RemoveAt(0); }
                prev = list.Count >= 2 ? list[list.Count - 2] : img;
                first = list[0]; count = list.Count;
            }
            var res = NodeResult.Of(NodeStatus.Ok, $"{count}/{size} ảnh trong bộ đệm", 0.01);
            res.Outputs["img"] = img; res.Outputs["prev"] = prev; res.Outputs["first"] = first; res.Outputs["count"] = (double)count;
            return res;
        }
    }
}
