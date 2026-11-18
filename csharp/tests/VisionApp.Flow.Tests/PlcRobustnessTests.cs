using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using VisionApp.Devices;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;
using Xunit;
using Xunit.Abstractions;

namespace VisionApp.Flow.Tests
{
    /// <summary>PLC trong tình huống xấu (kế hoạch test A3): rớt mạng giữa lần chạy, PLC phản ứng nhanh, PLC đổi mã khi đang chạy, độ trễ.</summary>
    public class PlcRobustnessTests
    {
        private readonly ITestOutputHelper _out;
        public PlcRobustnessTests(ITestOutputHelper o) { _out = o; }

        private static PlcSettings Cfg(int port)
        {
            var s = new PlcSettings { Enabled = true, Ip = "127.0.0.1", Port = port, PollMs = 10, TimeoutMs = 800 };
            foreach (var cam in new[] { "CAM1", "CAM2", "CAM3", "CAM4" }) s.Channel(cam);
            return s;
        }

        private static bool Wait(Func<bool> cond, int ms = 8000)
        {
            var t = DateTime.Now;
            while ((DateTime.Now - t).TotalMilliseconds < ms) { if (cond()) return true; Thread.Sleep(10); }
            return cond();
        }

        private static ChannelResult Res(string cam) => new ChannelResult { CameraId = cam, Verdict = FlowVerdict.Ok };

        [Fact]
        public void PlcDropsWhileCameraRunning_TriggerStillHeld_IsAnsweredAfterReconnect()
        {
            using (var plc = new MiniModbusSlave())
            {
                var runs = 0;
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { Interlocked.Increment(ref runs); Thread.Sleep(700); return Res(cam); } };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Regs[100] = 1;
                    Assert.True(Wait(() => plc.Get(101) == PlcService.Busy), "chưa bắt đầu chạy");
                    plc.Stop();                         // rút cáp khi camera đang chạy: kết quả không ghi được
                    Thread.Sleep(900);
                    plc.Restart();                      // cắm lại: PLC vẫn giữ mã 1 (chưa nhận được trả lời)
                    Assert.True(Wait(() => plc.Get(101) == PlcService.Done && plc.Get(100) == 0, 12000),
                        $"PLC chờ mãi: Trạng thái D101 = {plc.Get(101)}, Trigger D100 = {plc.Get(100)}");
                    Assert.Equal(PlcService.ResultOk, plc.Get(110));
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void PlcWritesNextCodeTheMomentItSeesDone_NoTriggerLost()
        {
            using (var plc = new MiniModbusSlave())
            {
                var ran = new ConcurrentQueue<string>();
                var next = new ConcurrentQueue<int>(new[] { 2, 3, 4, 1, 2 });
                // PLC nhanh: vừa thấy Trạng thái = Done là ghi ngay mã kế tiếp (không chờ PC xóa Trigger)
                plc.OnWrite = (a, v) => { if (a == 101 && v == PlcService.Done && next.TryDequeue(out var c)) plc.Regs[100] = c; };
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { ran.Enqueue(cam); return Res(cam); } };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Regs[100] = 1;
                    Assert.True(Wait(() => ran.Count >= 6 && plc.Get(100) == 0 && plc.Get(101) == PlcService.Done),
                        $"mất trigger: đã chạy {ran.Count}/6 ({string.Join(",", ran)})");
                    Assert.Equal(new[] { "CAM1", "CAM2", "CAM3", "CAM4", "CAM1", "CAM2" }, ran.ToArray());
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void PlcChangesCodeWhileRunning_NewCodeIsNotWipedOut()
        {
            using (var plc = new MiniModbusSlave())
            {
                var ran = new ConcurrentQueue<string>();
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { ran.Enqueue(cam); Thread.Sleep(400); return Res(cam); } };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Regs[100] = 1;
                    Assert.True(Wait(() => plc.Get(101) == PlcService.Busy));
                    plc.Regs[100] = 3;                  // PLC sốt ruột: đổi mã khi CAM1 chưa xong
                    Assert.True(Wait(() => ran.Count >= 2 && plc.Get(100) == 0 && plc.Get(101) == PlcService.Done),
                        $"mã mới bị xóa mất: đã chạy {string.Join(",", ran)}, D100 = {plc.Get(100)}");
                    Assert.Equal(new[] { "CAM1", "CAM3" }, ran.ToArray());
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void RunAll_OneCameraLost_ReportsErrorNotNg_OtherCamerasStillAnswer_ThenRecovers()
        {
            using (var plc = new MiniModbusSlave())
            {
                var lost = true;
                var svc = new PlcService(Cfg(plc.Port))
                {
                    AllCameras = () => new[] { "CAM1", "CAM2", "CAM3", "CAM4" },
                    RunChannel = cam =>
                    {
                        if (cam == "CAM2" && lost) throw new InvalidOperationException("CAM2: hết thời gian chờ ảnh (mất camera)");
                        Thread.Sleep(cam == "CAM3" ? 300 : 20);
                        return Res(cam);
                    },
                };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Regs[100] = 99;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) != PlcService.Busy && plc.Get(101) != 0), "chạy tất cả bị treo");
                    Assert.Equal(PlcService.ResultError, plc.Get(112));               // CAM2: lỗi camera
                    Assert.Equal(PlcService.ResultOk, plc.Get(110));
                    Assert.Equal(PlcService.ResultOk, plc.Get(114));
                    Assert.Equal(PlcService.ResultOk, plc.Get(116));
                    Assert.Equal(PlcService.ResultError, plc.Get(102));               // chu kỳ: lỗi (dừng máy), không phải NG (loại hàng)
                    Assert.Equal(PlcService.Fail, plc.Get(101));

                    lost = false;                                                     // cắm lại camera
                    plc.Regs[101] = 0; plc.Regs[100] = 99;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) == PlcService.Done), "sau khi có lại camera không chạy");
                    Assert.Equal(PlcService.ResultOk, plc.Get(102));
                    Assert.Equal(PlcService.ResultOk, plc.Get(112));
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void Latency_TriggerToResult_IsWithinFewPollCycles()
        {
            using (var plc = new MiniModbusSlave())
            {
                var cfg = Cfg(plc.Port); cfg.PollMs = 20;   // mặc định của app
                var svc = new PlcService(cfg) { RunChannel = Res };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    var ms = new double[30];
                    for (var i = 0; i < ms.Length; i++)
                    {
                        var sw = Stopwatch.StartNew();
                        plc.Regs[100] = 1 + i % 4;
                        Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) == PlcService.Done));
                        ms[i] = sw.Elapsed.TotalMilliseconds;
                        plc.Regs[101] = 0;
                    }
                    Array.Sort(ms);
                    _out.WriteLine($"Trigger → kết quả (camera chạy 0 ms, chu kỳ đọc 20 ms): trung vị {ms[15]:0} ms, max {ms[29]:0} ms");
                    Assert.True(ms[15] < 120, $"trung vị {ms[15]:0} ms");
                }
                finally { svc.Stop(); }
            }
        }
    }
}
