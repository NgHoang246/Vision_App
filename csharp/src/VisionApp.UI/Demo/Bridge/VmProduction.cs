using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Runtime;
using VisionApp.Flow.Versioning;
using VisionApp.Flow.Vm;
using VisionApp.UI.Services;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>
    /// Sản xuất trên màn VisionMaster: kênh theo camera dựng từ bản đang chạy (vN) của các luồng trong recipe
    /// (<see cref="ProductionPlan"/>). PLC trigger CAMn → chụp một ảnh qua camera dùng chung → chạy mọi luồng dùng CAMn →
    /// kết luận gộp ghi về thanh ghi của CAMn (PlcService). Có thể trigger tay (nút Vận hành) để thử khi chưa có PLC.
    /// </summary>
    public sealed class VmProduction : IPlcHost
    {
        private readonly FlowVersionStore _store;
        private readonly FlowEngine _engine;
        private readonly Func<string, FrameInput> _grab;

        public VmProduction(FlowVersionStore store, FlowEngine engine, Func<string, FrameInput> grab)
        {
            _store = store; _engine = engine; _grab = grab;
        }

        public string Recipe { get; private set; }
        public List<ProductionChannel> Channels { get; private set; } = new List<ProductionChannel>();
        /// <summary>Luồng không chạy trong sản xuất và lý do (chưa kích hoạt, đang tắt, không chọn camera).</summary>
        public List<string> Notes { get; } = new List<string>();
        public bool IsRunning { get; private set; }

        /// <summary>Kết quả mỗi lần trigger (gọi trên luồng đã chạy).</summary>
        public event Action<ChannelResult> Completed;
        /// <summary>Dòng nhật ký (mức info / warn / err, nội dung), gọi trên luồng bất kỳ.</summary>
        public event Action<string, string> LogLine;
        public event Action DevicesChanged;

        /// <summary>Đọc lại bản đang chạy của mọi luồng (khi bắt đầu AUTO / sau khi kích hoạt bản mới "áp dụng ngay").</summary>
        public void Load(string recipe)
        {
            Recipe = recipe;
            Notes.Clear();
            var old = Channels.ToDictionary(c => c.CameraId, c => c.Counters, StringComparer.OrdinalIgnoreCase);
            var chs = ProductionPlan.Build(_store, recipe, Notes);
            foreach (var c in chs) if (old.TryGetValue(c.CameraId, out var cnt)) c.Counters = cnt;
            Channels = chs;
        }

        public ProductionChannel Channel(string cameraId) =>
            Channels.FirstOrDefault(c => string.Equals(c.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));

        /// <summary>Bắt đầu lắng nghe PLC; node "Ghi PLC" được phép ghi. Ném lỗi khi PLC chưa bật.</summary>
        public void Start()
        {
            var plc = AppServices.Plc;
            if (plc == null || !plc.IsEnabled) throw new InvalidOperationException("PLC chưa bật (Giao tiếp › PLC)");
            if (plc.IsRunning) throw new InvalidOperationException("PLC đang được màn Sản xuất (bản trước) dùng");
            plc.Start(this);
            PlcHooks.Write = (a, v) => AppServices.Plc?.Write(a, v);
            IsRunning = true;
        }

        public void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;
            PlcHooks.Write = null;
            AppServices.Plc?.Stop();
        }

        /// <summary>Chạy kênh của camera (trigger PLC hoặc trigger tay). null: camera không có luồng nào.</summary>
        public ChannelResult RunCamera(string cameraId, string source)
        {
            var ch = Channel(cameraId);
            if (ch == null) { Log("warn", $"{cameraId}: không có luồng nào đã kích hoạt dùng camera này"); return null; }
            var r = ch.Run(_engine, _grab, null, source);
            try { Completed?.Invoke(r); } catch { /* lỗi hiển thị không làm hỏng kênh */ }
            return r;
        }

        public Task<ChannelResult> RunCameraAsync(string cameraId) => Task.Run(() => RunCamera(cameraId, "manual"));

        // ---------------- IPlcHost ----------------

        public void Log(string level, string text) => LogLine?.Invoke(level, text);
        public ChannelResult TriggerFromPlc(string cameraId) => RunCamera(cameraId, "plc");
        public IReadOnlyList<string> AllCameras() => Channels.Select(c => c.CameraId).ToList();
        public void RefreshDevices() => DevicesChanged?.Invoke();
    }
}
