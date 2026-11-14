using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace SmartInspection
{
    // =========================================================================
    // Ghi log kết quả ra Excel theo cột người dùng tự cài.
    // Mỗi dòng được ghi ngay vào file nhật ký (_data\*.csv) để không mất dữ liệu,
    // sau đó file .xlsx được tạo lại (nếu file Excel đang mở thì sẽ ghi lại sau).
    // =========================================================================
    public class ExcelLogger : IDisposable
    {
        private readonly object sync = new object();
        private readonly Timer flushTimer;
        private Recipe recipe;
        private string folder;
        private string currentName;
        private List<string[]> rows = new List<string[]>();
        private bool dirty;
        private bool lockedWarned;

        public string CurrentFile { get; private set; } = "";
        public string Status { get; private set; } = "";

        public ExcelLogger()
        {
            flushTimer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
        }

        public void Configure(Recipe r, string logFolder)
        {
            lock (sync)
            {
                FlushCore();
                recipe = r;
                folder = logFolder;
                currentName = null;
                rows = new List<string[]>();
            }
        }

        private LogConfig Cfg => recipe.Log;

        // --------------------------------------------------------------
        public void Write(CycleResult cycle, PointResult point, Counters counters)
        {
            if (recipe == null || !Cfg.Enabled || Cfg.Columns.Count == 0) return;
            lock (sync)
            {
                DateTime now = point != null ? point.Time : (cycle.End == default(DateTime) ? DateTime.Now : cycle.End);
                EnsureFile(now);
                string[] row = BuildRow(cycle, point, counters, now, rows.Count + 1);
                rows.Add(row);
                AppendJournal(row);
                dirty = true;
                flushTimer.Change(300, Timeout.Infinite);
            }
        }

        public static string[] Headers(LogConfig cfg) { return cfg.Columns.Select(c => c.Header ?? "").ToArray(); }

        private string ResolveName(DateTime t)
        {
            DateTime prodDay = t.AddHours(-Math.Max(0, Math.Min(23, Cfg.DayStartHour)));
            string name = (Cfg.FileNamePattern ?? "{recipe}_{yyyy}{MM}{dd}")
                .Replace("{recipe}", recipe.Name)
                .Replace("{yyyy}", prodDay.ToString("yyyy"))
                .Replace("{MM}", prodDay.ToString("MM"))
                .Replace("{dd}", prodDay.ToString("dd"))
                .Replace("{HH}", t.ToString("HH"))
                .Replace("{shift}", Shift(t));
            name = InspectionEngine.Safe(name);
            return string.IsNullOrWhiteSpace(name) ? "log" : name;
        }

        private string Shift(DateTime t)
        {
            int start = Math.Max(0, Math.Min(23, Cfg.DayStartHour));
            int h = (t.Hour - start + 24) % 24;
            return h < 12 ? "Day" : "Night";
        }

        private string JournalPath(string name) { return Path.Combine(folder, "_data", name + ".csv"); }
        private string XlsxPath(string name) { return Path.Combine(folder, name + ".xlsx"); }

        private void EnsureFile(DateTime t)
        {
            string name = ResolveName(t);
            if (name == currentName) return;
            FlushCore();
            currentName = name;
            CurrentFile = XlsxPath(name);
            rows = new List<string[]>();

            string journal = JournalPath(name);
            string header = string.Join("\t", Headers(Cfg).Select(Escape));
            if (File.Exists(journal))
            {
                string[] lines = File.ReadAllLines(journal, Encoding.UTF8);
                if (lines.Length > 0 && lines[0] == header)
                {
                    rows = lines.Skip(1).Where(l => l.Length > 0).Select(l => l.Split('\t').Select(Unescape).ToArray()).ToList();
                    return;
                }
                // Đã đổi cấu hình cột trong ngày -> cất file cũ, bắt đầu file mới
                string suffix = "_old_" + DateTime.Now.ToString("HHmmss");
                File.Move(journal, JournalPath(name + suffix));
                if (File.Exists(CurrentFile))
                {
                    try { File.Move(CurrentFile, XlsxPath(name + suffix)); } catch { }
                }
                AppLog.Info(L.F("Cấu hình cột log đã thay đổi, file cũ đổi tên thành {0}", "Log columns changed, old file renamed to {0}", name + suffix));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(journal));
            File.WriteAllText(journal, header + Environment.NewLine, Encoding.UTF8);
        }

        private void AppendJournal(string[] row)
        {
            File.AppendAllText(JournalPath(currentName), string.Join("\t", row.Select(Escape)) + Environment.NewLine, Encoding.UTF8);
        }

        private static string Escape(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n"); }

        private static string Unescape(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    sb.Append(n == 't' ? '\t' : n == 'n' ? '\n' : n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        // --------------------------------------------------------------
        private string[] BuildRow(CycleResult cycle, PointResult point, Counters counters, DateTime now, int rowNo)
        {
            var cols = Cfg.Columns;
            var row = new string[cols.Count];
            for (int i = 0; i < cols.Count; i++)
            {
                try { row[i] = CellValue(cols[i], cycle, point, counters, now, rowNo); }
                catch { row[i] = ""; }
            }
            return row;
        }

        private PointResult ResolvePoint(LogColumn c, CycleResult cycle, PointResult point)
        {
            if (!string.IsNullOrWhiteSpace(c.Point))
            {
                PointResult p;
                return cycle.Points.TryGetValue(c.Point, out p) ? p : null;
            }
            return point ?? cycle.Points.Values.FirstOrDefault();
        }

        private string ResultText(bool ok) { return ok ? Cfg.OkText : Cfg.NgText; }

        private string CellValue(LogColumn c, CycleResult cycle, PointResult point, Counters counters, DateTime now, int rowNo)
        {
            var inv = CultureInfo.InvariantCulture;
            PointResult p;
            switch (c.Source)
            {
                case LogSource.RowNo: return rowNo.ToString(inv);
                case LogSource.Date: return now.ToString(string.IsNullOrWhiteSpace(c.Format) ? "yyyy-MM-dd" : c.Format);
                case LogSource.Time: return now.ToString(string.IsNullOrWhiteSpace(c.Format) ? "HH:mm:ss" : c.Format);
                case LogSource.DateTime: return now.ToString(string.IsNullOrWhiteSpace(c.Format) ? "yyyy-MM-dd HH:mm:ss" : c.Format);
                case LogSource.Recipe: return recipe.Name;
                case LogSource.CycleResult:
                    if (point != null && Cfg.RowMode == LogRowMode.PerPoint) return ResultText(point.Ok);
                    return ResultText(cycle.Ok);
                case LogSource.CycleTimeMs:
                    double ms = cycle.End == default(DateTime) ? (DateTime.Now - cycle.Start).TotalMilliseconds : cycle.TimeMs;
                    return Math.Round(ms, 1).ToString(inv);
                case LogSource.PointName:
                    p = ResolvePoint(c, cycle, point);
                    return p == null ? c.Point : p.PointName;
                case LogSource.PointResult:
                    p = ResolvePoint(c, cycle, point);
                    return p == null ? "" : ResultText(p.Ok);
                case LogSource.PointValue:
                    p = ResolvePoint(c, cycle, point);
                    if (p == null) return "";
                    ValueItem v = p.Find(c.Field);
                    if (v == null) return "";
                    return v.Number.HasValue ? v.Number.Value.ToString("R", inv) : v.Text;
                case LogSource.PointTimeMs:
                    p = ResolvePoint(c, cycle, point);
                    return p == null ? "" : Math.Round(p.TimeMs, 1).ToString(inv);
                case LogSource.PointMessage:
                    p = ResolvePoint(c, cycle, point);
                    return p == null ? "" : p.Message;
                case LogSource.ImagePath:
                    p = ResolvePoint(c, cycle, point);
                    return p == null ? "" : p.ImagePath;
                case LogSource.Constant: return c.Field ?? "";
                case LogSource.Counter:
                    string f = (c.Field ?? "").Trim().ToLowerInvariant();
                    if (f == "ok") return counters.Ok.ToString(inv);
                    if (f == "ng") return counters.Ng.ToString(inv);
                    if (f == "yield") return Math.Round(counters.Yield, 2).ToString(inv);
                    return counters.Total.ToString(inv);
            }
            return "";
        }

        private static CellKind KindOf(LogColumn c)
        {
            switch (c.Source)
            {
                case LogSource.RowNo:
                case LogSource.CycleTimeMs:
                case LogSource.PointValue:
                case LogSource.PointTimeMs:
                case LogSource.Counter:
                    return CellKind.Number;
                case LogSource.CycleResult:
                case LogSource.PointResult:
                    return CellKind.Result;
            }
            return CellKind.Text;
        }

        // --------------------------------------------------------------
        public void Flush()
        {
            lock (sync) FlushCore();
        }

        private void FlushCore()
        {
            if (!dirty || currentName == null || recipe == null) return;
            var spec = new SheetSpec
            {
                SheetName = Cfg.SheetName,
                Title = (Cfg.Title ?? "").Replace("{recipe}", recipe.Name).Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd")),
                Headers = Headers(Cfg).ToList(),
                Widths = Cfg.Columns.Select(c => c.Width).ToList(),
                Kinds = Cfg.Columns.Select(KindOf).ToList(),
                NumberFormats = Cfg.Columns.Select(c => KindOf(c) == CellKind.Number ? (c.Format ?? "") : "").ToList(),
                ColorResult = Cfg.ColorResult,
                OkText = Cfg.OkText,
                NgText = Cfg.NgText
            };
            string target = XlsxPath(currentName);
            string tmp = Path.Combine(folder, "_data", currentName + ".tmp.xlsx");
            try
            {
                XlsxWriter.Write(tmp, spec, rows);
                File.Copy(tmp, target, true);
                File.Delete(tmp);
                dirty = false;
                lockedWarned = false;
                Status = L.F("Đã ghi {0} dòng", "{0} rows written", rows.Count);
            }
            catch (IOException ex)
            {
                Status = L.T("File Excel đang mở - sẽ ghi lại sau", "Excel file is open - will retry later");
                if (!lockedWarned) AppLog.Error(L.F("Không ghi được {0}: {1}. Dữ liệu vẫn được lưu, sẽ ghi lại khi file được đóng.",
                    "Cannot write {0}: {1}. Data is kept and will be written when the file is closed.", target, ex.Message));
                lockedWarned = true;
                flushTimer.Change(10000, Timeout.Infinite);
            }
            catch (Exception ex)
            {
                Status = L.T("Lỗi ghi Excel", "Excel write error");
                AppLog.Error(L.T("Lỗi ghi Excel: ", "Excel write error: ") + ex.Message);
            }
        }

        // Tạo file mẫu (chỉ header) để xem trước cấu hình cột
        public static void WritePreview(string path, Recipe r)
        {
            var spec = new SheetSpec
            {
                SheetName = r.Log.SheetName,
                Title = (r.Log.Title ?? "").Replace("{recipe}", r.Name).Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd")),
                Headers = Headers(r.Log).ToList(),
                Widths = r.Log.Columns.Select(c => c.Width).ToList(),
                Kinds = r.Log.Columns.Select(KindOf).ToList(),
                NumberFormats = r.Log.Columns.Select(c => KindOf(c) == CellKind.Number ? (c.Format ?? "") : "").ToList(),
                ColorResult = r.Log.ColorResult,
                OkText = r.Log.OkText,
                NgText = r.Log.NgText
            };
            XlsxWriter.Write(path, spec, new List<string[]>());
        }

        public void Dispose()
        {
            Flush();
            flushTimer.Dispose();
        }
    }
}
