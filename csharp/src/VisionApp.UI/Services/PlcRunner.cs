using System;
using System.Linq;
using VisionApp.Devices;

namespace VisionApp.UI.Services
{
    /// <summary>
    /// Nối PLC với màn Run khi ở chế độ AUTO: đọc trigger theo camera, chạy kênh tương ứng, ghi kết quả về PLC.
    /// </summary>
    public interface IPlcRunner
    {
        bool IsEnabled { get; }
        bool IsConnected { get; }
        string StatusText { get; }
        void Start(ViewModels.RunViewModel run);
        void Stop();
    }

    /// <summary>PLC Modbus TCP (handshake theo SmartInspection, xem VisionApp.Devices.PlcService).</summary>
    public sealed class ModbusPlcRunner : IPlcRunner, IDisposable
    {
        private readonly PlcService _service;
        private ViewModels.RunViewModel _run;

        public ModbusPlcRunner(PlcSettings settings)
        {
            _service = new PlcService(settings);
            _service.StatusChanged += () => _run?.RefreshDevices();
        }

        public bool IsEnabled => _service.Settings.Enabled;
        public bool IsConnected => _service.IsConnected;
        public string StatusText => _service.StatusText;

        public void Start(ViewModels.RunViewModel run)
        {
            _run = run;
            _service.Log = (level, text) => run.Log(level, text);
            _service.RunChannel = id => run.TriggerFromPlc(id);
            _service.AllCameras = () => run.Tiles.Where(t => t.HasFlow && t.Channel.Enabled).Select(t => t.CameraId).ToList();
            _service.Start();
        }

        public void Stop() => _service.Stop();
        public void Dispose() => _service.Dispose();
    }
}
