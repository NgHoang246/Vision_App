using System;
using System.Collections.Generic;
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
    /// <summary>Panel tham số của node đang chọn: đầu vào, tham số (có 🔗), điều kiện, kết quả lần chạy cuối.</summary>
    public sealed class InspectorViewModel : ObservableObject
    {
        private readonly FlowEditorViewModel _editor;

        public InspectorViewModel(FlowEditorViewModel editor, NodeViewModel node, NodeResult last)
        {
            _editor = editor; Node = node;
            var d = editor.Document;
            foreach (var p in node.Type.Inputs)
            {
                var l = d.LinkInto(node.Id, p.Id);
                var src = l == null ? null : d.Find(l.FromNode);
                var srcPort = src == null ? null : editor.Registry.Get(src.Type).Output(l.FromPort);
                Inputs.Add(new InputInfo(p, src == null ? (p.Optional || node.Model.Type == "condition" ? "Không nối" : "Chưa nối") : $"🔗 {src.Name}.{srcPort?.Label}", src == null && !p.Optional && node.Model.Type != "condition"));
            }
            var all = node.Type.Params.Select(p => new ParamViewModel(editor, node, p)).ToList();
            Tool = CreateToolSettings(editor, node, all);
            // Có panel cài đặt tool: tham số tool hiện ở panel (kèm 🔗); ở đây chỉ còn tiêu chí của app
            foreach (var p in all.Where(p => Tool == null || !p.Spec.ToolOwned)) Params.Add(p);
            if (IsCondition)
            {
                foreach (var r in node.Model.Rules) Rules.Add(new RuleViewModel(this, r));
                AddRuleCommand = new RelayCommand(() =>
                {
                    _editor.PushUndo();
                    var r = new ConditionRule { Source = "A", Op = CompareOp.Greater, A = "0" };
                    node.Model.Rules.Add(r); Rules.Add(new RuleViewModel(this, r)); Changed();
                });
            }
            ShowLast(last);
            OpenVisionProEditorCommand = new RelayCommand(() =>
            {
                Tool?.Flush(rerun: false);
                if (AppServices.OpenToolEditor != null)
                {
                    // Editor nhận đúng ảnh / ROI / Pose mà node sẽ xử lý (đã qua Fixture, Màu → xám…), không phải ảnh camera gốc
                    System.Collections.Generic.IDictionary<string, object> inputs = null;
                    try { inputs = editor.InputsForEditor(node.Id); } catch (Exception ex) { editor.Message = "Không chạy được các node phía trước: " + ex.Message; }
                    if (AppServices.OpenToolEditor(editor.Document, node.Model, editor.DisplayFrame, inputs))
                    {
                        Tool?.Refresh(inputs);
                        editor.MarkDirty(true);
                        // Chạy lại trên đúng ảnh đang xem (lệnh Chạy thường sẽ sang ảnh kế tiếp của node "Ảnh từ file" chế độ thư mục)
                        if (!editor.IsBusy) editor.RerunNow();
                        editor.Message = $"Đã lưu cấu hình VisionPro của \"{node.Name}\" · " + editor.Message;
                        return;
                    }
                }
                MessageBox.Show(
                    $"Cần VisionPro 9.0 để mở {EditorName(node.Type.ToolName)} (train pattern, vẽ ROI, chỉnh tham số nâng cao). Đang chạy node giả lập — xem csharp/README.md.",
                    node.Name, MessageBoxButton.OK, MessageBoxImage.Information);
            });
        }

        /// <summary>
        /// Panel cài đặt tool trong app (null: node giả lập / không có tool). Đọc ảnh vào của node (chạy các node phía trước nếu cần)
        /// để vẽ ROI đúng hệ tọa độ. Tham số cũ trong flow JSON được chuyển vào tool ở đây.
        /// </summary>
        private static ToolSettingsViewModel CreateToolSettings(FlowEditorViewModel editor, NodeViewModel node, IReadOnlyList<ParamViewModel> all)
        {
            if (AppServices.ToolSettings == null || !node.Type.HasVisionProEditor) return null;
            IDictionary<string, object> inputs = null;
            try { inputs = editor.InputsForEditor(node.Id); } catch { /* chưa chạy được các node phía trước: vẫn sửa tham số được */ }
            Flow.Settings.ToolSettings settings;
            try { settings = AppServices.ToolSettings(editor.Document, node.Model, inputs); }
            catch (Exception ex) { editor.Message = $"Không đọc được cấu hình tool \"{node.Name}\": {ex.Message}"; return null; }
            if (settings == null) return null;
            if (settings.MigratedLegacy)
            {
                editor.MarkDirty(false);
                node.RefreshDescription();
                editor.Message = $"\"{node.Name}\": tham số cũ đã chuyển vào tool · từ giờ chỉnh trong hộp tham số (bấm đúp node)";
            }
            return new ToolSettingsViewModel(editor, node, settings, all);
        }

        /// <summary>Cùng node sau lần chạy mới: cập nhật kết quả và ảnh vào, giữ nguyên panel (không mất thao tác đang kéo).</summary>
        public void Refresh(NodeResult last, IDictionary<string, object> inputs)
        {
            Outputs.Clear(); Details.Clear();
            LastSummary = "Chưa chạy. Nhấn F5 để chạy flow trên ảnh thử.";
            ShowLast(last);
            Tool?.Refresh(inputs);
        }

        private void ShowLast(NodeResult last)
        {
            if (last == null || last.Status == NodeStatus.Pending) return;
            foreach (var o in Node.Type.Outputs)
                Outputs.Add(new KeyValuePair<string, string>(o.Label, FlowEditorViewModel.Format(last.Output(o.Id), o.Type)));
            foreach (var dl in last.Details)
                Details.Add(new KeyValuePair<string, string>(dl.Ok == null ? "—" : dl.Ok.Value ? "✔" : "✘", dl.Text));
            LastSummary = $"{last.Summary} · {last.Ms:0.#} ms";
        }

        public ToolSettingsViewModel Tool { get; }
        /// <summary>Nút mở cửa sổ chỉnh tool (ẩn khi panel đang nằm trong chính cửa sổ đó).</summary>
        public bool CanOpenToolWindow => HasTool && !_editor.IsToolWindowOpen;
        public ICommand OpenToolWindowCommand => new RelayCommand(() => _editor.OpenLargeToolWindow(Node));
        public bool HasTool => Tool != null;
        public string EditorButtonText => HasTool ? "Nâng cao (editor VisionPro)…" : "Mở editor VisionPro đầy đủ…";

        public NodeViewModel Node { get; }
        public string TypeLine => Node.TypeLine;
        public bool IsCondition => Node.Model.Type == "condition";
        public bool HasParams => !IsCondition && Params.Count > 0;
        public bool HasVisionProEditor => Node.Type.HasVisionProEditor;
        private string _lastSummary = "Chưa chạy. Nhấn F5 để chạy flow trên ảnh thử.";
        public string LastSummary { get => _lastSummary; private set => SetProperty(ref _lastSummary, value); }
        public ObservableCollection<InputInfo> Inputs { get; } = new ObservableCollection<InputInfo>();
        public ObservableCollection<ParamViewModel> Params { get; } = new ObservableCollection<ParamViewModel>();
        public ObservableCollection<RuleViewModel> Rules { get; } = new ObservableCollection<RuleViewModel>();
        public ObservableCollection<KeyValuePair<string, string>> Outputs { get; } = new ObservableCollection<KeyValuePair<string, string>>();
        public ObservableCollection<KeyValuePair<string, string>> Details { get; } = new ObservableCollection<KeyValuePair<string, string>>();
        public ICommand AddRuleCommand { get; }
        public ICommand OpenVisionProEditorCommand { get; }

        public IReadOnlyList<string> Sources { get; } = new[] { "A", "B", "C" };
        public IReadOnlyList<CompareOp> Ops { get; } = (CompareOp[])Enum.GetValues(typeof(CompareOp));
        public IReadOnlyList<JoinMode> Joins { get; } = new[] { JoinMode.And, JoinMode.Or };

        public JoinMode Join
        {
            get => Node.Model.Join;
            set { if (Node.Model.Join == value) return; _editor.PushUndo(); Node.Model.Join = value; Changed(); }
        }

        internal void Changed()
        {
            _editor.MarkDirty(true);
            Node.RefreshDescription();
        }

        internal void Remove(RuleViewModel r)
        {
            _editor.PushUndo();
            Node.Model.Rules.Remove(r.Model);
            Rules.Remove(r);
            Changed();
        }

        internal FlowEditorViewModel Editor => _editor;

        private static string EditorName(string tool) =>
            tool == "CogToolBlock" ? "CogToolBlockEditV2" : (tool.EndsWith("Tool") ? tool.Substring(0, tool.Length - 4) : tool) + "EditV2";

        public sealed class InputInfo
        {
            public InputInfo(PortSpec spec, string source, bool missing) { Spec = spec; Source = source; Missing = missing; }
            public PortSpec Spec { get; }
            public string Label => Spec.Label;
            public PortType PortType => Spec.Type;
            public string Source { get; }
            public bool Missing { get; }
        }
    }

    /// <summary>Một tham số. Liên kết 🔗: hằng số / output node phía trước cùng kiểu / biến toàn cục.</summary>
    public sealed partial class ParamViewModel : ObservableObject
    {
        private readonly FlowEditorViewModel _editor;
        private readonly NodeViewModel _node;

        public ParamViewModel(FlowEditorViewModel editor, NodeViewModel node, ParamSpec spec)
        {
            _editor = editor; _node = node; Spec = spec;
            UnbindCommand = new RelayCommand(() => SetBinding(null));
            BuildLinkOptions();
        }

        public ParamSpec Spec { get; }
        public string Label => Spec.Label;
        public string Unit => Spec.Unit;
        public bool IsChoice => Spec.Kind == ParamKind.Choice;
        public bool IsTextLike => !IsChoice && !IsBound;
        public bool CanBind => Spec.Bindable;
        public IReadOnlyList<string> Options => Spec.Options;
        public bool IsBound => _node.Model.Bindings.ContainsKey(Spec.Id);
        public string BindingLabel => IsBound ? "🔗 " + _editor.BindingLabel(_node.Model.Bindings[Spec.Id]) : "";
        public ObservableCollection<LinkOption> LinkOptions { get; } = new ObservableCollection<LinkOption>();
        public ICommand UnbindCommand { get; }
        public bool CanBrowse => !string.IsNullOrEmpty(Spec.Browse) && !IsBound;
        private bool BrowseFolder => Spec.Browse == "folder"
            || (Spec.Browse == "image" && _node.Model.Params.TryGetValue("src", out var src) && src == ImageFileNode.SrcFolder);
        public string BrowseTip => BrowseFolder ? "Chọn thư mục…" : "Chọn file…";

        /// <summary>Nút "…": chọn file / thư mục rồi ghi vào tham số.</summary>
        [RelayCommand]
        private void Browse()
        {
            var current = (Value ?? "").Trim().Trim('"');
            if (BrowseFolder)
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = Label, SelectedPath = System.IO.Directory.Exists(current) ? current : "" })
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) Value = dlg.SelectedPath;
                return;
            }
            var filter = Spec.Browse == "image"
                ? "Ảnh (*.bmp;*.png;*.jpg;*.tif;*.idb;*.cdb)|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.idb;*.cdb|Tất cả|*.*"
                : Spec.Browse.StartsWith("file:") ? Spec.Browse.Substring(5) + "|Tất cả|*.*" : "Tất cả|*.*";
            var f = new Microsoft.Win32.OpenFileDialog { Filter = filter, Title = Label };
            try { if (System.IO.File.Exists(current)) { f.InitialDirectory = System.IO.Path.GetDirectoryName(current); f.FileName = System.IO.Path.GetFileName(current); } } catch { }
            if (f.ShowDialog() == true) Value = f.FileName;
        }

        public string Value
        {
            get => _node.Model.Params.TryGetValue(Spec.Id, out var v) ? v : Spec.Default;
            set
            {
                if (Value == value) return;
                _editor.PushUndo();
                _node.Model.Params[Spec.Id] = value;
                OnPropertyChanged();
                _editor.MarkDirty(true);
                _node.RefreshDescription();
            }
        }

        private void BuildLinkOptions()
        {
            if (!CanBind) return;
            var want = Spec.ValueType;
            var d = _editor.Document;
            LinkOptions.Add(new LinkOption("Hằng số (bỏ liên kết)", () => SetBinding(null)));
            foreach (var id in Flow.Engine.FlowGraph.Ancestors(d, _node.Id))
            {
                var n = d.Find(id);
                foreach (var o in _editor.Registry.Get(n.Type).Outputs.Where(o => o.Type == want))
                    LinkOptions.Add(new LinkOption($"{n.Name}.{o.Label}", () => SetBinding(new ParamBinding { Kind = BindingKind.NodeOutput, Node = n.Id, Port = o.Id })));
            }
            foreach (var g in _editor.Globals.Where(g => g.Type == want))
                LinkOptions.Add(new LinkOption($"Var.{g.Name} = {g.Value}", () => SetBinding(new ParamBinding { Kind = BindingKind.Global, Global = g.Name })));
            if (want == PortType.Number)
                LinkOptions.Add(new LinkOption("Biểu thức…", AskExpression));
        }

        /// <summary>Liên kết 🔗 bằng biểu thức số trên biến toàn cục, vd "Var.NguongXuoc * 1.1" (xem trước giá trị khi gõ).</summary>
        private void AskExpression()
        {
            _node.Model.Bindings.TryGetValue(Spec.Id, out var cur);
            var start = cur?.Kind == BindingKind.Expression ? cur.Expression
                      : _editor.Globals.FirstOrDefault(g => g.Type == PortType.Number) is GlobalVariable g0 ? $"Var.{g0.Name} * 1" : Value;
            var vars = string.Join(", ", _editor.Globals.Where(g => g.Type == PortType.Number).Select(g => $"Var.{g.Name}={g.Value}"));
            var expr = Views.PromptWindow.Ask($"Biểu thức · {_node.Name}.{Spec.Label}", $"{Spec.Label} =", start,
                "Phép tính + - * / % ^, so sánh, hàm abs min max sqrt round floor ceil clamp(x,lo,hi)." +
                (vars.Length > 0 ? "\nBiến: " + vars : "\nChưa có biến toàn cục số (thêm ở mục Biến)."),
                text =>
                {
                    if (string.IsNullOrWhiteSpace(text)) return (false, "Nhập biểu thức");
                    try { return (true, "= " + Flow.Engine.Expression.Evaluate(text, _editor.Engine.GlobalNumber).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) + (Unit != null ? " " + Unit : "")); }
                    catch (Exception ex) { return (false, ex.Message); }
                });
            if (expr != null) SetBinding(new ParamBinding { Kind = BindingKind.Expression, Expression = expr.Trim() });
        }

        private void SetBinding(ParamBinding b)
        {
            _editor.PushUndo();
            if (b == null) _node.Model.Bindings.Remove(Spec.Id); else _node.Model.Bindings[Spec.Id] = b;
            OnPropertyChanged(nameof(IsBound)); OnPropertyChanged(nameof(BindingLabel)); OnPropertyChanged(nameof(IsTextLike)); OnPropertyChanged(nameof(CanBrowse));
            _editor.MarkDirty(true);
            _node.RefreshDescription();
        }

        public sealed class LinkOption
        {
            public LinkOption(string label, Action apply) { Label = label; Command = new RelayCommand(apply); }
            public string Label { get; }
            public ICommand Command { get; }
        }
    }

    /// <summary>Một dòng trong bảng điều kiện.</summary>
    public sealed class RuleViewModel : ObservableObject
    {
        private readonly InspectorViewModel _owner;
        public RuleViewModel(InspectorViewModel owner, ConditionRule model)
        {
            _owner = owner; Model = model;
            RemoveCommand = new RelayCommand(() => _owner.Remove(this));
        }
        public ConditionRule Model { get; }
        public ICommand RemoveCommand { get; }

        public string Source { get => Model.Source; set => Set(() => Model.Source = value, Model.Source != value); }
        public CompareOp Op { get => Model.Op; set { Set(() => Model.Op = value, Model.Op != value); OnPropertyChanged(nameof(IsRange)); } }
        public string A { get => Model.A; set => Set(() => Model.A = value, Model.A != value); }
        public string B { get => Model.B; set => Set(() => Model.B = value, Model.B != value); }
        public bool IsRange => Model.Op == CompareOp.InRange;

        private void Set(Action apply, bool changed)
        {
            if (!changed) return;
            _owner.Editor.PushUndo();
            apply();
            OnPropertyChanged(string.Empty);
            _owner.Changed();
        }
    }
}
