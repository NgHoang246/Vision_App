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
    // ④ Vùng ảnh (tab Ảnh / Kết quả) và ⑤ vùng kết quả (Kết quả hiện tại / Lịch sử / Trợ giúp).
    public sealed partial class DemoApp
    {
        public DemoImageView View;
        private string _imgTab = "img", _resTab = "cur", _src = "all";
        private TextBlock _imgWho, _resWho, _pxXY, _pxR, _pxG, _pxB, _imgZoom;
        private ComboBox _srcSel;
        private bool _srcBusy;
        private readonly Dictionary<string, ToggleButton> _toolBtns = new Dictionary<string, ToggleButton>();
        private ToggleButton _ovBtn;
        private Border _histBadge;
        private FrameworkElement _imgTabImg;
        private ScrollViewer _imgTabRes;
        private ContentControl _resBody;
        private readonly HashSet<string> _treeClosed = new HashSet<string>();

        private static Border PaneHeader(UIElement left, UIElement right)
        {
            var d = new DockPanel();
            if (right != null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); }
            d.Children.Add(left);
            return new Border { Height = 30, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(4, 0, 8, 0), Child = d };
        }

        private void BuildImageZone()
        {
            var pane = W.ImgPane; pane.Children.Clear();
            _imgWho = Txt("", 12, Muted);
            var head = PaneHeader(Tabs(new[] { "Ảnh", "Kết quả" }, _imgTab == "res" ? 1 : 0, i => { _imgTab = i == 0 ? "img" : "res"; UpdImgTab(); }), _imgWho);
            DockPanel.SetDock(head, Dock.Top); pane.Children.Add(head);

            // --- tab Ảnh ---
            var img = new DockPanel();
            _srcSel = new ComboBox { MaxWidth = 260, MinWidth = 180, ToolTip = "Nguồn hiển thị" };
            _srcSel.SelectionChanged += (_, __) => { if (_srcBusy) return; _src = (_srcSel.SelectedItem as ComboBoxItem)?.Tag as string ?? "all"; View.Redraw(); };
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            ToggleButton Tool(string id, string icon, string tip)
            {
                var b = IconToggle(icon, tip, id == "pointer");
                b.Click += (_, __) =>
                {
                    if (id == "roi" || id == "roic")
                    {
                        var n = MainRoiNode();
                        if (n == null || n.RoiMode == "inherit") { Toast("Chọn một module có ROI (định vị / đo / nhận dạng) để vẽ"); b.IsChecked = false; return; }
                        View.SetTool("roi", id == "roic" ? "circle" : "rect");
                    }
                    else View.SetTool(id);
                };
                _toolBtns[id] = b; tools.Children.Add(b); return b;
            }
            Tool("pointer", "pointer", "Chọn / sửa ROI"); Tool("pan", "hand", "Kéo ảnh"); Tool("roi", "roi", "Vẽ ROI chữ nhật"); Tool("roic", "roic", "Vẽ ROI tròn");
            tools.Children.Add(Sep(18));
            tools.Children.Add(IconBtn("zoomIn", "Phóng to", () => View.ZoomAt(View.ActualWidth / 2, View.ActualHeight / 2, 1.25)));
            tools.Children.Add(IconBtn("zoomOut", "Thu nhỏ", () => View.ZoomAt(View.ActualWidth / 2, View.ActualHeight / 2, .8)));
            tools.Children.Add(IconBtn("one", "Tỷ lệ 1:1", () => View.One()));
            tools.Children.Add(IconBtn("fit", "Vừa khung (double-click ảnh)", () => View.Fit()));
            _ovBtn = IconToggle("eye", "Bật/tắt kết quả trên ảnh", true, on => { View.ShowOv = on; View.Redraw(); });
            tools.Children.Add(_ovBtn);
            var sub = new DockPanel();
            DockPanel.SetDock(tools, Dock.Right); sub.Children.Add(tools);
            sub.Children.Add(new Border { Child = _srcSel, HorizontalAlignment = HorizontalAlignment.Left });
            var subBar = new Border { Height = 30, Background = Hex("#232325"), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(6, 0, 6, 0), Child = sub };
            DockPanel.SetDock(subBar, Dock.Top); img.Children.Add(subBar);

            _pxXY = Txt("–"); _pxR = Txt("–"); _pxG = Txt("–"); _pxB = Txt("–"); _imgZoom = Txt("–");
            var foot = new DockPanel();
            var zoomT = HStack(Txt("Zoom ", 12, Muted), _imgZoom); DockPanel.SetDock(zoomT, Dock.Right); foot.Children.Add(zoomT);
            foot.Children.Add(HStack(Txt("X,Y ", 12, Muted), _pxXY, Txt("     R ", 12, Muted), _pxR, Txt("     G ", 12, Muted), _pxG, Txt("     B ", 12, Muted), _pxB));
            var footB = new Border { Height = 22, Background = Panel2, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(8, 0, 8, 0), Child = foot };
            DockPanel.SetDock(footB, Dock.Bottom); img.Children.Add(footB);

            var wrap = new Grid { Background = Hex("#141414"), ClipToBounds = true };
            View = new DemoImageView
            {
                GetOverlays = MainOverlays,
                GetRoiNode = MainRoiNode,
                OnInfo = (x, y, p) =>
                {
                    _pxXY.Text = p == null ? "–" : $"{x}, {y}"; _pxR.Text = p == null ? "–" : p.Value.R.ToString();
                    _pxG.Text = p == null ? "–" : p.Value.G.ToString(); _pxB.Text = p == null ? "–" : p.Value.B.ToString();
                },
                OnZoom = s => _imgZoom.Text = Math.Round(s * 100) + "%",
                OnTool = (t, sh) => { foreach (var kv in _toolBtns) kv.Value.IsChecked = t == "roi" ? kv.Key == (sh == "circle" ? "roic" : "roi") : kv.Key == t; },
                OnRoi = UpdPanelRoi,
                CanEditRoi = () => EditAllowed,
                OnRoiDone = (n, old) => { if (RealRoiDone(n)) return; var cur = n.Roi; n.Roi = old; PushUndo(); n.Roi = cur; UpdPanelRoi(); },
                GetMasks = PanelMasks,
                OnPolyDone = AddMask,
            };
            wrap.Children.Add(View);
            var res = Txt($"{DemoFrame.W} * {DemoFrame.H}", 12, Hex("#DDDDDD")); res.HorizontalAlignment = HorizontalAlignment.Right; res.VerticalAlignment = VerticalAlignment.Top; res.Margin = new Thickness(0, 6, 8, 0); res.IsHitTestVisible = false;
            _imgSizeText = res;
            wrap.Children.Add(res);
            Button Nav(string icon, string tip, HorizontalAlignment ha, Action a)
            {
                var b = IconBtn(icon, tip, a, 28, 44); b.HorizontalAlignment = ha; b.VerticalAlignment = VerticalAlignment.Center;
                b.Background = new SolidColorBrush(Color.FromArgb(89, 0, 0, 0)); b.Foreground = Hex("#DDDDDD"); b.Opacity = .7;
                b.MouseEnter += (_, __) => b.Opacity = 1; b.MouseLeave += (_, __) => b.Opacity = .7;
                return b;
            }
            wrap.Children.Add(Nav("chevL", "Ảnh trước (lịch sử)", HorizontalAlignment.Left, () => ShowHist(HistIdx == null ? 0 : Math.Min(Hist.Count - 1, HistIdx.Value + 1))));
            wrap.Children.Add(Nav("chevR", "Ảnh sau (lịch sử)", HorizontalAlignment.Right, () => ShowHist(HistIdx == null ? -1 : HistIdx.Value - 1)));
            _histBadge = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(44, 8, 0, 0), Padding = new Thickness(8, 4, 8, 4), Background = new SolidColorBrush(Color.FromArgb(178, 0, 0, 0)), BorderBrush = Accent, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Visibility = Visibility.Collapsed };
            wrap.Children.Add(_histBadge);
            img.Children.Add(wrap);
            _imgTabImg = img;

            // --- tab Kết quả ---
            _imgTabRes = Scroll(null); _imgTabRes.Visibility = Visibility.Collapsed;
            var host = new Grid(); host.Children.Add(img); host.Children.Add(_imgTabRes);
            pane.Children.Add(host);
        }

        private void UpdImgTab()
        {
            _imgTabImg.Visibility = _imgTab == "img" ? Visibility.Visible : Visibility.Collapsed;
            _imgTabRes.Visibility = _imgTab == "res" ? Visibility.Visible : Visibility.Collapsed;
            RenderTree();
        }

        private IDRoiHolder MainRoiNode()
        {
            var n = _pnl?.N ?? Sel;
            if (n != null && _real != null && _real.N == n && _real.Region != null && !_real.Region.FromPort) return new NodeRoi(n); // vùng của tool thật
            return n != null && DemoCatalog.RoiKinds.Contains(n.K) ? new NodeRoi(n) : null;
        }

        public void UpdSrcSel()
        {
            if (_srcSel == null) return;
            _srcBusy = true;
            _srcSel.Items.Clear();
            _srcSel.Items.Add(new ComboBoxItem { Content = "Tất cả kết quả", Tag = "all" });
            _srcSel.Items.Add(new ComboBoxItem { Content = "Module đang chọn", Tag = "sel" });
            foreach (var n in Sol.F.Topo().Where(n => n.K != "cond")) _srcSel.Items.Add(new ComboBoxItem { Content = $"{n.No} {n.Name}", Tag = n.Id });
            var item = _srcSel.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _src) ?? (ComboBoxItem)_srcSel.Items[0];
            _src = (string)item.Tag; _srcSel.SelectedItem = item;
            _srcBusy = false;
        }

        private IEnumerable<DShape> MainOverlays()
        {
            bool Pick(string id) => _src == "all" || (_src == "sel" ? Sel != null && Sel.Id == id : _src == id);
            if (HistIdx != null)
            {
                var h = HistIdx.Value < Hist.Count ? Hist[HistIdx.Value] : null;
                return h == null ? Enumerable.Empty<DShape>() : h.Res.Where(kv => Pick(kv.Key)).SelectMany(kv => kv.Value.Ov);
            }
            return Sol.F.Nodes.Where(n => Pick(n.Id)).SelectMany(NodeOv);
        }

        private void ShowHist(int i)
        {
            if (Hist.Count == 0) { Toast("Chưa có lịch sử chạy"); return; }
            if (i < 0 || i >= Hist.Count) { HistIdx = null; DemoFrame.SetPose(Frame); UpdImage(); }
            else { HistIdx = i; DemoFrame.SetPose(Hist[i].Pose); DemoFrame.Real = Hist[i].Img; FitIfResized(); }
            UpdHistBadge(); View.Redraw();
            if (_resTab == "hist") RenderResults();
        }

        private void UpdHistBadge()
        {
            if (_histBadge == null) return;
            if (HistIdx == null) { _histBadge.Visibility = Visibility.Collapsed; return; }
            var h = Hist[HistIdx.Value];
            _histBadge.Visibility = Visibility.Visible;
            _histBadge.Child = HStack(Txt($"Lịch sử: lần {h.No} · {h.Time.Substring(11, 8)} · "), Badge(h.Ok), new Border { Width = 8 }, Btn("Trực tiếp", () => ShowHist(-1), small: true));
        }

        /// <summary>Tab "Kết quả" của vùng ảnh: kết quả mọi module + cột liên kết biến toàn cục.</summary>
        public void RenderTree()
        {
            if (_imgTab != "res" || _imgTabRes == null) return;
            var t = new Table(new[] { "Tên tham số", "Kết quả hiện tại", "Biến toàn cục" }, new[] { "*", "*", "150" });
            foreach (var n in Sol.F.Topo())
            {
                var open = !_treeClosed.Contains(n.Id);
                var nn = n;
                t.AddRow(new object[] { Txt($"{(open ? "▾" : "▸")} {n.No} {n.Name}", 12, null, true), n.Res != null ? Badge(n.Res.Ok) : (object)Txt("Chưa chạy", 12, Muted), "" },
                    () => { if (!_treeClosed.Remove(nn.Id)) _treeClosed.Add(nn.Id); RenderTree(); }, Hex("#28282B"));
                if (!open) continue;
                var rows = new List<(string L, string V)> { ("Trạng thái module", n.Res == null ? "—" : n.Res.Ok ? "1" : "0") };
                if (n.Res != null) rows.AddRange(n.Res.Rows.Select(r => (r.Label, r.Value)));
                foreach (var r in rows)
                {
                    n.Bind.TryGetValue(r.L, out var b);
                    var lnk = HStack(Icon("link", 14, b != null ? Accent : Muted), Txt(b != null ? " " + b : "", 12, Accent));
                    lnk.Tag = "hit"; lnk.Cursor = Cursors.Hand; lnk.Background = Brushes.Transparent;
                    var label = r.L;
                    lnk.MouseLeftButtonUp += (_, __) => LinkMenu(nn, label);
                    var name = Txt(r.L); name.Margin = new Thickness(18, 0, 0, 0);
                    t.AddRow(new object[] { HStack(new Border { Width = 18 }, Txt(r.L)), r.V, lnk });
                }
            }
            _imgTabRes.Content = t.Grid;
        }

        private void LinkMenu(DNode n, string label)
        {
            var items = new List<MI> { new MI { Hd = $"Liên kết “{label}” tới biến toàn cục" } };
            foreach (var g in Sol.Gvars)
            {
                var gg = g;
                items.Add(new MI { T = $"{g.Name}  ({g.Type})", Icon = n.Bind.TryGetValue(label, out var cur) && cur == g.Name ? "check" : "var", Fn = () => { n.Bind[label] = gg.Name; ApplyBindings(n); RenderTree(); Toast($"Đã liên kết {label} → {gg.Name}"); } });
            }
            items.Add(MI.S);
            items.Add(new MI { T = "Bỏ liên kết", Icon = "close", Dis = !n.Bind.ContainsKey(label), Fn = () => { n.Bind.Remove(label); RenderTree(); } });
            items.Add(new MI { T = "Quản lý biến toàn cục…", Icon = "gear", Fn = GvarWin });
            ShowMenu(items);
        }

        // ---------------- ⑤ vùng kết quả ----------------

        private void BuildResultsZone()
        {
            var pane = W.ResPane; pane.Children.Clear();
            _resWho = Txt("", 12, Muted);
            var idx = _resTab == "hist" ? 1 : _resTab == "help" ? 2 : 0;
            var head = PaneHeader(Tabs(new[] { "Kết quả hiện tại", "Lịch sử", "Trợ giúp" }, idx, i => { _resTab = i == 1 ? "hist" : i == 2 ? "help" : "cur"; RenderResults(); }), _resWho);
            DockPanel.SetDock(head, Dock.Top); pane.Children.Add(head);
            _resBody = new ContentControl(); pane.Children.Add(_resBody);
            if (Sol != null) RenderResults();
        }

        public void RenderResults()
        {
            if (_resBody == null || Sol == null) return;
            var n = Sel; var fl = Sol.F;
            if (_resTab == "help")
            {
                var t = n != null ? DemoCatalog.Tool[n.K] : null;
                _resWho.Text = t?.N ?? "";
                StackPanel body;
                if (t != null)
                {
                    DemoCatalog.Help.TryGetValue(n.K, out var h);
                    if (h == null) DemoCatalog.Help.TryGetValue(DemoCatalog.Base(n.K), out h);
                    body = VStack(HStack(Icon(t.I, 18, t.G.Brush), Txt("  " + t.N, 14, Brushes.White, true)), Txt("Nhóm: " + t.G.Name, 12, Muted),
                        Txt(h ?? t.G.Desc, 12, null, wrap: true), Txt("Double-click module để mở tham số. Tab “Kết quả” trong hộp tham số dùng để bật kiểm tra dung sai và chọn phần hiển thị lên ảnh.", 12, Muted, wrap: true));
                }
                else
                    body = VStack(Txt("Hướng dẫn nhanh", 14, Brushes.White, true),
                        Txt("1. Rê chuột vào nhóm công cụ bên trái, kéo công cụ thả vào khu vực luồng (thả ngay dưới module khác sẽ tự nối). Click nhóm để ghim bảng công cụ.\n2. Kéo từ chấm dưới của module sang module khác để nối.\n3. Double-click module để chỉnh tham số, vẽ ROI trực tiếp trên khung ảnh.\n4. F5 chạy một lần, F6 chạy liên tục, Esc dừng.", 12, null, wrap: true),
                        Txt("Chọn một module để xem mô tả công cụ.", 12, Muted));
                foreach (FrameworkElement c in body.Children) c.Margin = new Thickness(0, 0, 0, 8);
                body.Margin = new Thickness(16, 12, 16, 12);
                _resBody.Content = Scroll(body);
                return;
            }
            if (_resTab == "hist")
            {
                _resWho.Text = n != null ? $"{n.No} {n.Name}" : fl.Name;
                var list = Hist.Where(h => h.Flow == fl.Id).ToList();
                if (list.Count == 0) { _resBody.Content = Empty("Chưa có lịch sử. Nhấn Chạy một lần (F5)."); return; }
                var t = new Table(new[] { "Lần chạy", "Thời gian", "Kết quả", "Dữ liệu module" }, new[] { "80", "190", "84", "*" }, new[] { false, false, true, false });
                foreach (var h in list)
                {
                    var i = Hist.IndexOf(h);
                    (bool Ok, List<DRow> Rows, List<DShape> Ov) r = default; var has = n != null && h.Res.TryGetValue(n.Id, out r);
                    var data = n != null ? (has ? string.Join(" · ", r.Rows.Take(4).Select(x => $"{x.Label}: {x.Value}")) : "—")
                                         : string.Join(", ", h.Res.Where(kv => !kv.Value.Ok).Select(kv => fl.Node(kv.Key)?.Name)) is string s && s.Length > 0 ? s : "Tất cả OK";
                    t.AddRow(new object[] { h.No.ToString(), h.Time, Badge(n != null ? (has ? r.Ok : (bool?)null) : h.Ok), data }, () => ShowHist(i), HistIdx == i ? AccentSoft : null, center: new[] { false, false, true, false });
                }
                _resBody.Content = Scroll(t.Grid);
                return;
            }
            if (n == null)
            {
                _resWho.Text = fl.LastMs != null ? $"{fl.Name} · {fl.LastMs:0.00} ms" : fl.Name;
                var order = fl.Topo();
                if (order.Count == 0) { _resBody.Content = Empty("Luồng trống."); return; }
                var t = new Table(new[] { "Tên", "Giá trị", "Trạng thái" }, new[] { "*", "2*", "84" }, new[] { false, false, true });
                foreach (var m in order)
                {
                    var mm = m;
                    var val = m.Res != null ? (object)$"{(m.Res.Rows.Count > 0 ? m.Res.Rows[0].Label + ": " + m.Res.Rows[0].Value : "")} · {m.Res.Ms:0.00} ms" : Txt("Chưa chạy", 12, Muted);
                    t.AddRow(new object[] { $"{m.No} {m.Name}", val, Badge(m.Res?.Ok) }, () => { Select(mm); Canvas.CenterOn(mm); }, center: new[] { false, false, true });
                }
                _resBody.Content = Scroll(t.Grid);
                return;
            }
            _resWho.Text = $"{n.No} {n.Name}";
            if (n.Res == null) { _resBody.Content = Empty($"{n.Name} chưa chạy. Nhấn Chạy một lần (F5) hoặc Thực thi trong hộp tham số."); return; }
            var tb = new Table(new[] { "Tên", "Giá trị", "Trạng thái" }, new[] { "*", "*", "84" }, new[] { false, false, true });
            tb.AddRow(new object[] { "Trạng thái module", n.Res.Ok ? "Thành công" : "Không đạt", Badge(n.Res.Ok) }, center: new[] { false, false, true });
            foreach (var r in n.Res.Rows)
            {
                var v = n.Bind.TryGetValue(r.Label, out var b) ? (object)HStack(Txt(r.Value), Txt("  → " + b, 12, Accent)) : r.Value;
                tb.AddRow(new object[] { r.Label, v, Badge(r.Ok) }, center: new[] { false, false, true });
            }
            tb.AddRow(new object[] { "Thời gian chạy (ms)", n.Res.Ms.ToString("0.000"), Badge(null) }, center: new[] { false, false, true });
            _resBody.Content = Scroll(tb.Grid);
        }
    }
}
