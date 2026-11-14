using System;
using System.Collections.Generic;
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
    /// <summary>Phần engine cho giao diện kiểu VisionMaster: dây thứ tự, kết luận không cần node Kết quả, kiểm tra min/max, chọn camera.</summary>
    [Collection("FrameImaging")]
    public class VmEngineTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private FlowEngine Engine() => new FlowEngine(_reg, SampleFlows.Globals());

        private FlowNode Add(FlowDocument d, string type, string id, double x, double y)
        {
            var n = SampleFlows.NewNode(_reg, type, id, x, y);
            d.Nodes.Add(n);
            return n;
        }

        /// <summary>camera → expr(a = độ sáng TB): module có cổng ra số để kiểm tra.</summary>
        private (FlowDocument Doc, FlowNode Cam, FlowNode Expr) CamExpr()
        {
            var d = new FlowDocument { CameraId = "L1" };
            var cam = Add(d, "camera", "n1", 0, 0);
            var ex = Add(d, "expr", "n2", 0, 100);
            FlowGraph.Connect(d, "n1", "bright", "n2", "a", "l1");
            d.Sequence.Add(new FlowEdge { From = "n1", To = "n2" });
            return (d, cam, ex);
        }

        [Fact]
        public void Sequence_DecidesOrder_WithoutDataLinks()
        {
            var d = new FlowDocument();
            // Vị trí cố tình ngược: không có dây thứ tự thì c (x nhỏ) chạy trước
            Add(d, "var", "a", 500, 0); Add(d, "var", "b", 300, 0); Add(d, "var", "c", 100, 0);
            Assert.Equal(new[] { "c", "b", "a" }, FlowGraph.Order(d));
            d.Sequence.Add(new FlowEdge { From = "a", To = "c" });
            d.Sequence.Add(new FlowEdge { From = "c", To = "b" });
            Assert.Equal(new[] { "a", "c", "b" }, FlowGraph.Order(d));
            Assert.Equal(new HashSet<string> { "a", "c" }, FlowGraph.Ancestors(d, "b"));
            Assert.True(FlowGraph.Reaches(d, "a", "b"));
        }

        [Fact]
        public void Verdict_WithoutResultNode_FollowsModules()
        {
            var (d, _, ex) = CamExpr();
            var run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(FlowVerdict.Ok, run.Verdict);

            ex.Checks["y"] = new OutputCheck { On = true, Min = 0, Max = 10 }; // độ sáng ~124-133 → ngoài khoảng
            run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(NodeStatus.Ng, run.Results["n2"].Status);
            Assert.Contains(run.Results["n2"].Details, l => l.Ok == false && l.Text.StartsWith("y = "));
            Assert.Equal(FlowVerdict.Ng, run.Verdict);

            ex.Checks["y"].Max = 1000;
            run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(NodeStatus.Ok, run.Results["n2"].Status);
            Assert.Contains(run.Results["n2"].Details, l => l.Ok == true);

            ex.Checks["y"].On = false; ex.Checks["y"].Max = 10; // tắt kiểm tra → không ảnh hưởng
            Assert.Equal(FlowVerdict.Ok, Engine().RunToEnd(d, SimulatedImages.Frame(1)).Verdict);
        }

        [Fact]
        public void Verdict_IgnoresPlaceholderAndDisabled_ErrorWins()
        {
            var d = new FlowDocument();
            d.Nodes.Add(new FlowNode { Id = "a", Type = "expr" });
            d.Nodes.Add(new FlowNode { Id = "p", Type = "vm:ocv" });
            d.Nodes.Add(new FlowNode { Id = "x", Type = "expr", Disabled = true });
            var r = new Dictionary<string, NodeResult>
            {
                ["a"] = NodeResult.Of(NodeStatus.Ok, ""),
                ["p"] = NodeResult.Of(NodeStatus.Ng, ""),
                ["x"] = NodeResult.Of(NodeStatus.Error, ""),
            };
            Assert.Equal(FlowVerdict.Ok, FlowEngine.VerdictOf(d, r));
            r["a"] = NodeResult.Of(NodeStatus.Error, "");
            Assert.Equal(FlowVerdict.Error, FlowEngine.VerdictOf(d, r));
            r.Clear();
            Assert.Equal(FlowVerdict.None, FlowEngine.VerdictOf(d, r));
        }

        [Fact]
        public void OldFlowWithResultNode_KeepsResultVerdict()
        {
            var doc = SampleFlows.Cam3(_reg);
            var run = Engine().RunToEnd(doc, SimulatedImages.Frame(12));
            Assert.Equal(FlowVerdict.Ng, run.Verdict); // ảnh 12 của flow mẫu có xước → NG như trước
        }

        [Fact]
        public void CameraNode_GrabsFromSelectedCamera()
        {
            var old = FrameImaging.Grab;
            var asked = new List<string>();
            FrameImaging.Grab = cam => { asked.Add(cam); return SimulatedImages.Frame(cam == "CAM2" ? 7 : 9); };
            try
            {
                var (d, cam, _) = CamExpr();
                var run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
                Assert.Empty(asked); // chưa chọn camera → dùng ảnh của lần chạy
                Assert.Equal(1, ((FrameInput)run.Results["n1"].Output("img")).Index);

                cam.Params["cam"] = "CAM2";
                run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
                Assert.Equal(new[] { "CAM2" }, asked);
                Assert.Equal(7, ((FrameInput)run.Results["n1"].Output("img")).Index);

                FrameImaging.Grab = _ => null;
                run = Engine().RunToEnd(d, SimulatedImages.Frame(1));
                Assert.Equal(NodeStatus.Error, run.Results["n1"].Status);
                Assert.Equal(FlowVerdict.Error, run.Verdict);
            }
            finally { FrameImaging.Grab = old; }
        }

        [Fact]
        public void Serializer_RoundTripsSequenceAndChecks()
        {
            var (d, _, ex) = CamExpr();
            ex.Checks["y"] = new OutputCheck { On = true, Min = 1.5, Max = 9 };
            var back = FlowSerializer.FromJson(FlowSerializer.ToJson(d));
            Assert.Single(back.Sequence);
            Assert.Equal("n2", back.Sequence[0].To);
            Assert.Equal(9, back.Find("n2").Checks["y"].Max);
            // Flow cũ (không có hai trường mới) vẫn đọc được
            var old = FlowSerializer.FromJson("{\"SchemaVersion\":1,\"Name\":\"x\",\"CameraId\":\"CAM1\",\"Nodes\":[{\"Id\":\"n1\",\"Type\":\"expr\",\"Params\":{}}],\"Links\":[]}");
            Assert.Empty(old.Sequence);
            Assert.Empty(old.Find("n1").Checks);
        }
    }
}
