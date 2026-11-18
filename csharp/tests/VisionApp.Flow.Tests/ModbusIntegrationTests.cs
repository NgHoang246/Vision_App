using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using VisionApp.Devices;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>
    /// PLC giả Modbus TCP (slave) chạy trong test: nhiều client, FC3 / FC6 / FC16, bật / tắt được để giả lập PLC rớt mạng.
    /// </summary>
    public sealed class MiniModbusSlave : IDisposable
    {
        private TcpListener _listener;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        public readonly ConcurrentDictionary<int, int> Regs = new ConcurrentDictionary<int, int>();
        public readonly ConcurrentQueue<(int Addr, int Value)> Writes = new ConcurrentQueue<(int, int)>();
        public int Port { get; private set; }
        public int Connections;
        /// <summary>Gọi sau mỗi lần PC ghi một thanh ghi (FC6) – để giả lập PLC phản ứng ngay (vd. thấy Done là ghi mã kế tiếp).</summary>
        public Action<int, int> OnWrite;

        public MiniModbusSlave(int port = 0) { Start(port); }

        public void Start(int port)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            var l = _listener;
            Task.Run(async () =>
            {
                while (true)
                {
                    TcpClient c;
                    try { c = await l.AcceptTcpClientAsync(); } catch { return; }
                    lock (_clients) _clients.Add(c);
                    Interlocked.Increment(ref Connections);
                    _ = Task.Run(() => Serve(c));
                }
            });
        }

        /// <summary>Giả lập PLC mất mạng: đóng cổng nghe và cắt mọi kết nối.</summary>
        public void Stop()
        {
            try { _listener?.Stop(); } catch { }
            lock (_clients) { foreach (var c in _clients) { try { c.Close(); } catch { } } _clients.Clear(); }
        }

        public void Restart() { Stop(); Start(Port); }

        public int Get(int a) => Regs.TryGetValue(a, out var v) ? v : 0;

        private void Serve(TcpClient c)
        {
            try
            {
                var s = c.GetStream();
                var head = new byte[7];
                while (true)
                {
                    if (!ReadAll(s, head, 7)) return;
                    var len = (head[4] << 8) | head[5];
                    var pdu = new byte[len - 1];
                    if (!ReadAll(s, pdu, pdu.Length)) return;
                    byte[] resp;
                    int U16(int i) => (pdu[i] << 8) | pdu[i + 1];
                    switch (pdu[0])
                    {
                        case 3:
                        {
                            int a = U16(1), n = U16(3);
                            resp = new byte[2 + n * 2]; resp[0] = 3; resp[1] = (byte)(n * 2);
                            for (var i = 0; i < n; i++) { var v = Get(a + i); resp[2 + i * 2] = (byte)(v >> 8); resp[3 + i * 2] = (byte)v; }
                            break;
                        }
                        case 6:
                        {
                            int a = U16(1), v = U16(3);
                            Regs[a] = v; Writes.Enqueue((a, v)); OnWrite?.Invoke(a, v);
                            resp = pdu.Take(5).ToArray();
                            break;
                        }
                        case 16:
                        {
                            int a = U16(1), n = U16(3);
                            for (var i = 0; i < n; i++) { var v = U16(6 + i * 2); Regs[a + i] = v; Writes.Enqueue((a + i, v)); }
                            resp = pdu.Take(5).ToArray();
                            break;
                        }
                        default: resp = new byte[] { (byte)(pdu[0] | 0x80), 1 }; break;
                    }
                    var outb = new byte[7 + resp.Length];
                    Array.Copy(head, outb, 4);
                    outb[4] = (byte)((resp.Length + 1) >> 8); outb[5] = (byte)(resp.Length + 1); outb[6] = head[6];
                    Array.Copy(resp, 0, outb, 7, resp.Length);
                    s.Write(outb, 0, outb.Length);
                }
            }
            catch { /* client đóng */ }
        }

        private static bool ReadAll(NetworkStream s, byte[] buf, int n)
        {
            var got = 0;
            while (got < n) { var r = s.Read(buf, got, n - got); if (r <= 0) return false; got += r; }
            return true;
        }

        public void Dispose() => Stop();
    }

    /// <summary>PlcService thật (ModbusTcpIo / NModbus) qua TCP tới PLC giả: bắt tay, mất kết nối, kết nối lại, trigger dồn dập.</summary>
    public class ModbusIntegrationTests
    {
        private static PlcSettings Cfg(int port)
        {
            var s = new PlcSettings { Enabled = true, Ip = "127.0.0.1", Port = port, PollMs = 10, TimeoutMs = 800 };
            foreach (var cam in new[] { "CAM1", "CAM2", "CAM3", "CAM4" }) s.Channel(cam);
            return s;
        }

        private static bool Wait(Func<bool> cond, int ms = 6000)
        {
            var t = DateTime.Now;
            while ((DateTime.Now - t).TotalMilliseconds < ms) { if (cond()) return true; Thread.Sleep(10); }
            return cond();
        }

        private static ChannelResult Res(string cam, FlowVerdict v) => new ChannelResult { CameraId = cam, Verdict = v };

        [Fact]
        public void Handshake_OverRealTcp()
        {
            using (var plc = new MiniModbusSlave())
            {
                var ran = new ConcurrentQueue<string>();
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { ran.Enqueue(cam); return Res(cam, cam == "CAM2" ? FlowVerdict.Ng : FlowVerdict.Ok); } };
                svc.AllCameras = () => new[] { "CAM1", "CAM2" };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected), "không kết nối được PLC giả");

                    plc.Regs[100] = 3;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) == PlcService.Done), "CAM3: chưa xong");
                    Assert.Equal(PlcService.ResultOk, plc.Get(114));

                    plc.Regs[100] = 99;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(102) == PlcService.ResultNg), "chạy tất cả: chưa xong");
                    Assert.Equal(PlcService.ResultNg, plc.Get(112));

                    plc.Regs[100] = 7;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) == PlcService.Fail), "mã lạ phải báo lỗi");
                    Assert.Equal(new[] { "CAM3", "CAM1", "CAM2" }.OrderBy(x => x), ran.Take(3).OrderBy(x => x));
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void PlcDropsAndComesBack_ServiceReconnects()
        {
            using (var plc = new MiniModbusSlave())
            {
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => Res(cam, FlowVerdict.Ok) };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Stop();                                              // rút cáp
                    Assert.True(Wait(() => !svc.IsConnected), "không phát hiện mất PLC");
                    Assert.False(string.IsNullOrEmpty(svc.LastError));
                    plc.Restart();                                           // cắm lại
                    Assert.True(Wait(() => svc.IsConnected, 10000), "không tự kết nối lại");
                    plc.Regs[100] = 1;
                    Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(110) == PlcService.ResultOk), "sau khi kết nối lại không chạy trigger");
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void PlcNotUpAtStart_ConnectsWhenItAppears()
        {
            int port;
            using (var probe = new MiniModbusSlave()) { port = probe.Port; }
            var svc = new PlcService(Cfg(port)) { RunChannel = cam => Res(cam, FlowVerdict.Ok) };
            try
            {
                svc.Start();
                Thread.Sleep(600);
                Assert.False(svc.IsConnected);
                Assert.Contains("MẤT KẾT NỐI", svc.StatusText);
                using (var plc = new MiniModbusSlave(port))
                {
                    Assert.True(Wait(() => svc.IsConnected, 10000), "PLC bật sau không kết nối được");
                    plc.Regs[100] = 4;
                    Assert.True(Wait(() => plc.Get(116) == PlcService.ResultOk));
                }
            }
            finally { svc.Stop(); }
        }

        [Fact]
        public void RapidTriggers_EachHandledOnce_InOrder()
        {
            using (var plc = new MiniModbusSlave())
            {
                var ran = new ConcurrentQueue<string>();
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { ran.Enqueue(cam); Thread.Sleep(30); return Res(cam, FlowVerdict.Ok); } };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    // PLC kiểu SmartInspection: ghi mã, chờ PC xóa về 0 rồi mới ghi mã kế tiếp
                    foreach (var code in new[] { 1, 2, 3, 3, 4, 1 })
                    {
                        plc.Regs[100] = code;
                        Assert.True(Wait(() => plc.Get(100) == 0 && plc.Get(101) == PlcService.Done), $"mã {code} chưa xong");
                    }
                    Assert.Equal(new[] { "CAM1", "CAM2", "CAM3", "CAM3", "CAM4", "CAM1" }, ran.ToArray());
                    Assert.Equal(6, svc.Triggers);
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void OwnTriggers_RunInParallel_AndHeartbeatTicks()
        {
            using (var plc = new MiniModbusSlave())
            {
                var cfg = Cfg(plc.Port);
                cfg.HeartbeatRegister = 105;
                cfg.Channel("CAM1").TriggerRegister = 120; cfg.Channel("CAM1").StatusRegister = 121;
                cfg.Channel("CAM2").TriggerRegister = 122; cfg.Channel("CAM2").StatusRegister = 123;
                var running = 0; var maxParallel = 0;
                var svc = new PlcService(cfg)
                {
                    RunChannel = cam =>
                    {
                        var n = Interlocked.Increment(ref running);
                        lock (cfg) maxParallel = Math.Max(maxParallel, n);
                        Thread.Sleep(300);
                        Interlocked.Decrement(ref running);
                        return Res(cam, FlowVerdict.Ok);
                    },
                };
                try
                {
                    svc.Start();
                    Assert.True(Wait(() => svc.IsConnected));
                    plc.Regs[120] = 1; plc.Regs[122] = 1;
                    Assert.True(Wait(() => plc.Get(121) == PlcService.Done && plc.Get(123) == PlcService.Done), "trigger riêng chưa xong");
                    Assert.Equal(0, plc.Get(120)); Assert.Equal(0, plc.Get(122));
                    Assert.Equal(2, maxParallel);
                    Assert.Equal(PlcService.ResultOk, plc.Get(110));
                    var hb = plc.Get(105);
                    Assert.True(Wait(() => plc.Get(105) != hb, 2500), "heartbeat không tăng");
                }
                finally { svc.Stop(); }
            }
        }

        [Fact]
        public void TestConnection_ReportsQuicklyWhenPlcAbsent()
        {
            int port;
            using (var probe = new MiniModbusSlave()) { port = probe.Port; }
            var t = DateTime.Now;
            Assert.False(PlcService.Test(Cfg(port), out var msg));
            Assert.True((DateTime.Now - t).TotalSeconds < 4, "kiểm tra kết nối quá lâu");
            Assert.False(string.IsNullOrEmpty(msg));
            using (var plc = new MiniModbusSlave(port))
            {
                plc.Regs[100] = 5;
                Assert.True(PlcService.Test(Cfg(port), out msg), msg);
                Assert.Contains("D100 = 5", msg);
            }
        }

        [Fact]
        public void StopWhileRunning_DoesNotHang_AndClosesConnection()
        {
            using (var plc = new MiniModbusSlave())
            {
                var svc = new PlcService(Cfg(plc.Port)) { RunChannel = cam => { Thread.Sleep(2500); return Res(cam, FlowVerdict.Ok); } };
                svc.Start();
                Assert.True(Wait(() => svc.IsConnected));
                plc.Regs[100] = 1;
                Assert.True(Wait(() => plc.Get(101) == PlcService.Busy));
                var t = DateTime.Now;
                svc.Stop();
                Assert.True((DateTime.Now - t).TotalSeconds < 3, "Dừng bị treo");
                Assert.False(svc.IsConnected);
                // Bật lại ngay sau khi dừng phải chạy được
                svc.RunChannel = cam => Res(cam, FlowVerdict.Ok);
                svc.Start();
                Assert.True(Wait(() => svc.IsConnected));
                plc.Regs[100] = 2;
                Assert.True(Wait(() => plc.Get(112) == PlcService.ResultOk), "bật lại sau khi dừng không chạy");
                svc.Stop();
            }
        }
    }
}
