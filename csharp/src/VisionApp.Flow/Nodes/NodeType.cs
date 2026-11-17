using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Một loại node. Mỗi loại bọc một tool VisionPro (CogPMAlignTool, CogBlobTool…) hoặc logic của app.
    /// Bản giả lập nằm trong Nodes/Simulated; bản VisionPro thật thay thế cùng Key.
    /// </summary>
    public abstract class NodeType
    {
        public abstract string Key { get; }
        public abstract string Category { get; }
        public abstract string Label { get; }
        public abstract string Icon { get; }
        /// <summary>Tên tool bên dưới, ví dụ "CogPMAlignTool".</summary>
        public abstract string ToolName { get; }
        public virtual IReadOnlyList<PortSpec> Inputs => Array.Empty<PortSpec>();
        public virtual IReadOnlyList<PortSpec> Outputs => Array.Empty<PortSpec>();
        public virtual IReadOnlyList<ParamSpec> Params => Array.Empty<ParamSpec>();

        public PortSpec Input(string id) => Inputs.FirstOrDefault(p => p.Id == id);
        public PortSpec Output(string id) => Outputs.FirstOrDefault(p => p.Id == id);

        /// <summary>Có hộp thoại editor VisionPro đầy đủ hay không.</summary>
        public bool HasVisionProEditor => ToolName.StartsWith("Cog", StringComparison.Ordinal);

        public abstract NodeResult Execute(NodeContext ctx);

        /// <summary>
        /// Cài đặt riêng của module cho hộp tham số (vùng ROI trên ảnh, thao tác một lần như "Lấy mẫu", "Hiệu chuẩn").
        /// null: module chỉ có tham số thường (ParamSpec). Tool VisionPro cấp cài đặt qua VisionProToolStore, không qua đây.
        /// </summary>
        public virtual Settings.ToolSettings CreateSettings(FlowDocument doc, FlowNode node, IDictionary<string, object> inputs) => null;

        /// <summary>Một dòng tóm tắt tham số khi node chưa chạy.</summary>
        public virtual string Describe(FlowNode node) =>
            Params.Count == 0 ? ToolName : $"{Params[0].Label}: {ParamDisplay(node, Params[0].Id)}";

        public static string ParamDisplay(FlowNode node, string id)
        {
            if (node.Bindings.TryGetValue(id, out var b)) return BindingLabel(b, null);
            return node.Params.TryGetValue(id, out var v) ? v : "";
        }

        public static string BindingLabel(ParamBinding b, FlowDocument doc)
        {
            switch (b.Kind)
            {
                case BindingKind.Global: return "Var." + b.Global;
                case BindingKind.Expression: return "= " + b.Expression;
                default:
                    var n = doc?.Find(b.Node);
                    return n == null ? $"{b.Node}.{b.Port}" : $"{n.Name}.{b.Port}";
            }
        }
    }

    /// <summary>Dữ liệu cho một lần chạy node: đầu vào đã nối, tham số đã giải liên kết, ảnh.</summary>
    public sealed class NodeContext
    {
        private readonly Func<string, object> _param;

        public NodeContext(FlowDocument doc, FlowNode node, FrameInput frame,
            IReadOnlyDictionary<string, object> inputs, Func<string, object> param)
        {
            Document = doc; Node = node; Frame = frame; Inputs = inputs; _param = param;
        }

        public FlowDocument Document { get; }
        public FlowNode Node { get; }
        public FrameInput Frame { get; }
        public IReadOnlyDictionary<string, object> Inputs { get; }

        /// <summary>Giá trị biến toàn cục theo tên (không có tiền tố "Var."); engine gán.</summary>
        public Func<string, string> Global { get; set; } = _ => null;

        /// <summary>Chạy lại trên ảnh hiện tại (nguồn ảnh không sang ảnh kế tiếp); engine gán từ FlowRun.HoldImage.</summary>
        public bool HoldImage { get; set; }

        /// <summary>Tên recipe đang chạy (engine gán).</summary>
        public string Recipe { get; set; } = "";

        /// <summary>Giá trị số của "Var.Ten" cho bộ tính biểu thức.</summary>
        public double? GlobalNumber(string name)
        {
            if (!name.StartsWith("Var.", StringComparison.Ordinal)) return null;
            return double.TryParse(Global(name.Substring(4)), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : (double?)null;
        }

        public object In(string id) => Inputs.TryGetValue(id, out var v) ? v : null;
        public T In<T>(string id) where T : class => In(id) as T;
        public object Param(string id) => _param(id);

        public double Number(string id)
        {
            var v = Param(id);
            if (v is double d) return d;
            if (v is int i) return i;
            if (v is bool bo) return bo ? 1 : 0;
            return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : 0;
        }

        public string Text(string id) => Convert.ToString(Param(id), CultureInfo.InvariantCulture) ?? "";

        /// <summary>Số ngẫu nhiên ổn định theo ảnh và node (chỉ dùng cho node giả lập).</summary>
        public Random Random() => new Random(Frame.Index * 131 + StableHash(Node.Id));

        private static int StableHash(string s)
        {
            unchecked
            {
                var h = (int)2166136261;
                foreach (var c in s) { h ^= c; h *= 16777619; }
                return h & 0x7fffffff;
            }
        }
    }
}
