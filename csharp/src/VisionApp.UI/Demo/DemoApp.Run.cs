using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace VisionApp.UI.Demo
{
    // Chạy luồng bằng engine thật: một lần, liên tục, dừng; lịch sử ảnh; biến toàn cục; nhật ký; dữ liệu giao tiếp.
    public sealed partial class DemoApp
    {
        public sealed class LogLine { public string Time, Text; public bool? Ok; }

        public readonly List<LogLine> LogLines = new List<LogLine>();
        public readonly List<DHist> Hist = new List<DHist>();
        public int? HistIdx;
        public readonly List<(string T, string Dir, string Ep, string Msg)> Comm = new List<(string, string, string, string)>();

        private static string Ts() => DateTime.Now.ToString("HH:mm:ss.fff");

        public void Log(string text, bool? ok = null)
        {
            LogLines.Insert(0, new LogLine { Time = Ts(), Text = text, Ok = ok });
            if (LogLines.Count > 300) LogLines.RemoveAt(LogLines.Count - 1);
            _logChanged?.Invoke();
        }
        private Action _logChanged;

        private void CommLog(string dir, string ep, string msg)
        {
            Comm.Insert(0, (Ts(), dir, ep, msg));
            if (Comm.Count > 200) Comm.RemoveAt(Comm.Count - 1);
        }

        private DemoSim.Ctx NewCtx(DFlow fl) => new DemoSim.Ctx { F = Frame, Flow = fl, Sol = Sol, CommLog = CommLog };

        private void ApplyBindings(DNode n)
        {
            if (n.Res == null) return;
            foreach (var kv in n.Bind)
            {
                var v = Sol.Gvars.FirstOrDefault(g => g.Name == kv.Value); if (v == null) continue;
                if (kv.Key == "Trạng thái module" || kv.Key == "Kết quả") { v.Val = n.Res.Ok ? "1" : "0"; continue; }
                var r = n.Res.Rows.FirstOrDefault(x => x.Label == kv.Key);
                if (r != null) v.Val = r.Value;
            }
        }

        /// <summary>Lần chạy thật bằng engine (FlowEngine của app): luồng → FlowDocument (bridge) → từng module → kết quả hiển thị.</summary>
        public Bridge.EngineRun Eng;
        private System.Windows.Controls.TextBlock _imgSizeText;
        private int _shownW, _shownH;

        private async Task<bool> RunFlow(DFlow fl, bool anim, bool advance)
        {
            var reg = W.Vm.Registry; var engine = W.Vm.FlowEngine;
            foreach (var n in fl.Nodes) { n.St = DStatus.Idle; n.Res = null; }
            if (anim) Canvas.InvalidateVisual();
            Flow.Model.FlowDocument doc;
            try { doc = Bridge.ToDocument(fl); Bridge.Docs[fl.Id] = doc; }
            catch (Exception ex) { Log($"{fl.Name}: không dựng được luồng · {ex.Message}", false); return false; }
            var run = engine.Start(doc, Eng.NextTestFrame(false));
            run.KeepImage = !advance; // Chạy 1 lần: chạy lại ảnh đang xem; Chạy liên tục: sang ảnh kế tiếp
            CommFlowState(fl, true);
            var sw = System.Diagnostics.Stopwatch.StartNew(); double tool = 0; var delay = Cont ? 0 : 30;
            while (!run.IsDone)
            {
                var id = run.NextNodeId; var n = fl.Node(id);
                if (n != null) { n.St = DStatus.Run; if (anim && delay > 0) { Canvas.InvalidateVisual(); await Task.Delay(delay); } }
                // Tool nặng (ảnh 15 MP, VisionPro) chạy ở luồng nền để giao diện không đứng; khóa để không chạy chồng tool
                var r = await Task.Run(() => { lock (EngineLock) return engine.Step(run); });
                if (n == null) continue;
                if (r.Status == Flow.Engine.NodeStatus.Disabled) { n.St = DStatus.Idle; continue; }
                n.Res = VisionApp.UI.Demo.Bridge.ResultAdapter.From(r, doc.Find(id), reg, DemoFrame.W);
                n.St = n.Res.Ok ? DStatus.Ok : DStatus.Ng; tool += r.Ms;
                ApplyBindings(n);
                if (anim) { Canvas.InvalidateVisual(); if (n == Sel) RenderResults(); Mini.InvalidateVisual(); }
                if (!n.Res.Ok && fl.StopOnNG) break;
            }
            Eng.Last[fl.Id] = run;
            CommFlowState(fl, false);
            fl.Runs++; fl.ToolMs = tool; fl.AlgMs = tool; fl.LastMs = sw.Elapsed.TotalMilliseconds;
            if (fl == Sol.F) UpdImage();
            return run.IsDone && (run.Verdict == Flow.Engine.FlowVerdict.Ok || run.Verdict == Flow.Engine.FlowVerdict.None);
        }

        /// <summary>Ảnh của luồng đang xem: ảnh ra / ảnh vào của module đang chọn từ lần chạy gần nhất (giả lập nếu không có ảnh thật).</summary>
        public void UpdImage()
        {
            if (HistIdx != null || Eng == null) return;
            Eng.Last.TryGetValue(Sol.F.Id, out var run);
            Bridge.Docs.TryGetValue(Sol.F.Id, out var doc);
            DemoFrame.Real = Eng.DisplayImage(doc, run, Sel?.Id, W.Vm.Registry);
            FitIfResized();
        }

        private void FitIfResized()
        {
            if (_imgSizeText != null) _imgSizeText.Text = $"{DemoFrame.W} * {DemoFrame.H}";
            if (DemoFrame.W == _shownW && DemoFrame.H == _shownH) return;
            _shownW = DemoFrame.W; _shownH = DemoFrame.H;
            View?.Fit();
        }

        public async void RunOnce(List<DFlow> list = null) => await RunOnceAsync(list);

        /// <param name="advance">true (chạy liên tục): nguồn ảnh sang ảnh kế tiếp; false (chạy 1 lần): giữ ảnh đang xem.</param>
        public async Task RunOnceAsync(List<DFlow> list = null, bool advance = false)
        {
            if (Running) return;
            if (Auto) { Toast("Đang chạy sản xuất – dừng ở Giao diện vận hành trước khi chạy thử"); return; }
            list = list ?? Sol.Flows.Where(f => f.Enabled).ToList();
            if (list.Count == 0) { Toast("Không có luồng nào đang bật"); return; }
            if (!list.Any(f => f.Nodes.Count > 0)) { Toast("Chưa có module nào trong luồng"); return; }
            Running = true; HistIdx = null; UpdHistBadge(); UpdRunUI();
            Frame = DemoFrame.NewFrame(true);
            Eng.NextTestFrame(advance); // ảnh thử (luồng không tự chụp từ camera): kế tiếp khi chạy liên tục
            var all = true; double ms = 0;
            foreach (var fl in list) { var ok = await RunFlow(fl, fl == Sol.F, advance); all = all && ok; ms += fl.LastMs ?? 0; }
            Cycle++; if (all) OkCount++; else NgCount++;
            void Sv(string n, int v) { var g = Sol.Gvars.FirstOrDefault(x => x.Name == n); if (g != null) g.Val = v.ToString(); }
            Sv("SoLuongOK", OkCount); Sv("SoLuongNG", NgCount);
            RunGlobalScript();
            var cur = Sol.F;
            if (list.Contains(cur))
            {
                var h = new DHist { No = Cycle, Time = DateTime.Now.ToString("yyyy-MM-dd ") + Ts(), Pose = Frame, Img = DemoFrame.Real, Ok = all, Ms = cur.LastMs ?? 0, Flow = cur.Id };
                foreach (var n in cur.Nodes.Where(n => n.Res != null)) h.Res[n.Id] = (n.Res.Ok, n.Res.Rows, NodeOv(n).ToList());
                Hist.Insert(0, h); TrimHist();
            }
            var ng = list.SelectMany(f => f.Nodes.Where(n => n.Res != null && !n.Res.Ok)).ToList();
            Log($"Lần {Cycle} · khung #{Frame.No} · {string.Join(", ", list.Select(f => f.Name))} · {(all ? "OK" : "NG")} · {ms:0.00} ms" +
                (ng.Count > 0 ? " · NG tại: " + string.Join(", ", ng.Select(n => n.Name)) : ""), all);
            Running = false; LastAll = all;
            RenderResults(); RenderTree(); RenderFov(); View?.Redraw(); Canvas.InvalidateVisual(); UpdRunUI();
        }

        public async void RunLoop(List<DFlow> list = null)
        {
            if (Cont) return;
            if (Auto) { Toast("Đang chạy sản xuất – dừng ở Giao diện vận hành trước khi chạy thử"); return; }
            Cont = true; Log("Bắt đầu chạy liên tục"); UpdRunUI();
            while (Cont)
            {
                await RunOnceAsync(list, advance: true);
                await Task.Delay((list != null && list.Count > 0 ? list[0] : Sol.F).Interval);
            }
            Log("Dừng chạy liên tục"); UpdRunUI();
        }

        public void StopRun() { if (!Cont) return; Cont = false; UpdRunUI(); }

        /// <summary>Khóa engine: một lần chạy tool tại một thời điểm (Chạy 1 lần ở luồng nền, chạy lại khi chỉnh tham số, Train).</summary>
        public static readonly object EngineLock = new object();

        /// <summary>Thực thi một module (và các module phía trước) bằng engine trên đúng ảnh đang xem.</summary>
        public DResult RunModule(DNode n, bool advance = false)
        {
            var job = PrepareModule(n, advance);
            if (job.Run == null) return n.Res;
            lock (EngineLock) ExecuteModule(job);
            return ApplyModule(n, job);
        }

        /// <summary>
        /// Như RunModule nhưng tool chạy ở luồng nền (chạy lại khi chỉnh tham số / sau Train): giao diện không đứng với ảnh lớn.
        /// Lần chạy đang chờ mà có yêu cầu mới thì chạy lại một lần nữa sau khi xong.
        /// </summary>
        public async Task<DResult> RunModuleAsync(DNode n)
        {
            if (_moduleBusy) { _moduleAgain = n; return n.Res; }
            _moduleBusy = true;
            try
            {
                while (true)
                {
                    var job = PrepareModule(n, false);
                    if (job.Run == null) return n.Res;
                    await Task.Run(() => { lock (EngineLock) ExecuteModule(job); });
                    ApplyModule(n, job);
                    if (_moduleAgain == null) return n.Res;
                    n = _moduleAgain; _moduleAgain = null;
                }
            }
            finally { _moduleBusy = false; }
        }
        private bool _moduleBusy;
        private DNode _moduleAgain;

        private sealed class ModuleJob
        {
            public DFlow Fl; public Flow.Model.FlowDocument Doc; public Flow.Engine.FlowRun Run;
            /// <summary>Lấy sẵn trên luồng giao diện: W.Vm đọc DataContext của cửa sổ, luồng nền không được đụng.</summary>
            public Flow.Engine.FlowEngine Engine;
            public readonly List<(string Id, Flow.Engine.NodeResult R)> Steps = new List<(string, Flow.Engine.NodeResult)>();
        }

        private ModuleJob PrepareModule(DNode n, bool advance)
        {
            var job = new ModuleJob { Fl = Sol.F, Engine = W.Vm.FlowEngine };
            try { job.Doc = Bridge.ToDocument(job.Fl); Bridge.Docs[job.Fl.Id] = job.Doc; }
            catch (Exception ex) { Toast("Không dựng được luồng: " + ex.Message); return job; }
            job.Run = job.Engine.Start(job.Doc, Eng.NextTestFrame(advance), n.Id);
            job.Run.HoldImage = !advance; // Thực thi: giữ ảnh đang xem; Tiếp tục: sang ảnh kế
            return job;
        }

        private void ExecuteModule(ModuleJob job)
        {
            var engine = job.Engine;
            while (!job.Run.IsDone) { var id = job.Run.NextNodeId; job.Steps.Add((id, engine.Step(job.Run))); }
        }

        private DResult ApplyModule(DNode n, ModuleJob job)
        {
            var fl = job.Fl; var run = job.Run; var reg = W.Vm.Registry;
            foreach (var (id, r) in job.Steps)
            {
                var m = fl.Node(id);
                if (m == null) continue;
                if (r.Status == Flow.Engine.NodeStatus.Disabled) { m.St = DStatus.Idle; continue; }
                m.Res = VisionApp.UI.Demo.Bridge.ResultAdapter.From(r, job.Doc.Find(id), reg, DemoFrame.W);
                m.St = m.Res.Ok ? DStatus.Ok : DStatus.Ng; ApplyBindings(m);
            }
            // Ảnh nguồn đổi (đổi nguồn / file, sang ảnh kế): kết quả của các module không chạy lại thuộc ảnh cũ → xóa,
            // nếu không đồ họa của chúng vẽ lệch trên ảnh mới
            Eng.Last.TryGetValue(fl.Id, out var prev);
            if (!ReferenceEquals(SourceImage(prev), SourceImage(run)))
                foreach (var m in fl.Nodes.Where(x => !run.Order.Contains(x.Id))) { m.Res = null; m.St = DStatus.Idle; }
            Eng.Last[fl.Id] = run;
            if (fl == Sol.F) { UpdImage(); Canvas.InvalidateVisual(); RefreshSel(); }
            return n.Res;
        }

        /// <summary>Ảnh của module nguồn đầu tiên trong lần chạy (đối tượng ảnh, để so cùng ảnh hay không).</summary>
        private static object SourceImage(Flow.Engine.FlowRun run)
        {
            if (run == null) return null;
            foreach (var id in run.Order)
                if (run.Results.TryGetValue(id, out var r) && r.Output("img") is object o) return (o as Flow.Engine.FrameInput)?.Image ?? o;
            return null;
        }

        /// <summary>Tối đa số lần chạy giữ trong lịch sử, và tổng bộ nhớ ảnh của lịch sử (ảnh camera 3840² ≈ 15 MB xám / 44 MB màu).</summary>
        public const int HistMax = 50;
        public const long HistImageBudget = 600L * 1024 * 1024;

        /// <summary>Bỏ lần chạy cũ nhất khi quá số lần hoặc quá ngân sách bộ nhớ ảnh (luôn giữ ít nhất lần mới nhất).</summary>
        private void TrimHist()
        {
            long Bytes(System.Windows.Media.Imaging.BitmapSource b) => b == null ? 0 : (long)b.PixelWidth * b.PixelHeight * Math.Max(1, b.Format.BitsPerPixel / 8);
            while (Hist.Count > HistMax) Hist.RemoveAt(Hist.Count - 1);
            var seen = new HashSet<object>(); long total = 0; var keep = 0;
            for (; keep < Hist.Count; keep++)
            {
                var img = Hist[keep].Img;
                if (img != null && seen.Add(img)) total += Bytes(img);
                if (total > HistImageBudget && keep > 0) break;
            }
            while (Hist.Count > Math.Max(1, keep)) Hist.RemoveAt(Hist.Count - 1);
            if (HistIdx != null && HistIdx >= Hist.Count) HistIdx = null;
        }

        public static IEnumerable<DShape> NodeOv(DNode n) => n.Res == null ? Enumerable.Empty<DShape>() : n.Res.Ov.Where(o => n.DispOn(o.Cat));
    }
}
