using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Threading;
using VisionApp.Devices;

namespace VisionApp.UI.Demo
{
    // Quản lý giao tiếp theo VisionMaster: thiết bị chuỗi (TCP / UDP / Serial), sự kiện nhận / gửi, trigger chuỗi / sự kiện,
    // SetGlobalValue, phản hồi (nạp giải pháp, luồng bận / rảnh, camera kết nối / mất), heartbeat (trong CommManager).
    public sealed partial class DemoApp
    {
        public readonly CommManager CommMgr = new CommManager();
        private CommSettings CommCfg => AppServices.Devices.Comm ?? (AppServices.Devices.Comm = new CommSettings());

        private void InitComm()
        {
            CommMgr.Log += (dir, dev, msg) => W.Dispatcher.BeginInvoke(new Action(() => CommLog(dir, dev, msg)));
            CommMgr.Received += (dev, text) => W.Dispatcher.BeginInvoke(new Action(() => OnCommReceived(dev, text)));
            Flow.Nodes.SendNode.SendDevice = (dev, text) => CommMgr.Send(dev, text);
            Flow.Nodes.RecvNode.ReadDevice = (dev, peek) => CommMgr.Take(dev, peek);
            W.Closed += (_, __) => CommMgr.Stop();
            RestartComm();
            // Phản hồi khi camera kết nối / mất kết nối
            var camState = new Dictionary<string, bool>();
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (_, __) =>
            {
                var r = CommCfg.Response;
                for (var i = 1; i <= 4; i++)
                {
                    var id = "CAM" + i; var c = AppServices.Cameras.Peek(id);
                    var on = c != null && c.IsConnected && c.LastError == null;
                    if (camState.TryGetValue(id, out var was) && was != on && r.CameraOn)
                        CommRespond((on ? r.CameraOk : r.CameraLost) + CommText.Unescape(r.Sep) + i);
                    camState[id] = on;
                }
            };
            t.Start();
        }

        /// <summary>Mở lại các thiết bị theo cấu hình đang lưu (gọi khi mở app và sau khi Lưu ở Quản lý giao tiếp).</summary>
        public void RestartComm()
        {
            try { CommMgr.Start(CommCfg); }
            catch (Exception ex) { Log("Giao tiếp: " + ex.Message, false); }
            var n = CommCfg.Devices.Count(d => d.Enabled);
            if (n > 0) Log($"Giao tiếp: mở {n} thiết bị · " + string.Join(", ", CommCfg.Devices.Where(d => d.Enabled).Select(d => $"{d.Name} ({d.Kind} {d.Endpoint})")));
        }

        /// <summary>Gửi chuỗi phản hồi tới thiết bị đặt ở tab Phản hồi (bỏ qua nếu chưa chọn thiết bị).</summary>
        private void CommRespond(string text)
        {
            var dev = CommCfg.Response.Device;
            if (!string.IsNullOrEmpty(dev) && CommMgr.Channel(dev) != null) CommMgr.Send(dev, text);
        }

        /// <summary>Phản hồi khi nạp giải pháp.</summary>
        private void CommOnLoaded()
        {
            var r = CommCfg.Response;
            if (r.LoadOn) CommRespond(r.LoadText);
        }

        /// <summary>Phản hồi luồng bận / rảnh: {chuỗi}{dấu tách}{mã luồng}.</summary>
        private void CommFlowState(DFlow fl, bool busy)
        {
            var r = CommCfg.Response;
            if (r.FlowOn) CommRespond((busy ? r.Busy : r.Idle) + CommText.Unescape(r.Sep) + fl.Id);
        }

        private void OnCommReceived(string dev, string text)
        {
            var cfg = CommCfg;
            // SetGlobalValue: var0=0; var1=…
            var sets = cfg.AllowSetGlobal ? CommText.ParseSetGlobal(text) : null;
            if (sets != null)
            {
                var done = sets.Where(kv => SetGlobalFromComm(kv.Key, kv.Value)).Select(kv => kv.Key).ToList();
                var miss = sets.Select(kv => kv.Key).Except(done).ToList();
                Log($"{dev}: SetGlobalValue {string.Join(", ", done)}" + (miss.Count > 0 ? " · không có biến " + string.Join(", ", miss) : ""), miss.Count == 0 ? (bool?)null : false);
                return;
            }
            // Sự kiện nhận → trường (cập nhật biến cùng tên) → trigger sự kiện
            foreach (var e in cfg.Receive.Where(e => e.Accepts(dev)))
            {
                var f = e.Parse(text);
                if (f == null) continue;
                for (var i = 0; i < f.Length && i < e.Fields.Count; i++)
                    if (!string.IsNullOrWhiteSpace(e.Fields[i])) SetGlobalFromComm(e.Fields[i].Trim(), f[i]);
                foreach (var tr in cfg.EventTriggers.Where(x => x.On && x.Event == e.Name))
                    ExecTrigger(tr.Command, EventTrigger.Resolve(tr.Target, text, f), $"sự kiện {e.Name}");
            }
            // Trigger chuỗi
            foreach (var tr in cfg.StringTriggers.Where(x => x.Matches(dev, text)))
                ExecTrigger(tr.Command, EventTrigger.Resolve(tr.Target, text, null), $"chuỗi \"{CommText.Show(text)}\" từ {dev}");
        }

        private bool SetGlobalFromComm(string name, string value)
        {
            var g = Sol.Gvars.FirstOrDefault(x => x.Name == name);
            if (g == null) return false;
            g.Val = value;
            var e = W.Vm.Globals.FirstOrDefault(x => x.Name == name); if (e != null) e.Value = value;
            return true;
        }

        private DFlow FindFlow(string key) =>
            Sol.Flows.FirstOrDefault(f => string.Equals(f.Name, key, StringComparison.OrdinalIgnoreCase) || string.Equals(f.Id, key, StringComparison.OrdinalIgnoreCase));

        /// <summary>Lệnh của trigger toàn cục: chạy luồng / tất cả / module, chuyển giải pháp, gửi sự kiện.</summary>
        private async void ExecTrigger(string cmd, string target, string why)
        {
            target = (target ?? "").Trim();
            Log($"Trigger {why} → {cmd}{(target.Length > 0 ? " " + target : "")}");
            switch (cmd)
            {
                case TriggerCommands.RunAll:
                    if (Auto) ManualTrigger(null);
                    else if (!Running && !Cont) await RunOnceAsync();
                    else Log("Trigger bỏ qua: đang chạy", false);
                    break;
                case TriggerCommands.RunFlow:
                {
                    var fl = FindFlow(target);
                    if (fl == null) { Log($"Trigger: không có luồng \"{target}\"", false); return; }
                    if (Auto)
                    {
                        var ch = Prod.Channels.FirstOrDefault(c => c.Flows.Any(f => f.FlowId == fl.Id));
                        if (ch == null) { Log($"Trigger: {fl.Name} chưa kích hoạt cho sản xuất", false); return; }
                        await Prod.RunCameraAsync(ch.CameraId);
                    }
                    else if (!Running && !Cont) await RunOnceAsync(new List<DFlow> { fl });
                    else Log("Trigger bỏ qua: đang chạy", false);
                    break;
                }
                case TriggerCommands.RunModule:
                {
                    // Đích "Luồng/Module" (hoặc chỉ tên module của luồng đang xem)
                    var slash = target.LastIndexOf('/');
                    var fl = slash > 0 ? FindFlow(target.Substring(0, slash)) : Sol.F;
                    var name = slash > 0 ? target.Substring(slash + 1) : target;
                    var n = fl?.Nodes.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (n == null) { Log($"Trigger: không có module \"{target}\"", false); return; }
                    if (Auto || Running) { Log("Trigger bỏ qua: đang chạy", false); return; }
                    if (fl != Sol.F) SwitchFlow(Sol.Flows.IndexOf(fl));
                    RunModule(n, advance: true);
                    break;
                }
                case TriggerCommands.SwitchSolution:
                    if (Auto || Running || Cont) { Log("Không chuyển giải pháp khi đang chạy", false); return; }
                    if (!Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root).Contains(target, StringComparer.OrdinalIgnoreCase)) { Log($"Trigger: không có giải pháp \"{target}\"", false); return; }
                    if (string.Equals(target, Recipe, StringComparison.OrdinalIgnoreCase)) { CommOnLoaded(); return; }
                    LoadRecipe(target);
                    break;
                case TriggerCommands.SendEvent:
                {
                    var se = CommCfg.Send.FirstOrDefault(x => x.Name == target);
                    if (se == null) { Log($"Trigger: không có sự kiện gửi \"{target}\"", false); return; }
                    CommMgr.Send(se.Device, se.Assemble(GvGet));
                    break;
                }
            }
        }
    }
}
