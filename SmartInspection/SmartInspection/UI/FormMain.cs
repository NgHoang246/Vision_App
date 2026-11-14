using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartInspection
{
    public class FormMain : Form
    {
        private InspectionEngine engine;
        private PlcService plc;
        private readonly List<PointView> views = new List<PointView>();
        private readonly HashSet<int> livePoints = new HashSet<int>();
        private bool autoMode;
        private int zoomedIndex = -1;

        private Label lblTitle, lblCycle, lblTotal, lblOk, lblNg, lblYield, lblPlc, lblCams, lblExcel, lblMode;
        private ComboBox cboRecipe;
        private Button btnAuto, btnRunAll, btnSettings, btnReset;
        private TableLayoutPanel grid;
        private ListBox lstLog;
        private Timer statusTimer;

        public FormMain()
        {
            Text = "Smart Inspection";
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(1024, 700);
            Font = Theme.Normal;
            BackColor = Theme.Panel;
            KeyPreview = true;
            BuildUi();
            AppLog.Message += OnAppLog;
        }

        // ------------------------------------------------------------------
        // Giao diện
        // ------------------------------------------------------------------
        private void BuildUi()
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, BackColor = Theme.Header, Padding = new Padding(4), WrapContents = false };
            lblTitle = new Label { AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 15f, FontStyle.Bold), Margin = new Padding(8, 9, 20, 0), Text = "SMART INSPECTION" };
            top.Controls.Add(lblTitle);
            top.Controls.Add(new Label { AutoSize = true, ForeColor = Color.Gainsboro, Margin = new Padding(4, 15, 2, 0), Text = "Recipe:" });
            cboRecipe = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, Font = new Font("Segoe UI", 11f), Margin = new Padding(4, 11, 12, 0) };
            cboRecipe.SelectionChangeCommitted += (s, e) => ChangeRecipe(cboRecipe.SelectedItem as string);
            top.Controls.Add(cboRecipe);
            btnAuto = Theme.Button("AUTO", (s, e) => ToggleAuto(), 110, Theme.Ok);
            btnRunAll = Theme.Button(L.T("CHẠY TẤT CẢ (F5)", "RUN ALL (F5)"), (s, e) => RunAllManual(), 160, Theme.Accent);
            btnReset = Theme.Button(L.T("RESET CHU KỲ", "RESET CYCLE"), (s, e) => { engine.ResetCycle(); UpdateCycleLabel(null); }, 130);
            btnSettings = Theme.Button(L.T("CÀI ĐẶT", "SETTINGS"), (s, e) => OpenSettings(), 110);
            top.Controls.Add(btnAuto);
            top.Controls.Add(btnRunAll);
            top.Controls.Add(btnReset);
            top.Controls.Add(btnSettings);
            top.Controls.Add(Theme.Button("LOG EXCEL", (s, e) => OpenFolder(engine.LogFolder()), 110));
            top.Controls.Add(Theme.Button(L.T("ẢNH", "IMAGES"), (s, e) => OpenFolder(engine.ImageRoot), 90));

            // Cột phải: kết quả + bộ đếm + trạng thái
            var right = new TableLayoutPanel { Dock = DockStyle.Right, Width = 300, ColumnCount = 1, BackColor = Color.White, Padding = new Padding(8) };
            lblCycle = new Label { Dock = DockStyle.Fill, Height = 120, Font = new Font("Segoe UI", 44f, FontStyle.Bold), ForeColor = Color.White, BackColor = Theme.Idle, TextAlign = ContentAlignment.MiddleCenter, Text = "READY" };
            lblMode = new Label { Dock = DockStyle.Fill, Height = 30, Font = Theme.Bold, TextAlign = ContentAlignment.MiddleCenter, Text = "MANUAL" };
            lblTotal = CounterLabel();
            lblOk = CounterLabel();
            lblNg = CounterLabel();
            lblYield = CounterLabel();
            var btnResetCount = Theme.SmallButton(L.T("Reset bộ đếm", "Reset counters"), (s, e) =>
            {
                if (MessageBox.Show(L.T("Reset bộ đếm?", "Reset counters?"), Text, MessageBoxButtons.YesNo) == DialogResult.Yes) engine.ResetCounters();
            }, 280);
            lblPlc = StatusLabel();
            lblCams = StatusLabel();
            lblExcel = StatusLabel();
            lblExcel.Height = 60;
            foreach (Control c in new Control[] { lblCycle, lblMode, lblTotal, lblOk, lblNg, lblYield, btnResetCount, lblPlc, lblCams, lblExcel })
            {
                right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                right.Controls.Add(c);
            }
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            lstLog = new ListBox { Dock = DockStyle.Bottom, Height = 140, Font = new Font("Consolas", 9f), IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 16 };
            lstLog.DrawItem += DrawLogItem;

            grid = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(3), BackColor = Theme.Panel };

            Controls.Add(grid);
            Controls.Add(lstLog);
            Controls.Add(right);
            Controls.Add(top);

            statusTimer = new Timer { Interval = 1000 };
            statusTimer.Tick += (s, e) => UpdateStatus();
        }

        private static Label CounterLabel()
        {
            return new Label { Dock = DockStyle.Fill, Height = 34, Font = new Font("Segoe UI", 14f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        }

        private static Label StatusLabel()
        {
            return new Label { Dock = DockStyle.Fill, Height = 40, Font = Theme.Normal, ForeColor = Theme.Idle, TextAlign = ContentAlignment.TopLeft };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Cursor = Cursors.WaitCursor;
            try
            {
                var cfg = AppConfig.Load();
                engine = new InspectionEngine(cfg);
                engine.PointCompleted += r => UI(() => OnPointCompleted(r));
                engine.CycleCompleted += c => UI(() => OnCycleCompleted(c));
                engine.CountersChanged += () => UI(UpdateCounters);
                Task.Run(() => ImageUtil.CleanOldImages(engine.ImageRoot, cfg.General.KeepImageDays));
                engine.OpenCameras();
                engine.LoadRecipe(cfg.CurrentRecipe);
                CreatePlc();
                ReloadRecipeList();
                BuildViews();
                UpdateCounters();
                UpdateStatus();
                statusTimer.Start();
            }
            catch (Exception ex)
            {
                AppLog.Error(L.T("Khởi động: ", "Startup: ") + ex);
                MessageBox.Show(L.T("Lỗi khởi động: ", "Startup error: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { Cursor = Cursors.Default; }
        }

        private void CreatePlc()
        {
            if (plc != null) plc.Dispose();
            plc = new PlcService(engine, engine.Config.Plc);
            plc.StatusChanged += () => UI(UpdateStatus);
        }

        private void ReloadRecipeList()
        {
            cboRecipe.Items.Clear();
            var list = engine.Config.ListRecipes();
            if (!list.Contains(engine.Recipe.Name)) list.Add(engine.Recipe.Name);
            foreach (var r in list) cboRecipe.Items.Add(r);
            cboRecipe.SelectedItem = engine.Recipe.Name;
            lblTitle.Text = engine.Config.General.MachineName;
            Text = $"{engine.Config.General.MachineName} - {engine.Recipe.Name}";
        }

        private void BuildViews()
        {
            StopAllLive();
            grid.SuspendLayout();
            foreach (var v in views) v.Dispose();
            views.Clear();
            grid.Controls.Clear();
            grid.RowStyles.Clear();
            grid.ColumnStyles.Clear();
            zoomedIndex = -1;

            var points = engine.Recipe.Points;
            var shown = Enumerable.Range(0, points.Count).Where(i => points[i].Enabled).ToList();
            int n = Math.Max(1, shown.Count);
            int cols = engine.Config.General.DisplayColumns > 0 ? engine.Config.General.DisplayColumns : (int)Math.Ceiling(Math.Sqrt(n));
            int rows = (int)Math.Ceiling(n / (double)cols);
            grid.ColumnCount = cols;
            grid.RowCount = rows;
            for (int c = 0; c < cols; c++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cols));
            for (int r = 0; r < rows; r++) grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / rows));

            for (int k = 0; k < shown.Count; k++)
            {
                var v = new PointView(shown[k], points[shown[k]]) { Dock = DockStyle.Fill };
                v.Command += OnViewCommand;
                views.Add(v);
                grid.Controls.Add(v, k % cols, k / cols);
            }
            grid.ResumeLayout();
            UpdateCycleLabel(null);
        }

        private PointView ViewOf(int pointIndex) { return views.FirstOrDefault(v => v.PointIndex == pointIndex); }

        public ICogImage LastImageOf(int pointIndex)
        {
            var v = ViewOf(pointIndex);
            return v == null ? null : v.LastImage;
        }

        // Phóng to 1 ô (double-click tiêu đề) / trở về lưới
        private void ToggleZoom(PointView v)
        {
            int cols = grid.ColumnCount, rows = grid.RowCount;
            zoomedIndex = zoomedIndex == v.PointIndex ? -1 : v.PointIndex;
            var pos = grid.GetPositionFromControl(v);
            for (int c = 0; c < cols; c++) grid.ColumnStyles[c].Width = zoomedIndex < 0 ? 100f / cols : (c == pos.Column ? 100f : 0f);
            for (int r = 0; r < rows; r++) grid.RowStyles[r].Height = zoomedIndex < 0 ? 100f / rows : (r == pos.Row ? 100f : 0f);
        }

        // ------------------------------------------------------------------
        // Lệnh
        // ------------------------------------------------------------------
        private void OnViewCommand(PointView v, string cmd)
        {
            if (cmd == "zoom") { ToggleZoom(v); return; }
            if (cmd == "record")
            {
                // Lưu lựa chọn graphic vào recipe, áp dụng cho các lần chạy sau
                var point = engine.Recipe.Points[v.PointIndex];
                point.DisplayRecord = v.DisplayRecord;
                try { engine.Config.SaveRecipe(engine.Recipe); }
                catch (Exception ex) { AppLog.Error(L.T("Lỗi lưu recipe: ", "Recipe save error: ") + ex.Message); }
                AppLog.Info(L.F("{0}: hiển thị graphic '{1}'", "{0}: display graphic '{1}'", point.Name,
                    string.IsNullOrEmpty(v.DisplayRecord) ? L.T("mặc định", "default") : v.DisplayRecord));
                return;
            }
            if (autoMode) { AppLog.Error(L.T("Đang ở chế độ AUTO - dừng AUTO trước khi thao tác tay.", "AUTO mode is running - stop AUTO before manual operation.")); return; }
            switch (cmd)
            {
                case "run": RunPointManual(v.PointIndex, null); break;
                case "file":
                    using (var dlg = new OpenFileDialog { Filter = ImageUtil.FileFilter, Multiselect = false })
                    {
                        if (dlg.ShowDialog() != DialogResult.OK) return;
                        try { RunPointManual(v.PointIndex, ImageUtil.LoadImage(dlg.FileName)); }
                        catch (Exception ex) { AppLog.Error(ex.Message); }
                    }
                    break;
                case "live": ToggleLive(v); break;
                case "edit": EditToolBlock(v.PointIndex); break;
            }
        }

        private void RunPointManual(int index, ICogImage image)
        {
            if (engine.IsBusy) return;
            StopLive(index);
            var v = ViewOf(index);
            if (v != null) v.ShowBusy();
            Task.Run(() => engine.RunPoint(index, image));
        }

        private void RunAllManual()
        {
            if (autoMode || engine == null || engine.IsBusy) return;
            StopAllLive();
            foreach (var v in views) v.ShowBusy();
            Task.Run(() => engine.RunAll());
        }

        private void ToggleLive(PointView v)
        {
            if (livePoints.Contains(v.PointIndex)) { StopLive(v.PointIndex); return; }
            var p = engine.Recipe.Points[v.PointIndex];
            IGrabber cam = engine.GetCamera(p.CameraName);
            if (cam == null) { AppLog.Error(L.F("Camera '{0}' không khả dụng.", "Camera '{0}' is not available.", p.CameraName)); return; }
            // Mỗi camera chỉ Live cho 1 ô
            foreach (int other in livePoints.ToList())
                if (engine.Recipe.Points[other].CameraName == p.CameraName) StopLive(other);
            cam.LiveImage += v.ShowLiveImageSafe;
            if (!cam.StartLive())
            {
                cam.LiveImage -= v.ShowLiveImageSafe;
                AppLog.Error(L.F("{0}: không bật được Live.", "{0}: cannot start Live.", cam.Name));
                return;
            }
            livePoints.Add(v.PointIndex);
            v.SetLive(true);
        }

        private void StopLive(int index)
        {
            if (!livePoints.Remove(index)) return;
            var p = engine.Recipe.Points[index];
            var v = ViewOf(index);
            IGrabber cam = engine.GetCamera(p.CameraName);
            if (cam != null)
            {
                if (v != null) cam.LiveImage -= v.ShowLiveImageSafe;
                cam.StopLive();
            }
            if (v != null) v.SetLive(false);
        }

        private void StopAllLive()
        {
            foreach (int i in livePoints.ToList()) StopLive(i);
        }

        private void EditToolBlock(int index)
        {
            var p = engine.Recipe.Points[index];
            StopAllLive();
            CogToolBlock current = engine.GetToolBlock(index);
            CogToolBlock copy = current == null ? null : (CogToolBlock)CogSerializer.DeepCopyObject(current);
            using (var f = new FormToolBlockEditor(p.Name, engine.ToolBlockPath(p), p.InputImageTerminal, copy, LastImageOf(index), engine.ManualGrabber(p)))
            {
                f.ShowDialog(this);
                if (f.Saved) engine.SetToolBlock(index, f.ToolBlock, false);
            }
        }

        private void ToggleAuto()
        {
            if (engine == null) return;
            if (!autoMode)
            {
                if (!engine.Config.Plc.Enabled &&
                    MessageBox.Show(L.T("PLC chưa được bật trong Cài đặt. Vẫn vào AUTO (chỉ khóa thao tác tay)?",
                        "PLC is not enabled in Settings. Enter AUTO anyway (only locks manual operation)?"), Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
                    return;
                StopAllLive();
                autoMode = true;
                plc.Start();
                AppLog.Info(L.T("Vào chế độ AUTO", "AUTO mode started"));
            }
            else
            {
                autoMode = false;
                plc.Stop();
                AppLog.Info(L.T("Dừng AUTO", "AUTO mode stopped"));
            }
            btnAuto.Text = autoMode ? "STOP" : "AUTO";
            btnAuto.BackColor = autoMode ? Theme.Ng : Theme.Ok;
            btnRunAll.Enabled = btnSettings.Enabled = btnReset.Enabled = cboRecipe.Enabled = !autoMode;
            lblMode.Text = autoMode ? "AUTO" : "MANUAL";
            lblMode.BackColor = autoMode ? Theme.Ok : Color.Transparent;
            lblMode.ForeColor = autoMode ? Color.White : Color.Black;
            UpdateStatus();
        }

        private void ChangeRecipe(string name)
        {
            if (string.IsNullOrEmpty(name) || name == engine.Recipe.Name) return;
            if (MessageBox.Show(L.F("Đổi sang recipe '{0}'?", "Switch to recipe '{0}'?", name), Text, MessageBoxButtons.YesNo) != DialogResult.Yes)
            {
                cboRecipe.SelectedItem = engine.Recipe.Name;
                return;
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                StopAllLive();
                engine.LoadRecipe(name);
                engine.Config.Save();
                ReloadRecipeList();
                BuildViews();
            }
            finally { Cursor = Cursors.Default; }
        }

        private void OpenSettings()
        {
            if (autoMode || engine.IsBusy) return;
            StopAllLive();
            using (var f = new FormSettings(engine))
            {
                f.ShowDialog(this);
                if (!f.Applied) { ReloadRecipeList(); return; }
            }
            Cursor = Cursors.WaitCursor;
            try
            {
                engine.OpenCameras();
                engine.LoadRecipe(engine.Recipe.Name);
                CreatePlc();
                ReloadRecipeList();
                BuildViews();
                AppLog.Info(L.T("Đã áp dụng cài đặt mới.", "New settings applied."));
            }
            finally { Cursor = Cursors.Default; }
            AskRestartForLanguage();
        }

        // Ngôn ngữ áp dụng khi khởi động lại (giao diện đã tạo theo ngôn ngữ cũ)
        private void AskRestartForLanguage()
        {
            AppLanguage chosen = engine.Config.General.Language;
            if (chosen == L.Current) return;
            bool toEnglish = chosen == AppLanguage.English;
            string msg = toEnglish
                ? "Ngôn ngữ đã đổi sang English. Khởi động lại phần mềm ngay?\r\nLanguage changed to English. Restart the software now?"
                : "Language changed to Vietnamese. Restart the software now?\r\nNgôn ngữ đã đổi sang Tiếng Việt. Khởi động lại phần mềm ngay?";
            if (MessageBox.Show(msg, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                Application.Restart();
        }

        private static void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);
                Process.Start("explorer.exe", "\"" + path + "\"");
            }
            catch (Exception ex) { AppLog.Error(ex.Message); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5) { RunAllManual(); e.Handled = true; }
            base.OnKeyDown(e);
        }

        // ------------------------------------------------------------------
        // Kết quả
        // ------------------------------------------------------------------
        private void OnPointCompleted(PointResult r)
        {
            var v = ViewOf(r.Index);
            if (v != null) v.ShowResult(r);
            UpdateCycleLabel(null);
        }

        private void OnCycleCompleted(CycleResult c)
        {
            UpdateCycleLabel(c);
            AppLog.Info(L.F("Chu kỳ #{0}: {1}  ({2:0} ms)", "Cycle #{0}: {1}  ({2:0} ms)", c.CycleNo, c.Ok ? "OK" : "NG", c.TimeMs) +
                        (c.Ok ? "" : L.T("  NG tại: ", "  NG at: ") + string.Join(", ", c.Points.Values.Where(p => !p.Ok).Select(p => p.PointName))));
        }

        private void UpdateCycleLabel(CycleResult done)
        {
            if (done != null)
            {
                lblCycle.Text = done.Ok ? "OK" : "NG";
                lblCycle.BackColor = done.Ok ? Theme.Ok : Theme.Ng;
                return;
            }
            var cur = engine == null ? null : engine.CurrentCycle;
            int total = engine == null ? 0 : engine.Recipe.Points.Count(p => p.Enabled);
            if (cur != null && cur.Points.Count > 0)
            {
                lblCycle.Text = $"{cur.Points.Count}/{total}";
                lblCycle.BackColor = Theme.Accent;
            }
        }

        private void UpdateCounters()
        {
            var c = engine.Counters;
            lblTotal.Text = L.F("Tổng :  {0}", "Total:  {0}", c.Total);
            lblOk.Text = $"OK   :  {c.Ok}";
            lblOk.ForeColor = Theme.Ok;
            lblNg.Text = $"NG   :  {c.Ng}";
            lblNg.ForeColor = Theme.Ng;
            lblYield.Text = L.F("Tỷ lệ:  {0:0.00} %", "Yield:  {0:0.00} %", c.Yield);
        }

        private void UpdateStatus()
        {
            if (engine == null) return;
            var pc = engine.Config.Plc;
            if (!pc.Enabled) lblPlc.Text = L.T("PLC: không sử dụng", "PLC: not used");
            else if (plc == null || !plc.IsRunning) lblPlc.Text = L.F("PLC: {0}:{1} (chưa chạy AUTO)", "PLC: {0}:{1} (AUTO not running)", pc.Ip, pc.Port);
            else lblPlc.Text = plc.Connected ? L.F("PLC: đã kết nối {0}", "PLC: connected {0}", pc.Ip)
                                             : L.F("PLC: MẤT KẾT NỐI - {0}", "PLC: DISCONNECTED - {0}", plc.LastError);
            lblPlc.ForeColor = pc.Enabled && plc != null && plc.IsRunning && !plc.Connected ? Theme.Ng : Theme.Idle;

            var cams = engine.Cameras.ToList();
            lblCams.Text = "Camera: " + (cams.Count == 0 ? L.T("chưa cài", "not configured") : string.Join("  ", cams.Select(c => c.Name + (c.IsConnected ? " ✔" : " ✖"))));
            lblCams.ForeColor = cams.Any(c => !c.IsConnected) ? Theme.Ng : Theme.Idle;

            string file = engine.Logger.CurrentFile;
            lblExcel.Text = !engine.Recipe.Log.Enabled ? L.T("Excel: tắt", "Excel: off") :
                "Excel: " + (string.IsNullOrEmpty(file) ? L.T("(chưa có dữ liệu)", "(no data yet)") : Path.GetFileName(file)) + "\r\n" + engine.Logger.Status;
        }

        // ------------------------------------------------------------------
        // Log
        // ------------------------------------------------------------------
        private void OnAppLog(DateTime t, string text, bool err)
        {
            UI(() =>
            {
                lstLog.Items.Insert(0, new LogLine { Text = $"{t:HH:mm:ss}  {text}", Error = err });
                while (lstLog.Items.Count > 500) lstLog.Items.RemoveAt(lstLog.Items.Count - 1);
            });
        }

        private class LogLine
        {
            public string Text;
            public bool Error;
            public override string ToString() { return Text; }
        }

        private void DrawLogItem(object sender, DrawItemEventArgs e)
        {
            e.DrawBackground();
            if (e.Index < 0) return;
            var line = (LogLine)lstLog.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color color = selected ? Color.White : line.Error ? Theme.Ng : Color.Black;
            TextRenderer.DrawText(e.Graphics, line.Text, e.Font, e.Bounds, color, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        private void UI(Action a)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try
            {
                if (InvokeRequired) BeginInvoke(a);
                else a();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (autoMode && MessageBox.Show(L.T("Đang chạy AUTO. Thoát phần mềm?", "AUTO is running. Exit the software?"), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                e.Cancel = true;
                return;
            }
            statusTimer.Stop();
            AppLog.Message -= OnAppLog;
            try
            {
                StopAllLive();
                if (plc != null) plc.Dispose();
                if (engine != null)
                {
                    engine.Config.Save();
                    engine.Dispose();
                }
            }
            catch { }
            base.OnFormClosing(e);
        }
    }
}
