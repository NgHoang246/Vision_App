using Cognex.VisionPro;
using Cognex.VisionPro.Display;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SmartInspection
{
    // Ô hiển thị 1 điểm kiểm tra: ảnh + đồ họa VisionPro, kết quả OK/NG, giá trị Output.
    public class PointView : UserControl
    {
        private readonly Label lblTitle;
        private readonly Label lblResult;
        private readonly Label lblInfo;
        private readonly CogRecordDisplay display;
        private DateTime lastLiveFrame = DateTime.MinValue;

        public int PointIndex { get; private set; }
        public ICogImage LastImage { get; private set; }
        public PointResult LastResult { get; private set; }
        public string DisplayRecord { get; set; } = "";
        public event Action<PointView, string> Command;

        public PointView(int index, InspectionPoint p)
        {
            PointIndex = index;
            DisplayRecord = p.DisplayRecord ?? "";
            BackColor = Color.White;
            Padding = new Padding(1);
            Margin = new Padding(3);

            lblTitle = new Label
            {
                Dock = DockStyle.Top,
                Height = 28,
                BackColor = Theme.Header,
                ForeColor = Color.White,
                Font = Theme.Bold,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 0, 0),
                Text = $"{index + 1}. {p.Name}   [{p.CameraName}]"
            };

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Theme.Panel };
            lblResult = new Label
            {
                Dock = DockStyle.Left,
                Width = 90,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Theme.Idle,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "---"
            };
            lblInfo = new Label { Dock = DockStyle.Fill, Font = new Font("Consolas", 9f), Padding = new Padding(6, 3, 3, 3), Text = "" };
            bottom.Controls.Add(lblInfo);
            bottom.Controls.Add(lblResult);

            display = new CogRecordDisplay { Dock = DockStyle.Fill };
            var init = display as ISupportInitialize;
            if (init != null) init.BeginInit();

            var menu = new ContextMenuStrip();
            menu.Items.Add(L.T("Chụp & kiểm tra điểm này", "Grab && inspect this point"), null, (s, e) => Fire("run"));
            menu.Items.Add(L.T("Kiểm tra bằng ảnh từ file...", "Inspect an image file..."), null, (s, e) => Fire("file"));
            menu.Items.Add(L.T("Live / dừng Live", "Live / stop Live"), null, (s, e) => Fire("live"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("Sửa ToolBlock...", "Edit ToolBlock..."), null, (s, e) => Fire("edit"));
            var recordMenu = new ToolStripMenuItem(L.T("Chọn graphic hiển thị", "Select display graphic"));
            recordMenu.DropDownItems.Add(NoRunText);
            recordMenu.DropDownOpening += (s, e) => FillRecordMenu(recordMenu);
            menu.Items.Add(recordMenu);
            menu.Items.Add(L.T("Lưu ảnh đang hiển thị...", "Save displayed image..."), null, (s, e) => SaveDisplayed());
            menu.Items.Add(L.T("Fit ảnh", "Fit image"), null, (s, e) => display.Fit(true));

            Controls.Add(display);
            Controls.Add(bottom);
            Controls.Add(lblTitle);
            if (init != null) init.EndInit();

            lblTitle.ContextMenuStrip = menu;
            lblInfo.ContextMenuStrip = menu;
            lblResult.ContextMenuStrip = menu;
            lblTitle.DoubleClick += (s, e) => Fire("zoom");
            display.ContextMenuStrip = menu;
            display.HorizontalScrollBar = false;
            display.VerticalScrollBar = false;
        }

        private static string NoRunText => L.T("(chạy kiểm tra trước)", "(run an inspection first)");

        // Liệt kê các record có ảnh của lần chạy gần nhất (giống dropdown LastRun trong ToolBlock Edit)
        private void FillRecordMenu(ToolStripMenuItem menu)
        {
            menu.DropDownItems.Clear();
            var keys = InspectionEngine.ListImageRecords(LastResult == null ? null : LastResult.RootRecord);
            if (keys.Count == 0)
            {
                menu.DropDownItems.Add(new ToolStripMenuItem(NoRunText) { Enabled = false });
                return;
            }
            var auto = new ToolStripMenuItem(L.T("(Mặc định - record đầu tiên)", "(Default - first record)")) { Checked = string.IsNullOrWhiteSpace(DisplayRecord) };
            auto.Click += (s, e) => SelectRecord("");
            menu.DropDownItems.Add(auto);
            foreach (string key in keys)
            {
                string k = key;
                var item = new ToolStripMenuItem(k) { Checked = string.Equals(k, DisplayRecord, StringComparison.OrdinalIgnoreCase) };
                item.Click += (s, e) => SelectRecord(k);
                menu.DropDownItems.Add(item);
            }
        }

        private void SelectRecord(string key)
        {
            DisplayRecord = key;
            if (LastResult != null && LastResult.RootRecord != null)
            {
                ICogRecord rec = InspectionEngine.FindRecord(LastResult.RootRecord, key);
                if (rec == null && LastResult.RootRecord.SubRecords.Count > 0) rec = LastResult.RootRecord.SubRecords[0];
                if (rec != null)
                {
                    LastResult.Record = rec;
                    display.Record = rec;
                    display.Fit(true);
                }
            }
            Fire("record");
        }

        private void Fire(string cmd)
        {
            var h = Command;
            if (h != null) h(this, cmd);
        }

        public void SetLive(bool live)
        {
            lblResult.BackColor = live ? Theme.Warn : Theme.Idle;
            lblResult.Text = live ? "LIVE" : "---";
        }

        private int livePending;

        // Gọi từ luồng callback camera: bỏ khung nếu UI chưa vẽ xong khung trước
        public void ShowLiveImageSafe(ICogImage img)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (System.Threading.Interlocked.CompareExchange(ref livePending, 1, 0) != 0) return;
            try
            {
                BeginInvoke(new Action(() =>
                {
                    try { if (!IsDisposed) ShowLiveImage(img); }
                    finally { System.Threading.Interlocked.Exchange(ref livePending, 0); }
                }));
            }
            catch (InvalidOperationException) { System.Threading.Interlocked.Exchange(ref livePending, 0); }
        }

        public void ShowLiveImage(ICogImage img)
        {
            // Giới hạn ~15 fps để không làm treo giao diện
            if ((DateTime.Now - lastLiveFrame).TotalMilliseconds < 66) return;
            lastLiveFrame = DateTime.Now;
            display.Record = null;
            display.StaticGraphics.Clear();
            display.InteractiveGraphics.Clear();
            display.Image = img;
            LastImage = img;
        }

        public void ShowBusy()
        {
            lblResult.BackColor = Theme.Accent;
            lblResult.Text = "...";
        }

        public void ShowResult(PointResult r)
        {
            LastImage = r.Image ?? LastImage;
            LastResult = r;
            try
            {
                if (r.Record != null)
                {
                    display.Record = r.Record;
                }
                else if (r.Image != null)
                {
                    display.Record = null;
                    display.StaticGraphics.Clear();
                    display.Image = r.Image;
                }
                display.Fit(true);
            }
            catch (Exception ex) { AppLog.Error(L.F("Hiển thị {0}: {1}", "Display {0}: {1}", r.PointName, ex.Message)); }

            lblResult.BackColor = r.Ok ? Theme.Ok : Theme.Ng;
            lblResult.Text = r.Ok ? "OK" : "NG";

            string values = string.Join("   ", r.Values.Where(v => v.Show)
                .Select(v => $"{v.Name}={v.Text}{(v.InLimit == false ? "(!)" : "")}"));
            lblInfo.ForeColor = r.Ok ? Color.Black : Theme.Ng;
            lblInfo.Text = $"{r.Time:HH:mm:ss}  {r.TimeMs:0} ms\r\n{values}" +
                           (string.IsNullOrEmpty(r.Message) ? "" : "\r\n" + r.Message);

            if (!string.IsNullOrEmpty(r.GraphicImagePath))
            {
                try
                {
                    var bmp = display.CreateContentBitmap(CogDisplayContentBitmapConstants.Image);
                    string path = r.GraphicImagePath;
                    ImageFormatType fmt = r.ImageFormat;
                    Task.Run(() =>
                    {
                        try { ImageUtil.SaveBitmap(bmp, path, fmt); }
                        catch (Exception ex) { AppLog.Error(L.T("Lỗi lưu ảnh đồ họa: ", "Graphic image save error: ") + ex.Message); }
                        finally { bmp.Dispose(); }
                    });
                }
                catch (Exception ex) { AppLog.Error(L.T("Lỗi tạo ảnh đồ họa: ", "Graphic image create error: ") + ex.Message); }
            }
        }

        private void SaveDisplayed()
        {
            using (var dlg = new SaveFileDialog { Filter = "JPG|*.jpg|BMP|*.bmp|PNG|*.png", FileName = DateTime.Now.ToString("yyyyMMdd_HHmmss") })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                ImageFormatType fmt = dlg.FilterIndex == 2 ? ImageFormatType.Bmp : dlg.FilterIndex == 3 ? ImageFormatType.Png : ImageFormatType.Jpg;
                using (var bmp = display.CreateContentBitmap(CogDisplayContentBitmapConstants.Image))
                    ImageUtil.SaveBitmap(bmp, dlg.FileName, fmt);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { display.Record = null; display.Image = null; } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
