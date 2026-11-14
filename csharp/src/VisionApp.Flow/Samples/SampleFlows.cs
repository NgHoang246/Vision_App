using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.Samples
{
    /// <summary>Flow mẫu giống demo HTML: CAM3 kiểm tra cạnh trái (định vị → đo rộng + tìm xước → điều kiện → OK/NG).</summary>
    public static class SampleFlows
    {
        public static List<GlobalVariable> Globals() => new List<GlobalVariable>
        {
            new GlobalVariable { Name = "NguongXuoc", Type = PortType.Number, Value = "40" },
            new GlobalVariable { Name = "DungSaiRong", Type = PortType.Number, Value = "0.1" },
            new GlobalVariable { Name = "MaSanPham", Type = PortType.String, Value = "ABC-01" },
        };

        public static FlowDocument Cam3(NodeRegistry reg)
        {
            var b = new Builder(reg, "CAM3", "Cạnh trái");
            var cam = b.Node("camera", "Ảnh CAM3", 40, 170);
            var pm = b.Node("patmax", "Định vị chi tiết", 310, 140);
            var fx = b.Node("fixture", "Fixture", 580, 190);
            var cal = b.Node("caliper", "Đo độ rộng", 850, 40);
            var bl = b.Node("blob", "Tìm xước", 850, 270);
            var cond = b.Node("condition", "Đạt tiêu chuẩn?", 1130, 150);
            var ok = b.Node("result", "Kết quả OK", 1410, 40);
            var ng = b.Node("result", "Kết quả NG", 1410, 220);
            var pub = b.Node("publish", "Gửi Claude", 1410, 400);
            ng.Params["res"] = "NG";
            ng.Params["defect"] = "Xước";
            bl.Bindings["thr"] = new ParamBinding { Kind = BindingKind.Global, Global = "NguongXuoc" };
            cond.Rules.Clear(); // bỏ điều kiện mặc định của node mới
            cond.Rules.Add(new ConditionRule { Source = "A", Op = CompareOp.InRange, A = "11.9", B = "12.1" });
            cond.Rules.Add(new ConditionRule { Source = "B", Op = CompareOp.Equal, A = "0" });
            cond.Rules.Add(new ConditionRule { Source = "C", Op = CompareOp.Equal, A = "đúng" });
            b.Link(cam, "img", pm, "img"); b.Link(cam, "img", fx, "img"); b.Link(pm, "pose", fx, "pose");
            b.Link(fx, "img", cal, "img"); b.Link(fx, "img", bl, "img"); b.Link(fx, "roiEdge", bl, "roi");
            b.Link(cal, "width", cond, "A"); b.Link(bl, "count", cond, "B"); b.Link(pm, "found", cond, "C");
            b.Link(cond, "t", ok, "run"); b.Link(cond, "f", ng, "run"); b.Link(cond, "f", pub, "run"); b.Link(fx, "img", pub, "img");
            return b.Doc;
        }

        /// <summary>
        /// Bản CAM3 "đang chạy" ban đầu để so sánh với bản nháp (giống v3 trong demo HTML):
        /// dung sai rộng hơn và chỉ bắt blob lớn (≥ 350 px) nên bỏ sót vết xước nhỏ.
        /// </summary>
        public static FlowDocument Cam3Initial(NodeRegistry reg)
        {
            var d = Cam3(reg);
            d.Nodes.Single(n => n.Type == "blob").Params["minArea"] = "350";
            var cond = d.Nodes.Single(n => n.Type == "condition");
            cond.Rules[0].A = "11.85";
            cond.Rules[0].B = "12.15";
            return d;
        }

        /// <summary>Flow trống chỉ có node ảnh, để dựng từ đầu.</summary>
        public static FlowDocument Empty(NodeRegistry reg, string cameraId, string name)
        {
            var b = new Builder(reg, cameraId, name);
            b.Node("camera", "Ảnh " + cameraId, 60, 140);
            return b.Doc;
        }

        public sealed class Builder
        {
            private readonly NodeRegistry _reg;
            private int _seq = 1;
            public Builder(NodeRegistry reg, string cameraId, string name)
            {
                _reg = reg;
                Doc = new FlowDocument { CameraId = cameraId, Name = name };
            }
            public FlowDocument Doc { get; }

            public FlowNode Node(string type, string name, double x, double y)
            {
                var n = NewNode(_reg, type, "n" + _seq++, x, y);
                n.Name = name;
                Doc.Nodes.Add(n);
                return n;
            }

            public void Link(FlowNode a, string ap, FlowNode b, string bp) =>
                FlowGraph.Connect(Doc, a.Id, ap, b.Id, bp, "l" + _seq++);
        }

        /// <summary>Tạo node mới với tham số mặc định của loại node.</summary>
        public static FlowNode NewNode(NodeRegistry reg, string type, string id, double x, double y)
        {
            var t = reg.Get(type);
            var n = new FlowNode { Id = id, Type = type, Name = t.Label, X = x, Y = y };
            foreach (var p in t.Params) n.Params[p.Id] = p.Default;
            if (type == "condition" && n.Rules.Count == 0)
                n.Rules.Add(new ConditionRule { Source = "A", Op = CompareOp.InRange, A = "11.9", B = "12.1" });
            return n;
        }

        public static string NextId(FlowDocument d, string prefix)
        {
            var max = d.Nodes.Select(n => n.Id).Concat(d.Links.Select(l => l.Id))
                .Where(s => s.StartsWith(prefix) && int.TryParse(s.Substring(prefix.Length), out _))
                .Select(s => int.Parse(s.Substring(prefix.Length))).DefaultIfEmpty(0).Max();
            return prefix + (max + 1);
        }
    }
}
