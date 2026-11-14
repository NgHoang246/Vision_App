using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace SmartInspection
{
    public enum CellKind { Text, Number, Result }

    public class SheetSpec
    {
        public string SheetName = "Data";
        public string Title = "";
        public List<string> Headers = new List<string>();
        public List<int> Widths = new List<int>();
        public List<CellKind> Kinds = new List<CellKind>();
        public List<string> NumberFormats = new List<string>();   // "" = General
        public bool ColorResult = true;
        public string OkText = "OK";
        public string NgText = "NG";
    }

    // =========================================================================
    // Ghi file .xlsx tối giản (SpreadsheetML) - không cần cài Office/thư viện ngoài.
    // =========================================================================
    public static class XlsxWriter
    {
        private const string NsMain = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private const string NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

        public static void Write(string path, SheetSpec spec, IList<string[]> rows)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Add(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                    "</Types>");
                Add(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                    "</Relationships>");
                Add(zip, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    $"<workbook xmlns=\"{NsMain}\" xmlns:r=\"{NsRel}\"><sheets>" +
                    $"<sheet name=\"{Esc(SheetName(spec.SheetName))}\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                Add(zip, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                    "</Relationships>");

                List<string> formats = spec.NumberFormats.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct().ToList();
                Add(zip, "xl/styles.xml", Styles(formats));
                Add(zip, "xl/worksheets/sheet1.xml", Sheet(spec, rows, formats));
            }
        }

        // Style index: 0 mặc định, 1 dữ liệu, 2 header, 3 tiêu đề, 4 OK, 5 NG, 6+i số theo định dạng i
        private static string Styles(List<string> formats)
        {
            var sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append($"<styleSheet xmlns=\"{NsMain}\">");
            if (formats.Count > 0)
            {
                sb.Append($"<numFmts count=\"{formats.Count}\">");
                for (int i = 0; i < formats.Count; i++) sb.Append($"<numFmt numFmtId=\"{164 + i}\" formatCode=\"{Esc(formats[i])}\"/>");
                sb.Append("</numFmts>");
            }
            sb.Append("<fonts count=\"5\">" +
                      "<font><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                      "<font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font>" +
                      "<font><b/><sz val=\"14\"/><name val=\"Calibri\"/></font>" +
                      "<font><b/><sz val=\"11\"/><color rgb=\"FF006100\"/><name val=\"Calibri\"/></font>" +
                      "<font><b/><sz val=\"11\"/><color rgb=\"FF9C0006\"/><name val=\"Calibri\"/></font>" +
                      "</fonts>");
            sb.Append("<fills count=\"5\">" +
                      "<fill><patternFill patternType=\"none\"/></fill>" +
                      "<fill><patternFill patternType=\"gray125\"/></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFD9E1F2\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFC6EFCE\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                      "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFFFC7CE\"/><bgColor indexed=\"64\"/></patternFill></fill>" +
                      "</fills>");
            sb.Append("<borders count=\"2\"><border><left/><right/><top/><bottom/><diagonal/></border>" +
                      "<border><left style=\"thin\"><color rgb=\"FFBFBFBF\"/></left><right style=\"thin\"><color rgb=\"FFBFBFBF\"/></right>" +
                      "<top style=\"thin\"><color rgb=\"FFBFBFBF\"/></top><bottom style=\"thin\"><color rgb=\"FFBFBFBF\"/></bottom><diagonal/></border></borders>");
            sb.Append("<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>");
            sb.Append($"<cellXfs count=\"{6 + formats.Count}\">");
            sb.Append("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyBorder=\"1\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\" vertical=\"center\" wrapText=\"1\"/></xf>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"2\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"3\" fillId=\"3\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf>");
            sb.Append("<xf numFmtId=\"0\" fontId=\"4\" fillId=\"4\" borderId=\"1\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\" applyBorder=\"1\" applyAlignment=\"1\"><alignment horizontal=\"center\"/></xf>");
            for (int i = 0; i < formats.Count; i++)
                sb.Append($"<xf numFmtId=\"{164 + i}\" fontId=\"0\" fillId=\"0\" borderId=\"1\" xfId=\"0\" applyNumberFormat=\"1\" applyBorder=\"1\"/>");
            sb.Append("</cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
            return sb.ToString();
        }

        private static string Sheet(SheetSpec spec, IList<string[]> rows, List<string> formats)
        {
            int nCol = Math.Max(1, spec.Headers.Count);
            bool hasTitle = !string.IsNullOrWhiteSpace(spec.Title);
            int headerRow = hasTitle ? 2 : 1;

            var sb = new StringBuilder(rows.Count * nCol * 40 + 1024);
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append($"<worksheet xmlns=\"{NsMain}\" xmlns:r=\"{NsRel}\">");
            sb.Append($"<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"{headerRow}\" topLeftCell=\"A{headerRow + 1}\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            sb.Append("<cols>");
            for (int c = 0; c < nCol; c++)
            {
                int w = c < spec.Widths.Count && spec.Widths[c] > 0 ? spec.Widths[c] : 12;
                sb.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{w}\" customWidth=\"1\"/>");
            }
            sb.Append("</cols><sheetData>");

            if (hasTitle)
                sb.Append($"<row r=\"1\" ht=\"24\" customHeight=\"1\">{TextCell("A1", spec.Title, 3)}</row>");

            sb.Append($"<row r=\"{headerRow}\">");
            for (int c = 0; c < spec.Headers.Count; c++) sb.Append(TextCell(Ref(c, headerRow), spec.Headers[c], 2));
            sb.Append("</row>");

            for (int r = 0; r < rows.Count; r++)
            {
                int rowNo = headerRow + 1 + r;
                sb.Append($"<row r=\"{rowNo}\">");
                string[] row = rows[r];
                for (int c = 0; c < nCol && c < row.Length; c++)
                {
                    string v = row[c] ?? "";
                    string cellRef = Ref(c, rowNo);
                    CellKind kind = c < spec.Kinds.Count ? spec.Kinds[c] : CellKind.Text;
                    double d;
                    if (kind == CellKind.Number && v.Length > 0 && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d))
                    {
                        string fmt = c < spec.NumberFormats.Count ? spec.NumberFormats[c] : "";
                        int style = string.IsNullOrWhiteSpace(fmt) ? 1 : 6 + formats.IndexOf(fmt);
                        sb.Append($"<c r=\"{cellRef}\" s=\"{style}\"><v>{d.ToString("R", CultureInfo.InvariantCulture)}</v></c>");
                    }
                    else
                    {
                        int style = 1;
                        if (spec.ColorResult && kind == CellKind.Result)
                        {
                            if (v == spec.OkText) style = 4;
                            else if (v == spec.NgText) style = 5;
                        }
                        sb.Append(TextCell(cellRef, v, style));
                    }
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData>");
            if (hasTitle && nCol > 1)
                sb.Append($"<mergeCells count=\"1\"><mergeCell ref=\"A1:{Ref(nCol - 1, 1)}\"/></mergeCells>");
            sb.Append("</worksheet>");
            return sb.ToString();
        }

        private static string TextCell(string cellRef, string text, int style)
        {
            if (string.IsNullOrEmpty(text)) return $"<c r=\"{cellRef}\" s=\"{style}\"/>";
            return $"<c r=\"{cellRef}\" t=\"inlineStr\" s=\"{style}\"><is><t xml:space=\"preserve\">{Esc(text)}</t></is></c>";
        }

        public static string Ref(int col, int row)
        {
            string s = "";
            int c = col + 1;
            while (c > 0)
            {
                int m = (c - 1) % 26;
                s = (char)('A' + m) + s;
                c = (c - 1) / 26;
            }
            return s + row;
        }

        private static string SheetName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) name = "Data";
            foreach (char ch in "[]:*?/\\") name = name.Replace(ch, '_');
            return name.Length > 31 ? name.Substring(0, 31) : name;
        }

        private static string Esc(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                switch (ch)
                {
                    case '&': sb.Append("&amp;"); break;
                    case '<': sb.Append("&lt;"); break;
                    case '>': sb.Append("&gt;"); break;
                    case '"': sb.Append("&quot;"); break;
                    default:
                        if (ch == '\t' || ch == '\n' || ch == '\r' || ch >= 0x20) sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        private static void Add(ZipArchive zip, string name, string content)
        {
            var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
            using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false))) w.Write(content);
        }
    }
}
