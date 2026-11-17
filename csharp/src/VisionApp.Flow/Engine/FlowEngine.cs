using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.Engine
{
    /// <summary>Một lần chạy flow trên một ảnh. Chạy hết bằng <see cref="FlowEngine.RunToEnd"/> hoặc từng node bằng <see cref="FlowEngine.Step"/>.</summary>
    public sealed class FlowRun
    {
        internal FlowRun(FlowDocument doc, FrameInput frame, List<string> order)
        {
            Document = doc; Frame = frame; Order = order;
            foreach (var n in doc.Nodes) Results[n.Id] = NodeResult.Of(NodeStatus.Pending, "");
        }

        public FlowDocument Document { get; }
        /// <summary>Ảnh của lần chạy; node Camera chọn camera (CAM1…) chụp ảnh mới thì các node sau dùng ảnh đó.</summary>
        public FrameInput Frame { get; internal set; }
        public IReadOnlyList<string> Order { get; }
        public int Index { get; internal set; }
        public Dictionary<string, NodeResult> Results { get; } = new Dictionary<string, NodeResult>();
        public HashSet<string> BreakpointsHit { get; } = new HashSet<string>();
        public bool IsDone => Index >= Order.Count;
        public string NextNodeId => IsDone ? null : Order[Index];
        public FlowVerdict Verdict { get; internal set; }
        public double TotalMs => Math.Round(Results.Values.Sum(r => r.Ms), 1);
        /// <summary>
        /// Chạy lại trên đúng ảnh hiện tại: node "Ảnh từ file" chế độ thư mục không sang ảnh kế tiếp.
        /// Dùng cho các lần chạy ngầm trong editor (chỉnh tham số, lấy ảnh vào cho panel), không phải lần chạy người dùng bấm.
        /// </summary>
        public bool HoldImage { get; set; }
        /// <summary>
        /// Lần chạy thật (người dùng bấm "Chạy 1 lần") nhưng giữ ảnh đang xem: nguồn ảnh thư mục không sang ảnh kế tiếp.
        /// Khác HoldImage: các module khác (bộ đếm, ghi file…) vẫn coi đây là một lần chạy mới. "Chạy liên tục" để false.
        /// </summary>
        public bool KeepImage { get; set; }

        /// <summary>Vòng lặp đang chạy (module "loop"): các module phía sau nó chạy lại với chỉ số kế tiếp.</summary>
        internal LoopState Loop;
        /// <summary>Số vòng đã chạy của module Vòng lặp gần nhất (0 = chưa có vòng lặp).</summary>
        public int LoopCount { get; internal set; }
    }

    internal sealed class LoopState
    {
        public string NodeId;
        public int Pos, LastPos, Count;
        public HashSet<string> Body;
        public double Cur, End, Step;
        public bool StopOnNg;
    }

    public sealed class FlowEngine
    {
        private readonly NodeRegistry _registry;
        private readonly IList<GlobalVariable> _globals;

        public FlowEngine(NodeRegistry registry, IList<GlobalVariable> globals)
        {
            _registry = registry;
            _globals = globals ?? new List<GlobalVariable>();
        }

        public NodeRegistry Registry => _registry;
        /// <summary>Tên recipe đang chạy (ToolBlock có input "Model" sẽ được gán giá trị này, như SmartInspection).</summary>
        public string Recipe { get; set; } = "";
        public IList<GlobalVariable> Globals => _globals;

        /// <summary>Module ghi biến toàn cục (Gửi dữ liệu › Biến toàn cục…); phát trên luồng đang chạy.</summary>
        public event Action<string, string> GlobalSet;

        /// <summary>Ghi giá trị biến toàn cục đã khai báo; false nếu chưa có biến tên này.</summary>
        public bool SetGlobalValue(string name, string value)
        {
            var g = _globals.FirstOrDefault(x => x.Name == name);
            if (g == null) return false;
            g.Value = value ?? "";
            GlobalSet?.Invoke(name, g.Value);
            return true;
        }

        /// <param name="runTo">Nếu có: chỉ chạy node này và các node phía trước nó ("Chạy đến đây").</param>
        public FlowRun Start(FlowDocument doc, FrameInput frame, string runTo = null)
        {
            ISet<string> subset = null;
            if (runTo != null) { subset = FlowGraph.Ancestors(doc, runTo); subset.Add(runTo); }
            return new FlowRun(doc, frame, FlowGraph.Order(doc, subset));
        }

        public NodeResult Step(FlowRun run)
        {
            if (run.IsDone) return null;
            var id = run.Order[run.Index];
            var node = run.Document.Find(id);
            var sw = Stopwatch.StartNew();
            NodeResult res;
            try { res = Execute(run.Document, node, run.Results, run.Frame, run.HoldImage, run.KeepImage); }
            catch (Exception ex) { res = NodeResult.Of(NodeStatus.Error, "Lỗi: " + ex.Message); }
            ApplyChecks(node, res);
            if (res.Ms <= 0 && res.Status != NodeStatus.Skipped && res.Status != NodeStatus.Disabled)
                res.Ms = Math.Round(sw.Elapsed.TotalMilliseconds, 2);
            run.Results[id] = res;
            if (node.Type == "camera" && res.Output("img") is FrameInput grabbed) run.Frame = grabbed;
            if (node.Type == "loop" && res.Status == NodeStatus.Ok) BeginLoop(run, node, res);
            run.Index++;
            AdvanceLoop(run);
            if (run.IsDone) run.Verdict = VerdictOf(run.Document, run.Results);
            return res;
        }

        /// <summary>Tối đa số vòng của một module Vòng lặp (chống treo khi đặt sai bước).</summary>
        public const int MaxLoops = 10000;

        private void BeginLoop(FlowRun run, FlowNode node, NodeResult res)
        {
            if (run.Loop != null) { res.Status = NodeStatus.Error; res.Summary = "Không hỗ trợ vòng lặp lồng trong vòng lặp"; return; }
            var body = FlowGraph.Descendants(run.Document, node.Id);
            body.IntersectWith(run.Order);
            double P(string id, double def) => Fmt.D(ResolveParam(node, id, run.Results)) ?? def;
            var start = Fmt.D(res.Output("i")) ?? 0; var end = P("end", start); var step = P("step", 1);
            run.LoopCount = 1;
            if (body.Count == 0) return;
            run.Loop = new LoopState
            {
                NodeId = node.Id, Pos = run.Index, LastPos = Enumerable.Range(0, run.Order.Count).Where(i => body.Contains(run.Order[i])).Max(), Count = 1, Body = body,
                Cur = start, End = end, Step = step, StopOnNg = Convert.ToString(ResolveParam(node, "stopNg", run.Results), CultureInfo.InvariantCulture) == "Có",
            };
        }

        /// <summary>Hết thân vòng: còn vòng thì đặt lại kết quả thân vòng và quay về module đầu thân vòng; đang lặp thì bỏ qua module ngoài thân vòng.</summary>
        private static void AdvanceLoop(FlowRun run)
        {
            var lp = run.Loop;
            if (lp == null) return;
            if (run.Index > lp.LastPos)
            {
                var ng = lp.StopOnNg && lp.Body.Any(b => run.Results[b].Status == NodeStatus.Ng || run.Results[b].Status == NodeStatus.Error);
                var next = lp.Cur + lp.Step;
                var more = !ng && lp.Step != 0 && (lp.Step > 0 ? next <= lp.End + 1e-9 : next >= lp.End - 1e-9) && lp.Count < MaxLoops;
                if (!more) { run.Loop = null; return; }
                lp.Cur = next; lp.Count++; run.LoopCount = lp.Count;
                var lr = run.Results[lp.NodeId];
                lr.Outputs["i"] = lp.Cur; lr.Outputs["n"] = (double)lp.Count;
                lr.Summary = $"Vòng {lp.Count} · i = {lp.Cur.ToString("0.###", CultureInfo.InvariantCulture)}";
                foreach (var b in lp.Body) run.Results[b] = NodeResult.Of(NodeStatus.Pending, "");
                run.Index = lp.Pos + 1;
            }
            while (lp.Count > 1 && run.Index <= lp.LastPos && !lp.Body.Contains(run.Order[run.Index])) run.Index++;
        }

        public FlowRun RunToEnd(FlowDocument doc, FrameInput frame)
        {
            var run = Start(doc, frame);
            while (!run.IsDone) Step(run);
            return run;
        }

        /// <summary>Kiểm tra min / max theo cổng ra của node (FlowNode.Checks); ngoài khoảng → NG, ghi dòng chi tiết.</summary>
        public static void ApplyChecks(FlowNode node, NodeResult res)
        {
            if (node?.Checks == null || node.Checks.Count == 0 || res == null) return;
            if (res.Status != NodeStatus.Ok && res.Status != NodeStatus.Ng) return;
            foreach (var kv in node.Checks)
            {
                var c = kv.Value;
                if (c == null || !c.On) continue;
                var v = CheckValue(res.Output(kv.Key));
                var pass = v.HasValue && v.Value >= c.Min && v.Value <= c.Max;
                res.Details.Add(new DetailLine(pass, v.HasValue
                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} = {1:0.###} (cho phép {2:0.###} … {3:0.###})", kv.Key, v.Value, c.Min, c.Max)
                    : $"{kv.Key}: không có giá trị"));
                if (!pass) res.Status = NodeStatus.Ng;
            }
        }

        private static double? CheckValue(object v)
        {
            switch (v)
            {
                case null: return null;
                case bool b: return b ? 1 : 0;
                case string s: return double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : (double?)null;
                case System.Collections.ICollection c: return c.Count;
                default:
                    try { return System.Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); }
                    catch { return null; }
            }
        }

        /// <summary>Module chỉ có bản giả lập ("vm:…") — không tính vào kết luận OK/NG.</summary>
        public static bool IsPlaceholder(FlowNode n) => n.Type != null && n.Type.StartsWith("vm:", System.StringComparison.Ordinal);

        public static FlowVerdict VerdictOf(FlowDocument d, IDictionary<string, NodeResult> results)
        {
            // Flow kiểu VisionMaster (không có node Kết quả): kết luận theo trạng thái các module đã chạy
            if (!d.Nodes.Any(n => n.Type == "result")) return VerdictOfModules(d, results);
            bool ok = false, ng = false, err = false;
            foreach (var n in d.Nodes)
            {
                if (!results.TryGetValue(n.Id, out var r)) continue;
                if (n.Type == "result" && (r.Status == NodeStatus.Ok || r.Status == NodeStatus.Ng))
                {
                    if (ResultNode.IsNg(n)) ng = true; else ok = true;
                }
                if (r.Status == NodeStatus.Error) err = true;
            }
            return ng ? FlowVerdict.Ng : ok ? FlowVerdict.Ok : err ? FlowVerdict.Error : FlowVerdict.None;
        }

        /// <summary>Có lỗi → LỖI; có NG → NG; có module chạy OK → OK; không gì chạy → None. Bỏ qua module giả lập / tắt / bỏ qua.</summary>
        public static FlowVerdict VerdictOfModules(FlowDocument d, IDictionary<string, NodeResult> results)
        {
            bool ok = false, ng = false, err = false;
            foreach (var n in d.Nodes)
            {
                if (n.Disabled || IsPlaceholder(n) || !results.TryGetValue(n.Id, out var r)) continue;
                if (r.Status == NodeStatus.Error) err = true;
                else if (r.Status == NodeStatus.Ng) ng = true;
                else if (r.Status == NodeStatus.Ok) ok = true;
            }
            return err ? FlowVerdict.Error : ng ? FlowVerdict.Ng : ok ? FlowVerdict.Ok : FlowVerdict.None;
        }

        private NodeResult Execute(FlowDocument d, FlowNode n, IDictionary<string, NodeResult> R, FrameInput frame, bool holdImage, bool keepImage)
        {
            var type = _registry.Get(n.Type);
            if (n.Disabled) return NodeResult.Of(NodeStatus.Disabled, "Node đang tắt");

            var inputs = new Dictionary<string, object>();
            bool hasFlow = false, flowOn = false, skip = false;
            string flowErr = null, missing = null, err = null;
            var soft = n.Type == "condition";

            foreach (var p in type.Inputs)
            {
                var l = d.LinkInto(n.Id, p.Id);
                if (p.Type == PortType.Flow)
                {
                    hasFlow = true;
                    // Chế độ VisionMaster: module luôn chạy theo dây thứ tự, cổng Flow không nối = chạy
                    if (l == null) { if (Vm.VmFlow.IsVm(d)) flowOn = true; else flowErr = $"Chưa nối đầu vào \"{p.Label}\""; continue; }
                    if (R.TryGetValue(l.FromNode, out var fs) && fs.Output(l.FromPort) is bool b && b) flowOn = true;
                    continue;
                }
                var optional = p.Optional || soft;
                if (l == null) { if (!optional) missing = missing ?? p.Label; continue; }
                if (!R.TryGetValue(l.FromNode, out var s) || s.Status == NodeStatus.Pending || s.Status == NodeStatus.Idle)
                {
                    if (!optional) missing = missing ?? p.Label;
                    continue;
                }
                if (s.Status == NodeStatus.Skipped || s.Status == NodeStatus.Disabled) { skip = true; continue; }
                var v = s.Output(l.FromPort);
                if (v == null)
                {
                    if (!optional) err = err ?? $"Thiếu \"{p.Label}\" từ {d.Find(l.FromNode)?.Name}";
                    continue;
                }
                inputs[p.Id] = v;
            }

            if (flowErr != null) return NodeResult.Of(NodeStatus.Error, flowErr);
            if (hasFlow && !flowOn) return NodeResult.Of(NodeStatus.Skipped, "Nhánh này không chạy");
            if (skip) return NodeResult.Of(NodeStatus.Skipped, "Node phía trước không chạy");
            if (missing != null) return NodeResult.Of(NodeStatus.Error, $"Chưa nối \"{missing}\"");
            if (err != null) return NodeResult.Of(NodeStatus.Error, err);

            var ctx = new NodeContext(d, n, frame, inputs, id => ResolveParam(n, id, R))
            {
                Global = name => _globals.FirstOrDefault(g => g.Name == name)?.Value,
                SetGlobal = SetGlobalValue,
                Recipe = Recipe ?? "",
                HoldImage = holdImage,
                KeepImage = keepImage,
            };
            return type.Execute(ctx);
        }

        /// <summary>Giá trị các cổng dữ liệu đã nối của node, lấy từ kết quả các node phía trước (cổng chưa có giá trị thì bỏ qua).</summary>
        public static Dictionary<string, object> InputsOf(NodeRegistry registry, FlowDocument d, FlowNode n, IDictionary<string, NodeResult> R)
        {
            var inputs = new Dictionary<string, object>();
            foreach (var p in registry.Get(n.Type).Inputs)
            {
                if (p.Type == PortType.Flow) continue;
                var l = d.LinkInto(n.Id, p.Id);
                if (l == null || !R.TryGetValue(l.FromNode, out var s)) continue;
                var v = s.Output(l.FromPort);
                if (v != null) inputs[p.Id] = v;
            }
            return inputs;
        }

        /// <summary>Giá trị tham số sau khi giải liên kết 🔗 (biến toàn cục, output node, biểu thức).</summary>
        public object ResolveParam(FlowNode n, string id, IDictionary<string, NodeResult> R)
        {
            n.Params.TryGetValue(id, out var raw);
            if (!n.Bindings.TryGetValue(id, out var b)) return raw;
            switch (b.Kind)
            {
                case BindingKind.Global:
                    return _globals.FirstOrDefault(g => g.Name == b.Global)?.Value ?? raw;
                case BindingKind.NodeOutput:
                    return R != null && R.TryGetValue(b.Node, out var r) && r.Output(b.Port) != null ? r.Output(b.Port) : raw;
                default:
                    return EvalExpression(b.Expression) ?? raw;
            }
        }

        private static readonly Regex ExprVarOp = new Regex(@"^\s*Var\.(\w+)\s*([*/+\-])\s*([\d.]+)\s*$");
        private static readonly Regex ExprVar = new Regex(@"^\s*Var\.(\w+)\s*$");

        /// <summary>Biểu thức số với biến toàn cục: "Var.NguongXuoc * 1.1", "max(Var.A, 20)". Biến chuỗi: trả nguyên giá trị khi biểu thức chỉ là "Var.X".</summary>
        public object EvalExpression(string expr)
        {
            if (string.IsNullOrWhiteSpace(expr)) return null;
            var m = ExprVar.Match(expr);
            if (m.Success) return _globals.FirstOrDefault(g => g.Name == m.Groups[1].Value)?.Value;
            try { return Expression.Evaluate(expr, GlobalNumber); }
            catch (Exception) { return null; }
        }

        /// <summary>Giá trị số của biến toàn cục "Var.Ten" (null nếu không có / không phải số).</summary>
        public double? GlobalNumber(string name)
        {
            if (!name.StartsWith("Var.", StringComparison.Ordinal)) return null;
            var g = _globals.FirstOrDefault(x => x.Name == name.Substring(4));
            return g != null && double.TryParse(g.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : (double?)null;
        }

        private static double ToD(string s) =>
            double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0;
    }
}
