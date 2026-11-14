using System;
using System.IO;
using System.Linq;
using VisionApp.Flow.Model;
using VisionApp.Flow.Versioning;
using Xunit;
#if HAS_VISIONPRO
using Cognex.VisionPro.Blob;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.VisionPro;
#endif

namespace VisionApp.Flow.Tests
{
    /// <summary>Lỗi #1: cấu hình tool (.vpp) tách theo bản — sửa bản nháp không đổi bản đang chạy.</summary>
    public class ToolVersionTests
    {
        private static string TempRoot() => Path.Combine(Path.GetTempPath(), "vatools_" + Guid.NewGuid().ToString("N"));

        [Fact]
        public void Store_ReadOnlyChecks_DoNotCreateFolders_AndHasDraftFollowsActivate()
        {
            var root = TempRoot();
            var store = new FlowVersionStore(root);
            // Hỏi trạng thái của luồng chưa lưu (nhãn phiên bản trên tab, mỗi giây) không được tạo thư mục rỗng
            Assert.Null(store.Active("R", "L9"));
            Assert.False(store.HasDraft("R", "L9"));
            Assert.False(Directory.Exists(Path.Combine(root, "R", "L9")));

            var doc = new FlowDocument { CameraId = "L1", Nodes = { new FlowNode { Id = "n1", Type = "blob" } } };
            store.SaveDraft("R", "L1", doc);
            Assert.True(store.HasDraft("R", "L1"));
            var v1 = store.Activate("R", "L1", store.LoadDraft("R", "L1"), "eng", "bản đầu", "now");
            Assert.False(store.HasDraft("R", "L1"));
            Assert.Equal(v1.Version, store.Active("R", "L1").Version);
            Assert.Equal(2, store.NextVersion("R", "L1"));
        }

        [Fact]
        public void Store_AssignsToolDirs_CopiesOnActivate_AndDraftFrom()
        {
            var root = TempRoot();
            var store = new FlowVersionStore(root);
            store.SaveDraft("R", "L1", new FlowDocument { CameraId = "L1", Nodes = { new FlowNode { Id = "n1", Type = "blob" } } });
            var draft = store.LoadDraft("R", "L1");
            Assert.EndsWith(Path.Combine("L1", "draft", "tools"), draft.ToolDir);

            Directory.CreateDirectory(draft.ToolDir);
            File.WriteAllText(Path.Combine(draft.ToolDir, "n1.vpp"), "nhap-1");
            File.WriteAllText(Path.Combine(draft.ToolDir, "n9.vpp"), "node-da-xoa");
            store.PruneDraftTools("R", "L1", draft.Nodes.Select(n => n.Id));
            Assert.False(File.Exists(Path.Combine(draft.ToolDir, "n9.vpp")));

            var v1 = store.Activate("R", "L1", draft, "eng", "bản đầu", "now");
            var active = store.LoadVersion("R", "L1", v1.Version);
            Assert.EndsWith(Path.Combine("L1", "v1", "tools"), active.ToolDir);
            Assert.Equal("nhap-1", File.ReadAllText(Path.Combine(active.ToolDir, "n1.vpp")));

            // Sửa bản nháp sau khi kích hoạt: bản đang chạy giữ nguyên
            File.WriteAllText(Path.Combine(draft.ToolDir, "n1.vpp"), "nhap-2");
            Assert.Equal("nhap-1", File.ReadAllText(Path.Combine(active.ToolDir, "n1.vpp")));
            Assert.Equal(active.ToolDir, Serialization.FlowSerializer.Clone(active).ToolDir); // bản sao giữ thư mục tool

            // Bản nháp mới dựng từ bản đang chạy (thư mục nháp trống) → chép tool sang
            Directory.Delete(draft.ToolDir, true);
            var d2 = store.DraftFrom("R", "L1", active);
            Assert.Equal(store.ToolDir("R", "L1", null), d2.ToolDir);
            Assert.Equal("nhap-1", File.ReadAllText(Path.Combine(d2.ToolDir, "n1.vpp")));
            Directory.Delete(root, true);
        }

#if HAS_VISIONPRO
        [Fact]
        public void VisionPro_DraftAndActiveUseSeparateTools_LegacyFileIsFallback()
        {
            var root = TempRoot();
            var legacyDir = Path.Combine(root, "_Tools");
            var reg = NodeRegistry.CreateSimulated();
            var tools = VisionProSetup.Register(reg, legacyDir);
            var store = new FlowVersionStore(Path.Combine(root, "Flows"));

            var node = SampleFlows.NewNode(reg, "blob", "n1", 0, 0);
            store.SaveDraft("R", "CAM1", new FlowDocument { CameraId = "CAM1", Nodes = { node } });

            // File .vpp chung kiểu cũ (trước khi tách): bản nháp chưa có tool riêng → đọc tạm file cũ
            var old = new CogBlobTool(); old.RunParams.SegmentationParams.HardFixedThreshold = 33;
            Directory.CreateDirectory(legacyDir);
            Cognex.VisionPro.CogSerializer.SaveObjectToFile(old, Path.Combine(legacyDir, "CAM1_n1.vpp"));

            var draft = store.LoadDraft("R", "CAM1");
            var t = tools.Get<CogBlobTool>(draft, draft.Find("n1"));
            Assert.Equal(33, t.RunParams.SegmentationParams.HardFixedThreshold);
            t.RunParams.SegmentationParams.HardFixedThreshold = 50;
            tools.Save(draft, draft.Find("n1"));
            Assert.True(File.Exists(Path.Combine(draft.ToolDir, "n1.vpp")));

            var v1 = store.Activate("R", "CAM1", draft, "eng", "v1", "now");
            t.RunParams.SegmentationParams.HardFixedThreshold = 90; // sửa bản nháp sau khi kích hoạt
            tools.Save(draft, draft.Find("n1"));

            var fresh = VisionProSetup.Register(NodeRegistry.CreateSimulated(), legacyDir); // khởi động lại app
            var active = store.LoadVersion("R", "CAM1", v1.Version);
            Assert.Equal(50, fresh.Get<CogBlobTool>(active, active.Find("n1")).RunParams.SegmentationParams.HardFixedThreshold);
            var d2 = store.LoadDraft("R", "CAM1") ?? store.DraftFrom("R", "CAM1", active);
            Assert.Equal(90, fresh.Get<CogBlobTool>(d2, d2.Find("n1")).RunParams.SegmentationParams.HardFixedThreshold);
            // File cũ không bị sửa
            Assert.Equal(33, ((CogBlobTool)Cognex.VisionPro.CogSerializer.LoadObjectFromFile(Path.Combine(legacyDir, "CAM1_n1.vpp"))).RunParams.SegmentationParams.HardFixedThreshold);
            Directory.Delete(root, true);
        }
#endif
    }
}
