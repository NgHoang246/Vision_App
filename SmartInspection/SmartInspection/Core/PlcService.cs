using Modbus.Device;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading;

namespace SmartInspection
{
    // =========================================================================
    // Giao tiếp PLC qua Modbus TCP (NModbus4) - handshake cài trên phần mềm:
    //   PLC ghi mã vào Trigger -> PC ghi Status=1 (Busy) -> chụp + xử lý
    //   -> PC ghi kết quả từng điểm / kết quả lần chạy -> Status=2 (Xong) -> xóa Trigger
    // =========================================================================
    public class PlcService : IDisposable
    {
        private readonly object ioLock = new object();
        private readonly InspectionEngine engine;
        private readonly PlcConfig cfg;
        private Thread thread;
        private volatile bool running;
        private TcpClient client;
        private IModbusMaster master;
        private int lastHandledCode;
        private int heartbeat;
        private DateTime lastHeartbeat = DateTime.MinValue;

        public bool Connected { get; private set; }
        public string LastError { get; private set; } = "";
        public event Action StatusChanged;

        public PlcService(InspectionEngine engine, PlcConfig config)
        {
            this.engine = engine;
            cfg = config;
            engine.PointCompleted += OnPointCompleted;
            engine.CycleCompleted += OnCycleCompleted;
        }

        public bool IsRunning => running;

        public void Start()
        {
            if (!cfg.Enabled || running) return;
            running = true;
            lastHandledCode = 0;
            thread = new Thread(Loop) { IsBackground = true, Name = "PLC" };
            thread.Start();
            AppLog.Info(L.F("PLC: bắt đầu lắng nghe {0}:{1} D{2}", "PLC: listening on {0}:{1} D{2}", cfg.Ip, cfg.Port, cfg.TriggerRegister));
        }

        public void Stop()
        {
            running = false;
            if (thread != null && thread.IsAlive) thread.Join(1000);
            thread = null;
            Disconnect();
        }

        public bool TestConnection(out string message)
        {
            bool ok = Connect();
            message = ok ? L.F("Kết nối {0}:{1} thành công", "Connected to {0}:{1}", cfg.Ip, cfg.Port) : LastError;
            if (!running) Disconnect();
            return ok;
        }

        private bool Connect()
        {
            lock (ioLock)
            {
                if (master != null && client != null && client.Connected) return true;
                Disconnect();
                try
                {
                    client = new TcpClient();
                    IAsyncResult ar = client.BeginConnect(cfg.Ip, cfg.Port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(2000) || !client.Connected)
                        throw new TimeoutException(L.F("Không kết nối được {0}:{1}", "Cannot connect to {0}:{1}", cfg.Ip, cfg.Port));
                    client.EndConnect(ar);
                    master = ModbusIpMaster.CreateIp(client);
                    master.Transport.ReadTimeout = 1500;
                    master.Transport.WriteTimeout = 1500;
                    master.Transport.Retries = 1;
                    SetConnected(true, "");
                    return true;
                }
                catch (Exception ex)
                {
                    Disconnect();
                    SetConnected(false, ex.Message);
                    return false;
                }
            }
        }

        private void Disconnect()
        {
            lock (ioLock)
            {
                try { if (master != null) master.Dispose(); } catch { }
                try { if (client != null) client.Close(); } catch { }
                master = null;
                client = null;
                if (Connected) SetConnected(false, LastError);
            }
        }

        private void SetConnected(bool c, string err)
        {
            bool changed = Connected != c || LastError != err;
            Connected = c;
            LastError = err;
            if (changed)
            {
                if (!c && !string.IsNullOrEmpty(err)) AppLog.Error("PLC: " + err);
                var h = StatusChanged;
                if (h != null) h();
            }
        }

        public ushort ReadRegister(int address)
        {
            lock (ioLock)
            {
                if (master == null) throw new InvalidOperationException(L.T("PLC chưa kết nối", "PLC not connected"));
                return master.ReadHoldingRegisters((byte)cfg.UnitId, (ushort)address, 1)[0];
            }
        }

        public void WriteRegister(int address, int value)
        {
            if (address < 0) return;
            lock (ioLock)
            {
                if (master == null) return;
                master.WriteSingleRegister((byte)cfg.UnitId, (ushort)address, (ushort)value);
            }
        }

        public void WriteRegisters(int address, ushort[] values)
        {
            if (address < 0 || values.Length == 0) return;
            lock (ioLock)
            {
                if (master == null) return;
                master.WriteMultipleRegisters((byte)cfg.UnitId, (ushort)address, values);
            }
        }

        private void Loop()
        {
            while (running)
            {
                try
                {
                    if (!Connect())
                    {
                        Thread.Sleep(2000);
                        continue;
                    }

                    if (cfg.HeartbeatRegister >= 0 && (DateTime.Now - lastHeartbeat).TotalMilliseconds >= 1000)
                    {
                        heartbeat = (heartbeat + 1) % 10000;
                        WriteRegister(cfg.HeartbeatRegister, heartbeat);
                        lastHeartbeat = DateTime.Now;
                    }

                    int code = ReadRegister(cfg.TriggerRegister);
                    if (code == 0)
                    {
                        lastHandledCode = 0;
                    }
                    else if (code != lastHandledCode)
                    {
                        HandleTrigger(code);
                        lastHandledCode = cfg.PcClearTrigger ? 0 : code;
                    }
                    Thread.Sleep(Math.Max(5, cfg.PollMs));
                }
                catch (Exception ex)
                {
                    SetConnected(false, ex.Message);
                    Disconnect();
                    Thread.Sleep(1000);
                }
            }
        }

        private void HandleTrigger(int code)
        {
            WriteRegister(cfg.StatusRegister, 1);
            bool ok;
            if (code == cfg.RunAllCode)
            {
                CycleResult c = engine.RunAll();
                ok = c != null && c.Ok;
            }
            else
            {
                int idx = engine.FindPointIndexByPlcCode(code);
                if (idx < 0 || !engine.Recipe.Points[idx].Enabled)
                {
                    AppLog.Error(L.F("PLC: mã trigger {0} không khớp điểm kiểm tra nào đang dùng.", "PLC: trigger code {0} matches no enabled inspection point.", code));
                    WriteRegister(cfg.StatusRegister, 3);
                    if (cfg.PcClearTrigger) WriteRegister(cfg.TriggerRegister, 0);
                    return;
                }
                ok = engine.RunPoint(idx).Ok;
            }
            WriteRegister(cfg.LastResultRegister, ok ? 1 : 2);
            WriteRegister(cfg.StatusRegister, 2);
            if (cfg.PcClearTrigger) WriteRegister(cfg.TriggerRegister, 0);
        }

        private void OnPointCompleted(PointResult r)
        {
            if (!running || !Connected) return;
            try
            {
                var p = engine.Recipe.Points[r.Index];
                WriteRegister(p.PlcResultRegister, r.Ok ? 1 : 2);
                if (p.PlcValueRegister >= 0)
                {
                    var words = new List<ushort>();
                    foreach (var v in r.Values)
                    {
                        int scaled = v.Number.HasValue ? (int)Math.Round(v.Number.Value * p.PlcValueScale) : 0;
                        words.Add((ushort)(scaled & 0xFFFF));
                        words.Add((ushort)((scaled >> 16) & 0xFFFF));
                    }
                    WriteRegisters(p.PlcValueRegister, words.ToArray());
                }
            }
            catch (Exception ex) { AppLog.Error(L.T("PLC ghi kết quả điểm: ", "PLC point result write: ") + ex.Message); }
        }

        private void OnCycleCompleted(CycleResult c)
        {
            if (!running || !Connected) return;
            try { WriteRegister(cfg.CycleResultRegister, c.Ok ? 1 : 2); }
            catch (Exception ex) { AppLog.Error(L.T("PLC ghi kết quả tổng: ", "PLC cycle result write: ") + ex.Message); }
        }

        public void Dispose()
        {
            engine.PointCompleted -= OnPointCompleted;
            engine.CycleCompleted -= OnCycleCompleted;
            Stop();
        }
    }
}
