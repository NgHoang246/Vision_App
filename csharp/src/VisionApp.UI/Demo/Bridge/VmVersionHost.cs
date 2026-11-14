using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Serialization;
using VisionApp.Flow.Versioning;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>
    /// Một luồng của màn VisionMaster nhìn từ cửa sổ Kích hoạt / So sánh (dùng lại Views/ActivateWindow, CompareWindow).
    /// Kích hoạt ghi nội dung đang mở thành vN (tool của bản nháp tự chép sang vN/tools). So sánh chạy bản đang chạy và bản
    /// nháp trên cùng bộ ảnh: thư mục của module "Nguồn ảnh" nếu luồng đọc ảnh file, không thì thư mục người dùng chọn.
    /// </summary>
    public sealed class VmVersionHost : IFlowVersionHost
    {
        private readonly VmBridge _b;
        private readonly DFlow _fl;
        private readonly FlowEngine _engine;
        private readonly Action<string> _notify;
        private readonly Action<DFlow, string, int> _openImage;
        private IFrameSource _source;
        private bool _sourceAsked;

        /// <param name="notify">Báo kết quả (toast + nhật ký).</param>
        /// <param name="openImage">Mở ảnh: luồng, thư mục ảnh của module Nguồn ảnh (null nếu không đọc thư mục), vị trí ảnh (1..).</param>
        public VmVersionHost(VmBridge bridge, DFlow flow, FlowEngine engine, Action<string> notify, Action<DFlow, string, int> openImage)
        {
            _b = bridge; _fl = flow; _engine = engine; _notify = notify; _openImage = openImage;
        }

        public string FlowLabel => $"{_fl.Name} ({_fl.Id})";
        public string Recipe => _b.Recipe;
        public int DraftVersion => _b.Store.NextVersion(Recipe, _fl.Id);
        public FlowDocument Document => _b.ToDocument(_fl);
        public NodeRegistry Registry => _b.Registry;
        public FlowVersionInfo ActiveInfo => _b.Active(_fl);
        public CompareResult LastCompare => _b.LastCompare(_fl);
        public bool IsDirty => _b.IsDirty(_fl);

        public IFrameSource FrameSource
        {
            get
            {
                if (_source == null && !_sourceAsked) { _sourceAsked = true; _source = ResolveSource(); }
                return _source;
            }
        }

        // ---------------- bộ ảnh so sánh ----------------

        /// <summary>Module Nguồn ảnh đọc file của luồng: (node, đường dẫn, chế độ thư mục).</summary>
        private (FlowNode Node, string Path, bool Folder)? FileSource()
        {
            var n = Document.Nodes.FirstOrDefault(x => x.Type == "imagefile" && !x.Disabled);
            if (n == null) return null;
            var path = (n.Params.TryGetValue("path", out var p) ? p : "").Trim().Trim('"');
            if (path.Length == 0) return null;
            var folder = n.Params.TryGetValue("src", out var s) && s == ImageFileNode.SrcFolder;
            return (n, path, folder);
        }

        private IFrameSource ResolveSource()
        {
            if (AppServices.OpenFolder == null) return new SimulatedFrameSource(); // không có VisionPro: ảnh giả lập (có nhãn)
            var fs = FileSource();
            var dir = fs == null ? null : fs.Value.Folder ? fs.Value.Path : Path.GetDirectoryName(fs.Value.Path);
            if (dir == null || !Directory.Exists(dir))
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = $"Chọn thư mục ảnh để so sánh {FlowLabel} (có thể kèm labels.csv: tên_file,OK|NG)",
                })
                {
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return null;
                    dir = dlg.SelectedPath;
                }
            }
            try { return AppServices.OpenFolder(dir); }
            catch (Exception ex) { _notify?.Invoke("Không đọc được thư mục ảnh: " + ex.Message); return null; }
        }

        /// <summary>
        /// Bản để so sánh: module Nguồn ảnh (camera / ảnh file) lấy ảnh của lần chạy, để hai bản chạy trên cùng ảnh của bộ so sánh
        /// (không chụp camera, không tự sang ảnh kế tiếp).
        /// </summary>
        private static FlowDocument ForCompare(FlowDocument doc)
        {
            var d = FlowSerializer.Clone(doc);
            d.ToolDir = doc.ToolDir;
            foreach (var n in d.Nodes.Where(n => n.Type == "camera" || n.Type == "imagefile"))
            {
                n.Type = "camera";
                n.Params.Clear();
                n.Params["cam"] = SimCameraNode.RunFrame;
            }
            return d;
        }

        public async Task<CompareResult> CompareAsync(int maxImages, IProgress<(int Done, int Total)> progress, CancellationToken ct)
        {
            var a = ActiveInfo ?? throw new InvalidOperationException("Luồng chưa có bản đang chạy để so sánh");
            var source = FrameSource ?? throw new InvalidOperationException("Chưa chọn bộ ảnh để so sánh");
            var baseDoc = ForCompare(_b.Store.LoadVersion(Recipe, _fl.Id, a.Version));
            var draft = ForCompare(Document);
            var r = await Task.Run(() => FlowComparer.Compare(_engine, baseDoc, draft, source, maxImages, (i, n) => progress?.Report((i, n)), ct));
            if (!r.Cancelled) _b.SetCompare(_fl, r);
            return r;
        }

        // ---------------- kích hoạt ----------------

        public async Task<FlowVersionInfo> ActivateAsync(string note, bool applyNow)
        {
            var user = AppServices.Session.User;
            if (user == null || !user.AtLeast("engineer")) throw new InvalidOperationException("Cần quyền Kỹ sư để kích hoạt");
            if (Recipe == null) throw new InvalidOperationException("Lưu giải pháp (đặt tên recipe) trước khi kích hoạt");
            var doc = Document;
            var report = FlowValidator.Validate(doc, Registry);
            if (!report.IsValid) throw new InvalidOperationException("Luồng còn lỗi: " + string.Join("; ", report.Errors));
            if (string.IsNullOrEmpty(doc.ToolDir)) doc.ToolDir = _b.Store.ToolDir(Recipe, _fl.Id, null);

            var before = ActiveInfo;
            // Tool của bản nháp chép thành bộ tool riêng của vN; bản nháp (đang mở) vẫn dùng thư mục draft/tools như trước
            var info = _b.Store.Activate(Recipe, _fl.Id, doc, user.Id, note, applyNow ? "now" : "shift");
            _b.MarkSaved(_fl);

            var audit = await AppServices.Backend.PostAuditAsync("flow.activate", $"flow:{Recipe}/{_fl.Id}",
                before == null ? null : new { version = before.Version },
                new { version = info.Version, note = info.Note, apply = info.Apply, nodes = doc.Nodes.Count, name = _fl.Name });
            _notify?.Invoke(audit.Ok
                ? $"Đã kích hoạt v{info.Version} cho {FlowLabel} ({(applyNow ? "áp dụng ngay" : "khi đổi ca")}) · đã ghi audit log"
                : $"Đã kích hoạt v{info.Version} cho {FlowLabel} trên trạm, nhưng chưa ghi được audit lên máy chủ: {audit.Error}");
            return info;
        }

        public void OpenImage(int index)
        {
            var fs = FileSource();
            _openImage?.Invoke(_fl, fs != null && fs.Value.Folder ? fs.Value.Path : null, index);
        }
    }
}
