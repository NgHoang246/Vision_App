using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    /// <summary>Rẽ nhánh theo bảng điều kiện trên đầu vào A, B, C (nối bằng VÀ/HOẶC).</summary>
    public sealed class ConditionNode : NodeType
    {
        public override string Key => "condition";
        public override string Category => "Logic";
        public override string Label => "Điều kiện";
        public override string Icon => "◆";
        public override string ToolName => "Logic";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("A", "A", PortType.Value, true),
            new PortSpec("B", "B", PortType.Value, true),
            new PortSpec("C", "C", PortType.Value, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("t", "đúng", PortType.Flow),
            new PortSpec("f", "sai", PortType.Flow),
        };

        public static string OpLabel(CompareOp op)
        {
            switch (op)
            {
                case CompareOp.InRange: return "∈";
                case CompareOp.Equal: return "=";
                case CompareOp.NotEqual: return "≠";
                case CompareOp.Greater: return ">";
                default: return "<";
            }
        }

        public override string Describe(FlowNode node)
        {
            if (node.Rules.Count == 0) return "Chưa có điều kiện";
            var join = node.Join == JoinMode.And ? " VÀ " : " HOẶC ";
            return string.Join(join, node.Rules.Select(r => r.Op == CompareOp.InRange
                ? $"{r.Source}∈[{r.A};{r.B}]" : $"{r.Source}{OpLabel(r.Op)}{r.A}"));
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var node = ctx.Node;
            var res = new NodeResult { Ms = 0.1 };
            var used = new List<bool>();
            foreach (var rule in node.Rules)
            {
                var link = ctx.Document.LinkInto(node.Id, rule.Source);
                var rhs = rule.Op == CompareOp.InRange ? $"[{rule.A}; {rule.B}]" : rule.A;
                if (link == null) { res.Details.Add(new DetailLine(null, $"{rule.Source} chưa nối · bỏ qua")); continue; }
                var v = ctx.In(rule.Source);
                if (v == null)
                {
                    used.Add(false);
                    res.Details.Add(new DetailLine(false, $"{rule.Source} ({ctx.Document.Find(link.FromNode)?.Name}) không có giá trị"));
                    continue;
                }
                var ok = Evaluate(v, rule);
                used.Add(ok);
                res.Details.Add(new DetailLine(ok, $"{rule.Source} = {Format(v)} {OpLabel(rule.Op)} {rhs}"));
            }
            if (used.Count == 0)
            {
                // Không kiểm được điều kiện nào (chưa nối A/B/C…) thì không được coi là đạt
                res.Status = NodeStatus.Error;
                res.Summary = "Chưa nối điều kiện nào — chọn nguồn cho A / B / C";
                res.Outputs["t"] = false; res.Outputs["f"] = false;
                return res;
            }
            var pass = node.Join == JoinMode.Or ? used.Any(x => x) : used.All(x => x);
            res.Status = pass ? NodeStatus.Ok : NodeStatus.Ng;
            res.Outputs["t"] = pass;
            res.Outputs["f"] = !pass;
            res.Summary = pass ? "Đúng → nhánh \"đúng\"" : "Sai → nhánh \"sai\"";
            return res;
        }

        public static bool Evaluate(object v, ConditionRule rule)
        {
            if (v is bool b)
            {
                var want = IsTrue(rule.A);
                return rule.Op == CompareOp.NotEqual ? b != want : b == want;
            }
            if (v is string s)
            {
                var eq = string.Equals(s, rule.A, StringComparison.OrdinalIgnoreCase);
                return rule.Op == CompareOp.NotEqual ? !eq : eq;
            }
            var x = Convert.ToDouble(v, CultureInfo.InvariantCulture);
            var a = ParseD(rule.A);
            switch (rule.Op)
            {
                case CompareOp.InRange: return x >= a && x <= ParseD(rule.B);
                case CompareOp.Equal: return Math.Abs(x - a) < 1e-9;
                case CompareOp.NotEqual: return Math.Abs(x - a) >= 1e-9;
                case CompareOp.Greater: return x > a;
                default: return x < a;
            }
        }

        private static bool IsTrue(string s) =>
            s != null && (s.Equals("đúng", StringComparison.OrdinalIgnoreCase) || s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1");

        private static double ParseD(string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;

        public static string Format(object v)
        {
            if (v is bool b) return b ? "đúng" : "sai";
            if (v is double d) return d == Math.Floor(d) ? d.ToString("0", CultureInfo.InvariantCulture) : d.ToString("0.000", CultureInfo.InvariantCulture);
            if (v is int i) return i.ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Node cuối mỗi nhánh: đặt OK/NG, loại lỗi; app gửi về PLC và publish.</summary>
    public sealed class ResultNode : NodeType
    {
        public override string Key => "result";
        public override string Category => "Kết quả & I/O";
        public override string Label => "Kết quả";
        public override string Icon => "■";
        public override string ToolName => "Kết quả → PLC";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { new PortSpec("run", "Khi", PortType.Flow) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("res", "Kết quả", ParamKind.Choice, "OK", null, "OK", "NG"),
            new ParamSpec("defect", "Loại lỗi", ParamKind.Choice, "—", null, "—", "Xước", "Móp", "Thiếu chi tiết", "Sai kích thước", "Bẩn"),
            new ParamSpec("plc", "Gửi về PLC", ParamKind.Choice, "Có", null, "Có", "Không"),
        };

        public static bool IsNg(FlowNode n) => n.Params.TryGetValue("res", out var r) && r == "NG";

        public override string Describe(FlowNode node) => IsNg(node) ? $"NG · {node.Params["defect"]}" : "OK";

        public override NodeResult Execute(NodeContext ctx)
        {
            var ng = IsNg(ctx.Node);
            var plc = ctx.Text("plc") == "Có" ? " → PLC" : "";
            return NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, ng ? $"NG · {ctx.Text("defect")}{plc}" : $"OK{plc}", 0.2);
        }
    }

    /// <summary>Đưa kết quả và ảnh sang Python/Claude qua Redis (bản thật dùng InspectionPublisher).</summary>
    public sealed class PublishNode : NodeType
    {
        public override string Key => "publish";
        public override string Category => "Kết quả & I/O";
        public override string Label => "Gửi Python / Claude";
        public override string Icon => "⇪";
        public override string ToolName => "Redis publish";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("run", "Khi", PortType.Flow),
            new PortSpec("img", "Ảnh", PortType.Image, true),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("reason", "Lý do gửi", ParamKind.Choice, "Gần ngưỡng", null, "Gần ngưỡng", "Luôn gửi", "Lấy mẫu 2%"),
        };

        public override NodeResult Execute(NodeContext ctx) =>
            NodeResult.Of(NodeStatus.Ok, $"Đã đưa vào hàng đợi ({ctx.Text("reason")})", 0.4);
    }
}
