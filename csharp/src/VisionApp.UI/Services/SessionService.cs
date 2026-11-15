using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;
using VisionApp.Publishing;

namespace VisionApp.UI.Services
{
    /// <summary>
    /// Người đang đăng nhập (Plan.md mục 10.2). Mọi quyết định / thay đổi gửi backend kèm token phiên,
    /// server lấy người thực hiện từ phiên nên audit log ghi đúng người.
    /// </summary>
    public sealed partial class SessionService : ObservableObject
    {
        private readonly BackendClient _api;
        private readonly string _cacheFile;
        private readonly DispatcherTimer _idleTimer;
        private DateTime _lastActivity = DateTime.UtcNow;

        public SessionService(BackendClient api, TimeSpan autoLogout)
        {
            _api = api;
            AutoLogout = autoLogout;
            _cacheFile = AppServices.DataPath("users-cache.json");
            InputManager.Current.PreProcessInput += (_, __) => _lastActivity = DateTime.UtcNow;
            _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _idleTimer.Tick += async (_, __) =>
            {
                if (User != null && DateTime.UtcNow - _lastActivity > AutoLogout)
                    await LogoutAsync($"Tự đăng xuất sau {AutoLogout.TotalMinutes:0} phút không thao tác");
            };
            _idleTimer.Start();
        }

        public TimeSpan AutoLogout { get; }

        [ObservableProperty] private UserDto _user;
        [ObservableProperty] private string _token;
        /// <summary>Đăng nhập bằng cache khi mất máy chủ: biết là ai nhưng không ghi được lên máy chủ.</summary>
        [ObservableProperty] private bool _isOfflineLogin;
        [ObservableProperty] private string _lastMessage = "";

        public bool IsLoggedIn => User != null;
        public string DisplayText => User == null ? "Chưa đăng nhập" : $"{User.DisplayName} · {User.RoleText}" + (IsOfflineLogin ? " (ngoại tuyến)" : "");
        public bool AtLeast(string role) => User != null && User.AtLeast(role);

        partial void OnUserChanged(UserDto value) { OnPropertyChanged(nameof(IsLoggedIn)); OnPropertyChanged(nameof(DisplayText)); }
        partial void OnIsOfflineLoginChanged(bool value) => OnPropertyChanged(nameof(DisplayText));

        public async Task<bool> LoginCardAsync(string uid)
        {
            uid = CardUid.Normalize(uid);
            await BackendLauncher.WaitReadyAsync();
            var r = await _api.LoginCardAsync(uid);
            if (r.Ok) { Apply(r.Value, LocalHash(uid)); return true; }
            if (r.Offline)
            {
                var cached = LoadCache().FirstOrDefault(c => c.CardHash == LocalHash(uid));
                if (cached != null)
                {
                    SetUser(cached.User, null, offline: true);
                    LastMessage = $"Đăng nhập ngoại tuyến: {cached.User.DisplayName} (mất kết nối máy chủ, chưa ghi được quyết định)";
                    return true;
                }
                LastMessage = "Mất kết nối máy chủ và thẻ chưa từng đăng nhập trên máy này";
                return false;
            }
            LastMessage = Explain(r.StatusCode, r.Error);
            return false;
        }

        /// <summary>404 ở API đăng nhập = backend đang chạy bản cũ chưa có chức năng đăng nhập.</summary>
        private string Explain(int status, string error) => status == 404
            ? $"Máy chủ {_api.BaseUrl} chưa có chức năng đăng nhập (đang chạy bản backend cũ). Khởi động lại backend rồi thử lại."
            : error;

        public async Task<bool> LoginPasswordAsync(string username, string password)
        {
            await BackendLauncher.WaitReadyAsync();
            var r = await _api.LoginPasswordAsync(username, password);
            if (r.Ok) { Apply(r.Value, null); return true; }
            LastMessage = r.Offline ? $"Không kết nối được máy chủ {_api.BaseUrl} — kiểm tra backend đang chạy" : Explain(r.StatusCode, r.Error);
            return false;
        }

        public async Task LogoutAsync(string reason = null)
        {
            if (Token != null) await _api.LogoutAsync();
            var who = User?.DisplayName;
            SetUser(null, null, false);
            LastMessage = reason ?? (who != null ? $"{who} đã đăng xuất" : "");
        }

        private void Apply(LoginDto login, string localCardHash)
        {
            SetUser(login.User, login.Token, false);
            LastMessage = $"Xin chào, {login.User.DisplayName}";
            if (localCardHash != null) SaveCache(localCardHash, login.User);
        }

        private void SetUser(UserDto user, string token, bool offline)
        {
            Token = token;
            _api.SetSession(token);
            IsOfflineLogin = offline;
            User = user;
            _lastActivity = DateTime.UtcNow;
        }

        // ---------- cache cục bộ (chỉ lưu hash mã thẻ + tên, vai trò) ----------

        private sealed class CacheEntry { public string CardHash { get; set; } public UserDto User { get; set; } }

        private static string LocalHash(string uid)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("visionapp-local:" + uid))).Replace("-", "");
        }

        private List<CacheEntry> LoadCache()
        {
            try { return File.Exists(_cacheFile) ? JsonConvert.DeserializeObject<List<CacheEntry>>(File.ReadAllText(_cacheFile)) ?? new List<CacheEntry>() : new List<CacheEntry>(); }
            catch { return new List<CacheEntry>(); }
        }

        private void SaveCache(string cardHash, UserDto user)
        {
            try
            {
                var list = LoadCache().Where(c => c.CardHash != cardHash && c.User.Id != user.Id).ToList();
                list.Add(new CacheEntry { CardHash = cardHash, User = user });
                Directory.CreateDirectory(Path.GetDirectoryName(_cacheFile));
                File.WriteAllText(_cacheFile, JsonConvert.SerializeObject(list, Formatting.Indented));
            }
            catch { /* cache chỉ để tiện, lỗi ghi không ảnh hưởng đăng nhập */ }
        }
    }
}
