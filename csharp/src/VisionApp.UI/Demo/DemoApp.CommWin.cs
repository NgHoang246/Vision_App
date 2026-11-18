using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VisionApp.Devices;
using VisionApp.UI.Services;
using static VisionApp.UI.Demo.DemoUi;
using EventTrigger = VisionApp.Devices.EventTrigger;

namespace VisionApp.UI.Demo
{
    // Cửa sổ Quản lý giao tiếp (Thiết bị / Nhận / Gửi / Heartbeat / Phản hồi) và Trigger toàn cục (sự kiện / chuỗi) theo VisionMaster.
    public sealed partial class DemoApp
    {
        private static List<string> Csv(string s) => (s ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        private void CommWin()
        {
            var d = EditCopy();
            var tab = "dev"; var dtab = "rx";
            int? plcAddr = null; string plcVal = null;   // ô đọc / ghi thử PLC giữ giá trị giữa các lần vẽ lại
            var sel = "PLC"; // thiết bị đang chọn: "PLC" hoặc tên thiết bị chuỗi
            var main = new ContentControl();
            var side = new StackPanel { Background = Hex("#212123") };
            var tabs = new[] { ("dev", "Thiết bị", "plc"), ("recv", "Nhận", "recv"), ("send", "Gửi", "send"), ("heart", "Heartbeat", "heart"), ("resp", "Phản hồi", "reply") };
            var testText = Txt("", 12, Muted, wrap: true);
            var cm = d.Comm ?? (d.Comm = new CommSettings());
            List<string> DevNames(bool any) => (any ? new[] { "" } : new string[0]).Concat(cm.Devices.Select(x => x.Name)).ToList();
            string AnyLabel(string v) => string.IsNullOrEmpty(v) ? "(mọi thiết bị)" : v;
            UIElement DevCombo(string cur, Action<string> set, bool any, double w = 140) =>
                Combo(DevNames(any).Select(AnyLabel), AnyLabel(cur), v => set(v == "(mọi thiết bị)" ? "" : v), w);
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
            UIElement Note(string note) => new Border { Padding = new Thickness(14, 10, 14, 10), Child = Txt(note, 11.5, Muted, wrap: true) };
            UIElement AddBtn(string label, Action a) { var b = Btn(label, a, small: true, icon: "plus"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(14, 8, 0, 0); return b; }

            UIElement DeviceList()
            {
                var list = new StackPanel();
                var add = IconBtn("plus", "Thêm thiết bị", null);
                add.Click += (_, __) => ShowMenu(CommKinds.All.Select(k => new MI
                {
                    T = k, Fn = () =>
                    {
                        var i = 1; string name; do name = $"{k} {i++}"; while (cm.Device(name) != null);
                        var nd = new CommDevice { Name = name, Kind = k, Terminator = k == CommKinds.Udp ? "" : "\\r\\n" };
                        if (k == CommKinds.Serial) nd.SerialPort = System.IO.Ports.SerialPort.GetPortNames().FirstOrDefault() ?? "COM1";
                        cm.Devices.Add(nd); sel = name; Render();
                    },
                }), add, PlacementMode.Bottom);
                var lh = new DockPanel { Margin = new Thickness(14, 10, 10, 6) }; DockPanel.SetDock(add, Dock.Right); lh.Children.Add(add); lh.Children.Add(Txt("Danh sách thiết bị", 12.5, Brushes.White, true));
                list.Children.Add(lh);
                Border Item(string key, string title, string sub, bool on, Action<bool> setOn, Brush dot)
                {
                    var row = new DockPanel { Margin = new Thickness(10, 7, 10, 7) };
                    var swt = Switch(on, setOn); DockPanel.SetDock(swt, Dock.Right); row.Children.Add(swt);
                    row.Children.Add(HStack(Dot(dot), new Border { Width = 6 }, VStack(Txt(title), Txt(sub, 11, Muted))));
                    var b = new Border { Background = sel == key ? AccentSoft : Brushes.Transparent, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = row, Cursor = System.Windows.Input.Cursors.Hand };
                    b.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject o && IsInside(o, swt)) return; sel = key; Render(); };
                    return b;
                }
                var gray = Hex("#777777");
                var plc = AppServices.Plc;
                list.Children.Add(Item("PLC", "PLC", "Modbus TCP · trigger sản xuất", d.Plc.Enabled, v => d.Plc.Enabled = v, plc != null && plc.IsRunning ? (plc.IsConnected ? Ok : Ng) : gray));
                foreach (var x in cm.Devices)
                {
                    var dev = x; var ch = CommMgr.Channel(dev.Name);
                    var it = Item(dev.Name, dev.Name, $"{dev.Kind} · {dev.Endpoint}", dev.Enabled, v => dev.Enabled = v, ch == null ? gray : ch.IsOpen ? Ok : Ng);
                    it.ToolTip = ch?.Status ?? "Chưa mở (bấm Lưu để mở)";
                    it.MouseRightButtonUp += (_, e) =>
                    {
                        e.Handled = true;
                        ShowMenu(new[]
                        {
                            new MI { T = "Đổi tên", Icon = "edit", Fn = () => Prompt("Đổi tên thiết bị", "Tên", dev.Name, v => { if (cm.Device(v) != null && cm.Device(v) != dev) { Toast("Trùng tên"); return; } if (sel == dev.Name) sel = v; dev.Name = v; Render(); }) },
                            new MI { T = "Xóa", Icon = "trash", Fn = () => { cm.Devices.Remove(dev); sel = "PLC"; Render(); } },
                        });
                    };
                    list.Children.Add(it);
                }
                list.Children.Add(Note("Chuột phải thiết bị để đổi tên / xóa. Thay đổi có hiệu lực sau khi bấm Lưu."));
                return Scroll(list);
            }

            UIElement PlcParams()
            {
                var p = d.Plc;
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
                return ps;
            }

            UIElement DevParams(CommDevice x)
            {
                var ps = new StackPanel();
                ps.Children.Add(Section($"Thiết lập tham số · {x.Kind}"));
                UIElement Ip(string v, Action<string> set) { var b = Input(v, s => set(s.Trim()), 160, mono: true); b.HorizontalAlignment = HorizontalAlignment.Left; return b; }
                if (x.Kind == CommKinds.TcpClient || x.Kind == CommKinds.Udp) { ps.Children.Add(Row("IP đích", Ip(x.Ip, v => x.Ip = v))); ps.Children.Add(Row("Cổng đích", IntBox(x.Port, v => x.Port = v))); }
                if (x.Kind == CommKinds.TcpServer || x.Kind == CommKinds.Udp) { ps.Children.Add(Row("IP cục bộ", Ip(x.LocalIp, v => x.LocalIp = v))); ps.Children.Add(Row("Cổng cục bộ", IntBox(x.LocalPort, v => x.LocalPort = v))); }
                if (x.Kind == CommKinds.Serial)
                {
                    var ports = System.IO.Ports.SerialPort.GetPortNames().Union(new[] { x.SerialPort }).OrderBy(s => s).ToList();
                    ps.Children.Add(Row("Cổng COM", Combo(ports, x.SerialPort, v => x.SerialPort = v, 140)));
                    ps.Children.Add(Row("Tốc độ baud", Combo(new[] { "4800", "9600", "19200", "38400", "57600", "115200" }, x.Baud.ToString(), v => x.Baud = int.Parse(v), 140)));
                    ps.Children.Add(Row("Bit dữ liệu", Combo(new[] { "6", "7", "8" }, x.DataBits.ToString(), v => x.DataBits = int.Parse(v), 140)));
                    ps.Children.Add(Row("Bit chẵn lẻ", Combo(new[] { "None", "Odd", "Even" }, x.Parity, v => x.Parity = v, 140)));
                    ps.Children.Add(Row("Bit dừng", Combo(new[] { "One", "Two" }, x.StopBits, v => x.StopBits = v, 140)));
                }
                ps.Children.Add(Row("Tải dữ liệu lên", Switch(x.Upload, v => x.Upload = v)));
                if (x.Kind != CommKinds.TcpServer && x.Kind != CommKinds.Udp) ps.Children.Add(Row("Tự kết nối lại", Switch(x.Reconnect, v => x.Reconnect = v)));
                ps.Children.Add(Row("Ký tự kết thúc", Input(x.Terminator, v => x.Terminator = v, 100, mono: true)));
                ps.Children.Add(Row("", Txt("Vd \\r\\n · trống = mỗi lần đọc là một gói", 11, Muted)));
                return ps;
            }

            void Render()
            {
                if (tab == "dev")
                {
                    var x = sel == "PLC" ? null : cm.Device(sel);
                    if (x == null) sel = "PLC";
                    var ps = x == null ? PlcParams() : DevParams(x);
                    DockPanel.SetDock(ps, Dock.Top);
                    var right = new DockPanel();
                    right.Children.Add(ps);
                    var dataTabs = Tabs(new[] { "Dữ liệu nhận", "Dữ liệu gửi" }, dtab == "rx" ? 0 : 1, i => { dtab = i == 0 ? "rx" : "tx"; Render(); }, 32);
                    var test = Btn("Kiểm tra kết nối", null, small: true);
                    if (x == null)
                        test.Click += async (_, __) =>
                        {
                            var cfg = d.Plc; testText.Text = $"Đang kết nối {cfg.Ip}:{cfg.Port}…"; testText.Foreground = Muted; string msg = null;
                            var ok = await Task.Run(() => PlcService.Test(cfg, out msg));
                            testText.Text = (ok ? "✔ " : "✘ ") + msg; testText.Foreground = ok ? Ok : Ng;
                            CommLog(ok ? "RX" : "ERR", $"{cfg.Ip}:{cfg.Port}", msg);
                        };
                    else
                        test.Click += (_, __) => { var ch = CommMgr.Channel(x.Name); testText.Text = ch == null ? "Chưa mở – bấm Lưu để mở thiết bị" : ch.Status; testText.Foreground = ch?.IsOpen == true ? Ok : Ng; };
                    var dh = new DockPanel { Background = Panel2 }; DockPanel.SetDock(test, Dock.Right); test.Margin = new Thickness(0, 0, 6, 0); dh.Children.Add(test); dh.Children.Add(dataTabs);
                    var ep = x == null ? null : x.Name;
                    var lines = Comm.Where(c => (ep == null ? !cm.Devices.Any(z => z.Name == c.Ep) : c.Ep == ep) && (dtab == "rx" ? c.Dir != "TX" : c.Dir == "TX")).Take(120).ToList();
                    var dataBox = new StackPanel { Margin = new Thickness(8, 6, 8, 6) };
                    if (lines.Count == 0) dataBox.Children.Add(Txt(x == null ? "Chưa có dữ liệu – dùng ô D… = … bên dưới để ghi / đọc thử một thanh ghi ngay, hoặc bật Chạy liên tục để lắng nghe trigger PLC." : "Chưa có dữ liệu.", 11.5, Muted));
                    foreach (var c in lines) dataBox.Children.Add(HStack(Txt($"[{c.T}] {c.Ep} ", 11.5, Muted, mono: true), Txt(c.Msg, 11.5, c.Dir == "ERR" ? Ng : null, mono: true)));
                    var df = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                    var clr = Btn("Xóa", () => { Comm.Clear(); Render(); }, small: true); DockPanel.SetDock(clr, Dock.Right); df.Children.Add(clr);
                    var refresh = Btn("Làm mới", Render, small: true); refresh.Margin = new Thickness(0, 0, 6, 0); DockPanel.SetDock(refresh, Dock.Right); df.Children.Add(refresh);
                    if (x != null)
                    {
                        // Gửi thử một chuỗi (VisionMaster: Send Data trong thiết bị)
                        var box = Input("", null, 200, mono: true);
                        var send = Btn("Gửi", () => { var e = CommMgr.Send(x.Name, CommText.Unescape(box.Text)); testText.Text = e == null ? "✔ Đã gửi" : "✘ " + e; testText.Foreground = e == null ? Ok : Ng; Render(); }, small: true);
                        send.Margin = new Thickness(6, 0, 6, 0);
                        var sendRow = HStack(box, send); DockPanel.SetDock(sendRow, Dock.Left); df.Children.Add(sendRow);
                    }
                    else
                    {
                        // Đọc / ghi thử một thanh ghi PLC, không cần Chạy liên tục
                        var addr = Input((plcAddr ?? d.Plc.StatusRegister).ToString(), null, 60, mono: true);
                        var val = Input(plcVal ?? "1", null, 70, mono: true);
                        async void Probe(bool write)
                        {
                            if (!int.TryParse(addr.Text.Trim().TrimStart('D', 'd'), out var a) || a < 0 || a > 65535) { testText.Text = "✘ Địa chỉ thanh ghi phải là số 0–65535"; testText.Foreground = Ng; return; }
                            int? v = null;
                            if (write)
                            {
                                if (!int.TryParse(val.Text.Trim(), out var vv) || vv < -32768 || vv > 65535) { testText.Text = "✘ Giá trị phải là số nguyên 16 bit (0–65535)"; testText.Foreground = Ng; return; }
                                v = vv;
                            }
                            plcAddr = a; plcVal = val.Text.Trim();
                            var cfg = d.Plc; string msg = null;
                            testText.Text = $"Đang {(write ? "ghi" : "đọc")} D{a}…"; testText.Foreground = Muted;
                            var ok = await Task.Run(() => PlcService.Probe(cfg, a, v, out msg));
                            CommLog(ok ? (write ? "TX" : "RX") : "ERR", $"{cfg.Ip}:{cfg.Port}", msg);
                            Render();
                            testText.Text = (ok ? "✔ " : "✘ ") + msg; testText.Foreground = ok ? Ok : Ng;
                        }
                        var wr = Btn("Ghi", () => Probe(true), small: true); wr.Margin = new Thickness(6, 0, 0, 0);
                        var rd = Btn("Đọc", () => Probe(false), small: true); rd.Margin = new Thickness(6, 0, 6, 0);
                        var row = HStack(Txt("D", 12, Muted), addr, Txt(" = ", 12, Muted), val, wr, rd);
                        row.ToolTip = "Ghi / đọc thử một thanh ghi giữ ngay (FC06 / FC03), không cần chạy liên tục";
                        DockPanel.SetDock(row, Dock.Left); df.Children.Add(row);
                    }
                    (testText.Parent as Panel)?.Children.Remove(testText); // dòng trạng thái dùng chung: gỡ khỏi bảng cũ trước khi gắn vào bảng mới
                    df.Children.Add(testText);
                    var data = new DockPanel { Margin = new Thickness(14, 12, 14, 12) };
                    DockPanel.SetDock(dh, Dock.Top); data.Children.Add(dh);
                    DockPanel.SetDock(df, Dock.Bottom); data.Children.Add(df);
                    data.Children.Add(new Border { Background = Hex("#18181A"), BorderBrush = Line, BorderThickness = new Thickness(1), Child = Scroll(dataBox) });
                    right.Children.Add(data);
                    var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(250) }); g.ColumnDefinitions.Add(new ColumnDefinition());
                    g.Children.Add(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = DeviceList() });
                    Grid.SetColumn(right, 1); g.Children.Add(right);
                    main.Content = g;
                }
                else if (tab == "recv")
                {
                    var p = d.Plc;
                    var t = new Table(new[] { "STT", "Tên sự kiện", "Kiểu xử lý", "Thiết bị", "Thanh ghi", "Đầu ra" }, new[] { "50", "*", "*", "80", "110", "*" });
                    t.AddRow(new object[] { "0", "Nhận trigger chung", "Đọc thanh ghi", "PLC", RegBox(p.TriggerRegister, v => p.TriggerRegister = v), $"Mã camera 1–4 · {p.RunAllCode} = tất cả" });
                    var i = 1;
                    foreach (var ch in p.Channels.Where(c => c.TriggerRegister >= 0))
                        t.AddRow(new object[] { (i++).ToString(), "Nhận trigger " + ch.CameraId, "Đọc thanh ghi", "PLC", RegBox(ch.TriggerRegister, v => ch.TriggerRegister = v), "Khác 0 = chụp" });
                    var c7 = new[] { false, false, false, false, false, false, true };
                    var te = new Table(new[] { "Tên sự kiện", "Thiết bị", "Dấu phân cách", "Độ dài (0 = bỏ qua)", "Tên các trường → biến toàn cục", "Trigger", "Xóa" }, new[] { "*", "140", "100", "120", "2*", "70", "60" }, c7);
                    foreach (var e0 in cm.Receive)
                    {
                        var e = e0; var nTrig = cm.EventTriggers.Count(x => x.Event == e.Name);
                        te.AddRow(new object[]
                        {
                            Input(e.Name, v => e.Name = v.Trim()), DevCombo(e.Device, v => e.Device = v, true), Input(e.Delimiter, v => e.Delimiter = v, 80, mono: true),
                            IntBox(e.Length, v => e.Length = Math.Max(0, v), 70), Input(string.Join(", ", e.Fields), v => e.Fields = Csv(v)), nTrig.ToString(),
                            IconBtn("close", "Xóa sự kiện", () => { cm.Receive.Remove(e); Render(); }),
                        }, center: c7);
                    }
                    main.Content = Scroll(VStack(Section("PLC · thanh ghi"), t.Grid, Note($"PLC ghi mã vào D{p.TriggerRegister}; mã của từng camera và trigger riêng đặt ở Trigger toàn cục. -1 = không dùng."),
                        Section("Sự kiện nhận · văn bản (tách theo dấu phân cách)"), te.Grid,
                        AddBtn("Thêm sự kiện nhận", () => { var k = 1; while (cm.Receive.Any(x => x.Name == "Nhận " + k)) k++; cm.Receive.Add(new ReceiveEvent { Name = "Nhận " + k }); Render(); }),
                        Note("Gói nhận được tách theo dấu phân cách; bật độ dài thì gói sai độ dài bị bỏ. Trường có tên trùng biến toàn cục sẽ cập nhật biến đó. Gắn lệnh ở Trigger toàn cục › Sự kiện trigger (đích $1, $2… = trường). Chuỗi \"SetGlobalValue: a=1; b=2\" luôn đặt biến toàn cục.")));
                }
                else if (tab == "send")
                {
                    var p = d.Plc;
                    var t = new Table(new[] { "STT", "Tên sự kiện", "Kiểu", "Thiết bị", "Thanh ghi", "Nội dung" }, new[] { "50", "*", "100", "80", "110", "*" });
                    var i = 0;
                    void R(string name, int reg, Action<int> set, string content) => t.AddRow(new object[] { (i++).ToString(), name, "Ghi thanh ghi", "PLC", RegBox(reg, set), content });
                    R("Trạng thái", p.StatusRegister, v => p.StatusRegister = v, "1 bận · 2 xong · 3 lỗi");
                    R("Kết quả chu kỳ", p.CycleResultRegister, v => p.CycleResultRegister = v, "Khi chạy tất cả: 1 OK · 2 NG");
                    R("Kết quả lần chạy", p.LastResultRegister, v => p.LastResultRegister = v, "1 OK · 2 NG · 3 lỗi");
                    foreach (var ch in p.Channels)
                    {
                        var c = ch;
                        R("Kết quả " + c.CameraId, c.ResultRegister, v => c.ResultRegister = v, "1 OK · 2 NG · 3 lỗi (gộp các luồng)");
                        R("Mã lỗi " + c.CameraId, c.DefectRegister, v => c.DefectRegister = v, "Thứ tự “Loại lỗi” của module Kết quả NG");
                    }
                    var c6 = new[] { false, false, false, false, false, true };
                    var ts = new Table(new[] { "Tên sự kiện", "Thiết bị", "Dấu phân cách", "Nội dung (biến toàn cục, \"hằng\")", "Kết thúc", "Xóa" }, new[] { "*", "140", "100", "2*", "90", "60" }, c6);
                    foreach (var e0 in cm.Send)
                    {
                        var e = e0;
                        ts.AddRow(new object[]
                        {
                            Input(e.Name, v => e.Name = v.Trim()), DevCombo(e.Device, v => e.Device = v, false), Input(e.Delimiter, v => e.Delimiter = v, 80, mono: true),
                            Input(string.Join(", ", e.Items), v => e.Items = Csv(v)), Input(e.Suffix, v => e.Suffix = v, 70, mono: true),
                            IconBtn("close", "Xóa sự kiện", () => { cm.Send.Remove(e); Render(); }),
                        }, center: c6);
                    }
                    main.Content = Scroll(VStack(Section("PLC · thanh ghi"), t.Grid, Note("Giá trị đo ghi lên PLC bằng module “Gửi PLC” trong luồng (chỉ ghi khi chạy sản xuất). -1 = không ghi."),
                        Section("Sự kiện gửi · văn bản (ghép bằng dấu phân cách)"), ts.Grid,
                        AddBtn("Thêm sự kiện gửi", () => { var k = 1; while (cm.Send.Any(x => x.Name == "Gửi " + k)) k++; cm.Send.Add(new SendEvent { Name = "Gửi " + k, Device = cm.Devices.FirstOrDefault()?.Name ?? "", Items = new List<string> { "KetQua" } }); Render(); }),
                        Note("Ghép giá trị biến toàn cục (hoặc hằng trong nháy kép) rồi gửi. Gửi bằng lệnh “Gửi sự kiện” của Trigger toàn cục; module Gửi dữ liệu gửi thẳng tới thiết bị bằng “Gửi tới: Thiết bị giao tiếp”.")));
                }
                else if (tab == "heart")
                {
                    var p = d.Plc;
                    var t = new Table(new[] { "Thiết bị", "Kiểu", "Nội dung gửi", "Chu kỳ (ms)", "Bật", "Xóa" }, new[] { "*", "*", "*", "*", "70", "60" }, new[] { false, false, false, false, true, true });
                    var on = p.HeartbeatRegister >= 0;
                    var reg = RegBox(on ? p.HeartbeatRegister : 105, v => { if (p.HeartbeatRegister >= 0) p.HeartbeatRegister = v; });
                    t.AddRow(new object[] { "PLC", "Thanh ghi tăng dần", reg, "1000", Switch(on, v => { p.HeartbeatRegister = v ? 105 : -1; Render(); }), "" }, center: new[] { false, false, false, false, true, true });
                    foreach (var h0 in cm.Heartbeats)
                    {
                        var h = h0;
                        t.AddRow(new object[]
                        {
                            DevCombo(h.Device, v => h.Device = v, false), Combo(new[] { "Một giá trị", "Hai giá trị luân phiên" }, h.Alternate ? "Hai giá trị luân phiên" : "Một giá trị", v => { h.Alternate = v != "Một giá trị"; Render(); }),
                            h.Alternate ? HStack(Input(h.A, v => h.A = v, 60), Txt(" / "), Input(h.B, v => h.B = v, 60)) : (UIElement)Input(h.A, v => h.A = v, 100),
                            IntBox(h.IntervalMs, v => h.IntervalMs = Math.Max(10, v), 80), Switch(h.On, v => h.On = v), IconBtn("close", "Xóa", () => { cm.Heartbeats.Remove(h); Render(); }),
                        }, center: new[] { false, false, false, false, true, true });
                    }
                    main.Content = Scroll(VStack(Section("Heartbeat"), t.Grid,
                        AddBtn("Thêm heartbeat", () => { cm.Heartbeats.Add(new Heartbeat { Device = cm.Devices.FirstOrDefault()?.Name ?? "", On = true }); Render(); }),
                        Note("PLC: PC tăng giá trị thanh ghi mỗi giây. Thiết bị chuỗi: gửi nội dung theo chu kỳ (hai giá trị thì luân phiên) để thiết bị biết PC còn sống.")));
                }
                else
                {
                    var p = d.Plc; var r = cm.Response;
                    var s = VStack(Section("PLC (Modbus TCP)"),
                        Row("Mã chạy tất cả", IntBox(p.RunAllCode, v => p.RunAllCode = v)),
                        Row("PC xóa trigger", Switch(p.PcClearTrigger, v => p.PcClearTrigger = v)),
                        Row("", Txt($"PLC ghi mã → PC ghi D{p.StatusRegister} = 1 → chụp, chạy các luồng của camera → ghi kết quả → D{p.StatusRegister} = 2 → PC xóa D{p.TriggerRegister} về 0 (nếu bật).", 11.5, Muted, wrap: true)),
                        Section("Thiết bị chuỗi"),
                        Row("Thiết bị phản hồi", DevCombo(r.Device, v => r.Device = v, false, 180)),
                        Row("Nạp giải pháp", HStack(Switch(r.LoadOn, v => r.LoadOn = v), new Border { Width = 10 }, Txt("gửi ", 12, Muted), Input(r.LoadText, v => r.LoadText = v, 120))),
                        Row("Luồng bận / rảnh", HStack(Switch(r.FlowOn, v => r.FlowOn = v), new Border { Width = 10 }, Txt("bận ", 12, Muted), Input(r.Busy, v => r.Busy = v, 80), Txt("  rảnh ", 12, Muted), Input(r.Idle, v => r.Idle = v, 80))),
                        Row("Camera kết nối / mất", HStack(Switch(r.CameraOn, v => r.CameraOn = v), new Border { Width = 10 }, Txt("có ", 12, Muted), Input(r.CameraOk, v => r.CameraOk = v, 80), Txt("  mất ", 12, Muted), Input(r.CameraLost, v => r.CameraLost = v, 80))),
                        Row("Dấu tách", Input(r.Sep, v => r.Sep = v, 50, mono: true)),
                        Row("", Txt("Nội dung gửi: {chuỗi}{dấu tách}{mã luồng / số camera}, vd BUSY,L1 · CAMOFF,2", 11.5, Muted, wrap: true)),
                        Row("Cho phép SetGlobalValue", Switch(cm.AllowSetGlobal, v => cm.AllowSetGlobal = v)));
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
                Id = "comm", Title = "Quản lý giao tiếp", Icon = "network", W = 1160, H = 660, Body = body,
                FootLeft = Txt((AppServices.Plc?.StatusText ?? "PLC chưa bật") + $" · {CommMgr.Channels.Count(c => c.IsOpen)}/{CommMgr.Channels.Count} thiết bị chuỗi sẵn sàng", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); cm = d.Comm; Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }

        // ---------------- Trigger toàn cục (bố cục VisionMaster: Index / Sự kiện / Kiểu / Cấu hình / Bật) ----------------

        private void TrigWin()
        {
            var d = EditCopy();
            var cm = d.Comm ?? (d.Comm = new CommSettings());
            var body = new ContentControl(); var tabIdx = 0;
            UIElement TargetBox(string cmd, string cur, Action<string> set)
            {
                // Gợi ý đích theo lệnh: luồng / "luồng/module" / giải pháp / sự kiện gửi
                List<string> opts;
                switch (cmd)
                {
                    case TriggerCommands.RunFlow: opts = Sol.Flows.Select(f => f.Name).ToList(); break;
                    case TriggerCommands.RunModule: opts = Sol.Flows.SelectMany(f => f.Nodes.Select(n => f.Name + "/" + n.Name)).ToList(); break;
                    case TriggerCommands.SwitchSolution: opts = Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root).ToList(); break;
                    case TriggerCommands.SendEvent: opts = cm.Send.Select(e => e.Name).ToList(); break;
                    default: return Txt("—", 12, Muted);
                }
                // Ô chữ (gõ tự do, $0 / $1…) + nút ▾ chọn gợi ý
                var box = Input(cur ?? "", set, 160);
                box.ToolTip = "Gõ hoặc bấm ▾ để chọn; $0 = cả chuỗi nhận, $1… = trường của sự kiện";
                UIElement pick = null;
                pick = IconBtn("chevD", "Chọn", () => ShowMenu(opts.Count == 0 ? new[] { new MI { Hd = "(không có gợi ý)" } } : opts.Select(o => new MI { T = o, Fn = () => box.Text = o }).ToArray(), pick, PlacementMode.Bottom));
                return HStack(box, pick);
            }
            void Render()
            {
                var p = d.Plc;
                var tabs = new Border
                {
                    Height = 32, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1),
                    Child = Tabs(new[] { "Sự kiện trigger", "Trigger chuỗi" }, tabIdx, k => { tabIdx = k; Render(); }, 32),
                };
                var devs = new[] { "(mọi thiết bị)" }.Concat(cm.Devices.Select(x => x.Name)).ToList();
                if (tabIdx == 0)
                {
                    var c5 = new[] { false, false, false, false, true };
                    var t = new Table(new[] { "STT", "Sự kiện trigger", "Kiểu", "Cấu hình trigger", "Bật" }, new[] { "50", "*", "150", "*", "84" }, c5);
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
                    var addPlc = Btn("Thêm trigger riêng PLC", null, icon: "plus");
                    addPlc.Click += (_, __) => ShowMenu(p.Channels.Where(x => x.TriggerRegister < 0).Select(x => new MI
                    {
                        T = x.CameraId, Fn = () => { var n = p.Channels.IndexOf(x); x.TriggerRegister = 120 + n * 2; x.StatusRegister = 121 + n * 2; Render(); },
                    }), addPlc, PlacementMode.Bottom);

                    var c5b = new[] { false, false, false, true, true };
                    var te = new Table(new[] { "Sự kiện nhận", "Lệnh", "Đích", "Bật", "Xóa" }, new[] { "*", "170", "*", "70", "60" }, c5b);
                    foreach (var e0 in cm.EventTriggers)
                    {
                        var e = e0;
                        te.AddRow(new object[]
                        {
                            Combo(cm.Receive.Select(x => x.Name), e.Event, v => e.Event = v), Combo(TriggerCommands.All, e.Command, v => { e.Command = v; Render(); }),
                            TargetBox(e.Command, e.Target, v => e.Target = v), Switch(e.On, v => e.On = v), IconBtn("close", "Xóa", () => { cm.EventTriggers.Remove(e); Render(); }),
                        }, center: c5b);
                    }
                    var addEv = Btn("Thêm trigger sự kiện", () =>
                    {
                        if (cm.Receive.Count == 0) { Toast("Chưa có sự kiện nhận – thêm ở Quản lý giao tiếp › Nhận"); return; }
                        cm.EventTriggers.Add(new EventTrigger { Event = cm.Receive[0].Name, Target = Sol.F.Name }); Render();
                    }, icon: "plus");
                    body.Content = VStack(tabs, Section("PLC"), t.Grid, new Border { Padding = new Thickness(14, 8, 14, 4), HorizontalAlignment = HorizontalAlignment.Left, Child = addPlc },
                        Section("Sự kiện nhận (thiết bị chuỗi)"), te.Grid, new Border { Padding = new Thickness(14, 8, 14, 10), HorizontalAlignment = HorizontalAlignment.Left, Child = addEv });
                }
                else
                {
                    var c7 = new[] { false, false, false, false, false, true, true };
                    var t = new Table(new[] { "Chuỗi trigger", "Kiểu khớp", "Thiết bị", "Lệnh", "Đích", "Bật", "Xóa" }, new[] { "*", "150", "140", "160", "*", "60", "50" }, c7);
                    foreach (var s0 in cm.StringTriggers)
                    {
                        var s = s0;
                        t.AddRow(new object[]
                        {
                            Input(s.Text, v => s.Text = v, mono: true), Combo(MatchModes.All, s.Match, v => s.Match = v),
                            Combo(devs, string.IsNullOrEmpty(s.Device) ? devs[0] : s.Device, v => s.Device = v == devs[0] ? "" : v),
                            Combo(TriggerCommands.All, s.Command, v => { s.Command = v; Render(); }), TargetBox(s.Command, s.Target, v => s.Target = v),
                            Switch(s.On, v => s.On = v), IconBtn("close", "Xóa", () => { cm.StringTriggers.Remove(s); Render(); }),
                        }, center: c7);
                    }
                    var add = Btn("Thêm trigger chuỗi", () => { cm.StringTriggers.Add(new StringTrigger { Text = "T" + (cm.StringTriggers.Count + 1), Target = Sol.F.Name }); Render(); }, icon: "plus");
                    body.Content = VStack(tabs, t.Grid, new Border { Padding = new Thickness(14, 10, 14, 6), HorizontalAlignment = HorizontalAlignment.Left, Child = add },
                        new Border
                        {
                            Padding = new Thickness(14, 4, 14, 10),
                            Child = Txt("Khớp hoàn toàn: chuỗi nhận (bỏ khoảng trắng đầu / cuối) đúng bằng chuỗi trigger · Khớp một phần: chứa chuỗi trigger · Bất kỳ: mọi chuỗi. " +
                                        "Thiết bị chuỗi cấu hình ở Quản lý giao tiếp; thử bằng Hercules / Packet Sender gửi chuỗi tới cổng của thiết bị.", 11.5, Muted, wrap: true),
                        });
                }
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "trig", Title = "Trigger toàn cục", Icon = "trigger", W = 1060, H = 560, Body = Scroll(body),
                FootLeft = Txt("Trigger CAMn chạy mọi luồng đã kích hoạt có Nguồn ảnh = CAMn · trigger chuỗi / sự kiện chạy luồng, module, chuyển giải pháp", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); cm = d.Comm; Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }
    }
}
