using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Vm;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>Kết quả của engine (NodeResult) → kết quả hiển thị của giao diện VisionMaster (DResult: bảng, đồ họa, ms).</summary>
    public static class ResultAdapter
    {
        public const string StatusLabel = "Trạng thái module";

        public static DResult From(NodeResult r, FlowNode node, NodeRegistry reg, double imageWidth)
        {
            var d = new DResult { Ms = r?.Ms ?? 0 };
            if (r == null) { d.Ok = false; d.Rows.Add(new DRow(StatusLabel, "Chưa chạy", false)); return d; }
            var placeholder = FlowEngine.IsPlaceholder(node);
            d.Ok = r.Status == NodeStatus.Ok || r.Status == NodeStatus.Skipped || r.Status == NodeStatus.Disabled || placeholder;
            // Bảng kết quả tự hiện dòng "Trạng thái module" từ Ok; ở đây chỉ thêm khi cần nói rõ (giả lập / lỗi / bỏ qua)
            if (placeholder) d.Rows.Add(new DRow("Engine", "Giả lập (chưa có engine thật, không tính OK/NG)"));
            else if (r.Status != NodeStatus.Ok && r.Status != NodeStatus.Ng) d.Rows.Add(new DRow("Tình trạng", StatusText(r.Status), r.Status == NodeStatus.Error ? false : (bool?)null));
            if (!string.IsNullOrWhiteSpace(r.Summary)) d.Rows.Add(new DRow("Tóm tắt", r.Summary));

            if (reg.TryGet(node.Type, out var type))
                foreach (var o in type.Outputs.Where(o => o.Type != PortType.Flow && o.Type != PortType.Image))
                {
                    var v = r.Output(o.Id);
                    if (v == null) continue;
                    var num = Num(v);
                    d.Rows.Add(new DRow(o.Label, FlowEditorViewModel.Format(v, o.Type), null, o.Id, num ?? 0));
                    if (d.Data == null && o.Type == PortType.String) d.Data = v as string;
                }
            foreach (var l in r.Details) d.Rows.Add(new DRow(l.Ok == null ? "·" : l.Ok.Value ? "✔" : "✘", l.Text, l.Ok));

            var labelY = 0;
            var step = Math.Max(18, imageWidth / 50);
            foreach (var g in r.Graphics)
            {
                var c = g.Color == GraphicColor.Ok ? "ok" : g.Color == GraphicColor.Ng ? "ng" : g.Color == GraphicColor.Roi ? "blue" : "info";
                switch (g.Kind)
                {
                    case GraphicKind.Polygon when g.Points.Count > 1:
                        d.Ov.Add(new DShape { T = "poly", C = c, Pts = g.Points.Select(p => new Point(p.X, p.Y)).ToList() });
                        break;
                    case GraphicKind.Line when g.Points.Count > 1:
                        d.Ov.Add(new DShape { T = "line", C = c, X1 = g.Points[0].X, Y1 = g.Points[0].Y, X2 = g.Points[1].X, Y2 = g.Points[1].Y });
                        break;
                    case GraphicKind.Cross when g.Points.Count > 0:
                        d.Ov.Add(new DShape { T = "cross", C = c, X = g.Points[0].X, Y = g.Points[0].Y, Size = 10 });
                        break;
                    case GraphicKind.Label:
                        d.Ov.Add(new DShape { T = "text", C = c, S = g.Text, X = step, Y = step * (1 + labelY++) });
                        break;
                }
            }
            return d;
        }

        private static double? Num(object v)
        {
            switch (v)
            {
                case bool b: return b ? 1 : 0;
                case string _: return null;
                case System.Collections.ICollection c: return c.Count;
                default:
                    try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return null; }
            }
        }

        public static string StatusText(NodeStatus s)
        {
            switch (s)
            {
                case NodeStatus.Ok: return "Thành công";
                case NodeStatus.Ng: return "Không đạt (NG)";
                case NodeStatus.Error: return "Lỗi";
                case NodeStatus.Skipped: return "Bỏ qua";
                case NodeStatus.Disabled: return "Đang tắt";
                default: return s.ToString();
            }
        }
    }
}
