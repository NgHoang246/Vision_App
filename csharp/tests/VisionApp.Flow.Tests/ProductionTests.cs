using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Devices;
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
    /// <summary>Bước G: kênh sản xuất theo camera (nhiều luồng, một ảnh, kết luận gộp), node Ghi PLC, PLC → kênh → thanh ghi.</summary>
    [Collection("FrameImaging")]
    public class ProductionTests : IDisposable
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private readonly string _root = Path.Combine(Path.GetTempPath(), "va-prod-" + Guid.NewGuid().ToString("N"));
        private FlowEngine Engine() => new FlowEngine(_reg, SampleFlows.Globals());

        public void Dispose() { try { Directory.Delete(_root, true); } catch { } }

        /// <summary>Luồng: camera (chọn cam) → expr(a = độ sáng TB); <paramref name="ng"/>: kiểm tra y ∈ [0;10] nên ra NG.</summary>
        private FlowDocument Flow(string id, string cam, bool ng = false, bool enabled = true)
        {
            var d = new FlowDocument { CameraId = id, Name = "Luồng " + id };
            var c = SampleFlows.NewNode(_reg, "camera", "n1", 0, 0);
            if (cam != null) c.Params["cam"] = cam;
            d.Nodes.Add(c);
            var ex = SampleFlows.NewNode(_reg, "expr", "n2", 0, 100);
            d.Nodes.Add(ex);
            FlowGraph.Connect(d, "n1", "bright", "n2", "a", "l1");
            d.Sequence.Add(new FlowEdge { From = "n1", To = "n2" });
            if (ng) ex.Checks["y"] = new OutputCheck { On = true, Min = 0, Max = 10 };
            if (!enabled) d.Ui["enabled"] = "0";
            return d;
        }

        private FlowVersionStore Store()
        {
            var s = new FlowVersionStore(_root);
            void Act(FlowDocument d) => s.Activate("R", d.CameraId, d, "eng", "thử", "now");
            Act(Flow("L1", "CAM1"));
            Act(Flow("L2", "CAM1", ng: true));
            Act(Flow("L3", "CAM2"));
            s.SaveDraft("R", "L4", Flow("L4", "CAM1"));          // chỉ có bản nháp
            Act(Flow("L5", "CAM1", enabled: false));             // đang tắt
            Act(Flow("L6", null));                               // không chọn camera
            return s;
        }

        [Fact]
        public void Build_GroupsActiveEnabledFlowsByCamera()
        {
            var notes = new List<string>();
            var chs = ProductionPlan.Build(Store(), "R", notes);
            Assert.Equal(new[] { "CAM1", "CAM2" }, chs.Select(c => c.CameraId));
            Assert.Equal(new[] { "L1", "L2" }, chs[0].Flows.Select(f => f.FlowId));
            Assert.All(chs.SelectMany(c => c.Flows), f => Assert.Equal(1, f.Version.Version));
            // Nguồn ảnh dùng ảnh của lần chạy (kênh đã chụp sẵn)
            Assert.All(chs.SelectMany(c => c.Flows), f => Assert.Equal(SimCameraNode.RunFrame, f.Document.Find("n1").Params["cam"]));
            Assert.Equal(3, notes.Count);
            Assert.Contains(notes, n => n.StartsWith("L4"));
            Assert.Contains(notes, n => n.Contains("đang tắt"));
            Assert.Contains(notes, n => n.Contains("không chọn camera"));
        }

        [Fact]
        public void Run_GrabsOnce_RunsEveryFlow_MergesVerdict()
        {
            var old = FrameImaging.Grab;
            var hookCalls = 0;
            FrameImaging.Grab = _ => { hookCalls++; return SimulatedImages.Frame(3); };
            try
            {
                var ch = ProductionPlan.Build(Store(), "R").Single(c => c.CameraId == "CAM1");
                var grabs = new List<string>();
                var r = ch.Run(Engine(), cam => { grabs.Add(cam); return SimulatedImages.Frame(5); });
                Assert.Equal(new[] { "CAM1" }, grabs);
                Assert.Equal(0, hookCalls); // các luồng không tự chụp lại
                Assert.Equal(2, r.Runs.Count);
                Assert.Equal(FlowVerdict.Ok, r.Runs[0].Verdict);
                Assert.Equal(FlowVerdict.Ng, r.Runs[1].Verdict);
                Assert.Equal(FlowVerdict.Ng, r.Verdict);
                Assert.Same(r.Runs[1].Run, r.Run); // luồng quyết định kết luận
                Assert.All(r.Runs, x => Assert.Equal(5, ((FrameInput)x.Run.Results["n1"].Output("img")).Index));
                Assert.Equal(1, ch.Counters.Ng);

                var bad = ch.Run(Engine(), _ => throw new InvalidOperationException("mất camera"));
                Assert.Equal(FlowVerdict.Error, bad.Verdict);
                Assert.Contains("mất camera", bad.Error);
            }
            finally { FrameImaging.Grab = old; }
        }

        [Fact]
        public void LegacyCamFlow_WithoutChosenCamera_UsesCameraOfSameName()
        {
            var d = Flow("CAM3", null);
            d.Find("n1").Params.Remove("cam");
            Assert.Equal("CAM3", ProductionPlan.CameraOf(d));
            d.Find("n1").Params["cam"] = SimCameraNode.RunFrame;   // đã mở / lưu trên màn mới nhưng chưa chọn camera
            Assert.Equal("CAM3", ProductionPlan.CameraOf(d));
            d.Find("n1").Params["cam"] = "CAM2";                  // chọn camera thì theo lựa chọn
            Assert.Equal("CAM2", ProductionPlan.CameraOf(d));
            Assert.Null(ProductionPlan.CameraOf(Flow("L7", null)));
            Assert.Null(ProductionPlan.LegacyCamera("CAMX"));
        }

        [Fact]
        public void Merge_ErrorThenNgThenOk()
        {
            Assert.Equal(FlowVerdict.Ok, ProductionChannel.Merge(new[] { FlowVerdict.Ok, FlowVerdict.Ok }));
            Assert.Equal(FlowVerdict.Ng, ProductionChannel.Merge(new[] { FlowVerdict.Ok, FlowVerdict.Ng }));
            Assert.Equal(FlowVerdict.Error, ProductionChannel.Merge(new[] { FlowVerdict.Ng, FlowVerdict.Error }));
            Assert.Equal(FlowVerdict.Error, ProductionChannel.Merge(new FlowVerdict[0]));
        }

        [Fact]
        public void PlcWrite_OnlyWritesInProduction()
        {
            var d = new FlowDocument();
            var n = SampleFlows.NewNode(_reg, "plcwrite", "w", 0, 0);
            n.Params["reg"] = "205"; n.Params["value"] = "-1.26"; n.Params["scale"] = "100";
            d.Nodes.Add(n);
            var old = PlcHooks.Write;
            try
            {
                PlcHooks.Write = null;
                var r = Engine().RunToEnd(d, SimulatedImages.Frame(1)).Results["w"];
                Assert.Equal(NodeStatus.Ok, r.Status);
                Assert.Contains("chỉ ghi khi chạy sản xuất", r.Summary);

                var writes = new List<(int, int)>();
                PlcHooks.Write = (a, v) => writes.Add((a, v));
                r = Engine().RunToEnd(d, SimulatedImages.Frame(1)).Results["w"];
                Assert.Equal(new[] { (205, 65410) }, writes); // -126 → bù hai 16 bit
                Assert.Equal(65410.0, r.Output("raw"));

                PlcHooks.Write = (_, __) => throw new InvalidOperationException("PLC chưa kết nối");
                Assert.Equal(NodeStatus.Error, Engine().RunToEnd(d, SimulatedImages.Frame(1)).Results["w"].Status);
            }
            finally { PlcHooks.Write = old; }
            Assert.Equal(65535, PlcWriteNode.ToRegister(70000));
            Assert.Equal(12, PlcWriteNode.ToRegister(11.6));
        }

        private sealed class MemoryIo : IRegisterIo
        {
            public readonly ConcurrentDictionary<int, int> Regs = new ConcurrentDictionary<int, int>();
            public bool IsOpen { get; private set; }
            public void Open() => IsOpen = true;
            public ushort Read(int a) => (ushort)Regs.GetOrAdd(a, 0);
            public void Write(int a, int v) => Regs[a] = v;
            public void Dispose() => IsOpen = false;
        }

        [Fact]
        public void PlcTrigger_RunsCameraChannel_WritesMergedResult()
        {
            var chs = ProductionPlan.Build(Store(), "R");
            var cfg = new PlcSettings { Enabled = true };
            foreach (var cam in new[] { "CAM1", "CAM2", "CAM3", "CAM4" }) cfg.Channel(cam);
            var io = new MemoryIo();
            var plc = new PlcService(cfg, _ => io)
            {
                RunChannel = cam => chs.FirstOrDefault(c => c.CameraId == cam)?.Run(Engine(), _ => SimulatedImages.Frame(2)),
            };
            // Mở cổng như vòng đọc (Start chạy luồng nền — ở test gọi Poll trực tiếp)
            var open = typeof(PlcService).GetMethod("EnsureOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.True((bool)open.Invoke(plc, null));

            io.Regs[100] = 1; plc.Poll();                           // CAM1: L1 OK + L2 NG → NG
            Assert.Equal(PlcService.ResultNg, io.Regs[110]);
            Assert.Equal(PlcService.Done, io.Regs[101]);
            Assert.Equal(0, io.Regs[100]);                          // PC xóa trigger

            io.Regs[100] = 2; plc.Poll();                           // CAM2: L3 OK
            Assert.Equal(PlcService.ResultOk, io.Regs[112]);

            io.Regs[100] = 3; plc.Poll();                           // CAM3: không có luồng → lỗi
            Assert.Equal(PlcService.ResultError, io.Regs[114]);
            Assert.Equal(PlcService.Fail, io.Regs[101]);

            plc.WriteRegister(205, 77);
            Assert.Equal(77, io.Regs[205]);
        }
    }
}
