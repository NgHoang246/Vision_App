using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using Xunit;
#if HAS_VISIONPRO
using Cognex.VisionPro;
using VisionApp.Flow.VisionPro;
#endif

namespace VisionApp.Flow.Tests
{
    /// <summary>Tool còn thiếu so với hướng dẫn VisionMaster / DobotVisionStudio (nhóm D).</summary>
    public class GuideToolsTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();

        private NodeResult Run(string type, Dictionary<string, object> inputs, Dictionary<string, string> p = null, string id = "n1", FlowDocument doc = null, bool hold = false)
        {
            doc = doc ?? new FlowDocument { CameraId = "L1" };
            var node = doc.Find(id) ?? SampleFlows.NewNode(_reg, type, id, 0, 0);
            if (doc.Find(id) == null) doc.Nodes.Add(node);
            foreach (var kv in p ?? new Dictionary<string, string>()) node.Params[kv.Key] = kv.Value;
            var t = _reg.Get(type);
            return t.Execute(new NodeContext(doc, node, SimulatedImages.Frame(1), inputs,
                k => node.Params.TryGetValue(k, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == k)?.Default) { HoldImage = hold });
        }

        private static Dictionary<string, object> In(params (string, object)[] kv) => kv.ToDictionary(x => x.Item1, x => x.Item2);

        [Fact]
        public void Bisector_Median_Parallel_Perpendicular()
        {
            var h = new LineG(0, 0, 0); var v = new LineG(10, 0, Math.PI / 2);
            var b = Run("anglebis", In(("a", h), ("b", v)));
            Assert.Equal(NodeStatus.Ok, b.Status);
            Assert.Equal(10, ((PointG)b.Output("pt")).X, 6);
            Assert.Equal(45, Math.Abs((double)b.Output("ang")), 6);
            Assert.Equal(NodeStatus.Ng, Run("anglebis", In(("a", h), ("b", new LineG(0, 5, Math.PI)))).Status); // song song

            // Hai đường song song ngược chiều cách 20 → đường giữa y = 10
            var m = Run("medianline", In(("a", h), ("b", new LineG(5, 20, Math.PI))));
            Assert.Equal(20, (double)m.Output("dist"), 6);
            Assert.Equal(10, ((LineG)m.Output("line")).Y, 6);

            var par = (LineG)Run("parline", In(("line", h), ("pt", new PointG(3, 7)))).Output("line");
            Assert.Equal(7, par.Y, 6); Assert.Equal(0, par.AngleRad, 6);
            var off = Run("parline", In(("line", h)), new Dictionary<string, string> { ["offset"] = "15" });
            Assert.Equal(15, (double)off.Output("dist"), 6);

            var pp = Run("perpline", In(("line", h), ("pt", new PointG(4, 9))));
            Assert.Equal(9, (double)pp.Output("dist"), 6);
            Assert.Equal(4, ((PointG)pp.Output("foot")).X, 6); Assert.Equal(0, ((PointG)pp.Output("foot")).Y, 6);
        }

        [Fact]
        public void PointCircle_StringCompare_PointSet()
        {
            var r = Run("p2c", In(("pt", new PointG(3, 4)), ("c", new CircleG(0, 0, 10))));
            Assert.Equal(5, (double)r.Output("d"), 6); Assert.Equal(5, (double)r.Output("dc"), 6); Assert.True((bool)r.Output("inside"));

            var s = Run("strcmp", In(("text", " lot-B ")), new Dictionary<string, string> { ["ref"] = "LOT-A; LOT-B", ["case"] = "Không" });
            Assert.Equal(NodeStatus.Ok, s.Status); Assert.Equal(2.0, s.Output("index"));
            Assert.Equal(NodeStatus.Ng, Run("strcmp", In(("text", "lot-B")), new Dictionary<string, string> { ["ref"] = "LOT-A; LOT-B" }).Status); // phân biệt hoa thường
            Assert.Equal(1.0, Run("strcmp", In(("text", "ABC123")), new Dictionary<string, string> { ["ref"] = "ABC", ["mode"] = StringCompareNode.StartsWith }).Output("index"));

            var set = Run("ptset", In(("p1", new PointG(0, 0)), ("p3", new CircleG(10, 0, 3))));
            Assert.Equal(2.0, set.Output("n"));
            Assert.Equal(5, ((PointG)set.Output("c")).X, 6);
        }

        [Fact]
        public void PointSetAlign_RecoversRigidMotion_LineAlign()
        {
            var refPts = new[] { new PointG(0, 0), new PointG(100, 0), new PointG(0, 50) };
            double th = 10 * Math.PI / 180, tx = 30, ty = -12;
            var cur = refPts.Select(p => (object)new PointG(Math.Cos(th) * p.X - Math.Sin(th) * p.Y + tx, Math.Sin(th) * p.X + Math.Cos(th) * p.Y + ty)).ToList();
            var r = Run("ptalign", In(("pts", cur)), new Dictionary<string, string> { ["ref"] = "0,0; 100,0; 0,50" });
            Assert.Equal(NodeStatus.Ok, r.Status);
            Assert.Equal(10, (double)r.Output("da"), 6);
            Assert.True((double)r.Output("rms") < 1e-6);
            Assert.Equal(NodeStatus.Error, Run("ptalign", In(("pts", cur.Take(2).ToList())), new Dictionary<string, string> { ["ref"] = "0,0; 100,0; 0,50" }).Status);

            var l = Run("linealign", In(("line", new LineG(0, 5, 2 * Math.PI / 180))), new Dictionary<string, string> { ["refX"] = "0", ["refY"] = "0", ["refA"] = "0" });
            Assert.Equal(2, (double)l.Output("da"), 6);
            Assert.Equal(5, (double)l.Output("dist"), 1);
        }

        [Fact]
        public void ImageBuffer_KeepsPrevious_NotOnRerun()
        {
            ImageBufferNode.Reset();
            var doc = new FlowDocument { CameraId = "L9" };
            object a = "A", b = "B", c = "C";
            Assert.Equal("A", Run("imgbuffer", In(("img", a)), doc: doc).Output("prev"));
            Assert.Equal("A", Run("imgbuffer", In(("img", b)), doc: doc).Output("prev"));
            Assert.Equal("A", Run("imgbuffer", In(("img", c)), doc: doc, hold: true).Output("prev")); // chạy lại để chỉnh: không đẩy C vào
            var r = Run("imgbuffer", In(("img", c)), doc: doc);
            Assert.Equal("B", r.Output("prev")); Assert.Equal(2.0, r.Output("count")); Assert.Equal("B", r.Output("first"));
        }

        [Fact]
        public void GuideTools_AreRegistered()
        {
            foreach (var k in new[] { "anglebis", "medianline", "parline", "perpline", "p2c", "ptset", "ptalign", "linealign", "strcmp", "imgbuffer",
                                      "pixelcount", "enhance", "geotrans", "copyfill", "framemean", "ringexp" })
                Assert.True(_reg.TryGet(k, out _), k);
        }

#if HAS_VISIONPRO
        private static CogImage8Grey Grey(int w, int h, Func<int, int, byte> f)
        {
            var a = new byte[w * h];
            for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) a[y * w + x] = f(x, y);
            var g = new CogImage8Grey(w, h);
            var m = g.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, w, h);
            for (var y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(a, y * w, m.Scan0 + y * m.Stride, w);
            return g;
        }

        private static byte At(CogImage8Grey g, int x, int y)
        {
            var m = g.Get8GreyPixelMemory(CogImageDataModeConstants.Read, x, y, 1, 1);
            return System.Runtime.InteropServices.Marshal.ReadByte(m.Scan0);
        }

        [Fact]
        public void VisionPro_PixelCount_Enhance_GeoTransform_CopyFill_FrameMean_Ring()
        {
            var dir = Path.Combine(Path.GetTempPath(), "va-guide-" + Guid.NewGuid().ToString("N"));
            try
            {
                VisionProSetup.Register(_reg, dir);
                var doc = new FlowDocument { CameraId = "L1", ToolDir = Path.Combine(dir, "t") };
                // 100×80: nửa trái tối (20), nửa phải sáng (220)
                var img = Grey(100, 80, (x, y) => (byte)(x < 50 ? 20 : 220));

                var pc = Run("pixelcount", In(("img", img)), new Dictionary<string, string> { ["lo"] = "200", ["hi"] = "255" }, "pc", doc);
                Assert.Equal(NodeStatus.Ok, pc.Status);
                Assert.Equal(4000.0, pc.Output("count")); Assert.Equal(50.0, (double)pc.Output("ratio"), 3);

                var en = (CogImage8Grey)Run("enhance", In(("img", img)), new Dictionary<string, string> { ["gain"] = "2", ["offset"] = "0", ["gamma"] = "1" }, "en", doc).Output("img");
                Assert.Equal(0, At(en, 10, 10)); Assert.Equal(255, At(en, 90, 10));

                var mark = Grey(100, 80, (x, y) => (byte)(x < 10 && y < 10 ? 255 : 0)); // ô sáng ở góc trên trái
                var r90 = (CogImage8Grey)Run("geotrans", In(("img", mark)), new Dictionary<string, string> { ["op"] = ImageTools.GeoRot90 }, "g1", doc).Output("img");
                Assert.Equal(80, r90.Width); Assert.Equal(100, r90.Height);
                var fh = (CogImage8Grey)Run("geotrans", In(("img", mark)), new Dictionary<string, string> { ["op"] = ImageTools.GeoFlipH }, "g2", doc).Output("img");
                Assert.Equal(255, At(fh, 95, 5)); Assert.Equal(0, At(fh, 5, 5));
                var fv = (CogImage8Grey)Run("geotrans", In(("img", mark)), new Dictionary<string, string> { ["op"] = ImageTools.GeoFlipV }, "g3", doc).Output("img");
                Assert.Equal(255, At(fv, 5, 75)); Assert.Equal(0, At(fv, 5, 5));

                var fill = (CogImage8Grey)Run("copyfill", In(("img", img)), new Dictionary<string, string> { ["x"] = "60", ["y"] = "0", ["w"] = "10", ["h"] = "10", ["value"] = "7" }, "cf", doc).Output("img");
                Assert.Equal(7, At(fill, 65, 5)); Assert.Equal(220, At(fill, 75, 5));
                var crop = (CogImage8Grey)Run("copyfill", In(("img", img)), new Dictionary<string, string> { ["mode"] = ImageTools.CropRect, ["x"] = "45", ["y"] = "0", ["w"] = "10", ["h"] = "5" }, "cr", doc).Output("img");
                Assert.Equal(10, crop.Width); Assert.Equal(20, At(crop, 0, 0)); Assert.Equal(220, At(crop, 9, 0));

                Run("framemean", In(("img", Grey(20, 20, (x, y) => 100))), new Dictionary<string, string> { ["n"] = "2" }, "fm", doc);
                var fm = Run("framemean", In(("img", Grey(20, 20, (x, y) => 200))), new Dictionary<string, string> { ["n"] = "2" }, "fm", doc);
                Assert.Equal(150, At((CogImage8Grey)fm.Output("img"), 3, 3)); Assert.Equal(2.0, fm.Output("n"));

                var ring = Run("ringexp", In(("img", img), ("c", new CircleG(50, 40, 30))), new Dictionary<string, string> { ["r1"] = "10", ["r2"] = "30" }, "rg", doc);
                Assert.Equal(NodeStatus.Ok, ring.Status);
                var ro = (ICogImage)ring.Output("img");
                Assert.True(ro.Width > 0 && ro.Height > 0);
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }
#endif
    }
}
