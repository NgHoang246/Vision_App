using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace VisionApp.Devices
{
    /// <summary>Cấu hình thiết bị của trạm (Cài đặt › Camera / PLC). Lưu %LOCALAPPDATA%\VisionApp\devices.json.</summary>
    public sealed class DeviceSettings
    {
        public List<CameraSettings> Cameras { get; set; } = new List<CameraSettings>();
        public PlcSettings Plc { get; set; } = new PlcSettings();
        /// <summary>Bộ điều khiển đèn qua cổng COM (Quản lý bộ điều khiển).</summary>
        public List<LightSettings> Lights { get; set; } = new List<LightSettings>();
        /// <summary>Thiết bị chuỗi (TCP / UDP / Serial), sự kiện, heartbeat, phản hồi, trigger (Quản lý giao tiếp, Trigger toàn cục).</summary>
        public CommSettings Comm { get; set; } = new CommSettings();

        public CameraSettings Camera(string cameraId)
        {
            var c = Cameras.FirstOrDefault(x => string.Equals(x.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            if (c == null) { c = new CameraSettings { CameraId = cameraId }; Cameras.Add(c); }
            return c;
        }

        public static DeviceSettings Load(string path) => Load(path, out _);

        /// <summary>
        /// Đọc cấu hình. File hỏng: không chặn app khởi động (dùng mặc định) nhưng giữ bản sao "&lt;file&gt;.bad-&lt;thời gian&gt;"
        /// để lần Lưu sau không làm mất cấu hình cũ, và trả <paramref name="error"/> để báo người dùng.
        /// </summary>
        public static DeviceSettings Load(string path, out string error)
        {
            error = null;
            if (!File.Exists(path)) return new DeviceSettings();
            try
            {
                return JsonConvert.DeserializeObject<DeviceSettings>(File.ReadAllText(path)) ?? new DeviceSettings();
            }
            catch (Exception ex)
            {
                var bak = path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                try { File.Copy(path, bak, true); } catch { bak = null; }
                error = $"{Path.GetFileName(path)} bị lỗi ({ex.Message}) — đang dùng cấu hình thiết bị mặc định (PLC tắt)" +
                        (bak != null ? $"; bản gốc giữ ở {Path.GetFileName(bak)}" : "");
                return new DeviceSettings();
            }
        }

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonConvert.SerializeObject(this, Formatting.Indented));
            if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        }

        public DeviceSettings Clone() => JsonConvert.DeserializeObject<DeviceSettings>(JsonConvert.SerializeObject(this));
    }

    public static class CameraKinds
    {
        public const string Simulated = "sim";
        public const string Folder = "folder";
        public const string Mvs = "mvs";
    }

    /// <summary>Thông số một camera (giống CameraConfig của SmartInspection).</summary>
    public sealed class CameraSettings
    {
        public string CameraId { get; set; } = "CAM1";
        /// <summary>sim = ảnh mô phỏng · folder = lần lượt ảnh trong thư mục · mvs = camera Hikrobot MVS.</summary>
        public string Kind { get; set; } = CameraKinds.Simulated;
        public string Serial { get; set; } = "";
        public double ExposureUs { get; set; } = 5000;
        public double Gain { get; set; } = 0;
        public int GrabTimeoutMs { get; set; } = 3000;
        /// <summary>Số lần trigger lại khi hết thời gian chờ ảnh (SmartInspection hay bị "hết thời gian chờ ảnh").</summary>
        public int GrabRetries { get; set; } = 1;
        public bool ForceMono8 { get; set; }
        /// <summary>Line output bật đèn, cách nhau dấu phẩy (vd "1,2"). Trống = không dùng.</summary>
        public string LightLines { get; set; } = "";
        public int LightDelayMs { get; set; } = 0;
        public string Folder { get; set; } = "";

        public int[] GetLightLines() =>
            (LightLines ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s.Trim(), out var v) ? v : -1).Where(v => v >= 0).Distinct().ToArray();
    }

    /// <summary>
    /// PLC Modbus TCP — handshake như SmartInspection, mở rộng cho "mỗi camera một trigger":
    /// PLC ghi mã vào thanh ghi Trigger (chung, mã 1..4 = camera, 99 = tất cả) hoặc thanh ghi Trigger riêng của camera
    /// → PC ghi Trạng thái = 1 (bận) → chụp + chạy flow → ghi kết quả (1 OK / 2 NG / 3 lỗi) + mã lỗi
    /// → Trạng thái = 2 (xong) → PC xóa Trigger (nếu bật).
    /// </summary>
    public sealed class PlcSettings
    {
        public bool Enabled { get; set; }
        public string Ip { get; set; } = "192.168.1.10";
        public int Port { get; set; } = 502;
        public int UnitId { get; set; } = 1;
        public int PollMs { get; set; } = 20;
        public int TimeoutMs { get; set; } = 1500;

        /// <summary>Thanh ghi Trigger chung (-1 = không dùng, chỉ dùng trigger riêng từng camera).</summary>
        public int TriggerRegister { get; set; } = 100;
        public int RunAllCode { get; set; } = 99;
        /// <summary>Trạng thái chung: 1 bận · 2 xong · 3 lỗi (mã trigger không khớp / lỗi chạy).</summary>
        public int StatusRegister { get; set; } = 101;
        /// <summary>Kết quả cả chu kỳ khi PLC gửi mã "chạy tất cả": 1 OK / 2 NG.</summary>
        public int CycleResultRegister { get; set; } = 102;
        /// <summary>Kết quả lần trigger gần nhất trên thanh ghi chung.</summary>
        public int LastResultRegister { get; set; } = 103;
        public bool PcClearTrigger { get; set; } = true;
        /// <summary>PC tăng giá trị mỗi giây để PLC biết PC còn sống (-1 = không dùng).</summary>
        public int HeartbeatRegister { get; set; } = -1;

        public List<PlcChannelSettings> Channels { get; set; } = new List<PlcChannelSettings>();

        public PlcChannelSettings Channel(string cameraId)
        {
            var c = Channels.FirstOrDefault(x => string.Equals(x.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            if (c == null)
            {
                var n = Channels.Count + 1;
                c = new PlcChannelSettings { CameraId = cameraId, TriggerCode = n, ResultRegister = 110 + (n - 1) * 2, DefectRegister = 111 + (n - 1) * 2 };
                Channels.Add(c);
            }
            return c;
        }

        public string Validate()
        {
            if (string.IsNullOrWhiteSpace(Ip)) return "Chưa nhập IP PLC";
            if (Port <= 0 || Port > 65535) return "Port không hợp lệ";
            var used = new Dictionary<int, string>();
            string Use(int reg, string what)
            {
                if (reg < 0) return null;
                if (used.TryGetValue(reg, out var other)) return $"Thanh ghi D{reg} bị dùng cho cả \"{other}\" và \"{what}\"";
                used[reg] = what; return null;
            }
            var errs = new List<string>
            {
                Use(TriggerRegister, "Trigger chung"), Use(StatusRegister, "Trạng thái"), Use(CycleResultRegister, "Kết quả chu kỳ"),
                Use(LastResultRegister, "Kết quả lần chạy"), Use(HeartbeatRegister, "Heartbeat"),
            };
            foreach (var c in Channels)
            {
                errs.Add(Use(c.TriggerRegister, c.CameraId + " trigger")); errs.Add(Use(c.StatusRegister, c.CameraId + " trạng thái"));
                errs.Add(Use(c.ResultRegister, c.CameraId + " kết quả")); errs.Add(Use(c.DefectRegister, c.CameraId + " mã lỗi"));
            }
            var codes = Channels.Where(c => c.TriggerCode > 0).GroupBy(c => c.TriggerCode).FirstOrDefault(g => g.Count() > 1);
            if (codes != null) errs.Add($"Mã trigger {codes.Key} trùng giữa {string.Join(", ", codes.Select(c => c.CameraId))}");
            if (Channels.Any(c => c.TriggerCode == RunAllCode)) errs.Add($"Mã trigger trùng mã chạy tất cả ({RunAllCode})");
            return errs.FirstOrDefault(e => e != null);
        }
    }

    /// <summary>Bộ điều khiển đèn (VisionMaster: Controller Management) — tham số cổng COM và độ sáng từng kênh.</summary>
    public sealed class LightSettings
    {
        public string Name { get; set; } = "Đèn 1";
        public bool Enabled { get; set; } = true;
        public string Port { get; set; } = "COM5";
        public int Baud { get; set; } = 9600;
        public int DataBits { get; set; } = 8;
        /// <summary>None / Odd / Even.</summary>
        public string Parity { get; set; } = "None";
        /// <summary>One / Two.</summary>
        public string StopBits { get; set; } = "One";
        /// <summary>Mẫu lệnh một kênh: {ch} số kênh, {ch:A} kênh dạng chữ, {v:0000} độ sáng (như module Nguồn sáng).</summary>
        public string Command { get; set; } = "S{ch:A}{v:0000}#";
        // Không khởi tạo sẵn kênh ở đây: Json.NET đọc vào danh sách có sẵn sẽ cộng dồn kênh mỗi lần mở
        public List<LightChannel> Channels { get; set; } = new List<LightChannel>();

        public static LightSettings New(string name) =>
            new LightSettings { Name = name, Channels = Enumerable.Range(0, 4).Select(_ => new LightChannel()).ToList() };

        /// <summary>Lệnh gửi cho các kênh đang bật (kênh tắt gửi độ sáng 0).</summary>
        public IEnumerable<(int Channel, int Value)> Levels() =>
            Channels.Select((c, i) => (i + 1, c.On ? Math.Max(0, Math.Min(255, c.Value)) : 0));
    }

    public sealed class LightChannel
    {
        public bool On { get; set; } = true;
        /// <summary>Độ sáng 0–255 (0 = tắt).</summary>
        public int Value { get; set; } = 128;
    }

    public sealed class PlcChannelSettings
    {
        public string CameraId { get; set; }
        /// <summary>Mã PLC ghi vào Trigger chung để chạy camera này (0 = không dùng).</summary>
        public int TriggerCode { get; set; }
        /// <summary>Thanh ghi Trigger riêng: PLC ghi giá trị khác 0 để chụp (-1 = không dùng).</summary>
        public int TriggerRegister { get; set; } = -1;
        /// <summary>Trạng thái riêng khi dùng trigger riêng (1 bận / 2 xong / 3 lỗi). -1 = không dùng.</summary>
        public int StatusRegister { get; set; } = -1;
        /// <summary>Kết quả camera: 1 OK / 2 NG / 3 lỗi. -1 = không ghi.</summary>
        public int ResultRegister { get; set; } = -1;
        /// <summary>Mã lỗi: thứ tự "Loại lỗi" của node Kết quả NG đã chạy (0 = OK). -1 = không ghi.</summary>
        public int DefectRegister { get; set; } = -1;
    }
}
