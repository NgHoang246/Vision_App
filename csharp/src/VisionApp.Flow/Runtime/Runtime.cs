using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Versioning;

namespace VisionApp.Flow.Runtime
{
    // Chạy sản xuất (màn Run, Plan.md mục 10.3/10.5): mỗi camera là một kênh độc lập
    // = camera + flow đang kích hoạt + bộ đếm. Trigger từ PLC, từ nút trên màn hình hoặc tự động.

    /// <summary>Camera (thật: MVS Hikrobot ở VisionApp.Devices; giả lập: ảnh mô phỏng / thư mục).</summary>
    public interface ICamera : IDisposable
    {
        string Name { get; }
        bool IsConnected { get; }
        string StatusText { get; }
        bool IsLive { get; }
        bool Open();
        void Close();
        /// <summary>Chụp 1 ảnh (đồng bộ). Ném lỗi khi hết thời gian chờ / mất camera.</summary>
        FrameInput Grab();
        /// <summary>Live: gọi onFrame trên luồng camera; false nếu camera không hỗ trợ.</summary>
        bool StartLive(Action<FrameInput> onFrame);
        void StopLive();
    }

    /// <summary>Camera có line output điều khiển được (MVS): module "IO camera" bật / tắt đèn, xi lanh…</summary>
    public interface ICameraIo
    {
        void SetOutput(int line, bool on);
    }

    /// <summary>Camera giả lập: lần lượt trả ảnh từ một nguồn ảnh (ảnh mô phỏng hoặc thư mục ảnh thật).</summary>
    public sealed class SimulatedCamera : ICamera
    {
        private readonly object _lock = new object();
        private IFrameSource _source;
        private int _index;
        private Timer _liveTimer;

        public SimulatedCamera(string name, IFrameSource source, int startIndex = 1)
        {
            Name = name; _source = source; _index = startIndex - 1;
        }

        public string Name { get; }
        public bool IsConnected { get; private set; }
        public bool IsLive => _liveTimer != null;
        public string StatusText => IsConnected ? $"Giả lập · {_source.Name}" : "Chưa mở";
        public IFrameSource Source { get => _source; set { lock (_lock) { _source = value; _index = 0; } } }

        public bool Open() { IsConnected = true; return true; }
        public void Close() { StopLive(); IsConnected = false; }

        public FrameInput Grab()
        {
            if (!IsConnected) throw new InvalidOperationException($"{Name}: camera chưa mở");
            lock (_lock)
            {
                _index = _index % Math.Max(1, _source.Count) + 1;
                return _source.Get(_index);
            }
        }

        public bool StartLive(Action<FrameInput> onFrame)
        {
            StopLive();
            _liveTimer = new Timer(_ => { try { onFrame(Grab()); } catch { } }, null, 0, 200);
            return true;
        }

        public void StopLive() { _liveTimer?.Dispose(); _liveTimer = null; }
        public void Dispose() => Close();
    }

    public sealed class Counters
    {
        public long Total { get; set; }
        public long Ok { get; set; }
        public long Ng { get; set; }
        public long Error { get; set; }
        [JsonIgnore] public double Yield => Total == 0 ? 0 : Ok * 100.0 / Total;
        public void Add(FlowVerdict v) { Total++; if (v == FlowVerdict.Ok) Ok++; else if (v == FlowVerdict.Ng) Ng++; else Error++; }
    }

    public sealed class ChannelResult
    {
        public string CameraId { get; set; }
        public int FlowVersion { get; set; }
        public FlowRun Run { get; set; }
        public FrameInput Frame { get; set; }
        public FlowVerdict Verdict { get; set; }
        public double GrabMs { get; set; }
        public double TotalMs { get; set; }
        public DateTime Time { get; set; } = DateTime.Now;
        /// <summary>Lỗi trước khi chạy được flow (mất camera, chưa có flow…).</summary>
        public string Error { get; set; }
        public string Source { get; set; } = "manual"; // manual / file / auto / plc
        /// <summary>Kênh sản xuất nhiều luồng: kết quả từng luồng. Run = luồng quyết định kết luận.</summary>
        public List<FlowRunResult> Runs { get; } = new List<FlowRunResult>();
    }

    public sealed class FlowRunResult
    {
        public string FlowId { get; set; }
        public string FlowName { get; set; }
        public int Version { get; set; }
        public FlowRun Run { get; set; }
        public FlowVerdict Verdict { get; set; }
    }

    /// <summary>Một kênh kiểm tra: camera + flow đang kích hoạt + bộ đếm. Chạy tuần tự (khóa) để an toàn với tool VisionPro.</summary>
    public sealed class CameraChannel
    {
        private readonly object _runLock = new object();
        private readonly FlowEngine _engine;

        public CameraChannel(string cameraId, string name, FlowEngine engine)
        {
            CameraId = cameraId; Name = name; _engine = engine;
        }

        public string CameraId { get; }
        public string Name { get; }
        public bool Enabled { get; set; } = true;
        public ICamera Camera { get; set; }

        /// <summary>Đổi camera khi không đang chụp (chờ lần chạy hiện tại xong); trả camera cũ để đóng.</summary>
        public ICamera ReplaceCamera(ICamera camera)
        {
            lock (_runLock) { var old = Camera; Camera = camera; return old; }
        }
        public FlowDocument Flow { get; private set; }
        public FlowVersionInfo Version { get; private set; }
        /// <summary>Bản đã kích hoạt nhưng chọn "áp dụng khi đổi ca".</summary>
        public FlowVersionInfo PendingVersion { get; private set; }
        private FlowDocument _pendingFlow;
        public Counters Counters { get; set; } = new Counters();
        public bool IsBusy { get; private set; }
        public ChannelResult Last { get; private set; }

        /// <summary>Phát trên luồng đã chạy (UI phải tự chuyển về Dispatcher).</summary>
        public event Action<ChannelResult> Completed;

        public void SetFlow(FlowDocument flow, FlowVersionInfo version)
        {
            lock (_runLock) { Flow = flow; Version = version; PendingVersion = null; _pendingFlow = null; }
        }

        public void SetPending(FlowDocument flow, FlowVersionInfo version) { _pendingFlow = flow; PendingVersion = version; }

        public bool ApplyPending()
        {
            if (_pendingFlow == null) return false;
            SetFlow(_pendingFlow, PendingVersion);
            return true;
        }

        /// <summary>Chụp (nếu không đưa ảnh) và chạy flow. Không ném lỗi: lỗi trả trong ChannelResult với kết quả LỖI.</summary>
        public ChannelResult Run(FrameInput frame = null, string source = "manual")
        {
            lock (_runLock)
            {
                IsBusy = true;
                var sw = Stopwatch.StartNew();
                var res = new ChannelResult { CameraId = CameraId, FlowVersion = Version?.Version ?? 0, Source = source };
                try
                {
                    if (Flow == null) throw new InvalidOperationException("Chưa có flow đang chạy (kích hoạt flow trong Setup)");
                    if (frame == null && !Nodes.ImageFileNode.NeedsCamera(Flow))
                        frame = new FrameInput(0, null); // flow đọc ảnh bằng node "Ảnh từ file": không chụp camera
                    if (frame == null)
                    {
                        if (Camera == null) throw new InvalidOperationException("Chưa gán camera");
                        frame = Camera.Grab();
                        res.GrabMs = sw.Elapsed.TotalMilliseconds;
                    }
                    res.Frame = frame;
                    res.Run = _engine.RunToEnd(Flow, frame);
                    res.Frame = Nodes.ImageFileNode.FrameOf(Flow, res.Run.Results) ?? frame;
                    res.Verdict = res.Run.Verdict == FlowVerdict.None ? FlowVerdict.Error : res.Run.Verdict;
                }
                catch (Exception ex)
                {
                    res.Error = ex.Message;
                    res.Verdict = FlowVerdict.Error;
                }
                res.TotalMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
                Counters.Add(res.Verdict);
                Last = res;
                IsBusy = false;
                try { Completed?.Invoke(res); } catch { /* lỗi ở người nghe không làm hỏng kênh */ }
                return res;
            }
        }
    }

    /// <summary>Lưu bộ đếm theo camera (giữ qua lần mở app sau).</summary>
    public static class CounterStore
    {
        public static Dictionary<string, Counters> Load(string path)
        {
            try { return File.Exists(path) ? JsonConvert.DeserializeObject<Dictionary<string, Counters>>(File.ReadAllText(path)) ?? new Dictionary<string, Counters>() : new Dictionary<string, Counters>(); }
            catch { return new Dictionary<string, Counters>(); }
        }

        public static void Save(string path, IEnumerable<CameraChannel> channels)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                Serialization.AtomicFile.WriteAllText(path, JsonConvert.SerializeObject(channels.ToDictionary(c => c.CameraId, c => c.Counters), Formatting.Indented));
            }
            catch { }
        }
    }
}
