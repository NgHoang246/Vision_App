using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Serialization;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Flow editor của một camera (màn S4). Hành vi theo Plan.md mục 10.12.</summary>
    public sealed partial class FlowEditorViewModel : ObservableObject
    {
        private readonly FlowEngine _engine;
        private readonly Stack<string> _undo = new Stack<string>();
        private readonly Stack<string> _redo = new Stack<string>();
        private FlowRun _run;
        private bool _stopRequested;
        private bool _rebuilding;

        public FlowEditorViewModel(string cameraId, string cameraName, FlowEngine engine, FlowDocument doc)
        {
            CameraId = cameraId; CameraName = cameraName; _engine = engine; Document = doc;
            PendingConnection = new PendingConnectionViewModel(this);

            var tools = engine.Registry.All.Select(t => new ToolItem(t)).ToList();
            Tools = CollectionViewSource.GetDefaultView(tools);
            Tools.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ToolItem.Category)));
            Tools.Filter = o => string.IsNullOrWhiteSpace(SearchText) ||
                                ((ToolItem)o).SearchText.IndexOf(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) >= 0;

            Rebuild();
            Validate();
        }

        public string CameraId { get; }
        public string CameraName { get; }
        public FlowDocument Document { get; private set; }
        public FlowEngine Engine => _engine;
        public NodeRegistry Registry => _engine.Registry;
        public IList<GlobalVariable> Globals => _engine.Globals;

        public ObservableCollection<NodeViewModel> Nodes { get; } = new ObservableCollection<NodeViewModel>();
        public ObservableCollection<ConnectionViewModel> Connections { get; } = new ObservableCollection<ConnectionViewModel>();
        public PendingConnectionViewModel PendingConnection { get; }
        public ICollectionView Tools { get; }
        public ObservableCollection<ResultRow> Results { get; } = new ObservableCollection<ResultRow>();
        public ObservableCollection<string> FlowErrors { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> FlowWarnings { get; } = new ObservableCollection<string>();

        [ObservableProperty] private string _searchText = "";
        partial void OnSearchTextChanged(string value) => Tools.Refresh();

        [ObservableProperty] private InspectorViewModel _inspector;
        [ObservableProperty] private NodeViewModel _selectedNode;
        [ObservableProperty] private IReadOnlyList<OverlayGraphic> _graphics = Array.Empty<OverlayGraphic>();
        [ObservableProperty] private string _imageCaption = "";
        [ObservableProperty] private FlowVerdict _verdict = FlowVerdict.None;
        [ObservableProperty] private string _verdictText = "—";
        [ObservableProperty] private string _totalText = "Chưa chạy";
        [ObservableProperty] private string _message = "";
        [ObservableProperty] private bool _isDirty;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private bool _isLooping;
        [ObservableProperty] private int _imageIndex = 12;
        [ObservableProperty] private bool _isPaused;

        [ObservableProperty] private IFrameSource _frameSource = new SimulatedFrameSource();
        private FrameInput _frame;

        /// <summary>Ảnh thử hiện tại (đọc một lần cho mỗi chỉ số ảnh).</summary>
        public FrameInput Frame => _frame ?? (_frame = FrameSource.Get(ImageIndex));
        public int ImageCount => FrameSource.Count;
        public string SourceName => FrameSource.Name;

        /// <summary>
        /// Ảnh hiển thị ở khung ẢNH: ảnh do node "Ảnh từ file" đọc (của node đang chọn hoặc phía trước nó) nếu flow có,
        /// ngược lại là ảnh thử.
        /// </summary>
        public FrameInput DisplayFrame
        {
            get
            {
                if (_run == null) return Frame;
                System.Collections.Generic.IEnumerable<string> among = null;
                if (SelectedNode != null)
                {
                    var up = FlowGraph.Ancestors(Document, SelectedNode.Id);
                    up.Add(SelectedNode.Id);
                    among = up;
                }
                return ImageFileNode.FrameOf(Document, _run.Results, among)
                       ?? (among == null || SelectedNode.Type.Key == "camera" ? null : ImageFileNode.FrameOf(Document, _run.Results))
                       ?? Frame;
            }
        }

        private FrameInput _shownFrame;
        private System.Windows.Media.Imaging.BitmapSource _shownSource;

        /// <summary>Báo khung ảnh vẽ lại khi ảnh hiển thị đổi (sau khi chạy / chọn node khác).</summary>
        private void RefreshDisplay()
        {
            if (ReferenceEquals(_shownFrame, DisplayFrame)) return;
            OnPropertyChanged(nameof(DisplayFrame)); OnPropertyChanged(nameof(ImageSource));
        }

        /// <summary>Ảnh thật dạng BitmapSource cho VisionImageView; null với ảnh giả lập.</summary>
        public System.Windows.Media.Imaging.BitmapSource ImageSource
        {
            get
            {
                var frame = DisplayFrame;
                if (ReferenceEquals(frame, _shownFrame) && _shownSource != null) return _shownSource;
                _shownFrame = frame;
                _shownSource = ToSource(frame);
                return _shownSource;
            }
        }

        private static System.Windows.Media.Imaging.BitmapSource ToSource(FrameInput frame) => ToBitmapSource(frame);

        /// <summary>Ảnh của FrameInput (ICogImage…) → BitmapSource để hiển thị; null với ảnh giả lập.</summary>
        public static System.Windows.Media.Imaging.BitmapSource ToBitmapSource(FrameInput frame)
        {
            {
                var bmp = FrameImaging.ToBitmap?.Invoke(frame?.Image);
                if (bmp == null) return null;
                using (bmp)
                {
                    var h = bmp.GetHbitmap();
                    try
                    {
                        var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty,
                            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        return src;
                    }
                    finally { DeleteObject(h); }
                }
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        partial void OnImageIndexChanged(int value) => FrameChanged();
        partial void OnFrameSourceChanged(IFrameSource value)
        {
            OnPropertyChanged(nameof(ImageCount)); OnPropertyChanged(nameof(SourceName));
            if (ImageIndex != 1) ImageIndex = 1; else FrameChanged();
        }

        private void FrameChanged()
        {
            _frame = null; _shownFrame = null; _shownSource = null;
            OnPropertyChanged(nameof(Frame)); OnPropertyChanged(nameof(DisplayFrame)); OnPropertyChanged(nameof(ImageSource));
            _run = null; IsPaused = false; // không dừng chế độ chạy liên tục
            ApplyResults();
            OnSelectionChanged();
        }
        public string RunLabel => IsPaused ? "▶ Chạy tiếp" : "▶ Chạy 1 lần";
        partial void OnIsPausedChanged(bool value) => OnPropertyChanged(nameof(RunLabel));

        // ---------------- build / undo ----------------

        public void Rebuild()
        {
            _rebuilding = true;
            var selected = new HashSet<string>(Nodes.Where(n => n.IsSelected).Select(n => n.Id));
            Nodes.Clear();
            foreach (var n in Document.Nodes)
            {
                if (!Registry.TryGet(n.Type, out var type)) continue;
                var vm = new NodeViewModel(this, n, type) { Index = Nodes.Count };
                vm.IsSelected = selected.Contains(n.Id);
                Nodes.Add(vm);
            }
            RebuildConnections();
            _rebuilding = false;
            ApplyResults();
            OnSelectionChanged();
        }

        private void RebuildConnections()
        {
            Connections.Clear();
            foreach (var c in Nodes.SelectMany(n => n.Inputs.Concat(n.Outputs))) c.IsConnected = false;
            foreach (var l in Document.Links)
            {
                var a = Node(l.FromNode)?.Connector(l.FromPort, false);
                var b = Node(l.ToNode)?.Connector(l.ToPort, true);
                if (a == null || b == null) continue;
                a.IsConnected = b.IsConnected = true;
                Connections.Add(new ConnectionViewModel(l, a, b));
            }
            UpdateWires();
        }

        public NodeViewModel Node(string id) => Nodes.FirstOrDefault(n => n.Id == id);

        public void PushUndo()
        {
            _undo.Push(FlowSerializer.ToJson(Document));
            if (_undo.Count > 80) { var keep = _undo.Take(80).Reverse().ToList(); _undo.Clear(); foreach (var s in keep) _undo.Push(s); }
            _redo.Clear();
            UndoCommand.NotifyCanExecuteChanged(); RedoCommand.NotifyCanExecuteChanged();
        }

        [RelayCommand(CanExecute = nameof(CanUndo))]
        private void Undo() { _redo.Push(FlowSerializer.ToJson(Document)); Restore(_undo.Pop()); }
        private bool CanUndo() => _undo.Count > 0;

        [RelayCommand(CanExecute = nameof(CanRedo))]
        private void Redo() { _undo.Push(FlowSerializer.ToJson(Document)); Restore(_redo.Pop()); }
        private bool CanRedo() => _redo.Count > 0;

        private void Restore(string json)
        {
            Document = FlowSerializer.FromJson(json);
            InvalidateRun();
            Rebuild();
            MarkDirty(true);
            UndoCommand.NotifyCanExecuteChanged(); RedoCommand.NotifyCanExecuteChanged();
        }

        public void MarkDirty(bool invalidateRun)
        {
            if (_rebuilding) return;
            IsDirty = true;
            if (invalidateRun) { InvalidateRun(); LastCompare = null; }
            Validate();
            OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(IsActiveClean));
        }

        private void InvalidateRun()
        {
            if (IsBusy) _stopRequested = true;
            IsLooping = false;
            _run = null;
            IsPaused = false;
        }

        private void Validate()
        {
            var rep = FlowValidator.Validate(Document, Registry);
            FlowErrors.Clear(); foreach (var e in rep.Errors) FlowErrors.Add(e);
            FlowWarnings.Clear(); foreach (var w in rep.Warnings) FlowWarnings.Add(w);
            OnPropertyChanged(nameof(CheckTabText)); OnPropertyChanged(nameof(IsFlowValid));
        }

        public string BindingLabel(ParamBinding b)
        {
            if (b.Kind != BindingKind.NodeOutput) return NodeType.BindingLabel(b, Document);
            var n = Document.Find(b.Node);
            if (n == null) return "(node đã xóa)";
            var port = Registry.Get(n.Type).Output(b.Port);
            return $"{n.Name}.{port?.Label ?? b.Port}";
        }

        public static string Format(object v, PortType t)
        {
            if (v == null) return "chưa có dữ liệu";
            switch (t)
            {
                case PortType.Image: return v is FrameInput f ? $"Ảnh {f.Width}×{f.Height}" : "Ảnh";
                case PortType.List: return v is System.Collections.ICollection c ? $"{c.Count} phần tử" : "Danh sách";
                case PortType.Flow: return v is bool fb && fb ? "nhánh này chạy" : "nhánh này không chạy";
                case PortType.Bool: return v is bool b && b ? "đúng" : "sai";
                case PortType.Pose:
                    // Pose VisionPro (CogTransform2DLinear): đọc qua reflection để UI không phụ thuộc Cognex
                    var pt = v.GetType();
                    var tx = pt.GetProperty("TranslationX"); var ty = pt.GetProperty("TranslationY"); var rot = pt.GetProperty("Rotation");
                    if (tx == null || ty == null) return v.ToString();
                    return string.Format(CultureInfo.InvariantCulture, "X {0:0.00} · Y {1:0.00}{2}", tx.GetValue(v), ty.GetValue(v),
                        rot == null ? "" : string.Format(CultureInfo.InvariantCulture, " · {0:0.00}°", Convert.ToDouble(rot.GetValue(v)) * 180 / Math.PI));
                case PortType.Number:
                    var d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    return d == Math.Floor(d) ? d.ToString("0", CultureInfo.InvariantCulture) : d.ToString("0.000", CultureInfo.InvariantCulture);
                default: return v.ToString();
            }
        }
    }

    public sealed class ToolItem
    {
        public ToolItem(NodeType t) { Key = t.Key; Label = t.Label; Icon = t.Icon; ToolName = t.ToolName; Category = t.Category; }
        public string Key { get; }
        public string Label { get; }
        public string Icon { get; }
        public string ToolName { get; }
        public string Category { get; }
        public string SearchText => Label + " " + ToolName;
    }

    public sealed class ResultRow
    {
        public string NodeId { get; set; }
        public string Name { get; set; }
        public string TypeLabel { get; set; }
        public NodeStatus Status { get; set; }
        public string StatusText { get; set; }
        public string MsText { get; set; }
        public string Summary { get; set; }
    }
}
