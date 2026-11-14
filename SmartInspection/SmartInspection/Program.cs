using System;
using System.Threading;
using System.Windows.Forms;

namespace SmartInspection
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // Ngôn ngữ phải có trước khi tạo giao diện
            var saved = XmlStore.Load<AppConfig>(AppConfig.ConfigPath);
            if (saved != null && saved.General != null) L.Current = saved.General.Language;

            bool createdNew;
            using (var mutex = new Mutex(true, "SmartInspection_SingleInstance", out createdNew))
            {
                // Khi tự khởi động lại (đổi ngôn ngữ), chờ phiên cũ thoát hẳn
                if (!createdNew && !WaitForMutex(mutex))
                {
                    MessageBox.Show(L.T("Phần mềm đang chạy.", "The software is already running."), "SmartInspection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => AppLog.Error("UI: " + e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => AppLog.Error("Unhandled: " + e.ExceptionObject);
                Application.Run(new FormMain());
            }
        }

        private static bool WaitForMutex(Mutex mutex)
        {
            try { return mutex.WaitOne(5000); }
            catch (AbandonedMutexException) { return true; }
        }
    }
}
