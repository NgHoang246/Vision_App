using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using VisionApp.Devices;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Quản lý giao tiếp theo VisionMaster: TCP / UDP (loopback), tách gói, trigger chuỗi, sự kiện nhận / gửi, SetGlobalValue, heartbeat.</summary>
    public class CommTests
    {
        private static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0); l.Start();
            var p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p;
        }

        private static bool Wait(Func<bool> ok, int ms = 4000)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms) { if (ok()) return true; Thread.Sleep(20); }
            return ok();
        }

        [Fact]
        public void TcpServer_And_Client_ExchangeFramedMessages()
        {
            var port = FreePort();
            var s = new CommSettings();
            s.Devices.Add(new CommDevice { Name = "Srv", Kind = CommKinds.TcpServer, LocalIp = "127.0.0.1", LocalPort = port });
            s.Devices.Add(new CommDevice { Name = "Cli", Kind = CommKinds.TcpClient, Ip = "127.0.0.1", Port = port });
            s.Devices.Add(new CommDevice { Name = "Off", Kind = CommKinds.TcpClient, Ip = "127.0.0.1", Port = port, Upload = false });
            using (var m = new CommManager())
            {
                var got = new ConcurrentQueue<string>();
                m.Received += (d, t) => got.Enqueue(d + ":" + t);
                m.Start(s);
                Assert.True(Wait(() => m.Channel("Cli").IsConnected && ((TcpServerChannel)m.Channel("Srv")).ClientCount == 2), "chưa kết nối");

                Assert.Null(m.Send("Cli", "T1"));                       // thêm \r\n
                Assert.True(Wait(() => got.Contains("Srv:T1")));
                Assert.Null(m.Send("Srv", "A;1\r\nB;2\r\n"));            // một lần gửi, hai gói, tới mọi client
                Assert.True(Wait(() => got.Contains("Cli:B;2")));
                Assert.Contains("Cli:A;1", got);
                Assert.DoesNotContain(got, x => x.StartsWith("Off:"));  // tắt "tải dữ liệu lên": không đưa lên

                Assert.Equal("A;1", m.Take("Cli", true));
                Assert.Equal("A;1", m.Take("Cli", false));
                Assert.Equal("B;2", m.Take("Cli", false));
                Assert.Null(m.Take("Cli", false));
                Assert.NotNull(m.Send("KhongCo", "x"));
            }
        }

        [Fact]
        public void Udp_SendsAndReceives()
        {
            int a = FreePort(), b = FreePort();
            var s = new CommSettings();
            s.Devices.Add(new CommDevice { Name = "U1", Kind = CommKinds.Udp, LocalIp = "127.0.0.1", LocalPort = a, Ip = "127.0.0.1", Port = b, Terminator = "" });
            s.Devices.Add(new CommDevice { Name = "U2", Kind = CommKinds.Udp, LocalIp = "127.0.0.1", LocalPort = b, Ip = "127.0.0.1", Port = a, Terminator = "" });
            using (var m = new CommManager())
            {
                var got = new ConcurrentQueue<string>();
                m.Received += (d, t) => got.Enqueue(d + ":" + t);
                m.Start(s);
                Assert.Null(m.Send("U1", "hello"));
                Assert.True(Wait(() => got.Contains("U2:hello")));
            }
        }

        [Fact]
        public void Heartbeat_Alternates()
        {
            var port = FreePort();
            var s = new CommSettings();
            s.Devices.Add(new CommDevice { Name = "Srv", Kind = CommKinds.TcpServer, LocalIp = "127.0.0.1", LocalPort = port });
            s.Devices.Add(new CommDevice { Name = "Cli", Kind = CommKinds.TcpClient, Ip = "127.0.0.1", Port = port });
            s.Heartbeats.Add(new Heartbeat { Device = "Cli", Alternate = true, A = "1", B = "0", IntervalMs = 50, On = true });
            using (var m = new CommManager())
            {
                var got = new ConcurrentQueue<string>();
                m.Received += (d, t) => { if (d == "Srv") got.Enqueue(t); };
                m.Start(s);
                Assert.True(Wait(() => got.Count >= 4));
                var seq = got.Take(4).ToList();
                Assert.Contains("1", seq); Assert.Contains("0", seq);
                Assert.NotEqual(seq[0], seq[1]);
            }
        }

        [Theory]
        [InlineData(MatchModes.Exact, "T1", " T1 ", true)]
        [InlineData(MatchModes.Exact, "T1", "T12", false)]
        [InlineData(MatchModes.Partial, "T1", "xxT1yy", true)]
        [InlineData(MatchModes.Partial, "T1", "T2", false)]
        [InlineData(MatchModes.Any, "T1", "abc", true)]
        public void StringTrigger_MatchModes(string mode, string text, string recv, bool expected)
        {
            Assert.Equal(expected, new StringTrigger { Text = text, Match = mode }.Matches("TCP", recv));
            Assert.False(new StringTrigger { Text = text, Match = mode, Device = "Khac" }.Matches("TCP", recv)); // khác thiết bị
            Assert.False(new StringTrigger { Text = text, Match = mode, On = false }.Matches("TCP", recv));
        }

        [Fact]
        public void ReceiveEvent_ParsesByDelimiterAndLength_SendEventAssembles()
        {
            var e = new ReceiveEvent { Delimiter = ",", Length = 7 };
            Assert.Equal(new[] { "SOL", "ABC" }, e.Parse("SOL,ABC"));
            Assert.Null(e.Parse("SOL,AB"));
            Assert.Equal("ABC", EventTrigger.Resolve("$2", "SOL,ABC", e.Parse("SOL,ABC")));
            Assert.Equal("SOL,ABC", EventTrigger.Resolve("$0", "SOL,ABC", null));
            Assert.Equal("L1", EventTrigger.Resolve("L1", "x", null));

            var se = new SendEvent { Delimiter = ";", Items = new List<string> { "\"OK\"", "KhoangCach", "MaQR" } };
            var g = new Dictionary<string, string> { ["KhoangCach"] = "15.02", ["MaQR"] = "A1" };
            Assert.Equal("OK;15.02;A1\r\n", se.Assemble(n => g.TryGetValue(n, out var v) ? v : null));
            Assert.Equal("OK;7;A1\r\n", se.Assemble(n => g.TryGetValue(n, out var v) ? v : null, new object[] { null, 7.0 }));
        }

        [Fact]
        public void SetGlobalValue_ParsesPairs()
        {
            var p = CommText.ParseSetGlobal("SetGlobalValue: var0=0; MaQR = AB C,KhoangCach=1.5");
            Assert.Equal(new[] { "var0=0", "MaQR=AB C", "KhoangCach=1.5" }, p.Select(x => x.Key + "=" + x.Value));
            Assert.Null(CommText.ParseSetGlobal("T1"));
        }

        [Fact]
        public void PlcTest_AgainstPlainTcpTool_ExplainsItIsNotModbus()
        {
            // Giống Hercules ở chế độ TCP Server: nhận kết nối, không trả lời Modbus
            var l = new TcpListener(IPAddress.Loopback, 0); l.Start();
            var port = ((IPEndPoint)l.LocalEndpoint).Port;
            var held = new List<TcpClient>();
            l.BeginAcceptTcpClient(ar => { try { held.Add(l.EndAcceptTcpClient(ar)); } catch { } }, null);
            try
            {
                var ok = PlcService.Test(new PlcSettings { Ip = "127.0.0.1", Port = port, TimeoutMs = 400 }, out var msg);
                Assert.False(ok);
                Assert.Contains("không trả lời Modbus TCP", msg);
                Assert.Contains("plc_sim.py", msg);

                // Không có gì nghe ở cổng → lỗi kết nối, không kèm gợi ý Hercules
                l.Stop();
                Assert.False(PlcService.Test(new PlcSettings { Ip = "127.0.0.1", Port = port, TimeoutMs = 400 }, out var msg2));
                Assert.DoesNotContain("Hercules", msg2);
            }
            finally { l.Stop(); foreach (var c in held) c.Close(); }
        }

        private sealed class MemoryRegisters : IRegisterIo
        {
            private readonly Dictionary<int, int> _r = new Dictionary<int, int>();
            public bool IsOpen { get; private set; }
            public void Open() => IsOpen = true;
            public ushort Read(int a) => (ushort)(_r.TryGetValue(a, out var v) ? v : 0);
            public void Write(int a, int v) => _r[a] = v;
            public void Dispose() => IsOpen = false;
        }

        [Fact]
        public void PlcProbe_WritesThenReadsBack_WithoutRunning()
        {
            var mem = new MemoryRegisters();
            var cfg = new PlcSettings();
            Assert.True(PlcService.Probe(cfg, 101, 2, out var msg, _ => mem));
            Assert.Equal(2, mem.Read(101));
            Assert.Contains("Ghi D101 = 2", msg);
            Assert.Contains("đọc lại D101 = 2", msg);
            Assert.True(PlcService.Probe(cfg, 101, null, out msg, _ => mem));
            Assert.Equal("Đọc D101 = 2", msg);
        }

        [Theory]
        [InlineData(1, "03 Holding Register")]   // Modbus Slave để F = 01 (Coil) → từ chối FC03
        [InlineData(2, "Quantity ≥ 104")]         // Modbus Slave mặc định chỉ 10 thanh ghi, app dùng 100–103
        public void PlcTest_SlaveRejectsRequest_SaysWhatToChange(byte code, string hint)
        {
            // Slave Modbus TCP giả: đọc khung yêu cầu, trả lời ngoại lệ (function | 0x80, code)
            var l = new TcpListener(IPAddress.Loopback, 0); l.Start();
            var port = ((IPEndPoint)l.LocalEndpoint).Port;
            var server = System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    while (true)
                    {
                        var c = l.AcceptTcpClient();
                        var s = c.GetStream();
                        var req = new byte[12];
                        int n = 0;
                        while (n < req.Length) { var r = s.Read(req, n, req.Length - n); if (r <= 0) break; n += r; }
                        if (n < req.Length) { c.Close(); continue; }
                        var resp = new byte[] { req[0], req[1], 0, 0, 0, 3, req[6], (byte)(req[7] | 0x80), code };
                        s.Write(resp, 0, resp.Length);
                        System.Threading.Thread.Sleep(200);
                        c.Close();
                    }
                }
                catch { }
            });
            try
            {
                var ok = PlcService.Test(new PlcSettings { Ip = "127.0.0.1", Port = port, TimeoutMs = 1000 }, out var msg);
                Assert.False(ok);
                Assert.Contains("đã kết nối", msg);
                Assert.Contains(hint, msg);
                Assert.DoesNotContain("Hercules", msg);
            }
            finally { l.Stop(); }
        }

        [Fact]
        public void Validate_CatchesDuplicateNamesAndPorts()
        {
            var s = new CommSettings();
            s.Devices.Add(new CommDevice { Name = "A" }); s.Devices.Add(new CommDevice { Name = "a" });
            Assert.Contains("Trùng", s.Validate());
            s.Devices[1].Name = "B"; s.Devices[1].Kind = CommKinds.TcpServer; s.Devices[1].LocalPort = 0;
            Assert.Contains("cổng cục bộ", s.Validate());
            s.Devices[1].LocalPort = 9000;
            Assert.Null(s.Validate());
        }
    }
}
