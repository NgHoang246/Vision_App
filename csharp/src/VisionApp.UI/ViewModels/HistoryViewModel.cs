using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VisionApp.Publishing;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Màn Lịch sử / truy vết (S9): lọc theo thời gian, camera, kết quả, trạng thái, lô; xem chi tiết; xuất CSV.</summary>
    public sealed partial class HistoryViewModel : ObservableObject
    {
        private const int PageSize = 200;
        private readonly BackendClient _api;
        private int _offset;

        public HistoryViewModel(BackendClient api) { _api = api; }

        public IReadOnlyList<string> Cameras { get; } = new[] { "Tất cả", "CAM1", "CAM2", "CAM3", "CAM4" };
        public IReadOnlyList<string> Results { get; } = new[] { "Tất cả", "OK", "NG" };
        public IReadOnlyList<string> Statuses { get; } = new[] { "Tất cả", "AUTO", "QUEUED_CLAUDE", "PENDING_HUMAN", "DECIDED" };
        public IReadOnlyList<string> Ranges { get; } = new[] { "1 giờ", "Hôm nay", "24 giờ", "7 ngày", "30 ngày", "Tất cả" };

        [ObservableProperty] private string _camera = "Tất cả";
        [ObservableProperty] private string _result = "Tất cả";
        [ObservableProperty] private string _status = "Tất cả";
        [ObservableProperty] private string _range = "24 giờ";
        [ObservableProperty] private string _lotNo = "";
        [ObservableProperty] private string _message = "";
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private bool _canLoadMore;
        [ObservableProperty] private HistoryRow _selected;
        [ObservableProperty] private BitmapSource _image;

        public ObservableCollection<HistoryRow> Rows { get; } = new ObservableCollection<HistoryRow>();
        public string CountText => $"{Rows.Count} ca" + (CanLoadMore ? " (còn nữa)" : "");

        private InspectionQuery BuildQuery()
        {
            var now = DateTimeOffset.Now;
            DateTimeOffset? since = null;
            switch (Range)
            {
                case "1 giờ": since = now.AddHours(-1); break;
                case "Hôm nay": since = new DateTimeOffset(now.Date, now.Offset); break;
                case "24 giờ": since = now.AddDays(-1); break;
                case "7 ngày": since = now.AddDays(-7); break;
                case "30 ngày": since = now.AddDays(-30); break;
            }
            return new InspectionQuery
            {
                CameraId = Camera == "Tất cả" ? null : Camera,
                FinalResult = Result == "Tất cả" ? null : Result,
                Status = Status == "Tất cả" ? null : Status,
                LotNo = string.IsNullOrWhiteSpace(LotNo) ? null : LotNo.Trim(),
                Since = since, Limit = PageSize, Offset = _offset,
            };
        }

        [RelayCommand]
        public async Task SearchAsync()
        {
            _offset = 0;
            Rows.Clear();
            await LoadAsync();
        }

        [RelayCommand]
        private async Task LoadMoreAsync() => await LoadAsync();

        private async Task LoadAsync()
        {
            if (IsBusy) return;
            IsBusy = true;
            try
            {
                var r = await _api.ListInspectionsAsync(BuildQuery());
                if (!r.Ok) { Message = r.Offline ? $"Không kết nối được máy chủ {_api.BaseUrl}" : r.Error; return; }
                foreach (var d in r.Value) Rows.Add(new HistoryRow(d));
                _offset += r.Value.Count;
                CanLoadMore = r.Value.Count == PageSize;
                Message = Rows.Count == 0 ? "Không có ca nào khớp bộ lọc" : "";
                if (Selected == null) Selected = Rows.FirstOrDefault();
            }
            finally { IsBusy = false; OnPropertyChanged(nameof(CountText)); }
        }

        partial void OnSelectedChanged(HistoryRow value)
        {
            Image = null;
            if (value != null) _ = LoadImageAsync(value);
        }

        private async Task LoadImageAsync(HistoryRow row)
        {
            var r = await _api.GetImageAsync(row.Dto.InspectionId);
            if (Selected != row || !r.Ok) return;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = new MemoryStream(r.Value); bmp.EndInit(); bmp.Freeze();
                Image = bmp;
            }
            catch { /* ảnh lỗi: để trống */ }
        }

        [RelayCommand]
        private void ExportCsv()
        {
            if (Rows.Count == 0) { Message = "Chưa có dữ liệu để xuất"; return; }
            var dlg = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = $"lich-su-{DateTime.Now:yyyyMMdd-HHmm}.csv" };
            if (dlg.ShowDialog() != true) return;
            var sb = new StringBuilder();
            sb.AppendLine("inspection_id,captured_at,camera_id,product_code,lot_no,fast_result,fast_defect_type,fast_margin,cycle_ms,claude_result,claude_confidence,final_result,final_source,status,route_reason");
            foreach (var r in Rows.Select(x => x.Dto))
                sb.AppendLine(string.Join(",", new[]
                {
                    r.InspectionId, r.CapturedAt.ToString("o"), r.CameraId, r.ProductCode, r.LotNo, r.FastResult, r.FastDefectType,
                    r.FastMargin?.ToString(CultureInfo.InvariantCulture), r.CycleMs.ToString(CultureInfo.InvariantCulture),
                    r.Claude?.Result, r.Claude?.Confidence?.ToString(CultureInfo.InvariantCulture), r.FinalResult, r.FinalSource, r.Status, r.RouteReason,
                }.Select(Csv)));
            // UTF-8 có BOM để Excel đọc đúng tiếng Việt
            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            Message = $"Đã xuất {Rows.Count} dòng: {dlg.FileName}";
        }

        private static string Csv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }
    }

    public sealed class HistoryRow
    {
        public HistoryRow(InspectionDto d) { Dto = d; }
        public InspectionDto Dto { get; }
        public string Time => Dto.CapturedAt.ToLocalTime().ToString("dd/MM HH:mm:ss");
        public string Camera => Dto.CameraId;
        public string Product => Dto.ProductCode;
        public string Lot => Dto.LotNo ?? "";
        public string Fast => Dto.FastResult + (Dto.FastDefectType != null ? " · " + Dto.FastDefectType : "");
        public string Claude => Dto.Claude == null ? "—" : Dto.Claude.Error != null ? "lỗi" : $"{Dto.Claude.Result} {Dto.Claude.Confidence:0.00}";
        public string Final => Dto.FinalResult ?? "—";
        public string Source => Dto.FinalSource == "human" ? "Người" : Dto.FinalSource == "claude" ? "Claude" : Dto.FinalSource == "fast" ? "Tầng nhanh" : "—";
        public string Status
        {
            get
            {
                switch (Dto.Status)
                {
                    case "AUTO": return "Tự động";
                    case "QUEUED_CLAUDE": return "Chờ Claude";
                    case "PENDING_HUMAN": return "Chờ duyệt";
                    case "DECIDED": return "Đã chốt";
                    default: return Dto.Status;
                }
            }
        }
        public string ClaudeReason => Dto.Claude?.Reason ?? Dto.Claude?.Error ?? "";
        public string MarginText => Dto.FastMargin.HasValue ? Dto.FastMargin.Value.ToString("0.00") : "—";
    }
}
