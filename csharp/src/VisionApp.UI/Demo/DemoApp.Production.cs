using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;
using VisionApp.UI.Demo.Bridge;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Sản xuất (AUTO theo trigger PLC) trên màn VisionMaster, màn Vận hành, thanh trạng thái thiết bị thật.
    public sealed partial class DemoApp
    {
        public VmProduction Prod;
        /// <summary>Đang chạy sản xuất: PLC trigger CAMn → chạy các luồng đã kích hoạt dùng CAMn.</summary>
        public bool Auto => Prod?.IsRunning == true;
        private ChannelResult _lastProd;

        private void InitProduction()
        {
            Prod = new VmProduction(W.Vm.Versions, W.Vm.FlowEngine, Eng.Grab);
            Prod.Completed += r => W.Dispatcher.BeginInvoke(new Action(() => OnProdResult(r)));
            Prod.LogLine += (level, text) => W.Dispatcher.BeginInvoke(new Action(() =>
            {
                Log(text, level == "info" ? (bool?)null : false);
                CommLog(level == "err" ? "ERR" : "INFO", "PLC", text);
            }));
            Prod.DevicesChanged += () => W.Dispatcher.BeginInvoke(new Action(UpdDeviceStatus));
            W.Closed += (_, __) => Prod.Stop();
        }

        private static string V(FlowVerdict v) => v == FlowVerdict.Ok ? "OK" : v == FlowVerdict.Ng ? "NG" : "LỖI";

        /// <summary>Nạp các kênh sản xuất từ bản đang chạy của recipe; false (kèm thông báo) nếu không có kênh nào.</summary>
        private bool LoadProduction()
        {
            if (Recipe == null) { Toast("Lưu giải pháp (đặt tên recipe) và kích hoạt luồng trước khi chạy sản xuất"); return false; }
            Prod.Load(Recipe);
            if (Prod.Channels.Count > 0) return true;
            Toast("Chưa có luồng nào đã kích hoạt dùng camera" + (Prod.Notes.Count > 0 ? " · " + string.Join("; ", Prod.Notes) : ""));
            return false;
        }

        /// <summary>Bật / tắt AUTO. Cần đăng nhập (Người vận hành trở lên) và PLC đã bật trong Giao tiếp.</summary>
        public void ToggleAuto()
        {
            if (Auto)
            {
                Prod.Stop();
                Log("Dừng AUTO");
                UpdRunUI(); UpdDeviceStatus();
                return;
            }
            if (W.Vm.Run.IsAuto) { Toast("Màn Sản xuất (bản trước) đang AUTO – dừng ở đó trước"); return; }
            if (!Views.LoginWindow.Ensure(W, "operator", "Chạy sản xuất cần đăng nhập.")) return;
            if (AppServices.Plc == null || !AppServices.Plc.IsEnabled)
            {
                Toast("Chưa bật PLC – mở Giao tiếp để cấu hình (Vận hành › Trigger tay vẫn thử được)");
                return;
            }
            if (!LoadProduction()) return;
            StopRun();
            try { Prod.Start(); }
            catch (Exception ex) { Toast(ex.Message); return; }
            Log($"Vào AUTO · {Recipe} · lắng nghe trigger PLC {AppServices.Devices.Plc.Ip}:{AppServices.Devices.Plc.Port}");
            foreach (var ch in Prod.Channels)
                Log($"  {ch.CameraId}: " + string.Join(", ", ch.Flows.Select(f => $"{f.Name} v{f.Version.Version}")));
            foreach (var n in Prod.Notes) Log("  bỏ qua " + n);
            UpdRunUI(); UpdDeviceStatus();
        }

        /// <summary>Kích hoạt bản mới khi đang AUTO: "áp dụng ngay" thì nạp lại kênh, "khi đổi ca" thì chờ lần bật AUTO sau.</summary>
        private void OnActivated(Flow.Versioning.FlowVersionInfo info, DFlow f)
        {
            if (!Auto || info == null) return;
            if (info.Apply == "now") { Prod.Load(Recipe); Log($"AUTO: {f.Name} chạy v{info.Version} từ trigger kế tiếp"); }
            else Log($"AUTO: {f.Name} v{info.Version} sẽ áp dụng khi bật lại AUTO (đổi ca)");
        }

        /// <summary>Trigger tay một camera (hoặc mọi camera) — thử kênh sản xuất khi chưa có PLC.</summary>
        private async void ManualTrigger(string cameraId)
        {
            if (Prod.Channels.Count == 0 || Prod.Recipe != Recipe) { if (!LoadProduction()) return; }
            var ids = cameraId == null ? Prod.Channels.Select(c => c.CameraId).ToList() : new List<string> { cameraId };
            foreach (var id in ids) await Prod.RunCameraAsync(id);
        }

        /// <summary>Kết quả một trigger: bộ đếm, nhật ký, kết quả từng module của các luồng trên màn, lịch sử, gửi máy chủ.</summary>
        private void OnProdResult(ChannelResult r)
        {
            _lastProd = r;
            Cycle++; if (r.Verdict == FlowVerdict.Ok) OkCount++; else NgCount++;
            LastAll = r.Verdict == FlowVerdict.Ok;
            var src = r.Source == "plc" ? "PLC" : "tay";
            Log($"{r.CameraId} ({src}) · {V(r.Verdict)} · {r.TotalMs:0.#} ms" +
                (r.Runs.Count > 0 ? " · " + string.Join(", ", r.Runs.Select(x => $"{x.FlowName} v{x.Version} {V(x.Verdict)}")) : "") +
                (r.Error != null ? " · " + r.Error : ""), r.Verdict == FlowVerdict.Ok);
            if (r.Source == "plc")
                CommLog("TX", "PLC", $"{r.CameraId} kết quả {(r.Verdict == FlowVerdict.Ok ? 1 : r.Verdict == FlowVerdict.Ng ? 2 : 3)} ({V(r.Verdict)})");

            var reg = W.Vm.Registry; var shown = false;
            foreach (var fr in r.Runs.Where(x => x.Run != null))
            {
                var fl = Sol.Flows.FirstOrDefault(f => f.Id == fr.FlowId);
                if (fl == null) continue;
                foreach (var n in fl.Nodes)
                {
                    if (!fr.Run.Results.TryGetValue(n.Id, out var nr) || nr.Status == NodeStatus.Disabled) { n.St = DStatus.Idle; n.Res = null; continue; }
                    n.Res = ResultAdapter.From(nr, fr.Run.Document.Find(n.Id), reg, DemoFrame.W);
                    n.St = n.Res.Ok ? DStatus.Ok : DStatus.Ng;
                    ApplyBindings(n);
                }
                Eng.Last[fl.Id] = fr.Run;
                fl.Runs++; fl.LastMs = fr.Run.TotalMs;
                if (fl == Sol.F) shown = true;
            }
            if (shown)
            {
                UpdImage();
                var cur = Sol.F;
                var h = new DHist { No = Cycle, Time = DateTime.Now.ToString("yyyy-MM-dd ") + Ts(), Pose = Frame, Img = DemoFrame.Real, Ok = r.Verdict == FlowVerdict.Ok, Ms = r.TotalMs, Flow = cur.Id };
                foreach (var n in cur.Nodes.Where(n => n.Res != null)) h.Res[n.Id] = (n.Res.Ok, n.Res.Rows, NodeOv(n).ToList());
                Hist.Insert(0, h); if (Hist.Count > 50) Hist.RemoveAt(Hist.Count - 1);
                RenderResults(); RenderTree(); View?.Redraw();
            }
            Publish(r);
            Canvas.InvalidateVisual(); RenderFov(); UpdStatus();
            foreach (var hk in _hooks.ToList()) hk();
        }

        /// <summary>Gửi kết quả từng luồng lên máy chủ (hàng đợi nền, lỗi mạng không chặn sản xuất).</summary>
        private void Publish(ChannelResult r)
        {
            try
            {
                byte[] png = null;
                foreach (var fr in r.Runs.Where(x => x.Run != null))
                {
                    var st = AppServices.Station;
                    var info = new Publishing.StationInfo
                    {
                        LineId = st.LineId, StationId = st.StationId, ProductCode = Recipe, RecipeVersion = st.RecipeVersion,
                        FlowVersion = "v" + fr.Version,
                    };
                    var ev = Publishing.InspectionEventFactory.FromRun(fr.Run, W.Vm.Registry, info, r.CameraId, AppServices.Ids, r.Time);
                    if (png == null && r.Frame != null) png = Controls.ImageExport.ToPng(r.Frame, EngineRun.ToSource(r.Frame));
                    AppServices.Publisher.Enqueue(ev, png);
                }
            }
            catch (Exception ex) { Log("Gửi kết quả lên máy chủ: " + ex.Message, false); }
        }

        // ---------------- thanh trạng thái: thiết bị thật ----------------

        private StackPanel _sbDevices;

        /// <summary>Chấm trạng thái camera / PLC / máy chủ (cập nhật mỗi giây và khi PLC đổi trạng thái).</summary>
        public void UpdDeviceStatus()
        {
            if (_sbDevices == null) return;
            _sbDevices.Children.Clear();
            var gray = Hex("#777777");
            for (var i = 1; i <= 4; i++)
            {
                var id = "CAM" + i;
                var cfg = AppServices.Devices.Camera(id);
                var c = AppServices.Cameras.Peek(id);
                Brush dot; string tail = null, tip;
                var kind = cfg.Kind == "mvs" ? "MVS " + cfg.Serial : cfg.Kind == "folder" ? "Thư mục ảnh" : "Giả lập";
                if (c == null) { dot = gray; tip = $"{id} · {kind} · chưa mở"; }
                else if (c.LastError != null) { dot = Ng; tail = " lỗi"; tip = $"{id} · {kind} · {c.LastError}"; }
                else if (c.IsConnected) { dot = Ok; tip = $"{id} · {kind} · {c.StatusText}"; }
                else { dot = gray; tip = $"{id} · {kind} · {c.StatusText}"; }
                var it = Item(HStack(Dot(dot), Txt($"Cam{i}"), tail == null ? null : Txt(tail, 12, Ng)));
                it.ToolTip = tip;
                _sbDevices.Children.Add(it);
            }
            var plc = AppServices.Plc;
            Brush pd = plc == null ? gray : !plc.IsRunning ? gray : plc.IsConnected ? Ok : Ng;
            var pt = plc == null ? "PLC" : plc.IsRunning && !plc.IsConnected ? "PLC mất kết nối" : plc.IsRunning ? $"PLC · {plc.Triggers}" : "PLC";
            var pi = Item(HStack(Dot(pd), Txt(pt, 12, plc != null && plc.IsRunning && !plc.IsConnected ? Ng : null)));
            pi.ToolTip = plc == null ? "PLC chưa bật (Giao tiếp › PLC)" : plc.StatusText;
            _sbDevices.Children.Add(pi);
            var pub = AppServices.Publisher;
            var sd = pub.QueueLength > 0 && pub.FailedCount > 0 ? Ng : pub.SentCount > 0 ? Ok : gray;
            var si = Item(HStack(Dot(sd), Txt("Máy chủ")));
            si.ToolTip = $"{AppServices.ServerUrl} · đã gửi {pub.SentCount}, lỗi {pub.FailedCount}, chờ {pub.QueueLength}";
            _sbDevices.Children.Add(si);
        }

        // ---------------- giao diện vận hành ----------------

        private void OpWin()
        {
            if (Recipe != null && (Prod.Channels.Count == 0 || Prod.Recipe != Recipe)) { Prod.Load(Recipe); }
            var view = new DemoImageView { GetOverlays = () => Sol.F.Nodes.SelectMany(NodeOv), GetRoiNode = () => null };
            var big = new Border { Height = 130, CornerRadius = new CornerRadius(3), Background = Hex("#3A3A3E") };
            var bigT = new TextBlock { Text = "—", FontSize = 52, FontWeight = FontWeights.ExtraBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var bigS = Txt("", 12, Hex("#EEEEEE")); bigS.HorizontalAlignment = HorizontalAlignment.Center; bigS.Margin = new Thickness(0, 0, 0, 8);
            var bigD = new DockPanel(); DockPanel.SetDock(bigS, Dock.Bottom); bigD.Children.Add(bigS); bigD.Children.Add(bigT);
            big.Child = bigD;
            TextBlock StatVal() => new TextBlock { FontSize = 20, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            var tT = StatVal(); var tP = StatVal(); var tO = StatVal(); var tN = StatVal();
            Border Stat(string l, TextBlock v, Brush c = null) => new Border { Background = Hex("#2A2A2D"), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 8, 8), Child = VStack(Txt(l, 12, c ?? Fg), v) };
            var stats = new UniformGrid { Columns = 2 };
            stats.Children.Add(Stat("Tổng", tT)); stats.Children.Add(Stat("Tỷ lệ OK", tP)); stats.Children.Add(Stat("OK", tO, Ok)); stats.Children.Add(Stat("NG", tN, Ng));
            var chans = new ContentControl();
            var plcText = Txt("", 12, Muted, wrap: true);
            Button BigBtn(string ic, string label, Action a)
            {
                var b = new Button { Height = 84, Background = Hex("#2F2F33"), BorderBrush = Line2, Margin = new Thickness(0, 0, 12, 0), Content = VStack(Icon(ic, 36, Hex("#DDDDDD"), ic != "playLoop"), Txt(label, 12, Hex("#DDDDDD"))) };
                foreach (FrameworkElement c in ((StackPanel)b.Content).Children) c.HorizontalAlignment = HorizontalAlignment.Center;
                b.Click += (_, __) => a(); return b;
            }
            var bAuto = BigBtn("plc", "AUTO (trigger PLC)", ToggleAuto);
            var btns = new UniformGrid { Columns = 2 };
            btns.Children.Add(bAuto);
            btns.Children.Add(BigBtn("play", "Trigger tay mọi camera", () => { if (Auto) { Toast("Đang AUTO – trigger do PLC gửi"); return; } ManualTrigger(null); }));
            void Upd()
            {
                var r = _lastProd;
                if (r != null)
                {
                    bigT.Text = V(r.Verdict);
                    big.Background = r.Verdict == FlowVerdict.Ok ? Hex("#1F9D55") : r.Verdict == FlowVerdict.Ng ? Hex("#E5383B") : Hex("#B7791F");
                    bigS.Text = $"{r.CameraId} · {r.Time:HH:mm:ss} · {r.TotalMs:0.#} ms" + (r.Error != null ? " · " + r.Error : "");
                }
                tT.Text = Cycle.ToString(); tO.Text = OkCount.ToString(); tN.Text = NgCount.ToString(); tP.Text = Cycle > 0 ? $"{OkCount * 100.0 / Cycle:0.0}%" : "—";
                var t = new Table(new[] { "Camera", "Luồng", "Tổng / OK / NG", "Gần nhất", "" }, new[] { "62", "2*", "100", "72", "84" });
                foreach (var ch in Prod.Channels)
                {
                    var id = ch.CameraId; var last = ch.Last;
                    var trig = Btn("Trigger", () => { if (Auto) { Toast("Đang AUTO – trigger do PLC gửi"); return; } ManualTrigger(id); }, small: true);
                    t.AddRow(new object[]
                    {
                        id, string.Join(", ", ch.Flows.Select(f => $"{f.Name} v{f.Version.Version}")),
                        $"{ch.Counters.Total} / {ch.Counters.Ok} / {ch.Counters.Ng}", last == null ? "—" : V(last.Verdict), trig,
                    });
                }
                chans.Content = Prod.Channels.Count > 0 ? (UIElement)t.Grid
                    : Empty("Chưa có luồng nào đã kích hoạt dùng camera (Nguồn ảnh = Camera, chuột phải tab luồng › Kích hoạt)." +
                            (Prod.Notes.Count > 0 ? "\n" + string.Join("\n", Prod.Notes) : ""));
                var plc = AppServices.Plc;
                plcText.Text = (Auto ? "AUTO · " : "Đang dừng · ") + (plc?.StatusText ?? "PLC chưa bật (Giao tiếp › PLC)");
                bAuto.BorderBrush = Auto ? Ok : Line2; bAuto.Background = Auto ? Hex("#1F4D33") : Hex("#2F2F33");
                view.Redraw();
            }
            var side = new DockPanel { Margin = new Thickness(12, 0, 0, 0) };
            DockPanel.SetDock(big, Dock.Top); side.Children.Add(big);
            stats.Margin = new Thickness(0, 12, 0, 0); DockPanel.SetDock(stats, Dock.Top); side.Children.Add(stats);
            DockPanel.SetDock(plcText, Dock.Bottom); side.Children.Add(plcText);
            side.Children.Add(new Border { Background = Hex("#2A2A2D"), BorderBrush = Line, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 4, 0, 8), Child = Scroll(chans) });
            var imgB = new Grid { Background = Hex("#141414") };
            imgB.Children.Add(view);
            var left = new DockPanel(); btns.Margin = new Thickness(0, 12, -12, 0); DockPanel.SetDock(btns, Dock.Bottom); left.Children.Add(btns);
            left.Children.Add(new Border { BorderBrush = Line2, BorderThickness = new Thickness(1), Child = imgB });
            var body = new Grid { Margin = new Thickness(12) };
            body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(440) });
            body.Children.Add(left); Grid.SetColumn(side, 1); body.Children.Add(side);
            Action hook = Upd;
            _hooks.Add(hook); Upd();
            OpenWin(new WinOpts
            {
                Id = "op", Title = "Giao diện vận hành", Icon = "monitor", W = 1240, H = 780, Body = body, Modal = false,
                FootLeft = Txt("Sản xuất chạy bản đang chạy (vN) của các luồng · ảnh hiển thị là của luồng đang mở", 12, Muted),
                OnClose = () => _hooks.Remove(hook),
            });
        }
    }
}
