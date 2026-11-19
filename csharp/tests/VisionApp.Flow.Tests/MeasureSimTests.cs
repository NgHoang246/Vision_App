#if HAS_VISIONPRO
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ImageProcessing;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.VisionPro;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>
    /// Ảnh giả lập cho đo lường: các hình (tròn, nửa mặt phẳng, thanh, đa giác) với mức xám cho trước, tọa độ pixel đúng tới số lẻ.
    /// Pixel x phủ [x; x+1] như VisionPro; siêu lấy mẫu 4×4 nên mép hình mịn như ảnh camera.
    /// </summary>
    public sealed class ShapeScene
    {
        public int W = 1600, H = 1200;
        public double Background = 210;
        public double Noise, Gradient; public int Blur;
        private readonly List<(Func<double, double, bool> Inside, double Grey)> _shapes = new List<(Func<double, double, bool>, double)>();

        public ShapeScene Add(Func<double, double, bool> inside, double grey) { _shapes.Add((inside, grey)); return this; }
        public ShapeScene Disk(double cx, double cy, double r, double grey) => Add((x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r, grey);
        /// <summary>Thanh tối vô hạn dài, hướng dọc theo góc <paramref name="deg"/>, bề rộng <paramref name="w"/> (đo vuông góc trục thanh).</summary>
        public ShapeScene Bar(double cx, double cy, double deg, double w, double grey)
        {
            var a = deg * Math.PI / 180; double nx = -Math.Sin(a), ny = Math.Cos(a);
            return Add((x, y) => Math.Abs(nx * (x - cx) + ny * (y - cy)) <= w / 2, grey);
        }
        /// <summary>Đa giác lồi (đỉnh theo một chiều).</summary>
        public ShapeScene Polygon(IList<PointD> v, double grey) => Add((x, y) =>
        {
            int pos = 0, neg = 0;
            for (var i = 0; i < v.Count; i++)
            {
                var a = v[i]; var b = v[(i + 1) % v.Count];
                var c = (b.X - a.X) * (y - a.Y) - (b.Y - a.Y) * (x - a.X);
                if (c > 0) pos++; else if (c < 0) neg++;
            }
            return pos == 0 || neg == 0;
        }, grey);
        public ShapeScene Rect(double x0, double y0, double x1, double y1, double grey) => Add((x, y) => x >= x0 && x <= x1 && y >= y0 && y <= y1, grey);

        public byte[] Render()
        {
            const int S = 4;
            var g = new byte[W * H]; var rnd = new Random(777);
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    double s = 0;
                    for (var sy = 0; sy < S; sy++)
                        for (var sx = 0; sx < S; sx++)
                        {
                            double px = x + (sx + 0.5) / S, py = y + (sy + 0.5) / S, v = Background;
                            foreach (var sh in _shapes) if (sh.Inside(px, py)) v = sh.Grey;
                            s += v;
                        }
                    var val = s / (S * S) + Gradient * (x / (double)W - 0.5);
                    if (Noise > 0) val += Noise * CalibScene.Gauss(rnd);
                    g[y * W + x] = (byte)Math.Max(0, Math.Min(255, Math.Round(val)));
                }
            return Blur > 0 ? CalibScene.BoxBlur(g, W, H, Blur) : g;
        }
    }

    public sealed class MeasureReport : SimReport
    {
        public MeasureReport() : base("MEASURE_REPORT_DIR", "va-measure-report", "Báo cáo test đo lường (ảnh giả lập)") { }
    }

    public class MeasureSimTests : IClassFixture<MeasureReport>, IDisposable
    {
        private readonly MeasureReport _rep;
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va-meas-" + Guid.NewGuid().ToString("N"));
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private readonly VisionProToolStore _store;
        private readonly FlowDocument _doc;
        private static readonly CultureInfo Ic = CultureInfo.InvariantCulture;

        public MeasureSimTests(MeasureReport rep)
        {
            _rep = rep;
            _store = VisionProSetup.Register(_reg, _dir);
            _doc = new FlowDocument { CameraId = "MEA", ToolDir = Path.Combine(_dir, "tools") };
        }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        private static string F(double v, string f = "0.000") => v.ToString(f, Ic);
        private static CogImage8Grey Cog(byte[] g, int w, int h) { using (var b = CalibScene.ToBitmap(g, w, h)) return new CogImage8Grey(b); }

        /// <summary>Node mới (đã đánh dấu chuyển đổi: tham số tool lấy từ tool, không bị tham số cũ của node ghi đè).</summary>
        private FlowNode Node(string type, string id)
        {
            var n = _doc.Find(id);
            if (n == null) { n = SampleFlows.NewNode(_reg, type, id, 0, 0); _doc.Nodes.Add(n); _store.MarkMigrated(_doc, n); }
            return n;
        }

        private NodeResult Run(string type, string id, Dictionary<string, object> inputs, Dictionary<string, string> p = null)
        {
            var n = Node(type, id);
            foreach (var kv in p ?? new Dictionary<string, string>()) n.Params[kv.Key] = kv.Value;
            var t = _reg.Get(type);
            var img = inputs.Values.OfType<ICogImage>().FirstOrDefault();
            return t.Execute(new NodeContext(_doc, n, new FrameInput(1, img), inputs,
                k => n.Params.TryGetValue(k, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == k)?.Default));
        }

        private static Dictionary<string, object> In(params (string, object)[] kv) => kv.ToDictionary(x => x.Item1, x => x.Item2);

        // ---------------- cấu hình tool như người dùng làm trong hộp tham số ----------------

        /// <summary>Tìm tròn: vùng dự kiến lệch tâm / bán kính so với thật (như người dùng kéo ROI gần đúng).</summary>
        private NodeResult FindCircle(string id, CogImage8Grey img, double cx, double cy, double r, double scale = 1, double proj = 10)
        {
            var t = _store.Get<CogFindCircleTool>(_doc, Node("findcircle", id));
            var rp = t.RunParams;
            rp.ExpectedCircularArc = new CogCircularArc();
            rp.ExpectedCircularArc.SetCenterRadiusAngleStartAngleSpan(cx + 4, cy - 3, r + 6, 0, 2 * Math.PI);
            rp.NumCalipers = 24; rp.CaliperSearchLength = Math.Max(40, r * 0.4); rp.CaliperProjectionLength = proj;
            rp.CaliperSearchDirection = CogFindCircleSearchDirectionConstants.Outward;
            rp.CaliperRunParams.Edge0Polarity = CogCaliperPolarityConstants.DontCare;
            rp.CaliperRunParams.ContrastThreshold = 15;
            return Run("findcircle", id, In(("img", img)), new Dictionary<string, string> { ["scale"] = scale.ToString(Ic) });
        }

        /// <summary>Tìm đường: đoạn dự kiến dọc cạnh thật (lệch vài pixel), tìm vuông góc.</summary>
        private NodeResult FindLine(string id, CogImage8Grey img, double x0, double y0, double x1, double y1)
        {
            var t = _store.Get<CogFindLineTool>(_doc, Node("findline", id));
            var rp = t.RunParams;
            var seg = new CogLineSegment(); seg.SetStartEnd(x0, y0 + 3, x1, y1 - 2); rp.ExpectedLineSegment = seg;
            rp.NumCalipers = 12; rp.CaliperSearchLength = 60; rp.CaliperProjectionLength = 20; rp.CaliperSearchDirection = Math.PI / 2;
            rp.CaliperRunParams.Edge0Polarity = CogCaliperPolarityConstants.DontCare; rp.CaliperRunParams.ContrastThreshold = 15;
            return Run("findline", id, In(("img", img)));
        }

        /// <summary>Caliper cặp cạnh cắt ngang thanh (vùng dài <paramref name="search"/> theo hướng đo).</summary>
        private NodeResult Caliper(string id, CogImage8Grey img, double cx, double cy, double barDeg, double expected, double search)
        {
            var t = _store.Get<CogCaliperTool>(_doc, Node("caliper", id));
            var reg = new CogRectangleAffine();
            reg.SetCenterLengthsRotationSkew(cx, cy, search, 60, (barDeg + 90) * Math.PI / 180, 0);
            t.Region = reg;
            var rp = t.RunParams;
            rp.EdgeMode = CogCaliperEdgeModeConstants.Pair;
            rp.Edge0Polarity = CogCaliperPolarityConstants.LightToDark; rp.Edge1Polarity = CogCaliperPolarityConstants.DarkToLight;
            rp.Edge0Position = -expected / 2; rp.Edge1Position = expected / 2;
            rp.ContrastThreshold = 15; rp.FilterHalfSizeInPixels = 2; rp.MaxResults = 1;
            return Run("caliper", id, In(("img", img)));
        }

        private static double LineDist(LineG l, double px, double py)
        {
            var a = l.AngleDeg * Math.PI / 180;
            return Math.Abs(-Math.Sin(a) * (px - l.X) + Math.Cos(a) * (py - l.Y));
        }

        private static double AngDiff(double a, double b) { var d = ((a - b) % 180 + 180) % 180; return Math.Min(d, 180 - d); }

        // ===================================================================================================

        [Theory]
        [InlineData(812.37, 603.71, 150.35, 0.0, 0)]
        [InlineData(400.5, 300.25, 45.8, 0.0, 0)]
        [InlineData(800.1, 600.9, 420.6, 0.0, 0)]
        [InlineData(812.37, 603.71, 150.35, 10.0, 2)]
        public void FindCircle_CenterAndRadius(double cx, double cy, double r, double noise, int blur)
        {
            var s = new ShapeScene { Noise = noise, Blur = blur, Gradient = noise > 0 ? 60 : 0 }.Disk(cx, cy, r, 40);
            var g = s.Render();
            var res = FindCircle("fc", Cog(g, s.W, s.H), cx, cy, r, 0.02);
            var file = _rep.SaveImage($"1_tron_r{r.ToString("0", Ic)}_n{noise.ToString("0", Ic)}", g, s.W, s.H,
                res.Output("circle") is CircleG c0 ? new[] { new PointD(c0.X, c0.Y) } : null);
            Assert.Equal(NodeStatus.Ok, res.Status);
            var c = (CircleG)res.Output("circle");
            double ec = Math.Sqrt(Math.Pow(c.X - cx, 2) + Math.Pow(c.Y - cy, 2)), er = Math.Abs(c.R - r);
            var rOut = (double)res.Output("r"); var dOut = (double)res.Output("d");
            _rep.Add("1. Tìm đường tròn / đo đường kính (findcircle)",
                $"- R thật {r} px tại ({cx}; {cy}), nhiễu σ={noise}, mờ {blur}: tâm lệch **{F(ec, "0.0000")} px**, bán kính lệch **{F(er, "0.0000")} px** · cổng \"Bán kính\" = {F(rOut, "0.0000")} mm, \"Đường kính\" = {F(dOut, "0.0000")} mm (thật {F(r * 0.02, "0.0000")} / {F(2 * r * 0.02, "0.0000")}) → {(ec < 0.1 && er < 0.1 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.1 px) · ![]({file})");
            Assert.True(ec < 0.1 && er < 0.1, $"tâm lệch {ec:0.0000}, R lệch {er:0.0000}");
            Assert.True(Math.Abs(r * 0.02 - rOut) < 0.003, $"cổng bán kính {rOut} thật {r * 0.02}");
            Assert.Equal(2 * rOut, dOut, 9);
        }

        /// <summary>Hướng dẫn cài đặt: chiều dài chiếu caliper dài trên cạnh cong làm bán kính lệch ≈ L²/(24R).</summary>
        [Fact]
        public void FindCircle_ProjectionLength_BiasesRadius()
        {
            const double cx = 812.37, cy = 603.71, r = 150.35;
            var s = new ShapeScene().Disk(cx, cy, r, 40);
            var img = Cog(s.Render(), s.W, s.H);
            var rows = new List<string>();
            foreach (var L in new[] { 5.0, 10, 20, 40, 80 })
            {
                var res = FindCircle("pj" + L, img, cx, cy, r, 1, L);
                var er = ((CircleG)res.Output("circle")).R - r;
                rows.Add($"| {L:0} px | {F(er, "+0.0000;-0.0000")} px | {F(L * L / (24 * r), "0.0000")} px |");
            }
            _rep.Add("1b. Ảnh hưởng của \"chiều dài chiếu\" caliper khi tìm tròn (R = 150.35 px)",
                "| Chiều dài chiếu | Bán kính lệch | Lý thuyết L²/(24R) |\n|---|---|---|\n" + string.Join("\n", rows) +
                "\n\n→ Đặt chiều dài chiếu ngắn (≤ 5 % bán kính) khi đo đường kính chính xác.");
        }

        [Theory]
        [InlineData(0.0, 0.0, 0)]
        [InlineData(17.3, 0.0, 0)]
        [InlineData(-41.7, 0.0, 0)]
        [InlineData(17.3, 10.0, 2)]
        public void FindLine_AngleAndPosition(double deg, double noise, int blur)
        {
            // Nửa mặt phẳng tối phía dưới một cạnh thẳng qua (800.4; 600.6) theo góc deg
            double px = 800.4, py = 600.6, a = deg * Math.PI / 180, nx = -Math.Sin(a), ny = Math.Cos(a);
            var s = new ShapeScene { Noise = noise, Blur = blur }.Add((x, y) => nx * (x - px) + ny * (y - py) > 0, 50);
            var g = s.Render();
            var res = FindLine("fl", Cog(g, s.W, s.H), px - 300 * Math.Cos(a), py - 300 * Math.Sin(a), px + 300 * Math.Cos(a), py + 300 * Math.Sin(a));
            var file = _rep.SaveImage($"2_canh_{deg.ToString("0.0", Ic)}deg_n{noise.ToString("0", Ic)}", g, s.W, s.H,
                res.Output("line") is LineG l0 ? new[] { new PointD(l0.X, l0.Y) } : null);
            Assert.Equal(NodeStatus.Ok, res.Status);
            var l = (LineG)res.Output("line");
            var ea = AngDiff(l.AngleDeg, deg); var ed = Math.Max(LineDist(l, px, py), LineDist(l, px + 200 * Math.Cos(a), py + 200 * Math.Sin(a)));
            _rep.Add("2. Tìm đường thẳng (findline)",
                $"- Cạnh {deg}°, nhiễu σ={noise}, mờ {blur}: góc lệch **{F(ea, "0.0000")}°**, vị trí lệch **{F(ed, "0.0000")} px** → {(ea < 0.05 && ed < 0.15 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.05° / 0.15 px) · ![]({file})");
            Assert.True(ea < 0.05 && ed < 0.15, $"góc lệch {ea:0.0000}°, vị trí lệch {ed:0.0000} px");
        }

        [Theory]
        [InlineData(123.45, 0.0, 0.0, 0)]
        [InlineData(40.2, 30.0, 0.0, 0)]
        [InlineData(300.7, -12.5, 0.0, 0)]
        [InlineData(123.45, 30.0, 10.0, 1)]
        public void Caliper_PairWidth(double w, double barDeg, double noise, int blur)
        {
            double cx = 790.3, cy = 610.8;
            var s = new ShapeScene { Noise = noise, Blur = blur }.Bar(cx, cy, barDeg, w, 45);
            var g = s.Render();
            var res = Caliper("cp", Cog(g, s.W, s.H), cx + 2, cy - 1, barDeg, w * 1.05, w + 160);
            var file = _rep.SaveImage($"3_caliper_w{w.ToString("0", Ic)}_{barDeg.ToString("0", Ic)}deg_n{noise.ToString("0", Ic)}", g, s.W, s.H);
            Assert.Equal(NodeStatus.Ok, res.Status);
            var got = (double)res.Output("width"); var e = Math.Abs(got - w);
            _rep.Add("3. Caliper đo độ rộng cặp cạnh (caliper / khoảng cách cạnh)",
                $"- Thanh rộng {w} px, xoay {barDeg}°, nhiễu σ={noise}, mờ {blur}: đo {F(got, "0.0000")} px · lệch **{F(e, "0.0000")} px** → {(e < 0.15 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.15 px) · ![]({file})");
            Assert.True(e < 0.15, $"lệch {e:0.0000} px");
        }

        /// <summary>Chuỗi đo trên một ảnh chi tiết giả: 2 lỗ tròn + 2 cạnh của tấm hình thang → tâm–tâm, điểm–đường, góc, điểm–tròn (mm).</summary>
        [Fact]
        public void GeometryChain_OnSimulatedPart_InMillimetres()
        {
            const double k = 0.025; // mm / px
            var v = new[] { new PointD(300.3, 250.6), new PointD(1300.2, 300.4), new PointD(1350.7, 950.9), new PointD(250.5, 900.2) };
            var c1 = new CircleG(560.25, 520.75, 80.4); var c2 = new CircleG(1040.6, 700.15, 120.3);
            var s = new ShapeScene { Background = 40 }.Polygon(v, 200).Disk(c1.X, c1.Y, c1.R, 40).Disk(c2.X, c2.Y, c2.R, 40);
            var g = s.Render(); var img = Cog(g, s.W, s.H);
            var r1 = FindCircle("h1", img, c1.X, c1.Y, c1.R, k); var r2 = FindCircle("h2", img, c2.X, c2.Y, c2.R, k);
            var top = FindLine("top", img, v[0].X + 100, v[0].Y + 100 * (v[1].Y - v[0].Y) / (v[1].X - v[0].X), v[1].X - 100, v[1].Y - 100 * (v[1].Y - v[0].Y) / (v[1].X - v[0].X));
            var lt = (v[0].X - v[3].X) / (v[0].Y - v[3].Y);
            var left = FindLine("left", img, v[3].X + lt * -100, v[3].Y - 100, v[0].X + lt * 100, v[0].Y + 100);
            Assert.True(r1.Status == NodeStatus.Ok && r2.Status == NodeStatus.Ok && top.Status == NodeStatus.Ok && left.Status == NodeStatus.Ok,
                $"{r1.Summary} | {r2.Summary} | {top.Summary} | {left.Summary}");
            var fc1 = (CircleG)r1.Output("circle"); var fc2 = (CircleG)r2.Output("circle");
            var ftop = (LineG)top.Output("line"); var fleft = (LineG)left.Output("line");

            var pp = (double)Run("distpp", "pp", In(("a", new PointG(fc1.X, fc1.Y)), ("b", new PointG(fc2.X, fc2.Y))), new Dictionary<string, string> { ["scale"] = k.ToString(Ic) }).Output("d");
            var ppT = Math.Sqrt(Math.Pow(c1.X - c2.X, 2) + Math.Pow(c1.Y - c2.Y, 2)) * k;
            var pl = (double)Run("distpl", "pl", In(("a", new PointG(fc2.X, fc2.Y)), ("b", ftop)), new Dictionary<string, string> { ["scale"] = k.ToString(Ic) }).Output("d");
            var dTop = new { X = v[1].X - v[0].X, Y = v[1].Y - v[0].Y }; var nT = Math.Sqrt(dTop.X * dTop.X + dTop.Y * dTop.Y);
            var plT = Math.Abs(dTop.X * (c2.Y - v[0].Y) - dTop.Y * (c2.X - v[0].X)) / nT * k;
            var ang = (double)Run("angle", "ag", In(("a", ftop), ("b", fleft))).Output("ang");
            var a1 = Math.Atan2(v[1].Y - v[0].Y, v[1].X - v[0].X) * 180 / Math.PI; var a2 = Math.Atan2(v[0].Y - v[3].Y, v[0].X - v[3].X) * 180 / Math.PI;
            var angT = AngDiff(a1, a2);
            var p2c = Run("p2c", "pc", In(("pt", new PointG(fc2.X, fc2.Y)), ("c", fc1)));
            var p2cT = Math.Sqrt(Math.Pow(c1.X - c2.X, 2) + Math.Pow(c1.Y - c2.Y, 2)) - c1.R;
            var file = _rep.SaveImage("4_chi_tiet_gia", g, s.W, s.H, new[] { new PointD(fc1.X, fc1.Y), new PointD(fc2.X, fc2.Y) });
            _rep.Add("4. Chuỗi đo trên chi tiết giả (2 lỗ + tấm hình thang, 0.025 mm/px)",
                $"- Tâm–tâm (distpp): {F(pp, "0.0000")} mm · thật {F(ppT, "0.0000")} · lệch **{F(Math.Abs(pp - ppT), "0.0000")} mm**\n" +
                $"- Tâm lỗ 2 → cạnh trên (distpl): {F(pl, "0.0000")} mm · thật {F(plT, "0.0000")} · lệch **{F(Math.Abs(pl - plT), "0.0000")} mm**\n" +
                $"- Góc cạnh trên – cạnh trái (angle): {F(ang, "0.0000")}° · thật {F(angT, "0.0000")}° (hoặc phần bù {F(180 - angT, "0.0000")}°) · lệch **{F(Math.Min(Math.Abs(ang - angT), Math.Abs(ang - (180 - angT))), "0.0000")}°**\n" +
                $"- Tâm lỗ 2 → đường tròn lỗ 1 (p2c, px): {F((double)p2c.Output("d"), "0.000")} · thật {F(p2cT, "0.000")}\n" +
                $"- Ảnh: ![]({file})");
            Assert.True(Math.Abs(pp - ppT) < 0.005 && Math.Abs(pl - plT) < 0.005, $"pp {pp - ppT:0.0000} pl {pl - plT:0.0000}");
            Assert.True(Math.Min(Math.Abs(ang - angT), Math.Abs(ang - (180 - angT))) < 0.05, $"góc {ang} thật {angT}");
            Assert.True(Math.Abs((double)p2c.Output("d") - p2cT) < 0.2);
        }

        [Fact]
        public void Histogram_And_PixelCount_KnownValues()
        {
            var s = new ShapeScene { Background = 0 }.Rect(100, 100, 600, 500, 100).Disk(1100.5, 600.5, 200.25, 255);
            var gImg = s.Render();
            // vùng xám đều 100 có nhiễu σ = 5 (thêm riêng để biết chắc giá trị thật)
            var rnd = new Random(3); double sum = 0, sum2 = 0; int n = 0;
            for (var y = 150; y < 450; y++) for (var x = 150; x < 550; x++) { var v = Math.Max(0, Math.Min(255, Math.Round(100 + 5 * CalibScene.Gauss(rnd)))); gImg[y * s.W + x] = (byte)v; sum += v; sum2 += v * v; n++; }
            double mT = sum / n, sdT = Math.Sqrt(sum2 / n - mT * mT);
            var img = Cog(gImg, s.W, s.H);
            var h = _store.Get<CogHistogramTool>(_doc, Node("histogram", "hg"));
            h.Region = new CogRectangle { X = 150, Y = 150, Width = 400, Height = 300 };
            var hr = Run("histogram", "hg", In(("img", img)));
            var pc = _store.Get<CogHistogramTool>(_doc, Node("pixelcount", "pc"));
            pc.Region = new CogRectangle { X = 850, Y = 350, Width = 500, Height = 500 };
            var cr = Run("pixelcount", "pc", In(("img", img)), new Dictionary<string, string> { ["lo"] = "128", ["hi"] = "255" });
            var area = Math.PI * 200.25 * 200.25; var cnt = (double)cr.Output("count");
            var file = _rep.SaveImage("5_histogram_dem_pixel", gImg, s.W, s.H);
            _rep.Add("5. Histogram / đo cường độ / đếm pixel",
                $"- Histogram vùng 400×300 (xám 100, nhiễu σ 5): TB {F((double)hr.Output("mean"), "0.000")} (thật {F(mT, "0.000")}) · σ {F((double)hr.Output("std"), "0.000")} (thật {F(sdT, "0.000")})\n" +
                $"- Đếm pixel ≥ 128 trên đĩa trắng R = 200.25 px: {cnt:0} px · diện tích thật πR² = {area:0} px · lệch **{F(Math.Abs(cnt - area) / area * 100, "0.000")} %** · tỉ lệ vùng {F((double)cr.Output("ratio"), "0.000")} % (thật {F(area / 250000 * 100, "0.000")} %)\n" +
                $"- Ảnh: ![]({file})");
            Assert.Equal(mT, (double)hr.Output("mean"), 2);
            Assert.Equal(sdT, (double)hr.Output("std"), 1);
            Assert.True(Math.Abs(cnt - area) / area < 0.002, $"đếm pixel lệch {(cnt - area) / area * 100:0.000} %");
        }

        [Fact]
        public void NothingToFind_ReportsNg_WithMessage()
        {
            var s = new ShapeScene();
            var img = Cog(s.Render(), s.W, s.H);
            var c = FindCircle("nc", img, 800, 600, 150);
            var l = FindLine("nl", img, 500, 600, 1100, 600);
            var p = Caliper("np", img, 800, 600, 0, 120, 300);
            _rep.Add("6. Ảnh trống (không có gì để đo)",
                $"- Tìm tròn: {c.Status} — \"{c.Summary}\"\n- Tìm đường: {l.Status} — \"{l.Summary}\"\n- Caliper: {p.Status} — \"{p.Summary}\"");
            Assert.Equal(NodeStatus.Ng, c.Status); Assert.Equal(NodeStatus.Ng, l.Status); Assert.Equal(NodeStatus.Ng, p.Status);
        }
    }
}
#endif
