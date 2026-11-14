using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;

namespace VisionApp.UI.ViewModels
{
    /// <summary>
    /// Dữ liệu dùng chung của cửa sổ chính: registry / engine / kho phiên bản (màn VisionMaster dùng), phiên đăng nhập,
    /// và ba màn Duyệt / Lịch sử / Thống kê (mở từ menu Hệ thống).
    /// </summary>
    public sealed partial class MainViewModel : ObservableObject
    {
        public MainViewModel()
        {
            // Có VisionPro: node thật thay node giả lập cùng Key (xem AppServices).
            var registry = AppServices.CreateRegistry();
            Engine = AppServices.HasVisionPro ? "VisionPro 9.0" : "Node giả lập";
            Globals = SampleFlows.Globals();
            Registry = registry;
            FlowEngine = new FlowEngine(registry, Globals);
            // Phiên bản flow lưu tại %LOCALAPPDATA%\VisionApp\Flows\<recipe>\<luồng>
            Versions = new Flow.Versioning.FlowVersionStore(Environment.GetEnvironmentVariable("VISIONAPP_FLOWS_DIR") ?? AppServices.DataPath("Flows"));

            // Màn Duyệt: luôn làm mới nền để số ca chờ luôn đúng
            Review = new ReviewViewModel(AppServices.Backend, () => EnsureRole?.Invoke("operator", null) ?? Session.IsLoggedIn);
            Review.SetActive(true);
            History = new HistoryViewModel(AppServices.Backend);
            Stats = new StatsViewModel(AppServices.Backend);

            Session.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Session.User)) OnPropertyChanged(nameof(UserText)); };
        }

        public Services.SessionService Session => AppServices.Session;
        public ReviewViewModel Review { get; }
        public HistoryViewModel History { get; }
        public StatsViewModel Stats { get; }

        /// <summary>Gán từ MainWindow: mở cửa sổ đăng nhập khi cần quyền (role tối thiểu, lý do). Trả true khi đủ quyền.</summary>
        public Func<string, string, bool> EnsureRole { get; set; }

        [ObservableProperty] private bool _isReviewPage;
        [ObservableProperty] private bool _isHistoryPage;
        [ObservableProperty] private bool _isStatsPage;

        partial void OnIsHistoryPageChanged(bool value) { if (value && History.Rows.Count == 0) _ = History.SearchAsync(); }
        partial void OnIsStatsPageChanged(bool value) => Stats.SetActive(value);

        public string UserText => Session.DisplayText;

        /// <summary>Biến toàn cục của engine (màn VisionMaster đồng bộ từ biến của recipe).</summary>
        public List<GlobalVariable> Globals { get; }
        /// <summary>Registry / engine / kho phiên bản dùng chung.</summary>
        public NodeRegistry Registry { get; }
        public FlowEngine FlowEngine { get; }
        public Flow.Versioning.FlowVersionStore Versions { get; }
        public string Engine { get; }
    }
}
