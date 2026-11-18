using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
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
            Loaded += (_, __) => { App.Start(); FitFrame(); };
            StateChanged += (_, __) => { if (WindowState == WindowState.Normal) FitToWorkArea(); FitFrame(); };
            SizeChanged += (_, __) => FitFrame();
        }

        public MainViewModel Vm => (MainViewModel)DataContext;
        public DemoApp App { get; }

        // ---- Cửa sổ tự vẽ khung (WindowChrome): giữ nội dung nằm gọn trong màn hình ----

        /// <summary>
        /// Khi thu về (Normal): kích thước mặc định 1600×940 có thể lớn hơn màn hình (vd. 1920×1032 trừ taskbar, hoặc màn phóng 125 %)
        /// → mép dưới (thanh trạng thái) bị taskbar che. Thu kích thước / dời vị trí để nằm trọn trong vùng làm việc.
        /// </summary>
        private void FitToWorkArea()
        {
            var wa = SystemParameters.WorkArea;
            if (Width > wa.Width) Width = Math.Max(MinWidth, wa.Width - 40);
            if (Height > wa.Height) Height = Math.Max(MinHeight, wa.Height - 40);
            if (Left < wa.Left || Left + Width > wa.Right) Left = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
            if (Top < wa.Top || Top + Height > wa.Bottom) Top = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
        }

        /// <summary>
        /// Khi phóng to: cửa sổ không khung vẫn bị Windows đặt lấn ra ngoài vùng làm việc (~8 px mỗi phía ở 100 %)
        /// → chữ ở mép (menu, nút cửa sổ, thanh trạng thái) bị cắt. Đo phần lấn thật rồi chừa lề đúng bằng đó cho nội dung.
        /// </summary>
        private void FitFrame()
        {
            var pad = new Thickness(0);
            var hwnd = new WindowInteropHelper(this).Handle;
            var src = PresentationSource.FromVisual(this);
            if (WindowState == WindowState.Maximized && hwnd != IntPtr.Zero && src?.CompositionTarget != null && GetWindowRect(hwnd, out var r))
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref mi))
                {
                    var m = src.CompositionTarget.TransformFromDevice;   // pixel → DIP (theo DPI màn hình)
                    var w = mi.rcWork;
                    pad = new Thickness(Math.Max(0, w.Left - r.Left) * m.M11, Math.Max(0, w.Top - r.Top) * m.M22,
                                        Math.Max(0, r.Right - w.Right) * m.M11, Math.Max(0, r.Bottom - w.Bottom) * m.M22);
                }
            }
            if (Root.Margin != pad) Root.Margin = pad;
        }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO mi);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
    }
}
