using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using VisionApp.UI.Demo.Bridge;
using static VisionApp.UI.Demo.DemoUi;
using WCanvas = System.Windows.Controls.Canvas;

namespace VisionApp.UI.Demo
{
    // Hộp tham số module (nổi trên khu vực luồng, không chặn) + cửa sổ Cài đặt mô hình.
    public sealed partial class DemoApp
    {
        private sealed class Pnl
        {
            public DNode N;
            public Border Box;
            public DRoi Roi0; public string RoiMode0;
            public Dictionary<string, DCheck> Checks0; public Dictionary<string, bool> Disp0; public Dictionary<string, string> Params0;
            public DispatcherTimer Cont;
            public TextBlock RoiText, Msg;
            public ContentControl Res, TplRows;
            public Image TplImg;
            public List<ToggleButton> Shapes = new List<ToggleButton>();
            public RadioButton RoiDraw;
        }
        private Pnl _pnl;
        private Point _panelPos = new Point(14, 8);

        private static string Iv(object o) => o is double d ? d.ToString(CultureInfo.InvariantCulture) : o is int i ? i.ToString(CultureInfo.InvariantCulture) : o?.ToString() ?? "";

        private UIElement Field(DField f, DNode n)
        {
            if (f.Label.StartsWith("#")) return Section(f.Label.Substring(1));
            var cur = n.Params.TryGetValue(f.Label, out var v) ? v : Iv(f.Def);
            void Set(string s) => n.Params[f.Label] = s;
            UIElement c;
            switch (f.Type)
            {
                case "num": case "txt": c = Input(cur, Set); break;
                case "sel": c = Combo((string[])f.Opt, cur, Set); break;
                case "chk": c = Switch(cur == "True" || cur == "true", b => Set(b ? "True" : "False")); break;
                case "range":
                {
                    var o = (double[])f.Opt;
                    double.TryParse(cur, NumberStyles.Float, CultureInfo.InvariantCulture, out var dv);
                    c = DemoUi.Range(o[0], o[1], o[2], dv, x => Set(Fmt(x)));
                    break;
                }
                case "link":
                {
                    var t = Txt(cur, 12, Muted);
                    var lk = Icon("link", 15, Accent); lk.Cursor = Cursors.Hand; lk.ToolTip = "Liên kết tới biến toàn cục / kết quả module";
                    lk.MouseLeftButtonUp += (_, __) => ShowMenu(new[] { new MI { Hd = "Liên kết tham số tới biến" } }.Concat(Sol.Gvars.Select(g => new MI { T = g.Name, Icon = "var", Fn = () => { t.Text = "→ " + g.Name; Set("→ " + g.Name); } })));
                    var d = new DockPanel(); DockPanel.SetDock(lk, Dock.Right); d.Children.Add(lk); d.Children.Add(t);
                    c = new Border { Height = 24, Padding = new Thickness(6, 0, 6, 0), Background = Hex("#1B1B1C"), BorderBrush = Line2, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(2), Child = d };
                    break;
                }
                case "cam":
                    c = Fill(IconBtn("camera", "Quản lý camera", CamWin), Combo(DemoCatalog.Cams.Select((x, i) => i == 3 ? x + " (mất kết nối)" : x), cur, Set));
                    ((DockPanel)c).Children[0].SetValue(DockPanel.DockProperty, Dock.Right);
                    break;
                case "dev":
                {
                    var opts = Sol.Devices.Select((d, i) => $"{i + 1} {d.Name} · {d.Ip}{(d.Type == "Serial" ? "" : ":" + d.Port)}").ToList();
                    var dp = new DockPanel(); var bt = IconBtn("network", "Quản lý giao tiếp", CommWin);
                    DockPanel.SetDock(bt, Dock.Right); dp.Children.Add(bt); dp.Children.Add(Combo(opts, cur.Length > 0 ? cur : opts.FirstOrDefault(), Set));
                    c = dp; break;
                }
                case "btn": c = new Border { HorizontalAlignment = HorizontalAlignment.Left, Child = Btn(Iv(f.Def), () => ScriptWin(n), small: true) }; break;
                default: c = Txt(cur); break;
            }
            return Row(f.Label, c);
        }

        private List<string> UpstreamImg(DNode n)
        {
            var a = Sol.F.Ancestors(n).Where(m => DemoCatalog.Tool[m.K].G.Id == "src" || DemoCatalog.Tool[m.K].G.Id == "proc").Select(m => $"{m.No} {m.Name}.Ảnh").ToList();
            return a.Count > 0 ? a : new List<string> { "(chưa nối nguồn ảnh)" };
        }

        private static string RoiTxt(DNode n)
        {
            if (n.RoiMode == "inherit") return "Kế thừa từ module phía trên";
            var r = n.Roi;
            return r == null ? "Toàn ảnh" : $"{(r.Shape == "circle" ? "Tròn" : "Chữ nhật")} · X {r.X} Y {r.Y} W {r.W} H {r.H}";
        }

        public void OpenPanel(DNode n)
        {
            ClosePanel(null);
            var t = DemoCatalog.Tool[n.K]; var p = DemoCatalog.ParamsOf(n.K);
            var P = new Pnl
            {
                N = n, Roi0 = n.Roi?.Clone(), RoiMode0 = n.RoiMode, Params0 = new Dictionary<string, string>(n.Params), Disp0 = new Dictionary<string, bool>(n.Disp),
                Checks0 = n.Checks.ToDictionary(kv => kv.Key, kv => new DCheck { On = kv.Value.On, Min = kv.Value.Min, Max = kv.Value.Max }),
            };
            _pnl = P;
            Select(n);
            var real = IsRealModule(n); // module có engine thật: hộp đọc / ghi thẳng vào tool

            // ---- Tham số cơ bản ----
            var basic = new StackPanel(); var run = new StackPanel(); var res = new StackPanel();
            FrameworkElement realModel = null;
            if (real) realModel = BuildRealPanel(n, basic, run, res);
            else if (DemoCatalog.IsImgTool(n.K))
            {
                basic.Children.Add(Section("Ảnh đầu vào"));
                var up = UpstreamImg(n);
                basic.Children.Add(Field(new DField("Ảnh đầu vào", "sel", up[0], up.ToArray()), n));
                if (DemoCatalog.RoiKinds.Contains(n.K))
                {
                    var fx = Sol.F.Nodes.Where(m => m.K == "fixture").Select(m => $"{m.No} {m.Name}").ToList();
                    basic.Children.Add(Section("Vùng ROI"));
                    var grp = "roim" + n.Id;
                    P.RoiDraw = new RadioButton { Content = "Vẽ", GroupName = grp, IsChecked = n.RoiMode != "inherit", Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center };
                    var inh = new RadioButton { Content = "Kế thừa", GroupName = grp, IsChecked = n.RoiMode == "inherit", VerticalAlignment = VerticalAlignment.Center };
                    P.RoiDraw.Checked += (_, __) => { n.RoiMode = "draw"; if (n.Roi == null) n.Roi = DemoCatalog.DefRoi(n.K); UpdPanelRoi(); View.Redraw(); };
                    inh.Checked += (_, __) => { n.RoiMode = "inherit"; UpdPanelRoi(); View.Redraw(); };
                    basic.Children.Add(Row("Tạo ROI", HStack(P.RoiDraw, inh)));
                    var shapes = HStack();
                    foreach (var (sh, ic, tip) in new[] { ("rect", "roi", "Chữ nhật – kéo trên ảnh để vẽ"), ("circle", "roic", "Tròn – kéo trên ảnh để vẽ") })
                    {
                        var b = IconToggle(ic, tip, (n.Roi?.Shape ?? "rect") == sh);
                        b.Click += (_, __) =>
                        {
                            if (n.RoiMode == "inherit") { b.IsChecked = !b.IsChecked; Toast("Đang ở chế độ Kế thừa – chọn “Vẽ” để vẽ ROI"); return; }
                            foreach (var x in P.Shapes) x.IsChecked = x == b;
                            if (n.Roi != null) { n.Roi.Shape = sh; View.Redraw(); }
                            View.SetTool("roi", sh); P.Msg.Text = "Kéo chuột trên khung ảnh để vẽ ROI"; UpdPanelRoi();
                        };
                        P.Shapes.Add(b); shapes.Children.Add(b);
                    }
                    shapes.Children.Add(IconBtn("fit", "Toàn ảnh", () => { n.RoiMode = "draw"; P.RoiDraw.IsChecked = true; n.Roi = new DRoi(0, 0, DemoFrame.W, DemoFrame.H); UpdPanelRoi(); View.Redraw(); }));
                    basic.Children.Add(Row("Hình dạng", shapes));
                    basic.Children.Add(Row("Vùng loại trừ", HStack(IconBtn("blind", "Vẽ vùng loại trừ", () => Toast("Vẽ vùng loại trừ trên ảnh (demo)")))));
                    var fxOn = n.Params.TryGetValue("Hiệu chỉnh vị trí", out var fo) ? fo == "True" : fx.Count > 0 && !DemoCatalog.HasModel(n.K);
                    var fxCombo = Combo(fx.Count > 0 ? fx : new List<string> { "(chưa có)" }, n.Params.TryGetValue("Nguồn hiệu chỉnh", out var fs) ? fs : null, s => n.Params["Nguồn hiệu chỉnh"] = s);
                    fxCombo.IsEnabled = fx.Count > 0; fxCombo.Margin = new Thickness(6, 0, 0, 0);
                    basic.Children.Add(Row("Hiệu chỉnh vị trí", Fill(Switch(fxOn, b => n.Params["Hiệu chỉnh vị trí"] = b ? "True" : "False"), fxCombo)));
                    P.RoiText = Txt(RoiTxt(n), 11, Muted, mono: true);
                    basic.Children.Add(Row("ROI hiện tại", P.RoiText));
                }
            }
            if (!real) foreach (var f in p.Basic ?? new DField[0]) basic.Children.Add(Field(f, n));
            if (basic.Children.Count == 0) basic.Children.Add(Empty("Công cụ này không có tham số cơ bản."));

            // ---- Mô hình đặc trưng ----
            FrameworkElement model = realModel;
            if (!real && DemoCatalog.HasModel(n.K))
            {
                P.TplRows = new ContentControl();
                var list = new Border
                {
                    BorderBrush = Line, BorderThickness = new Thickness(1), Background = Hex("#1F1F21"), MinHeight = 150,
                    Child = VStack(new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 6, 8, 6), Child = HStack(Btn("Tạo", () => ModelWin(n), small: true, icon: "plus"), new Border { Width = 8 }, Btn("Nạp", () => Toast("Nạp mô hình từ tệp (demo)"), small: true, icon: "open")) }, P.TplRows),
                };
                P.TplImg = new Image { Width = 130, Height = 92, Stretch = Stretch.Uniform };
                var side = VStack(new Border { BorderBrush = Line2, BorderThickness = new Thickness(1), Background = Hex("#111111"), Child = P.TplImg },
                    Btn("Sửa mô hình", () => ModelWin(n), small: true), Btn("Xóa tất cả", () => { n.Tpl = null; RenderTpl(); }, small: true));
                foreach (FrameworkElement c in side.Children) c.Margin = new Thickness(0, 0, 0, 6);
                side.Width = 130;
                var g = new DockPanel { Margin = new Thickness(14, 8, 14, 8) };
                DockPanel.SetDock(side, Dock.Right); side.Margin = new Thickness(10, 0, 0, 0);
                g.Children.Add(side); g.Children.Add(list);
                model = g;
            }

            // ---- Tham số chạy ----
            if (!real)
            {
                foreach (var f in p.Run ?? new DField[0]) run.Children.Add(Field(f, n));
                foreach (var f in DemoCatalog.DefRun) run.Children.Add(Field(f, n));
            }

            // ---- Kết quả ----
            var cks = DemoCatalog.ChecksOf(n.K);
            if (!real && cks.Length > 0)
            {
                res.Children.Add(Section("Kiểm tra kết quả"));
                foreach (var ck in cks)
                {
                    if (!n.Checks.TryGetValue(ck.Key, out var c)) n.Checks[ck.Key] = c = new DCheck { On = false, Min = ck.Min, Max = ck.Max };
                    var g = new Grid { Margin = new Thickness(24, 3, 14, 3), MinHeight = 30 };
                    foreach (var w in new[] { 36.0, -1, 64, 14, 64 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
                    UIElement[] cells =
                    {
                        Switch(c.On, b => c.On = b), Txt(ck.Label, 12, Hex("#BDBDBD")),
                        Input(Fmt(c.Min), s => { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) c.Min = v; }),
                        Txt(" –", 12, Muted),
                        Input(Fmt(c.Max), s => { if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) c.Max = v; }),
                    };
                    for (var i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); }
                    res.Children.Add(g);
                }
            }
            res.Children.Add(Section("Hiển thị lên ảnh"));
            foreach (var (k, l) in new[] { ("shape", "Hình kết quả"), ("center", "Tâm / điểm"), ("pts", "Điểm biên"), ("text", "Nhãn giá trị") })
            {
                var eye = Icon("eye", 16, n.DispOn(k) ? Accent : Hex("#666666")); eye.Cursor = Cursors.Hand; eye.ToolTip = "Bật/tắt hiển thị"; eye.HorizontalAlignment = HorizontalAlignment.Left;
                var host = new Border { Background = Brushes.Transparent, Child = eye, HorizontalAlignment = HorizontalAlignment.Left };
                host.MouseLeftButtonUp += (_, __) => { var on = !n.DispOn(k); n.Disp[k] = on; eye.Brush = on ? Accent : Hex("#666666"); View.Redraw(); };
                res.Children.Add(Row(l, host));
            }
            res.Children.Add(Section("Kết quả gần nhất"));
            P.Res = new ContentControl(); res.Children.Add(P.Res);

            // ---- khung hộp ----
            var tabs = new List<(string L, FrameworkElement C)> { ("Tham số cơ bản", basic) };
            if (model != null) tabs.Add(("Mô hình đặc trưng", model));
            tabs.Add(("Tham số chạy", run)); tabs.Add(("Kết quả", res));
            var pages = new Grid();
            foreach (var (_, c) in tabs) { c.Margin = new Thickness(0, 6, 0, 10); pages.Children.Add(c); c.Visibility = Visibility.Collapsed; }
            tabs[0].C.Visibility = Visibility.Visible;
            var tabBar = new Border
            {
                Height = 32, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1),
                Child = Tabs(tabs.Select(x => x.L).ToList(), 0, i => { for (var j = 0; j < tabs.Count; j++) tabs[j].C.Visibility = j == i ? Visibility.Visible : Visibility.Collapsed; }, 32),
            };

            var close = IconBtn("close", "Đóng (Esc)", () => ClosePanel(false));
            var head = new DockPanel { Height = 32, Background = Hex("#202022"), Cursor = Cursors.SizeAll };
            DockPanel.SetDock(close, Dock.Right); head.Children.Add(close);
            var ttl = HStack(Icon(t.I, 16, t.G.Brush), Txt($"  {n.No} {n.Name}", 13, null, true)); ttl.Margin = new Thickness(12, 0, 0, 0);
            head.Children.Add(ttl);
            P.Msg = Txt("", 12, Muted);
            var cont = Btn("Tiếp tục", null); cont.ToolTip = "Thực thi liên tục với ảnh mới để chỉnh tham số";
            cont.Click += (_, __) => ToggleCont(cont);
            var exec = Btn("Thực thi", () =>
            {
                var r = RunModule(n); RenderPanelRes();
                P.Msg.Inlines.Clear(); P.Msg.Inlines.Add("Thực thi: ");
                P.Msg.Inlines.Add(new System.Windows.Documents.Run(r.Ok ? "OK" : "NG") { Foreground = r.Ok ? Ok : Ng }); P.Msg.Inlines.Add($" · {r.Ms:0.00} ms");
            }, icon: "play", iconBrush: Ok);
            exec.Margin = new Thickness(8, 0, 0, 0);
            var okb = Btn("Xác nhận", () => ClosePanel(true), primary: true); okb.Margin = new Thickness(8, 0, 0, 0);
            var btns = HStack(cont, exec, okb);
            if (real && W.Vm.Registry.TryGet(ToolMap.EngineType(n), out var et) && et.HasVisionProEditor)
            {
                var adv = Btn("Nâng cao…", RealAdvanced, small: true); adv.ToolTip = "Mở editor VisionPro gốc (tham số chưa có trong hộp)"; adv.Margin = new Thickness(0, 0, 8, 0);
                btns.Children.Insert(0, adv);
            }
            // Chỉ xem (khóa / chưa đủ quyền Kỹ sư): vẫn Thực thi / xem kết quả, không sửa tham số
            Border roBar = null;
            if (!EditAllowed)
            {
                pages.IsEnabled = false;
                foreach (var b in btns.Children.OfType<Button>().Where(b => b != cont && b != exec)) b.IsEnabled = false;
                var unlock = Btn(Sol.Locked ? "Mở khóa" : "Đăng nhập…", () =>
                {
                    if (Sol.Locked) ToggleLock();
                    else if (Views.LoginWindow.Ensure(W, "engineer", "Sửa tham số cần quyền Kỹ sư.")) OnSessionChanged();
                }, small: true);
                var rd = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
                DockPanel.SetDock(unlock, Dock.Right); rd.Children.Add(unlock);
                var why = Txt(ReadOnlyReason, 12, Hex("#E0B050")); why.VerticalAlignment = VerticalAlignment.Center; rd.Children.Add(why);
                roBar = new Border { Height = 34, Background = Hex("#2A2620"), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = rd };
            }
            var foot = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
            DockPanel.SetDock(btns, Dock.Right); foot.Children.Add(btns); foot.Children.Add(P.Msg);
            var footB = new Border { Height = 44, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = foot };

            var dock = new DockPanel();
            var accentTop = new Border { Height = 2, Background = Accent };
            DockPanel.SetDock(accentTop, Dock.Top); dock.Children.Add(accentTop);
            DockPanel.SetDock(head, Dock.Top); dock.Children.Add(head);
            DockPanel.SetDock(tabBar, Dock.Top); dock.Children.Add(tabBar);
            if (roBar != null) { DockPanel.SetDock(roBar, Dock.Top); dock.Children.Add(roBar); }
            DockPanel.SetDock(footB, Dock.Bottom); dock.Children.Add(footB);
            dock.Children.Add(Scroll(pages));
            var box = new Border
            {
                Width = 430, Height = Math.Max(300, Math.Min(600, W.FlowArea.ActualHeight - 20)), Background = PanelBg, BorderBrush = Line2, BorderThickness = new Thickness(1), Child = dock,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 10, Opacity = .6, Color = Colors.Black },
            };
            P.Box = box;
            WCanvas.SetLeft(box, _panelPos.X); WCanvas.SetTop(box, _panelPos.Y);
            Point ds = default; Point bs = default; var dragging = false;
            head.MouseLeftButtonDown += (_, e) => { if (e.OriginalSource is DependencyObject d && IsInside(d, close)) return; dragging = true; ds = e.GetPosition(W.PanelLayer); bs = new Point(WCanvas.GetLeft(box), WCanvas.GetTop(box)); head.CaptureMouse(); e.Handled = true; };
            head.MouseMove += (_, e) =>
            {
                if (!dragging) return;
                var q = e.GetPosition(W.PanelLayer);
                _panelPos = new Point(Math.Max(0, Math.Min(W.PanelLayer.ActualWidth - 120, bs.X + q.X - ds.X)), Math.Max(0, Math.Min(W.PanelLayer.ActualHeight - 60, bs.Y + q.Y - ds.Y)));
                WCanvas.SetLeft(box, _panelPos.X); WCanvas.SetTop(box, _panelPos.Y);
            };
            head.MouseLeftButtonUp += (_, __) => { dragging = false; head.ReleaseMouseCapture(); };
            box.PreviewMouseDown += (_, e) => e.Handled = false;
            // Vùng luồng đổi cỡ (thu về cửa sổ, kéo thanh chia): co hộp và kéo vào trong để không mất nút ở đáy
            SizeChangedEventHandler fit = (_, __) =>
            {
                double aw = W.PanelLayer.ActualWidth, ah = W.PanelLayer.ActualHeight;
                if (aw <= 0 || ah <= 0) return;
                box.Width = Math.Min(430, aw - 8); box.Height = Math.Max(Math.Min(300, ah - 8), Math.Min(600, ah - 20));
                WCanvas.SetLeft(box, Math.Max(0, Math.Min(WCanvas.GetLeft(box), aw - box.Width)));
                WCanvas.SetTop(box, Math.Max(0, Math.Min(WCanvas.GetTop(box), ah - box.Height)));
            };
            W.PanelLayer.SizeChanged += fit;
            box.Unloaded += (_, __) => W.PanelLayer.SizeChanged -= fit;
            W.PanelLayer.Children.Add(box);
            RenderPanelRes(); RenderTpl(); View.Redraw();
        }

        private void ToggleCont(Button b)
        {
            var P = _pnl; if (P == null) return;
            if (P.Cont != null) { P.Cont.Stop(); P.Cont = null; b.BorderBrush = Line2; P.Msg.Text = "Đã dừng thực thi liên tục"; return; }
            b.BorderBrush = Accent;
            P.Cont = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            P.Cont.Tick += (_, __) =>
            {
                if (Running || _pnl != P) return;
                Frame = DemoFrame.NewFrame(true);
                foreach (var m in Sol.F.Nodes) { m.Res = null; m.St = DStatus.Idle; }
                var r = RunModule(P.N, advance: true); RenderPanelRes();
                P.Msg.Inlines.Clear(); P.Msg.Inlines.Add($"Khung #{Frame.No}: ");
                P.Msg.Inlines.Add(new System.Windows.Documents.Run(r.Ok ? "OK" : "NG") { Foreground = r.Ok ? Ok : Ng }); P.Msg.Inlines.Add($" · {r.Ms:0.00} ms");
                View.Redraw(); UpdStatus();
            };
            P.Cont.Start();
        }

        public void UpdPanelRoi() { if (_pnl?.RoiText != null) _pnl.RoiText.Text = RoiTxt(_pnl.N); }

        private void RenderPanelRes()
        {
            var P = _pnl; if (P?.Res == null) return;
            var n = P.N;
            if (n.Res == null) { P.Res.Content = Empty("Chưa có kết quả – bấm Thực thi."); return; }
            var t = new Table(new[] { "Tên", "Giá trị", "" }, new[] { "*", "*", "70" });
            t.Grid.RowDefinitions[0].Height = new GridLength(0);
            t.AddRow(new object[] { "Trạng thái module", n.Res.Ok ? "Thành công" : "Không đạt", Badge(n.Res.Ok) }, center: new[] { false, false, true });
            foreach (var r in n.Res.Rows) t.AddRow(new object[] { r.Label, r.Value, Badge(r.Ok) }, center: new[] { false, false, true });
            t.Grid.Margin = new Thickness(14, 0, 14, 0);
            P.Res.Content = t.Grid;
        }

        /// <summary>Ảnh thu nhỏ của vùng mẫu kèm điểm đặc trưng (xanh lá).</summary>
        private ImageSource TplThumb(DRoi r, int w = 260, int h = 184)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Hex("#111111"), null, new Rect(0, 0, w, h));
                if (r != null && r.W > 0 && r.H > 0 && DemoFrame.Image != null)
                {
                    var s = Math.Min((double)w / r.W, (double)h / r.H); double ox = (w - r.W * s) / 2, oy = (h - r.H * s) / 2;
                    dc.PushClip(new RectangleGeometry(new Rect(ox, oy, r.W * s, r.H * s)));
                    dc.DrawImage(DemoFrame.Image, new Rect(ox - r.X * s, oy - r.Y * s, DemoFrame.W * s, DemoFrame.H * s));
                    dc.Pop();
                    var g = Hex("#2ecc71");
                    foreach (var p in DemoFrame.ContourPts(Frame).Where(p => p.X >= r.X && p.Y >= r.Y && p.X <= r.X + r.W && p.Y <= r.Y + r.H))
                        dc.DrawRectangle(g, null, new Rect((p.X - r.X) * s + ox - 1, (p.Y - r.Y) * s + oy - 1, 2, 2));
                }
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(dv); rtb.Freeze();
            return rtb;
        }

        private void RenderTpl()
        {
            var P = _pnl; if (P?.TplRows == null) return;
            var n = P.N;
            P.TplRows.Content = n.Tpl != null
                ? new Border { Background = AccentSoft, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(8, 6, 8, 6), Child = Fill(Icon("check", 14, Ok), Txt($"0   Mẫu 1 · {n.Tpl.W}×{n.Tpl.H}")) }
                : Empty("Chưa có mô hình. Bấm “Tạo”.");
            if (P.TplRows.Content is Border bb && bb.Child is DockPanel dp) dp.Children[0].SetValue(DockPanel.DockProperty, Dock.Right);
            P.TplImg.Source = TplThumb(n.Tpl);
        }

        /// <summary>Đóng hộp tham số: true = xác nhận (lưu, có hoàn tác), false = hủy (khôi phục), null = đóng không đổi gì.</summary>
        public void ClosePanel(bool? apply)
        {
            var P = _pnl; if (P == null) return;
            P.Cont?.Stop();
            CloseReal(apply);
            if (apply == true)
            {
                var after = (Roi: P.N.Roi, Mode: P.N.RoiMode, Checks: P.N.Checks, Disp: P.N.Disp, Params: P.N.Params);
                P.N.Roi = P.Roi0; P.N.RoiMode = P.RoiMode0; P.N.Checks = P.Checks0; P.N.Disp = P.Disp0; P.N.Params = P.Params0;
                PushUndo();
                P.N.Roi = after.Roi; P.N.RoiMode = after.Mode; P.N.Checks = after.Checks; P.N.Disp = after.Disp; P.N.Params = after.Params;
                Toast("Đã lưu tham số " + P.N.Name); Log($"Cập nhật tham số {P.N.Name}");
            }
            else if (apply == false) { P.N.Roi = P.Roi0; P.N.RoiMode = P.RoiMode0; P.N.Checks = P.Checks0; P.N.Disp = P.Disp0; P.N.Params = P.Params0; }
            _pnl = null;
            W.PanelLayer.Children.Remove(P.Box);
            if (View != null) { View.SetTool("pointer"); View.Redraw(); }
            Canvas.InvalidateVisual(); RenderResults();
        }

        // ---------------- cửa sổ Cài đặt mô hình ----------------

        private sealed class TmpRoi : IDRoiHolder { public DRoi Roi { get; set; } public string RoiMode => "draw"; public string RoiName => "Mẫu"; }

        private void ModelWin(DNode n)
        {
            var tmp = new TmpRoi { Roi = (n.Tpl ?? DemoCatalog.DefRoi("pattern")).Clone() };
            var info = Txt("(x, y): (–, –) · Xám: –", 12, Muted);
            var roiT = Txt("", 11, Muted, mono: true);
            void Upd() => roiT.Text = $"X {tmp.Roi.X} Y {tmp.Roi.Y} W {tmp.Roi.W} H {tmp.Roi.H}";
            var toolBtns = new Dictionary<string, ToggleButton>();
            var view = new DemoImageView
            {
                GetRoiNode = () => tmp,
                GetOverlays = () =>
                {
                    var r = tmp.Roi;
                    return new[]
                    {
                        new DShape { T = "pts", C = "ok", Pts = DemoFrame.ContourPts(Frame).Where(p => p.X >= r.X && p.Y >= r.Y && p.X <= r.X + r.W && p.Y <= r.Y + r.H).ToList() },
                        new DShape { T = "cross", C = "ok", X = r.X + r.W / 2.0, Y = r.Y + r.H / 2.0, Size = 12 },
                    };
                },
                OnRoi = Upd,
                OnInfo = (x, y, p) => info.Text = p == null ? "(x, y): (–, –) · Xám: –" : $"(x, y): ({x}, {y}) · Xám: {Math.Round(.299 * p.Value.R + .587 * p.Value.G + .114 * p.Value.B)}",
                OnTool = (t, sh) => { foreach (var kv in toolBtns) kv.Value.IsChecked = kv.Key == t; },
            };
            Upd();
            var bar = HStack(Btn("Ảnh hiện tại", null, small: true), new Border { Width = 4 }, Btn("Ảnh khác", () => Toast("Demo: chức năng này chưa làm"), small: true), Txt("   Lưu ảnh mẫu  ", 12, Muted), Switch(true));
            ((Button)bar.Children[0]).BorderBrush = Accent;
            var tools = HStack();
            foreach (var (id, ic, tip) in new[] { ("pointer", "pointer", "Chọn"), ("roi", "roi", "Vẽ vùng mẫu") })
            {
                var b = IconToggle(ic, tip, id == "pointer"); var idd = id;
                b.Click += (_, __) => view.SetTool(idd); toolBtns[id] = b; tools.Children.Add(b);
            }
            tools.Children.Add(IconBtn("blind", "Tẩy đặc trưng", () => Toast("Demo: chức năng này chưa làm")));
            tools.Children.Add(Sep(18)); tools.Children.Add(IconBtn("fit", "Vừa khung", () => view.Fit()));
            var sub = new DockPanel(); DockPanel.SetDock(tools, Dock.Right); sub.Children.Add(tools); sub.Children.Add(bar);
            var left = new DockPanel();
            var subB = new Border { Height = 30, Background = Hex("#232325"), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 0, 6, 0), Child = sub };
            DockPanel.SetDock(subB, Dock.Top); left.Children.Add(subB);
            var footB = new Border { Height = 22, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(8, 0, 8, 0), Child = info };
            DockPanel.SetDock(footB, Dock.Bottom); left.Children.Add(footB);
            left.Children.Add(new Border { Background = Hex("#141414"), ClipToBounds = true, Child = view });
            var right = VStack(Section("Vùng mẫu"), Row("ROI", roiT, 90, 14), Section("Thiết lập"));
            foreach (var f in new[] { new DField("Chế độ tỷ lệ", "sel", "Tự động", new[] { "Tự động", "Thủ công" }), new DField("Tỷ lệ đặc trưng", "num", 5), new DField("Chế độ ngưỡng", "sel", "Tự động", new[] { "Tự động", "Thủ công" }), new DField("Ngưỡng tương phản", "num", 12), new DField("Độ hạt thô", "num", 4) })
            {
                var row = (Grid)Field(f, new DNode());
                row.ColumnDefinitions[0].Width = new GridLength(120); row.Margin = new Thickness(14, 3, 14, 3);
                right.Children.Add(row);
            }
            right.Children.Add(new TextBlock { Text = "Kéo/đổi kích thước khung ROI để chọn vùng mẫu. Điểm xanh lá là đặc trưng cạnh sẽ được huấn luyện.", Foreground = Muted, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 10, 14, 10), LineHeight = 19 });
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            var lb = new Border { BorderBrush = Line, BorderThickness = new Thickness(0, 0, 1, 0), Child = left };
            g.Children.Add(lb); var rs = Scroll(right); Grid.SetColumn(rs, 1); g.Children.Add(rs);
            Win win = null;
            win = OpenWin(new WinOpts
            {
                Id = "mdl", Title = "Cài đặt mô hình", Icon = "target", W = 1000, H = 620, Body = g,
                Foot = new[] { Btn("Hủy", () => win.Close()), Btn("Xác nhận", () => { n.Tpl = tmp.Roi.Clone(); win.Close(); RenderTpl(); Toast("Đã huấn luyện mô hình"); }, primary: true) },
            });
        }
    }
}
