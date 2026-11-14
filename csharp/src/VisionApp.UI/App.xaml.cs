using System;
using System.IO;
using System.Windows;

namespace VisionApp.UI
{
    public partial class App : Application
    {
        public static string LogFile { get; } = Path.Combine(AppServices.DataDir, "error.log");

        protected override void OnStartup(StartupEventArgs e)
        {
            DispatcherUnhandledException += (_, args) =>
            {
                Log(args.Exception);
                MessageBox.Show(args.Exception.Message + "\n\nChi tiết: " + LogFile, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (_, args) => Log(args.ExceptionObject as Exception);
            Demo.DemoSettings.ApplyAccent(this); // màu nhấn người dùng chọn (Cài đặt › Giao diện)
            base.OnStartup(e);
        }

        public static void Log(Exception ex)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
                File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
            }
            catch { /* không để lỗi ghi log làm sập app */ }
        }
    }
}
