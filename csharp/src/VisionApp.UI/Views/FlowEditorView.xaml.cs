using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using VisionApp.Flow.Model;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    /// <summary>
    /// Code-behind chỉ xử lý tương tác của bố cục (hộp công cụ bung ra, kéo-thả tool, hộp tham số nổi, tab luồng);
    /// logic nằm trong FlowEditorViewModel.
    /// </summary>
    public partial class FlowEditorView : UserControl
    {
        private const string ToolFormat = "VisionApp.ToolKey";
        private Point _dragStart;
        private readonly DispatcherTimer _flyoutClose;
        private bool _pinned;
        private bool _dragging;

        public FlowEditorView()
        {
            InitializeComponent();
            DataContextChanged += OnDataContextChanged;
            _flyoutClose = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
            _flyoutClose.Tick += (_, __) => { _flyoutClose.Stop(); if (!_pinned && !_dragging) HideFlyout(); };
            Loaded += (_, __) =>
            {
                Focus();
                // Đợi Nodify đo xong node rồi mới căn khung nhìn
                Dispatcher.BeginInvoke(new Action(FitReadable), DispatcherPriority.Loaded);
            };
            // Bấm ra ngoài bảng công cụ đang ghim thì đóng
            PreviewMouseDown += (_, e) =>
            {
                if (Flyout.Visibility != Visibility.Visible) return;
                var src = e.OriginalSource as DependencyObject;
                if (!IsInside(src, Flyout) && !IsInside(src, GroupList)) { SetPinned(false); HideFlyout(); }
            };
            PanelCanvas.SizeChanged += (_, __) => ClampPanel();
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
            if (e.NewValue is FlowEditorViewModel vm)
            {
                vm.QuickAddRequested += ShowQuickAdd; vm.ToolWindowRequested += ShowToolWindow;
                // Đổi sang luồng (camera) khác: căn lại khung nhìn
                if (IsLoaded) Dispatcher.BeginInvoke(new Action(FitReadable), DispatcherPriority.Loaded);
            }
        }

        // ---------------- tab luồng (camera) ----------------

        private void OnFlowTab(object sender, RoutedEventArgs e)
        {
            if (!((sender as FrameworkElement)?.Tag is FlowEditorViewModel cam)) return;
            if (Window.GetWindow(this)?.DataContext is MainViewModel main && main.SelectedCamera != cam)
            {
                Vm?.ClosePanelCommand.Execute(null);
                main.SelectedCamera = cam;
            }
        }

        // ---------------- cửa sổ chỉnh tool lớn / menu thêm nhanh ----------------

        /// <summary>Cửa sổ chỉnh tool lớn của node đang chọn (modal: giữ nguyên node trong lúc chỉnh).</summary>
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
            var menu = new ContextMenu { Placement = PlacementMode.MousePoint };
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

        // ---------------- hộp công cụ: bảng bung ra ----------------

        private void OnGroupEnter(object sender, MouseEventArgs e)
        {
            _flyoutClose.Stop();
            if (_pinned && Flyout.Tag != (sender as FrameworkElement)?.Tag) return; // đang ghim nhóm khác
            ShowFlyout((FrameworkElement)sender);
        }

        private void OnGroupLeave(object sender, MouseEventArgs e) { if (!_pinned) _flyoutClose.Start(); }

        private void OnGroupClick(object sender, MouseButtonEventArgs e)
        {
            var el = (FrameworkElement)sender;
            if (_pinned && Flyout.Tag == el.Tag) { SetPinned(false); HideFlyout(); return; }
            ShowFlyout(el);
            SetPinned(true);
        }

        private void OnFlyoutEnter(object sender, MouseEventArgs e) => _flyoutClose.Stop();
        private void OnFlyoutLeave(object sender, MouseEventArgs e) { if (!_pinned && !_dragging) _flyoutClose.Start(); }
        private void OnPinChanged(object sender, RoutedEventArgs e) => _pinned = PinToggle.IsChecked == true;

        private void SetPinned(bool on) { _pinned = on; PinToggle.IsChecked = on; }

        private void ShowFlyout(FrameworkElement group)
        {
            if (!(group.Tag is ToolGroup g)) return;
            Flyout.Tag = g;
            FlyoutTitle.Text = g.Name;
            FlyoutTools.ItemsSource = g.Tools;
            Flyout.Opacity = 1; Flyout.IsHitTestVisible = true;
            Flyout.Visibility = Visibility.Visible;
            Flyout.UpdateLayout();
            var top = group.TranslatePoint(new Point(0, 0), Root).Y - 6;
            top = Math.Max(4, Math.Min(top, Root.ActualHeight - Flyout.ActualHeight - 6));
            Canvas.SetLeft(Flyout, 62);
            Canvas.SetTop(Flyout, top);
        }

        private void HideFlyout() { Flyout.Visibility = Visibility.Collapsed; }

        private static bool IsInside(DependencyObject child, DependencyObject parent)
        {
            for (var d = child; d != null; d = d is System.Windows.Media.Visual || d is System.Windows.Media.Media3D.Visual3D ? System.Windows.Media.VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (d == parent) return true;
            return false;
        }

        // ---------------- kéo-thả tool vào luồng ----------------

        private void OnToolMouseDown(object sender, MouseButtonEventArgs e) => _dragStart = e.GetPosition(null);

        private void OnToolMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragging) return;
            var d = _dragStart - e.GetPosition(null);
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            if (!((e.OriginalSource as FrameworkElement)?.DataContext is ToolItem tool)) return;
            _dragging = true;
            // Bảng công cụ "trong suốt" khi đang kéo để thả được vào phần luồng bên dưới (không ẩn hẳn: nguồn kéo phải còn trong cây giao diện)
            if (!_pinned) { Flyout.Opacity = 0; Flyout.IsHitTestVisible = false; }
            try { DragDrop.DoDragDrop(FlyoutTools, new DataObject(ToolFormat, tool.Key), DragDropEffects.Copy); }
            finally
            {
                _dragging = false;
                Flyout.Opacity = 1; Flyout.IsHitTestVisible = true;
                if (!_pinned) HideFlyout();
            }
        }

        private void OnToolDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (!((e.OriginalSource as FrameworkElement)?.DataContext is ToolItem tool)) return;
            Vm?.AddAfterSelectedCommand.Execute(tool.Key);
            if (!_pinned) HideFlyout();
        }

        private void OnEditorDragOver(object sender, DragEventArgs e)
        {
            e.Effects = e.Data.GetDataPresent(ToolFormat) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        private void OnEditorDrop(object sender, DragEventArgs e)
        {
            var vm = Vm;
            if (vm == null || !(e.Data.GetData(ToolFormat) is string key)) return;
            // Đổi tọa độ màn hình → tọa độ canvas theo zoom và vị trí khung nhìn hiện tại
            var p = e.GetPosition(Editor);
            var at = new Point(p.X / Editor.ViewportZoom + Editor.ViewportLocation.X, p.Y / Editor.ViewportZoom + Editor.ViewportLocation.Y);
            vm.AddNode(key, new Point(at.X - 20, at.Y - 20), NearestOutput(vm, key, at));
            e.Handled = true;
        }

        /// <summary>
        /// Thả sát bên phải một node (cách ≤ 160 px, cùng hàng) → tự nối từ cổng ra hợp kiểu đầu tiên của node đó (giống demo: thả ngay sau module là tự nối).
        /// </summary>
        private ConnectorViewModel NearestOutput(FlowEditorViewModel vm, string key, Point at)
        {
            var target = vm.Registry.Get(key);
            ConnectorViewModel best = null;
            var bestScore = double.MaxValue;
            foreach (var n in vm.Nodes)
            {
                var c = Editor.ItemContainerGenerator.ContainerFromItem(n) as FrameworkElement;
                var w = c?.ActualWidth > 0 ? c.ActualWidth : 230;
                var h = c?.ActualHeight > 0 ? c.ActualHeight : 90;
                var gap = at.X - (n.Location.X + w);
                if (gap < -20 || gap > 160 || at.Y < n.Location.Y - 40 || at.Y > n.Location.Y + h + 40) continue;
                var output = n.Outputs.FirstOrDefault(o => target.Inputs.Any(i => PortTypes.CanConnect(o.PortType, i.Type)));
                if (output == null) continue;
                var score = Math.Abs(gap) + Math.Abs(at.Y - (n.Location.Y + h / 2)) * 0.5;
                if (score < bestScore) { bestScore = score; best = output; }
            }
            return best;
        }

        // ---------------- hộp tham số nổi ----------------

        private void OnPanelDrag(object sender, DragDeltaEventArgs e)
        {
            Canvas.SetLeft(ParamPanel, Canvas.GetLeft(ParamPanel) + e.HorizontalChange);
            Canvas.SetTop(ParamPanel, Canvas.GetTop(ParamPanel) + e.VerticalChange);
            ClampPanel();
        }

        /// <summary>Giữ hộp tham số trong khu vực luồng và vừa chiều cao.</summary>
        private void ClampPanel()
        {
            var w = PanelCanvas.ActualWidth; var h = PanelCanvas.ActualHeight;
            if (w <= 0 || h <= 0) return;
            ParamPanel.MaxHeight = Math.Max(240, h - 24);
            var left = Math.Max(0, Math.Min(Canvas.GetLeft(ParamPanel), w - 120));
            var top = Math.Max(0, Math.Min(Canvas.GetTop(ParamPanel), h - 60));
            Canvas.SetLeft(ParamPanel, left); Canvas.SetTop(ParamPanel, top);
        }

        // ---------------- khung nhìn ----------------

        private void OnFit(object sender, RoutedEventArgs e) => FitReadable();
        private void OnZoomIn(object sender, RoutedEventArgs e) => Editor.ViewportZoom = Math.Min(2, Editor.ViewportZoom * 1.15);
        private void OnZoomOut(object sender, RoutedEventArgs e) => Editor.ViewportZoom = Math.Max(0.3, Editor.ViewportZoom / 1.15);
        private void OnImageFit(object sender, RoutedEventArgs e) => ImageView.ResetView();

        protected override void OnPreviewKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.D0 && Keyboard.Modifiers == ModifierKeys.Control) { Editor.FitToScreen(); e.Handled = true; }
            else if (e.Key == Key.F2 && Vm?.SelectedNode != null && !(e.OriginalSource is TextBox)) { Vm.SelectedNode.RenameCommand.Execute(null); e.Handled = true; }
            base.OnPreviewKeyDown(e);
        }

        // ---------------- bảng kết quả ----------------

        private void OnResultSelected(object sender, SelectionChangedEventArgs e)
        {
            if (Vm == null || !((sender as DataGrid)?.SelectedItem is ResultRow row)) return;
            var node = Vm.Node(row.NodeId);
            if (node != null) Vm.Select(node);
        }

        private void OnTreeSelected(object sender, SelectionChangedEventArgs e)
        {
            if (Vm == null || !((sender as DataGrid)?.SelectedItem is ResultTreeRow row)) return;
            var node = Vm.Node(row.NodeId);
            if (node != null && Vm.SelectedNode != node) Vm.Select(node);
        }

        private void OnHistoryOpen(object sender, MouseButtonEventArgs e)
        {
            if (HistoryGrid.SelectedItem is RunHistoryRow row) Vm?.ReplayHistoryCommand.Execute(row);
        }
    }
}
