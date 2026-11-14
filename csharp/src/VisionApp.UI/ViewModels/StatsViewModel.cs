using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Newtonsoft.Json.Linq;
using VisionApp.Publishing;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Màn Thống kê (S10): theo camera + lớp Claude (chi phí, lỗi) + hàng đợi.</summary>
    public sealed partial class StatsViewModel : ObservableObject
    {
        private readonly BackendClient _api;
        private readonly DispatcherTimer _timer;

        public StatsViewModel(BackendClient api)
        {
            _api = api;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += async (_, __) => await RefreshAsync();
        }

        public IReadOnlyList<string> Periods { get; } = new[] { "24 giờ", "7 ngày", "30 ngày" };
        public ObservableCollection<CameraStat> Cameras { get; } = new ObservableCollection<CameraStat>();

        [ObservableProperty] private string _period = "24 giờ";
        [ObservableProperty] private string _message = "";
        [ObservableProperty] private string _updatedAt = "";
        [ObservableProperty] private int _claudeCalls;
        [ObservableProperty] private int _claudeErrors;
        [ObservableProperty] private double _costToday;
        [ObservableProperty] private double _budget;
        [ObservableProperty] private string _claudeMode = "";
        [ObservableProperty] private int _queueDepth;
        [ObservableProperty] private int _overrides;
        [ObservableProperty] private int _total;
        [ObservableProperty] private int _ng;
        [ObservableProperty] private int _pending;

        public double BudgetPercent => Budget > 0 ? Math.Min(100, CostToday / Budget * 100) : 0;
        public bool BudgetWarning => Budget > 0 && CostToday >= Budget * 0.8;
        public string CostText => $"${CostToday:0.00} / ${Budget:0.00}";
        public string NgRateText
        {
            get
            {
                var decided = Cameras.Sum(c => c.Ok + c.Ng);
                return decided > 0 ? ((double)Ng / decided).ToString("P1") : "—";
            }
        }
        public string ErrorRateText => ClaudeCalls > 0 ? $"{(double)ClaudeErrors / ClaudeCalls:P0}" : "—";

        partial void OnPeriodChanged(string value) => _ = RefreshAsync();

        public void SetActive(bool active)
        {
            if (active) { _timer.Start(); _ = RefreshAsync(); } else _timer.Stop();
        }

        [RelayCommand]
        public async Task RefreshAsync()
        {
            var hours = Period == "7 ngày" ? 24 * 7 : Period == "30 ngày" ? 24 * 30 : 24;
            var r = await _api.GetStatsAsync(hours);
            if (!r.Ok) { Message = r.Offline ? $"Không kết nối được máy chủ {_api.BaseUrl}" : r.Error; return; }
            Message = "";
            var j = r.Value;
            Cameras.Clear();
            var cams = (JObject)j["cameras"] ?? new JObject();
            foreach (var p in cams.Properties().OrderBy(p => p.Name))
            {
                var c = (JObject)p.Value;
                Cameras.Add(new CameraStat
                {
                    Camera = p.Name, Total = (int)c["total"], Ok = (int)c["ok"], Ng = (int)c["ng"], Pending = (int)c["pending"], Routed = (int)c["routed"],
                    NgRate = (double?)c["ng_rate"], RoutedRate = (double?)c["routed_rate"],
                });
            }
            var maxTotal = Math.Max(1, Cameras.Select(c => c.Total).DefaultIfEmpty(0).Max());
            foreach (var c in Cameras) c.BarWidth = 220.0 * c.Total / maxTotal;
            Total = Cameras.Sum(c => c.Total); Ng = Cameras.Sum(c => c.Ng); Pending = Cameras.Sum(c => c.Pending);
            var cl = (JObject)j["claude"];
            ClaudeCalls = (int)cl["calls"]; ClaudeErrors = (int)cl["errors"]; CostToday = (double)cl["cost_today_usd"]; Budget = (double)cl["daily_budget_usd"];
            ClaudeMode = $"{cl["mode"]} · {cl["model"]}";
            QueueDepth = (int)j["queue_depth"]; Overrides = (int)j["human_overrides"];
            UpdatedAt = "Cập nhật " + DateTime.Now.ToString("HH:mm:ss");
            foreach (var n in new[] { nameof(BudgetPercent), nameof(BudgetWarning), nameof(CostText), nameof(NgRateText), nameof(ErrorRateText) }) OnPropertyChanged(n);
        }
    }

    public sealed class CameraStat
    {
        public string Camera { get; set; }
        public int Total { get; set; }
        public int Ok { get; set; }
        public int Ng { get; set; }
        public int Pending { get; set; }
        public int Routed { get; set; }
        public double? NgRate { get; set; }
        public double? RoutedRate { get; set; }
        public double BarWidth { get; set; }
        public string NgRateText => NgRate.HasValue ? NgRate.Value.ToString("P1") : "—";
        public string RoutedRateText => RoutedRate.HasValue ? RoutedRate.Value.ToString("P1") : "—";
        public bool NgHigh => NgRate.HasValue && NgRate.Value > 0.05;
    }
}
