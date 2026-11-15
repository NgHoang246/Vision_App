using System;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Versioning;
using VisionApp.Flow.Vm;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Chế độ VisionMaster: dây thứ tự + tự nối đầu vào có kiểu, flow cũ, kiểm tra hợp lệ, recipe / luồng.</summary>
    public class VmFlowTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();

        /// <summary>Nguồn ảnh → Khớp mẫu → Hiệu chỉnh vị trí → Đọc mã, chỉ có dây thứ tự.</summary>
        private FlowDocument Chain()
        {
            var d = new FlowDocument { CameraId = "L1" };
            string prev = null;
            var i = 0;
            foreach (var (type, id) in new[] { ("camera", "n1"), ("patmax", "n2"), ("fixture", "n3"), ("idtool", "n4") })
            {
                d.Nodes.Add(SampleFlows.NewNode(_reg, type, id, 0, 100 * i++));
                if (prev != null) d.Sequence.Add(new FlowEdge { From = prev, To = id });
                prev = id;
            }
            VmFlow.AutoLinkAll(d, _reg);
            return d;
        }

        private static string From(FlowDocument d, string node, string port)
        {
            var l = d.LinkInto(node, port);
            return l == null ? null : l.FromNode + "." + l.FromPort;
        }

        [Fact]
        public void OldFlow_KeepsItsDataLinks_WhenOpenedInVmMode()
        {
            // Lỗi đã gặp: mở flow CAM3 cũ trên màn mới làm rơi dây vào A/B/C của "Đạt tiêu chuẩn?" → điều kiện rỗng → OK sai
            var doc = SampleFlows.Cam3(_reg);
            var before = doc.Links.Select(l => (l.FromNode, l.FromPort, l.ToNode, l.ToPort)).OrderBy(x => x.ToString()).ToList();
            VmFlow.DeriveSequence(doc);
            VmFlow.AutoLinkAll(doc, _reg);
            var after = doc.Links.Select(l => (l.FromNode, l.FromPort, l.ToNode, l.ToPort)).OrderBy(x => x.ToString()).ToList();
            Assert.Equal(before, after);
            var cond = doc.Nodes.Single(n => n.Type == "condition");
            Assert.True(cond.Params.Keys.Count(k => k.StartsWith("in:")) >= 2);   // dây cũ được lưu thành lựa chọn

            // Ảnh không có chi tiết (PatMax không thấy) → phải NG / LỖI, không được OK
            var engine = new FlowEngine(_reg, SampleFlows.Globals());
            var missing = Enumerable.Range(1, 400).First(i => !SimulatedImages.Part(i).Found);
            Assert.NotEqual(FlowVerdict.Ok, engine.RunToEnd(doc, SimulatedImages.Frame(missing)).Verdict);
            Assert.Equal(FlowVerdict.Ng, engine.RunToEnd(doc, SimulatedImages.Frame(12)).Verdict);   // ảnh 12 có xước
        }

        [Fact]
        public void Condition_WithNothingLinked_IsError_NotPass()
        {
            var doc = SampleFlows.Cam3(_reg);
            var cond = doc.Nodes.Single(n => n.Type == "condition");
            doc.Links.RemoveAll(l => l.ToNode == cond.Id && l.ToPort != "run");
            var run = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(doc, SimulatedImages.Frame(1));
            Assert.Equal(NodeStatus.Error, run.Results[cond.Id].Status);
            Assert.NotEqual(FlowVerdict.Ok, run.Verdict);
        }

        [Fact]
        public void AutoLink_PicksNearestUpstreamOfSameType()
        {
            var d = Chain();
            Assert.Equal("n1.img", From(d, "n2", "img"));
            Assert.Equal("n1.img", From(d, "n3", "img"));   // Khớp mẫu không ra ảnh → lấy ảnh của Nguồn ảnh
            Assert.Equal("n2.pose", From(d, "n3", "pose")); // Pose tự lấy từ Khớp mẫu
            Assert.Equal("n3.img", From(d, "n4", "img"));   // ảnh theo chi tiết (gần nhất)
            Assert.Null(From(d, "n4", "roi"));              // ROI tùy chọn: chỉ nối khi người dùng chọn
            Assert.Null(From(d, "n2", "roi"));
            Assert.Equal(new[] { "n1", "n2", "n3", "n4" }, FlowGraph.Order(d));

            var src = VmFlow.Sources(d, _reg, "n4", "img");
            Assert.Equal(new[] { "n3.img", "n1.img" }, src.Select(s => s.Value));
            Assert.Equal("0 Camera.Ảnh", src[1].ToString()); // đánh số từ 0 như giao diện VisionMaster
        }

        [Fact]
        public void AutoLink_FollowsUserChoice_AndNone()
        {
            var d = Chain();
            d.Find("n4").Params[VmFlow.ChoiceKey("img")] = "n1.img";
            d.Find("n3").Params[VmFlow.ChoiceKey("pose")] = VmFlow.None;
            VmFlow.AutoLinkAll(d, _reg);
            Assert.Equal("n1.img", From(d, "n4", "img"));
            Assert.Null(From(d, "n3", "pose"));

            // Lựa chọn trỏ tới module không còn ở phía trên → quay về mặc định
            d.Find("n4").Params[VmFlow.ChoiceKey("img")] = "n9.img";
            VmFlow.AutoLinkAll(d, _reg);
            Assert.Equal("n3.img", From(d, "n4", "img"));
        }

        [Fact]
        public void DeletingModule_RelinksAndDropsDeadLinks()
        {
            var d = Chain();
            d.Nodes.RemoveAll(n => n.Id == "n3");
            d.Sequence.Add(new FlowEdge { From = "n2", To = "n4" });
            VmFlow.AutoLinkAll(d, _reg);
            Assert.DoesNotContain(d.Links, l => l.FromNode == "n3" || l.ToNode == "n3");
            Assert.DoesNotContain(d.Sequence, e => e.From == "n3" || e.To == "n3");
            Assert.Equal("n1.img", From(d, "n4", "img"));
        }

        [Fact]
        public void VmFlow_RunsWithoutResultNode_FlowInputsAlwaysOn_AndIsValid()
        {
            var d = Chain();
            d.Nodes.Add(SampleFlows.NewNode(_reg, "log", "n5", 0, 500));
            d.Sequence.Add(new FlowEdge { From = "n4", To = "n5" });
            d.Nodes.Add(new FlowNode { Id = "n6", Type = PlaceholderNode.Prefix + "ocv", Name = "OCV 1" });
            d.Sequence.Add(new FlowEdge { From = "n5", To = "n6" });
            var reg = NodeRegistry.CreateSimulated();
            reg.Register(new PlaceholderNode("ocv", "Kiểm tra ký tự (OCV)"));
            VmFlow.AutoLinkAll(d, reg);

            var run = new FlowEngine(reg, SampleFlows.Globals()).RunToEnd(d, SimulatedImages.Frame(3));
            Assert.Equal(NodeStatus.Ok, run.Results["n5"].Status); // cổng Flow không nối vẫn chạy
            Assert.Equal(NodeStatus.Ok, run.Results["n6"].Status);
            Assert.NotEqual(FlowVerdict.None, run.Verdict);

            var rep = FlowValidator.Validate(d, reg);
            Assert.True(rep.IsValid, string.Join("; ", rep.Errors));
            Assert.Contains(rep.Warnings, w => w.Contains("giả lập"));
        }

        [Fact]
        public void OldFlow_DeriveSequence_KeepsOrderAndVerdict()
        {
            var doc = SampleFlows.Cam3(_reg);
            var before = FlowGraph.Order(doc);
            var verdict = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(doc, SimulatedImages.Frame(12)).Verdict;
            VmFlow.DeriveSequence(doc);
            Assert.True(VmFlow.IsVm(doc));
            Assert.Equal(before, FlowGraph.Order(doc));
            Assert.Equal(verdict, new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(doc, SimulatedImages.Frame(12)).Verdict);
        }

        [Fact]
        public void RecipeStore_ListsRecipesAndFlows()
        {
            var root = Path.Combine(Path.GetTempPath(), "vaflows_" + Guid.NewGuid().ToString("N"));
            var store = new FlowVersionStore(root);
            store.SaveDraft("ABC-01", "CAM1", new FlowDocument { CameraId = "CAM1" });
            store.SaveDraft("ABC-01", "L1", new FlowDocument { CameraId = "L1" });
            store.SaveDraft("XYZ-02", "L1", new FlowDocument { CameraId = "L1" });
            Directory.CreateDirectory(Path.Combine(root, "ABC-01", "rong")); // thư mục không có flow → bỏ qua
            Assert.Equal(new[] { "ABC-01", "XYZ-02" }, RecipeStore.Recipes(root));
            Assert.Equal(new[] { "CAM1", "L1" }, RecipeStore.Flows(root, "ABC-01"));
            Assert.Equal("L2", RecipeStore.NewFlowId(root, "ABC-01"));
            Directory.Delete(root, true);
        }
    }
}
