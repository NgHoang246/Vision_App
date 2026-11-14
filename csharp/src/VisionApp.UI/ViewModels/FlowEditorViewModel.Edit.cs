using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Serialization;

namespace VisionApp.UI.ViewModels
{
    // Thao tác sửa flow: chọn, thêm, xóa, nhân bản, nối/gỡ dây, lưu/mở.
    public sealed partial class FlowEditorViewModel
    {
        public void OnSelectionChanged()
        {
            if (_rebuilding) return;
            var sel = Nodes.Where(n => n.IsSelected).ToList();
            SelectedNode = sel.Count == 1 ? sel[0] : null;
            NodeResult last = null;
            if (SelectedNode != null && _run != null) _run.Results.TryGetValue(SelectedNode.Id, out last);
            if (SelectedNode != null && Inspector?.Node == SelectedNode)
                Inspector.Refresh(last, CurrentInputs(SelectedNode.Id)); // cùng node (vd vừa chạy lại): giữ panel đang sửa
            else
            {
                Inspector?.Tool?.Flush(rerun: false);
                Inspector = SelectedNode == null ? null : new InspectorViewModel(this, SelectedNode, last);
            }
            Graphics = last?.Graphics ?? (System.Collections.Generic.IReadOnlyList<OverlayGraphic>)System.Array.Empty<OverlayGraphic>();
            ImageCaption = SelectedNode == null ? $"{CameraId} · ảnh {ImageIndex}/{ImageCount}" : "tại: " + SelectedNode.Name;
            RefreshDisplay();
        }

        /// <summary>
        /// Giá trị cổng vào của node để mở editor VisionPro: dùng kết quả lần chạy hiện tại nếu các node phía trước đã chạy,
        /// nếu chưa thì chạy các node phía trước trên ảnh thử (không chạy chính node).
        /// </summary>
        public System.Collections.Generic.IDictionary<string, object> InputsForEditor(string nodeId)
        {
            var node = Document.Find(nodeId);
            if (node == null) return null;
            var up = FlowGraph.Ancestors(Document, nodeId);
            bool Ran(FlowRun r) => r != null && up.All(id => r.Results.TryGetValue(id, out var x) && x.Status != NodeStatus.Pending && x.Status != NodeStatus.Idle);
            var run = _run;
            if (!Ran(run))
            {
                run = _engine.Start(Document, Frame, nodeId);
                run.HoldImage = true; // chỉ lấy ảnh vào cho panel: không sang ảnh kế tiếp
                while (!run.IsDone && run.NextNodeId != nodeId) _engine.Step(run);
            }
            return FlowEngine.InputsOf(Registry, Document, node, run.Results);
        }

        /// <summary>Giá trị cổng vào của node từ lần chạy hiện tại (null nếu các node phía trước chưa chạy); không chạy thêm.</summary>
        public System.Collections.Generic.IDictionary<string, object> CurrentInputs(string nodeId)
        {
            var node = Document.Find(nodeId);
            if (node == null || _run == null) return null;
            var up = FlowGraph.Ancestors(Document, nodeId);
            if (!up.All(id => _run.Results.TryGetValue(id, out var x) && x.Status != NodeStatus.Pending && x.Status != NodeStatus.Idle)) return null;
            return FlowEngine.InputsOf(Registry, Document, node, _run.Results);
        }

        /// <summary>View mở cửa sổ chỉnh tool (lớn) cho node đang chọn.</summary>
        public event System.Action ToolWindowRequested;
        public bool IsToolWindowOpen { get; set; }

        /// <summary>
        /// Bấm đúp node: mở hộp tham số nổi trên khu vực luồng (như VisionMaster), ROI vẽ trên khung ảnh bên phải.
        /// Node chỉ cấu hình được bằng editor VisionPro (ToolBlock…) thì mở editor gốc.
        /// </summary>
        public void OpenToolWindow(NodeViewModel node)
        {
            if (node == null || IsToolWindowOpen) return;
            Select(node);
            var onlyVisionPro = Inspector?.HasTool != true && !(Inspector?.HasParams ?? false) && !(Inspector?.IsCondition ?? false) && node.Type.HasVisionProEditor;
            if (onlyVisionPro) Inspector?.OpenVisionProEditorCommand.Execute(null);
            else IsPanelOpen = true;
        }

        public void Select(NodeViewModel node)
        {
            _rebuilding = true;
            foreach (var n in Nodes) n.IsSelected = n == node;
            _rebuilding = false;
            OnSelectionChanged();
        }

        /// <summary>Thêm node tại vị trí trên canvas; nếu có <paramref name="linkFrom"/> thì tự nối vào cổng vào hợp kiểu đầu tiên.</summary>
        public NodeViewModel AddNode(string key, Point location, ConnectorViewModel linkFrom = null)
        {
            PushUndo();
            var n = SampleFlows.NewNode(Registry, key, SampleFlows.NextId(Document, "n"),
                System.Math.Round(location.X / 10) * 10, System.Math.Round(location.Y / 10) * 10);
            Document.Nodes.Add(n);
            if (linkFrom != null && !linkFrom.IsInput)
            {
                var input = Registry.Get(key).Inputs.FirstOrDefault(p => PortTypes.CanConnect(linkFrom.PortType, p.Type));
                if (input != null) FlowGraph.Connect(Document, linkFrom.Node.Id, linkFrom.Spec.Id, n.Id, input.Id, SampleFlows.NextId(Document, "l"));
            }
            else if (linkFrom != null)
            {
                // Kéo từ cổng vào ra nền: node mới đứng trước, nối cổng ra hợp kiểu của nó vào cổng đó
                var output = Registry.Get(key).Outputs.FirstOrDefault(p => PortTypes.CanConnect(p.Type, linkFrom.PortType));
                if (output != null) FlowGraph.Connect(Document, n.Id, output.Id, linkFrom.Node.Id, linkFrom.Spec.Id, SampleFlows.NextId(Document, "l"));
            }
            InvalidateRun();
            Rebuild();
            var vm = Node(n.Id);
            Select(vm);
            MarkDirty(true);
            Message = $"Thêm node \"{n.Name}\"";
            return vm;
        }

        /// <summary>Bấm đúp tool trong thư viện: thêm sau node đang chọn và tự nối.</summary>
        [RelayCommand]
        private void AddAfterSelected(string key)
        {
            var reference = SelectedNode ?? Nodes.LastOrDefault();
            if (reference == null) { AddNode(key, new Point(80, 120)); return; }
            var target = Registry.Get(key);
            var from = reference.Outputs.FirstOrDefault(o => target.Inputs.Any(p => PortTypes.CanConnect(o.PortType, p.Type)));
            AddNode(key, new Point(reference.Location.X + 270, reference.Location.Y), from);
        }

        /// <summary>View mở menu thêm nhanh tại điểm thả dây (tọa độ canvas).</summary>
        public event System.Action<ConnectorViewModel, Point> QuickAddRequested;

        public void RequestQuickAdd(ConnectorViewModel from, Point at) => QuickAddRequested?.Invoke(from, at);

        /// <summary>Tool có thể nối với cổng <paramref name="from"/> (cổng ra → tool có cổng vào hợp kiểu, và ngược lại).</summary>
        public System.Collections.Generic.List<ToolItem> CompatibleTools(ConnectorViewModel from) =>
            Tools.SourceCollection.Cast<ToolItem>().Where(t =>
            {
                var type = Registry.Get(t.Key);
                return from.IsInput ? type.Outputs.Any(p => PortTypes.CanConnect(p.Type, from.PortType))
                                    : type.Inputs.Any(p => PortTypes.CanConnect(from.PortType, p.Type));
            }).ToList();

        /// <summary>Thêm node từ menu thêm nhanh: node mới đặt tại điểm thả (bên trái nếu kéo từ cổng vào).</summary>
        public void QuickAdd(string key, ConnectorViewModel from, Point at) =>
            AddNode(key, from.IsInput ? new Point(at.X - 230, at.Y - 20) : new Point(at.X, at.Y - 20), from);

        /// <summary>Thả dây lên thân node: nối vào cổng hợp kiểu đầu tiên còn trống (nếu không có thì cổng hợp kiểu đầu tiên).</summary>
        public void ConnectToNode(ConnectorViewModel from, NodeViewModel node)
        {
            var ports = from.IsInput ? node.Outputs.Where(o => PortTypes.CanConnect(o.PortType, from.PortType))
                                     : node.Inputs.Where(i => PortTypes.CanConnect(from.PortType, i.PortType));
            var list = ports.ToList();
            var target = list.FirstOrDefault(p => !p.IsConnected) ?? list.FirstOrDefault();
            if (target == null) { Message = $"\"{node.Name}\" không có cổng hợp kiểu {PortTypes.Label(from.PortType)}"; return; }
            TryConnect(from, target);
        }

        public void TryConnect(ConnectorViewModel a, ConnectorViewModel b)
        {
            if (a.IsInput == b.IsInput) { Message = "Nối cổng ra (bên phải node) với cổng vào (bên trái node)."; return; }
            var output = a.IsInput ? b : a;
            var input = a.IsInput ? a : b;
            if (!FlowGraph.CanConnect(Document, Registry, output.Node.Id, output.Spec.Id, input.Node.Id, input.Spec.Id, out var reason))
            {
                Message = reason;
                return;
            }
            PushUndo();
            FlowGraph.Connect(Document, output.Node.Id, output.Spec.Id, input.Node.Id, input.Spec.Id, SampleFlows.NextId(Document, "l"));
            InvalidateRun();
            RebuildConnections();
            ApplyResults();
            MarkDirty(true);
            Message = $"Nối {output.Node.Name} → {input.Node.Name}";
        }

        /// <summary>Gỡ dây khỏi một cổng (Nodify: Alt + bấm vào cổng).</summary>
        [RelayCommand]
        private void DisconnectConnector(ConnectorViewModel c)
        {
            if (c == null) return;
            var removed = Document.Links.Where(l => c.IsInput
                ? l.ToNode == c.Node.Id && l.ToPort == c.Spec.Id
                : l.FromNode == c.Node.Id && l.FromPort == c.Spec.Id).ToList();
            if (removed.Count == 0) return;
            PushUndo();
            foreach (var l in removed) Document.Links.Remove(l);
            InvalidateRun();
            RebuildConnections();
            ApplyResults();
            MarkDirty(true);
            Message = $"Gỡ {removed.Count} dây ở {c.Node.Name}.{c.Spec.Label}";
        }

        [RelayCommand]
        private void DeleteSelection()
        {
            var ids = Nodes.Where(n => n.IsSelected).Select(n => n.Id).ToList();
            if (ids.Count == 0) return;
            PushUndo();
            Document.Nodes.RemoveAll(n => ids.Contains(n.Id));
            Document.Links.RemoveAll(l => ids.Contains(l.FromNode) || ids.Contains(l.ToNode));
            foreach (var n in Document.Nodes)
                foreach (var k in n.Bindings.Where(b => b.Value.Kind == BindingKind.NodeOutput && ids.Contains(b.Value.Node)).Select(b => b.Key).ToList())
                    n.Bindings.Remove(k);
            InvalidateRun();
            Rebuild();
            MarkDirty(true);
            Message = $"Xóa {ids.Count} node";
        }

        [RelayCommand]
        private void Duplicate()
        {
            var src = Nodes.Where(n => n.IsSelected).Select(n => n.Model).ToList();
            if (src.Count == 0) return;
            PushUndo();
            var map = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var n in src)
            {
                var c = FlowSerializer.FromJson(FlowSerializer.ToJson(new FlowDocument { Nodes = { n } })).Nodes[0];
                c.Id = SampleFlows.NextId(Document, "n"); c.X += 30; c.Y += 40; c.Name += " (2)";
                map[n.Id] = c.Id;
                Document.Nodes.Add(c);
            }
            foreach (var l in Document.Links.Where(l => map.ContainsKey(l.FromNode) && map.ContainsKey(l.ToNode)).ToList())
                Document.Links.Add(new FlowLink { Id = SampleFlows.NextId(Document, "l"), FromNode = map[l.FromNode], FromPort = l.FromPort, ToNode = map[l.ToNode], ToPort = l.ToPort });
            InvalidateRun();
            Rebuild();
            _rebuilding = true;
            foreach (var n in Nodes) n.IsSelected = map.ContainsValue(n.Id);
            _rebuilding = false;
            OnSelectionChanged();
            MarkDirty(true);
        }

        [RelayCommand]
        private void ToggleBreakpoint()
        {
            if (SelectedNode == null) { Message = "Chọn một node để đặt breakpoint."; return; }
            SelectedNode.IsBreakpoint = !SelectedNode.IsBreakpoint;
            Message = (SelectedNode.IsBreakpoint ? "Đặt" : "Bỏ") + $" breakpoint tại \"{SelectedNode.Name}\"";
        }

        [RelayCommand]
        private void ExportFlow()
        {
            var dlg = new SaveFileDialog { Filter = "Flow (*.flow.json)|*.flow.json", FileName = $"{Recipe}_{CameraId}.flow.json" };
            if (dlg.ShowDialog() != true) return;
            FlowSerializer.Save(Document, dlg.FileName);
            Message = $"Đã xuất flow: {dlg.FileName}";
        }

        [RelayCommand]
        private void OpenFlow()
        {
            var dlg = new OpenFileDialog { Filter = "Flow (*.flow.json)|*.flow.json" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                PushUndo();
                Document = FlowSerializer.Load(dlg.FileName);
                InvalidateRun();
                Rebuild();
                Validate();
                IsDirty = false;
                Message = $"Đã mở {dlg.FileName}";
            }
            catch (System.Exception ex)
            {
                MessageBox.Show(ex.Message, "Không mở được file flow", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}
