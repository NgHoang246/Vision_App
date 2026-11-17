using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Settings;
using Xunit;
#if HAS_VISIONPRO
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using Cognex.VisionPro.ID;
using Cognex.VisionPro.PMAlign;
using VisionApp.Flow.VisionPro;
#endif

namespace VisionApp.Flow.Tests
{
    /// <summary>Panel cài đặt tool trong app: hình ROI, chuyển tham số cũ, đọc/ghi tool Cognex thật.</summary>
    public class ToolSettingsTests
    {
        [Fact]
        public void RoiGeometry_CornersRoundTrip()
        {
            var g = RoiGeometry.Rect(120.5, 80.25, 60, 30, 0.6);
            var k = g.Corners();
            var back = RoiGeometry.FromCorners(k[0], k[1], k[3]);
            Assert.Equal(g.CX, back.CX, 6); Assert.Equal(g.CY, back.CY, 6);
            Assert.Equal(g.W, back.W, 6); Assert.Equal(g.H, back.H, 6);
            Assert.Equal(g.Angle, back.Angle, 6);
        }

        [Fact]
        public void ToolOwnedParams_MarkedOnVisionToolsOnly()
        {
            var reg = NodeRegistry.CreateSimulated();
            Assert.Contains(reg.Get("blob").Params, p => p.Id == "thr" && p.ToolOwned);
            Assert.Contains(reg.Get("blob").Params, p => p.Id == "maxCount" && !p.ToolOwned); // tiêu chí của app giữ trong flow
            Assert.Contains(reg.Get("patmax").Params, p => p.Id == "minScore" && p.ToolOwned);
            Assert.DoesNotContain(reg.Get("ocr").Params, p => p.ToolOwned);
            Assert.DoesNotContain(reg.Get("limit").Params, p => p.ToolOwned);
        }

#if HAS_VISIONPRO
        private static string TempDir()
        {
            var d = Path.Combine(Path.GetTempPath(), "vapp-tools-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>Ảnh xám có một hình chữ nhật sáng (mẫu PatMax / blob).</summary>
        private static CogImage8Grey Image(int w = 320, int h = 240, int x0 = 100, int y0 = 80, int x1 = 180, int y1 = 140)
        {
            var img = new CogImage8Grey(w, h);
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                    img.SetPixel(x, y, (byte)(x >= x0 && x < x1 && y >= y0 && y < y1 ? 220 : 30));
            for (var y = y0 + 15; y < y0 + 30; y++) // chi tiết lệch tâm để pattern có hướng
                for (var x = x0 + 10; x < x0 + 25; x++) img.SetPixel(x, y, 30);
            return img;
        }

        private static (VisionProToolStore Store, NodeRegistry Reg, FlowDocument Doc, FlowNode Node) Setup(string type)
        {
            var reg = NodeRegistry.CreateSimulated();
            var store = VisionProSetup.Register(reg, TempDir());
            var doc = new FlowDocument { CameraId = "CAM9" };
            var node = SampleFlows.NewNode(reg, type, "n1", 0, 0);
            doc.Nodes.Add(node);
            return (store, reg, doc, node);
        }

        private static IDictionary<string, object> In(ICogImage img) => new Dictionary<string, object> { ["img"] = img };

        [Fact]
        public void CogSpace_RectRoundTrip_PixelAndFixtured()
        {
            var img = Image();
            var g = RoiGeometry.Rect(150, 100, 80, 40, 0.3);
            var back = CogSpace.Read(CogSpace.Write(g, img), img);
            Assert.Equal(g.CX, back.CX, 4); Assert.Equal(g.W, back.W, 4); Assert.Equal(g.Angle, back.Angle, 4);

            // Ảnh đã qua Fixture (dịch + xoay): vùng lưu trong hệ tọa độ chi tiết, hiển thị vẫn đúng pixel
            var fx = new CogFixtureTool { InputImage = img };
            fx.RunParams.UnfixturedFromFixturedTransform = new CogTransform2DLinear { TranslationX = 40, TranslationY = 25, Rotation = 0.5 };
            fx.Run();
            var fixtured = fx.OutputImage;
            var region = (CogRectangleAffine)CogSpace.Write(g, fixtured);
            Assert.NotEqual(g.CX, region.CenterX, 1); // khác pixel
            back = CogSpace.Read(region, fixtured);
            Assert.Equal(g.CX, back.CX, 4); Assert.Equal(g.CY, back.CY, 4);
            Assert.Equal(g.W, back.W, 4); Assert.Equal(g.H, back.H, 4);
            Assert.Equal(g.Angle, back.Angle, 4);

            var circle = CogSpace.Read(CogSpace.Write(RoiGeometry.Circle(60, 70, 25), fixtured), fixtured);
            Assert.Equal(RoiShape.Circle, circle.Shape);
            Assert.Equal(25, circle.R, 4); Assert.Equal(60, circle.CX, 4);
        }

        [Fact]
        public void Migrate_MovesLegacyParamsIntoTool_KeepsBoundAndCriteria()
        {
            var (store, reg, doc, node) = Setup("blob");
            node.Params["thr"] = "77"; node.Params["polarity"] = "Sáng trên nền tối"; node.Params["minArea"] = "5"; node.Params["maxCount"] = "2";
            node.Bindings["minArea"] = new ParamBinding { Kind = BindingKind.Expression, Expression = "3 + 4" };

            var s = store.Settings(doc, node, In(Image()));
            Assert.True(s.MigratedLegacy);
            var tool = store.Get<CogBlobTool>(doc, node);
            Assert.Equal(77, tool.RunParams.SegmentationParams.HardFixedThreshold);
            Assert.Equal(CogBlobSegmentationPolarityConstants.LightBlobs, tool.RunParams.SegmentationParams.Polarity);
            Assert.False(node.Params.ContainsKey("thr"));
            Assert.False(node.Params.ContainsKey("polarity"));
            Assert.True(node.Params.ContainsKey("minArea"));   // đang liên kết 🔗 → giữ, vẫn ghi đè lúc chạy
            Assert.Equal("2", node.Params["maxCount"]);         // tiêu chí của app không chuyển

            Assert.False(store.Settings(doc, node, null).MigratedLegacy); // lần sau không chuyển lại
        }

        [Fact]
        public void Migrate_FlowNotSaved_StaleKeysDoNotOverwritePanelEdits()
        {
            var (store, reg, doc, node) = Setup("blob");
            node.Params["thr"] = "77";
            var stale = new Dictionary<string, string>(node.Params);
            var s = store.Settings(doc, node, In(Image()));
            s.Fields.Single(f => f.Id == "thr").Set(150.0);
            s.Save();

            // Mở lại app: flow JSON chưa lưu nên vẫn còn thr=77; tool đọc lại từ .vpp
            var reg2 = NodeRegistry.CreateSimulated();
            var store2 = VisionProSetup.Register(reg2, store.Folder);
            var node2 = SampleFlows.NewNode(reg2, "blob", "n1", 0, 0);
            node2.Params.Clear(); foreach (var kv in stale) node2.Params[kv.Key] = kv.Value;
            var cam = SampleFlows.NewNode(reg2, "camera", "n0", 0, 0);
            var doc2 = new FlowDocument { CameraId = "CAM9", Nodes = { cam, node2 } };
            FlowGraph.Connect(doc2, "n0", "img", "n1", "img", "l1");
            Assert.True(store2.IsMigrated(doc2, node2));

            // Lúc chạy: khóa cũ còn sót không được ghi đè
            var engine = new FlowEngine(reg2, new List<GlobalVariable>());
            var run = engine.Start(doc2, new FrameInput(1, Image(), 320, 240));
            while (!run.IsDone) engine.Step(run);
            Assert.Equal(150, store2.Get<CogBlobTool>(doc2, node2).RunParams.SegmentationParams.HardFixedThreshold);

            // Mở panel: chỉ xóa khóa cũ, giữ giá trị đã chỉnh
            var s2 = store2.Settings(doc2, node2, In(Image()));
            Assert.True(s2.MigratedLegacy);
            Assert.False(node2.Params.ContainsKey("thr"));
            Assert.Equal(150.0, (double)s2.Fields.Single(f => f.Id == "thr").Get());
        }

        [Fact]
        public void IdTool_MultipleRegions_ReadsCodesInRegionOrder()
        {
            var reg = NodeRegistry.CreateSimulated();
            var store = VisionProSetup.Register(reg, TempDir());
            var cam = SampleFlows.NewNode(reg, "camera", "n0", 0, 0);
            var id = SampleFlows.NewNode(reg, "idtool", "n1", 0, 0);
            var doc = new FlowDocument { CameraId = "CAM9", Nodes = { cam, id } };
            FlowGraph.Connect(doc, "n0", "img", "n1", "img", "l1");
            CogImage8Grey img;
            using (var bmp = new System.Drawing.Bitmap(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "qr3.png"))) img = new CogImage8Grey(bmp);

            var s = store.Settings(doc, id, In(img));
            s.Fields.Single(f => f.Id == "qr").Set(true);
            Assert.NotNull(s.AddRegion);
            // 3 mã QR: tâm (135;195), (385;195), (635;195), cạnh ~150 px
            var centers = new[] { 135.0, 385.0, 635.0 };
            foreach (var cx in centers) s.AddRegion().Set(RoiGeometry.Rect(cx, 195, 180, 180));
            Assert.Equal(3, s.Regions.Count);
            s.Regions[2].Rename("QR phải");
            Assert.Equal(new[] { "Vùng 1", "Vùng 2", "QR phải" }, RegionList.Read(id).Select(r => r.Name));

            var engine = new FlowEngine(reg, new List<GlobalVariable>());
            NodeResult Run()
            {
                var run = engine.Start(doc, new FrameInput(1, img, img.Width, img.Height));
                while (!run.IsDone) engine.Step(run);
                return run.Results["n1"];
            }
            var r = Run();
            Assert.True(r.Status == NodeStatus.Ok, r.Summary + " | " + string.Join(" | ", r.Details.Select(d => d.Text)));
            Assert.Equal(new[] { "QR-A-001", "QR-B-002", "QR-C-003" }, (List<string>)r.Output("codes"));
            Assert.Equal(3.0, r.Output("count"));

            // Vùng 2 dời ra chỗ trống → vẫn giữ đúng vị trí trong danh sách, node NG
            s.Regions[1].Set(RoiGeometry.Rect(385, 360, 60, 40));
            r = Run();
            Assert.Equal(NodeStatus.Ng, r.Status);
            Assert.Equal(new[] { "QR-A-001", "", "QR-C-003" }, (List<string>)r.Output("codes"));

            // Xóa hết vùng → quay về một vùng của tool (cả ảnh): đọc được cả 3 khi số mã = 3
            foreach (var x in s.Regions.ToList()) x.Remove();
            Assert.Empty(RegionList.Read(id));
            Assert.Single(s.Regions);
            s.Fields.Single(f => f.Id == "num").Set(3.0);
            r = Run();
            Assert.Equal(3.0, r.Output("count"));
        }

        [Fact]
        public void LegacyApply_OnlyWhenKeyPresent()
        {
            var tool = new CogBlobTool();
            tool.RunParams.SegmentationParams.HardFixedThreshold = 99;
            LegacyParams.Apply("blob", tool, _ => false, _ => 10, _ => "");
            Assert.Equal(99, tool.RunParams.SegmentationParams.HardFixedThreshold); // flow đã chuyển: không ghi đè giá trị chỉnh trong panel
        }

        [Fact]
        public void BlobSettings_WriteToTool_SaveSmallVppAndReload()
        {
            var (store, reg, doc, node) = Setup("blob");
            var img = Image();
            var s = store.Settings(doc, node, In(img));
            s.Fields.Single(f => f.Id == "thr").Set(123.0);
            s.Fields.Single(f => f.Id == "polarity").Set("Sáng trên nền tối");
            var region = s.Regions.Single();
            region.Set(RoiGeometry.Rect(140, 110, 100, 80));
            Assert.Equal(123.0, (double)s.Fields.Single(f => f.Id == "thr").Get());
            Assert.Equal(RoiShape.Rectangle, region.Get().Shape);

            var tool = store.Get<CogBlobTool>(doc, node);
            tool.InputImage = img;
            tool.Run();
            Assert.True(tool.Results.GetBlobs().Count >= 1);
            s.Save();

            var file = Directory.GetFiles(store.Folder, "*.vpp").Single();
            Assert.True(new FileInfo(file).Length < 200_000, "không lưu ảnh vào .vpp");
            var reloaded = (CogBlobTool)CogSerializer.LoadObjectFromFile(file);
            Assert.Equal(123, reloaded.RunParams.SegmentationParams.HardFixedThreshold);
            Assert.IsType<CogRectangleAffine>(reloaded.Region);

            region.Set(new RoiGeometry { Shape = RoiShape.Whole });
            Assert.Null(tool.Region);
        }

        [Fact]
        public void PatMax_TrainFromPanel_ThenFinds()
        {
            var (store, reg, doc, node) = Setup("patmax");
            var img = Image();
            var s = store.Settings(doc, node, In(img));
            Assert.Contains("chưa train", s.Status());
            var train = s.Regions.Single(r => r.Id == "train");
            train.Set(RoiGeometry.Rect(140, 110, 100, 80));
            Assert.Contains("Đã train", s.Actions.Single(a => a.Id == "train").Run());

            var pm = store.Get<CogPMAlignTool>(doc, node);
            Assert.True(pm.Pattern.Trained);
            s.Fields.Single(f => f.Id == "angle").Set(20.0);
            Assert.Equal(CogPMAlignZoneConstants.LowHigh, pm.RunParams.ZoneAngle.Configuration);

            pm.InputImage = Image(x0: 130, y0: 90, x1: 210, y1: 150); // chi tiết dịch 30, 10 px
            pm.Run();
            Assert.True(pm.Results.Count > 0);
            var pose = pm.Results[0].GetPose();
            Assert.Equal(170, pose.TranslationX, 0); // tâm vùng mẫu 140 + 30
            Assert.Equal(120, pose.TranslationY, 0);

            s.Save();
            var reloaded = (CogPMAlignTool)CogSerializer.LoadObjectFromFile(Directory.GetFiles(store.Folder, "*.vpp").Single());
            Assert.True(reloaded.Pattern.Trained);

            // Xuất mô hình ra tệp rồi nạp vào một node khác (Nạp mô hình từ tệp)
            var file = Path.Combine(Path.GetTempPath(), "va-model-" + Guid.NewGuid().ToString("N") + ".vpp");
            try
            {
                var export = s.Actions.Single(a => a.Id == "export");
                Assert.True(export.SaveFile);
                Assert.Contains("Đã xuất", export.RunFile(file));
                var node2 = SampleFlows.NewNode(reg, "patmax", "n9", 0, 0); doc.Nodes.Add(node2);
                var s2 = store.Settings(doc, node2, In(img));
                Assert.Contains("chưa train", s2.Status());
                Assert.Contains("Đã nạp", s2.Actions.Single(a => a.Id == "load").RunFile(file));
                Assert.True(store.Get<CogPMAlignTool>(doc, node2).Pattern.Trained);
                Assert.DoesNotContain("chưa train", s2.Status());
            }
            finally { File.Delete(file); }
        }
#endif
    }
}
