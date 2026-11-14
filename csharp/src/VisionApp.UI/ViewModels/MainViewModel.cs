using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Shell: thanh trạng thái, tab camera, màn đang mở (hiện chỉ có Setup › Flow).</summary>
    public sealed partial class MainViewModel : ObservableObject
    {
        public MainViewModel()
        {
            // Có VisionPro: node thật thay node giả lập cùng Key (xem AppServices).
            var registry = AppServices.CreateRegistry();
            Engine = AppServices.HasVisionPro ? "VisionPro 9.0" : "Node giả lập";
            Globals = SampleFlows.Globals();
            var engine = new FlowEngine(registry, Globals) { Recipe = "ABC-01" };

            // Phiên bản flow lưu tại %LOCALAPPDATA%\VisionApp\Flows\<recipe>\<camera>
            var store = new Flow.Versioning.FlowVersionStore(Environment.GetEnvironmentVariable("VISIONAPP_FLOWS_DIR") ?? AppServices.DataPath("Flows"));
            const string recipe = "ABC-01";
            if (store.Active(recipe, "CAM3") == null && store.LoadDraft(recipe, "CAM3") == null)
            {
                // Lần chạy đầu: tạo bản "đang chạy" mẫu cho CAM3 để thử So sánh / Kích hoạt (giống v3 trong demo)
                store.Activate(recipe, "CAM3", SampleFlows.Cam3Initial(registry), "system", "Bản ban đầu (mẫu)", "now");
                store.SaveDraft(recipe, "CAM3", SampleFlows.Cam3(registry));
            }
            FlowEditorViewModel Load(string cam, string name)
            {
                var active = store.Active(recipe, cam);
                var baseDoc = active == null ? null : store.LoadVersion(recipe, cam, active.Version);
                var draft = store.LoadDraft(recipe, cam)
                            ?? (baseDoc != null ? Flow.Serialization.FlowSerializer.Clone(baseDoc) : SampleFlows.Empty(registry, cam, name));
                var vm = new FlowEditorViewModel(cam, name, engine, draft);
                vm.AttachVersions(store, recipe, baseDoc, active);
                return vm;
            }
            Cameras.Add(Load("CAM1", "Mặt trên"));
            Cameras.Add(Load("CAM2", "Mặt dưới"));
            Cameras.Add(Load("CAM3", "Cạnh trái"));
            Cameras.Add(Load("CAM4", "Cạnh phải"));
            _selectedCamera = Cameras[2];
            // Giống demo: mở app là thấy kết quả của flow mẫu trên ảnh 12
            _ = _selectedCamera.RunCommand.ExecuteAsync(null);

            // Màn Duyệt: luôn làm mới nền để số ca chờ trên thanh điều hướng luôn đúng
            Review = new ReviewViewModel(AppServices.Backend, () => EnsureRole?.Invoke("operator", null) ?? Session.IsLoggedIn);
            Review.Items.CollectionChanged += (_, __) => OnPropertyChanged(nameof(PendingBadge));
            Review.SetActive(true);
            History = new HistoryViewModel(AppServices.Backend);
            Stats = new StatsViewModel(AppServices.Backend);
            Run = new RunViewModel(this);
            Run.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(RunViewModel.ModeText)) OnPropertyChanged(nameof(Mode)); };

            Session.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(Session.User)) return;
                OnPropertyChanged(nameof(UserText));
                // Người mới không đủ quyền Setup (hoặc đăng xuất) → rời màn Setup
                if (IsSetupPage && !Session.AtLeast("engineer")) IsRunPage = true;
            };
            AppServices.Rfid.StatusChanged += () => OnPropertyChanged(nameof(RfidText));
            // Mở app: vào màn Run (sản xuất); Setup cần quyền Kỹ sư
            _isRunPage = true;
        }

        public Services.SessionService Session => AppServices.Session;
        public ReviewViewModel Review { get; }
        public HistoryViewModel History { get; }
        public StatsViewModel Stats { get; }
        public RunViewModel Run { get; }

        /// <summary>Gán từ MainWindow: mở cửa sổ đăng nhập khi cần quyền (role tối thiểu, lý do). Trả true khi đủ quyền.</summary>
        public Func<string, string, bool> EnsureRole { get; set; }

        /// <summary>Số ca chờ duyệt hiện trên nút "Duyệt"; ẩn khi bằng 0.</summary>
        public string PendingBadge => Review.PendingCount > 0 ? Review.PendingCount.ToString() : null;

        [ObservableProperty] private bool _isRunPage;
        [ObservableProperty] private bool _isSetupPage;
        [ObservableProperty] private bool _isReviewPage;
        [ObservableProperty] private bool _isHistoryPage;
        [ObservableProperty] private bool _isStatsPage;

        partial void OnIsHistoryPageChanged(bool value) { if (value && History.Rows.Count == 0) _ = History.SearchAsync(); OnPropertyChanged(nameof(Mode)); }
        partial void OnIsStatsPageChanged(bool value) { Stats.SetActive(value); OnPropertyChanged(nameof(Mode)); }
        partial void OnIsSetupPageChanged(bool value) => OnPropertyChanged(nameof(Mode));
        partial void OnIsRunPageChanged(bool value) => OnPropertyChanged(nameof(Mode));
        partial void OnIsReviewPageChanged(bool value) => OnPropertyChanged(nameof(Mode));

        public string UserText => Session.DisplayText;
        public string RfidText => (AppServices.Rfid.IsConnected ? "● RFID" : "○ RFID");
        public string RfidTip => AppServices.Rfid.StatusText;

        public List<GlobalVariable> Globals { get; }
        public ObservableCollection<FlowEditorViewModel> Cameras { get; } = new ObservableCollection<FlowEditorViewModel>();

        [ObservableProperty] private FlowEditorViewModel _selectedCamera;

        public string Station => "LINE1-ST2";
        public string Recipe => "ABC-01";
        public string Mode => IsRunPage ? (Run?.ModeText ?? "RUN") : IsSetupPage ? "SETUP" : IsReviewPage ? "DUYỆT" : IsHistoryPage ? "LỊCH SỬ" : IsStatsPage ? "THỐNG KÊ" : "";
        public string Engine { get; }
    }
}
