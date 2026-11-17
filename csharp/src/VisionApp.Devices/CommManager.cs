using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace VisionApp.Devices
{
    /// <summary>Một kênh giao tiếp chuỗi (TCP Client / TCP Server / UDP / Serial).</summary>
    public abstract class CommChannel : IDisposable
    {
        protected CommChannel(CommDevice d) { Dev = d; _term = CommText.Unescape(d.Terminator); }
        public CommDevice Dev { get; }
        public string Name => Dev.Name;
        public abstract bool IsConnected { get; }
        /// <summary>Kênh đã mở và dùng được (TCP Server: đang nghe, dù chưa có client).</summary>
        public virtual bool IsOpen => IsConnected;
        public string Status { get; protected set; } = "Chưa mở";
        /// <summary>Gói đã tách theo ký tự kết thúc (đã bỏ ký tự kết thúc). Phát trên luồng nền.</summary>
        public event Action<string> Received;
        public event Action<string> Error;
        protected volatile bool Stopped;
        private readonly string _term;
        private readonly StringBuilder _buf = new StringBuilder();
        protected static readonly Encoding Enc = Encoding.UTF8;

        public abstract void Start();
        /// <summary>Gửi chuỗi (thêm ký tự kết thúc nếu chưa có); trả lỗi hoặc null.</summary>
        public string Send(string text)
        {
            if (!string.IsNullOrEmpty(_term) && !text.EndsWith(_term, StringComparison.Ordinal)) text += _term;
            try { return SendRaw(Enc.GetBytes(text)); }
            catch (Exception ex) { return ex.Message; }
        }
        protected abstract string SendRaw(byte[] data);
        public virtual void Dispose() { Stopped = true; }

        /// <summary>Ghép dữ liệu đọc được thành gói theo ký tự kết thúc (không có ký tự kết thúc: mỗi lần đọc là một gói).</summary>
        protected void Feed(string chunk)
        {
            if (string.IsNullOrEmpty(_term)) { if (chunk.Length > 0) Received?.Invoke(chunk); return; }
            List<string> done = null;
            lock (_buf)
            {
                _buf.Append(chunk);
                var s = _buf.ToString(); int i;
                while ((i = s.IndexOf(_term, StringComparison.Ordinal)) >= 0) { (done = done ?? new List<string>()).Add(s.Substring(0, i)); s = s.Substring(i + _term.Length); }
                _buf.Clear(); _buf.Append(s.Length > 65536 ? s.Substring(s.Length - 65536) : s);
            }
            if (done != null) foreach (var m in done) Received?.Invoke(m);
        }

        protected void Fail(string msg) { Status = msg; Error?.Invoke(msg); }

        public static CommChannel Create(CommDevice d)
        {
            switch (d.Kind)
            {
                case CommKinds.TcpServer: return new TcpServerChannel(d);
                case CommKinds.Udp: return new UdpChannel(d);
                case CommKinds.Serial: return new SerialChannel(d);
                default: return new TcpClientChannel(d);
            }
        }
    }

    public sealed class TcpClientChannel : CommChannel
    {
        private TcpClient _c;
        private readonly object _lock = new object();
        public TcpClientChannel(CommDevice d) : base(d) { }
        public override bool IsConnected { get { lock (_lock) return _c?.Connected == true; } }

        public override void Start() => new Thread(Loop) { IsBackground = true, Name = "comm-" + Name }.Start();

        private void Loop()
        {
            var buf = new byte[4096];
            while (!Stopped)
            {
                var c = new TcpClient();
                try
                {
                    Status = $"Đang kết nối {Dev.Ip}:{Dev.Port}…";
                    var ar = c.BeginConnect(Dev.Ip, Dev.Port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2000) || !c.Connected) throw new SocketException((int)SocketError.TimedOut);
                    c.EndConnect(ar);
                    lock (_lock) _c = c;
                    Status = $"Đã kết nối {Dev.Ip}:{Dev.Port}";
                    var s = c.GetStream();
                    int n;
                    while (!Stopped && (n = s.Read(buf, 0, buf.Length)) > 0) Feed(Enc.GetString(buf, 0, n));
                    if (!Stopped) Fail("Máy chủ đóng kết nối");
                }
                catch (Exception ex) { if (!Stopped) Fail($"Không kết nối được {Dev.Ip}:{Dev.Port} ({ex.Message})"); }
                finally { lock (_lock) { if (_c == c) _c = null; } try { c.Close(); } catch { } }
                if (!Dev.Reconnect) break;
                for (var i = 0; i < 20 && !Stopped; i++) Thread.Sleep(100);
            }
        }

        protected override string SendRaw(byte[] data)
        {
            lock (_lock)
            {
                if (_c?.Connected != true) return "chưa kết nối";
                _c.GetStream().Write(data, 0, data.Length);
                return null;
            }
        }

        public override void Dispose() { base.Dispose(); lock (_lock) { try { _c?.Close(); } catch { } _c = null; } }
    }

    public sealed class TcpServerChannel : CommChannel
    {
        private TcpListener _l;
        private readonly List<TcpClient> _clients = new List<TcpClient>();
        public TcpServerChannel(CommDevice d) : base(d) { }
        public override bool IsConnected { get { lock (_clients) return _clients.Count > 0; } }
        public int ClientCount { get { lock (_clients) return _clients.Count; } }
        public override bool IsOpen => _l != null && !Stopped;

        public override void Start()
        {
            try
            {
                var ip = IPAddress.TryParse(Dev.LocalIp, out var a) ? a : IPAddress.Any;
                _l = new TcpListener(ip, Dev.LocalPort);
                _l.Start();
                Status = $"Đang nghe {ip}:{Dev.LocalPort}";
                new Thread(Accept) { IsBackground = true, Name = "comm-" + Name }.Start();
            }
            catch (Exception ex) { Fail($"Không mở được cổng {Dev.LocalPort} ({ex.Message})"); }
        }

        private void Accept()
        {
            while (!Stopped)
            {
                TcpClient c;
                try { c = _l.AcceptTcpClient(); } catch { break; }
                lock (_clients) _clients.Add(c);
                Status = $"Đang nghe :{Dev.LocalPort} · {ClientCount} client";
                new Thread(() => Read(c)) { IsBackground = true }.Start();
            }
        }

        private void Read(TcpClient c)
        {
            var buf = new byte[4096];
            try { var s = c.GetStream(); int n; while (!Stopped && (n = s.Read(buf, 0, buf.Length)) > 0) Feed(Enc.GetString(buf, 0, n)); }
            catch { /* client đóng */ }
            lock (_clients) _clients.Remove(c);
            try { c.Close(); } catch { }
            if (!Stopped) Status = $"Đang nghe :{Dev.LocalPort} · {ClientCount} client";
        }

        protected override string SendRaw(byte[] data)
        {
            List<TcpClient> list; lock (_clients) list = _clients.ToList();
            if (list.Count == 0) return "chưa có client kết nối";
            string err = null;
            foreach (var c in list) try { c.GetStream().Write(data, 0, data.Length); } catch (Exception ex) { err = ex.Message; }
            return err;
        }

        public override void Dispose()
        {
            base.Dispose();
            try { _l?.Stop(); } catch { }
            lock (_clients) { foreach (var c in _clients) try { c.Close(); } catch { } _clients.Clear(); }
        }
    }

    public sealed class UdpChannel : CommChannel
    {
        private UdpClient _u;
        public UdpChannel(CommDevice d) : base(d) { }
        public override bool IsConnected => _u != null;

        public override void Start()
        {
            try
            {
                var ip = IPAddress.TryParse(Dev.LocalIp, out var a) ? a : IPAddress.Any;
                _u = new UdpClient(new IPEndPoint(ip, Dev.LocalPort));
                Status = $"UDP :{Dev.LocalPort} → {Dev.Ip}:{Dev.Port}";
                new Thread(Loop) { IsBackground = true, Name = "comm-" + Name }.Start();
            }
            catch (Exception ex) { _u = null; Fail($"Không mở được cổng UDP {Dev.LocalPort} ({ex.Message})"); }
        }

        private void Loop()
        {
            var ep = new IPEndPoint(IPAddress.Any, 0);
            while (!Stopped)
            {
                try { var d = _u.Receive(ref ep); Feed(Enc.GetString(d)); }
                catch { if (Stopped) break; Thread.Sleep(50); }
            }
        }

        protected override string SendRaw(byte[] data)
        {
            if (_u == null) return "cổng UDP chưa mở";
            _u.Send(data, data.Length, Dev.Ip, Dev.Port);
            return null;
        }

        public override void Dispose() { base.Dispose(); try { _u?.Close(); } catch { } _u = null; }
    }

    public sealed class SerialChannel : CommChannel
    {
        private SerialPort _p;
        private Timer _retry;
        public SerialChannel(CommDevice d) : base(d) { }
        public override bool IsConnected => _p?.IsOpen == true;

        public override void Start()
        {
            Open();
            if (!IsConnected && Dev.Reconnect) _retry = new Timer(_ => { if (!Stopped && !IsConnected) Open(); }, null, 2000, 2000);
        }

        private void Open()
        {
            try
            {
                var p = new SerialPort(Dev.SerialPort, Dev.Baud, (Parity)Enum.Parse(typeof(Parity), Dev.Parity), Dev.DataBits, (StopBits)Enum.Parse(typeof(StopBits), Dev.StopBits))
                { Encoding = Enc, WriteTimeout = 500 };
                p.DataReceived += (_, __) => { try { Feed(p.ReadExisting()); } catch { } };
                p.Open();
                _p = p;
                Status = $"Đã mở {Dev.SerialPort} {Dev.Baud}";
            }
            catch (Exception ex) { Fail($"Không mở được {Dev.SerialPort} ({ex.Message})"); }
        }

        protected override string SendRaw(byte[] data)
        {
            if (!IsConnected) return $"{Dev.SerialPort} chưa mở";
            _p.Write(data, 0, data.Length);
            return null;
        }

        public override void Dispose() { base.Dispose(); _retry?.Dispose(); try { _p?.Close(); } catch { } _p = null; }
    }

    /// <summary>
    /// Chạy các thiết bị giao tiếp chuỗi: nhận gói (đưa vào hộp thư cho module Nhận dữ liệu, phát sự kiện), gửi, heartbeat.
    /// Sự kiện phát trên luồng nền; giao diện tự chuyển về luồng giao diện.
    /// </summary>
    public sealed class CommManager : IDisposable
    {
        private readonly Dictionary<string, CommChannel> _ch = new Dictionary<string, CommChannel>(StringComparer.OrdinalIgnoreCase);
        private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _inbox = new ConcurrentDictionary<string, ConcurrentQueue<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Timer> _beats = new List<Timer>();
        public const int InboxMax = 100;

        /// <summary>Gói nhận từ thiết bị có bật "Tải dữ liệu lên": (thiết bị, chuỗi).</summary>
        public event Action<string, string> Received;
        /// <summary>Nhật ký: (RX / TX / ERR / INFO, thiết bị, nội dung).</summary>
        public event Action<string, string, string> Log;

        public void Start(CommSettings s)
        {
            Stop();
            foreach (var d in s.Devices.Where(d => d.Enabled))
            {
                var c = CommChannel.Create(d);
                var dev = d;
                c.Received += m =>
                {
                    Log?.Invoke("RX", dev.Name, CommText.Show(m));
                    if (!dev.Upload) return;
                    var q = _inbox.GetOrAdd(dev.Name, _ => new ConcurrentQueue<string>());
                    q.Enqueue(m);
                    while (q.Count > InboxMax && q.TryDequeue(out _)) { }
                    Received?.Invoke(dev.Name, m);
                };
                c.Error += m => Log?.Invoke("ERR", dev.Name, m);
                lock (_ch) _ch[d.Name] = c;
                c.Start();
            }
            foreach (var h in s.Heartbeats.Where(h => h.On && h.IntervalMs >= 10))
            {
                var hb = h; var second = false;
                _beats.Add(new Timer(_ =>
                {
                    var text = hb.Alternate && second ? hb.B : hb.A; second = !second;
                    Send(hb.Device, text, log: false);
                }, null, hb.IntervalMs, hb.IntervalMs));
            }
        }

        public void Stop()
        {
            foreach (var t in _beats) t.Dispose();
            _beats.Clear();
            lock (_ch) { foreach (var c in _ch.Values) c.Dispose(); _ch.Clear(); }
        }

        public void Dispose() => Stop();

        public CommChannel Channel(string name) { lock (_ch) return _ch.TryGetValue(name ?? "", out var c) ? c : null; }
        public List<CommChannel> Channels { get { lock (_ch) return _ch.Values.ToList(); } }

        /// <summary>Gửi tới thiết bị theo tên; trả lỗi hoặc null.</summary>
        public string Send(string device, string text, bool log = true)
        {
            var c = Channel(device);
            if (c == null) return $"không có thiết bị \"{device}\" đang bật";
            var err = c.Send(text ?? "");
            if (log || err != null) Log?.Invoke(err == null ? "TX" : "ERR", device, err ?? CommText.Show(text));
            return err;
        }

        /// <summary>Gói cũ nhất chưa lấy của thiết bị (peek: chỉ xem); null nếu chưa có.</summary>
        public string Take(string device, bool peek)
        {
            if (!_inbox.TryGetValue(device ?? "", out var q)) return null;
            return peek ? (q.TryPeek(out var p) ? p : null) : (q.TryDequeue(out var m) ? m : null);
        }

        public void ClearInbox() => _inbox.Clear();
    }
}
