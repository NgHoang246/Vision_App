using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.Engine
{
    public static class FlowGraph
    {
        /// <summary>Mọi ràng buộc thứ tự: dây dữ liệu và dây thứ tự (VisionMaster).</summary>
        public static IEnumerable<(string From, string To)> Deps(FlowDocument d) =>
            d.Links.Select(l => (l.FromNode, l.ToNode)).Concat((d.Sequence ?? new List<FlowEdge>()).Select(e => (e.From, e.To)));

        /// <summary>Thứ tự chạy (topological sort). Node cùng mức sắp theo vị trí trái → phải, trên → dưới.</summary>
        public static List<string> Order(FlowDocument d, ISet<string> subset = null)
        {
            var ids = d.Nodes.Where(n => subset == null || subset.Contains(n.Id)).Select(n => n.Id).ToList();
            var set = new HashSet<string>(ids);
            var indeg = ids.ToDictionary(i => i, _ => 0);
            var deps = Deps(d).Where(e => set.Contains(e.From) && set.Contains(e.To)).ToList();
            foreach (var e in deps) indeg[e.To]++;
            double Pos(string id) { var n = d.Find(id); return n.X * 10000 + n.Y; }
            var queue = ids.Where(i => indeg[i] == 0).OrderBy(Pos).ToList();
            var order = new List<string>();
            while (queue.Count > 0)
            {
                var i = queue[0];
                queue.RemoveAt(0);
                order.Add(i);
                foreach (var e in deps.Where(e => e.From == i))
                    if (--indeg[e.To] == 0) { queue.Add(e.To); queue = queue.OrderBy(Pos).ToList(); }
            }
            return order;
        }

        /// <summary>Có đường đi từ <paramref name="from"/> tới <paramref name="to"/> không.</summary>
        public static bool Reaches(FlowDocument d, string from, string to)
        {
            var stack = new Stack<string>(new[] { from });
            var seen = new HashSet<string>();
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (x == to) return true;
                if (!seen.Add(x)) continue;
                foreach (var e in Deps(d).Where(e => e.From == x)) stack.Push(e.To);
            }
            return false;
        }

        /// <summary>Mọi node phía sau <paramref name="id"/> (theo dây dữ liệu và dây thứ tự), không gồm chính nó.</summary>
        public static HashSet<string> Descendants(FlowDocument d, string id)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(new[] { id });
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                foreach (var e in Deps(d).Where(e => e.From == x))
                    if (seen.Add(e.To)) stack.Push(e.To);
            }
            return seen;
        }

        public static HashSet<string> Ancestors(FlowDocument d, string id)
        {
            var seen = new HashSet<string>();
            var stack = new Stack<string>(new[] { id });
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                foreach (var e in Deps(d).Where(e => e.To == x))
                    if (seen.Add(e.From)) stack.Push(e.From);
            }
            return seen;
        }

        /// <summary>Kiểm tra nối dây: khác node, đúng kiểu, không tạo vòng kín.</summary>
        public static bool CanConnect(FlowDocument d, NodeRegistry reg, string fromNode, string fromPort, string toNode, string toPort, out string reason)
        {
            reason = null;
            var a = d.Find(fromNode);
            var b = d.Find(toNode);
            if (a == null || b == null) { reason = "Node không tồn tại."; return false; }
            if (fromNode == toNode) { reason = "Không nối node với chính nó."; return false; }
            var outP = reg.Get(a.Type).Output(fromPort);
            var inP = reg.Get(b.Type).Input(toPort);
            if (outP == null || inP == null) { reason = "Cổng không tồn tại."; return false; }
            if (!PortTypes.CanConnect(outP.Type, inP.Type))
            {
                reason = $"Không nối được: {PortTypes.Label(outP.Type)} → {PortTypes.Label(inP.Type)}.";
                return false;
            }
            if (Reaches(d, toNode, fromNode)) { reason = "Không cho phép vòng kín. Dùng node Vòng lặp nếu cần lặp."; return false; }
            return true;
        }

        /// <summary>Nối dây; mỗi cổng vào chỉ một dây nên dây cũ ở cổng đó bị thay.</summary>
        public static FlowLink Connect(FlowDocument d, string fromNode, string fromPort, string toNode, string toPort, string id)
        {
            d.Links.RemoveAll(l => l.ToNode == toNode && l.ToPort == toPort);
            var link = new FlowLink { Id = id, FromNode = fromNode, FromPort = fromPort, ToNode = toNode, ToPort = toPort };
            d.Links.Add(link);
            return link;
        }

        public static bool ReachesResult(FlowDocument d, string nodeId, string port)
        {
            var stack = new Stack<string>(d.Links.Where(l => l.FromNode == nodeId && l.FromPort == port).Select(l => l.ToNode));
            var seen = new HashSet<string>();
            while (stack.Count > 0)
            {
                var x = stack.Pop();
                if (!seen.Add(x)) continue;
                if (d.Find(x)?.Type == "result") return true;
                foreach (var l in d.Links.Where(l => l.FromNode == x)) stack.Push(l.ToNode);
            }
            return false;
        }
    }

    public static class FlowValidator
    {
        public sealed class Report
        {
            public List<string> Errors { get; } = new List<string>();
            public List<string> Warnings { get; } = new List<string>();
            public bool IsValid => Errors.Count == 0;
        }

        public static Report Validate(FlowDocument d, NodeRegistry reg)
        {
            var r = new Report();
            var vm = Vm.VmFlow.IsVm(d); // kiểu VisionMaster: kết luận theo module, không cần node Kết quả / nhánh
            if (!vm && !d.Nodes.Any(n => n.Type == "result")) r.Errors.Add("Flow chưa có node Kết quả");
            if (vm && !d.Nodes.Any(n => !n.Disabled && !FlowEngine.IsPlaceholder(n))) r.Errors.Add("Luồng chưa có module nào chạy thật");
            foreach (var n in d.Nodes)
            {
                if (!reg.TryGet(n.Type, out var t)) { r.Errors.Add($"\"{n.Name}\": loại node \"{n.Type}\" không có trong thư viện"); continue; }
                if (FlowEngine.IsPlaceholder(n)) r.Warnings.Add($"\"{n.Name}\" là module giả lập (chưa có engine), không tính vào OK/NG");
                foreach (var p in t.Inputs.Where(p => !p.Optional && !(vm && p.Type == PortType.Flow)))
                    if (d.LinkInto(n.Id, p.Id) == null) r.Errors.Add($"\"{n.Name}\": chưa nối cổng \"{p.Label}\"");
                if (!vm && (n.Type == "condition" || n.Type == "switch"))
                    foreach (var o in t.Outputs.Where(o => o.Type == PortType.Flow))
                        if (!FlowGraph.ReachesResult(d, n.Id, o.Id)) r.Errors.Add($"\"{n.Name}\": nhánh \"{o.Label}\" chưa kết thúc bằng node Kết quả");
                if (n.Disabled) r.Warnings.Add($"\"{n.Name}\" đang tắt");
            }
            return r;
        }
    }
}
