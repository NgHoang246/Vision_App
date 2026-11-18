using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Newtonsoft.Json;

namespace VisionApp.UI.Demo
{
    /// <summary>Cài đặt giao diện của người dùng (màu nhấn, trang chào) — %LOCALAPPDATA%\VisionApp\ui-settings.json.</summary>
    public sealed class DemoSettings
    {
        public string Accent = "#2F8CFF";
        public bool NoWelcome;
        /// <summary>Giải pháp (recipe) mở lần trước.</summary>
        public string Recipe = "ABC-01";

        // Cài đặt hệ thống › Phần mềm (VisionMaster: Start-up / Exit settings)
        /// <summary>Tự khởi động cùng Windows (khóa Run của người dùng, tham số --autostart).</summary>
        public bool AutoStart;
        /// <summary>Trễ (giây) trước khi mở Vận hành / chạy khi khởi động cùng Windows.</summary>
        public int StartDelay;
        /// <summary>Mở thẳng Giao diện vận hành khi khởi động.</summary>
        public bool StartOp;
        /// <summary>Giải pháp nạp khi khởi động; null = giải pháp mở lần trước.</summary>
        public string FixedRecipe;
        /// <summary>Bắt đầu chạy sản xuất ngay sau khi nạp giải pháp.</summary>
        public bool StartRun;
        public bool AskSaveOnExit = true;

        // Cài đặt hệ thống › Giải pháp (VisionMaster: Auto Save Set)
        public bool AutoSave;
        public int AutoSaveMin = 5;

        private static string FilePath => AppServices.DataPath("ui-settings.json");
        private static DemoSettings _cur;
        public static DemoSettings Cur => _cur ?? (_cur = Load());

        private static DemoSettings Load()
        {
            try { if (File.Exists(FilePath)) return JsonConvert.DeserializeObject<DemoSettings>(File.ReadAllText(FilePath)) ?? new DemoSettings(); }
            catch { /* tệp hỏng: dùng mặc định */ }
            return new DemoSettings();
        }

        public static void Save()
        {
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); VisionApp.Flow.Serialization.AtomicFile.WriteAllText(FilePath, JsonConvert.SerializeObject(Cur, Formatting.Indented)); }
            catch { /* không lưu được cài đặt giao diện: bỏ qua */ }
        }

        /// <summary>Gọi trong App.OnStartup (trước khi tạo cửa sổ) để mọi StaticResource lấy đúng màu nhấn.</summary>
        public static void ApplyAccent(Application app)
        {
            try
            {
                var c = (Color)ColorConverter.ConvertFromString(Cur.Accent);
                app.Resources["AccentColor"] = c;
                var b = new SolidColorBrush(c); b.Freeze();
                app.Resources["AccentBrush"] = b;
                var s = new SolidColorBrush(c) { Opacity = .2 }; s.Freeze();
                app.Resources["AccentSoftBrush"] = s;
            }
            catch (FormatException) { /* màu không hợp lệ: giữ mặc định */ }
        }
    }
}
