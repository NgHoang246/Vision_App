#if HAS_VISIONPRO
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ImageProcessing;
using Cognex.VisionPro.PMAlign;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.VisionPro;
using Xunit;

namespace VisionApp.Flow.Tests
{
    public sealed class LocateReport : SimReport
    {
        public LocateReport() : base("LOCATE_REPORT_DIR", "va-locate-report", "Báo cáo test định vị (ảnh giả lập)") { }
    }

    /// <summary>
    /// Định vị bằng ảnh giả lập: chi tiết chữ L (rãnh + lỗ) đặt ở vị trí / góc biết trước → khớp mẫu, hiệu chỉnh vị trí (fixture),
    /// tìm hình chữ nhật / tứ giác / đỉnh / nhiều đường / blob, dựng hình từ đường tìm được.
    /// </summary>
    public class LocateSimTests : IClassFixture<LocateReport>, IDisposable
    {
        private readonly LocateReport _rep;
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va-loc-" + Guid.NewGuid().ToString("N"));
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private readonly VisionProToolStore _store;
        private readonly FlowDocument _doc;
        private static readonly CultureInfo Ic = CultureInfo.InvariantCulture;

        public LocateSimTests(LocateReport rep)
        {
            _rep = rep;
            _store = VisionProSetup.Register(_reg, _dir);
            _doc = new FlowDocument { CameraId = "LOC", ToolDir = Path.Combine(_dir, "tools") };
        }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        private static string F(double v, string f = "0.000") => v.ToString(f, Ic);
        private static CogImage8Grey Cog(byte[] g, int w, int h) { using (var b = CalibScene.ToBitmap(g, w, h)) return new CogImage8Grey(b); }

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
        private static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        private static double AngDiff(double a, double b, double period = 180) { var d = ((a - b) % period + period) % period; return Math.Min(d, period - d); }
        private static double LineDist(LineG l, double px, double py) { var a = l.AngleDeg * Math.PI / 180; return Math.Abs(-Math.Sin(a) * (px - l.X) + Math.Cos(a) * (py - l.Y)); }

        // ---------------- chi tiết giả ----------------

        /// <summary>Chi tiết chữ L sáng (toạ độ cục bộ, gốc = điểm chuẩn), rãnh tối cao 60.3 px, lỗ tròn R 40.</summary>
        private static readonly PointD[] Outer = { new PointD(-300, -200), new PointD(300, -200), new PointD(300, -50), new PointD(-100, -50), new PointD(-100, 200), new PointD(-300, 200) };
        private const double SlotX0 = 100, SlotX1 = 250, SlotY0 = -160, SlotH = 60.3, HoleX = -200, HoleY = 120, HoleR = 40;

        private static (double X, double Y) ToPx(double lx, double ly, double tx, double ty, double deg)
        {
            var a = deg * Math.PI / 180;
            return (tx + Math.Cos(a) * lx - Math.Sin(a) * ly, ty + Math.Sin(a) * lx + Math.Cos(a) * ly);
        }

        private static bool InL(double lx, double ly) =>
            (lx >= -300 && lx <= 300 && ly >= -200 && ly <= -50) || (lx >= -300 && lx <= -100 && ly >= -50 && ly <= 200);

        private static byte[] RenderPart(double tx, double ty, double deg, double noise = 0, bool occlude = false)
        {
            var a = -deg * Math.PI / 180;
            var s = new ShapeScene { Background = 40, Noise = noise };
            s.Add((x, y) =>
            {
                double dx = x - tx, dy = y - ty, lx = Math.Cos(a) * dx - Math.Sin(a) * dy, ly = Math.Sin(a) * dx + Math.Cos(a) * dy;
                if (!InL(lx, ly)) return false;
                if (lx >= SlotX0 && lx <= SlotX1 && ly >= SlotY0 && ly <= SlotY0 + SlotH) return false;
                if ((lx - HoleX) * (lx - HoleX) + (ly - HoleY) * (ly - HoleY) <= HoleR * HoleR) return false;
                return true;
            }, 215);
            if (occlude) s.Rect(tx + 120, ty - 260, tx + 420, ty - 120, 40);   // che ~15 % chi tiết (góc phải trên)
            return s.Render();
        }

        private const int W = 1600, H = 1200;

        /// <summary>Train khớp mẫu một lần trên ảnh chi tiết ở (800; 600; 0°), gốc mẫu = điểm chuẩn.</summary>
        private void TrainPattern(string id)
        {
            var img = Cog(RenderPart(800, 600, 0), W, H);
            var t = _store.Get<CogPMAlignTool>(_doc, Node("patmax", id));
            t.Pattern.TrainImage = img;
            t.Pattern.TrainRegion = new CogRectangle { X = 800 - 330, Y = 600 - 230, Width = 660, Height = 460 };
            t.Pattern.Origin.TranslationX = 800; t.Pattern.Origin.TranslationY = 600;
            t.Pattern.Train();
            Assert.True(t.Pattern.Trained);
            t.RunParams.AcceptThreshold = 0.5;
            t.RunParams.ZoneAngle.Configuration = CogPMAlignZoneConstants.LowHigh;
            t.RunParams.ZoneAngle.Low = -Math.PI; t.RunParams.ZoneAngle.High = Math.PI;
        }

        public static IEnumerable<object[]> Poses() => new[]
        {
            new object[] { 820.3, 590.7, 0.0, 0.0, false },
            new object[] { 700.4, 650.2, 12.5, 0.0, false },
            new object[] { 900.8, 520.1, -37.2, 0.0, false },
            new object[] { 760.2, 610.6, 90.0, 0.0, false },
            new object[] { 830.6, 640.9, 171.3, 0.0, false },
            new object[] { 790.1, 580.4, 23.0, 12.0, false },
            new object[] { 805.5, 595.5, 8.0, 0.0, true },
        };

        // ===================================================================================================

        [Theory]
        [MemberData(nameof(Poses))]
        public void PatternMatch_PositionAndAngle(double tx, double ty, double deg, double noise, bool occlude)
        {
            TrainPattern("pm");
            var g = RenderPart(tx, ty, deg, noise, occlude);
            var res = Run("patmax", "pm", In(("img", Cog(g, W, H))));
            var name = $"1_khop_{tx:0}_{ty:0}_{deg:0.0}deg" + (noise > 0 ? "_nhieu" : "") + (occlude ? "_che" : "");
            var pose = res.Output("pose") as CogTransform2DLinear;
            var file = _rep.SaveImage(name, g, W, H, pose == null ? null : new[] { new PointD(pose.TranslationX, pose.TranslationY) });
            Assert.True(res.Status == NodeStatus.Ok && pose != null, res.Summary);
            var ep = Dist(pose.TranslationX, pose.TranslationY, tx, ty); var ea = AngDiff(pose.Rotation * 180 / Math.PI, deg, 360);
            var ok = ep < 0.1 && ea < 0.05;
            _rep.Add("1. Khớp mẫu (patmax: Khớp nhanh / Khớp chính xác cao / Định vị Mark)",
                $"- ({tx}; {ty}) xoay {deg}°" + (noise > 0 ? $", nhiễu σ={noise}" : "") + (occlude ? ", **che 15 %**" : "") +
                $": score {F((double)res.Output("score"), "0.000")} · vị trí lệch **{F(ep, "0.0000")} px** · góc lệch **{F(ea, "0.0000")}°** → {(ok ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.1 px / 0.05°) · ![]({file})");
            Assert.True(ok, $"lệch {ep:0.0000} px, {ea:0.0000}°");
        }

        [Fact]
        public void PatternMatch_WrongPart_NotFound()
        {
            TrainPattern("pmx");
            var s = new ShapeScene { Background = 40 }.Rect(500, 400, 1100, 800, 215).Disk(800, 600, 90, 40);   // chi tiết khác hẳn
            var res = Run("patmax", "pmx", In(("img", Cog(s.Render(), W, H))));
            _rep.Add("1b. Khớp mẫu trên chi tiết khác loại",
                $"- Tấm vuông có lỗ giữa (không phải chữ L): {res.Status} — \"{res.Summary}\" (ngưỡng chấp nhận 0.5)");
            Assert.NotEqual(NodeStatus.Ok, res.Status);
        }

        /// <summary>
        /// Hiệu chỉnh vị trí: Khớp mẫu → Fixture → Caliper / Histogram đặt theo hệ tọa độ chi tiết (vùng ở không gian ".").
        /// Chi tiết di chuyển / xoay thì vùng đo phải bám theo: đo đúng rãnh 60.3 px và đúng vùng lỗ (tối).
        /// </summary>
        [Fact]
        public void Fixture_RegionsFollowThePart()
        {
            TrainPattern("pmf");
            // Vùng đo khai báo theo tọa độ chi tiết (gốc = điểm chuẩn, trục theo chi tiết)
            var cal = _store.Get<CogCaliperTool>(_doc, Node("caliper", "slot"));
            var reg = new CogRectangleAffine { SelectedSpaceName = "." };
            reg.SetCenterLengthsRotationSkew((SlotX0 + SlotX1) / 2, SlotY0 + SlotH / 2, 140, 40, Math.PI / 2, 0);
            cal.Region = reg;
            var rp = cal.RunParams;
            rp.EdgeMode = CogCaliperEdgeModeConstants.Pair; rp.Edge0Polarity = CogCaliperPolarityConstants.LightToDark; rp.Edge1Polarity = CogCaliperPolarityConstants.DarkToLight;
            rp.Edge0Position = -32; rp.Edge1Position = 32; rp.ContrastThreshold = 15; rp.FilterHalfSizeInPixels = 2; rp.MaxResults = 1;
            var hf = _store.Get<CogHistogramTool>(_doc, Node("histogram", "hole"));
            hf.Region = new CogRectangle { SelectedSpaceName = ".", X = HoleX - 15, Y = HoleY - 15, Width = 30, Height = 30 };
            var hr = _store.Get<CogHistogramTool>(_doc, Node("histogram", "raw"));       // cùng vùng nhưng KHÔNG qua fixture (tọa độ ảnh gốc lúc train)
            hr.Region = new CogRectangle { X = 800 + HoleX - 15, Y = 600 + HoleY - 15, Width = 30, Height = 30 };

            var rows = new List<string>(); var worst = 0.0; var holeOk = true;
            foreach (var (tx, ty, deg) in new[] { (800.0, 600.0, 0.0), (870.4, 560.2, 15.0), (720.7, 660.3, -28.5), (830.1, 610.9, 63.0), (780.6, 590.2, 180.0) })
            {
                var img = Cog(RenderPart(tx, ty, deg), W, H);
                var pm = Run("patmax", "pmf", In(("img", img)));
                var fx = Run("fixture", "fx", In(("img", img), ("pose", pm.Output("pose"))));
                var fimg = (ICogImage)fx.Output("img");
                var c = Run("caliper", "slot", In(("img", fimg)));
                var h1 = Run("histogram", "hole", In(("img", fimg)));
                var h0 = Run("histogram", "raw", In(("img", img)));
                var w = c.Status == NodeStatus.Ok ? (double)c.Output("width") : double.NaN;
                var e = Math.Abs(w - SlotH); worst = Math.Max(worst, double.IsNaN(e) ? 999 : e);
                holeOk &= (double)h1.Output("mean") < 60;
                rows.Add($"| ({tx}; {ty}) {deg}° | {F(w, "0.0000")} px (lệch {F(e, "0.0000")}) | {F((double)h1.Output("mean"), "0.0")} | {F((double)h0.Output("mean"), "0.0")} |");
            }
            _rep.Add("2. Hiệu chỉnh vị trí (Khớp mẫu → Fixture → công cụ đo theo hệ tọa độ chi tiết)",
                "| Vị trí / góc chi tiết | Caliper rãnh (thật 60.3 px) | Xám vùng lỗ – có fixture (lỗ ≈ 40) | Cùng vùng – không fixture |\n|---|---|---|---|\n" + string.Join("\n", rows) +
                $"\n\n→ Có fixture: vùng đo bám chi tiết ở mọi vị trí / góc (rãnh lệch tối đa {F(worst, "0.0000")} px, vùng lỗ luôn tối). Không fixture: vùng đứng yên trên ảnh; số 40 ở cột này phần lớn là nền tối ngoài chi tiết (cũng xám 40), ca −28.5° rơi vào thân chi tiết (215) → kết quả không còn gắn với lỗ.");
            Assert.True(worst < 0.15, $"rãnh lệch {worst:0.0000}");
            Assert.True(holeOk, "vùng lỗ theo fixture không nằm trên lỗ");
        }

        private void LightBlobs(string type, string id, int minPx = 200)
        {
            var b = _store.Get<CogBlobTool>(_doc, Node(type, id));
            b.RunParams.SegmentationParams.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            b.RunParams.SegmentationParams.HardFixedThreshold = 128;
            b.RunParams.SegmentationParams.Polarity = CogBlobSegmentationPolarityConstants.LightBlobs;
            b.RunParams.ConnectivityMinPixels = minPx;
        }

        [Theory]
        [InlineData(812.4, 603.2, 400.6, 220.3, 23.7)]
        [InlineData(790.5, 590.5, 300.2, 300.2, 0.0)]
        [InlineData(800.3, 610.8, 500.4, 120.6, -61.3)]
        public void Rectangle_CenterSizeAngle(double cx, double cy, double w, double h, double deg)
        {
            var a = deg * Math.PI / 180; var hw = w / 2; var hh = h / 2;
            var v = new[] { (-hw, -hh), (hw, -hh), (hw, hh), (-hw, hh) }.Select(p => new PointD(cx + Math.Cos(a) * p.Item1 - Math.Sin(a) * p.Item2, cy + Math.Sin(a) * p.Item1 + Math.Cos(a) * p.Item2)).ToList();
            var s = new ShapeScene { Background = 30 }.Polygon(v, 220); var g = s.Render();
            LightBlobs("rect", "rc");
            var r = Run("rect", "rc", In(("img", Cog(g, W, H))), new Dictionary<string, string> { ["minArea"] = "1000" });
            var file = _rep.SaveImage($"3_chu_nhat_{w:0}x{h:0}_{deg:0.0}deg", g, W, H, r.Output("center") is PointG pc ? new[] { new PointD(pc.X, pc.Y) } : null, v);
            Assert.Equal(NodeStatus.Ok, r.Status);
            var c = (PointG)r.Output("center"); double gw = (double)r.Output("w"), gh = (double)r.Output("h"), ga = (double)r.Output("ang");
            var ec = Dist(c.X, c.Y, cx, cy);
            var ed = Math.Min(Math.Max(Math.Abs(gw - w), Math.Abs(gh - h)), Math.Max(Math.Abs(gw - h), Math.Abs(gh - w)));
            var ea = AngDiff(ga, deg, 90);
            var ok = ec < 0.5 && ed < 1.5 && ea < 0.3;
            _rep.Add("3. Tìm hình chữ nhật (rect)",
                $"- {w} × {h} px, xoay {deg}°: tâm lệch **{F(ec, "0.000")} px** · cạnh lệch **{F(ed, "0.000")} px** · góc lệch **{F(ea, "0.000")}°** (đo {F(gw, "0.0")} × {F(gh, "0.0")}, {F(ga, "0.00")}°) → {(ok ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.5 px / 1.5 px / 0.3°) · ![]({file})");
            Assert.True(ok, $"tâm {ec:0.000} cạnh {ed:0.000} góc {ea:0.000}");
        }

        [Theory]
        [InlineData("Hình vuông xoay 20°", 0)]
        [InlineData("Hình bình hành", 1)]
        [InlineData("Hình thang", 2)]
        public void Quadrilateral_Corners(string label, int kind)
        {
            PointD[] v;
            if (kind == 0) { var a = 20 * Math.PI / 180; v = new[] { (-200.0, -200.0), (200.0, -200.0), (200.0, 200.0), (-200.0, 200.0) }.Select(p => new PointD(800.3 + Math.Cos(a) * p.Item1 - Math.Sin(a) * p.Item2, 600.6 + Math.Sin(a) * p.Item1 + Math.Cos(a) * p.Item2)).ToArray(); }
            else if (kind == 1) v = new[] { new PointD(450.2, 350.7), new PointD(1050.6, 350.7), new PointD(1180.4, 820.3), new PointD(580.0, 820.3) };
            else v = new[] { new PointD(650.5, 330.2), new PointD(950.3, 330.2), new PointD(1250.8, 860.6), new PointD(350.1, 860.6) };
            var s = new ShapeScene { Background = 30 }.Polygon(v, 220); var g = s.Render();
            LightBlobs("quad", "qd");
            var r = Run("quad", "qd", In(("img", Cog(g, W, H))), new Dictionary<string, string> { ["minArea"] = "1000" });
            Assert.Equal(NodeStatus.Ok, r.Status);
            var found = Enumerable.Range(1, 4).Select(i => (PointG)r.Output("p" + i)).ToList();
            var err = v.Select(t => found.Min(f => Dist(f.X, f.Y, t.X, t.Y))).ToList();
            var file = _rep.SaveImage($"4_tu_giac_{kind}", g, W, H, found.Select(f => new PointD(f.X, f.Y)), v);
            var ok = err.Max() < 2.0;
            _rep.Add("4. Tìm tứ giác (quad)",
                $"- {label}: sai lệch 4 góc {string.Join(" / ", err.Select(e => F(e, "0.00")))} px → {(ok ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 2 px) · ![]({file}) (đỏ: góc tìm được, xanh: góc thật)");
            Assert.True(ok, $"{label}: góc lệch tối đa {err.Max():0.00} px");
        }

        [Theory]
        [InlineData("Lên", 0)]
        [InlineData("Phải", 1)]
        public void Peak_FindsApex(string dirLabel, int dir)
        {
            var apex = dir == 0 ? new PointD(800.3, 300.7) : new PointD(1250.6, 600.4);
            var v = dir == 0 ? new[] { apex, new PointD(1050.2, 850.5), new PointD(560.8, 860.1) } : new[] { apex, new PointD(500.5, 350.2), new PointD(520.3, 880.9) };
            var s = new ShapeScene { Background = 30 }.Polygon(v, 220); var g = s.Render();
            LightBlobs("peak", "pk");
            var dirName = dir == 0 ? ImageTools.DirUp : ImageTools.DirRight;
            var r = Run("peak", "pk", In(("img", Cog(g, W, H))), new Dictionary<string, string> { ["dir"] = dirName, ["minArea"] = "1000" });
            Assert.Equal(NodeStatus.Ok, r.Status);
            var p = (PointG)r.Output("pt"); var e = Dist(p.X, p.Y, apex.X, apex.Y);
            var along = dir == 0 ? Math.Abs(p.Y - apex.Y) : Math.Abs(p.X - apex.X);
            var file = _rep.SaveImage($"5_dinh_{dir}", g, W, H, new[] { new PointD(p.X, p.Y) }, new[] { apex });
            _rep.Add("5. Tìm đỉnh (peak)",
                $"- Tam giác nhọn hướng {dirLabel}: đỉnh lệch **{F(e, "0.00")} px** (theo hướng tìm {F(along, "0.00")} px) → {(e < 2 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 2 px — đỉnh lấy trên viền blob, độ phân giải 1 px) · ![]({file})");
            Assert.True(e < 2, $"đỉnh lệch {e:0.00}");
        }

        [Fact]
        public void Blob_CountCentroidArea()
        {
            var disks = new[] { (420.3, 380.7, 60.25), (1010.6, 450.2, 95.5), (760.8, 860.4, 140.1) };
            var s = new ShapeScene { Background = 30 };
            foreach (var d in disks) s.Disk(d.Item1, d.Item2, d.Item3, 220);
            s.Disk(1300, 1000, 4, 220); // vụn nhỏ < diện tích tối thiểu
            var g = s.Render();
            LightBlobs("blob", "bl", 500);
            var r = Run("blob", "bl", In(("img", Cog(g, W, H))), new Dictionary<string, string> { ["maxCount"] = "10" });
            var blobs = ((List<CogBlobResult>)r.Output("blobs")).OrderBy(b => b.Area).ToList();
            var lines = new List<string>(); var ok = blobs.Count == 3;
            for (var i = 0; i < Math.Min(3, blobs.Count); i++)
            {
                var d = disks.OrderBy(x => x.Item3).ElementAt(i); var area = Math.PI * d.Item3 * d.Item3;
                var ec = Dist(blobs[i].CenterOfMassX, blobs[i].CenterOfMassY, d.Item1, d.Item2); var ea = Math.Abs(blobs[i].Area - area) / area * 100;
                ok &= ec < 0.1 && ea < 1;
                lines.Add($"R {d.Item3}: tâm lệch {F(ec, "0.000")} px · diện tích lệch {F(ea, "0.00")} %");
            }
            var file = _rep.SaveImage("6_blob", g, W, H, blobs.Select(b => new PointD(b.CenterOfMassX, b.CenterOfMassY)));
            _rep.Add("6. Phân tích Blob",
                $"- 3 đĩa + 1 vụn nhỏ (lọc diện tích ≥ 500 px): tìm được {blobs.Count} blob · " + string.Join(" · ", lines) +
                $" → {(ok ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.1 px / 1 %) · ![]({file})");
            Assert.True(ok, string.Join("; ", lines) + $" · {blobs.Count} blob");
        }

        // ---------------- dựng hình từ đường tìm được ----------------

        private NodeResult FindLine(string id, ICogImage img, double x0, double y0, double x1, double y1)
        {
            var t = _store.Get<CogFindLineTool>(_doc, Node("findline", id));
            var rp = t.RunParams;
            var seg = new CogLineSegment(); seg.SetStartEnd(x0, y0, x1, y1); rp.ExpectedLineSegment = seg;
            rp.NumCalipers = 12; rp.CaliperSearchLength = 60; rp.CaliperProjectionLength = 15; rp.CaliperSearchDirection = Math.PI / 2;
            rp.CaliperRunParams.Edge0Polarity = CogCaliperPolarityConstants.DontCare; rp.CaliperRunParams.ContrastThreshold = 15;
            return Run("findline", id, In(("img", img)));
        }

        /// <summary>Hình thang có 2 cạnh bên cắt nhau ngoài ảnh + 2 đáy song song → giao điểm, phân giác, đường giữa, song song, vuông góc.</summary>
        [Fact]
        public void LineConstructions_FromFoundEdges()
        {
            var v = new[] { new PointD(600.4, 300.6), new PointD(1000.2, 300.6), new PointD(1210.7, 880.3), new PointD(400.9, 880.3) };
            var s = new ShapeScene { Background = 30 }.Polygon(v, 220); var g = s.Render(); var img = Cog(g, W, H);
            PointD Lerp(PointD a, PointD b, double t) => new PointD(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
            var top = (LineG)FindLine("top", img, Lerp(v[0], v[1], .15).X, v[0].Y, Lerp(v[0], v[1], .85).X, v[1].Y).Output("line");
            var bot = (LineG)FindLine("bot", img, Lerp(v[3], v[2], .15).X, v[3].Y, Lerp(v[3], v[2], .85).X, v[2].Y).Output("line");
            var lft = (LineG)FindLine("lft", img, Lerp(v[3], v[0], .15).X, Lerp(v[3], v[0], .15).Y, Lerp(v[3], v[0], .85).X, Lerp(v[3], v[0], .85).Y).Output("line");
            var rgt = (LineG)FindLine("rgt", img, Lerp(v[1], v[2], .15).X, Lerp(v[1], v[2], .15).Y, Lerp(v[1], v[2], .85).X, Lerp(v[1], v[2], .85).Y).Output("line");
            Assert.True(top != null && bot != null && lft != null && rgt != null);

            // Giá trị thật
            PointD Inter(PointD a, PointD b, PointD c, PointD d)
            {
                double x1 = b.X - a.X, y1 = b.Y - a.Y, x2 = d.X - c.X, y2 = d.Y - c.Y, den = x1 * y2 - y1 * x2;
                var t = ((c.X - a.X) * y2 - (c.Y - a.Y) * x2) / den; return new PointD(a.X + t * x1, a.Y + t * y1);
            }
            var cornerT = Inter(v[0], v[1], v[3], v[0]);                       // góc trái trên
            var apexT = Inter(v[3], v[0], v[2], v[1]);                         // 2 cạnh bên cắt nhau (phía trên, ngoài ảnh)
            double aL = Math.Atan2(v[0].Y - v[3].Y, v[0].X - v[3].X) * 180 / Math.PI, aR = Math.Atan2(v[1].Y - v[2].Y, v[1].X - v[2].X) * 180 / Math.PI;
            var bisT = (aL + aR) / 2;                                          // phân giác của 2 cạnh bên (đi qua đỉnh, thẳng đứng do đối xứng gần)
            var gapT = v[3].Y - v[0].Y;                                       // khoảng cách 2 đáy
            var probe = new PointG(905.5, 650.2);

            var ex = Run("edgex", "ex", In(("a", top), ("b", lft)));
            var ab = Run("anglebis", "ab", In(("a", lft), ("b", rgt)));
            var ml = Run("medianline", "ml", In(("a", top), ("b", bot)));
            var pl = Run("parline", "pl", In(("line", bot), ("pt", probe)));
            var pp = Run("perpline", "pp", In(("line", lft), ("pt", probe)));

            var exP = (PointG)ex.Output("pt"); var eEx = Dist(exP.X, exP.Y, cornerT.X, cornerT.Y);
            var abP = (PointG)ab.Output("pt"); var eAbP = Dist(abP.X, abP.Y, apexT.X, apexT.Y);
            var eAbA = AngDiff((double)ab.Output("ang"), bisT);
            var mlL = (LineG)ml.Output("line"); var eMl = Math.Max(LineDist(mlL, 800, (v[0].Y + v[3].Y) / 2), AngDiff(mlL.AngleDeg, 0));
            var eGap = Math.Abs((double)ml.Output("dist") - gapT);
            var plL = (LineG)pl.Output("line"); var ePl = Math.Max(LineDist(plL, probe.X, probe.Y), AngDiff(plL.AngleDeg, 0) * 100);
            // chân đường vuông góc từ probe xuống cạnh trái
            double dx = v[0].X - v[3].X, dy = v[0].Y - v[3].Y, tt = ((probe.X - v[3].X) * dx + (probe.Y - v[3].Y) * dy) / (dx * dx + dy * dy);
            var footT = new PointD(v[3].X + tt * dx, v[3].Y + tt * dy);
            var ft = (PointG)pp.Output("foot"); var eFoot = Dist(ft.X, ft.Y, footT.X, footT.Y);
            var eDist = Math.Abs((double)pp.Output("dist") - Dist(probe.X, probe.Y, footT.X, footT.Y));

            var file = _rep.SaveImage("7_dung_hinh", g, W, H, new[] { new PointD(exP.X, exP.Y), new PointD(ft.X, ft.Y), new PointD(probe.X, probe.Y) }, new[] { cornerT, footT });
            _rep.Add("7. Dựng hình từ 4 cạnh tìm được (hình thang)",
                $"- Giao điểm cạnh (edgex) cạnh trên × cạnh trái: lệch **{F(eEx, "0.000")} px**\n" +
                $"- Tìm phân giác (anglebis) 2 cạnh bên: giao điểm (ngoài ảnh, cách ~{F(Dist(apexT.X, apexT.Y, 800, 600), "0")} px) lệch {F(eAbP, "0.000")} px · góc phân giác lệch **{F(eAbA, "0.0000")}°**\n" +
                $"- Tìm đường giữa (medianline) 2 đáy: lệch {F(eMl, "0.000")} · khoảng cách 2 đáy {F((double)ml.Output("dist"), "0.000")} (thật {F(gapT, "0.000")}) lệch **{F(eGap, "0.000")} px**\n" +
                $"- Đường song song (parline) qua điểm thử: lệch {F(ePl, "0.000")}\n" +
                $"- Đường vuông góc (perpline) từ điểm thử xuống cạnh trái: chân lệch **{F(eFoot, "0.000")} px** · khoảng cách lệch {F(eDist, "0.000")} px\n" +
                $"- Ảnh: ![]({file})");
            Assert.True(eEx < 0.2 && eAbA < 0.05 && eGap < 0.2 && eFoot < 0.2 && eDist < 0.2, $"ex {eEx} ab {eAbA} gap {eGap} foot {eFoot} dist {eDist}");
        }
    }
}
#endif
