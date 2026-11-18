using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using VisionApp.Devices;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Runtime;
using VisionApp.Flow.Samples;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Handshake PLC (Modbus) chạy trên thanh ghi giả trong bộ nhớ — không cần PLC thật.</summary>
    public class DevicesTests
    {
        private sealed class MemoryIo : IRegisterIo
        {
            public readonly ConcurrentDictionary<int, int> Regs = new ConcurrentDictionary<int, int>();
            public readonly ConcurrentQueue<(int Addr, int Value)> Writes = new ConcurrentQueue<(int, int)>();
            public bool IsOpen { get; private set; }
            public void Open() => IsOpen = true;
            public ushort Read(int a) => (ushort)Regs.GetOrAdd(a, 0);
            public void Write(int a, int v) { Regs[a] = v; Writes.Enqueue((a, v)); }
            public void Dispose() => IsOpen = false;
        }

        private static PlcSettings Settings()
        {
            var s = new PlcSettings { Enabled = true };
            foreach (var cam in new[] { "CAM1", "CAM2", "CAM3", "CAM4" }) s.Channel(cam);
            return s;
        }

        private static ChannelResult Result(string cam, FlowVerdict v) => new ChannelResult { CameraId = cam, Verdict = v };

        private static (PlcService Plc, MemoryIo Io, List<string> Ran) Make(PlcSettings s, Func<string, FlowVerdict> verdict)
        {
            var io = new MemoryIo();
            var ran = new List<string>();
            var plc = new PlcService(s, _ => io)
            {
                RunChannel = cam => { lock (ran) ran.Add(cam); return Result(cam, verdict(cam)); },
                AllCameras = () => new[] { "CAM1", "CAM2", "CAM3", "CAM4" },
            };
            io.Open();
            // Gắn cổng giả trực tiếp để gọi Poll() từng bước
            typeof(PlcService).GetField("_port", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(plc, io);
            return (plc, io, ran);
        }

        [Fact]
        public void DefaultSettings_AreValid_AndChannelsGetDistinctRegisters()
        {
            var s = Settings();
            Assert.Null(s.Validate());
            Assert.Equal(new[] { 1, 2, 3, 4 }, s.Channels.Select(c => c.TriggerCode));
            Assert.Equal(8, s.Channels.SelectMany(c => new[] { c.ResultRegister, c.DefectRegister }).Distinct().Count());
            s.Channels[1].ResultRegister = s.StatusRegister;
            Assert.Contains("D101", s.Validate());
            s = Settings(); s.Channels[2].TriggerCode = 1;
            Assert.Contains("trùng", s.Validate());
        }

        [Fact]
        public void SharedTrigger_RunsMatchingCamera_WritesResultAndClears()
        {
            var s = Settings();
            var (plc, io, ran) = Make(s, cam => cam == "CAM2" ? FlowVerdict.Ng : FlowVerdict.Ok);
            io.Regs[s.TriggerRegister] = 2;
            plc.Poll();
            Assert.Equal(new[] { "CAM2" }, ran);
            Assert.Equal(PlcService.ResultNg, io.Regs[s.Channel("CAM2").ResultRegister]);
            Assert.Equal(PlcService.ResultNg, io.Regs[s.LastResultRegister]);
            Assert.Equal(PlcService.Done, io.Regs[s.StatusRegister]);
            Assert.Equal(0, io.Regs[s.TriggerRegister]);
            // Thứ tự handshake: Bận → kết quả → xóa Trigger → Xong (Xong ghi cuối: PLC thấy Xong mà ghi ngay mã mới thì không bị PC xóa đè)
            var w = io.Writes.ToList();
            Assert.True(w.FindIndex(x => x == (s.StatusRegister, PlcService.Busy)) < w.FindIndex(x => x == (s.TriggerRegister, 0)));
            Assert.Equal((s.StatusRegister, PlcService.Done), w.Last());
        }

        [Fact]
        public void SharedTrigger_RunAll_WritesCycleResult()
        {
            var s = Settings();
            var (plc, io, ran) = Make(s, cam => cam == "CAM4" ? FlowVerdict.Ng : FlowVerdict.Ok);
            io.Regs[s.TriggerRegister] = s.RunAllCode;
            plc.Poll();
            Assert.Equal(4, ran.Count);
            Assert.Equal(PlcService.ResultNg, io.Regs[s.CycleResultRegister]);
            Assert.Equal(PlcService.ResultOk, io.Regs[s.Channel("CAM1").ResultRegister]);
            Assert.Equal(PlcService.ResultNg, io.Regs[s.Channel("CAM4").ResultRegister]);
        }

        [Fact]
        public void SharedTrigger_UnknownCode_SetsFail_AndSameCodeNotRepeated()
        {
            var s = Settings(); s.PcClearTrigger = false;
            var (plc, io, ran) = Make(s, _ => FlowVerdict.Ok);
            io.Regs[s.TriggerRegister] = 7;
            plc.Poll();
            Assert.Empty(ran);
            Assert.Equal(PlcService.Fail, io.Regs[s.StatusRegister]);
            // PLC chưa xóa mã → không chạy lại; xóa rồi gửi lại → chạy
            io.Regs[s.TriggerRegister] = 1; plc.Poll(); plc.Poll();
            Assert.Single(ran);
            io.Regs[s.TriggerRegister] = 0; plc.Poll();
            io.Regs[s.TriggerRegister] = 1; plc.Poll();
            Assert.Equal(2, ran.Count);
        }

        [Fact]
        public void OwnTrigger_PerCamera_RunsInBackground()
        {
            var s = Settings(); s.TriggerRegister = -1;
            s.Channel("CAM1").TriggerRegister = 200; s.Channel("CAM1").StatusRegister = 201;
            s.Channel("CAM3").TriggerRegister = 202; s.Channel("CAM3").StatusRegister = 203;
            var (plc, io, ran) = Make(s, cam => cam == "CAM3" ? FlowVerdict.Error : FlowVerdict.Ok);
            io.Regs[200] = 1; io.Regs[202] = 1;
            plc.Poll();
            var until = DateTime.Now.AddSeconds(3);
            while ((io.Regs.GetOrAdd(201, 0) != PlcService.Done || io.Regs.GetOrAdd(203, 0) != PlcService.Fail) && DateTime.Now < until) Thread.Sleep(10);
            Assert.Equal(PlcService.Done, io.Regs[201]);
            Assert.Equal(PlcService.Fail, io.Regs[203]);
            Assert.Equal(PlcService.ResultError, io.Regs[s.Channel("CAM3").ResultRegister]);
            Assert.Equal(0, io.Regs[200]);
            Assert.Equal(2, ran.Count);
        }

        [Fact]
        public void DefectCode_FromExecutedNgResultNode()
        {
            var reg = NodeRegistry.CreateSimulated();
            var engine = new FlowEngine(reg, SampleFlows.Globals());
            var doc = SampleFlows.Cam3(reg);
            var run = engine.RunToEnd(doc, SimulatedImages.Frame(12)); // ảnh 12: xước → NG
            Assert.Equal(FlowVerdict.Ng, run.Verdict);
            var code = PlcService.DefectCode(new ChannelResult { Run = run, Verdict = run.Verdict });
            Assert.Equal(Array.IndexOf(PlcService.DefectNames, "Xước"), code);
            Assert.Equal(0, PlcService.DefectCode(new ChannelResult { Verdict = FlowVerdict.Ok }));
        }

        [Fact]
        public void Settings_SaveLoad_RoundTrip()
        {
            var path = Path.Combine(Path.GetTempPath(), "va_dev_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var s = new DeviceSettings();
                s.Camera("CAM2").Kind = CameraKinds.Mvs; s.Camera("CAM2").Serial = "DA1234"; s.Camera("CAM2").LightLines = "1, 2";
                s.Plc.Ip = "10.0.0.5"; s.Plc.Channel("CAM2").TriggerCode = 5;
                s.Save(path); s.Save(path);
                var l = DeviceSettings.Load(path);
                Assert.Equal("DA1234", l.Camera("CAM2").Serial);
                Assert.Equal(new[] { 1, 2 }, l.Camera("CAM2").GetLightLines());
                Assert.Equal(5, l.Plc.Channel("CAM2").TriggerCode);
                File.WriteAllText(path, "{hỏng");
                Assert.NotNull(DeviceSettings.Load(path));
            }
            finally { File.Delete(path); }
        }
    }
}
