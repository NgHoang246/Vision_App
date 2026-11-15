using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.Vm
{
    // Phần trung lập (không phụ thuộc giao diện) của chế độ VisionMaster:
    // dây = thứ tự chạy (FlowDocument.Sequence); đầu vào có kiểu được nối tự động hoặc theo lựa chọn trong hộp tham số.

    /// <summary>
    /// Module chỉ có bản giả lập trong giao diện (chưa có engine thật): chạy được, báo "Giả lập", không tính vào OK/NG
    /// (<see cref="FlowEngine.IsPlaceholder"/>).
    /// </summary>
    public sealed class PlaceholderNode : NodeType
    {
        public PlaceholderNode(string vmKey, string label) { Key = Prefix + vmKey; Label = label; }
        public const string Prefix = "vm:";
        public override string Key { get; }
        public override string Category => "Giả lập";
        public override string Label { get; }
        public override string Icon => "◌";
        public override string ToolName => "Giả lập (chưa có engine)";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { new PortSpec("img", "Ảnh vào", PortType.Image, true) };
        public override string Describe(FlowNode node) => "Giả lập";
        public override NodeResult Execute(NodeContext ctx) => NodeResult.Of(NodeStatus.Ok, "Giả lập · chưa có engine thật, không tính vào OK/NG", 0.01);
    }

    /// <summary>Một nguồn có thể chọn cho đầu vào: cổng ra của module phía trên.</summary>
    public sealed class InputSource
    {
        public InputSource(FlowNode node, PortSpec port, int index) { Node = node; Port = port; Index = index; }
        public FlowNode Node { get; }
        public PortSpec Port { get; }
        /// <summary>Số thứ tự module trong luồng (hiển thị "3 Khớp nhanh 1.Pose").</summary>
        public int Index { get; }
        public string Value => VmFlow.SourceValue(Node.Id, Port.Id);
        public override string ToString() => $"{Index} {Node.Name}.{Port.Label}";
    }

    public static class VmFlow
    {
        /// <summary>Tham số lưu lựa chọn nguồn của đầu vào: "in:&lt;port&gt;" = "&lt;nodeId&gt;.&lt;port&gt;" hoặc <see cref="None"/>.</summary>
        public static string ChoiceKey(string port) => "in:" + port;
        public const string None = "-";
        public static string SourceValue(string nodeId, string port) => nodeId + "." + port;

        /// <summary>Flow kiểu VisionMaster (có dây thứ tự).</summary>
        public static bool IsVm(FlowDocument d) => d.Sequence != null && d.Sequence.Count > 0;

        /// <summary>Flow cũ (chỉ có dây dữ liệu): dựng dây thứ tự từ các dây dữ liệu để mở được trên giao diện mới.</summary>
        public static void DeriveSequence(FlowDocument d)
        {
            if (IsVm(d)) return;
            foreach (var l in d.Links)
                if (!d.Sequence.Any(e => e.From == l.FromNode && e.To == l.ToNode))
                    d.Sequence.Add(new FlowEdge { From = l.FromNode, To = l.ToNode });
        }

        /// <summary>Các nguồn hợp kiểu cho đầu vào <paramref name="port"/> của node: module phía trên (theo dây thứ tự), gần nhất trước.</summary>
        public static List<InputSource> Sources(FlowDocument d, NodeRegistry reg, string nodeId, string port)
        {
            var node = d.Find(nodeId);
            if (node == null || !reg.TryGet(node.Type, out var type)) return new List<InputSource>();
            var input = type.Input(port);
            if (input == null) return new List<InputSource>();
            var order = FlowGraph.Order(d);
            var up = FlowGraph.Ancestors(d, nodeId);
            var list = new List<InputSource>();
            for (var i = order.Count - 1; i >= 0; i--)
            {
                if (!up.Contains(order[i])) continue;
                var n = d.Find(order[i]);
                if (n == null || !reg.TryGet(n.Type, out var t)) continue;
                foreach (var o in t.Outputs.Where(o => PortTypes.CanConnect(o.Type, input.Type)))
                    list.Add(new InputSource(n, o, i));
            }
            return list;
        }

        /// <summary>
        /// Nối các đầu vào của một node theo lựa chọn đã lưu ("in:port"). Chưa chọn: dây đang có còn hợp lệ thì giữ nguyên và lưu
        /// thành lựa chọn (flow cũ dựng bằng editor trước — vd dây vào A/B/C của module điều kiện); không có dây thì tự lấy module
        /// phía trên gần nhất cùng kiểu cho đầu vào bắt buộc và đầu vào Pose. Đầu vào tùy chọn khác chỉ nối khi người dùng chọn.
        /// Cổng Flow không nối (chế độ VisionMaster: module luôn chạy theo thứ tự).
        /// </summary>
        public static void AutoLink(FlowDocument d, NodeRegistry reg, string nodeId)
        {
            var node = d.Find(nodeId);
            if (node == null || !reg.TryGet(node.Type, out var type)) return;
            foreach (var p in type.Inputs)
            {
                if (p.Type == PortType.Flow) continue;
                var sources = Sources(d, reg, nodeId, p.Id);
                InputSource pick = null;
                if (node.Params.TryGetValue(ChoiceKey(p.Id), out var choice) && !string.IsNullOrEmpty(choice))
                {
                    if (choice == None) { Unlink(d, nodeId, p.Id); continue; }
                    pick = sources.FirstOrDefault(s => s.Value == choice);
                }
                else
                {
                    var cur0 = d.LinkInto(nodeId, p.Id);
                    var keep = cur0 == null ? null : sources.FirstOrDefault(s => s.Node.Id == cur0.FromNode && s.Port.Id == cur0.FromPort);
                    if (keep != null) { node.Params[ChoiceKey(p.Id)] = keep.Value; continue; }
                }
                if (pick == null && (!p.Optional || p.Type == PortType.Pose)) pick = sources.FirstOrDefault();
                if (pick == null) { Unlink(d, nodeId, p.Id); continue; }
                var cur = d.LinkInto(nodeId, p.Id);
                if (cur != null && cur.FromNode == pick.Node.Id && cur.FromPort == pick.Port.Id) continue;
                FlowGraph.Connect(d, pick.Node.Id, pick.Port.Id, nodeId, p.Id, NextLinkId(d));
            }
        }

        /// <summary>Nối lại mọi node (sau khi thêm / xóa / nối dây thứ tự). Xóa dây dữ liệu ngược thứ tự hoặc tới node đã xóa.</summary>
        public static void AutoLinkAll(FlowDocument d, NodeRegistry reg)
        {
            var ids = new HashSet<string>(d.Nodes.Select(n => n.Id));
            d.Links.RemoveAll(l => !ids.Contains(l.FromNode) || !ids.Contains(l.ToNode));
            d.Sequence.RemoveAll(e => !ids.Contains(e.From) || !ids.Contains(e.To));
            // Dây dữ liệu phải đi từ module phía trên (theo dây thứ tự) — tránh vòng kín khi người dùng đổi thứ tự
            d.Links.RemoveAll(l => !SequenceAncestors(d, l.ToNode).Contains(l.FromNode));
            foreach (var id in FlowGraph.Order(d)) AutoLink(d, reg, id);
        }

        private static HashSet<string> SequenceAncestors(FlowDocument d, string id)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(new[] { id });
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                foreach (var e in d.Sequence.Where(e => e.To == x))
                    if (seen.Add(e.From)) stack.Push(e.From);
            }
            return seen;
        }

        private static void Unlink(FlowDocument d, string nodeId, string port) => d.Links.RemoveAll(l => l.ToNode == nodeId && l.ToPort == port);

        private static string NextLinkId(FlowDocument d)
        {
            for (var i = d.Links.Count + 1; ; i++) if (!d.Links.Any(l => l.Id == "l" + i)) return "l" + i;
        }
    }

    /// <summary>Giải pháp = recipe; mỗi luồng là một thư mục trong Flows/&lt;recipe&gt;/ (bản nháp, phiên bản, active.json).</summary>
    public static class RecipeStore
    {
        public static IReadOnlyList<string> Recipes(string root) =>
            Directory.Exists(root) ? Directory.EnumerateDirectories(root).Select(Path.GetFileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList() : new List<string>();

        /// <summary>Các luồng của recipe: thư mục có bản nháp hoặc phiên bản.</summary>
        public static IReadOnlyList<string> Flows(string root, string recipe)
        {
            var dir = Path.Combine(root, recipe);
            if (!Directory.Exists(dir)) return new List<string>();
            return Directory.EnumerateDirectories(dir)
                .Where(f => File.Exists(Path.Combine(f, "draft.flow.json")) || File.Exists(Path.Combine(f, "active.json")))
                .Select(Path.GetFileName).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Mã luồng mới chưa dùng: "L1", "L2"…</summary>
        public static string NewFlowId(string root, string recipe)
        {
            var used = new HashSet<string>(Flows(root, recipe), StringComparer.OrdinalIgnoreCase);
            for (var i = 1; ; i++) if (!used.Contains("L" + i)) return "L" + i;
        }
    }
}
