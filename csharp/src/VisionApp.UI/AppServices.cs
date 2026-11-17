using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.UI
{
    /// <summary>Dịch vụ phụ thuộc VisionPro. Không có VisionPro thì các hàm để null và app chạy với node giả lập.</summary>
    public static class AppServices
    {
        public static bool HasVisionPro { get; private set; }

        /// <summary>Thư mục dữ liệu của app: VISIONAPP_APPDATA, mặc định %LOCALAPPDATA%\VisionApp (flow, bộ đếm, cấu hình thiết bị, log).</summary>
        // Chương trình đã xuất (Công cụ › Xuất chương trình): tệp visionapp.portable cạnh exe chỉ thư mục dữ liệu riêng.
        public static string DataDir { get; } = Environment.GetEnvironmentVariable("VISIONAPP_APPDATA") is string d && d.Trim().Length > 0
            ? d.Trim()
            : Flow.Vm.ProgramExport.PortableDataDir(AppDomain.CurrentDomain.BaseDirectory)
              ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VisionApp");

        public static string DataPath(params string[] parts) => Path.Combine(new[] { DataDir }.Concat(parts).ToArray());
        /// <summary>Mở editor VisionPro gốc cho node; trả false nếu node không có editor.</summary>
        public static Func<FlowDocument, FlowNode, FrameInput, IDictionary<string, object>, bool> OpenToolEditor { get; private set; }
        /// <summary>Panel cài đặt tool trong app (null khi không có engine thật → panel tham số giả lập như cũ).</summary>
        public static Flow.Settings.ToolSettingsProvider ToolSettings { get; private set; }
        /// <summary>Tạo nguồn ảnh từ thư mục ảnh thật.</summary>
        public static Func<string, IFrameSource> OpenFolder { get; private set; }
        /// <summary>Đọc 1 file ảnh thành FrameInput (cần VisionPro).</summary>
        public static Func<string, FrameInput> LoadImageFile { get; private set; }
        /// <summary>PLC cho chế độ AUTO (null = chưa bật trong Cài đặt › PLC, AUTO dùng trigger giả lập).</summary>
        public static Services.IPlcRunner Plc { get { _ = Devices; return _plc; } }
        private static Services.IPlcRunner _plc;

        /// <summary>Cấu hình camera + PLC của trạm (%LOCALAPPDATA%\VisionApp\devices.json, hoặc VISIONAPP_DEVICES).</summary>
        public static string DevicesFile { get; } = Environment.GetEnvironmentVariable("VISIONAPP_DEVICES") ??
            DataPath("devices.json");

        private static VisionApp.Devices.DeviceSettings _devices;
        public static VisionApp.Devices.DeviceSettings Devices => _devices ?? (_devices = LoadDevices());

        /// <summary>Lỗi đọc devices.json lúc mở app (null: đọc được) — màn chính báo cho người dùng.</summary>
        public static string DevicesLoadError { get; private set; }

        private static VisionApp.Devices.DeviceSettings LoadDevices()
        {
            var d = VisionApp.Devices.DeviceSettings.Load(DevicesFile, out var err);
            DevicesLoadError = err;
            // Trạm luôn có CAM1…4: bảng kênh PLC thiếu camera nào thì thêm mặc định (mã trigger 1..4, kết quả D110, D112…)
            foreach (var id in new[] { "CAM1", "CAM2", "CAM3", "CAM4" }) d.Plc.Channel(id);
            ApplyPlc(d);
            return d;
        }

        /// <summary>Lưu cấu hình mới, tạo lại PLC, đóng camera cũ (lần chụp sau tạo theo cấu hình mới).</summary>
        public static void SaveDevices(VisionApp.Devices.DeviceSettings d)
        {
            d.Save(DevicesFile);
            _devices = d;
            ApplyPlc(d);
            _cameras?.Reset();
        }

        private static void ApplyPlc(VisionApp.Devices.DeviceSettings d)
        {
            (_plc as IDisposable)?.Dispose();
            _plc = d.Plc.Enabled ? new Services.ModbusPlcRunner(d.Plc) : null;
        }

        /// <summary>Ghi log thiết bị lên nhật ký của màn chính (gán từ DemoApp).</summary>
        public static Action<string, string> DeviceLog { get; set; } = (_, __) => { };

        /// <summary>Camera cho một kênh theo Cài đặt › Camera: giả lập / thư mục ảnh / MVS.</summary>
        public static Func<string, Flow.Runtime.ICamera> CameraFactory { get; set; } = DefaultCamera;

        private static Services.CameraPool _cameras;
        /// <summary>Camera dùng chung theo mã: mọi nơi lấy camera qua đây để camera MVS chỉ mở một lần.</summary>
        public static Services.CameraPool Cameras => _cameras ?? (_cameras = new Services.CameraPool(id => CameraFactory(id), id => Devices.Camera(id).Kind));

        /// <summary>Camera của kênh (dùng chung — xem <see cref="Services.SharedCamera"/>).</summary>
        public static Flow.Runtime.ICamera CreateCamera(string cameraId) => Cameras.Get(cameraId);

        private static Flow.Runtime.ICamera DefaultCamera(string id)
        {
            var cfg = Devices.Camera(id);
            Flow.Runtime.ICamera Sim() => new Flow.Runtime.SimulatedCamera(id, new SimulatedFrameSource(), 1 + Math.Abs(id.GetHashCode() % 40));
            switch (cfg.Kind)
            {
                case VisionApp.Devices.CameraKinds.Mvs:
                    var mvs = VisionApp.Devices.DeviceFactory.CreateMvs(cfg, (l, t) => DeviceLog(l, t));
                    if (mvs != null) return mvs;
                    DeviceLog("err", $"{id}: bản build không có camera MVS (cần VisionPro) → dùng ảnh giả lập");
                    return Sim();
                case VisionApp.Devices.CameraKinds.Folder:
                    if (OpenFolder != null && Directory.Exists(cfg.Folder))
                        try { return new Flow.Runtime.SimulatedCamera(id, OpenFolder(cfg.Folder)); }
                        catch (Exception ex) { DeviceLog("err", $"{id}: thư mục ảnh lỗi: {ex.Message}"); }
                    else DeviceLog("err", $"{id}: thư mục ảnh không dùng được ({cfg.Folder}) → dùng ảnh giả lập");
                    return Sim();
                default:
                    return Sim();
            }
        }

        /// <summary>Địa chỉ backend (VISIONAPP_SERVER, mặc định http://127.0.0.1:8000) và khóa API (VISIONAPP_API_KEY).</summary>
        public static string ServerUrl { get; } = Environment.GetEnvironmentVariable("VISIONAPP_SERVER") ?? "http://127.0.0.1:8000";

        private static Publishing.InspectionPublisher _publisher;
        public static Publishing.InspectionPublisher Publisher =>
            _publisher ?? (_publisher = new Publishing.InspectionPublisher(ServerUrl, Environment.GetEnvironmentVariable("VISIONAPP_API_KEY")));

        public static Publishing.StationInfo Station { get; } = new Publishing.StationInfo
        {
            LineId = Environment.GetEnvironmentVariable("VISIONAPP_LINE") ?? "LINE1",
            StationId = Environment.GetEnvironmentVariable("VISIONAPP_STATION") ?? "ST2",
            ProductCode = "ABC-01",
            RecipeVersion = "v4",
            FlowVersion = "v4-nhap",
        };

        public static Publishing.IIdGenerator Ids { get; } = new Publishing.DefaultIdGenerator();

        private static Publishing.BackendClient _backend;
        /// <summary>Client API dùng chung (giữ token phiên đăng nhập).</summary>
        public static Publishing.BackendClient Backend =>
            _backend ?? (_backend = new Publishing.BackendClient(ServerUrl, Environment.GetEnvironmentVariable("VISIONAPP_API_KEY")));

        private static Services.SessionService _session;
        public static Services.SessionService Session =>
            _session ?? (_session = new Services.SessionService(Backend, TimeSpan.FromMinutes(
                int.TryParse(Environment.GetEnvironmentVariable("VISIONAPP_AUTO_LOGOUT_MIN"), out var m) ? m : 15)));

        private static Services.IRfidReader _rfid;
        /// <summary>Đầu đọc RFID: VISIONAPP_RFID_PORT (vd COM5), VISIONAPP_RFID_BAUD (mặc định 9600).</summary>
        public static Services.IRfidReader Rfid
        {
            get
            {
                if (_rfid != null) return _rfid;
                var port = Environment.GetEnvironmentVariable("VISIONAPP_RFID_PORT");
                var baud = int.TryParse(Environment.GetEnvironmentVariable("VISIONAPP_RFID_BAUD"), out var b) ? b : 9600;
                _rfid = string.IsNullOrWhiteSpace(port)
                    ? (Services.IRfidReader)new Services.NoRfidReader()
                    : new Services.SerialRfidReader(port.Trim(), baud, System.Windows.Application.Current.Dispatcher);
                _rfid.Start();
                return _rfid;
            }
        }

        public static NodeRegistry CreateRegistry()
        {
            var registry = NodeRegistry.CreateSimulated();
#if HAS_VISIONPRO
            var toolFolder = DataPath("Tools");
            try
            {
                var store = Flow.VisionPro.VisionProSetup.Register(registry, toolFolder);
                OpenToolEditor = store.OpenEditor;
                ToolSettings = store.Settings;
                OpenFolder = path => new Flow.VisionPro.FolderFrameSource(path);
                LoadImageFile = Flow.VisionPro.FolderFrameSource.LoadFile;
                HasVisionPro = true;
            }
            catch (Exception ex)
            {
                // Thiếu runtime/giấy phép VisionPro → dùng node giả lập, báo cho người dùng
                System.Windows.MessageBox.Show("Không khởi tạo được VisionPro, app chạy với node giả lập.\n\n" + ex.Message,
                    "VisionPro", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                registry = NodeRegistry.CreateSimulated();
            }
#endif
            // Nhóm Học sâu chạy bằng OpenCV DNN (không cần VisionPro)
            try { Flow.OpenCv.OpenCvSetup.Register(registry); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("OpenCV: " + ex.Message); }
            return registry;
        }
    }
}
