using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Vm;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Vòng lặp, hàng đợi dữ liệu, Gửi / Nhận dữ liệu (hướng dẫn VisionMaster / DobotVisionStudio).</summary>
    public class LoopQueueTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();

        private FlowNode Add(FlowDocument d, string type, string id, double y, params (string K, string V)[] p)
        {
            var n = SampleFlows.NewNode(_reg, type, id, 0, y);
            foreach (var kv in p) n.Params[kv.K] = kv.V;
            d.Nodes.Add(n);
            return n;
        }

        private static void Seq(FlowDocument d, params string[] ids)
        {
            for (var i = 1; i < ids.Length; i++) d.Sequence.Add(new FlowEdge { From = ids[i - 1], To = ids[i] });
        }

        /// <summary>trước (biến) → vòng lặp i = 1…3 → y = i * 10 → gửi y vào hàng đợi q.</summary>
        private FlowDocument LoopToQueue(string stopNg = "Không")
        {
            var d = new FlowDocument { CameraId = "L1" };
            Add(d, "var", "pre", 0);
            Add(d, "loop", "lp", 100, ("start", "1"), ("end", "3"), ("step", "1"), ("stopNg", stopNg));
            Add(d, "expr", "ex", 200, ("expr", "a * 10"));
            Add(d, "send", "sd", 300, ("dest", SendNode.ToQueue), ("target", "q"));
            FlowGraph.Connect(d, "lp", "i", "ex", "a", "l1");
            FlowGraph.Connect(d, "ex", "y", "sd", "a", "l2");
            Seq(d, "pre", "lp", "ex", "sd");
            return d;
        }

        [Fact]
        public void Loop_RunsBodyForEachIndex_AndKeepsLastResult()
        {
            DataQueues.Define(new[] { new DataQueueDef { Name = "q", Type = "float", Capacity = 10 } });
            DataQueues.Clear();
            var eng = new FlowEngine(_reg, SampleFlows.Globals());
            var run = eng.Start(LoopToQueue(), SimulatedImages.Frame(1));
            var steps = new List<string>();
            while (!run.IsDone) { steps.Add(run.NextNodeId); eng.Step(run); }

            Assert.Equal(new[] { "pre", "lp", "ex", "sd", "ex", "sd", "ex", "sd" }, steps); // module trước vòng lặp không chạy lại
            Assert.Equal(3, run.LoopCount);
            Assert.Equal(30.0, (double)run.Results["ex"].Output("y"));
            Assert.Equal(3.0, (double)run.Results["lp"].Output("i"));
            Assert.Equal(FlowVerdict.Ok, run.Verdict);
            Assert.True(DataQueues.TryTake(new[] { "q" }, false, out var a, out _)); Assert.Equal(10.0, a[0]);
            Assert.True(DataQueues.TryTake(new[] { "q" }, false, out var b, out _)); Assert.Equal(20.0, b[0]);
            Assert.Equal(1, DataQueues.Count("q"));
        }

        [Fact]
        public void Loop_StopOnNg_EndsEarly()
        {
            DataQueues.Define(new[] { new DataQueueDef { Name = "q", Type = "float", Capacity = 10 } });
            var d = LoopToQueue("Có");
            d.Find("ex").Checks["y"] = new OutputCheck { On = true, Min = 0, Max = 15 }; // i = 2 → y = 20 → NG
            var run = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(2, run.LoopCount);
            Assert.Equal(FlowVerdict.Ng, run.Verdict);
        }

        [Fact]
        public void Loop_BadStep_IsError()
        {
            var d = new FlowDocument { CameraId = "L1" };
            Add(d, "loop", "lp", 0, ("start", "5"), ("end", "1"), ("step", "1"));
            var run = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(NodeStatus.Error, run.Results["lp"].Status);
        }

        [Fact]
        public void Receive_TwoQueues_TakesOnlyWhenBothHaveData_PeekOnRerun()
        {
            DataQueues.Define(new[] { new DataQueueDef { Name = "q0", Type = "int" }, new DataQueueDef { Name = "q1", Type = "string" } });
            var d = new FlowDocument { CameraId = "L3" };
            Add(d, "recv", "rv", 0, ("src", RecvNode.FromQueue), ("names", "q0, q1"));
            var eng = new FlowEngine(_reg, SampleFlows.Globals());

            Assert.True(DataQueues.Enqueue("q0", 1.6, out _));
            var r1 = eng.RunToEnd(d, SimulatedImages.Frame(1)).Results["rv"];
            Assert.Equal(NodeStatus.Ng, r1.Status);       // q1 trống → không lấy gì
            Assert.Equal(1, DataQueues.Count("q0"));

            Assert.True(DataQueues.Enqueue("q1", "OK", out _));
            var hold = eng.Start(d, SimulatedImages.Frame(1)); hold.HoldImage = true;
            while (!hold.IsDone) eng.Step(hold);
            Assert.Equal(1, DataQueues.Count("q0"));      // chạy lại để chỉnh: chỉ xem

            var r2 = eng.RunToEnd(d, SimulatedImages.Frame(1)).Results["rv"];
            Assert.Equal(NodeStatus.Ok, r2.Status);
            Assert.Equal(2.0, r2.Output("a"));             // kiểu int của hàng đợi: làm tròn
            Assert.Equal("OK", r2.Output("b"));
            Assert.Equal("2;OK", r2.Output("text"));
            Assert.Equal(0, DataQueues.Count("q0") + DataQueues.Count("q1"));
        }

        [Fact]
        public void Queue_FullOrWrongType_IsRejected()
        {
            DataQueues.Define(new[] { new DataQueueDef { Name = "q", Type = "float", Capacity = 1 } });
            DataQueues.Clear();
            Assert.False(DataQueues.Enqueue("q", "abc", out var e1)); Assert.Contains("không phải kiểu", e1);
            Assert.True(DataQueues.Enqueue("q", 1.0, out _));
            Assert.False(DataQueues.Enqueue("q", 2.0, out var e2)); Assert.Contains("đầy", e2);
            Assert.False(DataQueues.Enqueue("khong-co", 1.0, out _));
            // Đổi khai báo giữ dữ liệu của hàng đợi cùng tên, cùng kiểu
            DataQueues.Define(new[] { new DataQueueDef { Name = "q", Type = "float", Capacity = 5 } });
            Assert.Equal(1, DataQueues.Count("q"));
        }

        [Fact]
        public void Send_ToGlobal_And_Receive_FromGlobal()
        {
            var globals = new List<GlobalVariable> { new GlobalVariable { Name = "KhoangCach", Value = "0" } };
            var eng = new FlowEngine(_reg, globals);
            var seen = new List<string>(); eng.GlobalSet += (n, v) => seen.Add(n + "=" + v);
            var d = new FlowDocument { CameraId = "L1" };
            Add(d, "expr", "ex", 0, ("expr", "a + 0.5"));
            Add(d, "loop", "lp", -100, ("start", "12"), ("end", "12"));
            Add(d, "send", "sd", 100, ("dest", SendNode.ToGlobal), ("target", "KhoangCach"));
            Add(d, "recv", "rv", 200, ("src", RecvNode.FromGlobal), ("names", "KhoangCach"));
            FlowGraph.Connect(d, "lp", "i", "ex", "a", "l0");
            FlowGraph.Connect(d, "ex", "y", "sd", "a", "l1");
            Seq(d, "lp", "ex", "sd", "rv");
            var run = eng.RunToEnd(d, SimulatedImages.Frame(1));
            Assert.Equal(new[] { "KhoangCach=12.5" }, seen);
            Assert.Equal(12.5, run.Results["rv"].Output("a"));

            d.Find("sd").Params["target"] = "ChuaCo";
            Assert.Equal(NodeStatus.Error, eng.RunToEnd(d, SimulatedImages.Frame(1)).Results["sd"].Status);
        }
    }
}
