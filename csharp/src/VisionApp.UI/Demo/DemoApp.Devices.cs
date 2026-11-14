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
            if (Auto || W.Vm.Run.IsAuto) { Toast("Dừng AUTO trước khi sửa cấu hình thiết bị"); return false; }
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
                W.Vm.Run.ReloadCameras();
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
                p.Children.Add(Section("Camera " + id));
                var ki = Math.Max(0, Array.IndexOf(KindCodes, c.Kind));
                p.Children.Add(Row("Loại", Combo(KindLabels, KindLabels[ki], v => { c.Kind = KindCodes[Array.IndexOf(KindLabels, v)]; dirty = true; Render(); }, 220)));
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
                    p.Children.Add(Row("Serial", HStack(serial, scan)));
                    p.Children.Add(Section("Thông số chụp"));
                    p.Children.Add(Row("Phơi sáng (µs)", NumBox(c.ExposureUs, v => { c.ExposureUs = v; dirty = true; })));
                    p.Children.Add(Row("Độ lợi (dB)", NumBox(c.Gain, v => { c.Gain = v; dirty = true; })));
                    p.Children.Add(Row("Chờ ảnh tối đa (ms)", IntBox(c.GrabTimeoutMs, v => { c.GrabTimeoutMs = Math.Max(100, v); dirty = true; })));
                    p.Children.Add(Row("Số lần chụp lại", IntBox(c.GrabRetries, v => { c.GrabRetries = Math.Max(0, v); dirty = true; })));
                    p.Children.Add(Row("Ép Mono8", Switch(c.ForceMono8, v => { c.ForceMono8 = v; dirty = true; })));
                    p.Children.Add(Row("Line bật đèn", Input(c.LightLines, v => { c.LightLines = v; dirty = true; }, 120, mono: true)));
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
                    p.Children.Add(Row("Thư mục", HStack(folder, browse)));
                    p.Children.Add(Row("", Txt("Mỗi lần chụp lấy ảnh kế tiếp trong thư mục (thử sản xuất khi chưa có camera).", 11.5, Muted, wrap: true)));
                }
                else p.Children.Add(Row("", Txt("Ảnh mô phỏng có sẵn trong app (không cần camera).", 11.5, Muted)));

                p.Children.Add(Section("Trạng thái"));
                var pc2 = AppServices.Cameras.Peek(id);
                p.Children.Add(Row("Kết nối", Txt(pc2 == null ? "Chưa mở (mở khi chụp lần đầu)" : pc2.LastError ?? pc2.StatusText, 12, pc2?.LastError != null ? Ng : null, wrap: true)));
                p.Children.Add(Row("Luồng dùng camera", Txt(FlowsUsing(id), 12, null, wrap: true)));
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
            catch (Exception ex) { Toast($"{cam}: {ex.Message}"); Log($"Chụp thử {cam}: {ex.Message}", false); }
            after?.Invoke(); UpdDeviceStatus();
        }

        // ---------------- Giao tiếp: PLC Modbus TCP ----------------

        private void CommWin()
        {
            var d = EditCopy(); var p0 = d.Plc;
            var tab = "plc"; var main = new ContentControl(); var side = new StackPanel { Background = Hex("#212123") };
            var testText = Txt("", 12, Muted, wrap: true);
            void Side()
            {
                side.Children.Clear();
                foreach (var (k, l, ic) in new[] { ("plc", "PLC", "plc"), ("log", "Nhật ký", "recv") })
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
            void Render()
            {
                var p = d.Plc;
                if (tab == "plc")
                {
                    var s = new StackPanel();
                    s.Children.Add(Section("PLC · Modbus TCP"));
                    s.Children.Add(Row("Dùng PLC", Switch(p.Enabled, v => p.Enabled = v)));
                    var ip = Input(p.Ip, v => p.Ip = v.Trim(), 160, mono: true); ip.HorizontalAlignment = HorizontalAlignment.Left;
                    s.Children.Add(Row("IP", ip));
                    s.Children.Add(Row("Cổng", IntBox(p.Port, v => p.Port = v)));
                    s.Children.Add(Row("Unit ID", IntBox(p.UnitId, v => p.UnitId = v)));
                    s.Children.Add(Row("Chu kỳ đọc (ms)", IntBox(p.PollMs, v => p.PollMs = Math.Max(5, v))));
                    s.Children.Add(Row("Timeout (ms)", IntBox(p.TimeoutMs, v => p.TimeoutMs = Math.Max(100, v))));
                    var test = Btn("Kiểm tra kết nối", null, small: true); test.HorizontalAlignment = HorizontalAlignment.Left;
                    test.Click += async (_, __) =>
                    {
                        testText.Text = $"Đang kết nối {p.Ip}:{p.Port}…"; testText.Foreground = Muted;
                        var cfg = p; string msg = null;
                        var ok = await Task.Run(() => PlcService.Test(cfg, out msg));
                        testText.Text = (ok ? "✔ " : "✘ ") + msg; testText.Foreground = ok ? Ok : Ng;
                    };
                    testText.Margin = new Thickness(0, 4, 0, 0);
                    s.Children.Add(Row("", VStack(test, testText)));
                    s.Children.Add(Section("Bắt tay (thanh ghi giữ D = địa chỉ Modbus, đếm từ 0)"));
                    s.Children.Add(Row("Trigger chung", HStack(Txt("D ", 12, Muted), IntBox(p.TriggerRegister, v => p.TriggerRegister = v), Txt("   -1 = không dùng", 11.5, Muted))));
                    s.Children.Add(Row("Mã chạy tất cả", IntBox(p.RunAllCode, v => p.RunAllCode = v)));
                    s.Children.Add(Row("Trạng thái", HStack(Txt("D ", 12, Muted), IntBox(p.StatusRegister, v => p.StatusRegister = v), Txt("   1 bận · 2 xong · 3 lỗi", 11.5, Muted))));
                    s.Children.Add(Row("Kết quả chu kỳ", HStack(Txt("D ", 12, Muted), IntBox(p.CycleResultRegister, v => p.CycleResultRegister = v), Txt("   khi chạy tất cả: 1 OK · 2 NG", 11.5, Muted))));
                    s.Children.Add(Row("Kết quả lần chạy", HStack(Txt("D ", 12, Muted), IntBox(p.LastResultRegister, v => p.LastResultRegister = v))));
                    s.Children.Add(Row("Heartbeat", HStack(Txt("D ", 12, Muted), IntBox(p.HeartbeatRegister, v => p.HeartbeatRegister = v), Txt("   PC tăng mỗi giây · -1 = không dùng", 11.5, Muted))));
                    s.Children.Add(Row("PC xóa trigger", Switch(p.PcClearTrigger, v => p.PcClearTrigger = v)));
                    s.Children.Add(Row("", Txt($"Mã trigger và thanh ghi kết quả từng camera: cửa sổ Trigger.\nPLC ghi mã camera (1–4) hoặc {p.RunAllCode} vào D{p.TriggerRegister} → PC ghi D{p.StatusRegister} = 1, chạy, ghi kết quả, D{p.StatusRegister} = 2, rồi xóa D{p.TriggerRegister} về 0.", 11.5, Muted, wrap: true)));
                    main.Content = Scroll(s);
                }
                else
                {
                    var box = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
                    if (Comm.Count == 0) box.Children.Add(Txt("Chưa có dữ liệu – bật AUTO để lắng nghe PLC.", 11.5, Muted));
                    foreach (var c in Comm.Take(150)) box.Children.Add(HStack(Txt($"[{c.T}] {c.Dir,-4} ", 11.5, Muted, mono: true), Txt(c.Msg, 11.5, c.Dir == "ERR" ? Ng : null, mono: true)));
                    var bar = HStack(Btn("Làm mới", Render, small: true), new Border { Width = 6 }, Btn("Xóa", () => { Comm.Clear(); Render(); }, small: true));
                    bar.Margin = new Thickness(14, 10, 14, 6);
                    var dp = new DockPanel(); DockPanel.SetDock(bar, Dock.Top); dp.Children.Add(bar);
                    dp.Children.Add(new Border { Margin = new Thickness(14, 0, 14, 12), Background = Hex("#18181A"), BorderBrush = Line, BorderThickness = new Thickness(1), Child = Scroll(box) });
                    main.Content = dp;
                }
            }
            Side(); Render();
            var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) }); body.ColumnDefinitions.Add(new ColumnDefinition());
            body.Children.Add(new Border { Background = Hex("#212123"), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = side });
            Grid.SetColumn(main, 1); body.Children.Add(main);
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "comm", Title = "Quản lý giao tiếp", Icon = "network", W = 900, H = 640, Body = body,
                FootLeft = Txt(AppServices.Plc?.StatusText ?? "PLC chưa bật", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }

        // ---------------- Trigger ----------------

        private void TrigWin()
        {
            var d = EditCopy();
            var body = new ContentControl();
            void Render()
            {
                var p = d.Plc;
                var t = new Table(new[] { "Camera", "Mã trigger", "Trigger riêng D", "Trạng thái riêng D", "Kết quả D", "Mã lỗi D", "Luồng dùng camera" },
                    new[] { "70", "90", "110", "120", "90", "90", "2*" });
                foreach (var id in CamIds)
                {
                    var ch = p.Channel(id);
                    t.AddRow(new object[]
                    {
                        id, IntBox(ch.TriggerCode, v => ch.TriggerCode = v, 70), IntBox(ch.TriggerRegister, v => ch.TriggerRegister = v, 80),
                        IntBox(ch.StatusRegister, v => ch.StatusRegister = v, 80), IntBox(ch.ResultRegister, v => ch.ResultRegister = v, 70),
                        IntBox(ch.DefectRegister, v => ch.DefectRegister = v, 70), Txt(FlowsUsing(id), 12, null, wrap: true),
                    });
                }
                body.Content = VStack(
                    Section("Trigger theo camera (PLC Modbus TCP)"), t.Grid,
                    new Border
                    {
                        Padding = new Thickness(14, 10, 14, 10),
                        Child = Txt($"• Trigger chung: PLC ghi mã trigger của camera vào D{p.TriggerRegister} ({p.RunAllCode} = mọi camera).\n" +
                                    "• Trigger riêng (tùy chọn, -1 = không dùng): PLC ghi giá trị khác 0 vào thanh ghi riêng; các camera chạy song song.\n" +
                                    "• Kết quả: 1 OK · 2 NG · 3 lỗi — gộp mọi luồng đã kích hoạt có Nguồn ảnh = camera đó (một luồng NG → NG).\n" +
                                    "• Mã lỗi: thứ tự “Loại lỗi” của module Kết quả NG (0 = OK).", 12, Muted, wrap: true),
                    });
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "trig", Title = "Trigger toàn cục", Icon = "trigger", W = 980, H = 460, Body = Scroll(body),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }
    }
}
