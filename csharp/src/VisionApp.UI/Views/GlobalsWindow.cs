using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using VisionApp.Flow.Model;

namespace VisionApp.UI.Views
{
    /// <summary>Cửa sổ Biến toàn cục (demo: Công cụ › Biến toàn cục): bảng Tên / Kiểu / Giá trị, sửa trực tiếp.</summary>
    public static class GlobalsWindow
    {
        public static void Show(Window owner, IList<GlobalVariable> globals)
        {
            var rows = new ObservableCollection<GlobalVariable>(globals);
            var grid = new DataGrid
            {
                ItemsSource = rows, AutoGenerateColumns = false, CanUserAddRows = false, CanUserDeleteRows = false,
                IsReadOnly = false, Margin = new Thickness(0),
            };
            grid.Columns.Add(new DataGridTextColumn { Header = "Tên", Binding = new Binding(nameof(GlobalVariable.Name)), Width = 200 });
            grid.Columns.Add(new DataGridTextColumn { Header = "Kiểu", Binding = new Binding(nameof(GlobalVariable.Type)) { Mode = BindingMode.OneWay }, Width = 110, IsReadOnly = true });
            grid.Columns.Add(new DataGridTextColumn { Header = "Giá trị hiện tại", Binding = new Binding(nameof(GlobalVariable.Value)), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });

            var add = new Button { Content = "+ Thêm biến", Margin = new Thickness(0, 0, 8, 0) };
            add.Click += (_, __) =>
            {
                var v = new GlobalVariable { Name = "Var" + (globals.Count + 1), Value = "0" };
                globals.Add(v); rows.Add(v);
            };
            var close = new Button { Content = "Đóng", Style = (Style)Application.Current.FindResource("PrimaryButton"), IsCancel = true, Width = 90 };
            var foot = new DockPanel { LastChildFill = false, Margin = new Thickness(12, 8, 12, 8) };
            DockPanel.SetDock(close, Dock.Right);
            foot.Children.Add(close);
            foot.Children.Add(add);
            foot.Children.Add(new TextBlock
            {
                Text = "Dùng trong tham số node qua 🔗 (Var.Tên). Sửa giá trị có tác dụng ở lần chạy sau.",
                Style = (Style)Application.Current.FindResource("Muted"), VerticalAlignment = VerticalAlignment.Center,
            });

            var root = new DockPanel();
            var footBorder = new Border
            {
                Child = foot, Background = (System.Windows.Media.Brush)Application.Current.FindResource("Panel2Brush"),
                BorderBrush = (System.Windows.Media.Brush)Application.Current.FindResource("LineBrush"), BorderThickness = new Thickness(0, 1, 0, 0),
            };
            DockPanel.SetDock(footBorder, Dock.Bottom);
            root.Children.Add(footBorder);
            root.Children.Add(grid);

            var w = new Window
            {
                Title = "Biến toàn cục", Owner = owner, Width = 720, Height = 420, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = (System.Windows.Media.Brush)Application.Current.FindResource("PanelBrush"),
                FontFamily = (System.Windows.Media.FontFamily)Application.Current.FindResource("UiFont"), FontSize = 12, Content = root,
            };
            close.Click += (_, __) => w.Close();
            w.ShowDialog();
        }
    }
}
