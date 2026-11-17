using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VisionApp.Flow.Vm
{
    /// <summary>Một dòng biến toàn cục khi nhập / xuất tệp.</summary>
    public sealed class GlobalVarRow
    {
        public string Name, Type, Value, Remark;
    }

    /// <summary>
    /// Nhập / xuất biến toàn cục dạng CSV (VisionMaster: Import / Export ở cửa sổ Biến toàn cục).
    /// Cột: Tên, Kiểu (int / float / string), Giá trị, Ghi chú. Dòng đầu là tiêu đề.
    /// </summary>
    public static class GlobalCsv
    {
        public const string Header = "Tên,Kiểu,Giá trị,Ghi chú";
        private static readonly string[] Types = { "int", "float", "string" };

        public static string Write(IEnumerable<GlobalVarRow> rows)
        {
            var sb = new StringBuilder(Header).Append("\r\n");
            foreach (var r in rows) sb.Append(string.Join(",", new[] { r.Name, r.Type, r.Value, r.Remark }.Select(Esc))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>Đọc CSV; bỏ dòng tiêu đề và dòng trống. Ném FormatException khi tên trống / kiểu sai / trùng tên.</summary>
        public static List<GlobalVarRow> Read(string text)
        {
            var list = new List<GlobalVarRow>();
            var lines = (text ?? "").TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                var f = Split(lines[i]);
                if (i == 0 && f.Count > 0 && (f[0] == "Tên" || f[0].Equals("Name", StringComparison.OrdinalIgnoreCase))) continue;
                string F(int k) => k < f.Count ? f[k].Trim() : "";
                var r = new GlobalVarRow { Name = F(0), Type = F(1).ToLowerInvariant(), Value = f.Count > 2 ? f[2] : "", Remark = F(3) };
                if (r.Name.Length == 0) throw new FormatException($"Dòng {i + 1}: thiếu tên biến");
                if (r.Type.Length == 0) r.Type = "string";
                if (!Types.Contains(r.Type)) throw new FormatException($"Dòng {i + 1}: kiểu \"{r.Type}\" không hợp lệ (int / float / string)");
                if (list.Any(x => x.Name == r.Name)) throw new FormatException($"Dòng {i + 1}: trùng tên biến \"{r.Name}\"");
                list.Add(r);
            }
            return list;
        }

        private static string Esc(string s)
        {
            s = s ?? "";
            return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
        }

        private static List<string> Split(string line)
        {
            var res = new List<string>(); var sb = new StringBuilder(); var q = false;
            for (var i = 0; i < line.Length; i++)
            {
                var c = line[i];
                if (q)
                {
                    if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else if (c == '"') q = false;
                    else sb.Append(c);
                }
                else if (c == '"') q = true;
                else if (c == ',') { res.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(c);
            }
            res.Add(sb.ToString());
            return res;
        }
    }
}
