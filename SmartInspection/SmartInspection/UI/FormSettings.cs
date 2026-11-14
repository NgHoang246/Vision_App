using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SmartInspection
{
    // =========================================================================
    // Cài đặt toàn bộ trên phần mềm: Camera, Điểm kiểm tra, Log Excel, PLC, Chung.
    // Làm việc trên bản sao, chỉ áp dụng khi bấm "Lưu & áp dụng".
    // =========================================================================
    public class FormSettings : Form
    {
        private readonly InspectionEngine engine;
        private readonly AppConfig cfg;      // bản sao
        private readonly Recipe recipe;      // bản sao
        private readonly Dictionary<string, List<string>> outputCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        private ListBox lstCameras, lstPoints, lstRecipes;
        private PropertyGrid pgCamera, pgPoint, pgLog, pgPlc, pgGeneral;
        private DataGridView gridCols;
        private BindingList<LogColumn> columns;
        private DataGridViewComboBoxColumn colPoint;
        private Label lblFieldHelp;

        public bool Applied { get; private set; }

        public FormSettings(InspectionEngine engine)
        {
            this.engine = engine;
            cfg = XmlStore.Clone(engine.Config);
            recipe = XmlStore.Clone(engine.Recipe);

            Text = L.F("Cài đặt - Recipe: {0}", "Settings - Recipe: {0}", recipe.Name);
            Size = new Size(1200, 800);
            StartPosition = FormStartPosition.CenterParent;
            Font = Theme.Normal;

            var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(14, 6) };
            tabs.TabPages.Add(BuildPointsTab());
            tabs.TabPages.Add(BuildCameraTab());
            tabs.TabPages.Add(BuildLogTab());
            tabs.TabPages.Add(BuildPlcTab());
            tabs.TabPages.Add(BuildGeneralTab());
            tabs.SelectedIndexChanged += (s, e) => { RefreshContext(); RefreshPointCombo(); };

            var bottom = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6), BackColor = Theme.Panel };
            bottom.Controls.Add(Theme.Button(L.T("Đóng", "Close"), (s, e) => Close(), 110));
            bottom.Controls.Add(Theme.Button(L.T("Lưu && áp dụng", "Save && apply"), (s, e) => SaveAll(), 150, Theme.Ok));

            Controls.Add(tabs);
            Controls.Add(bottom);
            RefreshContext();
        }

        private void RefreshContext()
        {
            EditorContext.CameraNames = cfg.Cameras.Select(c => c.Name).ToList();
        }

        private static SplitContainer Split(Control left, Control right, int leftWidth)
        {
            var sp = new SplitContainer { Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1 };
            left.Dock = DockStyle.Fill;
            right.Dock = DockStyle.Fill;
            sp.Panel1.Controls.Add(left);
            sp.Panel2.Controls.Add(right);
            sp.HandleCreated += (s, e) => sp.SplitterDistance = leftWidth;
            return sp;
        }

        private static Panel WithBar(Control fill, FlowLayoutPanel bar)
        {
            var p = new Panel { Dock = DockStyle.Fill };
            fill.Dock = DockStyle.Fill;
            p.Controls.Add(fill);
            p.Controls.Add(bar);
            return p;
        }

        // ------------------------------------------------------------------
        // Điểm kiểm tra
        // ------------------------------------------------------------------
        private TabPage BuildPointsTab()
        {
            var page = new TabPage(L.T("Điểm kiểm tra", "Inspection points"));
            lstPoints = new ListBox { IntegralHeight = false, Font = Theme.Bold };
            pgPoint = new PropertyGrid { PropertySort = PropertySort.Categorized, ToolbarVisible = false };
            pgPoint.PropertyValueChanged += (s, e) =>
            {
                string prop = e.ChangedItem.PropertyDescriptor == null ? "" : e.ChangedItem.PropertyDescriptor.Name;
                if (prop == "Name" || prop == "Enabled") RefreshList(lstPoints, recipe.Points);
            };

            var bar = Theme.ButtonBar();
            bar.Controls.Add(Theme.SmallButton(L.T("Thêm", "Add"), (s, e) => AddPoint(false), 70));
            bar.Controls.Add(Theme.SmallButton(L.T("Nhân bản", "Duplicate"), (s, e) => AddPoint(true), 80));
            bar.Controls.Add(Theme.SmallButton(L.T("Xóa", "Delete"), (s, e) => RemoveSelected(lstPoints, recipe.Points), 60));
            bar.Controls.Add(Theme.SmallButton("▲", (s, e) => Move(lstPoints, recipe.Points, -1), 36));
            bar.Controls.Add(Theme.SmallButton("▼", (s, e) => Move(lstPoints, recipe.Points, 1), 36));

            var right = Theme.ButtonBar();
            right.Controls.Add(Theme.SmallButton(L.T("Sửa ToolBlock...", "Edit ToolBlock..."), (s, e) => EditToolBlock(), 130));
            right.Controls.Add(Theme.SmallButton(L.T("Đọc Output từ ToolBlock", "Read Outputs from ToolBlock"), (s, e) => ImportOutputs(), 190));
            right.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(8, 8, 0, 0),
                ForeColor = Theme.Idle,
                Text = L.T("Mỗi điểm = 1 camera + 1 ToolBlock + cách phán định OK/NG. Thêm điểm không cần sửa code.",
                           "Each point = 1 camera + 1 ToolBlock + an OK/NG rule. Adding points needs no code change.")
            });

            lstPoints.SelectedIndexChanged += (s, e) =>
            {
                var p = lstPoints.SelectedItem as InspectionPoint;
                pgPoint.SelectedObject = p;
                if (p != null) EditorContext.CurrentToolBlockOutputs = OutputsOf(p, false);
            };
            RefreshList(lstPoints, recipe.Points);
            page.Controls.Add(Split(WithBar(lstPoints, bar), WithBar(pgPoint, right), 300));
            return page;
        }

        private void AddPoint(bool duplicate)
        {
            InspectionPoint p;
            var sel = lstPoints.SelectedItem as InspectionPoint;
            if (duplicate && sel != null)
            {
                p = XmlStore.Clone(sel);
                p.Name = UniqueName(sel.Name + "_copy", recipe.Points.Select(x => x.Name));
                p.ToolBlockFile = p.Name + ".vpp";
                string src = PathOf(sel);
                if (File.Exists(src)) File.Copy(src, PathOf(p), true);
            }
            else
            {
                string name = UniqueName("Point" + (recipe.Points.Count + 1), recipe.Points.Select(x => x.Name));
                p = new InspectionPoint { Name = name, ToolBlockFile = name + ".vpp", CameraName = cfg.Cameras.Count > 0 ? cfg.Cameras[0].Name : "CAM1" };
            }
            recipe.Points.Add(p);
            RefreshList(lstPoints, recipe.Points);
            lstPoints.SelectedItem = p;
        }

        private string PathOf(InspectionPoint p)
        {
            if (string.IsNullOrWhiteSpace(p.ToolBlockFile)) p.ToolBlockFile = p.Name + ".vpp";
            return Path.IsPathRooted(p.ToolBlockFile) ? p.ToolBlockFile : Path.Combine(cfg.RecipeFolder(recipe.Name), p.ToolBlockFile);
        }

        private List<string> OutputsOf(InspectionPoint p, bool forceLoad)
        {
            string path = PathOf(p);
            List<string> list;
            if (!forceLoad && outputCache.TryGetValue(path, out list)) return list;

            CogToolBlock tb = null;
            int idx = engine.Recipe.Points.FindIndex(x => x.Name == p.Name);
            if (!forceLoad && idx >= 0 && PathOf(engine.Recipe.Points[idx]) == path) tb = engine.GetToolBlock(idx);
            if (tb == null && forceLoad && File.Exists(path))
            {
                Cursor = Cursors.WaitCursor;
                try { tb = CogSerializer.LoadObjectFromFile(path) as CogToolBlock; }
                catch (Exception ex) { MessageBox.Show(ex.Message); }
                finally { Cursor = Cursors.Default; }
            }
            list = InspectionEngine.ListOutputs(tb);
            if (tb != null) outputCache[path] = list;
            return list;
        }

        private void EditToolBlock()
        {
            var p = lstPoints.SelectedItem as InspectionPoint;
            if (p == null) return;
            ICogImage img = null;
            int idx = engine.Recipe.Points.FindIndex(x => x.Name == p.Name);
            var main = Owner as FormMain;
            if (main != null && idx >= 0) img = main.LastImageOf(idx);

            using (var f = new FormToolBlockEditor(p.Name, PathOf(p), p.InputImageTerminal, null, img, engine.ManualGrabber(p)))
            {
                f.ShowDialog(this);
                if (f.Saved)
                {
                    outputCache[PathOf(p)] = InspectionEngine.ListOutputs(f.ToolBlock);
                    EditorContext.CurrentToolBlockOutputs = outputCache[PathOf(p)];
                }
            }
        }

        private void ImportOutputs()
        {
            var p = lstPoints.SelectedItem as InspectionPoint;
            if (p == null) return;
            string path = PathOf(p);
            if (!File.Exists(path)) { MessageBox.Show(L.T("Chưa có file ToolBlock: ", "ToolBlock file not found: ") + path); return; }

            CogToolBlock tb;
            try { tb = CogSerializer.LoadObjectFromFile(path) as CogToolBlock; }
            catch (Exception ex) { MessageBox.Show(ex.Message); return; }
            if (tb == null) return;

            int added = 0;
            for (int i = 0; i < tb.Outputs.Count; i++)
            {
                var t = tb.Outputs[i];
                Type vt = t.ValueType;
                bool simple = vt.IsPrimitive || vt == typeof(string) || vt == typeof(decimal);
                if (!simple || p.Outputs.Any(o => o.Terminal == t.Name)) continue;
                if (vt == typeof(bool) && string.Equals(t.Name, p.JudgeTerminal, StringComparison.OrdinalIgnoreCase)) continue;
                p.Outputs.Add(new OutputSpec { Name = t.Name, Terminal = t.Name, Decimals = vt == typeof(double) || vt == typeof(float) ? 3 : 0 });
                added++;
            }
            outputCache[path] = InspectionEngine.ListOutputs(tb);
            EditorContext.CurrentToolBlockOutputs = outputCache[path];
            pgPoint.Refresh();
            MessageBox.Show(L.F("Đã thêm {0} Output. Chỉnh giới hạn Min/Max trong mục 'Danh sách Output'.",
                "{0} Outputs added. Set the Min/Max limits under 'Outputs'.", added), Text);
        }

        // ------------------------------------------------------------------
        // Camera
        // ------------------------------------------------------------------
        private TabPage BuildCameraTab()
        {
            var page = new TabPage("Camera");
            lstCameras = new ListBox { IntegralHeight = false, Font = Theme.Bold };
            pgCamera = new PropertyGrid { PropertySort = PropertySort.Categorized, ToolbarVisible = false };
            pgCamera.PropertyValueChanged += (s, e) => { RefreshList(lstCameras, cfg.Cameras); RefreshContext(); };
            lstCameras.SelectedIndexChanged += (s, e) => pgCamera.SelectedObject = lstCameras.SelectedItem;

            var bar = Theme.ButtonBar();
            bar.Controls.Add(Theme.SmallButton(L.T("Thêm", "Add"), (s, e) =>
            {
                var c = new CameraConfig { Name = UniqueName("CAM" + (cfg.Cameras.Count + 1), cfg.Cameras.Select(x => x.Name)) };
                cfg.Cameras.Add(c);
                RefreshList(lstCameras, cfg.Cameras);
                lstCameras.SelectedItem = c;
                RefreshContext();
            }, 70));
            bar.Controls.Add(Theme.SmallButton(L.T("Xóa", "Delete"), (s, e) => { RemoveSelected(lstCameras, cfg.Cameras); RefreshContext(); }, 60));
            bar.Controls.Add(Theme.SmallButton(L.T("Quét camera", "Scan cameras"), (s, e) => ScanCameras(), 110));

            RefreshList(lstCameras, cfg.Cameras);
            page.Controls.Add(Split(WithBar(lstCameras, bar), pgCamera, 300));
            return page;
        }

        private void ScanCameras()
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                var list = MvsCamera.Enumerate();
                EditorContext.DetectedSerials = list.Select(d => d.Serial).ToList();
                MessageBox.Show(list.Count == 0 ? L.T("Không tìm thấy camera MVS nào.", "No MVS camera found.") :
                    L.T("Tìm thấy:", "Found:") + "\r\n" + string.Join("\r\n", list.Select(d => d.ToString())) + "\r\n\r\n" +
                    L.T("Chọn Serial Number trong danh sách của từng camera.", "Pick the Serial Number from the list for each camera."),
                    L.T("Quét camera", "Scan cameras"));
            }
            catch (Exception ex) { MessageBox.Show(L.T("Lỗi quét camera: ", "Camera scan error: ") + ex.Message); }
            finally { Cursor = Cursors.Default; }
        }

        // ------------------------------------------------------------------
        // Log Excel
        // ------------------------------------------------------------------
        private TabPage BuildLogTab()
        {
            var page = new TabPage("Log Excel");
            pgLog = new PropertyGrid { Dock = DockStyle.Top, Height = 270, PropertySort = PropertySort.Categorized, ToolbarVisible = false, SelectedObject = recipe.Log };

            columns = new BindingList<LogColumn>(recipe.Log.Columns);
            gridCols = new DataGridView
            {
                Dock = DockStyle.Fill,
                AutoGenerateColumns = false,
                AllowUserToAddRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                RowHeadersWidth = 30,
                BackgroundColor = Color.White,
                EditMode = DataGridViewEditMode.EditOnEnter
            };
            gridCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = L.T("Tên cột (Header)", "Column header"), DataPropertyName = "Header", Width = 200 });
            gridCols.Columns.Add(new DataGridViewComboBoxColumn
            {
                HeaderText = L.T("Nguồn dữ liệu", "Data source"),
                DataPropertyName = "Source",
                DataSource = Enum.GetValues(typeof(LogSource)),
                ValueType = typeof(LogSource),
                Width = 140,
                FlatStyle = FlatStyle.Flat
            });
            colPoint = new DataGridViewComboBoxColumn { HeaderText = L.T("Điểm", "Point"), DataPropertyName = "Point", Width = 140, FlatStyle = FlatStyle.Flat };
            gridCols.Columns.Add(colPoint);
            gridCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = L.T("Field (tên Output / hằng số / Total,OK,NG,Yield)", "Field (Output name / constant / Total,OK,NG,Yield)"), DataPropertyName = "Field", Width = 260 });
            gridCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = L.T("Định dạng", "Format"), DataPropertyName = "Format", Width = 110 });
            gridCols.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = L.T("Độ rộng", "Width"), DataPropertyName = "Width", Width = 70 });
            gridCols.DataError += (s, e) => { e.ThrowException = false; };
            RefreshPointCombo();
            gridCols.DataSource = columns;

            var bar = Theme.ButtonBar();
            bar.Controls.Add(Theme.SmallButton(L.T("Thêm cột", "Add column"), (s, e) => { columns.Add(new LogColumn { Header = L.T("Cột ", "Column ") + (columns.Count + 1) }); }, 100));
            bar.Controls.Add(Theme.SmallButton(L.T("Xóa cột", "Delete column"), (s, e) => { if (gridCols.CurrentRow != null) columns.RemoveAt(gridCols.CurrentRow.Index); }, 100));
            bar.Controls.Add(Theme.SmallButton("▲", (s, e) => MoveColumn(-1), 36));
            bar.Controls.Add(Theme.SmallButton("▼", (s, e) => MoveColumn(1), 36));
            bar.Controls.Add(Theme.SmallButton(L.T("Tạo cột mặc định", "Default columns"), (s, e) => DefaultColumns(), 140));
            bar.Controls.Add(Theme.SmallButton(L.T("Xem trước Excel", "Preview Excel"), (s, e) => Preview(), 130));

            lblFieldHelp = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 74,
                ForeColor = Theme.Idle,
                Padding = new Padding(4),
                Text = L.T(
                    "Nguồn: RowNo, Date/Time/DateTime (Định dạng VD: yyyy-MM-dd, HH:mm:ss), Recipe, CycleResult, CycleTimeMs, " +
                    "PointName, PointResult, PointValue (Field = Tên hiển thị của Output), PointTimeMs, PointMessage, ImagePath, " +
                    "Constant (Field = nội dung), Counter (Field = Total/OK/NG/Yield).\r\n" +
                    "Điểm: để trống khi ghi 'mỗi điểm 1 dòng' (lấy điểm hiện tại); chọn tên điểm khi ghi '1 dòng / chu kỳ'. " +
                    "Định dạng số VD: 0.000  |  Đổi cột giữa ngày: file cũ được đổi tên thành *_old_HHmmss.",
                    "Sources: RowNo, Date/Time/DateTime (Format e.g. yyyy-MM-dd, HH:mm:ss), Recipe, CycleResult, CycleTimeMs, " +
                    "PointName, PointResult, PointValue (Field = Output display name), PointTimeMs, PointMessage, ImagePath, " +
                    "Constant (Field = text), Counter (Field = Total/OK/NG/Yield).\r\n" +
                    "Point: leave empty for '1 row per point' (current point); pick a point name for '1 row per cycle'. " +
                    "Number format e.g. 0.000  |  Changing columns during the day renames the old file to *_old_HHmmss.")
            };

            var lower = new Panel { Dock = DockStyle.Fill };
            lower.Controls.Add(gridCols);
            lower.Controls.Add(bar);
            lower.Controls.Add(lblFieldHelp);
            page.Controls.Add(lower);
            page.Controls.Add(pgLog);
            return page;
        }

        private void RefreshPointCombo()
        {
            if (colPoint == null) return;
            var items = new List<string> { "" };
            items.AddRange(recipe.Points.Select(p => p.Name));
            items.AddRange(columns.Select(c => c.Point ?? "").Where(s => !items.Contains(s)));
            colPoint.DataSource = items;
            gridCols.Refresh();
        }

        private void MoveColumn(int dir)
        {
            if (gridCols.CurrentRow == null) return;
            int i = gridCols.CurrentRow.Index, j = i + dir;
            if (j < 0 || j >= columns.Count) return;
            var c = columns[i];
            columns.RemoveAt(i);
            columns.Insert(j, c);
            gridCols.CurrentCell = gridCols.Rows[j].Cells[0];
        }

        private void DefaultColumns()
        {
            if (columns.Count > 0 && MessageBox.Show(L.T("Thay toàn bộ cột hiện tại bằng cột mặc định?", "Replace all current columns with the default columns?"),
                    Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            columns.Clear();
            foreach (var c in AppConfig.DefaultColumns(recipe)) columns.Add(c);
            RefreshPointCombo();
        }

        private void Preview()
        {
            gridCols.EndEdit();
            string path = Path.Combine(Path.GetTempPath(), "SmartInspection_preview_" + DateTime.Now.ToString("HHmmss") + ".xlsx");
            try
            {
                ExcelLogger.WritePreview(path, recipe);
                Process.Start(path);
            }
            catch (Exception ex) { MessageBox.Show(L.T("Không mở được bản xem trước: ", "Cannot open the preview: ") + ex.Message); }
        }

        // ------------------------------------------------------------------
        // PLC & Chung
        // ------------------------------------------------------------------
        private TabPage BuildPlcTab()
        {
            var page = new TabPage("PLC");
            pgPlc = new PropertyGrid { PropertySort = PropertySort.Categorized, ToolbarVisible = false, SelectedObject = cfg.Plc };
            var bar = Theme.ButtonBar();
            bar.Controls.Add(Theme.SmallButton(L.T("Test kết nối", "Test connection"), (s, e) =>
            {
                Cursor = Cursors.WaitCursor;
                string msg;
                using (var plc = new PlcService(engine, cfg.Plc)) plc.TestConnection(out msg);
                Cursor = Cursors.Default;
                MessageBox.Show(msg, "PLC");
            }, 120));
            bar.Controls.Add(new Label
            {
                AutoSize = true,
                Margin = new Padding(8, 8, 0, 0),
                ForeColor = Theme.Idle,
                Text = L.T("Handshake: PLC ghi mã điểm vào Trigger → PC: Status=1, chụp, ghi kết quả (1 OK / 2 NG), Status=2, xóa Trigger.",
                           "Handshake: PLC writes the point code to Trigger → PC: Status=1, grab, write result (1 OK / 2 NG), Status=2, clear Trigger.")
            });
            page.Controls.Add(WithBar(pgPlc, bar));
            return page;
        }

        private TabPage BuildGeneralTab()
        {
            var page = new TabPage(L.T("Chung / Recipe", "General / Recipe"));
            pgGeneral = new PropertyGrid { PropertySort = PropertySort.Categorized, ToolbarVisible = false, SelectedObject = cfg.General };

            lstRecipes = new ListBox { IntegralHeight = false, Font = Theme.Bold };
            var bar = Theme.ButtonBar();
            bar.Controls.Add(Theme.SmallButton(L.T("Tạo mới (copy)", "New (copy)"), (s, e) => NewRecipe(), 120));
            bar.Controls.Add(Theme.SmallButton(L.T("Xóa", "Delete"), (s, e) => DeleteRecipe(), 60));
            bar.Controls.Add(Theme.SmallButton(L.T("Mở thư mục", "Open folder"), (s, e) => { Directory.CreateDirectory(cfg.RecipeRoot); Process.Start(cfg.RecipeRoot); }, 100));
            var title = new Label { Dock = DockStyle.Top, Height = 24, Text = L.T("Recipe / Model (đổi recipe ở màn hình chính)", "Recipe / Model (switch recipe on the main screen)"), Font = Theme.Bold };
            var left = WithBar(lstRecipes, bar);
            left.Controls.Add(title);
            ReloadRecipes();

            page.Controls.Add(Split(left, pgGeneral, 320));
            return page;
        }

        private void ReloadRecipes()
        {
            lstRecipes.Items.Clear();
            foreach (var r in cfg.ListRecipes()) lstRecipes.Items.Add(r);
        }

        private void NewRecipe()
        {
            string name = Prompt(L.F("Tên recipe mới (copy từ recipe '{0}'):", "New recipe name (copied from recipe '{0}'):", recipe.Name), recipe.Name + "_2");
            if (string.IsNullOrWhiteSpace(name)) return;
            name = InspectionEngine.Safe(name.Trim());
            string dst = cfg.RecipeFolder(name);
            if (Directory.Exists(dst)) { MessageBox.Show(L.T("Recipe đã tồn tại.", "The recipe already exists.")); return; }
            CopyDir(cfg.RecipeFolder(recipe.Name), dst);
            var copy = XmlStore.Clone(recipe);
            copy.Name = name;
            copy.Log.Columns = columns.ToList();
            cfg.SaveRecipe(copy);
            ReloadRecipes();
            MessageBox.Show(L.F("Đã tạo recipe {0}. Chọn ở màn hình chính để sử dụng.", "Recipe {0} created. Select it on the main screen to use it.", name));
        }

        private void DeleteRecipe()
        {
            string name = lstRecipes.SelectedItem as string;
            if (name == null) return;
            if (name == recipe.Name) { MessageBox.Show(L.T("Không xóa được recipe đang dùng.", "The recipe in use cannot be deleted.")); return; }
            if (MessageBox.Show(L.F("Xóa recipe '{0}' và toàn bộ ToolBlock của nó?", "Delete recipe '{0}' and all its ToolBlocks?", name),
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try { Directory.Delete(cfg.RecipeFolder(name), true); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
            ReloadRecipes();
        }

        private static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            if (!Directory.Exists(src)) return;
            foreach (string f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (string d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        // ------------------------------------------------------------------
        private void SaveAll()
        {
            gridCols.EndEdit();
            recipe.Log.Columns = columns.ToList();

            var dupPoint = recipe.Points.GroupBy(p => p.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dupPoint != null) { MessageBox.Show(L.T("Trùng tên điểm kiểm tra: ", "Duplicate point name: ") + dupPoint.Key); return; }
            var dupCam = cfg.Cameras.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (dupCam != null) { MessageBox.Show(L.T("Trùng tên camera: ", "Duplicate camera name: ") + dupCam.Key); return; }
            var badCam = recipe.Points.FirstOrDefault(p => cfg.FindCamera(p.CameraName) == null);
            if (badCam != null && MessageBox.Show(L.F("Điểm '{0}' dùng camera '{1}' chưa được cài. Vẫn lưu?",
                    "Point '{0}' uses camera '{1}' which is not configured. Save anyway?", badCam.Name, badCam.CameraName),
                    Text, MessageBoxButtons.YesNo) != DialogResult.Yes) return;

            try
            {
                engine.Config.General = cfg.General;
                engine.Config.Cameras = cfg.Cameras;
                engine.Config.Plc = cfg.Plc;
                engine.Config.Save();
                engine.Config.SaveRecipe(recipe);
                Applied = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Lỗi lưu cấu hình: ", "Configuration save error: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // ------------------------------------------------------------------
        // Tiện ích danh sách
        // ------------------------------------------------------------------
        private static void RefreshList<T>(ListBox lb, List<T> items)
        {
            object sel = lb.SelectedItem;
            lb.BeginUpdate();
            lb.Items.Clear();
            foreach (var i in items) lb.Items.Add(i);
            lb.EndUpdate();
            if (sel != null && lb.Items.Contains(sel)) lb.SelectedItem = sel;
            else if (lb.Items.Count > 0) lb.SelectedIndex = 0;
        }

        private static void RemoveSelected<T>(ListBox lb, List<T> items)
        {
            if (!(lb.SelectedItem is T)) return;
            if (MessageBox.Show(L.F("Xóa '{0}'?", "Delete '{0}'?", lb.SelectedItem), L.T("Xác nhận", "Confirm"), MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            items.Remove((T)lb.SelectedItem);
            RefreshList(lb, items);
        }

        private static void Move<T>(ListBox lb, List<T> items, int dir)
        {
            int i = lb.SelectedIndex, j = i + dir;
            if (i < 0 || j < 0 || j >= items.Count) return;
            T x = items[i];
            items.RemoveAt(i);
            items.Insert(j, x);
            RefreshList(lb, items);
            lb.SelectedIndex = j;
        }

        private static string UniqueName(string baseName, IEnumerable<string> existing)
        {
            var set = new HashSet<string>(existing, StringComparer.OrdinalIgnoreCase);
            string name = baseName;
            int n = 2;
            while (set.Contains(name)) name = baseName + "_" + n++;
            return name;
        }

        public static string Prompt(string text, string value)
        {
            using (var f = new Form { Text = L.T("Nhập", "Input"), Size = new Size(420, 160), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false, Font = Theme.Normal })
            {
                var lbl = new Label { Text = text, Left = 12, Top = 12, Width = 380 };
                var tb = new TextBox { Text = value, Left = 12, Top = 38, Width = 380 };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Left = 236, Top = 72, Width = 75 };
                var cancel = new Button { Text = L.T("Hủy", "Cancel"), DialogResult = DialogResult.Cancel, Left = 317, Top = 72, Width = 75 };
                f.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog() == DialogResult.OK ? tb.Text : null;
            }
        }
    }
}
