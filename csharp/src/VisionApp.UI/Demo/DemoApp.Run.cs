using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace VisionApp.UI.Demo
{
    // Chạy luồng (giả lập): một lần, liên tục, dừng; lịch sử ảnh; biến toàn cục; nhật ký; dữ liệu giao tiếp.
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

        private async Task<bool> RunFlow(DFlow fl, bool anim)
        {
            var order = fl.Topo(); var ctx = NewCtx(fl); double tool = 0; var stopped = false;
            foreach (var n in fl.Nodes) { n.St = DStatus.Idle; n.Res = null; }
            if (anim) { Canvas.InvalidateVisual(); View?.Redraw(); }
            var delay = Cont ? 14 : 55;
            foreach (var n in order)
            {
                if (stopped || !n.Enabled) continue;
                n.St = DStatus.Run;
                if (anim) { Canvas.InvalidateVisual(); await Task.Delay(delay); }
                var r = DemoSim.Simulate(n, ctx); ctx.Res[n.Id] = r; n.Res = r; n.St = r.Ok ? DStatus.Ok : DStatus.Ng; tool += r.Ms;
                ApplyBindings(n);
                if (anim) { Canvas.InvalidateVisual(); if (n == Sel) RenderResults(); View?.Redraw(); Mini.InvalidateVisual(); }
                if (!r.Ok && fl.StopOnNG) stopped = true;
            }
            fl.Runs++; fl.ToolMs = tool; fl.AlgMs = tool * .94; fl.LastMs = tool + DemoFrame.R(.4, 1.2);
            return order.All(n => n.Res == null || n.Res.Ok);
        }

        public async void RunOnce(List<DFlow> list = null) => await RunOnceAsync(list);

        public async Task RunOnceAsync(List<DFlow> list = null)
        {
            if (Running) return;
            list = list ?? Sol.Flows.Where(f => f.Enabled).ToList();
            if (list.Count == 0) { Toast("Không có luồng nào đang bật"); return; }
            if (!list.Any(f => f.Nodes.Count > 0)) { Toast("Chưa có module nào trong luồng"); return; }
            Running = true; HistIdx = null; UpdHistBadge(); UpdRunUI();
            Frame = DemoFrame.NewFrame(true);
            var all = true; double ms = 0;
            foreach (var fl in list) { var ok = await RunFlow(fl, fl == Sol.F); all = all && ok; ms += fl.LastMs ?? 0; }
            Cycle++; if (all) OkCount++; else NgCount++;
            void Sv(string n, int v) { var g = Sol.Gvars.FirstOrDefault(x => x.Name == n); if (g != null) g.Val = v.ToString(); }
            Sv("SoLuongOK", OkCount); Sv("SoLuongNG", NgCount);
            var cur = Sol.F;
            if (list.Contains(cur))
            {
                var h = new DHist { No = Cycle, Time = DateTime.Now.ToString("yyyy-MM-dd ") + Ts(), Pose = Frame, Ok = all, Ms = cur.LastMs ?? 0, Flow = cur.Id };
                foreach (var n in cur.Nodes.Where(n => n.Res != null)) h.Res[n.Id] = (n.Res.Ok, n.Res.Rows, NodeOv(n).ToList());
                Hist.Insert(0, h); if (Hist.Count > 50) Hist.RemoveAt(Hist.Count - 1);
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
            Cont = true; Log("Bắt đầu chạy liên tục"); UpdRunUI();
            while (Cont)
            {
                await RunOnceAsync(list);
                await Task.Delay((list != null && list.Count > 0 ? list[0] : Sol.F).Interval);
            }
            Log("Dừng chạy liên tục"); UpdRunUI();
        }

        public void StopRun() { if (!Cont) return; Cont = false; UpdRunUI(); }

        /// <summary>Thực thi một module (chạy các module phía trước nếu chưa có kết quả) trên ảnh hiện tại.</summary>
        public DResult RunModule(DNode n)
        {
            var fl = Sol.F; var ctx = NewCtx(fl); var need = fl.Ancestors(n);
            foreach (var m in fl.Topo())
            {
                if (!need.Contains(m)) continue;
                if (m.Res == null) { m.Res = DemoSim.Simulate(m, ctx); m.St = m.Res.Ok ? DStatus.Ok : DStatus.Ng; }
                ctx.Res[m.Id] = m.Res;
            }
            var r = DemoSim.Simulate(n, ctx); n.Res = r; n.St = r.Ok ? DStatus.Ok : DStatus.Ng; ApplyBindings(n);
            Canvas.InvalidateVisual(); RefreshSel();
            return r;
        }

        public static IEnumerable<DShape> NodeOv(DNode n) => n.Res == null ? Enumerable.Empty<DShape>() : n.Res.Ov.Where(o => n.DispOn(o.Cat));
    }
}
