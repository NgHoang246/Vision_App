using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using VisionApp.UI.ViewModels;
using VisionApp.UI.Views;

namespace VisionApp.UI
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            Vm.EnsureRole = (role, reason) => LoginWindow.Ensure(this, role, reason);
            // Quẹt thẻ ở bất kỳ màn nào (khi không mở cửa sổ đăng nhập) = đổi người dùng
            AppServices.Rfid.CardScanned += async uid =>
            {
                if (OwnedWindows.Count > 0) return; // cửa sổ đăng nhập đang mở tự xử lý
                if (!await AppServices.Session.LoginCardAsync(uid))
                    MessageBox.Show(this, AppServices.Session.LastMessage, "Đăng nhập", MessageBoxButton.OK, MessageBoxImage.Warning);
            };
            Loaded += (_, __) => CheckSelectedTab();
            // Tab camera chỉ được tạo khi màn Setup hiện lần đầu
            Vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(MainViewModel.IsSetupPage) && Vm.IsSetupPage)
                    Dispatcher.BeginInvoke(new System.Action(CheckSelectedTab), System.Windows.Threading.DispatcherPriority.Loaded);
            };
        }

        private MainViewModel Vm => (MainViewModel)DataContext;

        /// <summary>Mở Setup cần quyền Kỹ sư (Plan.md mục 10.2).</summary>
        private void OnSetupNav(object sender, MouseButtonEventArgs e)
        {
            if (Vm.IsSetupPage) return;
            var hadRole = AppServices.Session.AtLeast("engineer");
            if (!LoginWindow.Ensure(this, "engineer", "Màn Setup cần quyền Kỹ sư. Quẹt thẻ kỹ sư để tiếp tục.")) { e.Handled = true; return; }
            if (!hadRole)
            {
                // Cửa sổ đăng nhập đã "nuốt" cú bấm: tự chuyển sang Setup sau khi đăng nhập thành công
                Vm.IsSetupPage = true;
                e.Handled = true;
            }
        }

        private void OnUserClick(object sender, RoutedEventArgs e)
        {
            var s = AppServices.Session;
            var menu = new ContextMenu();
            var login = new MenuItem { Header = s.IsLoggedIn ? "Đổi người dùng…" : "Đăng nhập…" };
            login.Click += async (_, __) =>
            {
                if (s.IsLoggedIn) await s.LogoutAsync();
                LoginWindow.Ensure(this, "operator", null);
            };
            menu.Items.Add(login);
            if (s.IsLoggedIn)
            {
                var logout = new MenuItem { Header = "Đăng xuất" };
                logout.Click += async (_, __) => await s.LogoutAsync();
                menu.Items.Add(logout);
            }
            menu.PlacementTarget = (UIElement)sender;
            menu.IsOpen = true;
        }

        private void OnCameraChecked(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag is FlowEditorViewModel cam) Vm.SelectedCamera = cam;
        }

        /// <summary>Đánh dấu tab của camera đang chọn khi mở app.</summary>
        private void CheckSelectedTab()
        {
            foreach (var rb in FindVisualChildren<RadioButton>(this))
                if (rb.Tag == Vm.SelectedCamera) rb.IsChecked = true;
        }

        private static System.Collections.Generic.IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
        {
            for (var i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var child = System.Windows.Media.VisualTreeHelper.GetChild(root, i);
                if (child is T t) yield return t;
                foreach (var c in FindVisualChildren<T>(child)) yield return c;
            }
        }
    }
}
