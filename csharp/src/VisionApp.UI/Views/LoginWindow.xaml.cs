using System;
using System.Threading.Tasks;
using System.Windows;
using VisionApp.Publishing;

namespace VisionApp.UI.Views
{
    /// <summary>Đăng nhập (S1): quẹt thẻ RFID, mật khẩu dự phòng, nhập mã thẻ tay.</summary>
    public partial class LoginWindow : Window
    {
        private readonly string _minRole;
        private bool _busy;

        private LoginWindow(string minRole, string reason)
        {
            InitializeComponent();
            _minRole = minRole;
            StationText.Text = $"Trạm {AppServices.Station.LineId}-{AppServices.Station.StationId}";
            NeedText.Text = reason ?? "";
            NeedText.Visibility = string.IsNullOrEmpty(reason) ? Visibility.Collapsed : Visibility.Visible;
            ServerText.Text = "Máy chủ: " + AppServices.ServerUrl;
            UpdateRfid();
            AppServices.Rfid.StatusChanged += UpdateRfid;
            AppServices.Rfid.CardScanned += OnCard;
            if (!AppServices.Rfid.IsConnected) PasswordExpander.IsExpanded = true; // không có đầu đọc: mở sẵn phần mật khẩu
            Closed += (_, __) => { AppServices.Rfid.StatusChanged -= UpdateRfid; AppServices.Rfid.CardScanned -= OnCard; };
        }

        /// <summary>
        /// Đảm bảo có người đăng nhập với quyền tối thiểu <paramref name="minRole"/>; mở cửa sổ nếu cần.
        /// Trả về true khi đủ quyền.
        /// </summary>
        public static bool Ensure(Window owner, string minRole = "operator", string reason = null)
        {
            var s = AppServices.Session;
            if (s.AtLeast(minRole)) return true;
            if (s.IsLoggedIn && reason == null)
                reason = $"{s.User.DisplayName} ({s.User.RoleText}) không đủ quyền. Cần quyền {RoleText(minRole)}.";
            var w = new LoginWindow(minRole, reason) { Owner = owner };
            return w.ShowDialog() == true;
        }

        public static string RoleText(string role) => new UserDto { Role = role }.RoleText;

        private void UpdateRfid()
        {
            var r = AppServices.Rfid;
            RfidText.Text = (r.IsConnected ? "● " : "○ ") + r.StatusText;
            RfidText.Foreground = (System.Windows.Media.Brush)FindResource(r.IsConnected ? "OkBrush" : "WarnBrush");
        }

        private async void OnCard(string uid) => await Run(() => AppServices.Session.LoginCardAsync(uid));

        private async void OnPasswordLogin(object sender, RoutedEventArgs e) =>
            await Run(() => AppServices.Session.LoginPasswordAsync(UserBox.Text.Trim(), PassBox.Password));

        private async void OnManualCard(object sender, RoutedEventArgs e) => await Run(() => AppServices.Session.LoginCardAsync(CardBox.Text));

        private async Task Run(Func<Task<bool>> login)
        {
            if (_busy) return;
            _busy = true;
            ErrorText.Text = "";
            try
            {
                if (!await login()) { ErrorText.Text = AppServices.Session.LastMessage; return; }
                var s = AppServices.Session;
                if (!s.AtLeast(_minRole))
                {
                    ErrorText.Text = $"{s.User.DisplayName} là {s.User.RoleText}, cần quyền {RoleText(_minRole)}.";
                    return;
                }
                DialogResult = true;
            }
            finally { _busy = false; }
        }
    }
}
