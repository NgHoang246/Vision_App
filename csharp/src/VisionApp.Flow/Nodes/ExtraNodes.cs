using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    // Node logic, đo lường hình học và đầu ra — chạy trong app, không cần VisionPro.

    internal static class Fmt
    {
        public static string N(double v) => v.ToString(Math.Abs(v - Math.Round(v)) < 1e-9 ? "0" : "0.###", CultureInfo.InvariantCulture);
        public static double? D(object v)
        {
            switch (v)
            {
                case double d: return d;
                case int i: return i;
                case bool b: return b ? 1 : 0;
                case string s when double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var x): return x;
                default: return null;
            }
        }
    }

    // ---------------- Logic ----------------

    /// <summary>Rẽ nhiều nhánh theo giá trị (ví dụ mã sản phẩm đọc được → chạy kiểm tra khác nhau).</summary>
    public sealed class SwitchNode : NodeType
    {
        public override string Key => "switch";
        public override string Category => "Logic";
        public override string Label => "Rẽ nhiều nhánh";
        public override string Icon => "⑂";
        public override string ToolName => "Logic";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { new PortSpec("val", "Giá trị", PortType.Value) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("c1", "trường hợp 1", PortType.Flow),
            new PortSpec("c2", "trường hợp 2", PortType.Flow),
            new PortSpec("d", "khác", PortType.Flow),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("case1", "Trường hợp 1 (chứa)", ParamKind.Text, "ABC-01"),
            new ParamSpec("case2", "Trường hợp 2 (chứa)", ParamKind.Text, "ABC-02"),
        };
        public override string Describe(FlowNode n) => $"1: \"{ParamDisplay(n, "case1")}\" · 2: \"{ParamDisplay(n, "case2")}\"";

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = Convert.ToString(ctx.In("val"), CultureInfo.InvariantCulture) ?? "";
            bool Match(string c) => !string.IsNullOrEmpty(c) && v.IndexOf(c, StringComparison.OrdinalIgnoreCase) >= 0;
            var c1 = Match(ctx.Text("case1"));
            var c2 = !c1 && Match(ctx.Text("case2"));
            var res = NodeResult.Of(NodeStatus.Ok, $"\"{v}\" → {(c1 ? "trường hợp 1" : c2 ? "trường hợp 2" : "khác")}", 0.1);
            res.Outputs["c1"] = c1; res.Outputs["c2"] = c2; res.Outputs["d"] = !c1 && !c2;
            return res;
        }
    }

    /// <summary>Tính biểu thức số trên đầu vào a, b và biến toàn cục (Var.Ten).</summary>
    public sealed class ExpressionNode : NodeType
    {
        public override string Key => "expr";
        public override string Category => "Logic";
        public override string Label => "Biểu thức";
        public override string Icon => "ƒ";
        public override string ToolName => "Logic";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("a", "a", PortType.Number),
            new PortSpec("b", "b", PortType.Number, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("y", "Kết quả", PortType.Number),
            new PortSpec("ok", "Khác 0", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("expr", "Biểu thức", ParamKind.Text, "a * 1.0") };
        public override string Describe(FlowNode n) => "y = " + ParamDisplay(n, "expr");

        public override NodeResult Execute(NodeContext ctx)
        {
            var a = Fmt.D(ctx.In("a")); var b = Fmt.D(ctx.In("b"));
            double y;
            try
            {
                y = Expression.Evaluate(ctx.Text("expr"), name =>
                    name == "a" ? a : name == "b" ? b : ctx.GlobalNumber(name));
            }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, "Biểu thức lỗi: " + ex.Message); }
            var res = NodeResult.Of(NodeStatus.Ok, "y = " + Fmt.N(y), 0.1);
            res.Outputs["y"] = y;
            res.Outputs["ok"] = Math.Abs(y) > 1e-12;
            return res;
        }
    }

    /// <summary>Đọc biến toàn cục (Var.Ten) làm đầu vào cho node khác.</summary>
    public sealed class VariableNode : NodeType
    {
        public override string Key => "var";
        public override string Category => "Logic";
        public override string Label => "Biến toàn cục";
        public override string Icon => "𝑥";
        public override string ToolName => "Logic";
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("v", "Số", PortType.Number),
            new PortSpec("s", "Chuỗi", PortType.String),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("name", "Tên biến", ParamKind.Text, "NguongXuoc") };
        public override string Describe(FlowNode n) => "Var." + ParamDisplay(n, "name");

        public override NodeResult Execute(NodeContext ctx)
        {
            var name = ctx.Text("name");
            var raw = ctx.Global(name);
            if (raw == null) return NodeResult.Of(NodeStatus.Error, $"Không có biến Var.{name}");
            var res = NodeResult.Of(NodeStatus.Ok, $"Var.{name} = {raw}");
            res.Outputs["s"] = raw;
            var d = Fmt.D(raw);
            if (d.HasValue) res.Outputs["v"] = d.Value;
            return res;
        }
    }

    // ---------------- Đo lường hình học ----------------

    public sealed class DistancePointPointNode : NodeType
    {
        public override string Key => "distpp";
        public override string Category => "Đo lường";
        public override string Label => "Khoảng cách điểm–điểm";
        public override string Icon => "↔";
        public override string ToolName => "Hình học";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("a", "Điểm A", PortType.Geometry),
            new PortSpec("b", "Điểm B", PortType.Geometry),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { new PortSpec("d", "Khoảng cách", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("scale", "Hệ số (đơn vị / pixel)", ParamKind.Number, "1") };

        public override NodeResult Execute(NodeContext ctx)
        {
            var a = GeometryMath.AsPoint(ctx.In("a")); var b = GeometryMath.AsPoint(ctx.In("b"));
            if (a == null || b == null) return NodeResult.Of(NodeStatus.Error, "Đầu vào phải là điểm / đường tròn");
            var d = GeometryMath.Distance(a, b) * ctx.Number("scale");
            var res = NodeResult.Of(NodeStatus.Ok, "Khoảng cách " + Fmt.N(d), 0.05);
            res.Outputs["d"] = d;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { new PointD(a.X, a.Y), new PointD(b.X, b.Y) }, Color = GraphicColor.Info });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = "Khoảng cách " + Fmt.N(d), Color = GraphicColor.Info });
            return res;
        }
    }

    public sealed class DistancePointLineNode : NodeType
    {
        public override string Key => "distpl";
        public override string Category => "Đo lường";
        public override string Label => "Khoảng cách điểm–đường";
        public override string Icon => "⊥";
        public override string ToolName => "Hình học";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("a", "Điểm", PortType.Geometry),
            new PortSpec("b", "Đường", PortType.Geometry),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { new PortSpec("d", "Khoảng cách", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("scale", "Hệ số (đơn vị / pixel)", ParamKind.Number, "1") };

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = GeometryMath.AsPoint(ctx.In("a"));
            if (p == null || !(ctx.In("b") is LineG l)) return NodeResult.Of(NodeStatus.Error, "Cần một điểm và một đường thẳng");
            var d = GeometryMath.Distance(p, l) * ctx.Number("scale");
            var res = NodeResult.Of(NodeStatus.Ok, "Khoảng cách " + Fmt.N(d), 0.05);
            res.Outputs["d"] = d;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = "Điểm–đường " + Fmt.N(d), Color = GraphicColor.Info });
            return res;
        }
    }

    public sealed class AngleLineLineNode : NodeType
    {
        public override string Key => "angle";
        public override string Category => "Đo lường";
        public override string Label => "Góc giữa 2 đường";
        public override string Icon => "∠";
        public override string ToolName => "Hình học";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("a", "Đường 1", PortType.Geometry),
            new PortSpec("b", "Đường 2", PortType.Geometry),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { new PortSpec("ang", "Góc (°)", PortType.Number) };

        public override NodeResult Execute(NodeContext ctx)
        {
            if (!(ctx.In("a") is LineG a) || !(ctx.In("b") is LineG b)) return NodeResult.Of(NodeStatus.Error, "Cần hai đường thẳng");
            var ang = GeometryMath.AngleDeg(a, b);
            var res = NodeResult.Of(NodeStatus.Ok, $"Góc {ang:0.00}°", 0.05);
            res.Outputs["ang"] = ang;
            return res;
        }
    }

    // ---------------- Đầu ra ----------------

    /// <summary>Lưu ảnh (ví dụ ảnh NG) vào thư mục. Ảnh VisionPro chuyển qua FrameImaging.ToBitmap.</summary>
    public sealed class SaveImageNode : NodeType
    {
        public override string Key => "saveimg";
        public override string Category => "Kết quả & I/O";
        public override string Label => "Lưu ảnh";
        public override string Icon => "⤓";
        public override string ToolName => "Ghi file";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("run", "Khi", PortType.Flow),
            new PortSpec("img", "Ảnh", PortType.Image),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("folder", "Thư mục", ParamKind.Text, @"D:\VisionApp\NG") { Browse = "folder" },
            new ParamSpec("fmt", "Định dạng", ParamKind.Choice, "PNG", null, "PNG", "BMP", "JPG"),
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "folder")} · {ParamDisplay(n, "fmt")}";

        public override NodeResult Execute(NodeContext ctx)
        {
            var img = ctx.In("img");
            var raw = img is FrameInput f ? f.Image : img;
            var bmp = FrameImaging.ToBitmap?.Invoke(raw);
            if (bmp == null) return NodeResult.Of(NodeStatus.Ok, "Ảnh giả lập: bỏ qua lưu file", 0.1);
            var fmt = ctx.Text("fmt");
            var ext = fmt == "BMP" ? "bmp" : fmt == "JPG" ? "jpg" : "png";
            var dir = Path.Combine(ctx.Text("folder"), DateTime.Now.ToString("yyyyMMdd"));
            var file = Path.Combine(dir, $"{ctx.Document.CameraId}_{DateTime.Now:HHmmss_fff}_{ctx.Frame.Index}.{ext}");
            try
            {
                Directory.CreateDirectory(dir);
                using (bmp)
                    bmp.Save(file, fmt == "BMP" ? System.Drawing.Imaging.ImageFormat.Bmp : fmt == "JPG" ? System.Drawing.Imaging.ImageFormat.Jpeg : System.Drawing.Imaging.ImageFormat.Png);
            }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, "Không lưu được ảnh: " + ex.Message); }
            return NodeResult.Of(NodeStatus.Ok, "Đã lưu " + Path.GetFileName(file));
        }
    }

    /// <summary>Ghi một dòng log khi nhánh chạy (hiện ở bảng kết quả; lúc sản xuất ghi vào log của trạm).</summary>
    public sealed class LogNode : NodeType
    {
        public override string Key => "log";
        public override string Category => "Kết quả & I/O";
        public override string Label => "Ghi log";
        public override string Icon => "≡";
        public override string ToolName => "Log";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("run", "Khi", PortType.Flow),
            new PortSpec("val", "Giá trị", PortType.Value, true),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("msg", "Nội dung", ParamKind.Text, "NG cạnh trái") };

        public static event Action<string> Logged;

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = ctx.In("val");
            var line = ctx.Text("msg") + (v != null ? ": " + Convert.ToString(v, CultureInfo.InvariantCulture) : "");
            Logged?.Invoke($"{ctx.Document.CameraId} ảnh {ctx.Frame.Index}: {line}");
            return NodeResult.Of(NodeStatus.Ok, line, 0.05);
        }
    }

    /// <summary>
    /// Kiểm tra giới hạn Min/Max cho tối đa 4 giá trị số (giống bảng output Min–Max của SmartInspection).
    /// Đạt khi mọi giá trị đã nối nằm trong [Min; Max]. Lề (margin) = khoảng cách nhỏ nhất tới giới hạn / độ rộng dải.
    /// </summary>
    public sealed class LimitNode : NodeType
    {
        private static readonly string[] Keys = { "a", "b", "c", "d" };

        public override string Key => "limit";
        public override string Category => "Logic";
        public override string Label => "Kiểm tra giới hạn";
        public override string Icon => "⇔";
        public override string ToolName => "Logic";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("a", "A", PortType.Number),
            new PortSpec("b", "B", PortType.Number, true),
            new PortSpec("c", "C", PortType.Number, true),
            new PortSpec("d", "D", PortType.Number, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("ok", "Đạt", PortType.Bool),
            new PortSpec("ngCount", "Số giá trị ngoài", PortType.Number),
            new PortSpec("margin", "Lề nhỏ nhất", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("minA", "A min", ParamKind.Number, "0"), new ParamSpec("maxA", "A max", ParamKind.Number, "100"),
            new ParamSpec("minB", "B min", ParamKind.Number, "0"), new ParamSpec("maxB", "B max", ParamKind.Number, "100"),
            new ParamSpec("minC", "C min", ParamKind.Number, "0"), new ParamSpec("maxC", "C max", ParamKind.Number, "100"),
            new ParamSpec("minD", "D min", ParamKind.Number, "0"), new ParamSpec("maxD", "D max", ParamKind.Number, "100"),
        };

        public override string Describe(FlowNode n) => $"A ∈ [{ParamDisplay(n, "minA")}; {ParamDisplay(n, "maxA")}]";

        public override NodeResult Execute(NodeContext ctx)
        {
            var ng = 0; var count = 0; var margin = double.PositiveInfinity;
            var lines = new List<DetailLine>(); var bad = new List<string>();
            foreach (var k in Keys)
            {
                var raw = ctx.In(k);
                if (raw == null) continue;
                var u = k.ToUpperInvariant();
                var dv = Fmt.D(raw);
                if (dv == null) return NodeResult.Of(NodeStatus.Error, $"{u} không phải số");
                var v = dv.Value;
                var lo = ctx.Number("min" + u); var hi = ctx.Number("max" + u);
                if (hi < lo) return NodeResult.Of(NodeStatus.Error, $"{u}: max < min");
                count++;
                var ok = v >= lo && v <= hi;
                if (!ok) { ng++; bad.Add($"{u}={Fmt.N(v)}"); }
                var range = hi - lo;
                var m = range > 0 ? Math.Min(v - lo, hi - v) / range : (ok ? 0 : -1);
                margin = Math.Min(margin, m);
                lines.Add(new DetailLine(ok, $"{u} = {Fmt.N(v)} ∈ [{Fmt.N(lo)}; {Fmt.N(hi)}]"));
            }
            if (count == 0) return NodeResult.Of(NodeStatus.Error, "Chưa nối giá trị nào");
            var res = NodeResult.Of(ng == 0 ? NodeStatus.Ok : NodeStatus.Ng,
                ng == 0 ? $"{count} giá trị trong giới hạn" : "Ngoài giới hạn: " + string.Join(", ", bad), 0.1);
            res.Details.AddRange(lines);
            res.Outputs["ok"] = ng == 0;
            res.Outputs["ngCount"] = (double)ng;
            res.Outputs["margin"] = Math.Round(margin, 3);
            return res;
        }
    }
}

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Đường ghi PLC cho node <see cref="PlcWriteNode"/>. App gán khi bắt đầu chạy sản xuất (AUTO, PLC đã kết nối) và bỏ khi dừng,
    /// nên chạy thử trong màn chỉnh không bao giờ ghi lên PLC.
    /// </summary>
    public static class PlcHooks
    {
        /// <summary>Ghi một thanh ghi giữ (địa chỉ, giá trị 0..65535). null: không ở chế độ sản xuất.</summary>
        public static System.Action<int, int> Write { get; set; }

        /// <summary>Đang chạy sản xuất (module gửi / ghi file chỉ tác động ra ngoài khi cờ này bật).</summary>
        public static bool InProduction => Write != null;
    }

    /// <summary>Ghi một giá trị (giá trị đo, số đếm…) vào thanh ghi PLC khi chạy sản xuất.</summary>
    public sealed class PlcWriteNode : NodeType
    {
        public override string Key => "plcwrite";
        public override string Category => "Kết quả & I/O";
        public override string Label => "Ghi PLC";
        public override string Icon => "⇥";
        public override string ToolName => "Modbus TCP";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { new PortSpec("val", "Giá trị", PortType.Number, true) };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { new PortSpec("raw", "Giá trị ghi", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("reg", "Thanh ghi (D)", ParamKind.Number, "200"),
            new ParamSpec("scale", "Hệ số nhân", ParamKind.Number, "1"),
            new ParamSpec("value", "Giá trị khi không nối đầu vào", ParamKind.Number, "0"),
        };

        public override string Describe(FlowNode n) => $"→ D{ParamDisplay(n, "reg")}";

        /// <summary>Giá trị thanh ghi 16 bit: làm tròn, số âm ghi dạng bù hai, chặn trong khoảng short / ushort.</summary>
        public static int ToRegister(double v)
        {
            var r = Math.Round(v);
            if (r < short.MinValue) r = short.MinValue;
            if (r > ushort.MaxValue) r = ushort.MaxValue;
            return r < 0 ? (ushort)(short)r : (int)r;
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var reg = (int)Math.Round(ctx.Number("reg"));
            if (reg < 0 || reg > 65535) return NodeResult.Of(NodeStatus.Error, "Địa chỉ thanh ghi không hợp lệ");
            var raw = ctx.In("val");
            double v;
            if (raw != null)
            {
                var d = Fmt.D(raw);
                if (d == null) return NodeResult.Of(NodeStatus.Error, "Giá trị vào không phải số");
                v = d.Value;
            }
            else v = ctx.Number("value");
            var word = ToRegister(v * ctx.Number("scale"));
            NodeResult res;
            var write = PlcHooks.Write;
            if (write == null) res = NodeResult.Of(NodeStatus.Ok, $"D{reg} = {word} (chỉ ghi khi chạy sản xuất)", 0.01);
            else
            {
                try { write(reg, word); res = NodeResult.Of(NodeStatus.Ok, $"Đã ghi D{reg} = {word}", 0.5); }
                catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, $"Không ghi được D{reg}: {ex.Message}"); }
            }
            res.Outputs["raw"] = (double)word;
            return res;
        }
    }
}
