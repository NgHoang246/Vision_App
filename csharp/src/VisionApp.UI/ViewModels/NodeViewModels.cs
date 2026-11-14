using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Node trên canvas. Bọc <see cref="FlowNode"/>; vị trí ghi thẳng vào model.</summary>
    public sealed partial class NodeViewModel : ObservableObject
    {
        private readonly FlowEditorViewModel _editor;

        public NodeViewModel(FlowEditorViewModel editor, FlowNode model, NodeType type)
        {
            _editor = editor; Model = model; Type = type;
            foreach (var p in type.Inputs) Inputs.Add(new ConnectorViewModel(this, p, true));
            foreach (var p in type.Outputs) Outputs.Add(new ConnectorViewModel(this, p, false));
            _summary = type.Describe(model);
        }

        public FlowNode Model { get; }
        public NodeType Type { get; }
        public string Id => Model.Id;
        public string Icon => Type.Icon;
        public string TypeLine => $"{Type.Label} · {Type.ToolName}";
        /// <summary>Số thứ tự module (như VisionMaster: "0 Camera", "1 PatMax"…).</summary>
        public int Index { get; set; }
        /// <summary>Màu nhóm tool (icon trên node khi chưa chạy).</summary>
        public System.Windows.Media.Brush CategoryColor => ToolCategories.Color(Type.Category);
        public bool IsResultNode => Model.Type == "result";
        public string ResultText => IsResultNode ? (ResultNode.IsNg(Model) ? "NG" : "OK") : null;
        public ObservableCollection<ConnectorViewModel> Inputs { get; } = new ObservableCollection<ConnectorViewModel>();
        public ObservableCollection<ConnectorViewModel> Outputs { get; } = new ObservableCollection<ConnectorViewModel>();

        public string Name
        {
            get => Model.Name;
            set { if (Model.Name != value) { Model.Name = value; OnPropertyChanged(); _editor.MarkDirty(false); } }
        }

        public Point Location
        {
            get => new Point(Model.X, Model.Y);
            set
            {
                if (Math.Abs(Model.X - value.X) < 0.01 && Math.Abs(Model.Y - value.Y) < 0.01) return;
                Model.X = value.X; Model.Y = value.Y; OnPropertyChanged();
                _editor.MarkDirty(false);
            }
        }

        [ObservableProperty] private bool _isSelected;
        partial void OnIsSelectedChanged(bool value) => _editor.OnSelectionChanged();

        [ObservableProperty] private NodeStatus _status = NodeStatus.Idle;
        [ObservableProperty] private string _badge = "";
        [ObservableProperty] private string _summary;

        public bool IsBreakpoint
        {
            get => Model.Breakpoint;
            set { Model.Breakpoint = value; OnPropertyChanged(); }
        }

        public bool IsDisabled
        {
            get => Model.Disabled;
            set { if (Model.Disabled == value) return; _editor.PushUndo(); Model.Disabled = value; OnPropertyChanged(); _editor.MarkDirty(true); }
        }

        /// <summary>Cập nhật trạng thái hiển thị từ kết quả chạy (null = chưa chạy).</summary>
        public void Apply(NodeResult r, bool running = false)
        {
            if (running) { Status = NodeStatus.Running; Badge = "đang chạy"; return; }
            if (r == null || r.Status == NodeStatus.Pending || r.Status == NodeStatus.Idle)
            {
                Status = NodeStatus.Idle; Badge = ""; Summary = Type.Describe(Model);
                return;
            }
            Status = r.Status;
            string mark;
            switch (r.Status)
            {
                case NodeStatus.Ok: mark = "✔"; break;
                case NodeStatus.Ng: mark = "✘"; break;
                case NodeStatus.Error: mark = "! lỗi"; break;
                case NodeStatus.Skipped: mark = "–"; break;
                default: mark = "tắt"; break;
            }
            Badge = r.Status == NodeStatus.Ok || r.Status == NodeStatus.Ng ? $"{mark} {r.Ms:0.#} ms" : mark;
            Summary = string.IsNullOrEmpty(r.Summary) ? Type.Describe(Model) : r.Summary;
        }

        public void RefreshDescription()
        {
            if (Status == NodeStatus.Idle) Summary = Type.Describe(Model);
            OnPropertyChanged(nameof(ResultText));
        }

        public ConnectorViewModel Connector(string portId, bool input) =>
            (input ? Inputs : Outputs).FirstOrDefault(c => c.Spec.Id == portId);

        // ---------- menu chuột phải trên node ----------

        public bool HasVisionProEditor => Type.HasVisionProEditor;
        public string DisableMenuText => IsDisabled ? "Bật lại node" : "Tắt node (bỏ qua khi chạy)";
        public string BreakpointMenuText => IsBreakpoint ? "Bỏ breakpoint" : "Đặt breakpoint";

        /// <summary>Bấm phải vào node chưa chọn → chỉ chọn node đó; node đã nằm trong vùng chọn → giữ nguyên (nhân bản / xóa cả nhóm).</summary>
        private void Focus() { if (!IsSelected) _editor.Select(this); }

        [RelayCommand] private async System.Threading.Tasks.Task RunToHere() { _editor.Select(this); await _editor.RunToSelectedCommand.ExecuteAsync(null); }
        [RelayCommand] private void ToggleBreakpointHere() { IsBreakpoint = !IsBreakpoint; OnPropertyChanged(nameof(BreakpointMenuText)); _editor.Message = (IsBreakpoint ? "Đặt" : "Bỏ") + $" breakpoint tại \"{Name}\""; }
        [RelayCommand] private void ToggleDisabled() { IsDisabled = !IsDisabled; OnPropertyChanged(nameof(DisableMenuText)); _editor.Message = (IsDisabled ? "Tắt" : "Bật") + $" node \"{Name}\""; }
        [RelayCommand] private void DuplicateHere() { Focus(); _editor.DuplicateCommand.Execute(null); }
        [RelayCommand] private void DeleteHere() { Focus(); _editor.DeleteSelectionCommand.Execute(null); }
        [RelayCommand] private void OpenToolWindow() => _editor.OpenToolWindow(this);
        [RelayCommand] private void OpenToolEditor() { _editor.Select(this); _editor.Inspector?.OpenVisionProEditorCommand.Execute(null); }
        [RelayCommand]
        private void Rename()
        {
            var name = Views.PromptWindow.Ask("Đổi tên node", "Tên mới", Name, null,
                t => string.IsNullOrWhiteSpace(t) ? (false, "Tên không được trống") : (true, null));
            if (name == null || name.Trim() == Name) return;
            _editor.PushUndo();
            Name = name.Trim();
            _editor.MarkDirty(false);
        }
    }

    /// <summary>Cổng vào/ra. Nodify ghi vị trí neo (Anchor) để vẽ dây.</summary>
    public sealed partial class ConnectorViewModel : ObservableObject
    {
        public ConnectorViewModel(NodeViewModel node, PortSpec spec, bool isInput)
        {
            Node = node; Spec = spec; IsInput = isInput;
        }

        public NodeViewModel Node { get; }
        public PortSpec Spec { get; }
        public bool IsInput { get; }
        public string Label => Spec.Optional ? Spec.Label + " ?" : Spec.Label;
        public PortType PortType => Spec.Type;
        public string Tip => $"{Spec.Label} · {PortTypes.Label(Spec.Type)}";

        [ObservableProperty] private Point _anchor;
        [ObservableProperty] private bool _isConnected;
    }

    public enum WireState { Idle, Active, Dead }

    public sealed partial class ConnectionViewModel : ObservableObject
    {
        public ConnectionViewModel(FlowLink link, ConnectorViewModel output, ConnectorViewModel input)
        {
            Link = link; Output = output; Input = input;
        }

        public FlowLink Link { get; }
        public ConnectorViewModel Output { get; }
        public ConnectorViewModel Input { get; }
        public PortType PortType => Output.Spec.Type;

        [ObservableProperty] private WireState _state = WireState.Idle;
        [ObservableProperty] private string _valueTip = "";

        public double Opacity => State == WireState.Dead ? 0.2 : State == WireState.Idle ? 0.6 : 1.0;
        partial void OnStateChanged(WireState value) => OnPropertyChanged(nameof(Opacity));
    }

    /// <summary>Dây đang kéo. Nodify gọi Start khi bắt đầu kéo, Finish khi thả lên một cổng (hoặc ra nền).</summary>
    public sealed partial class PendingConnectionViewModel : ObservableObject
    {
        private readonly FlowEditorViewModel _editor;

        public PendingConnectionViewModel(FlowEditorViewModel editor)
        {
            _editor = editor;
            StartCommand = new RelayCommand<ConnectorViewModel>(c => Source = c);
            FinishCommand = new RelayCommand<object>(target =>
            {
                var src = Source;
                Source = null;
                if (src == null) return;
                if (target is ConnectorViewModel c) _editor.TryConnect(src, c);
                else if (target is NodeViewModel n && n != src.Node) _editor.ConnectToNode(src, n);
                // Thả ra nền trống → mở danh sách tool hợp kiểu, chọn là thêm node và nối luôn
                else if (!(target is NodeViewModel)) _editor.RequestQuickAdd(src, TargetAnchor);
            });
        }

        [ObservableProperty] private ConnectorViewModel _source;
        /// <summary>Điểm thả dây (tọa độ canvas), Nodify ghi qua TargetAnchor.</summary>
        [ObservableProperty] private Point _targetAnchor;
        public ICommand StartCommand { get; }
        public ICommand FinishCommand { get; }
    }
}
