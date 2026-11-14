using System.Collections.Generic;
using System.Linq;

namespace VisionApp.Flow.Model
{
    /// <summary>Một flow của một camera trong một recipe. Lưu thành JSON.</summary>
    public sealed class FlowDocument
    {
        public const int CurrentSchemaVersion = 1;

        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public string Name { get; set; } = "";
        public string CameraId { get; set; } = "";
        public List<FlowNode> Nodes { get; set; } = new List<FlowNode>();
        public List<FlowLink> Links { get; set; } = new List<FlowLink>();
        /// <summary>
        /// Dây thứ tự kiểu VisionMaster (chỉ quyết định thứ tự chạy, không mang dữ liệu). Dữ liệu vẫn đi qua <see cref="Links"/>.
        /// Flow cũ không có danh sách này.
        /// </summary>
        public List<FlowEdge> Sequence { get; set; } = new List<FlowEdge>();
        /// <summary>Thông tin riêng của giao diện (vd luồng bật / tắt, khoảng chạy liên tục). Engine không đọc.</summary>
        public Dictionary<string, string> Ui { get; set; } = new Dictionary<string, string>();
        /// <summary>
        /// Thư mục cấu hình tool (.vpp) của đúng bản này (Flows/&lt;recipe&gt;/&lt;luồng&gt;/draft/tools hoặc vN/tools). Kho phiên bản gán khi đọc;
        /// không lưu vào JSON. Trống: flow cũ / tạm → dùng thư mục Tools chung như trước.
        /// </summary>
        [Newtonsoft.Json.JsonIgnore]
        public string ToolDir { get; set; }

        public FlowNode Find(string id) => Nodes.FirstOrDefault(n => n.Id == id);

        public FlowLink LinkInto(string nodeId, string portId) =>
            Links.FirstOrDefault(l => l.ToNode == nodeId && l.ToPort == portId);
    }

    public sealed class FlowNode
    {
        public string Id { get; set; }
        /// <summary>Khóa loại node trong <see cref="Nodes.NodeRegistry"/>, ví dụ "patmax".</summary>
        public string Type { get; set; }
        public string Name { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        /// <summary>Giá trị tham số dạng chuỗi (InvariantCulture).</summary>
        public Dictionary<string, string> Params { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, ParamBinding> Bindings { get; set; } = new Dictionary<string, ParamBinding>();
        /// <summary>Chỉ dùng cho node Điều kiện.</summary>
        public List<ConditionRule> Rules { get; set; } = new List<ConditionRule>();
        public JoinMode Join { get; set; } = JoinMode.And;
        public bool Disabled { get; set; }
        public bool Breakpoint { get; set; }
        /// <summary>Kiểm tra kết quả theo cổng ra (bật / min / max): ngoài khoảng thì node thành NG.</summary>
        public Dictionary<string, OutputCheck> Checks { get; set; } = new Dictionary<string, OutputCheck>();
    }

    /// <summary>Dây thứ tự: <see cref="To"/> chạy sau <see cref="From"/>.</summary>
    public sealed class FlowEdge
    {
        public string From { get; set; }
        public string To { get; set; }
    }

    /// <summary>Khoảng cho phép của một cổng ra số (Bool tính 1 / 0, danh sách tính số phần tử).</summary>
    public sealed class OutputCheck
    {
        public bool On { get; set; } = true;
        public double Min { get; set; }
        public double Max { get; set; }
    }

    public sealed class FlowLink
    {
        public string Id { get; set; }
        public string FromNode { get; set; }
        public string FromPort { get; set; }
        public string ToNode { get; set; }
        public string ToPort { get; set; }
    }

    public enum BindingKind { Global, NodeOutput, Expression }

    public sealed class ParamBinding
    {
        public BindingKind Kind { get; set; }
        public string Global { get; set; }
        public string Node { get; set; }
        public string Port { get; set; }
        public string Expression { get; set; }
    }

    public enum CompareOp { InRange, Equal, NotEqual, Greater, Less }
    public enum JoinMode { And, Or }

    public sealed class ConditionRule
    {
        /// <summary>Cổng vào A, B hoặc C.</summary>
        public string Source { get; set; } = "A";
        public CompareOp Op { get; set; } = CompareOp.Equal;
        public string A { get; set; } = "0";
        public string B { get; set; } = "";
    }

    public sealed class GlobalVariable
    {
        public string Name { get; set; }
        public PortType Type { get; set; } = PortType.Number;
        public string Value { get; set; }
    }
}
