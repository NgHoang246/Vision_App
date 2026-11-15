using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VisionApp.Devices;
using VisionApp.Flow.Vm;
using VisionApp.UI.Demo.Bridge;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Cửa sổ Camera / Giao tiếp (PLC Modbus TCP) / Trigger: đọc, ghi cấu hình thiết bị của trạm (devices.json).
    public sealed partial class DemoApp
    {
        private static readonly string[] CamIds = { "CAM1", "CAM2", "CAM3", "CAM4" };

        /// <summary>Sửa cấu hình thiết bị: cần quyền Kỹ sư và không đang AUTO.</summary>
        private bool CanEditDevices()
        {
            if (Auto) { Toast("Dừng sản xuất (Giao diện vận hành › Dừng) trước khi sửa cấu hình thiết bị"); return false; }
            return Views.LoginWindow.Ensure(W, "engineer", "Cài đặt camera / PLC cần quyền Kỹ sư.");
        }

        /// <summary>Lưu cấu hình: tạo lại PLC, đóng camera cũ (lần chụp sau dùng cấu hình mới).</summary>
        private bool SaveDevices(DeviceSettings d)
        {
            if (!CanEditDevices()) return false;
            var err = d.Plc.Enabled ? d.Plc.Validate() : null;
            if (err != null) { Toast(err); return false; }
            try
            {
                AppServices.SaveDevices(d);
                Eng.CloseCameras();
            }
            catch (Exception ex) { Toast("Không lưu được: " + ex.Message); return false; }
            Log("Đã lưu cấu hình thiết bị (devices.json)");
            Toast("Đã lưu cấu hình thiết bị");
            UpdDeviceStatus();
            return true;
        }

        private static DeviceSettings EditCopy()
        {
            var d = AppServices.Devices.Clone();
            foreach (var id in CamIds) { d.Camera(id); d.Plc.Channel(id); }
            d.Plc.Channels = CamIds.Select(id => d.Plc.Channel(id)).ToList();
            return d;
        }

        private static TextBox IntBox(int value, Action<int> set, double width = 90)
        {
            var b = Input(value.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v.Trim(), out var x)) set(x); }, width, mono: true);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        private static TextBox NumBox(double value, Action<double> set, double width = 90)
        {
            var b = Input(value.ToString("0.###", CultureInfo.InvariantCulture), v => { if (double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) set(x); }, width, mono: true);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        /// <summary>Luồng của recipe đang mở có Nguồn ảnh = camera này (bản trên màn và bản đang chạy).</summary>
        private string FlowsUsing(string cam)
        {
            var list = new List<string>();
            foreach (var f in Sol.Flows)
            {
                string c;
                try { c = ProductionPlan.CameraOf(Bridge.ToDocument(f)); } catch { continue; }
                if (!string.Equals(c, cam, StringComparison.OrdinalIgnoreCase)) continue;
                var a = Bridge.Active(f);
                list.Add(f.Name + (a == null ? " (chưa kích hoạt)" : $" (v{a.Version})"));
            }
            return list.Count == 0 ? "—" : string.Join(", ", list);
        }

        // ---------------- Camera ----------------

        private static readonly string[] KindLabels = { "Giả lập", "Thư mục ảnh", "Camera MVS (Hikrobot)" };
        private static readonly string[] KindCodes = { CameraKinds.Simulated, CameraKinds.Folder, CameraKinds.Mvs };

        private void CamWin()
        {
            var d = EditCopy();
            var sel = 0; var side = new StackPanel(); var main = new ContentControl();
            var dirty = false;
            void Render()
            {
                side.Children.Clear();
                for (var i = 0; i < CamIds.Length; i++)
                {
                    var ii = i; var pc = AppServices.Cameras.Peek(CamIds[i]);
                    var dot = pc == null ? Hex("#777777") : pc.LastError != null ? Ng : pc.IsConnected ? Ok : Hex("#777777");
                    side.Children.Add(VTab(HStack(Dot(dot), Txt($"Cam{i + 1}", 12, i == sel ? Brushes.White : Hex("#BBBBBB"))), i == sel, () => { sel = ii; Render(); }));
                }
                var id = CamIds[sel]; var c = d.Camera(id);
                var p = new StackPanel();
                p.Children.Add(Section("Thông tin"));
                p.Children.Add(Row("Tên", Txt($"Cam{sel + 1} ({id})")));
                var ki = Math.Max(0, Array.IndexOf(KindCodes, c.Kind));
                p.Children.Add(Row("Giao tiếp", Combo(KindLabels, KindLabels[ki], v => { c.Kind = KindCodes[Array.IndexOf(KindLabels, v)]; dirty = true; Render(); }, 220)));
                var pc2 = AppServices.Cameras.Peek(id);
                var on = pc2 != null && pc2.IsConnected && pc2.LastError == null;
                var stText = pc2 == null ? "Chưa mở" : pc2.LastError != null ? "Lỗi: " + pc2.LastError : pc2.IsConnected ? "Đã kết nối" : "Mất kết nối";
                // Nút trước, chữ trạng thái xuống dòng được (lỗi MVS có thể dài)
                var reBtn = Btn(on ? "Chụp lại" : "Kết nối lại", () => { if (dirty) { Toast("Lưu cấu hình trước"); return; } TestGrab(id, Render); }, small: true);
                reBtn.VerticalAlignment = VerticalAlignment.Top; reBtn.Margin = new Thickness(0, 0, 10, 0);
                var stT = Txt(stText, 12, on ? Ok : pc2?.LastError != null ? Ng : Muted, wrap: true);
                var st = new DockPanel(); DockPanel.SetDock(reBtn, Dock.Left); st.Children.Add(reBtn); st.Children.Add(stT);
                p.Children.Add(Row("Trạng thái", st));
                if (c.Kind == CameraKinds.Mvs)
                {
                    var serial = Input(c.Serial, v => { c.Serial = v.Trim(); dirty = true; }, 180, mono: true);
                    var scan = Btn("Quét", null, small: true);
                    scan.Click += (_, __) =>
                    {
                        IReadOnlyList<(string Serial, string Text)> found;
                        try { found = DeviceFactory.ScanMvs(); } catch (Exception ex) { Toast(ex.Message); return; }
                        if (found.Count == 0) { Toast("Không thấy camera MVS nào"); return; }
                        ShowMenu(found.Select(f => new MI { T = f.Text, Fn = () => { c.Serial = f.Serial; dirty = true; Render(); } }), scan, PlacementMode.Bottom);
                    };
                    scan.Margin = new Thickness(8, 0, 0, 0);
                    p.Children.Add(Row("Địa chỉ (serial)", HStack(serial, scan)));
                    p.Children.Add(Section("Thông số chụp"));
                    p.Children.Add(Row("Phơi sáng (µs)", NumBox(c.ExposureUs, v => { c.ExposureUs = v; dirty = true; })));
                    p.Children.Add(Row("Độ lợi (dB)", NumBox(c.Gain, v => { c.Gain = v; dirty = true; })));
                    p.Children.Add(Row("Chờ ảnh tối đa (ms)", IntBox(c.GrabTimeoutMs, v => { c.GrabTimeoutMs = Math.Max(100, v); dirty = true; })));
                    p.Children.Add(Row("Số lần chụp lại", IntBox(c.GrabRetries, v => { c.GrabRetries = Math.Max(0, v); dirty = true; })));
                    p.Children.Add(Row("Ép Mono8", Switch(c.ForceMono8, v => { c.ForceMono8 = v; dirty = true; })));
                    var lines = Input(c.LightLines, v => { c.LightLines = v; dirty = true; }, 120, mono: true); lines.HorizontalAlignment = HorizontalAlignment.Left;
                    lines.ToolTip = "Line output bật đèn khi chụp, cách nhau dấu phẩy (vd 1,2). Trống = không dùng";
                    p.Children.Add(Row("Line bật đèn", lines));
                    p.Children.Add(Row("Trễ sau bật đèn (ms)", IntBox(c.LightDelayMs, v => { c.LightDelayMs = Math.Max(0, v); dirty = true; })));
                }
                else if (c.Kind == CameraKinds.Folder)
                {
                    var folder = Input(c.Folder, v => { c.Folder = v.Trim(); dirty = true; }, 320, mono: true);
                    var browse = Btn("…", () =>
                    {
                        using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = $"Thư mục ảnh cho {id} (mỗi lần chụp lấy ảnh kế tiếp)", SelectedPath = c.Folder ?? "" })
                            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { c.Folder = dlg.SelectedPath; dirty = true; Render(); }
                    }, small: true);
                    browse.Margin = new Thickness(8, 0, 0, 0);
                    p.Children.Add(Row("Địa chỉ (thư mục)", HStack(folder, browse)));
                    p.Children.Add(Row("", Txt("Mỗi lần chụp lấy ảnh kế tiếp trong thư mục (thử sản xuất khi chưa có camera).", 11.5, Muted, wrap: true)));
                }
                else p.Children.Add(Row("", Txt("Ảnh mô phỏng có sẵn trong app (không cần camera).", 11.5, Muted)));

                p.Children.Add(Section("Luồng dùng camera"));
                p.Children.Add(Row("Luồng", Txt(FlowsUsing(id), 12, null, wrap: true)));
                main.Content = Scroll(p);
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "cam", Title = "Quản lý camera", Icon = "camera", W = 860, H = 600, Body = VTabs(side, main), FootLeft = Txt("Tối đa 4 camera / trạm · lưu vào devices.json", 12, Muted),
                Foot = new UIElement[]
                {
                    Btn("Chụp thử", () => { if (dirty) { Toast("Lưu cấu hình trước khi chụp thử"); return; } TestGrab(CamIds[sel], Render); }, icon: "camera"),
                    Btn("Lưu", () => { if (SaveDevices(d)) { dirty = false; d = EditCopy(); Render(); } }, primary: true),
                    Btn("Đóng", () => w.Close()),
                },
            });
        }

        /// <summary>Chụp một ảnh từ camera dùng chung (luồng nền) và hiện lên khung ảnh.</summary>
        private async void TestGrab(string cam, Action after)
        {
            Toast($"Đang chụp {cam}…");
            var sw = Stopwatch.StartNew();
            try
            {
                var f = await Task.Run(() => Eng.Grab(cam));
                var ms = sw.Elapsed.TotalMilliseconds;
                var img = EngineRun.ToSource(f);
                if (img != null) { HistIdx = null; UpdHistBadge(); DemoFrame.Real = img; FitIfResized(); View?.Redraw(); }
                Toast($"{cam}: {f.Width}×{f.Height} · {ms:0} ms");
                Log($"Chụp thử {cam}: {f.Width}×{f.Height} · {ms:0} ms");
            }
            catch (Exception ex)
            {
                var m = ex.Message.StartsWith(cam, StringComparison.OrdinalIgnoreCase) ? ex.Message : $"{cam}: {ex.Message}";
                Toast(m); Log("Chụp thử " + m, false);
            }
            after?.Invoke(); UpdDeviceStatus();
        }

        // ---------------- Giao tiếp (bố cục VisionMaster: Thiết bị / Nhận / Gửi / Heartbeat / Phản hồi) ----------------

        /// <summary>Ô địa chỉ thanh ghi "D [100]".</summary>
        private static UIElement RegBox(int value, Action<int> set, double width = 70) => HStack(Txt("D ", 12, Muted), IntBox(value, set, width));

        private void CommWin()
        {
            var d = EditCopy();
            var tab = "dev"; var dtab = "rx";
            var main = new ContentControl();
            var side = new StackPanel { Background = Hex("#212123") };
            var tabs = new[] { ("dev", "Thiết bị", "plc"), ("recv", "Nhận", "recv"), ("send", "Gửi", "send"), ("heart", "Heartbeat", "heart"), ("resp", "Phản hồi", "reply") };
            var testText = Txt("", 12, Muted, wrap: true);
            void Side()
            {
                side.Children.Clear();
                foreach (var (k, l, ic) in tabs)
                {
                    var on = k == tab; var kk = k;
                    var it = new Border
                    {
                        Padding = new Thickness(4, 14, 4, 14), BorderThickness = new Thickness(2, 0, 0, 0), BorderBrush = on ? Accent : Brushes.Transparent, Background = on ? PanelBg : Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                        Child = VStack(Icon(ic, 22, on ? Accent : Hex("#AAAAAA")), Txt(l, 11.5, on ? Accent : Hex("#AAAAAA"))),
                    };
                    foreach (FrameworkElement c in ((StackPanel)it.Child).Children) c.HorizontalAlignment = HorizontalAlignment.Center;
                    it.MouseLeftButtonUp += (_, __) => { tab = kk; Side(); Render(); };
                    side.Children.Add(it);
                }
            }
            UIElement ListTable(string title, Table t, string note) =>
                VStack(Section(title), t.Grid, new Border { Padding = new Thickness(14, 10, 14, 10), Child = Txt(note, 11.5, Muted, wrap: true) });
            void Render()
            {
                var p = d.Plc;
                if (tab == "dev")
                {
                    // Danh sách thiết bị: trạm có một PLC Modbus TCP (bật / tắt bằng công tắc như VisionMaster)
                    var list = new StackPanel();
                    var add = IconBtn("plus", "Thêm thiết bị", () => Toast("Trạm dùng một PLC Modbus TCP · camera MVS ở Camera · đầu đọc RFID ở Cài đặt"));
                    var lh = new DockPanel { Margin = new Thickness(14, 10, 10, 6) }; DockPanel.SetDock(add, Dock.Right); lh.Children.Add(add); lh.Children.Add(Txt("Danh sách thiết bị", 12.5, Brushes.White, true));
                    list.Children.Add(lh);
                    var row = new DockPanel { Margin = new Thickness(10, 7, 10, 7) };
                    var swt = Switch(p.Enabled, v => p.Enabled = v); DockPanel.SetDock(swt, Dock.Right); row.Children.Add(swt);
                    row.Children.Add(VStack(Txt("1 PLC"), Txt("Modbus TCP", 11, Muted)));
                    list.Children.Add(new Border { Background = AccentSoft, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = row });

                    var ps = new StackPanel();
                    ps.Children.Add(Section("Thiết lập tham số · Modbus TCP"));
                    var ip = Input(p.Ip, v => p.Ip = v.Trim(), 160, mono: true); ip.HorizontalAlignment = HorizontalAlignment.Left;
                    ps.Children.Add(Row("IP đích", ip));
                    ps.Children.Add(Row("Cổng", IntBox(p.Port, v => p.Port = v)));
                    ps.Children.Add(Row("Địa chỉ thiết bị (Unit ID)", IntBox(p.UnitId, v => p.UnitId = v)));
                    ps.Children.Add(Row("Chu kỳ đọc (ms)", IntBox(p.PollMs, v => p.PollMs = Math.Max(5, v))));
                    ps.Children.Add(Row("Timeout (ms)", IntBox(p.TimeoutMs, v => p.TimeoutMs = Math.Max(100, v))));
                    ps.Children.Add(Row("Kiểu dữ liệu", Txt("Thanh ghi giữ 16 bit (FC03 / FC06) · địa chỉ đếm từ 0", 12, Muted)));
                    var recon = Switch(true, null); recon.IsEnabled = false; recon.ToolTip = "Luôn tự kết nối lại khi mất PLC";
                    ps.Children.Add(Row("Tự kết nối lại", recon));
                    DockPanel.SetDock(ps, Dock.Top);

                    var right = new DockPanel();
                    right.Children.Add(ps);
                    var dataTabs = Tabs(new[] { "Dữ liệu nhận", "Dữ liệu gửi" }, dtab == "rx" ? 0 : 1, i => { dtab = i == 0 ? "rx" : "tx"; Render(); }, 32);
                    var test = Btn("Kiểm tra kết nối", null, small: true);
                    test.Click += async (_, __) =>
                    {
                        testText.Text = $"Đang kết nối {p.Ip}:{p.Port}…"; testText.Foreground = Muted;
                        var cfg = p; string msg = null;
                        var ok = await Task.Run(() => PlcService.Test(cfg, out msg));
                        testText.Text = (ok ? "✔ " : "✘ ") + msg; testText.Foreground = ok ? Ok : Ng;
                        CommLog(ok ? "RX" : "ERR", $"{cfg.Ip}:{cfg.Port}", msg);
                    };
                    var dh = new DockPanel { Background = Panel2 }; DockPanel.SetDock(test, Dock.Right); test.Margin = new Thickness(0, 0, 6, 0); dh.Children.Add(test); dh.Children.Add(dataTabs);
                    var lines = Comm.Where(c => dtab == "rx" ? c.Dir != "TX" : c.Dir == "TX").Take(120).ToList();
                    var dataBox = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
                    if (lines.Count == 0) dataBox.Children.Add(Txt("Chưa có dữ liệu – bật Chạy liên tục ở Giao diện vận hành để lắng nghe PLC.", 11.5, Muted));
                    foreach (var c in lines) dataBox.Children.Add(HStack(Txt($"[{c.T}] {c.Ep} ", 11.5, Muted, mono: true), Txt(c.Msg, 11.5, c.Dir == "ERR" ? Ng : null, mono: true)));
                    var df = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                    var clr = Btn("Xóa", () => { Comm.Clear(); Render(); }, small: true); DockPanel.SetDock(clr, Dock.Right); df.Children.Add(clr);
                    var refresh = Btn("Làm mới", Render, small: true); refresh.Margin = new Thickness(0, 0, 6, 0); DockPanel.SetDock(refresh, Dock.Right); df.Children.Add(refresh);
                    df.Children.Add(testText);
                    var data = new DockPanel { Margin = new Thickness(14, 12, 14, 12) };
                    DockPanel.SetDock(dh, Dock.Top); data.Children.Add(dh);
                    DockPanel.SetDock(df, Dock.Bottom); data.Children.Add(df);
                    data.Children.Add(new Border { Background = Hex("#18181A"), BorderBrush = Line, BorderThickness = new Thickness(1), Child = Scroll(dataBox) });
                    right.Children.Add(data);
                    var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(240) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = Scroll(list) });
                    Grid.SetColumn(right, 1); g.Children.Add(right);
                    main.Content = g;
                }
                else if (tab == "recv")
                {
                    var t = new Table(new[] { "STT", "Tên sự kiện", "Kiểu xử lý", "Thiết bị", "Thanh ghi", "Đầu ra" }, new[] { "50", "*", "*", "80", "110", "*" });
                    t.AddRow(new object[] { "0", "Nhận trigger chung", "Đọc thanh ghi", "1 PLC", RegBox(p.TriggerRegister, v => p.TriggerRegister = v), $"Mã camera 1–4 · {p.RunAllCode} = tất cả" });
                    var i = 1;
                    foreach (var ch in p.Channels.Where(c => c.TriggerRegister >= 0))
                        t.AddRow(new object[] { (i++).ToString(), "Nhận trigger " + ch.CameraId, "Đọc thanh ghi", "1 PLC", RegBox(ch.TriggerRegister, v => ch.TriggerRegister = v), "Khác 0 = chụp" });
                    main.Content = Scroll(ListTable("Danh sách sự kiện nhận", t,
                        $"PLC ghi mã vào D{p.TriggerRegister}; mã của từng camera và trigger riêng đặt ở Trigger toàn cục. -1 = không dùng."));
                }
                else if (tab == "send")
                {
                    var t = new Table(new[] { "STT", "Tên sự kiện", "Kiểu", "Thiết bị", "Thanh ghi", "Nội dung" }, new[] { "50", "*", "100", "80", "110", "*" });
                    var i = 0;
                    void R(string name, int reg, Action<int> set, string content) => t.AddRow(new object[] { (i++).ToString(), name, "Ghi thanh ghi", "1 PLC", RegBox(reg, set), content });
                    R("Trạng thái", p.StatusRegister, v => p.StatusRegister = v, "1 bận · 2 xong · 3 lỗi");
                    R("Kết quả chu kỳ", p.CycleResultRegister, v => p.CycleResultRegister = v, "Khi chạy tất cả: 1 OK · 2 NG");
                    R("Kết quả lần chạy", p.LastResultRegister, v => p.LastResultRegister = v, "1 OK · 2 NG · 3 lỗi");
                    foreach (var ch in p.Channels)
                    {
                        var c = ch;
                        R("Kết quả " + c.CameraId, c.ResultRegister, v => c.ResultRegister = v, "1 OK · 2 NG · 3 lỗi (gộp các luồng)");
                        R("Mã lỗi " + c.CameraId, c.DefectRegister, v => c.DefectRegister = v, "Thứ tự “Loại lỗi” của module Kết quả NG");
                    }
                    main.Content = Scroll(ListTable("Danh sách sự kiện gửi", t, "Giá trị đo ghi lên PLC bằng module “Gửi PLC” trong luồng (chỉ ghi khi chạy sản xuất). -1 = không ghi."));
                }
                else if (tab == "heart")
                {
                    var t = new Table(new[] { "Thiết bị", "Kiểu", "Nội dung gửi", "Chu kỳ (ms)", "Bật" }, new[] { "*", "*", "*", "*", "84" }, new[] { false, false, false, false, true });
                    var on = p.HeartbeatRegister >= 0;
                    var reg = RegBox(on ? p.HeartbeatRegister : 105, v => { if (p.HeartbeatRegister >= 0) p.HeartbeatRegister = v; });
                    t.AddRow(new object[] { "1 PLC", "Thanh ghi tăng dần", reg, "1000", Switch(on, v => { p.HeartbeatRegister = v ? 105 : -1; Render(); }) }, center: new[] { false, false, false, false, true });
                    main.Content = Scroll(ListTable("Heartbeat", t, "PC tăng giá trị thanh ghi mỗi giây để PLC biết PC còn sống."));
                }
                else
                {
                    var s = VStack(Section("Cấu hình phản hồi"),
                        Row("Thiết bị giao tiếp", Txt("1 PLC (Modbus TCP)")),
                        Row("Mã chạy tất cả", IntBox(p.RunAllCode, v => p.RunAllCode = v)),
                        Row("PC xóa trigger", Switch(p.PcClearTrigger, v => p.PcClearTrigger = v)),
                        Row("", Txt($"PLC ghi mã → PC ghi D{p.StatusRegister} = 1 → chụp, chạy các luồng của camera → ghi kết quả → D{p.StatusRegister} = 2 → PC xóa D{p.TriggerRegister} về 0 (nếu bật).", 11.5, Muted, wrap: true)));
                    main.Content = Scroll(s);
                }
            }
            Side(); Render();
            var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) }); body.ColumnDefinitions.Add(new ColumnDefinition());
            body.Children.Add(new Border { Background = Hex("#212123"), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = side });
            Grid.SetColumn(main, 1); body.Children.Add(main);
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "comm", Title = "Quản lý giao tiếp", Icon = "network", W = 1060, H = 640, Body = body,
                FootLeft = Txt(AppServices.Plc?.StatusText ?? "PLC chưa bật", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }

        // ---------------- Trigger toàn cục (bố cục VisionMaster: Index / Sự kiện / Kiểu / Cấu hình / Bật) ----------------

        private void TrigWin()
        {
            var d = EditCopy();
            var body = new ContentControl(); var tabIdx = 0;
            void Render()
            {
                var p = d.Plc;
                var c5 = new[] { false, false, false, false, true };
                var t = new Table(new[] { "STT", "Sự kiện trigger", "Kiểu", "Cấu hình trigger", "Bật" }, new[] { "50", "*", "110", "*", "84" }, c5);
                var i = 1;
                foreach (var ch in p.Channels)
                {
                    var c = ch;
                    var ev = HStack(Txt($"PLC D{p.TriggerRegister} = ", 12), IntBox(Math.Max(0, c.TriggerCode), v => c.TriggerCode = v, 56));
                    t.AddRow(new object[] { (i++).ToString(), ev, "Chạy camera", $"Chạy {c.CameraId}: {FlowsUsing(c.CameraId)}",
                        Switch(c.TriggerCode > 0, v => { c.TriggerCode = v ? Math.Max(1, p.Channels.IndexOf(c) + 1) : 0; Render(); }) }, center: c5);
                }
                t.AddRow(new object[] { (i++).ToString(), HStack(Txt($"PLC D{p.TriggerRegister} = ", 12), IntBox(p.RunAllCode, v => p.RunAllCode = v, 56)), "Chạy tất cả",
                    "Mọi camera có luồng · kết quả chu kỳ D" + p.CycleResultRegister, Switch(true, null) }, center: c5);
                foreach (var ch in p.Channels.Where(x => x.TriggerRegister >= 0))
                {
                    var c = ch;
                    var del = IconBtn("close", "Bỏ trigger riêng", () => { c.TriggerRegister = -1; c.StatusRegister = -1; Render(); });
                    t.AddRow(new object[] { (i++).ToString(), HStack(Txt("PLC D", 12), IntBox(c.TriggerRegister, v => c.TriggerRegister = v, 56), Txt(" ≠ 0 (trigger riêng)", 12, Muted)),
                        "Chạy camera", HStack(Txt($"Chạy {c.CameraId} · trạng thái riêng D", 12), IntBox(c.StatusRegister, v => c.StatusRegister = v, 56)), del }, center: c5);
                }
                var add = Btn("Thêm trigger riêng", null, icon: "plus");
                add.Click += (_, __) => ShowMenu(p.Channels.Where(x => x.TriggerRegister < 0).Select(x => new MI
                {
                    T = x.CameraId, Fn = () =>
                    {
                        var n = p.Channels.IndexOf(x);
                        x.TriggerRegister = 120 + n * 2; x.StatusRegister = 121 + n * 2; Render();
                    },
                }), add, PlacementMode.Bottom);
                var tabs = new Border
                {
                    Height = 32, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = Tabs(new[] { "Sự kiện trigger", "Trigger chuỗi" }, tabIdx, k => { tabIdx = k; Render(); }, 32),
                };
                body.Content = tabIdx == 0
                    ? VStack(tabs, t.Grid, new Border { Padding = new Thickness(14, 10, 14, 10), HorizontalAlignment = HorizontalAlignment.Left, Child = add })
                    : VStack(tabs, Empty("Trigger theo chuỗi (TCP / Serial) chưa dùng: trạm nhận trigger qua PLC Modbus TCP."));
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "trig", Title = "Trigger toàn cục", Icon = "trigger", W = 920, H = 460, Body = Scroll(body),
                FootLeft = Txt("Trigger CAMn chạy mọi luồng đã kích hoạt có Nguồn ảnh = CAMn · một luồng NG → NG", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }
    }
}
