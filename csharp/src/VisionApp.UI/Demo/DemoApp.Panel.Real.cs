using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Settings;
using VisionApp.Flow.Vm;
using VisionApp.UI.Demo.Bridge;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Hộp tham số cho module có engine thật: đọc / ghi thẳng vào tool (ToolSettings) và FlowNode của luồng.
    public sealed partial class DemoApp
    {
        private sealed class RealPnl
        {
            public DNode N;
            public FlowDocument Doc;
            public FlowNode Fn;
            public NodeType Type;
            public ToolSettings S;
            /// <summary>Vùng đang sửa trên khung ảnh.</summary>
            public ToolRegion Region;
            public List<(ToolField F, object V)> Fields0 = new List<(ToolField, object)>();
            public List<(ToolRegion R, RoiGeometry G)> Regions0 = new List<(ToolRegion, RoiGeometry)>();
            public Dictionary<string, string> Params0;
            public Dictionary<string, OutputCheck> Checks0;
            public DispatcherTimer Rerun;
            public ContentControl RegionBox;
            public TextBlock Status;
        }
        private RealPnl _real;

        private bool IsRealModule(DNode n) => Bridge != null && ToolMap.IsReal(n.K);

        /// <summary>Dựng các tab của hộp tham số cho module thật. Trả về tab Mô hình đặc trưng (null nếu tool không có thao tác train).</summary>
        private FrameworkElement BuildRealPanel(DNode n, StackPanel basic, StackPanel run, StackPanel res)
        {
            var fl = Sol.F; var reg = W.Vm.Registry;
            RunModule(n); // chạy module + các module phía trên trên ảnh đang xem → có ảnh vào cho ToolSettings / ROI
            var doc = Bridge.ToDocument(fl);
            var fn = doc.Find(n.Id);
            if (fn == null || !reg.TryGet(fn.Type, out var type)) { basic.Children.Add(Empty("Không tìm thấy module trong luồng.")); return null; }
            IDictionary<string, object> inputs = null;
            if (Eng.Last.TryGetValue(fl.Id, out var lastRun)) inputs = FlowEngine.InputsOf(reg, doc, fn, lastRun.Results);
            ToolSettings s = null;
            if (AppServices.ToolSettings != null)
                try { s = AppServices.ToolSettings(doc, fn, inputs); } catch (Exception ex) { Toast("Không đọc được cấu hình tool: " + ex.Message); }

            var R = new RealPnl
            {
                N = n, Doc = doc, Fn = fn, Type = type, S = s,
                Params0 = new Dictionary<string, string>(fn.Params),
                Checks0 = fn.Checks.ToDictionary(kv => kv.Key, kv => new OutputCheck { On = kv.Value.On, Min = kv.Value.Min, Max = kv.Value.Max }),
            };
            if (s != null)
            {
                foreach (var f in s.Fields) { try { R.Fields0.Add((f, f.Get())); } catch { } }
                foreach (var r in s.Regions) { try { R.Regions0.Add((r, r.Get()?.Clone())); } catch { } }
            }
            _real = R;

            // ---- Đầu vào (kiểu VisionMaster: chọn module phía trên) ----
            var ins = type.Inputs.Where(p => p.Type != PortType.Flow).ToList();
            if (ins.Count > 0)
            {
                basic.Children.Add(Section("Đầu vào"));
                foreach (var p in ins) basic.Children.Add(Row(p.Label, InputChoice(R, p)));
            }

            // ---- Nguồn ảnh (Image Source của VisionMaster): Camera → chọn camera; Ảnh cục bộ → một file / thư mục ----
            var local = n.K == "camera" && fn.Type == "imagefile";
            if (n.K == "camera")
            {
                basic.Children.Add(Section("Nguồn ảnh"));
                var srcOpts = new[] { ToolMap.SrcCamera, ToolMap.SrcLocal };
                basic.Children.Add(Row(ToolMap.SrcParam, Combo(srcOpts, local ? ToolMap.SrcLocal : ToolMap.SrcCamera, v => SwitchImageSource(n, v))));
                if (!local)
                {
                    foreach (var f in (DemoCatalog.ParamsOf("camera").Basic ?? new DField[0]).Where(f => f.Label == ToolMap.CamParam))
                        basic.Children.Add(Field(f, n));
                }
                else
                {
                    var mode = type.Params.First(p => p.Id == "src");
                    basic.Children.Add(Row("Kiểu", SpecField(R, mode)));
                    basic.Children.Add(Row(fn.Params.TryGetValue("src", out var sm) && sm == ImageFileNode.SrcFolder ? "Thư mục ảnh" : "File ảnh", SpecField(R, type.Params.First(p => p.Id == "path"))));
                    basic.Children.Add(Row("", Mut(LocalImageInfo(fn), 11, true)));
                }
            }

            // ---- Tham số engine (tiêu chí của app, đường dẫn…) ----
            var specs = type.Params.Where(p => !p.ToolOwned && p.Id != "cam" && !(local && (p.Id == "src" || p.Id == "path"))
                                               && !(s != null && s.Fields.Any(f => f.Id == p.Id))).ToList();
            if (specs.Count > 0)
            {
                basic.Children.Add(Section(s != null ? "Tiêu chí" : "Tham số"));
                foreach (var p in specs) basic.Children.Add(Row(p.Label + (p.Unit != null ? $" ({p.Unit})" : ""), SpecField(R, p)));
            }

            // ---- Tham số tool ----
            if (s != null)
            {
                R.Status = Mut(s.Status?.Invoke() ?? "", 11, true);
                var basicFields = s.Fields.Where(f => !f.Advanced).ToList();
                if (basicFields.Count > 0)
                {
                    basic.Children.Add(Section("Tham số tool"));
                    foreach (var f in basicFields) basic.Children.Add(Row(f.Label + (f.Unit != null ? $" ({f.Unit})" : ""), ToolFieldUi(R, f)));
                }
                if (s.Regions.Count > 0)
                {
                    basic.Children.Add(Section("Vùng ROI"));
                    R.RegionBox = new ContentControl();
                    basic.Children.Add(R.RegionBox);
                    R.Region = s.Regions.FirstOrDefault(r => !r.FromPort && r.Id != "train") ?? s.Regions.FirstOrDefault();
                    RenderRegions();
                }
                if (SupportsMask(fn)) basic.Children.Add(Row("Vùng loại trừ", MaskRow()));
                basic.Children.Add(new Border { Margin = new Thickness(24, 6, 14, 0), Child = R.Status });

                foreach (var f in s.Fields.Where(f => f.Advanced))
                    run.Children.Add(Row(f.Label + (f.Unit != null ? $" ({f.Unit})" : ""), ToolFieldUi(R, f)));
            }
            if (basic.Children.Count == 0) basic.Children.Add(Empty("Module này không có tham số."));
            foreach (var f in DemoCatalog.DefRun.Where(f => f.Label == "Bật module")) run.Children.Add(Field(f, n));
            if (run.Children.Count == 0) run.Children.Add(Empty("Không có tham số chạy."));

            // ---- Kiểm tra kết quả (min / max theo cổng ra) ----
            var outs = type.Outputs.Where(o => o.Type == PortType.Number || o.Type == PortType.Bool || o.Type == PortType.List).ToList();
            if (outs.Count > 0)
            {
                res.Children.Add(Section("Kiểm tra kết quả"));
                foreach (var o in outs) res.Children.Add(CheckRow(R, o));
            }

            // ---- Mô hình đặc trưng (Train) ----
            if (s == null || s.Actions.Count == 0) return null;
            var model = new StackPanel { Margin = new Thickness(0, 6, 0, 10) };
            var train = s.Regions.FirstOrDefault(r => r.Id == "train");
            if (train != null)
                model.Children.Add(Row("Vùng mẫu", Fill(Btn("Sửa trên ảnh", () => { R.Region = train; SyncRoiFromRegion(); RenderRegions(); }, small: true), Mut("  kéo vùng bao chi tiết", 11))));
            foreach (var a in s.Actions)
            {
                var act = a;
                Button b = null;
                b = Btn(a.Label, async () =>
                {
                    string file = null;
                    if (act.FileFilter != null)
                    {
                        // Nạp / xuất mô hình: hỏi tệp trước
                        Microsoft.Win32.FileDialog dlg = act.SaveFile
                            ? (Microsoft.Win32.FileDialog)new Microsoft.Win32.SaveFileDialog { Filter = act.FileFilter, FileName = R.N.Name + ".vpp" }
                            : new Microsoft.Win32.OpenFileDialog { Filter = act.FileFilter };
                        if (dlg.ShowDialog() != true) return;
                        file = dlg.FileName;
                    }
                    // Train / hiệu chuẩn trên ảnh lớn mất vài giây: chạy ở luồng nền, giao diện vẫn dùng được, nút khóa tới khi xong
                    b.IsEnabled = false;
                    if (_pnl?.Msg != null) _pnl.Msg.Text = act.Label.TrimEnd('…') + "…";
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var msg = await System.Threading.Tasks.Task.Run(() =>
                    {
                        lock (EngineLock)
                        {
                            try { return file != null ? act.RunFile(file) : act.Run(); }
                            catch (Exception ex) { return act.Label.TrimEnd('…') + ": " + ex.Message; }
                        }
                    });
                    b.IsEnabled = true;
                    if (_real != R) return;
                    R.S.Save?.Invoke();
                    msg += $" · {sw.Elapsed.TotalSeconds:0.0} s";
                    Toast(msg);
                    if (_pnl?.Msg != null) _pnl.Msg.Text = msg;
                    RealRerun(now: true);
                }, primary: act.FileFilter == null, icon: act.FileFilter == null ? "play" : act.SaveFile ? "export" : "import");
                b.ToolTip = a.Tip;
                model.Children.Add(Row("", b));
            }
            model.Children.Add(new Border { Margin = new Thickness(24, 8, 14, 0), Child = Mut(s.Status?.Invoke() ?? "", 11, true) });
            return model;
        }

        // ---------------- trường ----------------

        private UIElement InputChoice(RealPnl R, PortSpec p)
        {
            var sources = VmFlow.Sources(R.Doc, W.Vm.Registry, R.Fn.Id, p.Id);
            var auto = "Tự động" + (sources.Count > 0 && (!p.Optional || p.Type == PortType.Pose) ? " · " + sources[0] : "");
            var none = "Không nối";
            var opts = new List<string> { auto };
            opts.AddRange(sources.Select(x => x.ToString()));
            opts.Add(none);
            R.Fn.Params.TryGetValue(VmFlow.ChoiceKey(p.Id), out var cur);
            var curLabel = cur == VmFlow.None ? none : sources.FirstOrDefault(x => x.Value == cur)?.ToString() ?? auto;
            return Combo(opts, curLabel, sel =>
            {
                if (sel == auto) R.Fn.Params.Remove(VmFlow.ChoiceKey(p.Id));
                else if (sel == none) R.Fn.Params[VmFlow.ChoiceKey(p.Id)] = VmFlow.None;
                else { var src = sources.FirstOrDefault(x => x.ToString() == sel); if (src != null) R.Fn.Params[VmFlow.ChoiceKey(p.Id)] = src.Value; }
                VmFlow.AutoLink(R.Doc, W.Vm.Registry, R.Fn.Id);
                RealRerun();
            });
        }

        /// <summary>Đổi Nguồn ảnh (Camera / Ảnh cục bộ): đổi loại node rồi dựng lại hộp tham số ngay để hiện đúng ô của nguồn mới.</summary>
        private void SwitchImageSource(DNode n, string src)
        {
            var cur = n.Params.TryGetValue(ToolMap.SrcParam, out var c) ? c : ToolMap.SrcCamera;
            if (cur == src) return;
            PushUndo();
            n.Params[ToolMap.SrcParam] = src;
            W.Dispatcher.BeginInvoke(new Action(() => { ClosePanel(null); OpenPanel(n); }));
        }

        /// <summary>Dòng thông tin dưới đường dẫn: số ảnh trong thư mục / file có tồn tại không.</summary>
        private static string LocalImageInfo(FlowNode fn)
        {
            var path = (fn.Params.TryGetValue("path", out var p) ? p : "").Trim().Trim('"');
            var folder = fn.Params.TryGetValue("src", out var s) && s == ImageFileNode.SrcFolder;
            if (path.Length == 0) return "Chọn một ảnh (nút ảnh) hoặc một thư mục ảnh (nút thư mục)";
            try
            {
                if (folder)
                    return System.IO.Directory.Exists(path) ? $"{ImageFileNode.ListImages(path).Count} ảnh (.bmp .png .jpg .tif .idb .cdb) · Chạy 1 lần giữ ảnh đang xem, Chạy liên tục sang ảnh kế tiếp" : "Không có thư mục này";
                return System.IO.File.Exists(path) ? "" : "Không có file này";
            }
            catch (Exception ex) { return ex.Message; }
        }

        private UIElement SpecField(RealPnl R, ParamSpec p)
        {
            var cur = R.Fn.Params.TryGetValue(p.Id, out var v) ? v : p.Default;
            // Kiểu / đường dẫn của Ảnh cục bộ: dựng lại hộp để nhãn + số ảnh cập nhật
            void Set(string x)
            {
                R.Fn.Params[p.Id] = x; RealRerun();
                if (R.Fn.Type == "imagefile" && p.Id == "src") W.Dispatcher.BeginInvoke(new Action(() => { var n = R.N; ClosePanel(null); OpenPanel(n); }));
            }
            if (p.Kind == ParamKind.Choice) return Combo(p.Options, cur, Set);
            var box = Input(cur, Set);
            if (string.IsNullOrEmpty(p.Browse)) return box;
            if (p.Browse == "image" && R.Fn.Type == "imagefile")
            {
                // Ảnh cục bộ: chọn một ảnh hoặc cả thư mục — chọn kiểu nào thì đổi Kiểu theo đó
                var imgFilter = "Ảnh (*.bmp;*.png;*.jpg;*.tif;*.idb;*.cdb)|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.idb;*.cdb|Tất cả|*.*";
                var one = IconBtn("image", "Chọn một ảnh", () =>
                {
                    var f = new Microsoft.Win32.OpenFileDialog { Filter = imgFilter, Title = "Chọn ảnh" };
                    if (f.ShowDialog(W) != true) return;
                    R.Fn.Params["src"] = ImageFileNode.SrcFile; R.Fn.Params[p.Id] = f.FileName; RealRerun(); Reopen(R);
                });
                var dir = IconBtn("open", "Chọn thư mục ảnh (mỗi lần chạy liên tục lấy ảnh kế tiếp)", () =>
                {
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Thư mục ảnh", SelectedPath = box.Text ?? "" })
                    {
                        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                        R.Fn.Params["src"] = ImageFileNode.SrcFolder; R.Fn.Params[p.Id] = dlg.SelectedPath; RealRerun(); Reopen(R);
                    }
                });
                return Fill(HStack(one, dir), box);
            }
            var b = IconBtn("open", "Chọn…", () =>
            {
                var folder = p.Browse == "folder" || (p.Browse == "image" && R.Fn.Params.TryGetValue("src", out var src) && src == ImageFileNode.SrcFolder);
                if (folder)
                {
                    using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = p.Label, SelectedPath = box.Text ?? "" })
                        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { box.Text = dlg.SelectedPath; Reopen(R); }
                    return;
                }
                var filter = p.Browse == "image" ? "Ảnh (*.bmp;*.png;*.jpg;*.tif;*.idb;*.cdb)|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.idb;*.cdb|Tất cả|*.*"
                           : p.Browse.StartsWith("file:") ? p.Browse.Substring(5) + "|Tất cả|*.*" : "Tất cả|*.*";
                var f = new Microsoft.Win32.OpenFileDialog { Filter = filter, Title = p.Label };
                if (f.ShowDialog(W) == true) { box.Text = f.FileName; Reopen(R); }
            });
            return Fill(b, box);
        }

        private UIElement ToolFieldUi(RealPnl R, ToolField f)
        {
            object cur = null;
            try { cur = f.Get(); } catch { }
            void Set(object x)
            {
                try { f.Set(x); } catch (Exception ex) { Toast(f.Label + ": " + ex.Message); }
                RealChanged();
            }
            UIElement c;
            switch (f.Kind)
            {
                case FieldKind.Bool: c = Switch(cur is bool b && b, x => Set(x)); break;
                case FieldKind.Choice: c = Combo(f.Options, cur as string, x => { if (x != null) Set(x); }); break;
                case FieldKind.Text: c = Input(cur as string ?? "", x => Set(x)); break;
                default:
                {
                    var d = cur == null ? 0 : Convert.ToDouble(cur, CultureInfo.InvariantCulture);
                    if (f.HasRange && (f.Max - f.Min) / f.Step <= 2000) c = DemoUi.Range(f.Min, f.Max, f.Step, d, x => Set(x));
                    else c = Input(Fmt(d), x => { if (double.TryParse((x ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) Set(v); });
                    break;
                }
            }
            if (c is FrameworkElement fe && f.Tip != null) fe.ToolTip = f.Tip;
            return c;
        }

        private UIElement CheckRow(RealPnl R, PortSpec o)
        {
            if (!R.Fn.Checks.TryGetValue(o.Id, out var c)) c = new OutputCheck { On = false, Min = 0, Max = o.Type == PortType.Bool ? 1 : 100 };
            void Store() { R.Fn.Checks[o.Id] = c; RealRerun(); }
            var g = new Grid { Margin = new Thickness(24, 3, 14, 3), MinHeight = 30 };
            foreach (var w in new[] { 36.0, -1, 64, 14, 64 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) });
            UIElement[] cells =
            {
                Switch(c.On, b => { c.On = b; Store(); }), Txt(o.Label, 12, Hex("#BDBDBD")),
                Input(Fmt(c.Min), x => { if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { c.Min = v; Store(); } }),
                Txt(" –", 12, Muted),
                Input(Fmt(c.Max), x => { if (double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) { c.Max = v; Store(); } }),
            };
            for (var i = 0; i < cells.Length; i++) { Grid.SetColumn(cells[i], i); g.Children.Add(cells[i]); }
            return g;
        }

        // ---------------- vùng ROI ----------------

        private static string ShapeLabel(RoiShape s) => s == RoiShape.Circle ? "Tròn" : s == RoiShape.Rectangle ? "Chữ nhật" : "Toàn ảnh";

        private void RenderRegions()
        {
            var R = _real; if (R?.RegionBox == null || R.S == null) return;
            var list = new StackPanel();
            foreach (var reg in R.S.Regions)
            {
                var r = reg;
                RoiGeometry g = null;
                try { g = r.Get(); } catch { }
                var on = r == R.Region;
                var pick = new RadioButton { IsChecked = on, GroupName = "realroi" + R.N.Id, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0), IsEnabled = !r.FromPort, ToolTip = "Sửa vùng này trên khung ảnh" };
                pick.Checked += (_, __) => { R.Region = r; SyncRoiFromRegion(); RenderRegions(); };
                UIElement name = r.Rename != null ? (UIElement)Input(r.Label, v => { r.Rename(v); RealChanged(); }, 110) : Txt(r.Label, 12, null, on);
                var row = new DockPanel { Margin = new Thickness(24, 3, 14, 3) };
                var right = HStack();
                if (!r.FromPort && r.Shapes.Count > 1)
                    right.Children.Add(Combo(r.Shapes.Select(ShapeLabel), ShapeLabel(g?.Shape ?? RoiShape.Whole), sel =>
                    {
                        var shape = r.Shapes.FirstOrDefault(x => ShapeLabel(x) == sel);
                        if (g != null && shape == g.Shape) return;
                        r.Set(RoiGeometry.Default(shape, DemoFrame.W, DemoFrame.H));
                        R.Region = r; SyncRoiFromRegion(); RealChanged(); RenderRegions();
                    }, 92));
                if (g != null && g.Shape == RoiShape.Rectangle && !r.FromPort)
                {
                    var ang = Input(Fmt(Math.Round(g.Angle * 180 / Math.PI, 2)), v =>
                    {
                        if (!double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var deg)) return;
                        var cur = r.Get(); if (cur == null || cur.Shape != RoiShape.Rectangle) return;
                        cur.Angle = deg * Math.PI / 180; r.Set(cur); SyncRoiFromRegion(); RealChanged();
                    }, 48);
                    ang.ToolTip = "Góc xoay (°)"; ang.Margin = new Thickness(6, 0, 0, 0);
                    right.Children.Add(ang); right.Children.Add(Mut("°", 11));
                }
                if (r.Remove != null) right.Children.Add(IconBtn("close", "Xóa vùng", () => { r.Remove(); if (R.Region == r) R.Region = R.S.Regions.FirstOrDefault(); SyncRoiFromRegion(); RealChanged(); RenderRegions(); }));
                DockPanel.SetDock(right, Dock.Right); row.Children.Add(right);
                var info = g == null ? "Kiểu vùng khác (sửa bằng Nâng cao)" : g.Shape == RoiShape.Whole ? "Toàn ảnh"
                         : g.Shape == RoiShape.Circle ? $"R {g.R:0.#}" : $"{g.W:0}×{g.H:0}";
                row.Children.Add(HStack(pick, name, Mut("  " + info + (r.FromPort ? " · từ cổng ROI" : ""), 11)));
                list.Children.Add(row);
            }
            if (R.S.AddRegion != null)
                list.Children.Add(new Border
                {
                    Margin = new Thickness(24, 4, 14, 2), HorizontalAlignment = HorizontalAlignment.Left,
                    Child = Btn("Thêm vùng", () => { var added = R.S.AddRegion(); R.Region = added; SyncRoiFromRegion(); RealChanged(); RenderRegions(); }, small: true, icon: "plus"),
                });
            list.Children.Add(new Border { Margin = new Thickness(24, 2, 14, 2), Child = Mut("Chọn vùng rồi kéo / đổi cỡ trên khung ảnh; xoay bằng tay nắm tròn phía trên ROI (Shift: bước 15°) hoặc nhập ở ô °", 11, true) });
            R.RegionBox.Content = list;
            SyncRoiFromRegion();
        }

        /// <summary>Vùng đang chọn → ROI hiển thị / kéo trên khung ảnh (chữ nhật bao nếu có xoay).</summary>
        private void SyncRoiFromRegion()
        {
            var R = _real; if (R == null) return;
            RoiGeometry g = null;
            try { g = R.Region?.Get(); } catch { }
            var n = R.N;
            if (g == null || g.Shape == RoiShape.Whole) { n.Roi = null; n.RoiMode = "draw"; View?.Redraw(); UpdPanelRoi(); return; }
            n.RoiMode = "draw";
            if (g.Shape == RoiShape.Circle) n.Roi = new DRoi((int)Math.Round(g.CX - g.R), (int)Math.Round(g.CY - g.R), (int)Math.Round(2 * g.R), (int)Math.Round(2 * g.R), "circle");
            else n.Roi = new DRoi((int)Math.Round(g.CX - g.W / 2), (int)Math.Round(g.CY - g.H / 2), (int)Math.Round(g.W), (int)Math.Round(g.H)) { A = Math.Round(g.Angle * 180 / Math.PI, 2) };
            View?.Redraw(); UpdPanelRoi();
        }

        // ---------------- vùng loại trừ (đa giác) ----------------

        /// <summary>Tool có mặt nạ ảnh trong VisionPro (khớp mẫu PatMax, Blob và các module dùng Blob, Histogram).</summary>
        private static bool SupportsMask(FlowNode fn) => fn != null && new[] { "patmax", "blob", "rect", "quad", "peak", "histogram" }.Contains(fn.Type);

        private IEnumerable<IList<Point>> PanelMasks()
        {
            var R = _real; if (R == null || !SupportsMask(R.Fn)) return Enumerable.Empty<IList<Point>>();
            return MaskList.Read(R.Fn).Select(p => (IList<Point>)Enumerable.Range(0, p.Length / 2).Select(i => new Point(p[2 * i], p[2 * i + 1])).ToList());
        }

        private void AddMask(List<Point> pts)
        {
            var R = _real; if (R == null || !SupportsMask(R.Fn)) return;
            var list = MaskList.Read(R.Fn);
            list.Add(pts.SelectMany(p => new[] { p.X, p.Y }).ToArray());
            MaskList.Write(R.Fn, list);
            RenderMaskRow(); RealRerun(now: true);
        }

        private ContentControl _maskRow;

        private UIElement MaskRow()
        {
            _maskRow = new ContentControl();
            RenderMaskRow();
            return _maskRow;
        }

        private void RenderMaskRow()
        {
            var R = _real; if (R == null || _maskRow == null) return;
            var cnt = MaskList.Read(R.Fn).Count;
            _maskRow.Content = HStack(
                IconBtn("blind", "Vẽ vùng loại trừ: bấm các đỉnh trên khung ảnh (tối đa 32), bấm đúp / chuột phải để xong", () =>
                {
                    if (!EditAllowed) { Toast(ReadOnlyReason ?? "Chỉ xem"); return; }
                    View.SetTool("poly"); View.Focus();
                    if (_pnl?.Msg != null) _pnl.Msg.Text = "Bấm các đỉnh vùng loại trừ trên khung ảnh · bấm đúp / chuột phải để xong · Esc hủy";
                }),
                IconBtn("close", "Xóa mọi vùng loại trừ", () => { MaskList.Write(R.Fn, null); RenderMaskRow(); View?.Redraw(); RealRerun(now: true); }),
                Mut(cnt == 0 ? "  chưa có" : $"  {cnt} vùng (tọa độ ảnh, không bám Hiệu chỉnh vị trí)", 11));
        }

        /// <summary>Kéo / vẽ ROI trên khung ảnh xong → ghi vào vùng đang chọn của tool (giữ góc xoay đã có).</summary>
        private bool RealRoiDone(IDRoiHolder holder)
        {
            var R = _real; if (R == null || (holder as NodeRoi)?.Node != R.N || R.Region == null || R.Region.FromPort) return false;
            var d = R.N.Roi; if (d == null || d.W < 2 || d.H < 2) return true;
            RoiGeometry old = null;
            try { old = R.Region.Get(); } catch { }
            var g = d.Shape == "circle" && R.Region.Shapes.Contains(RoiShape.Circle)
                ? RoiGeometry.Circle(d.X + d.W / 2.0, d.Y + d.H / 2.0, Math.Min(d.W, d.H) / 2.0)
                : RoiGeometry.Rect(d.X + d.W / 2.0, d.Y + d.H / 2.0, d.W, d.H, d.A * Math.PI / 180);
            try { R.Region.Set(g); } catch (Exception ex) { Toast("ROI: " + ex.Message); }
            RealChanged(); RenderRegions();
            return true;
        }

        // ---------------- chạy lại / hủy ----------------

        /// <summary>Tool đổi: lưu .vpp ngay, hẹn chạy lại module.</summary>
        private void RealChanged()
        {
            var R = _real; if (R == null) return;
            try { R.S?.Save?.Invoke(); } catch (Exception ex) { Toast("Không lưu được cấu hình tool: " + ex.Message); }
            if (R.Status != null) R.Status.Text = R.S?.Status?.Invoke() ?? "";
            RealRerun();
        }

        private void RealRerun(bool now = false)
        {
            var R = _real; if (R == null) return;
            if (R.Rerun == null)
            {
                R.Rerun = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                R.Rerun.Tick += async (_, __) =>
                {
                    R.Rerun.Stop();
                    if (_real != R || Running) return;
                    if (_pnl?.Msg != null) _pnl.Msg.Text = "Đang chạy…";
                    var r = await RunModuleAsync(R.N); // tool chạy ở luồng nền: kéo ROI / chỉnh tham số không làm đứng giao diện
                    if (_real != R || r == null) return;
                    RenderPanelRes();
                    if (R.Status != null) R.Status.Text = R.S?.Status?.Invoke() ?? "";
                    if (_pnl?.Msg != null) { _pnl.Msg.Inlines.Clear(); _pnl.Msg.Inlines.Add("Thực thi: "); _pnl.Msg.Inlines.Add(new System.Windows.Documents.Run(r.Ok ? "OK" : "NG") { Foreground = r.Ok ? Ok : Ng }); _pnl.Msg.Inlines.Add($" · {r.Ms:0.00} ms"); }
                };
            }
            R.Rerun.Stop();
            if (now) R.Rerun.Interval = TimeSpan.FromMilliseconds(1);
            else R.Rerun.Interval = TimeSpan.FromMilliseconds(250);
            R.Rerun.Start();
        }

        /// <summary>Đóng hộp: Hủy → trả tool / tham số / kiểm tra về như lúc mở.</summary>
        private void CloseReal(bool? apply)
        {
            var R = _real; if (R == null) return;
            R.Rerun?.Stop();
            _real = null;
            if (apply != false) return;
            foreach (var (f, v) in R.Fields0) { try { f.Set(v); } catch { } }
            R.Fn.Params.Clear(); foreach (var kv in R.Params0) R.Fn.Params[kv.Key] = kv.Value;
            R.Fn.Checks = R.Checks0;
            foreach (var (r, g) in R.Regions0) { try { if (g != null && R.S.Regions.Contains(r)) r.Set(g); } catch { } }
            try { R.S?.Save?.Invoke(); } catch { }
            VmFlow.AutoLinkAll(R.Doc, W.Vm.Registry);
        }

        /// <summary>Chọn file / thư mục cho Ảnh cục bộ: dựng lại hộp để số ảnh cập nhật (và chạy lại module).</summary>
        private void Reopen(RealPnl R)
        {
            if (R.Fn.Type != "imagefile") return;
            W.Dispatcher.BeginInvoke(new Action(() => { if (_real != R) return; var n = R.N; ClosePanel(null); OpenPanel(n); }), DispatcherPriority.Background);
        }

        /// <summary>Mở editor VisionPro gốc cho module thật (tham số hiếm chưa có trong hộp).</summary>
        private void RealAdvanced()
        {
            var R = _real; if (R == null || AppServices.OpenToolEditor == null) { Toast("Cần VisionPro để mở editor gốc"); return; }
            Eng.Last.TryGetValue(Sol.F.Id, out var run);
            var inputs = run == null ? null : FlowEngine.InputsOf(W.Vm.Registry, R.Doc, R.Fn, run.Results);
            var frame = run?.Frame;
            var n = R.N;
            if (AppServices.OpenToolEditor(R.Doc, R.Fn, frame, inputs)) { ClosePanel(null); OpenPanel(n); }
        }
    }
}
