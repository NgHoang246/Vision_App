using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using static VisionApp.UI.Demo.DemoUi;
using Ellipse = System.Windows.Shapes.Ellipse;

namespace VisionApp.UI.Demo
{
    /// <summary>
    /// Giao diện kiểu VisionMaster (port 1-1 từ demo đã chốt Plan_App/Demo/visionmaster-ui.html), tool GIẢ LẬP.
    /// Phần lõi: trạng thái, giải pháp / luồng, menu, thanh công cụ, hộp công cụ, tab luồng, thanh trạng thái, phím tắt.
    /// </summary>
    public sealed partial class DemoApp
    {
        public const string ToolFormat = "VisionApp.DemoTool";
        public static DemoApp I { get; private set; }

        private readonly MainWindow W;
        public DSolution Sol;
        /// <summary>Nối với engine: mở / lưu luồng theo recipe (FlowDocument, bản nháp / phiên bản).</summary>
        public Bridge.VmBridge Bridge;
        /// <summary>Recipe đang mở (= giải pháp). null: giải pháp mẫu chưa lưu, lần Lưu đầu sẽ hỏi tên.</summary>
        public string Recipe;
        public DFramePose Frame;
        public DNode Sel;
        public DEdge SelEdge;
        public bool Running, Cont;
        public int Cycle, OkCount, NgCount;
        public bool? LastAll;
        private readonly Stack<string> _undo = new Stack<string>(), _redo = new Stack<string>();
        private readonly List<Action> _hooks = new List<Action>();

        public DemoFlowCanvas Canvas => W.Canvas;
        public DemoMinimap Mini => W.Mini;

        public DemoApp(MainWindow w) { W = w; I = this; }

        // ---------------- khởi động ----------------

        public void Start()
        {
            Canvas.App = this; Mini.App = this;
            BuildMenu(); BuildToolbar(); BuildToolbox(); BuildImageZone(); BuildResultsZone(); BuildStatusBar();
            W.PreviewKeyDown += OnKey;
            W.LegacyBack.Click += (_, __) => ShowLegacy(null);
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (_, __) => { if (_clock != null) _clock.Text = DateTime.Now.ToString("HH:mm:ss"); UpdVersionLabels(); UpdDeviceStatus(); };
            t.Start();
            Bridge = new Bridge.VmBridge(W.Vm.Registry, W.Vm.Versions);
            Eng = new Bridge.EngineRun();
            InitProduction();
            InitComm();
            // Module ghi biến toàn cục (Gửi dữ liệu › Biến toàn cục): cập nhật bảng biến của giải pháp
            W.Vm.FlowEngine.GlobalSet += (name, value) => W.Dispatcher.BeginInvoke(new Action(() =>
            {
                var g = Sol.Gvars.FirstOrDefault(x => x.Name == name); if (g != null) g.Val = value;
            }));
            W.Closed += (_, __) => Eng.CloseCameras();
            HookSession();
            var s = DemoSettings.Cur;
            var start = !string.IsNullOrWhiteSpace(s.FixedRecipe) ? s.FixedRecipe : !string.IsNullOrWhiteSpace(s.Recipe) ? s.Recipe : "ABC-01";
            LoadRecipe(start);
            InitAutoSave();
            W.Closing += OnClosing;
            var test = Environment.GetEnvironmentVariable("VISIONAPP_UI_TEST");
            if (!string.IsNullOrEmpty(test)) W.Dispatcher.BeginInvoke(new Action(() => UiTest(test)), DispatcherPriority.ApplicationIdle);
            else if (s.StartOp || s.StartRun) W.Dispatcher.BeginInvoke(new Action(StartupActions), DispatcherPriority.ApplicationIdle);
            else if (!s.NoWelcome) WelcomeWin();
        }

        /// <summary>Cài đặt › Phần mềm: mở Giao diện vận hành / bắt đầu chạy sản xuất sau khi khởi động (trễ nếu khởi động cùng Windows).</summary>
        private async void StartupActions()
        {
            var s = DemoSettings.Cur;
            if (s.StartDelay > 0 && Environment.GetCommandLineArgs().Contains("--autostart"))
            {
                Log($"Khởi động cùng Windows · chờ {s.StartDelay} s");
                await System.Threading.Tasks.Task.Delay(s.StartDelay * 1000);
            }
            if (s.StartOp) OpWin();
            if (s.StartRun && !Auto) ToggleAuto();
        }

        /// <summary>Cài đặt › Giải pháp: tự lưu bản nháp khi có thay đổi, mỗi N phút.</summary>
        private void InitAutoSave()
        {
            var last = DateTime.Now;
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            t.Tick += (_, __) =>
            {
                var s = DemoSettings.Cur;
                if (!s.AutoSave || DateTime.Now - last < TimeSpan.FromMinutes(Math.Max(1, s.AutoSaveMin))) return;
                last = DateTime.Now;
                if (Recipe == null || Running || Sol.Locked || !Sol.Flows.Any(Bridge.IsDirty)) return;
                Log("Tự động lưu giải pháp " + Recipe);
                SaveRecipe();
            };
            t.Start();
        }

        /// <summary>Cài đặt › Phần mềm: hỏi lưu khi thoát nếu còn thay đổi chưa lưu.</summary>
        private void OnClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!DemoSettings.Cur.AskSaveOnExit || Sol == null || !Sol.Flows.Any(Bridge.IsDirty)) return;
            var r = MessageBox.Show(W, $"Giải pháp {Recipe ?? Sol.Name} có thay đổi chưa lưu. Lưu trước khi thoát?", "Thoát", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (r == MessageBoxResult.Cancel) { e.Cancel = true; return; }
            if (r != MessageBoxResult.Yes) return;
            if (Recipe != null) SaveRecipe();
            else { e.Cancel = true; SaveFile(true); }
        }

        /// <summary>Mở sẵn một trạng thái để chụp màn hình khi thử giao diện (biến môi trường VISIONAPP_UI_TEST, giống #hash trong demo).</summary>
        private async void UiTest(string t)
        {
            DNode Pick(string k) => Sol.F.Nodes.FirstOrDefault(n => n.K == k);
            if (t == "fly") { _flyPin = "loc"; ShowFly(DemoCatalog.Groups[1]); return; }
            if (t == "welcome") { WelcomeWin(); return; }
            if (t == "soak") { Soak(); return; }
            await RunOnceAsync();
            switch (t)
            {
                case "run": Select(Pick("circle")); break;
                case "panel": OpenPanel(Pick("circle") ?? Sol.F.Nodes.FirstOrDefault(n => n.K != "camera")); break;
                case "panelres": OpenPanel(Pick("circle")); break;
                case "res": Select(Pick("circle")); _imgTab = "res"; BuildImageZone(); UpdSrcSel(); UpdImgTab(); break;
                case "model": OpenPanel(Pick("fastmatch")); ModelWin(Pick("fastmatch")); break;
                case "op": OpWin(); break;
                case "gv": GvarWin(); break;
                case "comm": CommWin(); break;
                case "trig": TrigWin(); break;
                case "cam": CamWin(); break;
                case "set": SettingsWin(); break;
                case "light": LightWin(); break;
                case "queue": QueueWin(); break;
                case "calguide": CalibGuideWin(); break;
                case "stress":
                {
                    // Như người dùng: chạy liên tục (sang ảnh kế) nhiều lần, rồi bấm qua lại các module
                    for (var i = 0; i < 25; i++) await RunOnceAsync(null, advance: true);
                    for (var k = 0; k < 6; k++) foreach (var x in Sol.F.Nodes.ToList()) { Select(x); await System.Threading.Tasks.Task.Delay(50); }
                    Log("STRESS XONG", true);
                    break;
                }
                case "rerun":
                {
                    // Như sau Nạp / Xuất mô hình, Train, đổi tham số: chạy lại module của hộp tham số ở luồng nền
                    var m = Sol.F.Nodes.FirstOrDefault(x => x.K != "camera"); if (m == null) break;
                    OpenPanel(m);
                    for (var i = 0; i < 3; i++) { RealRerun(now: true); await System.Threading.Tasks.Task.Delay(4000); }
                    Log("RERUN XONG", true);
                    break;
                }
                case "blobpanel": { var b = Sol.F.Nodes.FirstOrDefault(x => x.K == "blob"); if (b != null) OpenPanel(b); break; }
                case "mask":
                {
                    // Module Blob đầu tiên: thêm một vùng loại trừ và xoay ROI 15° qua đúng đường của khung ảnh
                    var b = Sol.F.Nodes.FirstOrDefault(x => x.K == "blob"); if (b == null) break;
                    OpenPanel(b);
                    if (b.Roi != null) { var r = b.Roi.Clone(); r.A = 15; b.Roi = r; RealRoiDone(new NodeRoi(b)); }
                    var c = b.Roi == null ? new Point(DemoFrame.W / 2.0, DemoFrame.H / 2.0) : new Point(b.Roi.X + b.Roi.W / 2.0, b.Roi.Y + b.Roi.H / 2.0);
                    AddMask(new List<Point> { new Point(c.X - 60, c.Y - 40), new Point(c.X + 60, c.Y - 40), new Point(c.X + 20, c.Y + 50), new Point(c.X - 50, c.Y + 30) });
                    break;
                }
                case "export": ExportWin(); break;
                case "script": ScriptWin(null); break;
                case "hist": await RunOnceAsync(); await RunOnceAsync(); _resTab = "hist"; BuildResultsZone(); break;
            }
        }

        public static void Toast(string m)
        {
            var a = I; if (a == null) return;
            a.W.ToastText.Text = m;
            var sb = new DoubleAnimationUsingKeyFrames();
            sb.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200))));
            sb.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1900))));
            sb.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2100))));
            a.W.ToastBox.BeginAnimation(UIElement.OpacityProperty, sb);
        }

        // ---------------- giải pháp mẫu ----------------

        private void SeedFlow(DFlow fl, string kind, int cam = 1)
        {
            const double cx = 300;
            DNode L(string k, double col, int row, string name = null) =>
                Sol.AddNode(fl, k, Math.Round((cx - DemoFlowCanvas.NW / 2 + col * (DemoFlowCanvas.NW + 24)) / 10) * 10, 30 + row * 70, name);
            void E(params DNode[][] pairs) { foreach (var p in pairs) DSolution.ConnectIn(fl, p[0], p[1]); }
            DNode[] P(DNode a, DNode b) => new[] { a, b };
            var c = L("camera", 0, 0, "Nguồn ảnh " + cam);
            if (cam >= 2 && cam <= DemoCatalog.Cams.Length) c.Params["Camera liên kết"] = DemoCatalog.Cams[cam - 1];
            if (kind == "general") return;
            // Hướng dẫn hiệu chuẩn (Công cụ): tĩnh = bàn cờ; động = định vị mark + N điểm; ánh xạ = điểm camera A → camera B
            if (kind == "calstatic") { E(P(c, L("calboard", 0, 1))); return; }
            if (kind == "caldyn") { var mk = L("fastmatch", 0, 1, "Định vị mark"); E(P(c, mk), P(mk, L("caln", 0, 2))); return; }
            if (kind == "calmap")
            {
                DNode mk = L("fastmatch", 0, 1, "Định vị mark"), a = L("loadcal", -1, 2, "Hiệu chuẩn camera A"), b = L("loadcal", 1, 2, "Hiệu chuẩn camera B"), mp = L("cammap", 0, 3);
                E(P(c, mk), P(mk, a), P(mk, b), P(a, mp), P(b, mp));
                return;
            }
            var m = L("fastmatch", 0, 1); var fx = L("fixture", 0, 2);
            E(P(c, m), P(m, fx));
            if (kind == "demo")
            {
                DNode ci = L("circle", -1, 3), qr = L("qr", 0, 3), ocr = L("ocr", 1, 3), di = L("distance", -1.5, 4), dm = L("diameter", -.5, 4), cd = L("cond", 0, 5), sd = L("send", 0, 6), sv = L("save", 0, 7);
                E(P(fx, ci), P(fx, qr), P(fx, ocr), P(ci, di), P(ci, dm), P(di, cd), P(dm, cd), P(qr, cd), P(ocr, cd), P(cd, sd), P(sd, sv));
                di.Bind["Khoảng cách (mm)"] = "KhoangCach"; qr.Bind["Nội dung"] = "MaQR"; cd.Bind["Kết quả"] = "KetQua";
            }
            else if (kind == "measure")
            {
                DNode ci = L("circle", -1, 3), ln = L("line", .5, 3), di = L("distance", -1.5, 4), dm = L("diameter", -.5, 4), lc = L("l2c", .5, 4), ed = L("edgedist", 1.5, 4), cd = L("cond", 0, 5), sd = L("send", 0, 6);
                E(P(fx, ci), P(fx, ln), P(fx, ed), P(ci, di), P(ci, dm), P(ci, lc), P(ln, lc), P(di, cd), P(dm, cd), P(lc, cd), P(ed, cd), P(cd, sd));
                di.Bind["Khoảng cách (mm)"] = "KhoangCach"; cd.Bind["Kết quả"] = "KetQua";
            }
            else if (kind == "defect")
            {
                DNode o = L("ocv", -1.5, 3), a = L("arcdef", -.5, 3), dc = L("defcontrast", .5, 3), an = L("dlanom", 1.5, 3), cd = L("cond", 0, 4), sv = L("save", 0, 5), sd = L("send", 0, 6);
                E(P(fx, o), P(fx, a), P(fx, dc), P(fx, an), P(o, cd), P(a, cd), P(dc, cd), P(an, cd), P(cd, sv), P(sv, sd));
                cd.Bind["Kết quả"] = "KetQua";
            }
            else if (kind == "recog")
            {
                DNode b = L("barcode", -1, 3), q = L("qr", 0, 3), o = L("ocr", 1, 3), fm = L("format", 0, 4), sd = L("send", 0, 5);
                E(P(fx, b), P(fx, q), P(fx, o), P(b, fm), P(q, fm), P(o, fm), P(fm, sd));
                q.Bind["Nội dung"] = "MaQR";
            }
        }

        public void LoadSolution(string kind)
        {
            ClosePanel(null); CloseAllWins();
            Recipe = null; Bridge?.Reset();
            Sol = new DSolution { Name = kind == "demo" ? "Giải pháp mẫu (chưa lưu)" : "Giải pháp mới (chưa lưu)" };
            Sol.Flows.Add(DSolution.MkFlow("Luồng 1"));
            if (kind == "demo") { SeedFlow(Sol.Flows[0], "demo"); var f2 = DSolution.MkFlow("Luồng 2"); Sol.Flows.Add(f2); SeedFlow(f2, "recog", 2); }
            else SeedFlow(Sol.Flows[0], kind);
            for (var i = 0; i < Sol.Flows.Count; i++) Sol.Flows[i].Id = "L" + (i + 1);
            Flow.Vm.DataQueues.Define(new Flow.Vm.DataQueueDef[0]);
            ApplyGlobalScript();
            ResetSolutionState();
            Log($"Giải pháp mẫu · {Sol.Flows.Count} luồng · bấm Lưu để đặt tên recipe");
        }

        /// <summary>Mở recipe: mỗi luồng là một flow có bản nháp / phiên bản (Flows/&lt;recipe&gt;/&lt;luồng&gt;).</summary>
        public void LoadRecipe(string recipe)
        {
            ClosePanel(null); CloseAllWins();
            List<DFlow> flows;
            try { flows = Bridge.LoadRecipe(recipe); }
            catch (Exception ex) { Toast("Không mở được giải pháp: " + ex.Message); flows = new List<DFlow>(); }
            Recipe = recipe;
            Sol = new DSolution { Name = recipe };
            Sol.Flows.AddRange(flows);
            if (Sol.Flows.Count == 0)
            {
                var f = DSolution.MkFlow("Luồng 1"); f.Id = Bridge.NewFlowId(recipe, Sol.Flows);
                Sol.Flows.Add(f); SeedFlow(f, "general");
            }
            var gv = Bridge.LoadGlobals(recipe);
            if (gv != null) Sol.Gvars = gv;
            Demo.Bridge.VmBridge.SyncEngine(Sol.Gvars, W.Vm.Globals);
            Flow.Vm.DataQueues.Define(Bridge.LoadQueues(recipe));
            Sol.Script = Bridge.LoadScript(recipe);
            ApplyGlobalScript();
            Sol.Nid = Sol.Flows.SelectMany(f => f.Nodes).Select(n => int.TryParse((n.Id ?? "").TrimStart('n'), out var v) ? v : 0).DefaultIfEmpty(0).Max();
            ResetSolutionState();
            DemoSettings.Cur.Recipe = recipe; DemoSettings.Save();
            Log($"Đã mở giải pháp {recipe} · {Sol.Flows.Count} luồng");
            CommOnLoaded();
        }

        private void ResetSolutionState()
        {
            Sel = null; SelEdge = null; _undo.Clear(); _redo.Clear(); Hist.Clear(); HistIdx = null; Cycle = OkCount = NgCount = 0; Comm.Clear(); LastAll = null;
            Eng?.Last.Clear(); DemoFrame.Real = null;
            Frame = DemoFrame.NewFrame(false);
            RenderFlow(); RefreshSel(); UpdRunUI();
        }

        // ---------------- hoàn tác / lưu ----------------

        private string Snap() => Sol.ToJson();

        private void Restore(string json)
        {
            var cur = Sol.Cur;
            Sol = DSolution.FromJson(json);
            Sol.Cur = Math.Max(0, Math.Min(cur, Sol.Flows.Count - 1));
            Sel = null; SelEdge = null; ClosePanel(null);
            RenderFlow(); RefreshSel(); UpdRunUI();
        }

        public void PushUndo() { _undo.Push(Snap()); _redo.Clear(); }
        public void Undo() { if (!CanEdit()) return; if (_undo.Count == 0) { Toast("Không còn thao tác để hoàn tác"); return; } _redo.Push(Snap()); Restore(_undo.Pop()); Toast("Đã hoàn tác"); }
        public void Redo() { if (!CanEdit()) return; if (_redo.Count == 0) { Toast("Không còn thao tác để làm lại"); return; } _undo.Push(Snap()); Restore(_redo.Pop()); Toast("Đã làm lại"); }

        /// <summary>Lưu bản nháp mọi luồng của recipe (Lưu thành… / giải pháp chưa có tên: hỏi tên recipe).</summary>
        public void SaveFile(bool ask = false)
        {
            if (!Views.LoginWindow.Ensure(W, "engineer", "Lưu giải pháp cần quyền Kỹ sư.")) return;
            if (Recipe != null && !ask) { SaveRecipe(); return; }
            Prompt("Lưu giải pháp", "Tên giải pháp (recipe, vd mã sản phẩm)", Recipe ?? "", v =>
            {
                v = v.Trim();
                if (v.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { Toast("Tên có ký tự không dùng được trong tên thư mục"); return; }
                if (!string.Equals(v, Recipe, StringComparison.OrdinalIgnoreCase) && Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root).Contains(v, StringComparer.OrdinalIgnoreCase))
                { Toast($"Đã có giải pháp \"{v}\" – chọn tên khác hoặc mở giải pháp đó"); return; }
                Recipe = v; SaveRecipe();
            });
        }

        private void SaveRecipe()
        {
            try
            {
                var stuck = Bridge.SaveRecipe(Recipe, Sol.Flows);
                Bridge.SaveGlobals(Recipe, Sol.Gvars);
                Bridge.SaveScript(Recipe, Sol.Script);
                Bridge.SaveQueues(Recipe, Flow.Vm.DataQueues.Defs);
                Demo.Bridge.VmBridge.SyncEngine(Sol.Gvars, W.Vm.Globals);
                Sol.Name = Recipe; UpdTitle();
                DemoSettings.Cur.Recipe = Recipe; DemoSettings.Save();
                Log($"Lưu bản nháp {Sol.Flows.Count} luồng · giải pháp {Recipe}");
                UpdVersionLabels();
                Toast($"Đã lưu bản nháp · {Recipe} · {Sol.Flows.Count} luồng" + (stuck.Count > 0 ? $" · {string.Join(", ", stuck)} đã kích hoạt nên vẫn giữ bản đang chạy" : ""));
            }
            catch (Exception ex) { Toast("Không lưu được: " + ex.Message); }
        }

        /// <summary>Mở giải pháp khác: danh sách recipe đã lưu.</summary>
        public void OpenFile()
        {
            var items = Flow.Vm.RecipeStore.Recipes(Bridge.Store.Root)
                .Select(r => new MI { T = r + (r == Recipe ? "  (đang mở)" : ""), Icon = "open", Fn = () => LoadRecipe(r) }).ToList();
            if (items.Count == 0) { Toast("Chưa có giải pháp nào được lưu"); return; }
            items.Insert(0, new MI { Hd = "Mở giải pháp (recipe)" });
            ShowMenu(items);
        }

        // ---------------- luồng: vẽ, chọn, sửa ----------------

        public void RenderFlow()
        {
            RenderTabs(); UpdEmpty(); UpdSrcSel(); UpdFlowBar(); UpdTitle(); RenderFov();
            if (Sol.F.View == null) W.Dispatcher.BeginInvoke(new Action(() => Canvas.Fit()), DispatcherPriority.Loaded);
            Canvas.InvalidateVisual(); Mini.InvalidateVisual();
        }

        public void OnViewChanged() { Mini.InvalidateVisual(); UpdZoomText(); }

        private void UpdEmpty() => W.EmptyHint.Visibility = Sol.F.Nodes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        private TextBlock _title;
        private void UpdTitle() { if (_title != null) _title.Text = $"{Sol.Name} — {Sol.F.Name}{(Sol.Locked ? " · đã khóa" : !AppServices.Session.AtLeast("engineer") ? " · chỉ xem" : "")}"; }

        public void Select(DNode n)
        {
            Sel = n; SelEdge = null;
            Canvas.InvalidateVisual(); RefreshSel();
        }

        public void SelectEdge(DEdge e) { SelEdge = e; Sel = null; Canvas.InvalidateVisual(); RefreshSel(); }

        public void RefreshSel()
        {
            UpdImage();
            RenderResults(); RenderTree(); View?.Redraw(); Mini.InvalidateVisual();
            if (_imgWho != null) _imgWho.Text = Sel != null ? $"{Sel.No} {Sel.Name}" : Sol.F.Name;
        }

        public bool Connect(DNode a, DNode b, bool quiet = false)
        {
            var fl = Sol.F;
            if (a == b) return false;
            if (fl.Edges.Any(e => e.From == a.Id && e.To == b.Id)) { if (!quiet) Toast("Đã có kết nối này"); return false; }
            if (fl.Reaches(b, a)) { Toast("Không thể nối: sẽ tạo vòng lặp"); return false; }
            fl.Edges.Add(new DEdge { Id = "e" + (++fl.Eseq), From = a.Id, To = b.Id });
            Canvas.InvalidateVisual();
            return true;
        }

        public void ConnectUi(DNode a, DNode b)
        {
            PushUndo();
            if (Connect(a, b)) Toast($"Đã nối {a.Name} → {b.Name}"); else _undo.Pop();
        }

        private DNode AddNodeUi(string k, double x, double y)
        {
            var n = Sol.AddNode(Sol.F, k, x, y);
            UpdEmpty(); UpdSrcSel();
            return n;
        }

        public void DropTool(string k, Point w)
        {
            if (!DemoCatalog.Tool.ContainsKey(k) || !CanEdit()) return;
            PushUndo();
            var n = AddNodeUi(k, Math.Round((w.X - DemoFlowCanvas.NW / 2) / 10) * 10, Math.Round((w.Y - DemoFlowCanvas.NH / 2) / 10) * 10);
            var up = AutoLink(n);
            Select(n);
            Log($"Thêm module {n.Name}{(up != null ? " · tự nối từ " + up.Name : "")}");
        }

        /// <summary>Thả ngay dưới một module (cách ≤ 100 px, lệch ngang ≤ 150 px) → tự nối từ module đó.</summary>
        private DNode AutoLink(DNode n)
        {
            DNode best = null; var bd = 1e9;
            foreach (var m in Sol.F.Nodes)
            {
                if (m == n) continue;
                var gap = n.Y - (m.Y + DemoFlowCanvas.NH); var dx = Math.Abs(m.X - n.X);
                if (gap >= 0 && gap <= 100 && dx <= 150) { var sc = gap + dx * .5; if (sc < bd) { bd = sc; best = m; } }
            }
            if (best != null && Connect(best, n, true)) { Toast($"Tự động nối: {best.Name} → {n.Name}"); return best; }
            return null;
        }

        public void QuickAdd(string k)
        {
            if (!CanEdit()) return;
            PushUndo();
            var fl = Sol.F; var anchor = Sel ?? fl.Nodes.OrderByDescending(n => n.Y).FirstOrDefault();
            double x = anchor?.X ?? 200, y = anchor != null ? anchor.Y + 70 : 40;
            while (fl.Nodes.Any(m => Math.Abs(m.X - x) < DemoFlowCanvas.NW && Math.Abs(m.Y - y) < DemoFlowCanvas.NH + 10)) x += DemoFlowCanvas.NW + 24;
            var n = AddNodeUi(k, x, y);
            if (anchor != null) Connect(anchor, n, true);
            Select(n); Canvas.CenterOn(n);
            Log($"Thêm module {n.Name}{(anchor != null ? " · nối từ " + anchor.Name : "")}"); Toast($"Đã thêm {n.Name}");
        }

        public void DelNode(DNode n)
        {
            if (!CanEdit()) return;
            PushUndo();
            var fl = Sol.F; fl.Nodes.Remove(n); fl.Edges.RemoveAll(e => e.From == n.Id || e.To == n.Id);
            if (Sel == n) Sel = null;
            if (_pnl?.N == n) ClosePanel(null);
            UpdEmpty(); UpdSrcSel(); Canvas.InvalidateVisual(); RefreshSel();
            Log($"Xóa module {n.Name}");
        }

        public void DelSelection()
        {
            if (SelEdge != null) { if (!CanEdit()) return; PushUndo(); Sol.F.Edges.Remove(SelEdge); SelEdge = null; Canvas.InvalidateVisual(); return; }
            if (Sel != null) DelNode(Sel);
        }

        public void DupNode(DNode n)
        {
            if (!CanEdit()) return;
            PushUndo();
            var m = Sol.AddNode(Sol.F, n.K, n.X + 30, n.Y + 30);
            m.Params = new Dictionary<string, string>(n.Params); m.Roi = n.Roi?.Clone();
            m.Checks = n.Checks.ToDictionary(kv => kv.Key, kv => new DCheck { On = kv.Value.On, Min = kv.Value.Min, Max = kv.Value.Max });
            UpdSrcSel(); Select(m);
        }

        public void RenameNode(DNode n)
        {
            if (!CanEdit()) return;
            Prompt("Đổi tên module", "Tên module", n.Name, v => { PushUndo(); n.Name = v; Canvas.InvalidateVisual(); UpdSrcSel(); RefreshSel(); });
        }

        public void ClearFlow()
        {
            if (!CanEdit() || Sol.F.Nodes.Count == 0) return;
            Confirm($"Xóa toàn bộ module trong {Sol.F.Name}?", () =>
            {
                PushUndo(); var fl = Sol.F; fl.Nodes.Clear(); fl.Edges.Clear(); fl.Cnt.Clear(); fl.Seq = 0; Sel = null; ClosePanel(null);
                RenderFlow(); RefreshSel();
            });
        }

        public void Arrange()
        {
            if (!CanEdit()) return;
            PushUndo();
            var fl = Sol.F; var order = fl.Topo(); var depth = new Dictionary<string, int>();
            foreach (var n in order) depth[n.Id] = fl.Edges.Where(e => e.To == n.Id && depth.ContainsKey(e.From)).Select(e => depth[e.From] + 1).DefaultIfEmpty(0).Max();
            foreach (var row in order.GroupBy(n => depth[n.Id]))
            {
                var list = row.OrderBy(n => n.X).ToList(); var w = list.Count * (DemoFlowCanvas.NW + 24) - 24;
                for (var i = 0; i < list.Count; i++) { list[i].X = Math.Round((300 - w / 2 + i * (DemoFlowCanvas.NW + 24)) / 10) * 10; list[i].Y = 30 + row.Key * 70; }
            }
            Canvas.Fit();
        }

        // ---------------- menu chuột phải ----------------

        public sealed class MI
        {
            public string T, K, Icon, Hd; public Action Fn; public bool Sep, Dis, Check;
            public static MI S => new MI { Sep = true };
        }

        private ContextMenu _menu;
        public void HideMenus() { if (_menu != null) _menu.IsOpen = false; HideFly(true); }

        public void ShowMenu(IEnumerable<MI> items, UIElement target = null, PlacementMode mode = PlacementMode.MousePoint)
        {
            var m = new ContextMenu { Placement = mode, PlacementTarget = target ?? (UIElement)W };
            foreach (var it in items)
            {
                if (it.Sep) { m.Items.Add(new Separator()); continue; }
                if (it.Hd != null) { m.Items.Add(new MenuItem { Header = it.Hd, IsEnabled = false, FontSize = 11 }); continue; }
                var mi = new MenuItem { Header = it.T, InputGestureText = it.K ?? "", IsEnabled = !it.Dis, IsChecked = it.Check };
                if (it.Icon != null) mi.Icon = Icon(it.Icon, 14);
                var fn = it.Fn; mi.Click += (_, __) => fn?.Invoke();
                m.Items.Add(mi);
            }
            _menu = m; m.IsOpen = true;
        }

        public void NodeMenu(DNode n) => ShowMenu(new[]
        {
            new MI { T = "Mở tham số", K = "Double-click", Icon = "gear", Fn = () => OpenPanel(n) },
            new MI { T = "Thực thi module này", Icon = "play", Fn = () => RunModule(n) }, MI.S,
            new MI { T = n.Enabled ? "Tắt module" : "Bật module", Icon = n.Enabled ? "stop" : "play", Fn = () => { n.Params["Bật module"] = n.Enabled ? "False" : "True"; Canvas.InvalidateVisual(); } },
            new MI { T = "Đổi tên", K = "F2", Icon = "edit", Fn = () => RenameNode(n) },
            new MI { T = "Nhân bản", K = "Ctrl+D", Icon = "copy", Fn = () => DupNode(n) },
            new MI { T = "Xóa", K = "Delete", Icon = "trash", Fn = () => DelNode(n) }, MI.S,
            new MI { T = "Trợ giúp công cụ", Icon = "logic", Fn = () => { _resTab = "help"; BuildResultsZone(); } },
        });

        public void CanvasMenu() => ShowMenu(new[]
        {
            new MI { T = "Chạy luồng này", Icon = "play", Fn = () => RunOnce(new List<DFlow> { Sol.F }) }, MI.S,
            new MI { T = "Sắp xếp tự động", Icon = "arrange", Fn = Arrange },
            new MI { T = "Vừa khung", Icon = "fit", Fn = () => Canvas.Fit() }, MI.S,
            new MI { T = "Xóa toàn bộ module của luồng", Icon = "trash", Fn = ClearFlow },
        });

        // ---------------- ① menu + thanh công cụ ----------------

        private void BuildMenu()
        {
            var mb = W.MenuBar; mb.Children.Clear();
            var logo = HStack(Icon("locate", 15, Accent), Txt(" VisionApp", 12, Accent, true));
            logo.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(logo, Dock.Left); mb.Children.Add(logo);

            // nút cửa sổ (thanh menu kiêm thanh tiêu đề)
            var winBtns = HStack(
                WinBtn("minimize", "Thu nhỏ", () => W.WindowState = WindowState.Minimized),
                WinBtn("maximize", "Phóng to / thu về", () => W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized),
                WinBtn("close", "Đóng", () => W.Close(), true));
            DockPanel.SetDock(winBtns, Dock.Right); mb.Children.Add(winBtns);
            _title = Txt("", 12, Muted); _title.Margin = new Thickness(0, 0, 14, 0);
            DockPanel.SetDock(_title, Dock.Right); mb.Children.Add(_title);

            var menu = new Menu { VerticalAlignment = VerticalAlignment.Center };
            WindowChrome.SetIsHitTestVisibleInChrome(menu, true);
            MenuItem Top(string h, params MI[] items)
            {
                var top = new MenuItem { Header = h, Padding = new Thickness(0) };
                foreach (var it in items)
                {
                    if (it.Sep) { top.Items.Add(new Separator()); continue; }
                    if (it.Hd != null) { top.Items.Add(new MenuItem { Header = it.Hd, IsEnabled = false, FontSize = 11 }); continue; }
                    var mi = new MenuItem { Header = it.T, InputGestureText = it.K ?? "" };
                    if (it.Icon != null) mi.Icon = Icon(it.Icon, 14);
                    var fn = it.Fn; mi.Click += (_, __) => fn?.Invoke();
                    top.Items.Add(mi);
                }
                return top;
            }
            menu.Items.Add(Top("Tệp",
                new MI { T = "Mở…", K = "Ctrl+O", Icon = "open", Fn = OpenFile },
                new MI { T = "Giải pháp mẫu (chưa lưu)", Fn = () => LoadSolution("demo") }, MI.S,
                new MI { Hd = "Mở ví dụ" },
                new MI { T = "Ví dụ: Định vị đo lường", Icon = "ruler", Fn = () => LoadSolution("measure") },
                new MI { T = "Ví dụ: Phát hiện lỗi", Icon = "warn", Fn = () => LoadSolution("defect") },
                new MI { T = "Ví dụ: Nhận dạng", Icon = "qr", Fn = () => LoadSolution("recog") }, MI.S,
                new MI { T = "Lưu", K = "Ctrl+S", Icon = "save", Fn = () => SaveFile() },
                new MI { T = "Lưu thành…", Fn = () => SaveFile(true) },
                new MI { T = "Nhập luồng…", Fn = ImportFlow }, MI.S,
                new MI { T = "Trang chào", Fn = WelcomeWin },
                new MI { T = "Thoát", Fn = () => W.Close() }));
            menu.Items.Add(Top("Cài đặt",
                new MI { T = "Cài đặt hệ thống…", Icon = "gear", Fn = SettingsWin }, MI.S,
                new MI { T = "Màu nhấn: Xanh dương", Fn = () => SetAccent("#2F8CFF") },
                new MI { T = "Màu nhấn: Cam", Fn = () => SetAccent("#FF7A1A") }));
            menu.Items.Add(Top("Hệ thống",
                new MI { T = "Nhật ký", Icon = "csv", Fn = LogWin },
                new MI { T = "Quản lý giao tiếp", Icon = "network", Fn = CommWin },
                new MI { T = "Quản lý bộ điều khiển", Icon = "bulb", Fn = LightWin },
                new MI { T = "Quản lý camera", Icon = "camera", Fn = CamWin }, MI.S,
                new MI { Hd = "Duyệt và truy vết" },
                new MI { T = "Duyệt ca (Claude)", Icon = "review", Fn = () => ShowLegacy("review") },
                new MI { T = "Lịch sử / truy vết", Icon = "history", Fn = () => ShowLegacy("history") },
                new MI { T = "Thống kê", Icon = "stats", Fn = () => ShowLegacy("stats") }));
            menu.Items.Add(Top("Công cụ",
                new MI { T = "Hướng dẫn hiệu chuẩn", Icon = "checker", Fn = CalibGuideWin },
                new MI { T = "Hàng đợi dữ liệu", Icon = "csv", Fn = QueueWin },
                new MI { T = "Xuất chương trình", Icon = "save", Fn = ExportWin }, MI.S,
                new MI { T = "Biến toàn cục", Icon = "var", Fn = GvarWin },
                new MI { T = "Trigger toàn cục", Icon = "trigger", Fn = TrigWin },
                new MI { T = "Script toàn cục", Icon = "code", Fn = () => ScriptWin(null) }));
            menu.Items.Add(Top("Trợ giúp",
                new MI { T = "Phím tắt", Fn = KeysWin },
                new MI { T = "Trang chào", Fn = WelcomeWin },
                new MI { T = "Phiên bản", Fn = () => Toast($"VisionApp {typeof(DemoApp).Assembly.GetName().Version.ToString(3)} · giao diện kiểu VisionMaster · engine VisionPro 9.0 + OpenCV") }));
            mb.Children.Add(menu);
        }

        private static Button WinBtn(string icon, string tip, Action click, bool danger = false)
        {
            var b = IconBtn(icon, tip, click, 44, 27);
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            if (danger) b.MouseEnter += (_, __) => b.Foreground = Brushes.White;
            return b;
        }

        private readonly Dictionary<string, Button> _tb = new Dictionary<string, Button>();

        private void BuildToolbar()
        {
            var tb = W.ToolBar; tb.Children.Clear(); _tb.Clear();
            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            void B(string id, string label, string icon, string tip, Action fn, Brush iconColor = null)
            {
                var b = new Button { Style = St("ToolbarButton"), Tag = icon, Content = label, ToolTip = $"{label} ({tip})" };
                if (iconColor != null) b.Background = iconColor;
                b.Click += (_, __) => fn();
                _tb[id] = b; left.Children.Add(b);
            }
            void S() => left.Children.Add(Sep(24));
            B("save", "Lưu", "save", "Ctrl+S", () => SaveFile()); B("open", "Mở", "open", "Ctrl+O", OpenFile); S();
            B("undo", "Hoàn tác", "undo", "Ctrl+Z", Undo); B("redo", "Làm lại", "redo", "Ctrl+Y", Redo); S();
            B("lock", "Khóa", "unlock", "Khóa/mở khóa chỉnh sửa", ToggleLock); S();
            B("cam", "Camera", "camera", "Quản lý camera", CamWin); B("light", "Đèn", "bulb", "Quản lý bộ điều khiển đèn", LightWin);
            B("gvar", "Biến TC", "var", "Biến toàn cục", GvarWin); B("comm", "Giao tiếp", "network", "Quản lý giao tiếp", CommWin);
            B("trig", "Trigger", "trigger", "Trigger toàn cục", TrigWin); B("script", "Script", "code", "Script toàn cục", () => ScriptWin(null)); S();
            B("runOnce", "Chạy 1 lần", "play", "F5", () => { if (!Cont) RunOnce(); }, Ok);
            B("runLoop", "Liên tục", "playLoop", "F6", () => RunLoop(), Accent);
            B("stop", "Dừng", "stop", "Esc", StopRun, Ng); S();
            B("opui", "Vận hành", "monitor", "Giao diện vận hành", OpWin); B("settings", "Cài đặt", "gear", "Cài đặt hệ thống", SettingsWin);
            tb.Children.Add(left);

            var user = new Button { Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Height = 30, ToolTip = "Đăng nhập / đổi người dùng / đăng xuất" };
            var userText = Txt(W.Vm.UserText, 12, Muted);
            user.Content = HStack(Icon("user", 15, Muted), new Border { Width = 6 }, userText);
            W.Vm.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(W.Vm.UserText)) userText.Text = W.Vm.UserText; };
            user.Click += (_, __) =>
            {
                var s = AppServices.Session;
                ShowMenu(new[]
                {
                    new MI { T = s.IsLoggedIn ? "Đổi người dùng…" : "Đăng nhập…", Icon = "user", Fn = async () => { if (s.IsLoggedIn) await s.LogoutAsync(); Views.LoginWindow.Ensure(W, "operator", null); } },
                    new MI { T = "Đăng xuất", Dis = !s.IsLoggedIn, Fn = async () => await s.LogoutAsync() },
                }, user, PlacementMode.Bottom);
            };
            DockPanel.SetDock(user, Dock.Right);
            tb.Children.Add(user);
        }

        private void ToggleLock()
        {
            if (!Views.LoginWindow.Ensure(W, "engineer", "Khóa / mở khóa giải pháp cần quyền Kỹ sư.")) return;
            Sol.Locked = !Sol.Locked; OnSessionChanged();
            Toast(Sol.Locked ? "Đã khóa giải pháp – chỉ chạy, không chỉnh sửa" : "Đã mở khóa giải pháp");
        }

        public void UpdRunUI()
        {
            if (_tb.Count == 0) return;
            _tb["runOnce"].IsEnabled = !Cont && !Auto; _tb["runLoop"].IsEnabled = !Cont && !Auto; _tb["stop"].IsEnabled = Cont;
            var l = _tb["lock"]; l.Tag = Sol.Locked ? "lock" : "unlock"; l.Content = Sol.Locked ? "Đã khóa" : "Khóa";
            l.Background = Sol.Locked ? Accent : null;
            UpdStatus(); UpdFlowBar();
            foreach (var h in _hooks.ToList()) h();
        }

        // ---------------- ② hộp công cụ ----------------

        private string _flyPin;
        private DGroup _flyGroup;
        private Border _fly;
        private readonly DispatcherTimer _flyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        private readonly Dictionary<DGroup, Border> _groupEls = new Dictionary<DGroup, Border>();
        private bool _dragging;

        private void BuildToolbox()
        {
            _flyTimer.Tick += (_, __) => { _flyTimer.Stop(); if (_flyPin == null && !_dragging) HideFly(false); };
            W.Toolbox.Children.Clear();
            foreach (var g in DemoCatalog.Groups)
            {
                var el = new Border { MinHeight = 54, Padding = new Thickness(2, 3, 2, 3), BorderThickness = new Thickness(2, 0, 0, 0), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = g.Name };
                var t = Txt(g.Name, 10, Hex("#B5B5B5"), wrap: true); t.TextAlignment = TextAlignment.Center; t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 4, 0, 0);
                var ic = Icon(g.Icon, 20, g.Brush); ic.HorizontalAlignment = HorizontalAlignment.Center;
                el.Child = VStack(ic, t);
                ((StackPanel)el.Child).VerticalAlignment = VerticalAlignment.Center;
                el.MouseEnter += (_, __) => { _flyTimer.Stop(); if (_flyPin != null && _flyPin != g.Id) return; ShowFly(g); };
                el.MouseLeave += (_, __) => { if (_flyPin == null) _flyTimer.Start(); };
                el.MouseLeftButtonUp += (_, __) => { if (_flyPin == g.Id) { HideFly(true); return; } _flyPin = g.Id; ShowFly(g); };
                _groupEls[g] = el;
                W.Toolbox.Children.Add(el);
            }
            // Bấm ra ngoài bảng công cụ đang ghim thì đóng
            W.PreviewMouseDown += (_, e) =>
            {
                if (_fly == null || _fly.Visibility != Visibility.Visible) return;
                var src = e.OriginalSource as DependencyObject;
                if (!IsInside(src, _fly) && !IsInside(src, W.Toolbox)) HideFly(true);
            };
        }

        private static bool IsInside(DependencyObject child, DependencyObject parent)
        {
            for (var d = child; d != null; d = d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (d == parent) return true;
            return false;
        }

        private void ShowFly(DGroup g)
        {
            foreach (var kv in _groupEls)
            {
                var on = kv.Key == g;
                kv.Value.Background = on ? (_flyPin == g.Id ? AccentSoft : Panel2) : Brushes.Transparent;
                kv.Value.BorderBrush = on ? Accent : Brushes.Transparent;
            }
            _flyGroup = g;
            if (_fly == null)
            {
                _fly = new Border { Width = 236, Background = Hex("#2A2A2D"), BorderBrush = Line2, BorderThickness = new Thickness(1) };
                _fly.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 22, ShadowDepth = 8, Opacity = .55, Color = Colors.Black };
                _fly.MouseEnter += (_, __) => _flyTimer.Stop();
                _fly.MouseLeave += (_, __) => { if (!_dragging && _flyPin == null) _flyTimer.Start(); };
                W.FlyLayer.Children.Add(_fly);
            }
            var head = new DockPanel { Margin = new Thickness(10, 8, 8, 8) };
            var pin = IconToggle("pin", "Ghim bảng công cụ", _flyPin == g.Id, on => { _flyPin = on ? g.Id : null; ShowFly(g); });
            pin.Width = 20; pin.Height = 20;
            DockPanel.SetDock(pin, Dock.Right); head.Children.Add(pin);
            head.Children.Add(HStack(new Border { Width = 3, Height = 14, Background = Accent, Margin = new Thickness(0, 0, 8, 0) }, Txt(g.Name, 13, Brushes.White, true)));
            var grid = new UniformGrid { Columns = 3, Margin = new Thickness(6) };
            foreach (var t in g.Tools)
            {
                var tile = new Border { CornerRadius = new CornerRadius(3), Padding = new Thickness(2, 8, 2, 6), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = $"{t.N} – kéo vào luồng hoặc double-click", Tag = t.K };
                var lbl = Txt(t.N, 11, Hex("#CFCFCF"), wrap: true); lbl.TextAlignment = TextAlignment.Center; lbl.HorizontalAlignment = HorizontalAlignment.Center; lbl.Margin = new Thickness(0, 5, 0, 0);
                var ic = Icon(t.I, 24, g.Brush); ic.HorizontalAlignment = HorizontalAlignment.Center;
                tile.Child = VStack(ic, lbl);
                tile.MouseEnter += (_, __) => { tile.Background = AccentSoft; lbl.Foreground = Brushes.White; };
                tile.MouseLeave += (_, __) => { tile.Background = Brushes.Transparent; lbl.Foreground = Hex("#CFCFCF"); };
                Point start = default;
                tile.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    start = e.GetPosition(W);
                    if (e.ClickCount == 2) { QuickAdd(t.K); if (_flyPin == null) HideFly(false); e.Handled = true; }
                };
                tile.PreviewMouseMove += (_, e) =>
                {
                    if (e.LeftButton != MouseButtonState.Pressed || _dragging) return;
                    var d = e.GetPosition(W) - start;
                    if (Math.Abs(d.X) < 4 && Math.Abs(d.Y) < 4) return;
                    _dragging = true;
                    // Bảng "trong suốt" khi đang kéo để thả được vào khu vực luồng bên dưới (nguồn kéo vẫn phải còn trong cây giao diện)
                    if (_flyPin == null) { _fly.Opacity = 0; _fly.IsHitTestVisible = false; }
                    try { DragDrop.DoDragDrop(tile, new DataObject(ToolFormat, t.K), DragDropEffects.Copy); }
                    finally { _dragging = false; _fly.Opacity = 1; _fly.IsHitTestVisible = true; if (_flyPin == null) HideFly(false); }
                };
                grid.Children.Add(tile);
            }
            var hint = Txt("Kéo thả vào khu vực luồng · Double-click: thêm & tự nối · Click nhóm để ghim", 11, Muted, wrap: true);
            hint.Margin = new Thickness(10, 6, 10, 8);
            _fly.Child = VStack(head, new Border { Height = 1, Background = Line }, grid, new Border { Height = 1, Background = Line }, hint);
            _fly.Visibility = Visibility.Visible; _fly.Opacity = 1; _fly.IsHitTestVisible = true;
            _fly.UpdateLayout();
            var el = _groupEls[g];
            var top = el.TranslatePoint(new Point(0, 0), W.Root).Y - 8;
            top = Math.Max(74, Math.Min(top, W.Root.ActualHeight - _fly.ActualHeight - 30));
            System.Windows.Controls.Canvas.SetLeft(_fly, el.TranslatePoint(new Point(el.ActualWidth, 0), W.Root).X);
            System.Windows.Controls.Canvas.SetTop(_fly, top);
        }

        private void HideFly(bool force)
        {
            if (_flyPin != null && !force) return;
            _flyPin = null;
            if (_fly != null) _fly.Visibility = Visibility.Collapsed;
            foreach (var kv in _groupEls) { kv.Value.Background = Brushes.Transparent; kv.Value.BorderBrush = Brushes.Transparent; }
        }

        // ---------------- ③ tab luồng, tổng quan, ⑧ thanh công cụ luồng ----------------

        private StackPanel _flowTabs;
        private ToggleButton _fovBtn;

        private void RenderTabs()
        {
            var h = W.FlowHeader;
            if (_flowTabs == null)
            {
                _fovBtn = IconToggle("network", "Tổng quan các luồng", false, on => { W.Fov.Visibility = on ? Visibility.Visible : Visibility.Collapsed; RenderFov(); });
                DockPanel.SetDock(_fovBtn, Dock.Left); h.Children.Add(_fovBtn);
                var right = HStack(IconBtn("arrange", "Sắp xếp tự động", Arrange), IconBtn("fit", "Vừa khung", () => Canvas.Fit()));
                DockPanel.SetDock(right, Dock.Right); h.Children.Add(right);
                _flowTabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 0, 0, 0) };
                // Nhiều luồng / cửa sổ hẹp: tab cuộn ngang bằng con lăn chuột thay vì tràn xuống dưới nút bên phải
                var sv = new ScrollViewer { Content = _flowTabs, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
                sv.PreviewMouseWheel += (_, e) => { sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta / 2.0); e.Handled = true; };
                h.Children.Add(sv);
            }
            _flowTabs.Children.Clear(); _verLabels.Clear();
            for (var i = 0; i < Sol.Flows.Count; i++)
            {
                var idx = i; var f = Sol.Flows[i]; var on = i == Sol.Cur;
                var name = Txt(f.Name, 12, on ? Brushes.White : Muted, true); name.Margin = new Thickness(0, 0, 4, 0);
                if (!f.Enabled) { name.TextDecorations = TextDecorations.Strikethrough; name.Opacity = .6; }
                var run = IconBtn("play", "Chạy luồng một lần", () => RunOnce(new List<DFlow> { f }), 20, 20, Ok); run.Background = Ok;
                var loop = IconBtn("playLoop", "Chạy luồng liên tục", () => RunLoop(new List<DFlow> { f }), 20, 20, Ok); loop.Background = Ok;
                var tab = new Border
                {
                    Padding = new Thickness(10, 0, 4, 0), BorderThickness = new Thickness(0, 0, 0, 2), BorderBrush = on ? Accent : Brushes.Transparent,
                    Background = on ? new SolidColorBrush(Color.FromArgb(10, 255, 255, 255)) : Brushes.Transparent, Cursor = Cursors.Hand,
                };
                tab.Child = HStack(name, VersionTag(f, tab), run, loop);
                tab.MouseLeftButtonDown += (_, e) => { if (e.ClickCount == 2) RenameFlow(f); else if (idx != Sol.Cur) SwitchFlow(idx); };
                tab.MouseRightButtonUp += (_, e) => { FlowMenu(f); e.Handled = true; };
                _flowTabs.Children.Add(tab);
                if (on) tab.Loaded += (_, __) => tab.BringIntoView();
            }
            var add = IconBtn("plus", "Thêm luồng", AddFlow); add.VerticalAlignment = VerticalAlignment.Center;
            _flowTabs.Children.Add(add);
            UpdTitle(); UpdVersionLabels();
        }

        public void SwitchFlow(int i)
        {
            ClosePanel(null); Sel = null; SelEdge = null; Sol.Cur = i; HistIdx = null; UpdHistBadge(); DemoFrame.SetPose(Frame);
            W.Fov.Visibility = Visibility.Collapsed; if (_fovBtn != null) _fovBtn.IsChecked = false;
            RenderFlow(); RefreshSel();
        }

        private void AddFlow()
        {
            if (!CanEdit()) return;
            PushUndo(); var f = DSolution.MkFlow("Luồng " + (Sol.Flows.Count + 1)); f.Id = Bridge.NewFlowId(Recipe ?? "_", Sol.Flows); SeedFlow(f, "general"); Sol.Flows.Add(f);
            SwitchFlow(Sol.Flows.Count - 1); Log($"Thêm {f.Name}");
        }

        private void RenameFlow(DFlow f)
        {
            if (!CanEdit()) return;
            Prompt("Đổi tên luồng", "Tên luồng", f.Name, v => { PushUndo(); f.Name = v; RenderTabs(); RenderFov(); });
        }

        private void ImportFlow()
        {
            var dlg = new OpenFileDialog { Filter = "Luồng (*.vflow)|*.vflow" };
            if (dlg.ShowDialog(W) != true || !CanEdit()) return;
            try
            {
                PushUndo(); var f = DSolution.FlowFromJson(File.ReadAllText(dlg.FileName)); f.Id = Bridge.NewFlowId(Recipe ?? "_", Sol.Flows); f.View = null;
                Sol.Flows.Add(f); SwitchFlow(Sol.Flows.Count - 1); Toast("Đã nhập " + f.Name);
            }
            catch (Exception) { Toast("Tệp luồng không hợp lệ"); }
        }

        private void FlowMenu(DFlow f) => ShowMenu(new[]
        {
            new MI { Hd = Bridge.VersionLabel(f).Long.Split('\n')[0] },
            new MI { T = "Kích hoạt…", Icon = "check", Dis = Recipe == null, Fn = () => ActivateFlow(f) },
            new MI { T = "So sánh với bản đang chạy…", Icon = "stats", Dis = Bridge.Active(f) == null, Fn = () => CompareFlow(f) },
            MI.S,
            new MI { T = "Xuất luồng", Icon = "save", Fn = () =>
                {
                    var dlg = new SaveFileDialog { Filter = "Luồng (*.vflow)|*.vflow", FileName = f.Name + ".vflow" };
                    if (dlg.ShowDialog(W) == true) { File.WriteAllText(dlg.FileName, DSolution.FlowJson(f)); Toast("Đã xuất " + f.Name); }
                } },
            new MI { T = "Sao chép luồng", Icon = "copy", Fn = () =>
                {
                    if (!CanEdit()) return;
                    PushUndo(); var c = DSolution.FlowFromJson(DSolution.FlowJson(f)); c.Id = Bridge.NewFlowId(Recipe ?? "_", Sol.Flows); c.Name = f.Name + " (bản sao)"; c.View = null;
                    foreach (var n in c.Nodes)
                    {
                        var old = n.Id; n.Id = "n" + (++Sol.Nid);
                        foreach (var e in c.Edges) { if (e.From == old) e.From = n.Id; if (e.To == old) e.To = n.Id; }
                    }
                    Sol.Flows.Add(c); SwitchFlow(Sol.Flows.Count - 1);
                } },
            new MI { T = "Xóa luồng", Icon = "trash", Dis = Sol.Flows.Count < 2, Fn = () =>
                {
                    if (!CanEdit()) return;
                    Confirm($"Xóa {f.Name}?", () => { PushUndo(); Sol.Flows.Remove(f); SwitchFlow(0); });
                } },
            MI.S,
            new MI { T = $"Khoảng chạy liên tục: {f.Interval} ms", Icon = "clock", Fn = () =>
                { if (CanEdit()) Prompt("Khoảng chạy liên tục", "Khoảng nghỉ giữa 2 lần chạy (ms)", f.Interval.ToString(), v => { if (int.TryParse(v, out var ms)) f.Interval = Math.Max(0, ms); }); } },
            new MI { T = "Dừng luồng khi gặp NG", Check = f.StopOnNG, Fn = () => { if (!CanEdit()) return; f.StopOnNG = !f.StopOnNG; Toast(f.StopOnNG ? "Luồng sẽ dừng tại module NG đầu tiên" : "Luồng chạy hết dù có NG"); } },
            new MI { T = f.Enabled ? "Tắt luồng" : "Bật luồng", Icon = f.Enabled ? "stop" : "play", Fn = () => { if (!CanEdit()) return; f.Enabled = !f.Enabled; RenderTabs(); RenderFov(); UpdStatus(); } },
            MI.S,
            new MI { T = "Đổi tên", K = "Double-click", Icon = "edit", Fn = () => RenameFlow(f) },
        });

        private void RenderFov()
        {
            var box = W.FovCards; box.Children.Clear();
            for (var i = 0; i < Sol.Flows.Count; i++)
            {
                var idx = i; var f = Sol.Flows[i]; var on = i == Sol.Cur;
                var head = new DockPanel { Background = Hex("#232326"), Height = 34, Cursor = Cursors.Hand };
                var chev = Icon("chevR", 14, Muted); chev.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(chev, Dock.Right); head.Children.Add(chev);
                var nm = Txt(f.Name, 13, Brushes.White, true); nm.Margin = new Thickness(10, 0, 0, 0); head.Children.Add(nm);
                head.MouseLeftButtonUp += (_, __) => SwitchFlow(idx);
                var body = HStack(IconBtn("play", "Chạy một lần", () => RunOnce(new List<DFlow> { f })), IconBtn("playLoop", "Chạy liên tục", () => RunLoop(new List<DFlow> { f })), Sep(18), Txt($"{f.Nodes.Count} module", 12, Muted));
                body.Margin = new Thickness(10);
                var foot = new DockPanel { Margin = new Thickness(10, 8, 10, 8) };
                var swt = Switch(f.Enabled, v => { if (!CanEdit()) { RenderFov(); return; } f.Enabled = v; RenderTabs(); UpdStatus(); });
                DockPanel.SetDock(swt, Dock.Right); foot.Children.Add(swt);
                foot.Children.Add(Txt($"{f.Runs} lần\n{(f.LastMs ?? 0):0.00} ms", 12, Muted, wrap: true));
                box.Children.Add(new Border
                {
                    Width = 210, Margin = new Thickness(0, 0, 18, 18), Background = Hex("#2D2D31"), BorderBrush = on ? Accent : Line2, BorderThickness = new Thickness(on ? 2 : 1), CornerRadius = new CornerRadius(4),
                    Child = VStack(head, body, new Border { Height = 1, Background = Line }, foot),
                });
            }
        }

        private TextBlock _fbState, _fbFlow, _fbTool, _fbAlg, _fbRuns, _zoomPct;
        private Ellipse _fbDot;
        private Slider _zoom;
        private bool _zoomBusy;

        private void UpdFlowBar()
        {
            var bar = W.FlowBar;
            if (_fbState == null)
            {
                _fbDot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0) };
                _fbState = Txt("", 12, Fg); _fbFlow = Txt("", 12, Muted); _fbTool = Txt("", 12, Muted); _fbAlg = Txt("", 12, Muted); _fbRuns = Txt("", 12, Muted);
                var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                right.Children.Add(IconToggle("map", "Bản đồ thu nhỏ", true, on => Mini.Visibility = on ? Visibility.Visible : Visibility.Collapsed));
                right.Children.Add(IconBtn("zoomOut", "Thu nhỏ", () => Canvas.ZoomBy(1 / 1.15)));
                _zoom = new Slider { Width = 90, Minimum = 30, Maximum = 200, Value = 100, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
                _zoom.ValueChanged += (_, __) => { if (!_zoomBusy) Canvas.SetZoom(_zoom.Value / 100); };
                right.Children.Add(_zoom);
                right.Children.Add(IconBtn("zoomIn", "Phóng to", () => Canvas.ZoomBy(1.15)));
                _zoomPct = Txt("100%", 12, Muted); _zoomPct.Width = 40; _zoomPct.TextAlignment = TextAlignment.Right; right.Children.Add(_zoomPct);
                DockPanel.SetDock(right, Dock.Right); bar.Children.Add(right);
                // Hẹp thì ẩn bớt mục cuối (số lần chạy, thuật toán…) thay vì để chữ chạy đè xuống dưới nút thu phóng
                var left = new FitRow { VerticalAlignment = VerticalAlignment.Center };
                left.Children.Add(HStack(_fbDot, _fbState));
                foreach (var t in new[] { _fbFlow, _fbTool, _fbAlg, _fbRuns }) { t.Margin = new Thickness(14, 0, 0, 0); left.Children.Add(t); }
                bar.Children.Add(left);
            }
            var fl = Sol.F;
            var run = Cont || Running;
            _fbDot.Fill = run ? Accent : Ok;
            _fbState.Text = Cont ? "Đang chạy liên tục" : Running ? "Đang chạy" : "Cấu hình hoàn tất";
            string Ms(double? v) => v == null ? "—" : v.Value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            _fbFlow.Text = $"Luồng: {Ms(fl.LastMs)} ms"; _fbTool.Text = $"Công cụ: {Ms(fl.ToolMs)} ms"; _fbAlg.Text = $"Thuật toán: {Ms(fl.AlgMs)} ms"; _fbRuns.Text = $"Số lần chạy: {fl.Runs}";
            UpdZoomText();
        }

        private void UpdZoomText()
        {
            var v = Sol?.F.View; if (v == null || _zoom == null) return;
            _zoomBusy = true; _zoom.Value = Math.Round(v.S * 100); _zoomBusy = false;
            _zoomPct.Text = Math.Round(v.S * 100) + "%";
        }

        // ---------------- ⑥ thanh trạng thái ----------------

        private StackPanel _sbLeft;
        private TextBlock _clock;

        private void BuildStatusBar()
        {
            var sb = W.StatusBar; sb.Children.Clear();
            var right = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(right, Dock.Right); sb.Children.Add(right);
            _sbDevices = new StackPanel { Orientation = Orientation.Horizontal };
            right.Children.Add(_sbDevices);
            _clock = Txt(DateTime.Now.ToString("HH:mm:ss")); _clock.FontFamily = Mono;
            right.Children.Add(new Border { Padding = new Thickness(10, 0, 4, 0), Child = _clock });
            _sbLeft = new StackPanel { Orientation = Orientation.Horizontal };
            sb.Children.Add(_sbLeft);
            UpdStatus();
        }

        private static Ellipse Dot(Brush b) => new Ellipse { Width = 8, Height = 8, Fill = b, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        private static Border Item(UIElement c, bool last = false) => new Border { Padding = new Thickness(10, 0, 10, 0), BorderBrush = R("LineBrush"), BorderThickness = new Thickness(0, 0, last ? 0 : 1, 0), Child = c };

        public void UpdStatus()
        {
            if (_sbLeft == null || Sol == null) return;
            _sbLeft.Children.Clear();
            var run = Cont || Running;
            _sbLeft.Children.Add(Item(HStack(Dot(Auto ? Ok : run ? Accent : Ok), Txt(Auto ? "Sản xuất · chờ trigger PLC" : Cont ? "Đang chạy liên tục" : Running ? "Đang chạy" : "Sẵn sàng"))));
            _sbLeft.Children.Add(Item(Txt($"Lần chạy: {Cycle}")));
            var c = HStack(Txt($"OK {OkCount}", 12, Ok), Txt($"   NG {NgCount}", 12, Ng));
            if (Cycle > 0) c.Children.Add(Txt($"   · Tỷ lệ OK {OkCount * 100.0 / Cycle:0.0}%", 12, Muted));
            _sbLeft.Children.Add(Item(c));
            _sbLeft.Children.Add(Item(Txt($"Khung hình #{Frame?.No}")));
            _sbLeft.Children.Add(Item(Txt($"{Sol.Flows.Count(f => f.Enabled)}/{Sol.Flows.Count} luồng bật")));
        }

        // ---------------- màn của bản trước ----------------

        private void ShowLegacy(string page)
        {
            var on = page != null;
            W.Workspace.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            W.LegacyHost.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            W.LegacyReview.Visibility = page == "review" ? Visibility.Visible : Visibility.Collapsed;
            W.LegacyHistory.Visibility = page == "history" ? Visibility.Visible : Visibility.Collapsed;
            W.LegacyStats.Visibility = page == "stats" ? Visibility.Visible : Visibility.Collapsed;
            W.LegacyTitle.Text = page == "review" ? "Duyệt ca" : page == "history" ? "Lịch sử / truy vết" : page == "stats" ? "Thống kê" : "";
            var vm = W.Vm;
            if (page == "review") vm.IsReviewPage = true;
            else if (page == "history") vm.IsHistoryPage = true;
            else if (page == "stats") vm.IsStatsPage = true;
            else { vm.IsReviewPage = false; vm.IsHistoryPage = false; vm.IsStatsPage = false; }
        }

        // ---------------- phím tắt ----------------

        private void OnKey(object sender, KeyEventArgs e)
        {
            var typing = e.OriginalSource is TextBox || e.OriginalSource is ComboBox || e.OriginalSource is ComboBoxItem;
            var ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (W.LegacyHost.Visibility == Visibility.Visible) return; // màn bản trước tự xử lý phím
            if (e.Key == Key.F5) { if (!Cont) RunOnce(); e.Handled = true; return; }
            if (e.Key == Key.F6) { RunLoop(); e.Handled = true; return; }
            if (e.Key == Key.Escape)
            {
                HideMenus();
                if (CloseTopWin()) { e.Handled = true; return; }
                if (View != null && View.Tool != "pointer") { View.SetTool("pointer"); e.Handled = true; return; }
                StopRun(); e.Handled = true; return;
            }
            if (ctrl && e.Key == Key.S) { SaveFile(); e.Handled = true; return; }
            if (ctrl && e.Key == Key.O) { OpenFile(); e.Handled = true; return; }
            if (typing) return;
            if (ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; return; }
            if (ctrl && e.Key == Key.Y) { Redo(); e.Handled = true; return; }
            if (HasModal) return;
            if (e.Key == Key.Delete) { DelSelection(); e.Handled = true; return; }
            if (e.Key == Key.F2 && Sel != null) { RenameNode(Sel); e.Handled = true; return; }
            if (ctrl && e.Key == Key.D && Sel != null) { DupNode(Sel); e.Handled = true; }
        }

        // ---------------- màu nhấn ----------------

        public void SetAccent(string hex)
        {
            DemoSettings.Cur.Accent = hex; DemoSettings.Save();
            Toast("Đã lưu màu nhấn – khởi động lại app để áp dụng cho toàn bộ giao diện");
        }
    }
}
