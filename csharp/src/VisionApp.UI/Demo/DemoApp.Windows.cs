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
            // Cửa sổ chính đổi cỡ (thu về, màn nhỏ): co cửa sổ con và kéo vào trong, không để lẹm chữ / mất nút ở mép
            void Fit(double left, double top)
            {
                double aw = layer.ActualWidth, ah = layer.ActualHeight;
                if (aw <= 0 || ah <= 0) return;
                box.Width = Math.Min(o.W, aw - 20); box.Height = Math.Min(o.H, ah - 20);
                box.Margin = new Thickness(Math.Max(0, Math.Min(left, aw - box.Width)), Math.Max(0, Math.Min(top, ah - box.Height)), 0, 0);
            }
            var moved = false;   // chưa kéo tay → luôn giữ ở giữa khi cửa sổ chính đổi cỡ
            SizeChangedEventHandler onResize = (_, __) =>
            {
                if (moved) Fit(box.Margin.Left, box.Margin.Top);
                else Fit((layer.ActualWidth - Math.Min(o.W, layer.ActualWidth - 20)) / 2, (layer.ActualHeight - Math.Min(o.H, layer.ActualHeight - 20)) / 2);
            };
            layer.SizeChanged += onResize;
            var closed = false;
            win.Close = () =>
            {
                if (closed) return; closed = true;
                layer.SizeChanged -= onResize;
                o.OnClose?.Invoke(); layer.Children.Remove(box); if (win.Back != null) layer.Children.Remove(win.Back); _wins.Remove(win);
            };
            Point ds = default; Thickness m0 = default; var dragging = false;
            head.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, close)) return; dragging = true; ds = e.GetPosition(layer); m0 = box.Margin; head.CaptureMouse(); e.Handled = true; };
            head.MouseMove += (_, e) => { if (!dragging) return; var q = e.GetPosition(layer); moved = true; Fit(m0.Left + q.X - ds.X, m0.Top + q.Y - ds.Y); };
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
                var t = new Table(new[] { "STT", "Tên", "Ghi chú", "Kiểu", "Giá trị hiện tại", "Nguồn vào", "Thao tác" }, new[] { "50", "*", "*", "90", "*", "*", "110" }, new[] { false, false, false, false, false, false, true });
                for (var i = 0; i < Sol.Gvars.Count; i++)
                {
                    var g = Sol.Gvars[i];
                    if (q.Text.Length > 0 && g.Name.IndexOf(q.Text, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var src = Sol.Flows.SelectMany(f => f.Nodes.SelectMany(n => n.Bind.Where(b => b.Value == g.Name).Select(b => $"{n.Name}.{b.Key}"))).ToList();
                    t.AddRow(new object[]
                    {
                        (i + 1).ToString(), Input(g.Name, v => g.Name = v), Input(g.Remark, v => g.Remark = v), Combo(new[] { "int", "float", "string" }, g.Type, v => g.Type = v),
                        Input(g.Val, v => g.Val = v), Txt(src.Count > 0 ? string.Join(", ", src) : g.Remark == "Hệ thống tự đếm" ? "Hệ thống" : "------", 12, Muted),
                        HStack(IconBtn("chevU", "Lên", () => Move(g, -1)), IconBtn("chevD", "Xuống", () => Move(g, 1)), IconBtn("close", "Xóa", () => { Sol.Gvars.Remove(g); Render(); })),
                    }, center: new[] { false, false, false, false, false, false, true });
                }
                holder.Content = Scroll(t.Grid);
            }
            void Move(DGvar g, int d)
            {
                var i = Sol.Gvars.IndexOf(g); var j = i + d;
                if (j < 0 || j >= Sol.Gvars.Count) return;
                Sol.Gvars[i] = Sol.Gvars[j]; Sol.Gvars[j] = g; Render();
            }
            void Import()
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Biến toàn cục (*.csv)|*.csv|Tất cả|*.*" };
                if (dlg.ShowDialog() != true) return;
                try
                {
                    var list = Flow.Vm.GlobalCsv.Read(System.IO.File.ReadAllText(dlg.FileName));
                    foreach (var g in list)
                    {
                        var old = Sol.Gvars.FirstOrDefault(x => x.Name == g.Name);
                        if (old != null) { old.Type = g.Type; old.Val = g.Value; old.Remark = g.Remark; }
                        else Sol.Gvars.Add(new DGvar { Name = g.Name, Type = g.Type, Val = g.Value, Remark = g.Remark });
                    }
                    Render(); Toast($"Đã nhập {list.Count} biến · bấm Lưu để giữ lại");
                }
                catch (Exception ex) { Toast("Không nhập được: " + ex.Message); }
            }
            void Export()
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Biến toàn cục (*.csv)|*.csv", FileName = "BienToanCuc.csv" };
                if (dlg.ShowDialog() != true) return;
                try { System.IO.File.WriteAllText(dlg.FileName, Flow.Vm.GlobalCsv.Write(Sol.Gvars.Select(g => new Flow.Vm.GlobalVarRow { Name = g.Name, Type = g.Type, Value = g.Val, Remark = g.Remark })), new System.Text.UTF8Encoding(true)); Toast("Đã xuất " + Sol.Gvars.Count + " biến"); }
                catch (Exception ex) { Toast("Không xuất được: " + ex.Message); }
            }
            q.TextChanged += (_, __) => Render();
            var top = HStack(Btn("Thêm", () => { Sol.Gvars.Add(new DGvar { Name = "var" + Sol.Gvars.Count, Type = "int", Val = "0", Remark = "" }); Render(); }, icon: "plus"), new Border { Width = 8 },
                Btn("Nhập", Import, icon: "import"), new Border { Width = 8 }, Btn("Xuất", Export, icon: "export"), q);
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
            var d = EditCopy();
            var sel = 0; var side = new StackPanel(); var main = new ContentControl();
            var msg = Txt("", 12, Muted);
            void Render()
            {
                side.Children.Clear();
                var lights = d.Lights;
                var add = IconBtn("plus", "Thêm bộ điều khiển", () => { lights.Add(VisionApp.Devices.LightSettings.New("Đèn " + (lights.Count + 1))); sel = lights.Count - 1; Render(); });
                var hd = new DockPanel { Margin = new Thickness(14, 4, 8, 6) }; DockPanel.SetDock(add, Dock.Right); hd.Children.Add(add); hd.Children.Add(Txt("Bộ điều khiển", 12, Muted));
                side.Children.Add(hd);
                for (var i = 0; i < lights.Count; i++)
                {
                    var ii = i; var l0 = lights[i]; var row = new DockPanel();
                    var s = Switch(l0.Enabled, v => l0.Enabled = v); DockPanel.SetDock(s, Dock.Right); row.Children.Add(s);
                    row.Children.Add(Txt(l0.Name, 12, i == sel ? Brushes.White : Hex("#BBBBBB")));
                    var tab = VTab(row, i == sel, () => { sel = ii; Render(); });
                    tab.MouseRightButtonUp += (_, e) =>
                    {
                        e.Handled = true;
                        ShowMenu(new[]
                        {
                            new MI { T = "Đổi tên", Icon = "edit", Fn = () => Prompt("Đổi tên bộ điều khiển", "Tên", l0.Name, v => { l0.Name = v; Render(); }) },
                            new MI { T = "Xóa", Icon = "trash", Fn = () => { lights.Remove(l0); sel = Math.Max(0, Math.Min(sel, lights.Count - 1)); Render(); } },
                        });
                    };
                    side.Children.Add(tab);
                }
                if (lights.Count == 0) { main.Content = Empty("Chưa có bộ điều khiển đèn – bấm + để thêm. Chuột phải để đổi tên / xóa."); return; }
                sel = Math.Min(sel, lights.Count - 1);
                var l = lights[sel];
                var ports = System.IO.Ports.SerialPort.GetPortNames().Union(new[] { l.Port }).Where(x => !string.IsNullOrEmpty(x)).OrderBy(x => x).ToList();
                var p = VStack(Section("Tham số giao tiếp"),
                    Row("Cổng COM", Combo(ports, l.Port, v => l.Port = v, 140)),
                    Row("Tốc độ baud", Combo(new[] { "4800", "9600", "19200", "38400", "57600", "115200" }, l.Baud.ToString(), v => l.Baud = int.Parse(v), 140)),
                    Row("Bit dữ liệu", Combo(new[] { "6", "7", "8" }, l.DataBits.ToString(), v => l.DataBits = int.Parse(v), 140)),
                    Row("Bit chẵn lẻ", Combo(new[] { "None", "Odd", "Even" }, l.Parity, v => l.Parity = v, 140)),
                    Row("Bit dừng", Combo(new[] { "One", "Two" }, l.StopBits, v => l.StopBits = v, 140)),
                    Row("Mẫu lệnh", Input(l.Command, v => l.Command = v, 200, mono: true)),
                    new TextBlock { Text = "{ch} số kênh · {ch:A} kênh dạng chữ (1 → A) · {v:0000} độ sáng. Vd OPT: S{ch:A}{v:0000}#", Foreground = Muted, Margin = new Thickness(24, 2, 14, 4), TextWrapping = TextWrapping.Wrap },
                    Section("Tham số đèn"));
                for (var i = 0; i < l.Channels.Count; i++)
                {
                    var c = l.Channels[i];
                    var val = new Slider { Minimum = 0, Maximum = 255, Value = c.Value, Width = 220, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center };
                    var num = Txt(c.Value.ToString(), 12); num.Width = 36; num.Margin = new Thickness(8, 0, 0, 0);
                    val.ValueChanged += (_, __) => { c.Value = (int)val.Value; num.Text = c.Value.ToString(); };
                    p.Children.Add(Row($"Kênh {i + 1}", HStack(Switch(c.On, v => c.On = v), new Border { Width = 10 }, val, num)));
                }
                var send = Btn("Gửi độ sáng", () => SendLight(l, msg), small: true, icon: "send");
                send.HorizontalAlignment = HorizontalAlignment.Left;
                p.Children.Add(Row("", send));
                main.Content = Scroll(p);
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "light", Title = "Quản lý bộ điều khiển", Icon = "bulb", W = 820, H = 560, Body = VTabs(side, main), FootLeft = msg,
                Foot = new UIElement[] { Btn("Lưu", () => { if (SaveDevices(d)) { d = EditCopy(); Render(); } }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }

        /// <summary>Gửi độ sáng mọi kênh của một bộ điều khiển qua cổng COM (kênh tắt = 0).</summary>
        private async void SendLight(VisionApp.Devices.LightSettings l, TextBlock msg)
        {
            msg.Text = $"Đang gửi tới {l.Port}…"; msg.Foreground = Muted;
            var cmds = l.Levels().Select(x => Flow.Nodes.LightNode.Command(l.Command, x.Channel, x.Value)).ToList();
            string err = null;
            await System.Threading.Tasks.Task.Run(() =>
            {
                try
                {
                    using (var port = new System.IO.Ports.SerialPort(l.Port, l.Baud,
                               (System.IO.Ports.Parity)Enum.Parse(typeof(System.IO.Ports.Parity), l.Parity), l.DataBits,
                               (System.IO.Ports.StopBits)Enum.Parse(typeof(System.IO.Ports.StopBits), l.StopBits)) { WriteTimeout = 500 })
                    {
                        port.Open();
                        foreach (var c in cmds) port.Write(c);
                    }
                }
                catch (Exception ex) { err = ex.Message; }
            });
            var shown = string.Join(" ", cmds).Replace("\r", "\\r").Replace("\n", "\\n");
            msg.Text = err == null ? $"✔ Đã gửi {l.Port}: {shown}" : $"✘ {l.Port}: {err}";
            msg.Foreground = err == null ? Ok : Ng;
            CommLog(err == null ? "TX" : "ERR", l.Port, err ?? shown);
        }

        // ---------------- Script ----------------

        private const string ScriptDef = "using System;\nusing VisionApp.Script;\n\n// C# 5 (.NET Framework). Biến toàn cục: GetInt / GetFloat / GetString, SetInt / SetFloat / SetString; Log(\"…\") ghi Nhật ký.\npublic class UserScript : ScriptBase\n{\n    // Chạy một lần sau khi biên dịch / mở giải pháp\n    public override void Init()\n    {\n    }\n\n    // Chạy sau mỗi lần chạy giải pháp (Chạy 1 lần, Chạy liên tục, trigger sản xuất)\n    public override bool Process()\n    {\n        double d = GetFloat(\"KhoangCach\");\n        string qr = GetString(\"MaQR\");\n\n        // Quy tắc tùy biến: sai lệch > 0.15 mm thì ghi nhật ký\n        if (Math.Abs(d - 15.0) > 0.15)\n            Log(string.Format(\"Sai lệch khoảng cách: {0:F3} mm\", d));\n\n        return true;\n    }\n}";

        private readonly Flow.Vm.GlobalScript _gscript = new Flow.Vm.GlobalScript();

        private string GvGet(string name) => Sol.Gvars.FirstOrDefault(g => g.Name == name)?.Val;

        private void GvSet(string name, string value)
        {
            var g = Sol.Gvars.FirstOrDefault(x => x.Name == name);
            if (g == null) { Log($"Script: chưa có biến toàn cục \"{name}\"", false); return; }
            g.Val = value;
            var e = W.Vm.Globals.FirstOrDefault(x => x.Name == name); if (e != null) e.Value = value;
        }

        /// <summary>Biên dịch script của giải pháp và gọi Init(); không có script thì gỡ script cũ.</summary>
        private List<string> ApplyGlobalScript(string source = null)
        {
            source = source ?? Sol.Script;
            if (string.IsNullOrWhiteSpace(source)) { _gscript.Unload(); return new List<string>(); }
            var errs = _gscript.Load(source, GvGet, GvSet, t => Log("Script: " + t));
            if (errs.Count > 0) Log("Script toàn cục chưa chạy được · " + errs[0], false);
            return errs;
        }

        /// <summary>Process() của script toàn cục sau mỗi lần chạy giải pháp.</summary>
        private void RunGlobalScript()
        {
            if (_gscript.Process(out var err) == null) return;
            if (err != null) Log("Script toàn cục lỗi: " + err, false);
        }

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
                    Btn("Biên dịch", () =>
                    {
                        var errs = Flow.Vm.GlobalScript.Compile(ta.Text, out _);
                        msg.Text = errs.Count == 0 ? "Biên dịch thành công · 0 lỗi" : $"{errs.Count} lỗi · " + string.Join(" · ", errs.Take(3));
                        msg.Foreground = errs.Count == 0 ? Ok : Ng;
                    }),
                    Btn("Thực thi", () =>
                    {
                        if (ta.Text != _gscript.Source)
                        {
                            var errs = ApplyGlobalScript(ta.Text);
                            if (errs.Count > 0) { msg.Text = string.Join(" · ", errs.Take(3)); msg.Foreground = Ng; return; }
                        }
                        var r = _gscript.Process(out var err);
                        msg.Text = err != null ? "Lỗi khi chạy: " + err : $"Process() trả {(r == true ? "true" : "false")} · xem biến toàn cục / Nhật ký";
                        msg.Foreground = err != null ? Ng : r == true ? Ok : Muted;
                    }),
                    Btn("Xác nhận", () =>
                    {
                        var errs = ApplyGlobalScript(ta.Text);
                        if (errs.Count > 0) { msg.Text = string.Join(" · ", errs.Take(3)); msg.Foreground = Ng; return; }
                        Sol.Script = ta.Text; w.Close();
                        if (Recipe != null) { try { this.Bridge.SaveScript(Recipe, Sol.Script); Toast("Đã lưu script toàn cục của " + Recipe); } catch (Exception ex) { Toast("Không lưu được: " + ex.Message); } }
                        else Toast("Đã áp dụng script · lưu giải pháp để giữ lại");
                    }, primary: true),
                },
            });
        }

        // ---------------- Cài đặt hệ thống ----------------

        private void SettingsWin()
        {
            var cur = "auth"; var side = new StackPanel(); var main = new ContentControl();
            var st = DemoSettings.Cur;
            void Sv() => DemoSettings.Save();
            UIElement Note(string text) => new TextBlock { Text = text, Foreground = Muted, Margin = new Thickness(24, 6, 14, 4), TextWrapping = TextWrapping.Wrap };
            UIElement Page(string k)
            {
                switch (k)
                {
                    case "auth":
                    {
                        // Tài khoản và mật khẩu do máy chủ quản lý (đăng nhập ở góc phải thanh công cụ)
                        var t = new Table(new[] { "Vai trò", "Được phép" }, new[] { "150", "*" });
                        t.AddRow(new object[] { "Chưa đăng nhập", "Xem luồng, kết quả, ảnh" });
                        t.AddRow(new object[] { "Vận hành", "Chạy / dừng sản xuất ở Giao diện vận hành" });
                        t.AddRow(new object[] { "Kỹ sư, Quản trị", new TextBlock { Text = "Sửa luồng, tham số tool, lưu giải pháp, kích hoạt phiên bản, khóa / mở khóa, cấu hình camera / giao tiếp", TextWrapping = TextWrapping.Wrap, Foreground = Fg, Margin = new Thickness(0, 4, 0, 4) } });
                        return VStack(Section("Phân quyền"), Row("Người dùng hiện tại", Txt(W.Vm.UserText)), t.Grid,
                            Note("Tài khoản, mật khẩu và vai trò quản lý trên máy chủ Vision App. Khóa giải pháp (nút Khóa) chặn mọi thay đổi luồng kể cả với Kỹ sư."));
                    }
                    case "soft":
                    {
                        var recipes = Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root).ToList();
                        const string last = "(giải pháp mở lần trước)";
                        var auto = Switch(st.AutoStart, v =>
                        {
                            try { SetWindowsAutoStart(v); st.AutoStart = v; Sv(); }
                            catch (Exception ex) { Toast("Không đặt được tự khởi động: " + ex.Message); }
                        });
                        return VStack(Section("Khởi động"),
                            Row("Chạy cùng Windows", auto),
                            Row("Trễ khi khởi động (s)", IntBox(st.StartDelay, v => { st.StartDelay = Math.Max(0, v); Sv(); })),
                            Row("Giao diện khi khởi động", Combo(new[] { "Giao diện chính", "Giao diện vận hành" }, st.StartOp ? "Giao diện vận hành" : "Giao diện chính", v => { st.StartOp = v == "Giao diện vận hành"; Sv(); }, 220)),
                            Row("Giải pháp nạp khi mở", Combo(new[] { last }.Concat(recipes), string.IsNullOrEmpty(st.FixedRecipe) ? last : st.FixedRecipe, v => { st.FixedRecipe = v == last ? null : v; Sv(); }, 220)),
                            Row("Trạng thái sau khởi động", Combo(new[] { "Dừng", "Chạy sản xuất" }, st.StartRun ? "Chạy sản xuất" : "Dừng", v => { st.StartRun = v == "Chạy sản xuất"; Sv(); }, 220)),
                            Note("Chạy sản xuất khi khởi động vẫn cần đăng nhập vai trò Vận hành và PLC đã bật ở Giao tiếp."),
                            Section("Thoát"),
                            Row("Hỏi lưu khi thoát", Switch(st.AskSaveOnExit, v => { st.AskSaveOnExit = v; Sv(); })));
                    }
                    case "sol":
                        return VStack(Section("Tự động lưu"),
                            Row("Tự động lưu", Switch(st.AutoSave, v => { st.AutoSave = v; Sv(); })),
                            Row("Chu kỳ (phút)", IntBox(st.AutoSaveMin, v => { st.AutoSaveMin = Math.Max(1, v); Sv(); })),
                            Note("Mỗi chu kỳ, nếu giải pháp đã có tên và có luồng thay đổi thì lưu bản nháp (không kích hoạt phiên bản). Chuyển giải pháp bằng chuỗi giao tiếp đặt ở Trigger toàn cục › Trigger chuỗi."));
                    case "run":
                        return VStack(Section("Chiến lược chạy"),
                            Row("Chế độ", Txt("Tuần tự: các luồng của một trigger chạy lần lượt trên một luồng xử lý")),
                            Note("Tool VisionPro không an toàn khi chạy song song trên cùng một bộ cấu hình, nên app chạy tuần tự để kết quả ổn định. Thời gian từng module xem ở tab Kết quả và thanh trạng thái."));
                    default:
                    {
                        var accents = HStack();
                        foreach (var (c, l) in new[] { ("#2F8CFF", "Xanh dương"), ("#FF7A1A", "Cam"), ("#19B37D", "Xanh lá") })
                        {
                            var rb = new RadioButton { GroupName = "acc", IsChecked = string.Equals(DemoSettings.Cur.Accent, c, StringComparison.OrdinalIgnoreCase), Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Content = HStack(Dot(Hex(c)), Txt(l)) };
                            var cc = c; rb.Checked += (_, __) => SetAccent(cc);
                            accents.Children.Add(rb);
                        }
                        return VStack(Section("Giao diện"), Row("Màu nhấn", accents), Row("Ngôn ngữ", Txt("Tiếng Việt")),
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

        /// <summary>Tự khởi động cùng Windows: khóa Run của người dùng hiện tại, chạy kèm --autostart.</summary>
        private static void SetWindowsAutoStart(bool on)
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (k == null) throw new InvalidOperationException("Không mở được khóa Run");
                if (on) k.SetValue("VisionApp", $"\"{System.Reflection.Assembly.GetEntryAssembly().Location}\" --autostart");
                else if (k.GetValue("VisionApp") != null) k.DeleteValue("VisionApp");
            }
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
