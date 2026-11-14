using System;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Threading;

namespace VisionApp.UI.Services
{
    /// <summary>Đầu đọc thẻ RFID (Plan.md mục 10.2: đầu đọc qua cổng COM).</summary>
    public interface IRfidReader : IDisposable
    {
        /// <summary>Phát trên UI thread với mã UID đã chuẩn hóa (chữ số/chữ cái viết hoa).</summary>
        event Action<string> CardScanned;
        event Action StatusChanged;
        bool IsConnected { get; }
        string StatusText { get; }
        void Start();
    }

    public static class CardUid
    {
        /// <summary>Giống backend auth.normalize_uid: bỏ STX/ETX, dấu phân cách, khoảng trắng; viết hoa.</summary>
        public static string Normalize(string raw) => Regex.Replace(raw ?? "", "[^0-9A-Za-z]", "").ToUpperInvariant();
    }

    /// <summary>
    /// Đọc thẻ từ cổng COM. Khung dữ liệu: [STX] UID [ETX] hoặc UID + CR/LF (kiểm tra tài liệu đầu đọc, chỉnh cấu hình nếu khác).
    /// Tự kết nối lại mỗi 3 giây khi rút/cắm đầu đọc.
    /// </summary>
    public sealed class SerialRfidReader : IRfidReader
    {
        private readonly string _portName;
        private readonly int _baud;
        private readonly Dispatcher _ui;
        private readonly DispatcherTimer _reconnect;
        private readonly StringBuilder _buf = new StringBuilder();
        private SerialPort _port;
        private string _lastUid;
        private DateTime _lastAt;

        public SerialRfidReader(string portName, int baud, Dispatcher ui)
        {
            _portName = portName; _baud = baud; _ui = ui;
            _reconnect = new DispatcherTimer(TimeSpan.FromSeconds(3), DispatcherPriority.Background, (_, __) => TryOpen(), ui);
        }

        public event Action<string> CardScanned;
        public event Action StatusChanged;
        public bool IsConnected => _port?.IsOpen == true;
        public string StatusText { get; private set; } = "Đang kết nối…";

        public void Start() { TryOpen(); _reconnect.Start(); }

        private void SetStatus(string s)
        {
            if (s == StatusText) return;
            StatusText = s;
            StatusChanged?.Invoke();
        }

        private void TryOpen()
        {
            if (IsConnected) return;
            try
            {
                _port?.Dispose();
                _port = new SerialPort(_portName, _baud, Parity.None, 8, StopBits.One) { Encoding = Encoding.ASCII, ReadTimeout = 500 };
                _port.DataReceived += OnData;
                _port.Open();
                SetStatus($"Sẵn sàng ({_portName})");
            }
            catch (Exception ex)
            {
                _port?.Dispose();
                _port = null;
                SetStatus($"Không mở được {_portName}: {ex.Message}");
            }
        }

        private void OnData(object sender, SerialDataReceivedEventArgs e)
        {
            string chunk;
            try { chunk = _port.ReadExisting(); } catch { return; }
            lock (_buf)
            {
                foreach (var ch in chunk)
                {
                    if (ch == '\r' || ch == '\n' || ch == '\x03')
                    {
                        Emit(_buf.ToString());
                        _buf.Clear();
                    }
                    else if (ch != '\x02') _buf.Append(ch);
                }
            }
        }

        private void Emit(string raw)
        {
            var uid = CardUid.Normalize(raw);
            if (uid.Length < 4) return;
            // Nhiều đầu đọc gửi lặp khi thẻ nằm yên trên đầu đọc
            if (uid == _lastUid && (DateTime.UtcNow - _lastAt).TotalSeconds < 2) return;
            _lastUid = uid; _lastAt = DateTime.UtcNow;
            _ui.BeginInvoke(new Action(() => CardScanned?.Invoke(uid)));
        }

        public void Dispose()
        {
            _reconnect.Stop();
            try { _port?.Close(); } catch { }
            _port?.Dispose();
        }
    }

    /// <summary>Không cấu hình đầu đọc (VISIONAPP_RFID_PORT trống): chỉ đăng nhập bằng mật khẩu / nhập mã thẻ tay.</summary>
    public sealed class NoRfidReader : IRfidReader
    {
        public event Action<string> CardScanned { add { } remove { } }
        public event Action StatusChanged { add { } remove { } }
        public bool IsConnected => false;
        public string StatusText => "Chưa cấu hình đầu đọc (VISIONAPP_RFID_PORT)";
        public void Start() { }
        public void Dispose() { }
    }
}
