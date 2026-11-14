using System;
using System.Collections.Generic;
using VisionApp.Devices;
using VisionApp.Flow.Runtime;

namespace VisionApp.UI.Services
{
    /// <summary>Nơi chạy sản xuất nhận trigger PLC: màn Run cũ (RunViewModel) hoặc màn VisionMaster (Demo/Bridge/VmProduction).</summary>
    public interface IPlcHost
    {
        void Log(string level, string text);
        /// <summary>Trigger camera từ PLC (gọi trên luồng nền): chạy đồng bộ và trả kết quả để ghi về PLC.</summary>
        ChannelResult TriggerFromPlc(string cameraId);
        /// <summary>Camera cho mã "chạy tất cả".</summary>
        IReadOnlyList<string> AllCameras();
        /// <summary>Trạng thái kết nối đổi (gọi được từ luồng nền).</summary>
        void RefreshDevices();
    }

    /// <summary>
    /// Nối PLC với nơi chạy sản xuất khi ở chế độ AUTO: đọc trigger theo camera, chạy kênh tương ứng, ghi kết quả về PLC.
    /// </summary>
    public interface IPlcRunner
    {
        bool IsEnabled { get; }
        bool IsRunning { get; }
        bool IsConnected { get; }
        string StatusText { get; }
        long Triggers { get; }
        void Start(IPlcHost host);
        void Stop();
        /// <summary>Ghi một thanh ghi (node "Ghi PLC" khi chạy sản xuất). Ném lỗi nếu chưa kết nối.</summary>
        void Write(int address, int value);
    }

    /// <summary>PLC Modbus TCP (handshake theo SmartInspection, xem VisionApp.Devices.PlcService).</summary>
    public sealed class ModbusPlcRunner : IPlcRunner, IDisposable
    {
        private readonly PlcService _service;
        private IPlcHost _host;

        public ModbusPlcRunner(PlcSettings settings)
        {
            _service = new PlcService(settings);
            _service.StatusChanged += () => _host?.RefreshDevices();
        }

        public bool IsEnabled => _service.Settings.Enabled;
        public bool IsRunning => _service.IsRunning;
        public bool IsConnected => _service.IsConnected;
        public string StatusText => _service.StatusText;
        public long Triggers => _service.Triggers;

        public void Start(IPlcHost host)
        {
            _host = host;
            _service.Log = (level, text) => host.Log(level, text);
            _service.RunChannel = host.TriggerFromPlc;
            _service.AllCameras = host.AllCameras;
            _service.Start();
        }

        public void Stop() => _service.Stop();
        public void Write(int address, int value) => _service.WriteRegister(address, value);
        public void Dispose() => _service.Dispose();
    }
}
