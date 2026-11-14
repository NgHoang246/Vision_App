using System;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Serialization;
using VisionApp.Flow.Versioning;

namespace VisionApp.UI.ViewModels
{
    // Phiên bản flow: nháp → so sánh → kích hoạt (Plan.md mục 10.11 F4, demo HTML).
    public sealed partial class FlowEditorViewModel : IFlowVersionHost
    {
        string IFlowVersionHost.FlowLabel => CameraId;

        void IFlowVersionHost.OpenImage(int index)
        {
            ImageIndex = index;
            RunCommand.Execute(null);
        }

        public string Recipe { get; private set; } = "ABC-01";
        public FlowVersionStore Versions { get; private set; }

        /// <summary>Bản đang chạy trên dây chuyền (null nếu camera chưa có bản nào được kích hoạt).</summary>
        public FlowDocument BaseDocument { get; private set; }

        [ObservableProperty] private FlowVersionInfo _activeInfo;
        [ObservableProperty] private CompareResult _lastCompare;

        public int DraftVersion => Versions?.NextVersion(Recipe, CameraId) ?? 1;
        public bool IsActiveClean => ActiveInfo != null && !IsDirty && Versions?.LoadDraft(Recipe, CameraId) == null;

        public string VersionText
        {
            get
            {
                if (ActiveInfo == null)
                    return $"Flow mới · {CameraId} chưa có bản nào đang chạy · đang sửa bản nháp v{DraftVersion}" + (IsDirty ? " (chưa lưu)" : "");
                if (IsActiveClean)
                    return $"v{ActiveInfo.Version} đang chạy · kích hoạt {ActiveInfo.ActivatedAt:dd/MM HH:mm} bởi {ActiveInfo.ActivatedBy} · sửa tiếp sẽ tạo bản nháp v{DraftVersion}";
                return $"Bản nháp v{DraftVersion} (dựa trên v{ActiveInfo.Version}) · dây chuyền vẫn chạy v{ActiveInfo.Version}" + (IsDirty ? " · có thay đổi chưa lưu" : "");
            }
        }

        partial void OnActiveInfoChanged(FlowVersionInfo value) { OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(IsActiveClean)); }

        /// <summary>Gắn kho phiên bản khi tạo editor (MainViewModel).</summary>
        public void AttachVersions(FlowVersionStore store, string recipe, FlowDocument baseDoc, FlowVersionInfo active)
        {
            Versions = store; Recipe = recipe; BaseDocument = baseDoc; ActiveInfo = active;
            OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(IsActiveClean));
        }

        [RelayCommand]
        private void SaveDraft()
        {
            if (Versions == null) return;
            Versions.SaveDraft(Recipe, CameraId, Document);
            IsDirty = false;
            Message = $"Đã lưu bản nháp v{DraftVersion} ({CameraId})";
            OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(IsActiveClean));
        }

        /// <summary>Chạy so sánh bản đang chạy ↔ bản nháp trên nguồn ảnh hiện tại (luồng nền).</summary>
        public async Task<CompareResult> CompareAsync(int maxImages, IProgress<(int Done, int Total)> progress, System.Threading.CancellationToken ct)
        {
            if (BaseDocument == null) throw new InvalidOperationException("Chưa có bản đang chạy để so sánh");
            var baseDoc = FlowSerializer.Clone(BaseDocument);
            var draft = FlowSerializer.Clone(Document);
            var source = FrameSource;
            IsBusy = true;
            try
            {
                var r = await Task.Run(() => FlowComparer.Compare(_engine, baseDoc, draft, source, maxImages,
                    (i, n) => progress?.Report((i, n)), ct));
                if (!r.Cancelled) LastCompare = r;
                return r;
            }
            finally { IsBusy = false; }
        }

        /// <summary>Kích hoạt bản nháp thành phiên bản mới; ghi audit lên máy chủ (người thực hiện lấy từ phiên đăng nhập).</summary>
        public async Task<FlowVersionInfo> ActivateAsync(string note, bool applyNow)
        {
            var user = AppServices.Session.User;
            if (user == null || !user.AtLeast("engineer")) throw new InvalidOperationException("Cần quyền Kỹ sư để kích hoạt");
            var report = FlowValidator.Validate(Document, Registry);
            if (!report.IsValid) throw new InvalidOperationException("Flow còn lỗi: " + string.Join("; ", report.Errors));

            var before = ActiveInfo;
            var info = Versions.Activate(Recipe, CameraId, Document, user.Id, note, applyNow ? "now" : "shift");
            // Đọc lại từ kho: bản đang chạy trỏ tới bộ tool riêng của vN (không dùng chung tool với bản nháp)
            BaseDocument = Versions.LoadVersion(Recipe, CameraId, info.Version);
            ActiveInfo = info;
            IsDirty = false;
            LastCompare = null;

            var audit = await AppServices.Backend.PostAuditAsync("flow.activate", $"flow:{Recipe}/{CameraId}",
                before == null ? null : new { version = before.Version },
                new { version = info.Version, note = info.Note, apply = info.Apply, nodes = Document.Nodes.Count, links = Document.Links.Count });
            Message = audit.Ok
                ? $"Đã kích hoạt v{info.Version} cho {CameraId} ({(applyNow ? "áp dụng ngay" : "khi đổi ca")}) · đã ghi audit log"
                : $"Đã kích hoạt v{info.Version} cho {CameraId} trên trạm, nhưng chưa ghi được audit lên máy chủ: {audit.Error}";
            OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(IsActiveClean));
            return info;
        }
    }
}
