using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Serialization;
using Xunit;

namespace VisionApp.Flow.Tests
{
    public class FlowEngineTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private FlowEngine Engine() => new FlowEngine(_reg, SampleFlows.Globals());
        private static NodeResult R(FlowRun run, FlowDocument d, string name) => run.Results[d.Nodes.Single(n => n.Name == name).Id];

        [Fact]
        public void Image12_HasTwoScratches_GoesToNgBranch()
        {
            var d = SampleFlows.Cam3(_reg);
            var run = Engine().RunToEnd(d, SimulatedImages.Frame(12));

            Assert.Equal(FlowVerdict.Ng, run.Verdict);
            Assert.Equal(NodeStatus.Ng, R(run, d, "Tìm xước").Status);
            Assert.Equal(2.0, R(run, d, "Tìm xước").Output("count"));
            Assert.Equal(NodeStatus.Skipped, R(run, d, "Kết quả OK").Status);
            Assert.Equal(NodeStatus.Ng, R(run, d, "Kết quả NG").Status);
            Assert.Equal(NodeStatus.Ok, R(run, d, "Gửi Claude").Status);
        }

        [Fact]
        public void ConditionDetails_ReportEachRule()
        {
            var d = SampleFlows.Cam3(_reg);
            var run = Engine().RunToEnd(d, SimulatedImages.Frame(12));
            var details = R(run, d, "Đạt tiêu chuẩn?").Details;

            Assert.Equal(3, details.Count);
            Assert.True(details[0].Ok);   // độ rộng 12.020 trong [11.9; 12.1]
            Assert.False(details[1].Ok);  // 2 blob ≠ 0
            Assert.True(details[2].Ok);   // tìm thấy chi tiết
        }

        [Fact]
        public void GoodPart_GivesOk()
        {
            var d = SampleFlows.Cam3(_reg);
            var engine = Engine();
            var good = Enumerable.Range(1, 200).First(i => !SimulatedImages.Part(i).IsDefective && SimulatedImages.Part(i).Dust == null);
            Assert.Equal(FlowVerdict.Ok, engine.RunToEnd(d, SimulatedImages.Frame(good)).Verdict);
        }

        [Fact]
        public void GlobalBinding_IsResolved()
        {
            var d = SampleFlows.Cam3(_reg);
            var blob = d.Nodes.Single(n => n.Type == "blob");
            Assert.Equal("40", Engine().ResolveParam(blob, "thr", null));
        }

        [Fact]
        public void CanConnect_RejectsTypeMismatchCycleAndSelf()
        {
            var d = SampleFlows.Cam3(_reg);
            string Id(string name) => d.Nodes.Single(n => n.Name == name).Id;

            Assert.False(FlowGraph.CanConnect(d, _reg, Id("Đo độ rộng"), "width", Id("Tìm xước"), "img", out var r1));
            Assert.Contains("Số", r1);
            Assert.False(FlowGraph.CanConnect(d, _reg, Id("Đạt tiêu chuẩn?"), "t", Id("Đạt tiêu chuẩn?"), "A", out _));
            Assert.False(FlowGraph.CanConnect(d, _reg, Id("Fixture"), "img", Id("Định vị chi tiết"), "img", out var r3));
            Assert.Contains("vòng kín", r3);
            Assert.True(FlowGraph.CanConnect(d, _reg, Id("Định vị chi tiết"), "score", Id("Đạt tiêu chuẩn?"), "A", out _));
        }

        [Fact]
        public void Connect_ReplacesExistingLinkOnInput()
        {
            var d = SampleFlows.Cam3(_reg);
            var cond = d.Nodes.Single(n => n.Type == "condition");
            var pm = d.Nodes.Single(n => n.Type == "patmax");
            var before = d.Links.Count;
            FlowGraph.Connect(d, pm.Id, "score", cond.Id, "A", "lx");
            Assert.Equal(before, d.Links.Count);
            Assert.Equal(pm.Id, d.LinkInto(cond.Id, "A").FromNode);
        }

        [Fact]
        public void Validator_FindsMissingInputsAndOpenBranches()
        {
            var d = SampleFlows.Cam3(_reg);
            Assert.True(FlowValidator.Validate(d, _reg).IsValid);

            var cond = d.Nodes.Single(n => n.Type == "condition");
            d.Links.RemoveAll(l => l.FromNode == cond.Id && l.FromPort == "t");
            var rep = FlowValidator.Validate(d, _reg);
            Assert.Contains(rep.Errors, e => e.Contains("nhánh \"đúng\""));

            var empty = SampleFlows.Empty(_reg, "CAM4", "Cạnh phải");
            Assert.Contains(FlowValidator.Validate(empty, _reg).Errors, e => e.Contains("Kết quả"));
        }

        [Fact]
        public void PatMaxNotFound_DownstreamErrorsAndNgBranchRuns()
        {
            var d = SampleFlows.Cam3(_reg);
            var pm = d.Nodes.Single(n => n.Type == "patmax");
            pm.Params["minScore"] = "0.99"; // không ảnh nào đạt
            var run = Engine().RunToEnd(d, SimulatedImages.Frame(12));

            Assert.Equal(NodeStatus.Ng, run.Results[pm.Id].Status);
            Assert.Equal(NodeStatus.Error, R(run, d, "Fixture").Status);
            Assert.Equal(FlowVerdict.Ng, run.Verdict);
        }

        [Fact]
        public void RunTo_OnlyRunsAncestors()
        {
            var d = SampleFlows.Cam3(_reg);
            var fx = d.Nodes.Single(n => n.Type == "fixture");
            var engine = Engine();
            var run = engine.Start(d, SimulatedImages.Frame(12), fx.Id);
            while (!run.IsDone) engine.Step(run);

            Assert.Equal(3, run.Order.Count);
            Assert.Equal(NodeStatus.Pending, R(run, d, "Tìm xước").Status);
        }

        [Fact]
        public void DisabledNode_SkipsDownstream()
        {
            var d = SampleFlows.Cam3(_reg);
            d.Nodes.Single(n => n.Type == "caliper").Disabled = true;
            var run = Engine().RunToEnd(d, SimulatedImages.Frame(12));
            Assert.Equal(NodeStatus.Disabled, R(run, d, "Đo độ rộng").Status);
            Assert.Equal(NodeStatus.Skipped, R(run, d, "Đạt tiêu chuẩn?").Status);
        }

        [Fact]
        public void Json_RoundTrip_KeepsGraph()
        {
            var d = SampleFlows.Cam3(_reg);
            var copy = FlowSerializer.FromJson(FlowSerializer.ToJson(d));
            Assert.Equal(d.Nodes.Count, copy.Nodes.Count);
            Assert.Equal(d.Links.Count, copy.Links.Count);
            Assert.Equal(CompareOp.InRange, copy.Nodes.Single(n => n.Type == "condition").Rules[0].Op);
            Assert.Equal(BindingKind.Global, copy.Nodes.Single(n => n.Type == "blob").Bindings["thr"].Kind);
        }
    }
}
