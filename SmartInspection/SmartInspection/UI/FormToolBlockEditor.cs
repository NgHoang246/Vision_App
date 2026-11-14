using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace SmartInspection
{
    // Sửa ToolBlock của 1 điểm kiểm tra bằng CogToolBlockEditV2 ngay trong phần mềm.
    public class FormToolBlockEditor : Form
    {
        private readonly string path;
        private readonly string inputName;
        private readonly CogToolBlockEditV2 editor;
        private readonly Label lblPath;

        public CogToolBlock ToolBlock { get; private set; }
        public bool Saved { get; private set; }

        private readonly Func<ICogImage> grab;

        // grabImage: hàm chụp từ camera của điểm (null = không có nút chụp)
        public FormToolBlockEditor(string title, string toolBlockPath, string inputImageName, CogToolBlock current, ICogImage image,
            Func<ICogImage> grabImage = null)
        {
            grab = grabImage;
            path = toolBlockPath;
            inputName = string.IsNullOrWhiteSpace(inputImageName) ? "InputImage" : inputImageName;
            Text = "ToolBlock - " + title;
            WindowState = FormWindowState.Maximized;
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.Normal;

            ToolBlock = current ?? LoadOrCreate();

            var bar = Theme.ButtonBar();
            bar.BackColor = Theme.Header;
            bar.Controls.Add(Theme.Button(L.T("Lưu", "Save"), (s, e) => Save(), 100, Theme.Ok));
            bar.Controls.Add(Theme.Button(L.T("Mở file .vpp...", "Open .vpp..."), (s, e) => OpenFile(), 140));
            if (grab != null)
            {
                bar.Controls.Add(Theme.Button(L.T("Chụp ảnh", "Grab"), (s, e) => GrabManual(false), 110, Theme.Accent));
                bar.Controls.Add(Theme.Button(L.T("Chụp && chạy", "Grab && run"), (s, e) => GrabManual(true), 120, Theme.Accent));
            }
            bar.Controls.Add(Theme.Button(L.T("Nạp ảnh...", "Load image..."), (s, e) => LoadImage(), 120));
            bar.Controls.Add(Theme.Button(L.T("Tạo mới", "New"), (s, e) => NewBlock(), 100, Theme.Warn));
            bar.Controls.Add(Theme.Button(L.T("Đóng", "Close"), (s, e) => Close(), 100));
            lblPath = new Label { AutoSize = true, ForeColor = Color.White, Margin = new Padding(12, 12, 0, 0), Text = path };
            bar.Controls.Add(lblPath);

            editor = new CogToolBlockEditV2 { Dock = DockStyle.Fill };
            var init = editor as ISupportInitialize;
            if (init != null) init.BeginInit();
            Controls.Add(editor);
            Controls.Add(bar);
            if (init != null) init.EndInit();

            if (image != null) SetImage(image);
            editor.Subject = ToolBlock;
        }

        private CogToolBlock LoadOrCreate()
        {
            try
            {
                if (File.Exists(path))
                {
                    var tb = CogSerializer.LoadObjectFromFile(path) as CogToolBlock;
                    if (tb != null) return tb;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Không mở được ToolBlock: ", "Cannot open ToolBlock: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return InspectionEngine.CreateEmptyToolBlock(inputName);
        }

        private void SetImage(ICogImage image)
        {
            for (int i = 0; i < ToolBlock.Inputs.Count; i++)
            {
                if (string.Equals(ToolBlock.Inputs[i].Name, inputName, StringComparison.OrdinalIgnoreCase))
                {
                    ToolBlock.Inputs[i].Value = image;
                    return;
                }
            }
            ToolBlock.Inputs.Add(new CogToolBlockTerminal(inputName, image));
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                CogSerializer.SaveObjectToFile(ToolBlock, path);
                Saved = true;
                AppLog.Info(L.T("Đã lưu ToolBlock: ", "ToolBlock saved: ") + path);
                MessageBox.Show(L.T("Đã lưu ToolBlock.", "ToolBlock saved."), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Lỗi lưu: ", "Save error: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenFile()
        {
            using (var dlg = new OpenFileDialog { Filter = "VisionPro ToolBlock|*.vpp" })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    var tb = CogSerializer.LoadObjectFromFile(dlg.FileName) as CogToolBlock;
                    if (tb == null) throw new InvalidDataException(L.T("File không chứa CogToolBlock.", "The file does not contain a CogToolBlock."));
                    ToolBlock = tb;
                    editor.Subject = tb;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        // Chụp manual từ camera của điểm, đưa ảnh vào Input của ToolBlock (và chạy nếu chọn)
        private void GrabManual(bool run)
        {
            Cursor = Cursors.WaitCursor;
            try
            {
                ICogImage img = grab();
                SetImage(img);
                if (run) ToolBlock.Run();
                editor.Subject = null;
                editor.Subject = ToolBlock;
            }
            catch (Exception ex)
            {
                MessageBox.Show(L.T("Lỗi chụp ảnh: ", "Grab error: ") + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { Cursor = Cursors.Default; }
        }

        private void LoadImage()
        {
            using (var dlg = new OpenFileDialog { Filter = ImageUtil.FileFilter })
            {
                if (dlg.ShowDialog() != DialogResult.OK) return;
                try
                {
                    SetImage(ImageUtil.LoadImage(dlg.FileName));
                    editor.Subject = null;
                    editor.Subject = ToolBlock;
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        private void NewBlock()
        {
            if (MessageBox.Show(L.T("Tạo ToolBlock trống mới? ToolBlock hiện tại sẽ bị thay thế (chưa lưu).",
                    "Create a new empty ToolBlock? The current ToolBlock will be replaced (not saved)."), Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            ToolBlock = InspectionEngine.CreateEmptyToolBlock(inputName);
            editor.Subject = ToolBlock;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            editor.Subject = null;
            base.OnFormClosing(e);
        }
    }
}
