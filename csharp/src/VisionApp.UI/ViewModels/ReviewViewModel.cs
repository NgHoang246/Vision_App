using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Publishing;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Màn Duyệt (S8, Wireframe_UI.md): ca chờ người sau tầng nhanh + Claude.</summary>
    public sealed partial class ReviewViewModel : ObservableObject
    {
        private readonly BackendClient _api;
        private readonly DispatcherTimer _timer;
        private bool _loading;

        private readonly Func<bool> _ensureLogin;

        /// <param name="ensureLogin">Mở cửa sổ đăng nhập nếu chưa có ai đăng nhập; trả true khi đã đăng nhập.</param>
        public ReviewViewModel(BackendClient api, Func<bool> ensureLogin)
        {
            _api = api;
            _ensureLogin = ensureLogin;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            _timer.Tick += async (_, __) => await RefreshAsync();
        }

        /// <summary>Người duyệt = người đang đăng nhập; server lấy lại từ token phiên nên không giả mạo được.</summary>
        public string OperatorId => AppServices.Session.User?.Id;
        public string ServerUrl => _api.BaseUrl;
        public ObservableCollection<ReviewItem> Items { get; } = new ObservableCollection<ReviewItem>();
        public IReadOnlyList<string> DefectTypes { get; } = new[] { "—", "Xước", "Móp", "Thiếu chi tiết", "Sai kích thước", "Bẩn", "Khác" };
        public IReadOnlyList<string> OverrideReasons { get; } = new[] { "Bụi/bẩn", "Lỗi thật", "Tiêu chuẩn không rõ", "Khác" };

        [ObservableProperty] private ReviewItem _selected;
        [ObservableProperty] private BitmapSource _image;
        [ObservableProperty] private string _imageNote = "";
        [ObservableProperty] private string _selectedDefect = "—";
        [ObservableProperty] private string _selectedReason;
        [ObservableProperty] private string _note = "";
        [ObservableProperty] private string _message = "";
        [ObservableProperty] private bool _isOffline;
        [ObservableProperty] private int _decidedToday;
        [ObservableProperty] private bool _isBusy;

        public int PendingCount => Items.Count;
        public bool HasSelection => Selected != null;
        public bool IsEmpty => Items.Count == 0 && !IsOffline;

        /// <summary>Gọi khi màn Duyệt được mở / đóng (chỉ tự làm mới khi đang mở).</summary>
        public void SetActive(bool active)
        {
            if (active) { _timer.Start(); _ = RefreshAsync(); }
            else _timer.Stop();
        }

        [RelayCommand]
        public async Task RefreshAsync()
        {
            if (_loading) return;
            _loading = true;
            try
            {
                var r = await _api.GetReviewQueueAsync();
                IsOffline = r.Offline;
                if (!r.Ok) { Message = r.Offline ? $"Không kết nối được máy chủ {ServerUrl} — danh sách sẽ tải lại khi có kết nối" : r.Error; return; }
                var keep = Selected?.Id;
                var incoming = r.Value.Select(d => new ReviewItem(d)).ToList();
                // Cập nhật danh sách nhưng giữ ca đang xem
                foreach (var gone in Items.Where(i => incoming.All(n => n.Id != i.Id)).ToList()) Items.Remove(gone);
                foreach (var n in incoming.Where(n => Items.All(i => i.Id != n.Id))) Items.Add(n);
                if (Selected == null || Items.All(i => i.Id != keep)) Selected = Items.FirstOrDefault();
                if (Message.StartsWith("Không kết nối")) Message = "";
            }
            finally
            {
                _loading = false;
                OnPropertyChanged(nameof(PendingCount)); OnPropertyChanged(nameof(IsEmpty));
            }
        }

        partial void OnSelectedChanged(ReviewItem value)
        {
            SelectedDefect = value?.Dto.FastDefectType ?? (value?.Dto.Claude?.Defects.FirstOrDefault()?.Type != null ? "Khác" : "—");
            SelectedReason = null;
            Note = "";
            Image = null;
            ImageNote = "";
            OnPropertyChanged(nameof(HasSelection));
            if (value != null) _ = LoadImageAsync(value);
        }

        private async Task LoadImageAsync(ReviewItem item)
        {
            ImageNote = "Đang tải ảnh…";
            var r = await _api.GetImageAsync(item.Id);
            if (Selected != item) return;
            if (!r.Ok) { ImageNote = r.Offline ? "Mất kết nối, không tải được ảnh" : "Không có ảnh"; return; }
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.StreamSource = new MemoryStream(r.Value);
                bmp.EndInit();
                bmp.Freeze();
                Image = bmp;
                ImageNote = $"{bmp.PixelWidth}×{bmp.PixelHeight}";
            }
            catch (Exception ex) { ImageNote = "Ảnh lỗi: " + ex.Message; }
        }

        /// <summary>Quyết định ngược với Claude hoặc tầng nhanh thì bắt buộc chọn lý do.</summary>
        public bool NeedsReason(string decision) =>
            Selected != null && new[] { Selected.Dto.Claude?.Result, Selected.Dto.FastResult }
                .Any(x => (x == "OK" || x == "NG") && x != decision);

        [RelayCommand]
        private Task DecideOk() => DecideAsync("OK");

        [RelayCommand]
        private Task DecideNg() => DecideAsync("NG");

        private async Task DecideAsync(string decision)
        {
            var item = Selected;
            if (item == null || IsBusy) return;
            if (!_ensureLogin()) { Message = "Cần đăng nhập (quẹt thẻ) để ghi quyết định"; return; }
            if (AppServices.Session.IsOfflineLogin) { Message = "Đang đăng nhập ngoại tuyến (mất máy chủ) — chưa ghi được quyết định"; return; }
            string reason = null;
            if (NeedsReason(decision))
            {
                if (string.IsNullOrEmpty(SelectedReason))
                {
                    Message = $"Quyết định {decision} ngược với {Against(item, decision)} — chọn lý do ghi đè trước";
                    return;
                }
                reason = string.IsNullOrWhiteSpace(Note) ? SelectedReason : $"{SelectedReason}: {Note.Trim()}";
            }
            else if (!string.IsNullOrWhiteSpace(Note)) reason = Note.Trim();

            IsBusy = true;
            try
            {
                var defect = decision == "NG" && SelectedDefect != "—" ? SelectedDefect : null;
                var r = await _api.DecideAsync(item.Id, decision, OperatorId, defect, reason);
                if (r.Ok)
                {
                    DecidedToday++;
                    Message = $"Đã ghi {decision} cho {item.CameraId} {item.TimeText}";
                    RemoveAndAdvance(item);
                }
                else if (r.StatusCode == 409)
                {
                    Message = r.Error + " — chuyển sang ca tiếp";
                    RemoveAndAdvance(item);
                }
                else
                {
                    IsOffline = r.Offline;
                    Message = r.Offline ? "Mất kết nối máy chủ — quyết định chưa được ghi, thử lại sau" : r.Error;
                }
            }
            finally { IsBusy = false; }
        }

        private static string Against(ReviewItem item, string decision)
        {
            var parts = new List<string>();
            if (item.Dto.Claude?.Result != null && item.Dto.Claude.Result != "UNSURE" && item.Dto.Claude.Result != decision) parts.Add("Claude");
            if (item.Dto.FastResult != decision && item.Dto.FastResult != "ERROR") parts.Add("tầng nhanh");
            return string.Join(" và ", parts);
        }

        [RelayCommand]
        private void Skip()
        {
            // Bỏ qua: đẩy xuống cuối danh sách, không ghi gì lên máy chủ
            var item = Selected;
            if (item == null || Items.Count < 2) return;
            var i = Items.IndexOf(item);
            Items.Move(i, Items.Count - 1);
            Selected = Items[Math.Min(i, Items.Count - 1)];
        }

        [RelayCommand]
        private void Next() => Move(1);

        [RelayCommand]
        private void Prev() => Move(-1);

        private void Move(int d)
        {
            if (Items.Count == 0) return;
            var i = Selected == null ? 0 : Items.IndexOf(Selected) + d;
            Selected = Items[Math.Max(0, Math.Min(Items.Count - 1, i))];
        }

        [RelayCommand]
        private void ChooseReason(string reason) => SelectedReason = reason;

        private void RemoveAndAdvance(ReviewItem item)
        {
            var i = Items.IndexOf(item);
            Items.Remove(item);
            Selected = Items.Count == 0 ? null : Items[Math.Min(i, Items.Count - 1)];
            OnPropertyChanged(nameof(PendingCount)); OnPropertyChanged(nameof(IsEmpty));
        }
    }

    /// <summary>Một dòng trong hàng đợi duyệt.</summary>
    public sealed class ReviewItem
    {
        public ReviewItem(InspectionDto dto) { Dto = dto; }
        public InspectionDto Dto { get; }
        public string Id => Dto.InspectionId;
        public string CameraId => Dto.CameraId;
        public string TimeText => Dto.CapturedAt.ToLocalTime().ToString("HH:mm:ss");

        /// <summary>Nhãn tóm tắt vì sao ca này cần người: UNSURE, Claude lỗi, bất đồng, NG cần xác nhận.</summary>
        public string Tag
        {
            get
            {
                var c = Dto.Claude;
                if (Dto.FastResult == "ERROR") return "Tầng nhanh lỗi";
                if (c == null) return "Chờ người";
                if (c.Error != null) return "Claude lỗi";
                if (c.Result == "UNSURE") return "UNSURE";
                if (c.Result != Dto.FastResult) return $"{Dto.FastResult}≠Claude";
                return $"{c.Result} cần xác nhận";
            }
        }

        public string SubText
        {
            get
            {
                var c = Dto.Claude;
                if (c == null) return RouteText;
                if (c.Error != null) return c.Error;
                return $"Claude {c.Result} · {c.Confidence:0.00} · nhanh {Dto.FastResult}";
            }
        }

        public string RouteText
        {
            get
            {
                switch (Dto.RouteReason)
                {
                    case "near_threshold": return "Sát ngưỡng → gửi Claude";
                    case "near_score": return "Điểm sát ngưỡng → gửi Claude";
                    case "defect_type": return "Loại lỗi luôn gửi Claude";
                    case "ng": return "Tầng nhanh NG → gửi Claude";
                    case "random_sample": return "Lấy mẫu ngẫu nhiên";
                    case "fast_error": return "Tầng nhanh lỗi, không gửi Claude";
                    case null: return "";
                    default: return Dto.RouteReason.StartsWith("budget") ? "Vượt ngân sách Claude ngày" : Dto.RouteReason;
                }
            }
        }

        public string FastText => Dto.FastResult + (Dto.FastDefectType != null ? $" · {Dto.FastDefectType}" : "");
        public string MarginText => Dto.FastMargin.HasValue ? $"{Dto.FastMargin:0.00} (0 = sát ngưỡng)" : "—";
        public string ClaudeResult => Dto.Claude?.Result ?? (Dto.Claude?.Error != null ? "LỖI" : "—");
        public string ClaudeConfidence => Dto.Claude?.Confidence.HasValue == true ? Dto.Claude.Confidence.Value.ToString("0.00") : "—";
        public string ClaudeReason => Dto.Claude?.Reason ?? Dto.Claude?.Error ?? "";
        public string ClaudeDefects => Dto.Claude == null || Dto.Claude.Defects.Count == 0
            ? "—" : string.Join("; ", Dto.Claude.Defects.Select(d => $"{d.Type} · {d.Location} · {d.Severity}"));
        public string ClaudeMeta => Dto.Claude == null ? "" : $"{Dto.Claude.Model} · prompt {Dto.Claude.PromptVersion} · {Dto.Claude.LatencyMs:0} ms · ${Dto.Claude.CostUsd:0.0000}";
    }
}
