using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    /// <summary>Code-behind chỉ xử lý kéo-thả tool và tiện ích canvas; logic nằm trong FlowEditorViewModel.</summary>
    public partial class FlowEditorView : UserControl
    {
        private const string ToolFormat = "VisionApp.ToolKey";
        private Point _dragStart;

        public FlowEditorView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            Loaded += (_, __) =>
            {
                Focus();
                // Đợi Nodify đo xong node rồi mới căn khung nhìn
                Dispatcher.BeginInvoke(new System.Action(FitReadable), System.Windows.Threading.DispatcherPriority.Loaded);
            };
        }

        /// <summary>Vừa khung nhưng không thu nhỏ quá 80% để chữ trên node còn đọc được; flow dài thì kéo nền để xem tiếp.</summary>
        private void FitReadable()
        {
            Editor.FitToScreen();
            if (Editor.ViewportZoom < 0.8)
            {
                Editor.ViewportZoom = 0.8;
                Editor.ViewportLocation = new Point(0, 0);
            }
        }

        private FlowEditorViewModel Vm => DataContext as FlowEditorViewModel;

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is FlowEditorViewModel old) { old.QuickAddRequested -= ShowQuickAdd; old.ToolWindowRequested -= ShowToolWindow; }
            if (e.NewValue is FlowEditorViewModel vm) { vm.QuickAddRequested += ShowQuickAdd; vm.ToolWindowRequested += ShowToolWindow; }
        }

        /// <summary>Cửa sổ chỉnh tool của node đang chọn (modal: giữ nguyên node trong lúc chỉnh).</summary>
        private void ShowToolWindow()
        {
            var vm = Vm;
            if (vm == null) return;
            vm.IsToolWindowOpen = true;
            try { new ToolEditorWindow(vm) { Owner = Window.GetWindow(this) }.ShowDialog(); }
            finally
            {
                vm.IsToolWindowOpen = false;
                vm.Inspector?.Tool?.Flush(rerun: false);
                vm.OnSelectionChanged();
            }
        }

        /// <summary>Thả dây ra nền: menu tool hợp kiểu (nhóm theo loại) ngay tại con trỏ; chọn = thêm node và nối.</summary>
        private void ShowQuickAdd(ConnectorViewModel from, Point at)
        {
            var vm = Vm;
            var tools = vm?.CompatibleTools(from);
            if (tools == null || tools.Count == 0) { if (vm != null) vm.Message = "Không có tool nào nối được với cổng này"; return; }
            var menu = new ContextMenu { Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint };
            menu.Items.Add(new MenuItem { Header = $"Thêm & nối với {from.Node.Name}.{from.Spec.Label}", IsEnabled = false });
            menu.Items.Add(new Separator());
            foreach (var g in tools.GroupBy(t => t.Category))
            {
                var group = new MenuItem { Header = g.Key };
                foreach (var t in g)
                {
                    var item = new MenuItem { Header = $"{t.Icon}  {t.Label}", ToolTip = t.ToolName };
                    var key = t.Key;
                    item.Click += (_, __) => vm.QuickAdd(key, from, at);
                    group.Items.Add(item);
                }
                menu.Items.Add(group);
            }
            menu.PlacementTarget = Editor;
            menu.IsOpen = true;
        }

        private void OnToolMouseDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(null);

        private void OnToolMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed) return;
            var d = _dragStart - e.GetPosition(null);
            if (System.Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && System.Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            if ((e.OriginalSource as FrameworkElement)?.DataContext is ToolItem tool)
                DragDrop.DoDragDrop(ToolList, new DataObject(ToolFormat, tool.Key), DragDropEffects.Copy);
        }

        private void OnToolDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if ((e.OriginalSource as FrameworkElement)?.DataContext is ToolItem tool)
                Vm?.AddAfterSelectedCommand.Execute(tool.Key);
        }

        private void OnEditorDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(ToolFormat) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnEditorDrop(object sender, DragEventArgs e)
        {
            if (Vm == null || !(e.Data.GetData(ToolFormat) is string key)) return;
            // Đổi tọa độ màn hình → tọa độ canvas theo zoom và vị trí khung nhìn hiện tại
            var p = e.GetPosition(Editor);
            var loc = new Point(p.X / Editor.ViewportZoom + Editor.ViewportLocation.X - 100,
                                p.Y / Editor.ViewportZoom + Editor.ViewportLocation.Y - 20);
            Vm.AddNode(key, loc);
            e.Handled = true;
        }

        private void OnFit(object sender, RoutedEventArgs e) => FitReadable();

        private void OnCompare(object sender, RoutedEventArgs e)
        {
            if (Vm == null) return;
            if (Vm.BaseDocument == null) { Vm.Message = $"{Vm.CameraId} chưa có bản đang chạy để so sánh — có thể kích hoạt bản đầu tiên"; return; }
            if (Vm.IsBusy) { Vm.Message = "Dừng chạy flow trước khi so sánh"; return; }
            new CompareWindow(Vm) { Owner = Window.GetWindow(this) }.Show();
        }

        private void OnActivate(object sender, RoutedEventArgs e)
        {
            if (Vm == null) return;
            ActivateWindow.Open(Window.GetWindow(this), Vm);
        }

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.D0 && Keyboard.Modifiers == ModifierKeys.Control) { Editor.FitToScreen(); e.Handled = true; }
            base.OnPreviewKeyDown(e);
        }

        private void OnResultSelected(object sender, SelectionChangedEventArgs e)
        {
            if (Vm == null || !((sender as DataGrid)?.SelectedItem is ResultRow row)) return;
            var node = Vm.Node(row.NodeId);
            if (node != null) Vm.Select(node);
        }
    }
}
