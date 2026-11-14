using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    public sealed class WinOpts
    {
        public string Id, Title, Icon, Sub;
        public double W = 640, H = 420;
        public UIElement Body;
        public UIElement[] Foot;
        public UIElement FootLeft;
        public bool Modal = true;
        public Action OnClose;
        public Brush IconBrush;
    }

    public sealed class Win
    {
        public string Id;
        public bool Modal;
        public Border Box, Back;
        public Action Close;
    }

    // Cửa sổ con (lớp phủ trong cửa sổ chính như demo) và các cửa sổ hệ thống.
    public sealed partial class DemoApp
    {
        private readonly List<Win> _wins = new List<Win>();
        private bool HasModal => _wins.Any(w => w.Modal);

        public Win OpenWin(WinOpts o)
        {
            if (o.Id != null) _wins.FirstOrDefault(w => w.Id == o.Id)?.Close();
            var layer = W.WinLayer;
            var win = new Win { Id = o.Id, Modal = o.Modal };
            if (o.Modal) { win.Back = new Border { Background = new SolidColorBrush(Color.FromArgb(115, 0, 0, 0)) }; layer.Children.Add(win.Back); }
            double lw = layer.ActualWidth > 0 ? layer.ActualWidth : W.ActualWidth, lh = layer.ActualHeight > 0 ? layer.ActualHeight : W.ActualHeight;
            double w = Math.Min(o.W, lw - 20), h = Math.Min(o.H, lh - 20);
            var close = IconBtn("close", "Đóng (Esc)", () => win.Close());
            var head = new DockPanel { Height = 32, Background = Hex("#202022"), Cursor = Cursors.SizeAll };
            DockPanel.SetDock(close, Dock.Right); head.Children.Add(close);
            var title = HStack();
            if (o.Icon != null) { title.Children.Add(Icon(o.Icon, 16, o.IconBrush ?? Fg)); title.Children.Add(new Border { Width = 8 }); }
            title.Children.Add(Txt(o.Title, 13, null, true));
            if (o.Sub != null) title.Children.Add(Txt("  " + o.Sub, 12, Muted));
            title.Margin = new Thickness(12, 0, 0, 0); head.Children.Add(title);
            var dock = new DockPanel();
            var top = new Border { Height = 2, Background = Accent }; DockPanel.SetDock(top, Dock.Top); dock.Children.Add(top);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            var headLine = new Border { Height = 1, Background = Line }; DockPanel.SetDock(headLine, Dock.Top); dock.Children.Add(headLine);
            if (o.Foot != null || o.FootLeft != null)
            {
                var fd = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
                if (o.Foot != null)
                {
                    var fs = HStack(); foreach (var b in o.Foot) { if (b is FrameworkElement fe) fe.Margin = new Thickness(8, 0, 0, 0); fs.Children.Add(b); }
                    DockPanel.SetDock(fs, Dock.Right); fd.Children.Add(fs);
                }
                fd.Children.Add(o.FootLeft ?? new Border());
                var fb = new Border { Height = 44, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = fd };
                DockPanel.SetDock(fb, Dock.Bottom); dock.Children.Add(fb);
            }
            dock.Children.Add(o.Body);
            var box = new Border
            {
                Width = w, Height = h, Background = PanelBg, BorderBrush = Line2, BorderThickness = new Thickness(1), Child = dock,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness((lw - w) / 2, (lh - h) / 2, 0, 0),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 40, ShadowDepth = 14, Opacity = .6, Color = Colors.Black },
            };
            win.Box = box;
            layer.Children.Add(box);
            var closed = false;
            win.Close = () =>
            {
                if (closed) return; closed = true;
                o.OnClose?.Invoke(); layer.Children.Remove(box); if (win.Back != null) layer.Children.Remove(win.Back); _wins.Remove(win);
            };
            Point ds = default; Thickness m0 = default; var dragging = false;
            head.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, close)) return; dragging = true; ds = e.GetPosition(layer); m0 = box.Margin; head.CaptureMouse(); e.Handled = true; };
            head.MouseMove += (_, e) => { if (!dragging) return; var q = e.GetPosition(layer); box.Margin = new Thickness(m0.Left + q.X - ds.X, Math.Max(0, m0.Top + q.Y - ds.Y), 0, 0); };
            head.MouseLeftButtonUp += (_, __) => { dragging = false; head.ReleaseMouseCapture(); };
            box.PreviewMouseDown += (_, __) => { if (!win.Modal) { layer.Children.Remove(box); layer.Children.Add(box); _wins.Remove(win); _wins.Add(win); } };
            _wins.Add(win);
            return win;
        }

        private bool CloseTopWin()
        {
            if (_wins.Count > 0) { _wins[_wins.Count - 1].Close(); return true; }
            if (_pnl != null) { ClosePanel(false); return true; }
            return false;
        }

        private void CloseAllWins() { foreach (var w in _wins.ToList()) w.Close(); }

        public void Prompt(string title, string label, string value, Action<string> ok)
        {
            var input = Input(value); input.Margin = new Thickness(14, 6, 14, 0);
            Win w = null;
            void Done() { var v = input.Text.Trim(); if (v.Length == 0) { Toast("Không được để trống"); return; } w.Close(); ok(v); }
            input.KeyDown += (_, e) => { if (e.Key == Key.Enter) Done(); };
            w = OpenWin(new WinOpts { Title = title, W = 420, H = 170, Body = VStack(Row(label, new Border(), 400, 14), input), Foot = new UIElement[] { Btn("Hủy", () => w.Close()), Btn("Đồng ý", Done, primary: true) } });
            input.Loaded += (_, __) => { input.Focus(); input.SelectAll(); };
        }

        public void Confirm(string text, Action yes)
        {
            Win w = null;
            var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16) };
            w = OpenWin(new WinOpts { Title = "Xác nhận", W = 420, H = 160, Body = t, Foot = new UIElement[] { Btn("Hủy", () => w.Close()), Btn("Đồng ý", () => { w.Close(); yes(); }, primary: true) } });
        }

        // ---------------- Biến toàn cục ----------------

        private void GvarWin()
        {
            var body = new DockPanel();
            var holder = new ContentControl();
            var q = Input("", null, 200); q.Margin = new Thickness(10, 0, 0, 0); q.ToolTip = "Tìm tên biến…";
            void Render()
            {
                var t = new Table(new[] { "STT", "Tên", "Ghi chú", "Kiểu", "Giá trị hiện tại", "Nguồn vào", "Xóa" }, new[] { "50", "*", "*", "90", "*", "*", "84" }, new[] { false, false, false, false, false, false, true });
                for (var i = 0; i < Sol.Gvars.Count; i++)
                {
                    var g = Sol.Gvars[i];
                    if (q.Text.Length > 0 && g.Name.IndexOf(q.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var src = Sol.Flows.SelectMany(f => f.Nodes.SelectMany(n => n.Bind.Where(b => b.Value == g.Name).Select(b => $"{n.Name}.{b.Key}"))).ToList();
                    t.AddRow(new object[]
                    {
                        (i + 1).ToString(), Input(g.Name, v => g.Name = v), Input(g.Remark, v => g.Remark = v), Combo(new[] { "int", "float", "string" }, g.Type, v => g.Type = v),
                        Input(g.Val, v => g.Val = v), Txt(src.Count > 0 ? string.Join(", ", src) : g.Remark == "Hệ thống tự đếm" ? "Hệ thống" : "------", 12, Muted),
                        IconBtn("close", "Xóa", () => { Sol.Gvars.Remove(g); Render(); }),
                    }, center: new[] { false, false, false, false, false, false, true });
                }
                holder.Content = Scroll(t.Grid);
            }
            q.TextChanged += (_, __) => Render();
            var top = HStack(Btn("Thêm", () => { Sol.Gvars.Add(new DGvar { Name = "var" + Sol.Gvars.Count, Type = "int", Val = "0", Remark = "" }); Render(); }, icon: "plus"), new Border { Width = 8 },
                Btn("Nhập", () => Toast("Demo: nhập/xuất CSV")), new Border { Width = 8 }, Btn("Xuất", () => Toast("Demo: nhập/xuất CSV")), q);
            var topB = new Border { Padding = new Thickness(12, 10, 12, 10), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = top };
            DockPanel.SetDock(topB, Dock.Top); body.Children.Add(topB); body.Children.Add(holder);
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "gv", Title = "Biến toàn cục", Icon = "var", W = 1000, H = 560, Body = body,
                FootLeft = Txt("Liên kết kết quả module tại tab Ảnh ▸ Kết quả (cột Biến toàn cục)", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () =>
                {
                    w.Close(); RenderTree();
                    VisionApp.UI.Demo.Bridge.VmBridge.SyncEngine(Sol.Gvars, W.Vm.Globals);
                    if (Recipe != null) { try { this.Bridge.SaveGlobals(Recipe, Sol.Gvars); Toast("Đã lưu biến toàn cục của " + Recipe); } catch (Exception ex) { Toast("Không lưu được: " + ex.Message); } }
                    else Toast("Đã cập nhật biến toàn cục · lưu giải pháp để giữ lại");
                }, primary: true) },
            });
        }

        // ---------------- Quản lý giao tiếp ----------------

        // ---------------- Camera / Bộ điều khiển / Trigger ----------------

        private static Grid VTabs(StackPanel side, UIElement main)
        {
            var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) }); g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new Border { Background = Hex("#212123"), BorderBrush = R("LineBrush"), BorderThickness = new Thickness(0, 0, 1, 0), Padding = new Thickness(0, 6, 0, 0), Child = side });
            Grid.SetColumn(main, 1); g.Children.Add(main);
            return g;
        }

        private static Border VTab(UIElement content, bool on, Action click)
        {
            var b = new Border
            {
                Padding = new Thickness(14, 10, 14, 10), BorderThickness = new Thickness(2, 0, 0, 0), BorderBrush = on ? Accent : Brushes.Transparent,
                Background = on ? PanelBg : Brushes.Transparent, Cursor = Cursors.Hand, Child = content,
            };
            b.MouseLeftButtonUp += (_, e) => { if (e.OriginalSource is DependencyObject d && d is FrameworkElement fe && fe.TemplatedParent is CheckBox) return; click(); };
            return b;
        }

        private void LightWin()
        {
            var lights = new[] { (N: "Light-0", Port: "COM5", On: true, Ch: new[] { 128.0, 96, 0, 0 }), (N: "Light-1", Port: "COM6", On: false, Ch: new[] { 200.0, 0, 0, 0 }) };
            var sel = 0; var side = new StackPanel(); var main = new ContentControl();
            void Render()
            {
                side.Children.Clear();
                for (var i = 0; i < lights.Length; i++)
                {
                    var ii = i; var d = new DockPanel(); var s = Switch(lights[i].On); DockPanel.SetDock(s, Dock.Right); d.Children.Add(s); d.Children.Add(Txt(lights[i].N, 12, i == sel ? Brushes.White : Hex("#BBBBBB")));
                    side.Children.Add(VTab(d, i == sel, () => { sel = ii; Render(); }));
                }
                var l = lights[sel]; var n = new DNode();
                var p = VStack(Section("Tham số cơ bản"), Field(new DField("Cổng COM", "sel", l.Port, new[] { "COM5", "COM6", "COM7" }), n),
                    Field(new DField("Kiểu bộ điều khiển", "sel", "4 kênh PWM", new[] { "4 kênh PWM", "8 kênh PWM" }), n), Section("Độ sáng kênh"));
                for (var i = 0; i < l.Ch.Length; i++) p.Children.Add(Field(new DField($"Kênh {i + 1}", "range", l.Ch[i], new[] { 0.0, 255, 1 }), n));
                main.Content = Scroll(p);
            }
            Render();
            OpenWin(new WinOpts { Id = "light", Title = "Quản lý bộ điều khiển", Icon = "bulb", W = 760, H = 460, Body = VTabs(side, main) });
        }

        // ---------------- Script ----------------

        private const string ScriptDef = "using System;\nusing VisionApp.Script;\n\npublic class UserScript : ScriptBase\n{\n    // Gọi sau mỗi lần chạy luồng\n    public override bool Process()\n    {\n        double d = GetFloat(\"KhoangCach\");\n        string qr = GetString(\"MaQR\");\n\n        // Quy tắc tùy biến: sai lệch > 0.15 mm thì cảnh báo\n        if (Math.Abs(d - 15.0) > 0.15)\n            SetInt(\"CanhBao\", 1);\n\n        SetString(\"ChuoiGui\", $\"{qr};{d:F3}\");\n        return true;\n    }\n}";

        private void ScriptWin(DNode n)
        {
            var ta = new TextBox
            {
                Text = Sol.Script ?? ScriptDef, AcceptsReturn = true, AcceptsTab = true, FontFamily = Mono, FontSize = 12.5, Background = Hex("#1E1E1E"), BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(10, 8, 10, 8), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            var gut = new TextBlock { FontFamily = Mono, FontSize = 12.5, Foreground = Hex("#666666"), TextAlignment = TextAlignment.Right, Padding = new Thickness(0, 9, 8, 8), MinWidth = 40 };
            void G() => gut.Text = string.Join("\n", Enumerable.Range(1, ta.Text.Split('\n').Length));
            G(); ta.TextChanged += (_, __) => G();
            var gutB = new Border { Background = Hex("#1B1B1C"), Child = gut, ClipToBounds = true };
            ta.Loaded += (_, __) =>
            {
                if (VisualTreeHelper.GetChildrenCount(ta) > 0 && ta.Template.FindName("PART_ContentHost", ta) is ScrollViewer sv)
                    sv.ScrollChanged += (_, e) => gut.RenderTransform = new TranslateTransform(0, -e.VerticalOffset);
            };
            var body = new DockPanel(); DockPanel.SetDock(gutB, Dock.Left); body.Children.Add(gutB); body.Children.Add(ta);
            var msg = Txt("", 12, Muted);
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "scr", Title = n != null ? "Script · " + n.Name : "Script toàn cục", Icon = "code", W = 860, H = 600, Body = body, FootLeft = msg,
                Foot = new UIElement[]
                {
                    Btn("Biên dịch", () => { msg.Text = "Biên dịch thành công · 0 lỗi, 0 cảnh báo (demo)"; msg.Foreground = Ok; }),
                    Btn("Thực thi", () => { msg.Text = $"Thực thi: ChuoiGui = \"{(DemoSim.Gv(Sol, "MaQR") is string q && q.Length > 0 ? q : "-")};{DemoSim.Gv(Sol, "KhoangCach")}\" (demo)"; msg.Foreground = Muted; }),
                    Btn("Xác nhận", () => { Sol.Script = ta.Text; w.Close(); Toast("Đã lưu script"); }, primary: true),
                },
            });
        }

        // ---------------- Cài đặt hệ thống ----------------

        private void SettingsWin()
        {
            var n = new DNode(); var cur = "auth"; var side = new StackPanel(); var main = new ContentControl();
            UIElement F(string l, string t, object d, object o = null) => Field(new DField(l, t, d, o), n);
            UIElement Page(string k)
            {
                switch (k)
                {
                    case "auth":
                    {
                        var p = VStack(Section("Phân quyền"), Row("Bật mã hóa giải pháp", Switch(true)), F("Mật khẩu quản trị", "txt", "••••••"), F("Mật khẩu kỹ thuật", "txt", "••••••"), F("Mật khẩu vận hành", "txt", ""), Section("Quyền của tài khoản kỹ thuật"));
                        foreach (var f in Sol.Flows) p.Children.Add(Row(f.Name, HStack(new CheckBox { Content = "Sửa tham số", IsChecked = true, Margin = new Thickness(0, 0, 14, 0) }, new CheckBox { Content = "Thêm/xóa module" })));
                        return p;
                    }
                    case "soft":
                        return VStack(Section("Khởi động"), F("Tự khởi động cùng Windows", "chk", true), F("Giao diện khi khởi động", "sel", "Giao diện vận hành", new[] { "Giao diện chính", "Giao diện vận hành" }),
                            F("Tự nạp giải pháp", "chk", true), F("Đường dẫn giải pháp", "txt", "D:\\Solutions\\Tram_01.vsol"), F("Trạng thái sau khởi động", "sel", "Chạy liên tục", new[] { "Dừng", "Chạy liên tục" }),
                            Section("Thoát"), F("Hỏi lưu khi thoát", "chk", true));
                    case "sol":
                    {
                        var t = new Table(new[] { "STT", "Đường dẫn", "Chuỗi chuyển", "Bật" }, new[] { "50", "*", "110", "84" }, new[] { false, false, false, true });
                        t.AddRow(new object[] { "1", "D:\\Solutions\\Tram_01.vsol", "SOL1", Switch(true) }, center: new[] { false, false, false, true });
                        t.AddRow(new object[] { "2", "D:\\Solutions\\Tram_02.vsol", "SOL2", Switch(false) }, center: new[] { false, false, false, true });
                        return VStack(Section("Quản lý giải pháp"), t.Grid, Section("Tự động lưu"), F("Tự động lưu", "chk", true), F("Chu kỳ (phút)", "num", 10));
                    }
                    case "run":
                    {
                        var p = VStack(Section("Chiến lược chạy"), F("Chế độ chạy", "sel", "Bình thường", new[] { "Bình thường", "Song song các luồng", "Ưu tiên tốc độ" }), F("Số luồng xử lý", "num", 4), Section("Gán CPU"));
                        for (var i = 0; i < Sol.Flows.Count; i++) p.Children.Add(F(Sol.Flows[i].Name, "sel", "CPU" + i, new[] { "Tự động", "CPU0", "CPU1", "CPU2", "CPU3" }));
                        return p;
                    }
                    default:
                    {
                        var accents = HStack();
                        foreach (var (c, l) in new[] { ("#2F8CFF", "Xanh dương"), ("#FF7A1A", "Cam"), ("#19B37D", "Xanh lá") })
                        {
                            var rb = new RadioButton { GroupName = "acc", IsChecked = string.Equals(DemoSettings.Cur.Accent, c, StringComparison.OrdinalIgnoreCase), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Content = HStack(Dot(Hex(c)), Txt(l)) };
                            var cc = c; rb.Checked += (_, __) => SetAccent(cc);
                            accents.Children.Add(rb);
                        }
                        return VStack(Section("Giao diện"), Row("Màu nhấn", accents), F("Ngôn ngữ", "sel", "Tiếng Việt", new[] { "Tiếng Việt", "English" }),
                            Row("Trang chào khi mở", Switch(!DemoSettings.Cur.NoWelcome, v => { DemoSettings.Cur.NoWelcome = !v; DemoSettings.Save(); })),
                            new TextBlock { Text = "Màu nhấn áp dụng cho toàn bộ giao diện sau khi khởi động lại app.", Foreground = Muted, Margin = new Thickness(24, 8, 14, 0), TextWrapping = TextWrapping.Wrap });
                    }
                }
            }
            void Render()
            {
                side.Children.Clear();
                foreach (var (k, l) in new[] { ("auth", "Phân quyền"), ("soft", "Phần mềm"), ("sol", "Giải pháp"), ("run", "Chiến lược chạy"), ("ui", "Giao diện") })
                {
                    var kk = k; side.Children.Add(VTab(Txt(l, 12, k == cur ? Brushes.White : Hex("#BBBBBB")), k == cur, () => { cur = kk; Render(); }));
                }
                main.Content = Scroll(Page(cur));
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts { Id = "set", Title = "Cài đặt hệ thống", Icon = "gear", W = 820, H = 540, Body = VTabs(side, main), Foot = new UIElement[] { Btn("Đóng", () => w.Close(), primary: true) } });
        }

        // ---------------- Nhật ký / Phím tắt ----------------

        private void LogWin()
        {
            var box = new StackPanel { Margin = new Thickness(10, 4, 10, 4) };
            void Render()
            {
                box.Children.Clear();
                foreach (var l in LogLines)
                {
                    var t = new TextBlock { FontFamily = Mono, FontSize = 11.5, Margin = new Thickness(0, 1, 0, 1), TextWrapping = TextWrapping.Wrap };
                    t.Inlines.Add(new System.Windows.Documents.Run($"[{l.Time}] ") { Foreground = Muted });
                    t.Inlines.Add(new System.Windows.Documents.Run(l.Text) { Foreground = l.Ok == true ? Ok : l.Ok == false ? Ng : Fg });
                    box.Children.Add(t);
                }
            }
            Render();
            _logChanged = Render;
            OpenWin(new WinOpts { Id = "logWin", Title = "Nhật ký", Icon = "csv", W = 820, H = 520, Modal = false, Body = Scroll(box), OnClose = () => _logChanged = null });
        }

        private void KeysWin()
        {
            var t = new Table(new[] { "Phím", "Chức năng" }, new[] { "170", "*" });
            foreach (var (k, v) in new[] { ("F5", "Chạy một lần (tất cả luồng đang bật)"), ("F6", "Chạy liên tục"), ("Esc", "Dừng / đóng cửa sổ trên cùng"), ("Delete", "Xóa module / đường nối đang chọn"), ("F2", "Đổi tên module"),
                ("Ctrl+D", "Nhân bản module"), ("Ctrl+Z / Ctrl+Y", "Hoàn tác / Làm lại"), ("Ctrl+S / Ctrl+O", "Lưu / Mở giải pháp"), ("Lăn chuột", "Zoom luồng / ảnh"),
                ("Kéo nền, chuột giữa", "Di chuyển khung nhìn"), ("Double-click công cụ", "Thêm nhanh và tự nối dưới module đang chọn") })
                t.AddRow(new object[] { Txt(k, 12, null, true), v });
            OpenWin(new WinOpts { Id = "keys", Title = "Phím tắt", W = 580, H = 440, Body = Scroll(t.Grid) });
        }

        // ---------------- Trang chào ----------------

        private void WelcomeWin()
        {
            Win w = null;
            var cards = new UniformGrid { Columns = 2, Rows = 2 };
            foreach (var (k, title, sub, ic) in new[] { ("general", "Giải pháp chung", "Tạo giải pháp trống", "image"), ("measure", "Định vị đo lường", "Định vị + đo kích thước", "ruler"), ("defect", "Phát hiện lỗi", "Kiểm tra lỗi bề mặt, ký tự", "warn"), ("recog", "Nhận dạng", "Đọc mã vạch, mã 2D, OCR", "qr") })
            {
                var g = new Grid();
                var icon = Icon(ic, 54, Accent); icon.HorizontalAlignment = HorizontalAlignment.Right; icon.VerticalAlignment = VerticalAlignment.Top; icon.Opacity = .85;
                g.Children.Add(icon);
                var tx = VStack(Txt(title, 17, Brushes.White, true), Txt(sub, 12, Muted)); tx.VerticalAlignment = VerticalAlignment.Bottom;
                g.Children.Add(tx);
                var card = new Border
                {
                    Margin = new Thickness(0, 0, 16, 16), Padding = new Thickness(14), MinHeight = 120, CornerRadius = new CornerRadius(3), BorderBrush = Line2, BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
                    Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#3A3A3F"), (Color)ColorConverter.ConvertFromString("#2A2A2E"), 45), Child = g,
                };
                card.MouseEnter += (_, __) => card.BorderBrush = Accent; card.MouseLeave += (_, __) => card.BorderBrush = Line2;
                var kk = k; var tt = title;
                card.MouseLeftButtonUp += (_, __) => { w.Close(); LoadSolution(kk); Toast("Đã tạo giải pháp mới: " + tt); };
                cards.Children.Add(card);
            }
            var recent = new StackPanel { Margin = new Thickness(22, 0, 0, 0) };
            recent.Children.Add(HStack(new Border { Width = 3, Height = 16, Background = Accent, Margin = new Thickness(0, 0, 8, 0) }, Txt("Mở gần đây", 15, Brushes.White, true)));
            foreach (var (f, when) in Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root).Take(8)
                         .Select(r => (r, $"{Flow.Vm.RecipeStore.Flows(Bridge.Store.Root, r).Count} luồng")))
            {
                var d = new DockPanel { Margin = new Thickness(0, 7, 0, 7), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                var wt = Txt(when, 12, Muted); DockPanel.SetDock(wt, Dock.Right); d.Children.Add(wt);
                var nt = Txt(f, 12, Hex("#CFCFCF")); d.Children.Add(nt);
                d.MouseEnter += (_, __) => nt.Foreground = Accent; d.MouseLeave += (_, __) => nt.Foreground = Hex("#CFCFCF");
                var ff = f; d.MouseLeftButtonUp += (_, __) => { w.Close(); LoadRecipe(ff); };
                recent.Children.Add(d);
            }
            var other = Txt("Mở giải pháp khác…", 12, Accent); other.Margin = new Thickness(0, 12, 0, 0); other.Cursor = Cursors.Hand;
            other.MouseLeftButtonUp += (_, __) => { w.Close(); OpenFile(); };
            recent.Children.Add(other);
            var body = new Grid { Margin = new Thickness(30, 26, 14, 10) };
            body.ColumnDefinitions.Add(new ColumnDefinition()); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            body.Children.Add(cards);
            var rb = new Border { BorderBrush = Line, BorderThickness = new Thickness(1, 0, 0, 0), Child = recent }; Grid.SetColumn(rb, 1); body.Children.Add(rb);
            var no = new CheckBox { Content = "Không hiển thị lại", IsChecked = DemoSettings.Cur.NoWelcome, VerticalAlignment = VerticalAlignment.Center };
            no.Checked += (_, __) => { DemoSettings.Cur.NoWelcome = true; DemoSettings.Save(); };
            no.Unchecked += (_, __) => { DemoSettings.Cur.NoWelcome = false; DemoSettings.Save(); };
            w = OpenWin(new WinOpts { Id = "wel", Title = "VisionApp", Icon = "locate", IconBrush = Accent, W = 840, H = 450, Body = body, FootLeft = no, Foot = new UIElement[] { Btn("Bỏ qua", () => w.Close()) } });
        }
    }
}
