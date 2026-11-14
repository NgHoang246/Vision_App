using System.Windows;
using VisionApp.UI.Demo;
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
                if (OwnedWindows.Count > 0) return;
                if (!await AppServices.Session.LoginCardAsync(uid))
                    MessageBox.Show(this, AppServices.Session.LastMessage, "Đăng nhập", MessageBoxButton.OK, MessageBoxImage.Warning);
            };
            // Giao diện kiểu VisionMaster (demo đã chốt) dựng trong DemoApp
            App = new DemoApp(this);
            Loaded += (_, __) => App.Start();
        }

        public MainViewModel Vm => (MainViewModel)DataContext;
        public DemoApp App { get; }
    }
}
