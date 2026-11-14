using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.UI.ViewModels
{
    // Dữ liệu cho bố cục kiểu VisionMaster (demo Plan_App/Demo/visionmaster-ui.html):
    // hộp công cụ theo nhóm, hộp tham số nổi, cây kết quả, lịch sử chạy, trợ giúp.
    public sealed partial class FlowEditorViewModel
    {
        private List<ToolGroup> _toolGroups;

        /// <summary>Hộp công cụ (vùng 2): nhóm theo Category của tool, thứ tự cố định như demo.</summary>
        public IReadOnlyList<ToolGroup> ToolGroups =>
            _toolGroups ?? (_toolGroups = Tools.SourceCollection.Cast<ToolItem>()
                .GroupBy(t => t.Category)
                .OrderBy(g => ToolCategories.Order(g.Key))
                .Select(g => new ToolGroup(g.Key, g.ToList()))
                .ToList());

        // ---------------- hộp tham số nổi ----------------

        /// <summary>Hộp tham số (Tham số cơ bản / Tham số chạy / Kết quả) đang mở trên khu vực luồng.</summary>
        [ObservableProperty] private bool _isPanelOpen;

        public bool ShowPanel => IsPanelOpen && Inspector != null;
        partial void OnIsPanelOpenChanged(bool value) => OnPropertyChanged(nameof(ShowPanel));
        partial void OnInspectorChanged(InspectorViewModel value) { OnPropertyChanged(nameof(ShowPanel)); OnPropertyChanged(nameof(HelpTitle)); OnPropertyChanged(nameof(HelpText)); }

        [RelayCommand]
        private void ClosePanel()
        {
            Inspector?.Tool?.Flush(rerun: false);
            IsPanelOpen = false;
        }

        /// <summary>Nút "Xác nhận": ghi tham số vào tool, chạy lại và đóng hộp.</summary>
        [RelayCommand]
        private void ConfirmPanel()
        {
            Inspector?.Tool?.Flush(rerun: true);
            IsPanelOpen = false;
        }

        /// <summary>Nút "Tiếp tục": chạy liên tục qua ảnh thử để chỉnh tham số; bấm lần nữa để dừng.</summary>
        [RelayCommand]
        private void ContinuePanel()
        {
            if (IsLooping) { StopCommand.Execute(null); return; }
            RunLoopCommand.Execute(null);
        }

        /// <summary>Mở cửa sổ chỉnh tool lớn (ảnh lớn + toàn bộ tham số).</summary>
        public void OpenLargeToolWindow(NodeViewModel node)
        {
            if (node == null || IsToolWindowOpen) return;
            Select(node);
            if (Inspector?.HasTool == true) ToolWindowRequested?.Invoke();
            else if (node.Type.HasVisionProEditor) Inspector?.OpenVisionProEditorCommand.Execute(null);
        }

        // ---------------- vùng ảnh: tab Ảnh / Kết quả ----------------

        [ObservableProperty] private bool _isImageTab = true;
        [ObservableProperty] private bool _isResultTreeTab;

        /// <summary>Tab "Kết quả" của vùng ảnh: kết quả mọi node theo thứ tự chạy (nhóm theo node).</summary>
        public ObservableCollection<ResultTreeRow> ResultTree { get; } = new ObservableCollection<ResultTreeRow>();

        private void BuildResultTree()
        {
            ResultTree.Clear();
            var order = _run?.Order ?? FlowGraph.Order(Document);
            var index = 0;
            foreach (var id in order)
            {
                var n = Document.Find(id);
                if (n == null || !Registry.TryGet(n.Type, out var type)) continue;
                NodeResult r = null;
                _run?.Results.TryGetValue(id, out r);
                var st = r?.Status ?? NodeStatus.Idle;
                var ran = st != NodeStatus.Idle && st != NodeStatus.Pending;
                ResultTree.Add(new ResultTreeRow
                {
                    IsGroup = true, NodeId = id, Name = $"{Node(id)?.Index ?? index} {n.Name}", Status = st,
                    Value = ran ? $"{StatusText(st)} · {r.Ms:0.##} ms" : "Chưa chạy",
                });
                index++;
                if (!ran) continue;
                foreach (var p in type.Outputs)
                {
                    if (p.Type == PortType.Flow) continue;
                    ResultTree.Add(new ResultTreeRow { NodeId = id, Name = p.Label, Value = Format(r.Output(p.Id), p.Type), Status = NodeStatus.Idle });
                }
                foreach (var d in r.Details)
                    ResultTree.Add(new ResultTreeRow
                    {
                        NodeId = id, Name = d.Text, Value = d.Ok == null ? "" : d.Ok.Value ? "đạt" : "không đạt",
                        Status = d.Ok == null ? NodeStatus.Idle : d.Ok.Value ? NodeStatus.Ok : NodeStatus.Ng,
                    });
            }
        }

        // ---------------- vùng kết quả: Kết quả hiện tại / Lịch sử / Kiểm tra / Trợ giúp ----------------

        [ObservableProperty] private int _resultTab;
        public bool IsCurrentTab { get => ResultTab == 0; set { if (value) ResultTab = 0; } }
        public bool IsHistoryTab { get => ResultTab == 1; set { if (value) ResultTab = 1; } }
        public bool IsCheckTab { get => ResultTab == 2; set { if (value) ResultTab = 2; } }
        public bool IsHelpTab { get => ResultTab == 3; set { if (value) ResultTab = 3; } }
        partial void OnResultTabChanged(int value)
        {
            OnPropertyChanged(nameof(IsCurrentTab)); OnPropertyChanged(nameof(IsHistoryTab));
            OnPropertyChanged(nameof(IsCheckTab)); OnPropertyChanged(nameof(IsHelpTab));
        }

        /// <summary>Số lỗi + cảnh báo của flow (hiện trên tab "Kiểm tra flow").</summary>
        public bool IsFlowValid => FlowErrors.Count + FlowWarnings.Count == 0;
        public string CheckTabText =>FlowErrors.Count + FlowWarnings.Count == 0 ? "Kiểm tra flow" : $"Kiểm tra flow ({FlowErrors.Count + FlowWarnings.Count})";

        /// <summary>Lịch sử chạy trong editor (mới nhất ở đầu). Bấm một dòng = chạy lại ảnh đó.</summary>
        public ObservableCollection<RunHistoryRow> RunHistory { get; } = new ObservableCollection<RunHistoryRow>();
        private int _runNo;

        private void AddHistory()
        {
            if (_run == null || !_run.IsDone) return;
            var ng = _run.Results.Where(kv => kv.Value.Status == NodeStatus.Ng || kv.Value.Status == NodeStatus.Error)
                                 .Select(kv => Document.Find(kv.Key)?.Name).Where(s => s != null).ToList();
            RunHistory.Insert(0, new RunHistoryRow
            {
                No = ++_runNo, Time = DateTime.Now.ToString("HH:mm:ss.fff"), Image = ImageIndex, Verdict = Verdict, VerdictText = VerdictText,
                Ms = $"{_run.TotalMs:0.##} ms", Detail = ng.Count == 0 ? "Tất cả node đạt" : "NG/lỗi tại: " + string.Join(", ", ng),
            });
            while (RunHistory.Count > 200) RunHistory.RemoveAt(RunHistory.Count - 1);
        }

        [RelayCommand]
        private async System.Threading.Tasks.Task ReplayHistory(RunHistoryRow row)
        {
            if (row == null || IsBusy) return;
            if (row.Image >= 1 && row.Image <= ImageCount && row.Image != ImageIndex) ImageIndex = row.Image;
            await Run();
        }

        public string HelpTitle => SelectedNode == null ? "Hướng dẫn nhanh" : SelectedNode.Type.Label;

        public string HelpText
        {
            get
            {
                var n = SelectedNode;
                if (n == null)
                    return "1. Rê chuột vào nhóm trong hộp công cụ bên trái, kéo tool thả vào khu vực luồng. Bấm vào nhóm để ghim bảng công cụ; bấm đúp tool để thêm sau node đang chọn và tự nối.\n" +
                           "2. Kéo từ cổng ra (bên phải node) sang cổng vào (bên trái node khác) để nối. Thả dây ra nền để chọn nhanh tool hợp kiểu. Alt + bấm cổng để gỡ dây.\n" +
                           "3. Bấm đúp node để mở hộp tham số; vẽ / sửa ROI trực tiếp trên khung ảnh bên phải.\n" +
                           "4. F5 chạy một lần, F10 chạy từng node, F9 breakpoint, Esc dừng. Ctrl+S lưu nháp, Kích hoạt để đưa bản nháp vào sản xuất.";
                var t = n.Type;
                var ins = t.Inputs.Count == 0 ? "—" : string.Join(", ", t.Inputs.Select(p => $"{p.Label} ({PortTypes.Label(p.Type)})"));
                var outs = t.Outputs.Count == 0 ? "—" : string.Join(", ", t.Outputs.Select(p => $"{p.Label} ({PortTypes.Label(p.Type)})"));
                return $"Nhóm: {t.Category}   ·   Tool: {t.ToolName}\n\nĐầu vào: {ins}\nĐầu ra: {outs}\n\n" +
                       (t.HasVisionProEditor
                           ? "Bấm đúp node để chỉnh tham số ngay trong app. Tham số hiếm dùng: hộp tham số › \"Nâng cao (editor VisionPro)…\"."
                           : "Bấm đúp node để mở hộp tham số.");
            }
        }
    }

    /// <summary>Màu + icon của từng nhóm tool (giống demo).</summary>
    public static class ToolCategories
    {
        private static readonly string[] Known = { "Nguồn ảnh", "Định vị", "Đo lường", "Phát hiện", "Nhận dạng", "Xử lý ảnh", "Logic", "Kết quả & I/O", "Tương thích" };

        public static int Order(string category)
        {
            var i = Array.IndexOf(Known, category);
            return i < 0 ? Known.Length : i;
        }

        public static string Icon(string category)
        {
            switch (category)
            {
                case "Nguồn ảnh": return "camera";
                case "Định vị": return "locate";
                case "Đo lường": return "ruler";
                case "Phát hiện": return "blob";
                case "Nhận dạng": return "recog";
                case "Xử lý ảnh": return "image";
                case "Logic": return "logic";
                case "Kết quả & I/O": return "send";
                case "Tương thích": return "layers";
                default: return "dot";
            }
        }

        public static Brush Color(string category)
        {
            string hex;
            switch (category)
            {
                case "Nguồn ảnh": hex = "#4FC3F7"; break;
                case "Định vị": hex = "#FFB74D"; break;
                case "Đo lường": hex = "#81C784"; break;
                case "Phát hiện": hex = "#EF5350"; break;
                case "Nhận dạng": hex = "#CE93D8"; break;
                case "Xử lý ảnh": hex = "#90A4AE"; break;
                case "Logic": hex = "#F48FB1"; break;
                case "Kết quả & I/O": hex = "#9FA8DA"; break;
                case "Tương thích": hex = "#BCAAA4"; break;
                default: hex = "#9E9E9E"; break;
            }
            var b = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }
    }

    public sealed class ToolGroup
    {
        public ToolGroup(string name, IReadOnlyList<ToolItem> tools) { Name = name; Tools = tools; Icon = ToolCategories.Icon(name); Color = ToolCategories.Color(name); }
        public string Name { get; }
        /// <summary>Nhãn ngắn dưới icon nhóm (cột hộp công cụ hẹp).</summary>
        public string ShortName => Name == "Kết quả & I/O" ? "Kết quả\nI/O" : Name;
        public string Icon { get; }
        public Brush Color { get; }
        public IReadOnlyList<ToolItem> Tools { get; }
    }

    public sealed class ResultTreeRow
    {
        public bool IsGroup { get; set; }
        public string NodeId { get; set; }
        public string Name { get; set; }
        public string Value { get; set; }
        public NodeStatus Status { get; set; }
    }

    public sealed class RunHistoryRow
    {
        public int No { get; set; }
        public string Time { get; set; }
        public int Image { get; set; }
        public FlowVerdict Verdict { get; set; }
        public string VerdictText { get; set; }
        public string Ms { get; set; }
        public string Detail { get; set; }
    }
}
