#if HAS_VISIONPRO
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.VisionPro;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>
    /// Ảnh giả lập cho hiệu chuẩn: biết trước quan hệ mm ↔ pixel (tỉ lệ, xoay, tịnh tiến, méo xuyên tâm k1) nên so được kết quả
    /// của module với giá trị đúng. Vẽ siêu lấy mẫu 3×3 (mép ô mịn như ảnh camera), thêm nhiễu / mờ / sáng không đều nếu cần.
    /// </summary>
    public sealed class CalibScene
    {
        public int W = 1600, H = 1200;
        public double Scale = 0.05;          // mm / px
        public double RotDeg;                // xoay bàn cờ trong ảnh
        public double Cx = 250, Cy = 220;    // pixel của gốc bàn cờ (mm 0; 0)
        public int Cols = 14, Rows = 10;     // số ô
        public double Tile = 5;              // mm
        public double K1;                    // méo xuyên tâm (âm: thùng)
        public double Noise;                 // độ lệch chuẩn nhiễu (mức xám)
        public double Gradient;              // chênh sáng trái → phải (mức xám)
        public int Blur;                     // bán kính làm mờ hộp (px)

        private double C0x => W / 2.0; private double C0y => H / 2.0; private double Rn => W / 2.0;

        /// <summary>mm → pixel trên ảnh (có méo).</summary>
        public PointD ToPixel(double mx, double my)
        {
            var a = RotDeg * Math.PI / 180;
            double ux = Cx + (Math.Cos(a) * mx - Math.Sin(a) * my) / Scale, uy = Cy + (Math.Sin(a) * mx + Math.Cos(a) * my) / Scale;
            if (K1 == 0) return new PointD(ux, uy);
            double dx = ux - C0x, dy = uy - C0y, r2 = (dx * dx + dy * dy) / (Rn * Rn), f = 1 + K1 * r2;
            return new PointD(C0x + dx * f, C0y + dy * f);
        }

        /// <summary>pixel trên ảnh → mm (đảo méo bằng lặp điểm bất động).</summary>
        public PointD ToMm(double px, double py)
        {
            double ux = px, uy = py;
            if (K1 != 0)
                for (var i = 0; i < 8; i++)
                {
                    double dx = ux - C0x, dy = uy - C0y, f = 1 + K1 * (dx * dx + dy * dy) / (Rn * Rn);
                    ux = C0x + (px - C0x) / f; uy = C0y + (py - C0y) / f;
                }
            var a = -RotDeg * Math.PI / 180;
            double x = (ux - Cx) * Scale, y = (uy - Cy) * Scale;
            return new PointD(Math.Cos(a) * x - Math.Sin(a) * y, Math.Sin(a) * x + Math.Cos(a) * y);
        }

        private double Shade(double mx, double my)
        {
            double bw = Cols * Tile, bh = Rows * Tile, q = Tile;
            if (mx < -q || my < -q || mx > bw + q || my > bh + q) return 70;                     // nền ngoài tấm hiệu chuẩn
            if (mx < 0 || my < 0 || mx >= bw || my >= bh) return 235;                             // viền trắng
            return (((int)Math.Floor(mx / Tile) + (int)Math.Floor(my / Tile)) & 1) == 0 ? 25 : 230;
        }

        public byte[] RenderBoard() => Render(Shade);

        /// <summary>Ảnh một mark tròn sáng (bán kính <paramref name="rMm"/>) tại (mx; my) mm trên nền tối.</summary>
        public byte[] RenderMark(double mx, double my, double rMm) =>
            Render((x, y) => (x - mx) * (x - mx) + (y - my) * (y - my) <= rMm * rMm ? 220 : 35);

        private byte[] Render(Func<double, double, double> shade)
        {
            var g = new byte[W * H];
            var rnd = new Random(12345);
            for (var y = 0; y < H; y++)
                for (var x = 0; x < W; x++)
                {
                    double s = 0;
                    for (var sy = 0; sy < 3; sy++)
                        for (var sx = 0; sx < 3; sx++)
                        {
                            var m = ToMm(x + (sx + 0.5) / 3, y + (sy + 0.5) / 3);   // pixel x phủ [x; x+1] như VisionPro (tâm tại x + 0.5)
                            s += shade(m.X, m.Y);
                        }
                    var v = s / 9 + Gradient * (x / (double)W - 0.5);
                    if (Noise > 0) v += Noise * Gauss(rnd);
                    g[y * W + x] = (byte)Math.Max(0, Math.Min(255, Math.Round(v)));
                }
            return Blur > 0 ? BoxBlur(g, W, H, Blur) : g;
        }

        internal static double Gauss(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

        internal static byte[] BoxBlur(byte[] g, int w, int h, int r)
        {
            var t = new byte[g.Length]; var o = new byte[g.Length];
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) { int s = 0, n = 0; for (var k = -r; k <= r; k++) { var xx = x + k; if (xx < 0 || xx >= w) continue; s += g[y * w + xx]; n++; } t[y * w + x] = (byte)(s / n); }
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) { int s = 0, n = 0; for (var k = -r; k <= r; k++) { var yy = y + k; if (yy < 0 || yy >= h) continue; s += t[yy * w + x]; n++; } o[y * w + x] = (byte)(s / n); }
            return o;
        }

        public static Bitmap ToBitmap(byte[] g, int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
            var row = new byte[d.Stride];
            for (var y = 0; y < h; y++)
            {
                for (var x = 0; x < w; x++) { var v = g[y * w + x]; row[x * 3] = v; row[x * 3 + 1] = v; row[x * 3 + 2] = v; }
                Marshal.Copy(row, 0, d.Scan0 + y * d.Stride, d.Stride);
            }
            bmp.UnlockBits(d);
            return bmp;
        }
    }

    /// <summary>Báo cáo test hiệu chuẩn (thư mục CALIB_REPORT_DIR, mặc định %TEMP%).</summary>
    public sealed class CalibReport : SimReport
    {
        public CalibReport() : base("CALIB_REPORT_DIR", "va-calib-report", "Báo cáo test hiệu chuẩn (ảnh giả lập)") { }
    }

    /// <summary>Gom kết quả test dùng ảnh giả lập thành báo cáo Markdown + ảnh.</summary>
    public abstract class SimReport : IDisposable
    {
        private readonly string _title;
        protected SimReport(string env, string fallback, string title)
        {
            _title = title;
            Dir = Environment.GetEnvironmentVariable(env) is string d && d.Length > 0 ? d : Path.Combine(Path.GetTempPath(), fallback);
            Directory.CreateDirectory(Dir);
        }
        public string Dir { get; }
        private readonly SortedDictionary<string, List<string>> _sections = new SortedDictionary<string, List<string>>();
        private readonly object _lock = new object();

        public void Add(string section, string line) { lock (_lock) { if (!_sections.TryGetValue(section, out var l)) _sections[section] = l = new List<string>(); l.Add(line); } }

        /// <summary>Lưu ảnh (thu nhỏ còn tối đa 800 px rộng) kèm dấu + đỏ tại các điểm cho trước; trả về tên file.</summary>
        public string SaveImage(string name, byte[] g, int w, int h, IEnumerable<PointD> marks = null, IEnumerable<PointD> marks2 = null)
        {
            var k = Math.Min(1.0, 800.0 / w);
            using (var full = CalibScene.ToBitmap(g, w, h))
            using (var small = new Bitmap((int)(w * k), (int)(h * k)))
            using (var gr = Graphics.FromImage(small))
            {
                gr.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                gr.DrawImage(full, 0, 0, small.Width, small.Height);
                void Draw(IEnumerable<PointD> pts, Pen p) { if (pts == null) return; foreach (var q in pts) { float x = (float)(q.X * k), y = (float)(q.Y * k); gr.DrawLine(p, x - 4, y, x + 4, y); gr.DrawLine(p, x, y - 4, x, y + 4); } }
                using (var red = new Pen(Color.Red, 1.5f)) Draw(marks, red);
                using (var lime = new Pen(Color.Lime, 1.5f)) Draw(marks2, lime);
                var file = name + ".png";
                small.Save(Path.Combine(Dir, file), ImageFormat.Png);
                return file;
            }
        }

        public void Dispose()
        {
            var sb = new StringBuilder();
            sb.AppendLine("# " + _title);
            sb.AppendLine();
            sb.AppendLine($"Chạy lúc {DateTime.Now:yyyy-MM-dd HH:mm:ss} · máy {Environment.MachineName}. Mọi ảnh do test tự vẽ với quan hệ mm ↔ pixel biết trước; sai số = kết quả module so với giá trị đúng.");
            sb.AppendLine();
            foreach (var kv in _sections) { sb.AppendLine("## " + kv.Key); sb.AppendLine(); foreach (var l in kv.Value) sb.AppendLine(l); sb.AppendLine(); }
            File.WriteAllText(Path.Combine(Dir, "report.md"), sb.ToString(), new UTF8Encoding(false));
        }
    }

    public class CalibrationSimTests : IClassFixture<CalibReport>, IDisposable
    {
        private readonly CalibReport _rep;
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va-calsim-" + Guid.NewGuid().ToString("N"));
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private readonly VisionProToolStore _store;
        private readonly FlowDocument _doc;
        private static readonly CultureInfo Ic = CultureInfo.InvariantCulture;

        public CalibrationSimTests(CalibReport rep)
        {
            _rep = rep;
            _store = VisionProSetup.Register(_reg, _dir);
            _doc = new FlowDocument { CameraId = "CAL", ToolDir = Path.Combine(_dir, "tools") };
        }

        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        private static string F(double v, string fmt = "0.0000") => v.ToString(fmt, Ic);

        private NodeResult RunNode(string type, string id, Dictionary<string, object> inputs, Dictionary<string, string> p = null, object frame = null)
        {
            var n = _doc.Find(id);
            if (n == null) { n = SampleFlows.NewNode(_reg, type, id, 0, 0); _doc.Nodes.Add(n); }
            foreach (var kv in p ?? new Dictionary<string, string>()) n.Params[kv.Key] = kv.Value;
            var t = _reg.Get(type);
            return t.Execute(new NodeContext(_doc, n, new FrameInput(1, frame), inputs,
                k => n.Params.TryGetValue(k, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == k)?.Default));
        }

        /// <summary>Hiệu chuẩn bàn cờ bằng module thật (thao tác "Hiệu chuẩn" rồi chạy), trả kết quả + tool.</summary>
        private (string Msg, NodeResult Res, CogCalibCheckerboardTool Tool) Checkerboard(string type, string id, CogImage8Grey img, double tile)
        {
            if (_doc.Find(id) == null) _doc.Nodes.Add(SampleFlows.NewNode(_reg, type, id, 0, 0));
            var tool = _store.Get<CogCalibCheckerboardTool>(_doc, _doc.Find(id));
            var msg = VpCheckerboardNode.Calibrate(tool, img, tile, type == "distort");
            var res = RunNode(type, id, new Dictionary<string, object> { ["img"] = img }, frame: img);
            return (msg, res, tool);
        }

        /// <summary>Điểm thử ngẫu nhiên trên bàn cờ (mm), trừ một ô ở mép.</summary>
        private static List<PointD> TestPoints(CalibScene s, int n, int seed)
        {
            // Chỉ lấy điểm nằm trong khung ảnh (cách mép 20 px): phần bàn cờ tràn ra ngoài khung không hiệu chuẩn được
            var r = new Random(seed); var list = new List<PointD>();
            while (list.Count < n)
            {
                var p = new PointD(s.Tile + r.NextDouble() * (s.Cols - 2) * s.Tile, s.Tile + r.NextDouble() * (s.Rows - 2) * s.Tile);
                var px = s.ToPixel(p.X, p.Y);
                if (px.X > 20 && px.Y > 20 && px.X < s.W - 20 && px.Y < s.H - 20) list.Add(p);
            }
            return list;
        }

        /// <summary>Sai số khoảng cách giữa mọi cặp điểm thử: đo bằng phép px → mm của module so với khoảng cách thật (không phụ thuộc gốc / hướng trục).</summary>
        private static (double Mean, double Max) DistErr(CalibScene s, List<PointD> mm, Func<PointD, PointD> pxToMm)
        {
            var meas = mm.Select(p => pxToMm(s.ToPixel(p.X, p.Y))).ToList();
            var errs = new List<double>();
            for (var i = 0; i < mm.Count; i++)
                for (var j = i + 1; j < mm.Count; j++)
                {
                    var truth = Math.Sqrt(Math.Pow(mm[i].X - mm[j].X, 2) + Math.Pow(mm[i].Y - mm[j].Y, 2));
                    var got = Math.Sqrt(Math.Pow(meas[i].X - meas[j].X, 2) + Math.Pow(meas[i].Y - meas[j].Y, 2));
                    errs.Add(Math.Abs(got - truth));
                }
            return (errs.Average(), errs.Max());
        }

        private static CogImage8Grey Cog(byte[] g, int w, int h) { using (var b = CalibScene.ToBitmap(g, w, h)) return new CogImage8Grey(b); }

        private List<PointD> Corners(CogCalibCheckerboard c) =>
            Enumerable.Range(0, c.NumPoints).Select(i => new PointD(c.GetUncalibratedPointX(i), c.GetUncalibratedPointY(i))).ToList();

        // ===================================================================================================

        [Theory]
        [InlineData(0.05, 0.0)]
        [InlineData(0.05, 12.0)]
        [InlineData(0.05, -35.0)]
        [InlineData(0.03, 7.0)]
        [InlineData(0.08, 25.0)]
        public void Checkerboard_Linear_RecoversScale_AndMeasuresDistances(double scale, double rot)
        {
            var s = new CalibScene { Scale = scale, RotDeg = rot, Tile = 5 };
            // bàn cờ vừa khung với mọi tỉ lệ: số ô theo tỉ lệ
            s.Cols = (int)Math.Min(16, 1100 * scale / s.Tile); s.Rows = (int)Math.Min(12, 800 * scale / s.Tile);
            var bw = s.Cols * s.Tile / scale; var bh = s.Rows * s.Tile / scale;
            s.Cx = s.W / 2.0 - (Math.Cos(rot * Math.PI / 180) * bw - Math.Sin(rot * Math.PI / 180) * bh) / 2;
            s.Cy = s.H / 2.0 - (Math.Sin(rot * Math.PI / 180) * bw + Math.Cos(rot * Math.PI / 180) * bh) / 2;
            var g = s.RenderBoard();
            var (msg, res, tool) = Checkerboard("calboard", "cb", Cog(g, s.W, s.H), s.Tile);
            var name = $"1_tuyen_tinh_{scale.ToString("0.00", Ic)}_{rot.ToString("0", Ic)}deg";
            var img = _rep.SaveImage(name, g, s.W, s.H, tool.Calibration.Calibrated ? Corners(tool.Calibration) : null);
            Assert.True(tool.Calibration.Calibrated, msg);
            Assert.Equal(NodeStatus.Ok, res.Status);
            var cal = (CalibG)res.Output("cal");
            var (mean, max) = DistErr(s, TestPoints(s, 20, 1), p => { var q = cal.Map(p.X, p.Y); return new PointD(q.X, q.Y); });
            var scaleErr = Math.Abs(cal.Scale - scale) / scale * 100;
            _rep.Add("1. Bàn cờ tuyến tính (calboard) — đủ tỉ lệ / góc xoay",
                $"- **{scale} mm/px, xoay {rot}°**: {tool.Calibration.NumPoints} góc · RMS {F(tool.Calibration.ComputedRMSError)} mm · tỉ lệ đo {F(cal.Scale, "0.000000")} (lệch {F(scaleErr, "0.000")} %) · sai số khoảng cách 190 cặp: TB {F(mean)} / max {F(max)} mm → {(max < 0.5 * scale ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng ½ px = {F(0.5 * scale)} mm) · ![]({img})");
            Assert.True(scaleErr < 0.3, $"tỉ lệ lệch {scaleErr:0.000} %");
            Assert.True(max < 0.5 * scale, $"sai số khoảng cách max {max:0.0000} mm");
        }

        [Fact]
        public void Checkerboard_HarshImage_NoiseBlurUnevenLight()
        {
            var s = new CalibScene { Scale = 0.05, RotDeg = 4, Noise = 12, Blur = 2, Gradient = 90 };
            var g = s.RenderBoard();
            var (msg, res, tool) = Checkerboard("calboard", "cb", Cog(g, s.W, s.H), s.Tile);
            var img = _rep.SaveImage("2_anh_xau", g, s.W, s.H, tool.Calibration.Calibrated ? Corners(tool.Calibration) : null);
            Assert.True(tool.Calibration.Calibrated, msg);
            var cal = (CalibG)res.Output("cal");
            var (mean, max) = DistErr(s, TestPoints(s, 20, 2), p => { var q = cal.Map(p.X, p.Y); return new PointD(q.X, q.Y); });
            _rep.Add("2. Ảnh xấu: nhiễu σ=12, mờ 5 px, sáng lệch 90 mức xám",
                $"- {tool.Calibration.NumPoints} góc · RMS {F(tool.Calibration.ComputedRMSError)} mm · sai số khoảng cách TB {F(mean)} / max {F(max)} mm → {(max < 0.05 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 1 px = 0.05 mm) · ![]({img})");
            Assert.True(max < 0.05, $"max {max:0.0000}");
        }

        [Fact]
        public void Distortion_LinearVsWarp_CalOutputAndVisionProTransform()
        {
            var s = new CalibScene { Scale = 0.05, RotDeg = 3, K1 = -0.06, Cols = 15, Rows = 11, Cx = 420, Cy = 330 };
            var g = s.RenderBoard();
            var img = Cog(g, s.W, s.H);
            var lin = Checkerboard("calboard", "lin", img, s.Tile);
            var warp = Checkerboard("distort", "warp", img, s.Tile);
            var file = _rep.SaveImage("3_meo_k1", g, s.W, s.H, warp.Tool.Calibration.Calibrated ? Corners(warp.Tool.Calibration) : null);
            Assert.True(lin.Tool.Calibration.Calibrated, lin.Msg);
            Assert.True(warp.Tool.Calibration.Calibrated, warp.Msg);
            var pts = TestPoints(s, 20, 3);
            var linCal = (CalibG)lin.Res.Output("cal"); var warpCal = (CalibG)warp.Res.Output("cal");
            var eLin = DistErr(s, pts, p => { var q = linCal.Map(p.X, p.Y); return new PointD(q.X, q.Y); });
            var eWarpPort = DistErr(s, pts, p => { var q = warpCal.Map(p.X, p.Y); return new PointD(q.X, q.Y); });
            var t = warp.Tool.Calibration.GetComputedUncalibratedFromCalibratedTransform().InvertBase();
            var eWarpVp = DistErr(s, pts, p => { t.MapPoint(p.X, p.Y, out var x, out var y); return new PointD(x, y); });
            _rep.Add("3. Ống kính méo (k1 = −0.06, góc ảnh lệch ~6 %)",
                $"- Tuyến tính (calboard): RMS {F(lin.Tool.Calibration.ComputedRMSError)} mm · sai số khoảng cách TB {F(eLin.Mean)} / max {F(eLin.Max)} mm\n" +
                $"- Hiệu chuẩn méo (distort), phép biến đổi VisionPro đầy đủ: RMS {F(warp.Tool.Calibration.ComputedRMSError)} mm · TB {F(eWarpVp.Mean)} / max {F(eWarpVp.Max)} mm\n" +
                $"- Hiệu chuẩn méo, cổng \"Hiệu chuẩn\" đưa sang module app (Chuyển đổi hiệu chuẩn / tỷ lệ / ánh xạ): TB {F(eWarpPort.Mean)} / max {F(eWarpPort.Max)} mm\n" +
                $"- Ảnh: ![]({file})");
            Assert.True(eWarpVp.Max < 0.05, $"VisionPro warp max {eWarpVp.Max:0.0000}");
            Assert.True(eWarpVp.Max < eLin.Max / 3, "hiệu chuẩn méo phải tốt hơn hẳn tuyến tính");
            Assert.True(eWarpPort.Max < 0.05, $"cổng Hiệu chuẩn của module méo bỏ mất hiệu chỉnh méo: max {eWarpPort.Max:0.0000} mm");
        }

        [Fact]
        public void WrongTileSize_ScalesResultProportionally_AndNoBoard_GivesClearMessage()
        {
            var s = new CalibScene();
            var img = Cog(s.RenderBoard(), s.W, s.H);
            var (_, res, _) = Checkerboard("calboard", "wrong", img, 4);   // thật 5 mm, nhập nhầm 4 mm
            var k = ((CalibG)res.Output("cal")).Scale / s.Scale;
            var blank = new byte[s.W * s.H]; for (var i = 0; i < blank.Length; i++) blank[i] = 128;
            var (msg, res2, tool) = Checkerboard("calboard", "blank", Cog(blank, s.W, s.H), 5);
            _rep.Add("4. Nhập sai / thiếu dữ liệu",
                $"- Nhập cạnh ô 4 mm cho bàn cờ 5 mm: tỉ lệ đo = {F(k, "0.000")} × thật (kỳ vọng 0.800) → kết quả sai đúng tỉ lệ, cần nhập đúng cạnh ô\n" +
                $"- Ảnh không có bàn cờ: \"{msg}\" · chạy module: {res2.Status} — \"{res2.Summary}\"");
            Assert.Equal(0.8, k, 2);
            Assert.False(tool.Calibration.Calibrated);
            Assert.Equal(NodeStatus.Error, res2.Status);
        }

        [Fact]
        public void Checkerboard_SavedAndReloaded_GivesSameCalibration()
        {
            var s = new CalibScene { RotDeg = 8 };
            var img = Cog(s.RenderBoard(), s.W, s.H);
            var (_, res, _) = Checkerboard("calboard", "keep", img, s.Tile);
            _store.Save(_doc, _doc.Find("keep"));
            var store2 = new VisionProToolStore(_dir);
            var t2 = store2.Get<CogCalibCheckerboardTool>(_doc, _doc.Find("keep"));
            var c1 = (CalibG)res.Output("cal"); var c2 = VpCheckerboardNode.ToCalib(t2.Calibration);
            var d = Enumerable.Range(0, 5).Select(i => { var a = c1.Map(200 + i * 250, 300 + i * 120); var b = c2.Map(200 + i * 250, 300 + i * 120); return Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2)); }).Max();
            // .calib cho module "Nạp hiệu chuẩn"
            var path = Path.Combine(_dir, "board.calib"); c1.Save(path);
            var load = RunNode("loadcal", "lc", new Dictionary<string, object>(), new Dictionary<string, string> { ["path"] = path });
            var c3 = (CalibG)load.Output("cal");
            var d3 = Math.Abs(c3.Map(900, 700).X - c1.Map(900, 700).X) + Math.Abs(c3.Map(900, 700).Y - c1.Map(900, 700).Y);
            File.WriteAllText(path, "{ hỏng");
            var bad = RunNode("loadcal", "lc", new Dictionary<string, object>());
            _rep.Add("5. Lưu / nạp lại",
                $"- Lưu .vpp rồi mở lại bằng kho tool mới: còn hiệu chuẩn = {t2.Calibration.Calibrated} · lệch phép đổi {F(d, "0.000000")} mm\n" +
                $"- Ghi .calib → module \"Nạp hiệu chuẩn\": {load.Summary} · lệch {F(d3, "0.000000")} mm\n" +
                $"- File .calib hỏng: {bad.Status} — \"{bad.Summary}\"");
            Assert.True(t2.Calibration.Calibrated);
            Assert.True(d < 1e-6 && d3 < 1e-6);
            Assert.Equal(NodeStatus.Error, bad.Status);
        }

        /// <summary>
        /// Hiệu chuẩn N điểm đầu-cuối: camera đứng yên, robot đưa mark tròn tới 9 vị trí đã biết (mm) → ảnh giả lập → Blob VisionPro
        /// lấy tâm mark → module "Hiệu chuẩn N điểm" → kiểm sai số tại 25 điểm khác.
        /// </summary>
        [Theory]
        [InlineData(0.0, 0)]
        [InlineData(8.0, 1)]
        public void NPoint_EndToEnd_FromSimulatedMarkImages(double noise, int blur)
        {
            var s = new CalibScene { Scale = 0.04, RotDeg = -18, Cx = 300, Cy = 1150, Noise = noise, Blur = blur };
            var robot = new List<PointD>();
            for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) robot.Add(new PointD(5 + j * 18, -2 - i * 12));
            var pairs = new List<string>(); var found = new List<PointD>(); byte[] last = null;
            if (_doc.Find("mk") == null) _doc.Nodes.Add(SampleFlows.NewNode(_reg, "blob", "mk", 0, 0));
            var bt = _store.Get<CogBlobTool>(_doc, _doc.Find("mk"));
            bt.RunParams.SegmentationParams.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            bt.RunParams.SegmentationParams.HardFixedThreshold = 128;
            bt.RunParams.SegmentationParams.Polarity = CogBlobSegmentationPolarityConstants.LightBlobs;
            bt.RunParams.ConnectivityMinPixels = 200;
            foreach (var p in robot)
            {
                last = s.RenderMark(p.X, p.Y, 2.5);
                var img = Cog(last, s.W, s.H);
                var r = RunNode("blob", "mk", new Dictionary<string, object> { ["img"] = img },
                    new Dictionary<string, string> { ["polarity"] = "Sáng trên nền tối", ["thr"] = "128", ["minArea"] = "200", ["maxCount"] = "10" }, img);
                var b = ((List<CogBlobResult>)r.Output("blobs")).OrderByDescending(x => x.Area).First();
                found.Add(new PointD(b.CenterOfMassX, b.CenterOfMassY));
                pairs.Add(string.Format(Ic, "{0},{1},{2},{3}", b.CenterOfMassX, b.CenterOfMassY, p.X, p.Y));
            }
            var cr = RunNode("caln", "n9", new Dictionary<string, object>(), new Dictionary<string, string> { ["pairs"] = string.Join("; ", pairs), ["maxRms"] = "0.02" });
            Assert.Equal(NodeStatus.Ok, cr.Status);
            var cal = (CalibG)cr.Output("cal");
            var rnd = new Random(5); var errs = new List<double>();
            for (var k = 0; k < 25; k++)
            {
                var w = new PointD(rnd.NextDouble() * 40, -rnd.NextDouble() * 26);
                var px = s.ToPixel(w.X, w.Y);
                var m = RunNode("coord", "cv", new Dictionary<string, object> { ["geo"] = new PointG(px.X, px.Y), ["cal"] = cal });
                errs.Add(Math.Sqrt(Math.Pow((double)m.Output("x") - w.X, 2) + Math.Pow((double)m.Output("y") - w.Y, 2)));
            }
            var file = _rep.SaveImage($"6_npoint_nhieu{noise.ToString("0", Ic)}", last, s.W, s.H, found, robot.Select(p => s.ToPixel(p.X, p.Y)));
            _rep.Add("6. Hiệu chuẩn N điểm (9 vị trí robot, ảnh mark giả lập → Blob → N điểm → Chuyển đổi)",
                $"- Nhiễu σ={noise}, mờ {blur}: tỉ lệ {F(cal.Scale, "0.000000")} (thật {s.Scale}) · RMS khớp {F(cal.Rms)} mm · sai số tọa độ tuyệt đối tại 25 điểm: TB {F(errs.Average())} / max {F(errs.Max())} mm → {(errs.Max() < 0.02 ? "ĐẠT" : "KHÔNG ĐẠT")} (ngưỡng 0.02 mm) · ![]({file}) (đỏ: tâm Blob tìm được, xanh: vị trí thật)");
            Assert.True(errs.Max() < 0.02, $"max {errs.Max():0.0000} mm");
        }

        [Fact]
        public void CameraMapping_TwoCameras_PointLandsOnTruePixel()
        {
            var a = new CalibScene { Scale = 0.05, RotDeg = 5, Cx = 100, Cy = 80 };
            var b = new CalibScene { Scale = 0.08, RotDeg = -20, Cx = 900, Cy = 150 };
            CalibG Fit(CalibScene s)
            {
                var pairs = new List<(double, double, double, double)>();
                for (var i = 0; i < 3; i++) for (var j = 0; j < 3; j++) { var w = new PointD(j * 20, i * 15); var p = s.ToPixel(w.X, w.Y); pairs.Add((p.X, p.Y, w.X, w.Y)); }
                return CalibG.FitAffine(pairs);
            }
            var ca = Fit(a); var cb = Fit(b);
            var errs = new List<double>();
            var rnd = new Random(9);
            for (var k = 0; k < 20; k++)
            {
                var w = new PointD(rnd.NextDouble() * 40, rnd.NextDouble() * 30);
                var pa = a.ToPixel(w.X, w.Y); var pb = b.ToPixel(w.X, w.Y);
                var r = RunNode("cammap", "map", new Dictionary<string, object> { ["pt"] = new PointG(pa.X, pa.Y), ["calA"] = ca, ["calB"] = cb });
                errs.Add(Math.Sqrt(Math.Pow((double)r.Output("x") - pb.X, 2) + Math.Pow((double)r.Output("y") - pb.Y, 2)));
            }
            var noB = RunNode("cammap", "map", new Dictionary<string, object> { ["pt"] = new PointG(500, 400), ["calA"] = ca });
            var wa = a.ToMm(500, 400);
            _rep.Add("7. Ánh xạ camera A → B",
                $"- 20 điểm: sai số pixel camera B TB {F(errs.Average(), "0.000000")} / max {F(errs.Max(), "0.000000")} px\n" +
                $"- Không nối camera B: trả tọa độ thực ({F((double)noB.Output("x"), "0.000")}; {F((double)noB.Output("y"), "0.000")}) mm — thật ({F(wa.X, "0.000")}; {F(wa.Y, "0.000")})");
            Assert.True(errs.Max() < 1e-6);
        }
    }
}
#endif
