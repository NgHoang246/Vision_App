using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Modbus.Device;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;

namespace VisionApp.Devices
{
    /// <summary>Đọc/ghi thanh ghi giữ (holding register). Bản thật: Modbus TCP; test: bộ nhớ.</summary>
    public interface IRegisterIo : IDisposable
    {
        bool IsOpen { get; }
        void Open();
        ushort Read(int address);
        void Write(int address, int value);
    }

    /// <summary>Modbus TCP qua NModbus4 (giống PlcService của SmartInspection).</summary>
    public sealed class ModbusTcpIo : IRegisterIo
    {
        private readonly PlcSettings _cfg;
        private TcpClient _client;
        private IModbusMaster _master;

        public ModbusTcpIo(PlcSettings cfg) { _cfg = cfg; }
        public bool IsOpen => _master != null && _client != null && _client.Connected;

        public void Open()
        {
            if (IsOpen) return;
            Dispose();
            _client = new TcpClient();
            var ar = _client.BeginConnect(_cfg.Ip, _cfg.Port, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(2000) || !_client.Connected) { Dispose(); throw new TimeoutException($"Không kết nối được {_cfg.Ip}:{_cfg.Port}"); }
            _client.EndConnect(ar);
            _master = ModbusIpMaster.CreateIp(_client);
            _master.Transport.ReadTimeout = _cfg.TimeoutMs;
            _master.Transport.WriteTimeout = _cfg.TimeoutMs;
            _master.Transport.Retries = 1;
        }

        public ushort Read(int address) => _master.ReadHoldingRegisters((byte)_cfg.UnitId, (ushort)address, 1)[0];
        public void Write(int address, int value) => _master.WriteSingleRegister((byte)_cfg.UnitId, (ushort)address, (ushort)value);

        public void Dispose()
        {
            try { _master?.Dispose(); } catch { }
            try { _client?.Close(); } catch { }
            _master = null; _client = null;
        }
    }

    /// <summary>
    /// Lắng nghe trigger PLC khi màn Run ở AUTO. Mỗi camera chạy trên luồng riêng nên các camera có trigger riêng
    /// chạy song song; một camera đang bận thì trigger mới của nó chờ (không mất vì PLC giữ mã đến khi PC xóa).
    /// Mọi I/O đi qua một khóa (Modbus TCP không cho gửi đồng thời trên một kết nối).
    /// </summary>
    public sealed class PlcService : IDisposable
    {
        public const int Busy = 1, Done = 2, Fail = 3;
        public const int ResultOk = 1, ResultNg = 2, ResultError = 3;

        private readonly PlcSettings _cfg;
        private readonly Func<PlcSettings, IRegisterIo> _ioFactory;
        private readonly object _io = new object();
        private IRegisterIo _port;
        private Thread _thread;
        private volatile bool _running;
        private int _lastShared;
        private readonly Dictionary<string, int> _lastOwn = new Dictionary<string, int>();
        private readonly HashSet<string> _busy = new HashSet<string>();
        private int _heartbeat;
        private DateTime _lastBeat = DateTime.MinValue;

        /// <summary>Chạy một camera, trả kết quả (gọi trên luồng nền).</summary>
        public Func<string, ChannelResult> RunChannel { get; set; }
        /// <summary>Danh sách camera cho mã "chạy tất cả".</summary>
        public Func<IReadOnlyList<string>> AllCameras { get; set; }
        public Action<string, string> Log { get; set; } = (_, __) => { };
        public event Action StatusChanged;

        public PlcService(PlcSettings cfg, Func<PlcSettings, IRegisterIo> ioFactory = null)
        {
            _cfg = cfg;
            _ioFactory = ioFactory ?? (c => new ModbusTcpIo(c));
        }

        public PlcSettings Settings => _cfg;
        public bool IsRunning => _running;
        public bool IsConnected { get; private set; }
        public string LastError { get; private set; } = "";
        public long Triggers { get; private set; }

        public string StatusText =>
            !_cfg.Enabled ? "PLC: không dùng" :
            !_running ? $"PLC: {_cfg.Ip}:{_cfg.Port} (chưa chạy sản xuất)" :
            IsConnected ? $"PLC: đã kết nối {_cfg.Ip} · {Triggers} trigger" : $"PLC: MẤT KẾT NỐI {_cfg.Ip} — {LastError}";

        public void Start()
        {
            if (_running) return;
            _running = true;
            _lastShared = 0; _lastOwn.Clear();
            _thread = new Thread(Loop) { IsBackground = true, Name = "PLC" };
            _thread.Start();
            Log("info", $"PLC: lắng nghe {_cfg.Ip}:{_cfg.Port}" + (_cfg.TriggerRegister >= 0 ? $" · Trigger D{_cfg.TriggerRegister}" : ""));
        }

        public void Stop()
        {
            _running = false;
            _thread?.Join(1500);
            _thread = null;
            lock (_io) { _port?.Dispose(); _port = null; }
            SetConnected(false, "");
        }

        /// <summary>Thử kết nối và đọc thanh ghi Trigger (Cài đặt › PLC › Kiểm tra kết nối).</summary>
        public static bool Test(PlcSettings cfg, out string message, Func<PlcSettings, IRegisterIo> ioFactory = null)
        {
            var opened = false;
            try
            {
                using (var io = (ioFactory ?? (c => new ModbusTcpIo(c)))(cfg))
                {
                    io.Open();
                    opened = true;
                    var reg = cfg.TriggerRegister >= 0 ? cfg.TriggerRegister : cfg.Channels.Select(c => c.TriggerRegister).FirstOrDefault(r => r >= 0);
                    message = reg >= 0 ? $"Kết nối {cfg.Ip}:{cfg.Port} thành công · D{reg} = {io.Read(reg)}" : $"Kết nối {cfg.Ip}:{cfg.Port} thành công";
                    return true;
                }
            }
            catch (Exception ex)
            {
                message = Friendly(ex, cfg);
                // Kết nối TCP được nhưng không có trả lời Modbus: thường là trỏ nhầm sang công cụ chuỗi (Hercules, Packet Sender…)
                if (opened && ex.GetType().Name != "SlaveException")
                    message += " · Cổng này nhận kết nối TCP nhưng không trả lời Modbus TCP. Hercules / Packet Sender không giả lập được PLC Modbus: " +
                               "dùng tools\\plc_sim.py (hoặc Modbus Slave), hoặc thêm thiết bị TCP ở danh sách thiết bị để trigger bằng chuỗi.";
                return false;
            }
        }

        /// <summary>
        /// Đọc / ghi thử một thanh ghi, không cần chạy sản xuất (Giao tiếp › PLC › Dữ liệu gửi).
        /// value = null: chỉ đọc; có giá trị: ghi (FC06) rồi đọc lại (FC03) để xác nhận.
        /// </summary>
        public static bool Probe(PlcSettings cfg, int address, int? value, out string message, Func<PlcSettings, IRegisterIo> ioFactory = null)
        {
            try
            {
                using (var io = (ioFactory ?? (c => new ModbusTcpIo(c)))(cfg))
                {
                    io.Open();
                    if (value == null) { message = $"Đọc D{address} = {io.Read(address)}"; return true; }
                    io.Write(address, value.Value);
                    var back = io.Read(address);
                    message = $"Ghi D{address} = {value} · đọc lại D{address} = {back}";
                    return back == (ushort)value.Value;
                }
            }
            catch (Exception ex) { message = Friendly(ex, cfg); return false; }
        }

        /// <summary>Lỗi mạng / Modbus → câu tiếng Việt dễ hiểu (thông báo gốc của Windows thường là tiếng Anh, khó hiểu).</summary>
        public static string Friendly(Exception ex, PlcSettings cfg)
        {
            var at = $"{cfg.Ip}:{cfg.Port}";
            switch (ex)
            {
                case TimeoutException _ when ex.Message.StartsWith("Không"): return ex.Message;
                case TimeoutException _: return $"PLC {at} không trả lời (quá {cfg.TimeoutMs} ms)";
                case System.IO.IOException _:
                case SocketException _:
                case ObjectDisposedException _:
                    return $"Mất kết nối tới PLC {at}";
                case InvalidOperationException _ when ex.Message.IndexOf("socket", StringComparison.OrdinalIgnoreCase) >= 0
                                                   || ex.Message.IndexOf("connect", StringComparison.OrdinalIgnoreCase) >= 0:
                    return $"Mất kết nối tới PLC {at}";
                case Modbus.SlaveException se:
                    switch (se.SlaveExceptionCode)
                    {
                        case 1:
                            return $"PLC {at} đã kết nối nhưng không nhận lệnh đọc thanh ghi giữ (FC03). " +
                                   "Nếu dùng Modbus Slave: Setup › Slave Definition › Function chọn \"03 Holding Register (4x)\" (cửa sổ đang ghi F = 01 là Coil).";
                        case 2:
                            var top = new[] { cfg.TriggerRegister, cfg.StatusRegister, cfg.CycleResultRegister, cfg.LastResultRegister, cfg.HeartbeatRegister }.Max();
                            return $"PLC {at} đã kết nối nhưng thanh ghi {top} nằm ngoài vùng PLC cho phép. " +
                                   $"Nếu dùng Modbus Slave: Setup › Slave Definition › Address = 0, Quantity ≥ {top + 1}.";
                        default:
                            return $"PLC {at} từ chối lệnh (mã lỗi Modbus {se.SlaveExceptionCode}) – kiểm tra Unit ID và địa chỉ thanh ghi.";
                    }
                default:
                    return ex.Message;
            }
        }

        // ---------------- I/O có khóa ----------------

        private ushort Read(int address) { lock (_io) return _port.Read(address); }

        private void Write(int address, int value)
        {
            if (address < 0) return;
            lock (_io) { if (_port != null && _port.IsOpen) _port.Write(address, value); }
        }

        /// <summary>Ghi thanh ghi từ flow (node "Ghi PLC") khi đang chạy AUTO. Ném lỗi nếu chưa kết nối.</summary>
        public void WriteRegister(int address, int value)
        {
            if (address < 0 || address > 65535) throw new ArgumentOutOfRangeException(nameof(address));
            lock (_io)
            {
                if (_port == null || !_port.IsOpen) throw new InvalidOperationException("PLC chưa kết nối");
                _port.Write(address, value);
            }
        }

        private bool EnsureOpen()
        {
            lock (_io)
            {
                if (_port != null && _port.IsOpen) return true;
                try
                {
                    _port?.Dispose();
                    _port = _ioFactory(_cfg);
                    _port.Open();
                    SetConnected(true, "");
                    return true;
                }
                catch (Exception ex)
                {
                    _port?.Dispose(); _port = null;
                    SetConnected(false, Friendly(ex, _cfg));
                    return false;
                }
            }
        }

        private void SetConnected(bool c, string err)
        {
            var changed = IsConnected != c || LastError != err;
            IsConnected = c; LastError = err ?? "";
            if (!changed) return;
            if (!c && !string.IsNullOrEmpty(err)) Log("err", "PLC: " + err);
            else if (c) Log("info", $"PLC: đã kết nối {_cfg.Ip}:{_cfg.Port}");
            StatusChanged?.Invoke();
        }

        // ---------------- vòng đọc trigger ----------------

        private void Loop()
        {
            while (_running)
            {
                try
                {
                    if (!EnsureOpen()) { Sleep(2000); continue; }
                    Poll();
                    Sleep(Math.Max(5, _cfg.PollMs));
                }
                catch (Exception ex)
                {
                    lock (_io) { _port?.Dispose(); _port = null; }
                    SetConnected(false, Friendly(ex, _cfg));
                    Sleep(1000);
                }
            }
        }

        private void Sleep(int ms)
        {
            for (var t = 0; t < ms && _running; t += 50) Thread.Sleep(Math.Min(50, ms - t));
        }

        /// <summary>Một lượt đọc: heartbeat, Trigger chung, Trigger riêng từng camera. Public để test chạy từng bước.</summary>
        public void Poll()
        {
            if (_cfg.HeartbeatRegister >= 0 && (DateTime.Now - _lastBeat).TotalMilliseconds >= 1000)
            {
                _heartbeat = (_heartbeat + 1) % 10000;
                Write(_cfg.HeartbeatRegister, _heartbeat);
                _lastBeat = DateTime.Now;
            }

            if (_cfg.TriggerRegister >= 0)
            {
                int code = Read(_cfg.TriggerRegister);
                if (code == 0) _lastShared = 0;
                else if (code != _lastShared)
                {
                    _lastShared = code;
                    HandleShared(code);
                }
            }

            foreach (var ch in _cfg.Channels.Where(c => c.TriggerRegister >= 0))
            {
                int v = Read(ch.TriggerRegister);
                _lastOwn.TryGetValue(ch.CameraId, out var last);
                if (v == 0) { _lastOwn[ch.CameraId] = 0; continue; }
                if (v == last) continue;
                lock (_busy) { if (_busy.Contains(ch.CameraId)) continue; _busy.Add(ch.CameraId); }
                _lastOwn[ch.CameraId] = v;
                var c = ch; var code = v;
                Task.Run(() =>
                {
                    try { HandleOwn(c, code); }
                    finally { lock (_busy) _busy.Remove(c.CameraId); }
                });
            }
        }

        /// <summary>
        /// Trigger chung: chạy đồng bộ (PLC chờ Trạng thái = 2 rồi mới gửi mã tiếp).
        /// Thứ tự cuối lần chạy: ghi kết quả → xóa Trigger → ghi Trạng thái. Xóa Trigger trước Trạng thái để PLC thấy Done mà ghi ngay mã kế
        /// tiếp thì mã đó không bị PC xóa đè; chỉ xóa khi Trigger vẫn là mã vừa chạy (PLC đổi mã giữa chừng thì giữ mã mới để chạy tiếp).
        /// </summary>
        private void HandleShared(int code)
        {
            Triggers++;
            Write(_cfg.StatusRegister, Busy);
            var status = Fail;
            try
            {
                if (code == _cfg.RunAllCode)
                {
                    var cams = (AllCameras?.Invoke() ?? _cfg.Channels.Select(c => c.CameraId).ToList()).ToList();
                    Log("info", $"PLC: mã {code} → chạy tất cả ({cams.Count} camera)");
                    var results = cams.AsParallel().Select(RunOne).ToList();
                    // Gộp như ProductionChannel.Merge: Lỗi (camera hỏng → dừng máy) > NG (loại hàng) > OK
                    var cycle = results.Count == 0 || results.Contains(ResultError) ? ResultError : results.All(r => r == ResultOk) ? ResultOk : ResultNg;
                    Write(_cfg.CycleResultRegister, cycle);
                    Write(_cfg.LastResultRegister, cycle);
                    status = cycle == ResultError ? Fail : Done;
                }
                else
                {
                    var ch = _cfg.Channels.FirstOrDefault(c => c.TriggerCode == code);
                    if (ch == null) Log("warn", $"PLC: mã trigger {code} không khớp camera nào");
                    else
                    {
                        var r = RunOne(ch.CameraId);
                        Write(_cfg.LastResultRegister, r);
                        status = r == ResultError ? Fail : Done;
                    }
                }
            }
            finally
            {
                if (_cfg.PcClearTrigger) { ClearTrigger(_cfg.TriggerRegister, code); _lastShared = 0; }
                Write(_cfg.StatusRegister, status);
            }
        }

        /// <summary>Xóa Trigger về 0 chỉ khi PLC chưa ghi mã khác trong lúc PC đang chạy (đọc + ghi trong cùng một khóa I/O).</summary>
        private void ClearTrigger(int register, int handled)
        {
            if (register < 0) return;
            lock (_io)
            {
                if (_port == null || !_port.IsOpen) return;
                if (_port.Read(register) == (ushort)handled) _port.Write(register, 0);
            }
        }

        private void HandleOwn(PlcChannelSettings ch, int code)
        {
            Triggers++;
            Write(ch.StatusRegister, Busy);
            int r;
            try { r = RunOne(ch.CameraId); }
            finally
            {
                if (_cfg.PcClearTrigger) { ClearTrigger(ch.TriggerRegister, code); _lastOwn[ch.CameraId] = 0; }
            }
            Write(ch.StatusRegister, r == ResultError ? Fail : Done);
        }

        /// <summary>Chạy camera, ghi Kết quả và Mã lỗi riêng của camera; trả 1/2/3.</summary>
        private int RunOne(string cameraId)
        {
            var ch = _cfg.Channel(cameraId);
            ChannelResult res = null;
            try { res = RunChannel?.Invoke(cameraId); }
            catch (Exception ex) { Log("err", $"PLC: {cameraId} lỗi {ex.Message}"); }
            var code = res == null ? ResultError : res.Verdict == FlowVerdict.Ok ? ResultOk : res.Verdict == FlowVerdict.Ng ? ResultNg : ResultError;
            try
            {
                Write(ch.ResultRegister, code);
                Write(ch.DefectRegister, DefectCode(res));
            }
            catch (Exception ex) { Log("err", $"PLC: ghi kết quả {cameraId}: {ex.Message}"); }
            return code;
        }

        /// <summary>Thứ tự "Loại lỗi" trong node Kết quả NG đã chạy (1 = Xước, 2 = Móp…); 0 khi OK / không xác định.</summary>
        public static int DefectCode(ChannelResult r)
        {
            if (r?.Run == null || r.Verdict != FlowVerdict.Ng) return 0;
            var reg = r.Run.Document;
            foreach (var id in r.Run.Order)
            {
                var n = reg.Find(id);
                if (n?.Type != "result" || !r.Run.Results.TryGetValue(id, out var nr) || nr.Status == NodeStatus.Skipped || nr.Status == NodeStatus.Pending) continue;
                if (!Flow.Nodes.ResultNode.IsNg(n)) continue;
                n.Params.TryGetValue("defect", out var defect);
                var idx = Array.IndexOf(DefectNames, defect ?? "");
                return idx < 0 ? 0 : idx;
            }
            return 0;
        }

        /// <summary>Danh sách "Loại lỗi" của node Kết quả (vị trí 0 = "—"); mã PLC = vị trí trong danh sách.</summary>
        public static readonly string[] DefectNames =
            new Flow.Nodes.ResultNode().Params.First(p => p.Id == "defect").Options.ToArray();

        public void Dispose() => Stop();
    }
}
