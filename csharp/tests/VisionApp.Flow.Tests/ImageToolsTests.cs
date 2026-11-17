using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.OpenCv;
using VisionApp.Flow.Samples;
using Xunit;
#if HAS_VISIONPRO
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using VisionApp.Flow.VisionPro;
#endif

namespace VisionApp.Flow.Tests
{
    /// <summary>Đợt 2: module xử lý ảnh (VisionPro thật trên ảnh tổng hợp) và nhóm Học sâu (giải mã đầu ra mô hình OpenCV).</summary>
    public class ImageToolsTests
    {
        [Fact]
        public void EveryVmModule_HasEngineNode()
        {
            var reg = NodeRegistry.CreateSimulated();
            OpenCvSetup.Register(reg);
            foreach (var k in new[] { "multi", "light", "camio", "rect", "quad", "peak", "multiline", "calboard", "distort", "combine", "morph", "binary",
                                      "compute", "clarity", "shade", "normalize", "colorext", "colormeas", "color", "ocv", "arcdef", "linedef", "defcontrast",
                                      "dlcls", "dldet", "dlseg", "dlanom" })
                Assert.True(reg.TryGet(k, out _), k);
            Assert.IsType<DnnDetectNode>(reg.Get("dldet"));
        }

        [Fact]
        public void Spec_WithoutLibrary_ReportsClearly()
        {
            var reg = NodeRegistry.CreateSimulated();
            var doc = new FlowDocument();
            var n = SampleFlows.NewNode(reg, "morph", "n1", 0, 0);
            var r = reg.Get("morph").Execute(new NodeContext(doc, n, Nodes.Simulated.SimulatedImages.Frame(1), new Dictionary<string, object>(), id => null));
            Assert.Equal(NodeStatus.Error, r.Status);
            Assert.Contains("ảnh thật", r.Summary);
        }

        [Fact]
        public void Light_CommandTemplate()
        {
            Assert.Equal("SA0200#", LightNode.Command("S{ch:A}{v:0000}#", 1, 200));
            Assert.Equal("CH2=50\r\n", LightNode.Command("CH{ch}={v}\\r\\n", 2, 50));
        }

        // ---------------- OpenCV: giải mã đầu ra mô hình ----------------

        [Fact]
        public void Dnn_Softmax_And_Mask()
        {
            var p = DnnClassifyNode.Softmax(new[] { 1f, 3f, 0f });
            Assert.Equal(1, Array.IndexOf(p, p.Max()));
            Assert.Equal(1, p.Sum(), 4);
            Assert.Equal(new[] { 0.2f, 0.8f }, DnnClassifyNode.Softmax(new[] { 0.2f, 0.8f })); // đã là xác suất

            // 2 lớp, ảnh 2×2: lớp 1 thắng ở điểm 1 và 3
            var m = DnnSegmentNode.Mask(new float[] { 5, 0, 5, 0, /* lớp 1 */ 0, 9, 0, 9 }, 2, 2, 2, 1);
            Assert.Equal(new byte[] { 0, 255, 0, 255 }, m);
        }

        [Fact]
        public void Dnn_DecodeYolo_v8_and_v5()
        {
            // YOLOv8 [1, 4+2 lớp, 3 khung]: khung 0 lớp 1 điểm 0.9; khung 1 điểm thấp; khung 2 trùng khung 0 (bị NMS bỏ)
            // (mô hình thật có hàng nghìn khung ≫ 4 + số lớp; ở đây 10 khung, 7 khung cuối điểm thấp)
            float[] Row(float a1, float a2, float a3, float pad) => new[] { a1, a2, a3 }.Concat(Enumerable.Repeat(pad, 7)).ToArray();
            var v8 = Row(100, 50, 100, 5).Concat(Row(100, 50, 102, 5)).Concat(Row(40, 10, 40, 2)).Concat(Row(20, 10, 20, 2))
                .Concat(Row(0.1f, 0.2f, 0.1f, 0.1f)).Concat(Row(0.9f, 0.1f, 0.8f, 0.1f)).ToArray();
            var area = new OpenCvSharp.Rect(1000, 500, 640, 640); // vùng ROI: cộng gốc vùng, tỉ lệ 1
            var d = DnnDetectNode.Decode(v8, new[] { 1, 6, 10 }, 640, area, 0.5f, 0.45f);
            Assert.Single(d);
            Assert.Equal(1, d[0].Cls);
            Assert.Equal(1100, d[0].Box.X, 3);
            Assert.Equal(600, d[0].Box.Y, 3);

            // YOLOv5 [1, 8 khung, 5+1 lớp] (mô hình thật có hàng nghìn khung ≫ số cột), ảnh mô hình 320 → vùng 640 (tỉ lệ 2)
            var v5 = new List<float> { 160, 160, 32, 32, 0.9f, 0.8f };
            for (var i = 0; i < 7; i++) v5.AddRange(new[] { 10f, 10, 4, 4, 0.1f, 0.9f });
            var d5 = DnnDetectNode.Decode(v5.ToArray(), new[] { 1, 8, 6 }, 320, new OpenCvSharp.Rect(0, 0, 640, 640), 0.5f, 0.45f);
            Assert.Single(d5);
            Assert.Equal(320, d5[0].Box.X, 3);
            Assert.Equal(64, d5[0].Box.W, 3);
        }

        [Fact]
        public void Dnn_MissingModel_IsError()
        {
            var reg = NodeRegistry.CreateSimulated(); OpenCvSetup.Register(reg);
            var n = SampleFlows.NewNode(reg, "dlcls", "n1", 0, 0);
            n.Params["model"] = @"C:\khong-co\model.onnx";
            var r = reg.Get("dlcls").Execute(new NodeContext(new FlowDocument(), n, Nodes.Simulated.SimulatedImages.Frame(1), new Dictionary<string, object>(), id => n.Params.TryGetValue(id, out var v) ? v : reg.Get("dlcls").Params.First(p => p.Id == id).Default));
            Assert.Equal(NodeStatus.Error, r.Status);
            Assert.Contains("Không có file mô hình", r.Summary);
        }

#if HAS_VISIONPRO
        // ---------------- VisionPro thật ----------------

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va-img2-" + Guid.NewGuid().ToString("N"));

        /// <summary>Ảnh 640×480 nền tối, hình chữ nhật sáng xoay 30° tâm (320; 240) cỡ 200×100; tùy chọn thêm chấm sáng (vết bẩn).</summary>
        private static CogImage8Grey Scene(bool spot = false, int bg = 30, int fg = 220)
        {
            using (var bmp = new Bitmap(640, 480))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(bg, bg, bg));
                g.TranslateTransform(320, 240); g.RotateTransform(30);
                using (var b = new SolidBrush(Color.FromArgb(fg, fg, fg))) g.FillRectangle(b, -100, -50, 200, 100);
                g.ResetTransform();
                if (spot) g.FillEllipse(Brushes.White, 520, 80, 14, 14);
                return new CogImage8Grey(bmp);
            }
        }

        private (NodeRegistry Reg, VisionProToolStore Store, FlowDocument Doc) Setup()
        {
            var reg = NodeRegistry.CreateSimulated();
            var store = VisionProSetup.Register(reg, _dir);
            return (reg, store, new FlowDocument { CameraId = "L1", ToolDir = Path.Combine(_dir, "draft", "tools") });
        }

        private static NodeResult Run(NodeRegistry reg, FlowDocument doc, string type, Dictionary<string, object> inputs, Dictionary<string, string> p = null, string id = "n1")
        {
            var n = doc.Find(id) ?? SampleFlows.NewNode(reg, type, id, 0, 0);
            if (doc.Find(id) == null) doc.Nodes.Add(n);
            foreach (var kv in p ?? new Dictionary<string, string>()) n.Params[kv.Key] = kv.Value;
            var t = reg.Get(type);
            return t.Execute(new NodeContext(doc, n, new FrameInput(1, inputs.Values.OfType<ICogImage>().FirstOrDefault()), inputs,
                k => n.Params.TryGetValue(k, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == k)?.Default));
        }

        private static void LightBlobs(VisionProToolStore s, FlowDocument doc, string id)
        {
            var bl = s.Get<CogBlobTool>(doc, doc.Find(id));
            bl.RunParams.SegmentationParams.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            bl.RunParams.SegmentationParams.HardFixedThreshold = 128;
            bl.RunParams.SegmentationParams.Polarity = CogBlobSegmentationPolarityConstants.LightBlobs;
        }

        [Fact]
        public void Rect_Quad_Peak_FindRotatedRectangle()
        {
            var (reg, store, doc) = Setup();
            var img = Scene();
            Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, id: "r"); LightBlobs(store, doc, "r");
            var r = Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, id: "r");
            Assert.Equal(NodeStatus.Ok, r.Status);
            Assert.InRange(((PointG)r.Output("center")).X, 318, 322);
            Assert.InRange(((PointG)r.Output("center")).Y, 238, 242);
            var w = Math.Max((double)r.Output("w"), (double)r.Output("h")); var h = Math.Min((double)r.Output("w"), (double)r.Output("h"));
            Assert.InRange(w, 195, 206); Assert.InRange(h, 95, 106);
            var ang = ((double)r.Output("ang") % 90 + 90) % 90;
            Assert.True(Math.Abs(ang - 30) < 2 || Math.Abs(ang - 60) < 2, "góc " + ang);

            Run(reg, doc, "quad", new Dictionary<string, object> { ["img"] = img }, id: "q"); LightBlobs(store, doc, "q");
            var q = Run(reg, doc, "quad", new Dictionary<string, object> { ["img"] = img }, id: "q");
            Assert.Equal(NodeStatus.Ok, q.Status);
            var corners = new[] { "p1", "p2", "p3", "p4" }.Select(k => (PointG)q.Output(k)).ToList();
            // Góc của hình chữ nhật xoay 30° quanh (320; 240), nửa cạnh (100; 50)
            var truth = new[] { (-100, -50), (100, -50), (100, 50), (-100, 50) }.Select(c =>
                new PointG(320 + c.Item1 * Math.Cos(Math.PI / 6) - c.Item2 * Math.Sin(Math.PI / 6), 240 + c.Item1 * Math.Sin(Math.PI / 6) + c.Item2 * Math.Cos(Math.PI / 6))).ToList();
            foreach (var t in truth) Assert.True(corners.Min(c => GeometryMath.Distance(c, t)) < 4, $"thiếu góc ({t.X:0}; {t.Y:0})");

            Run(reg, doc, "peak", new Dictionary<string, object> { ["img"] = img }, id: "p"); LightBlobs(store, doc, "p");
            var pk = Run(reg, doc, "peak", new Dictionary<string, object> { ["img"] = img }, new Dictionary<string, string> { ["dir"] = ImageTools.DirUp }, "p");
            Assert.InRange((double)pk.Output("y"), truth.Min(t => t.Y) - 2, truth.Min(t => t.Y) + 2);   // đỉnh trên cùng = góc cao nhất
        }

        [Fact]
        public void Rect_MinAreaBox_IgnoresBorderBlob()
        {
            // Chữ nhật 300×100 (170..470; 190..290) có tai 40×40 phía trên góc phải → hộp bao nhỏ nhất 300×140, góc 0°
            // (hộp theo trục quán tính bị xoay lệch). Dải sáng lớn chạm mép trái ảnh là nền, phải bỏ qua.
            CogImage8Grey img;
            using (var bmp = new Bitmap(640, 480))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(30, 30, 30));
                using (var b = new SolidBrush(Color.FromArgb(220, 220, 220)))
                {
                    g.FillRectangle(b, 170, 190, 300, 100);
                    g.FillRectangle(b, 430, 150, 40, 40);
                    g.FillRectangle(b, 0, 0, 90, 480);
                }
                img = new CogImage8Grey(bmp);
            }
            var (reg, store, doc) = Setup();
            Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, id: "r"); LightBlobs(store, doc, "r");
            var r = Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, new Dictionary<string, string> { ["pick"] = "Lớn nhất" }, "r");
            Assert.Equal(NodeStatus.Ok, r.Status);
            Assert.InRange(((PointG)r.Output("center")).X, 318, 322);
            Assert.InRange(((PointG)r.Output("center")).Y, 218, 222);
            Assert.InRange((double)r.Output("w"), 297, 303);
            Assert.InRange((double)r.Output("h"), 137, 143);
            Assert.InRange((double)r.Output("ang"), -1, 1);
            // Đồ họa khung = 4 góc thật của vật (sai số biên blob ±2 px)
            var poly = r.Graphics.Last(x => x.Kind == GraphicKind.Polygon && x.Color == GraphicColor.Ok).Points;
            foreach (var t in new[] { new PointD(170, 150), new PointD(470, 150), new PointD(470, 290), new PointD(170, 290) })
                Assert.True(poly.Min(p => Math.Abs(p.X - t.X) + Math.Abs(p.Y - t.Y)) < 4, $"thiếu góc ({t.X}; {t.Y})");

            // Vùng loại trừ phủ cái tai → blob chỉ còn chữ nhật 300×100; viền vùng loại trừ vẽ đỏ nét đứt
            Settings.MaskList.Write(doc.Find("r"), new[] { new double[] { 420, 140, 480, 140, 480, 189, 420, 189 } });
            var m = Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, id: "r");
            Assert.Equal(NodeStatus.Ok, m.Status);
            Assert.InRange((double)m.Output("h"), 97, 103);
            Assert.InRange(((PointG)m.Output("center")).Y, 238, 242);
            Assert.Contains(m.Graphics, x => x.Kind == GraphicKind.Polygon && x.Color == GraphicColor.Ng && x.Dashed);
            Settings.MaskList.Write(doc.Find("r"), null);
            Assert.InRange((double)Run(reg, doc, "rect", new Dictionary<string, object> { ["img"] = img }, id: "r").Output("h"), 137, 143); // bỏ mặt nạ
        }

        [Fact]
        public void Morph_Binary_Compute_Combine_Normalize_Shade()
        {
            var (reg, store, doc) = Setup();
            var img = Scene();
            var bin = Run(reg, doc, "binary", new Dictionary<string, object> { ["img"] = img }, new Dictionary<string, string> { ["lo"] = "128", ["hi"] = "255" }, "b");
            Assert.Equal(NodeStatus.Ok, bin.Status);
            Assert.InRange((double)bin.Output("white"), 5.5, 7.5);    // 200×100 / 640×480 ≈ 6.5 %

            var ero = Run(reg, doc, "morph", new Dictionary<string, object> { ["img"] = bin.Output("img") }, new Dictionary<string, string> { ["op"] = ImageTools.MorphErode, ["w"] = "15", ["h"] = "15" }, "m");
            var after = Run(reg, doc, "binary", new Dictionary<string, object> { ["img"] = ero.Output("img") }, new Dictionary<string, string> { ["lo"] = "128" }, "b2");
            Assert.True((double)after.Output("white") < (double)bin.Output("white") - 1, "co ảnh phải giảm vùng trắng");

            var diff = Run(reg, doc, "compute", new Dictionary<string, object> { ["img"] = img, ["img2"] = Scene(spot: true) }, new Dictionary<string, string> { ["op"] = ImageTools.CmpAbs }, "c");
            var dw = Run(reg, doc, "binary", new Dictionary<string, object> { ["img"] = diff.Output("img") }, new Dictionary<string, string> { ["lo"] = "100" }, "b3");
            Assert.InRange((double)dw.Output("white"), 0.01, 0.2);      // chỉ chấm bẩn khác nhau

            var comb = Run(reg, doc, "combine", new Dictionary<string, object> { ["img"] = img, ["img2"] = img }, new Dictionary<string, string> { ["mode"] = "Ngang (A | B)" }, "g");
            Assert.Equal(1280, ((ICogImage)comb.Output("img")).Width);

            Assert.Equal(NodeStatus.Ok, Run(reg, doc, "normalize", new Dictionary<string, object> { ["img"] = img }, null, "nz").Status);
            Assert.Equal(NodeStatus.Ok, Run(reg, doc, "shade", new Dictionary<string, object> { ["img"] = img }, null, "sh").Status);
            var cl = Run(reg, doc, "clarity", new Dictionary<string, object> { ["img"] = img }, null, "cl");
            Assert.Equal(NodeStatus.Ok, cl.Status);
            Assert.True((double)cl.Output("score") > 0);
        }

        [Fact]
        public void ContrastDefect_FindsSpotAgainstGoldenImage()
        {
            var (reg, store, doc) = Setup();
            var good = Scene();
            Run(reg, doc, "defcontrast", new Dictionary<string, object> { ["img"] = good }, id: "d");
            Assert.StartsWith("Đã lấy mẫu", VpContrastDefectNode.TrainGolden(store.Get<Cognex.VisionPro.PatInspect.CogPatInspectTool>(doc, doc.Find("d")), good));
            var ok = Run(reg, doc, "defcontrast", new Dictionary<string, object> { ["img"] = Scene() }, id: "d");
            Assert.Equal(NodeStatus.Ok, ok.Status);
            var bad = Run(reg, doc, "defcontrast", new Dictionary<string, object> { ["img"] = Scene(spot: true) }, id: "d");
            Assert.Equal(NodeStatus.Ng, bad.Status);
            Assert.True((double)bad.Output("count") >= 1);
        }

        [Fact]
        public void OpenCvBitmap_FlowsIntoVisionProTool()
        {
            var (reg, store, doc) = Setup();
            using (var bmp = new Bitmap(320, 240, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Black); g.FillRectangle(Brushes.White, 100, 80, 120, 80); }
                // Mặt nạ của OpenCV (Bitmap) đưa vào Nhị phân hóa VisionPro
                var r = Run(reg, doc, "binary", new Dictionary<string, object> { ["img"] = new FrameInput(1, bmp) }, new Dictionary<string, string> { ["lo"] = "1" }, "b");
                Assert.Equal(NodeStatus.Error, r.Status);   // ảnh màu → báo cần ảnh xám
                using (var g8 = OpenCvSharp.Extensions.BitmapConverter.ToBitmap(OpenCvSharp.Extensions.BitmapConverter.ToMat(bmp).CvtColor(OpenCvSharp.ColorConversionCodes.BGR2GRAY)))
                {
                    r = Run(reg, doc, "binary", new Dictionary<string, object> { ["img"] = new FrameInput(1, g8) }, new Dictionary<string, string> { ["lo"] = "128" }, "b8");
                    Assert.Equal(NodeStatus.Ok, r.Status);
                    Assert.InRange((double)r.Output("white"), 12, 13);   // 120×80 / 320×240 = 12.5 %
                }
            }
        }
#endif
    }
}
