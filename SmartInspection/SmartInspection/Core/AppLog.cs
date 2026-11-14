using System;
using System.IO;
using System.Text;

namespace SmartInspection
{
    // Log text của phần mềm (sự kiện, lỗi). Log kết quả kiểm tra nằm ở ExcelLogger.
    public static class AppLog
    {
        private static readonly object fileLock = new object();
        public static string Folder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "SystemLog");

        public static event Action<DateTime, string, bool> Message;

        public static void Info(string text) { Write(text, false); }
        public static void Error(string text) { Write(text, true); }

        private static void Write(string text, bool isError)
        {
            DateTime now = DateTime.Now;
            try
            {
                lock (fileLock)
                {
                    Directory.CreateDirectory(Folder);
                    File.AppendAllText(Path.Combine(Folder, now.ToString("yyyyMMdd") + ".txt"),
                        $"{now:HH:mm:ss.fff} [{(isError ? "ERR" : "INF")}] {text}{Environment.NewLine}", Encoding.UTF8);
                }
            }
            catch { }
            var handler = Message;
            if (handler != null) handler(now, text, isError);
        }
    }
}
