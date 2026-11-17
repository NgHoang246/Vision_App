using System;
using System.IO;
using Newtonsoft.Json.Linq;

namespace VisionApp.Flow.Vm
{
    /// <summary>
    /// Xuất chương trình (VisionMaster: Export Program): thư mục chạy độc lập
    /// <c>&lt;dir&gt;\app</c> (bản sao app) + <c>&lt;dir&gt;\data</c> (giải pháp, cấu hình tool, thiết bị, cài đặt khởi động) + <c>&lt;tên&gt;.cmd</c>.
    /// Tệp <c>app\visionapp.portable</c> chỉ thư mục dữ liệu (app đọc khi khởi động).
    /// </summary>
    public static class ProgramExport
    {
        public const string PortableFile = "visionapp.portable";

        /// <summary>Thư mục dữ liệu ghi trong tệp portable cạnh exe (đường dẫn tương đối theo thư mục exe); null nếu không có.</summary>
        public static string PortableDataDir(string appDir)
        {
            var f = Path.Combine(appDir, PortableFile);
            if (!File.Exists(f)) return null;
            var rel = File.ReadAllText(f).Trim();
            return rel.Length == 0 ? null : Path.GetFullPath(Path.Combine(appDir, rel));
        }

        /// <returns>Số tệp đã chép.</returns>
        public static int Export(string dir, string name, string recipe, string flowsRoot, string dataDir, string appDir, bool startRun, bool devices)
        {
            if (string.IsNullOrWhiteSpace(dir)) throw new ArgumentException("Chưa chọn thư mục xuất");
            var recipeDir = Path.Combine(flowsRoot, recipe);
            if (!Directory.Exists(recipeDir)) throw new DirectoryNotFoundException("Không thấy dữ liệu giải pháp " + recipe);
            var full = Path.GetFullPath(dir);
            var app = Path.GetFullPath(appDir).TrimEnd('\\');
            if (full.StartsWith(app + "\\", StringComparison.OrdinalIgnoreCase) || string.Equals(full, app, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Thư mục xuất không được nằm trong thư mục app");
            if (Directory.Exists(full) && Directory.EnumerateFileSystemEntries(full).GetEnumerator().MoveNext())
                throw new IOException("Thư mục xuất đã có dữ liệu – chọn thư mục trống");

            var n = 0;
            n += Copy(app, Path.Combine(full, "app"));
            var data = Path.Combine(full, "data");
            n += Copy(recipeDir, Path.Combine(data, "Flows", recipe));
            var tools = Path.Combine(dataDir, "Tools");
            if (Directory.Exists(tools)) n += Copy(tools, Path.Combine(data, "Tools"));
            var dev = Path.Combine(dataDir, "devices.json");
            if (devices && File.Exists(dev)) { File.Copy(dev, Path.Combine(data, "devices.json")); n++; }

            var ui = new JObject
            {
                ["Recipe"] = recipe, ["FixedRecipe"] = recipe, ["StartOp"] = true, ["StartRun"] = startRun, ["NoWelcome"] = true,
            };
            var oldUi = Path.Combine(dataDir, "ui-settings.json");
            if (File.Exists(oldUi))
                try { var o = JObject.Parse(File.ReadAllText(oldUi)); if (o["Accent"] != null) ui["Accent"] = o["Accent"]; } catch { /* cài đặt cũ hỏng: bỏ */ }
            File.WriteAllText(Path.Combine(data, "ui-settings.json"), ui.ToString());
            File.WriteAllText(Path.Combine(full, "app", PortableFile), @"..\data");
            File.WriteAllText(Path.Combine(full, name + ".cmd"), "@echo off\r\nstart \"\" \"%~dp0app\\VisionApp.exe\"\r\n");
            return n + 3;
        }

        private static int Copy(string from, string to)
        {
            var n = 0;
            Directory.CreateDirectory(to);
            foreach (var f in Directory.GetFiles(from))
            {
                if (string.Equals(Path.GetFileName(f), PortableFile, StringComparison.OrdinalIgnoreCase)) continue;
                File.Copy(f, Path.Combine(to, Path.GetFileName(f))); n++;
            }
            foreach (var d in Directory.GetDirectories(from)) n += Copy(d, Path.Combine(to, Path.GetFileName(d)));
            return n;
        }
    }
}
