using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VisionApp.Devices
{
    /// <summary>
    /// Quản lý giao tiếp theo VisionMaster (Communication Management): thiết bị chuỗi (TCP / UDP / Serial), sự kiện nhận / gửi,
    /// heartbeat, phản hồi, trigger chuỗi và trigger sự kiện. PLC Modbus TCP của trạm vẫn cấu hình ở <see cref="PlcSettings"/>.
    /// </summary>
    public sealed class CommSettings
    {
        public List<CommDevice> Devices { get; set; } = new List<CommDevice>();
        public List<ReceiveEvent> Receive { get; set; } = new List<ReceiveEvent>();
        public List<SendEvent> Send { get; set; } = new List<SendEvent>();
        public List<Heartbeat> Heartbeats { get; set; } = new List<Heartbeat>();
        public CommResponse Response { get; set; } = new CommResponse();
        public List<StringTrigger> StringTriggers { get; set; } = new List<StringTrigger>();
        public List<EventTrigger> EventTriggers { get; set; } = new List<EventTrigger>();
        /// <summary>Cho phép đặt biến toàn cục bằng chuỗi "SetGlobalValue: a=1; b=2" từ thiết bị.</summary>
        public bool AllowSetGlobal { get; set; } = true;

        public CommDevice Device(string name) => Devices.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Lỗi cấu hình đầu tiên (tên trùng / trống, cổng sai…) hoặc null.</summary>
        public string Validate()
        {
            foreach (var d in Devices)
            {
                if (string.IsNullOrWhiteSpace(d.Name)) return "Thiết bị chưa có tên";
                if (Devices.Count(x => string.Equals(x.Name, d.Name, StringComparison.OrdinalIgnoreCase)) > 1) return $"Trùng tên thiết bị \"{d.Name}\"";
                if (d.Kind != CommKinds.Serial && (d.Port <= 0 || d.Port > 65535) && d.Kind != CommKinds.TcpServer) return $"{d.Name}: cổng đích không hợp lệ";
                if ((d.Kind == CommKinds.TcpServer || d.Kind == CommKinds.Udp) && (d.LocalPort <= 0 || d.LocalPort > 65535)) return $"{d.Name}: cổng cục bộ không hợp lệ";
            }
            foreach (var e in Receive)
            {
                if (string.IsNullOrWhiteSpace(e.Name)) return "Sự kiện nhận chưa có tên";
                if (Receive.Count(x => x.Name == e.Name) > 1) return $"Trùng tên sự kiện nhận \"{e.Name}\"";
            }
            foreach (var e in Send.Where(e => Send.Count(x => x.Name == e.Name) > 1)) return $"Trùng tên sự kiện gửi \"{e.Name}\"";
            return null;
        }
    }

    public static class CommKinds
    {
        public const string TcpClient = "TCP Client", TcpServer = "TCP Server", Udp = "UDP", Serial = "Serial";
        public static readonly string[] All = { TcpClient, TcpServer, Udp, Serial };
    }

    public sealed class CommDevice
    {
        public string Name { get; set; } = "TCP 1";
        public string Kind { get; set; } = CommKinds.TcpClient;
        public bool Enabled { get; set; } = true;
        /// <summary>TCP Client / UDP: IP và cổng đích.</summary>
        public string Ip { get; set; } = "127.0.0.1";
        public int Port { get; set; } = 8000;
        /// <summary>TCP Server / UDP: IP và cổng cục bộ (0.0.0.0 = mọi card mạng).</summary>
        public string LocalIp { get; set; } = "0.0.0.0";
        public int LocalPort { get; set; } = 8001;
        public string SerialPort { get; set; } = "COM1";
        public int Baud { get; set; } = 9600;
        public int DataBits { get; set; } = 8;
        public string Parity { get; set; } = "None";
        public string StopBits { get; set; } = "One";
        /// <summary>Tải dữ liệu lên: dữ liệu nhận được mới đưa vào sự kiện / trigger / module Nhận dữ liệu.</summary>
        public bool Upload { get; set; } = true;
        public bool Reconnect { get; set; } = true;
        /// <summary>Ký tự kết thúc một gói (dạng thoát \r \n \t); trống = mỗi lần đọc là một gói.</summary>
        public string Terminator { get; set; } = "\\r\\n";

        public string Endpoint =>
            Kind == CommKinds.Serial ? $"{SerialPort} {Baud}" : Kind == CommKinds.TcpServer ? $"nghe :{LocalPort}" : Kind == CommKinds.Udp ? $":{LocalPort} → {Ip}:{Port}" : $"{Ip}:{Port}";
    }

    /// <summary>Sự kiện nhận — văn bản, tách theo dấu phân cách (Text-Protocol Parse). Chỉ nhận gói có đúng độ dài nếu bật so độ dài.</summary>
    public sealed class ReceiveEvent
    {
        public string Name { get; set; } = "Nhận 1";
        /// <summary>Thiết bị; trống = mọi thiết bị.</summary>
        public string Device { get; set; } = "";
        public string Delimiter { get; set; } = ";";
        /// <summary>0 = không so độ dài.</summary>
        public int Length { get; set; }
        /// <summary>Tên các trường theo thứ tự (biến toàn cục cùng tên được cập nhật nếu có).</summary>
        public List<string> Fields { get; set; } = new List<string>();

        public bool Accepts(string device) => string.IsNullOrEmpty(Device) || string.Equals(Device, device, StringComparison.OrdinalIgnoreCase);

        /// <summary>Tách gói; null nếu sai độ dài.</summary>
        public string[] Parse(string text)
        {
            text = text ?? "";
            if (Length > 0 && text.Length != Length) return null;
            var d = CommText.Unescape(Delimiter);
            return d.Length == 0 ? new[] { text } : text.Split(new[] { d }, StringSplitOptions.None);
        }
    }

    /// <summary>Sự kiện gửi — ghép các giá trị bằng dấu phân cách rồi gửi tới thiết bị (Text-Assembly Output).</summary>
    public sealed class SendEvent
    {
        public string Name { get; set; } = "Gửi 1";
        public string Device { get; set; } = "";
        public string Delimiter { get; set; } = ";";
        /// <summary>Mỗi mục: tên biến toàn cục, hoặc chữ trong nháy kép là hằng ("OK").</summary>
        public List<string> Items { get; set; } = new List<string>();
        public string Suffix { get; set; } = "\\r\\n";

        public string Assemble(Func<string, string> global, IList<object> values = null)
        {
            var parts = new List<string>();
            for (var i = 0; i < Items.Count; i++)
            {
                var it = Items[i] ?? "";
                if (values != null && i < values.Count && values[i] != null) parts.Add(CommText.Str(values[i]));
                else if (it.Length >= 2 && it.StartsWith("\"") && it.EndsWith("\"")) parts.Add(it.Substring(1, it.Length - 2));
                else parts.Add(global?.Invoke(it) ?? "");
            }
            return string.Join(CommText.Unescape(Delimiter), parts) + CommText.Unescape(Suffix);
        }
    }

    public sealed class Heartbeat
    {
        public string Device { get; set; } = "";
        /// <summary>false: một giá trị lặp lại; true: hai giá trị luân phiên.</summary>
        public bool Alternate { get; set; }
        public string A { get; set; } = "1";
        public string B { get; set; } = "0";
        public int IntervalMs { get; set; } = 1000;
        public bool On { get; set; }
    }

    /// <summary>Phản hồi (Response Settings): gửi chuỗi khi nạp giải pháp, khi luồng bận / rảnh, khi camera kết nối / mất.</summary>
    public sealed class CommResponse
    {
        public string Device { get; set; } = "";
        public bool LoadOn { get; set; }
        public string LoadText { get; set; } = "LOADED";
        public bool FlowOn { get; set; }
        public string Sep { get; set; } = ",";
        public string Busy { get; set; } = "BUSY";
        public string Idle { get; set; } = "IDLE";
        public bool CameraOn { get; set; }
        public string CameraOk { get; set; } = "CAMON";
        public string CameraLost { get; set; } = "CAMOFF";
    }

    public static class TriggerCommands
    {
        public const string RunFlow = "Chạy luồng", RunAll = "Chạy tất cả luồng", RunModule = "Chạy module", SwitchSolution = "Chuyển giải pháp", SendEvent = "Gửi sự kiện";
        public static readonly string[] All = { RunFlow, RunAll, RunModule, SwitchSolution, SendEvent };
    }

    public static class MatchModes
    {
        public const string Exact = "Khớp hoàn toàn", Partial = "Khớp một phần", Any = "Bất kỳ";
        public static readonly string[] All = { Exact, Partial, Any };
    }

    /// <summary>Trigger chuỗi: chuỗi nhận được khớp → thực hiện lệnh.</summary>
    public sealed class StringTrigger
    {
        public bool On { get; set; } = true;
        public string Text { get; set; } = "T1";
        public string Match { get; set; } = MatchModes.Exact;
        /// <summary>Thiết bị; trống = mọi thiết bị.</summary>
        public string Device { get; set; } = "";
        public string Command { get; set; } = TriggerCommands.RunFlow;
        /// <summary>Luồng / "luồng/module" / tên giải pháp / sự kiện gửi; "$0" = cả chuỗi nhận.</summary>
        public string Target { get; set; } = "";

        public bool Matches(string device, string text)
        {
            if (!On) return false;
            if (!string.IsNullOrEmpty(Device) && !string.Equals(Device, device, StringComparison.OrdinalIgnoreCase)) return false;
            text = (text ?? "").Trim();
            switch (Match)
            {
                case MatchModes.Any: return true;
                case MatchModes.Partial: return (Text ?? "").Length > 0 && text.IndexOf(Text, StringComparison.Ordinal) >= 0;
                default: return text == (Text ?? "").Trim();
            }
        }
    }

    /// <summary>Trigger sự kiện: sự kiện nhận tách được gói hợp lệ → thực hiện lệnh. Đích "$1", "$2"… = trường thứ k của gói.</summary>
    public sealed class EventTrigger
    {
        public bool On { get; set; } = true;
        public string Event { get; set; } = "";
        public string Command { get; set; } = TriggerCommands.RunFlow;
        public string Target { get; set; } = "";

        /// <summary>Thay "$k" (k ≥ 1) bằng trường thứ k, "$0" bằng cả gói.</summary>
        public static string Resolve(string target, string text, string[] fields)
        {
            var t = target ?? "";
            if (t == "$0") return text;
            if (t.Length > 1 && t[0] == '$' && int.TryParse(t.Substring(1), out var k) && fields != null && k >= 1 && k <= fields.Length) return fields[k - 1];
            return t;
        }
    }

    public static class CommText
    {
        public static string Unescape(string s) => (s ?? "").Replace("\\r", "\r").Replace("\\n", "\n").Replace("\\t", "\t");
        public static string Show(string s) => (s ?? "").Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t");
        public static string Str(object v) => v is double d ? d.ToString("0.######", CultureInfo.InvariantCulture) : v is bool b ? (b ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";

        public const string SetGlobalPrefix = "SetGlobalValue:";

        /// <summary>"SetGlobalValue: var0=0; var1=abc" (hoặc cách nhau dấu phẩy) → các cặp tên = giá trị; null nếu không phải lệnh này.</summary>
        public static List<KeyValuePair<string, string>> ParseSetGlobal(string text)
        {
            var t = (text ?? "").Trim();
            if (!t.StartsWith(SetGlobalPrefix, StringComparison.OrdinalIgnoreCase)) return null;
            var res = new List<KeyValuePair<string, string>>();
            foreach (var part in t.Substring(SetGlobalPrefix.Length).Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var eq = part.IndexOf('=');
                if (eq <= 0) continue;
                var name = part.Substring(0, eq).Trim();
                if (name.Length > 0) res.Add(new KeyValuePair<string, string>(name, part.Substring(eq + 1).Trim()));
            }
            return res;
        }
    }
}
