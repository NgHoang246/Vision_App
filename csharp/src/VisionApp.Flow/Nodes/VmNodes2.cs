using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Vm;

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Vòng lặp (VisionMaster: Loop): các module phía sau chạy lại với chỉ số i = giá trị đầu, đầu + bước, … tới giá trị cuối.
    /// Engine lặp (FlowEngine.AdvanceLoop); kết quả hiển thị là của vòng cuối. Gom giá trị các vòng bằng module Tập dữ liệu.
    /// </summary>
    public sealed class LoopNode : AppNode
    {
        public LoopNode() : base("loop", "Logic", "Vòng lặp", "↻") { }
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { Out("i", "Chỉ số vòng", PortType.Number), Out("n", "Số vòng đã chạy", PortType.Number) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Num("start", "Giá trị đầu", "0"), Num("end", "Giá trị cuối", "4"), Num("step", "Bước", "1"), Pick("stopNg", "Dừng khi NG", "Không", "Có"),
        };
        public override string Describe(Model.FlowNode n) => $"i = {ParamDisplay(n, "start")} … {ParamDisplay(n, "end")} (bước {ParamDisplay(n, "step")})";

        public override NodeResult Execute(NodeContext ctx)
        {
            double a = ctx.Number("start"), b = ctx.Number("end"), s = ctx.Number("step");
            if (s == 0) return Err("Bước phải khác 0");
            if (s > 0 ? b < a : b > a) return Err($"Bước {N(s)} không đi từ {N(a)} tới {N(b)}");
            var count = Math.Min(FlowEngine.MaxLoops, (int)Math.Floor((b - a) / s + 1e-9) + 1);
            var res = NodeResult.Of(NodeStatus.Ok, $"Vòng 1 / {count} · i = {N(a)}", 0.01);
            res.Outputs["i"] = a; res.Outputs["n"] = 1.0;
            return res;
        }
    }

    /// <summary>
    /// Nhận dữ liệu (VisionMaster: Receive Data): lấy dữ liệu từ hàng đợi dữ liệu hoặc biến toàn cục, đưa ra cổng a…d.
    /// Hàng đợi: lấy cùng lúc mọi hàng đợi đã chọn, một hàng đợi trống → NG và không lấy gì. Chạy lại để chỉnh tham số chỉ xem, không lấy.
    /// </summary>
    public sealed class RecvNode : AppNode
    {
        public RecvNode() : base("recv", "Giao tiếp", "Nhận dữ liệu", "⇩") { }
        public const string FromQueue = "Hàng đợi dữ liệu", FromGlobal = "Biến toàn cục", FromDevice = "Thiết bị giao tiếp";
        private static readonly string[] Ports = { "a", "b", "c", "d" };
        public override IReadOnlyList<PortSpec> Outputs { get; } = Ports.Select(p => Out(p, p, PortType.Value))
            .Concat(new[] { Out("text", "Dữ liệu (chuỗi)", PortType.String), Out("got", "Có dữ liệu", PortType.Bool) }).ToArray();
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Pick("src", "Nguồn dữ liệu", FromQueue, FromGlobal, FromDevice), Txt("names", "Tên hàng đợi / biến / thiết bị (cách nhau dấu phẩy)", "queue0"),
            Txt("sep", "Dấu tách khi nối chuỗi", ";"),
        };
        public override string Describe(Model.FlowNode n) => $"{ParamDisplay(n, "src")}: {ParamDisplay(n, "names")}";

        /// <summary>Đọc dữ liệu mới nhất đã nhận từ thiết bị giao tiếp (app gán khi có Quản lý giao tiếp): tên thiết bị, xem không lấy → chuỗi hoặc null.</summary>
        public static Func<string, bool, string> ReadDevice;

        public static List<string> Names(string s) =>
            (s ?? "").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        public override NodeResult Execute(NodeContext ctx)
        {
            var src = ctx.Text("src"); if (src.Length == 0) src = FromQueue;
            var names = Names(ctx.Text("names"));
            if (names.Count == 0) return Err("Chưa nhập tên " + (src == FromGlobal ? "biến" : src == FromDevice ? "thiết bị" : "hàng đợi"));
            if (names.Count > Ports.Length) return Err($"Tối đa {Ports.Length} nguồn (a…d)");
            object[] vals;
            if (src == FromGlobal)
            {
                vals = new object[names.Count];
                for (var i = 0; i < names.Count; i++)
                {
                    var v = ctx.Global(names[i]);
                    if (v == null) return Err($"Chưa có biến toàn cục \"{names[i]}\"");
                    vals[i] = AsValue(v);
                }
            }
            else if (src == FromDevice)
            {
                if (ReadDevice == null) return Err("Chưa có thiết bị giao tiếp (Quản lý giao tiếp)");
                if (names.Count != 1) return Err("Nhận từ thiết bị: chọn một thiết bị");
                var text = ReadDevice(names[0], ctx.HoldImage);
                if (text == null) return Empty($"{names[0]}: chưa nhận được dữ liệu");
                vals = text.Split(new[] { ctx.Text("sep").Length > 0 ? ctx.Text("sep") : ";" }, StringSplitOptions.None).Take(Ports.Length).Select(x => (object)AsValueOrText(x)).ToArray();
            }
            else if (!DataQueues.TryTake(names, ctx.HoldImage, out vals, out var err))
                return err.EndsWith("trống", StringComparison.Ordinal) ? Empty(err) : Err(err);

            var res = new NodeResult { Status = NodeStatus.Ok, Ms = 0.02 };
            for (var i = 0; i < vals.Length; i++) res.Outputs[Ports[i]] = vals[i];
            var joined = string.Join(ctx.Text("sep"), vals.Select(S));
            res.Outputs["text"] = joined; res.Outputs["got"] = true;
            res.Summary = $"\"{joined}\"" + (ctx.HoldImage && src != FromGlobal ? " (chỉ xem, không lấy ra)" : "");
            return res;
        }

        private static NodeResult Empty(string msg)
        {
            var r = NodeResult.Of(NodeStatus.Ng, msg, 0.01);
            r.Outputs["got"] = false;
            return r;
        }

        private static object AsValue(string s) => double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? (object)d : s;
        private static object AsValueOrText(string s) => AsValue(s.Trim());
    }
}
