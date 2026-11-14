using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using VisionApp.Devices;
using VisionApp.Flow.Engine;

namespace VisionApp.UI.Views
{
    /// <summary>Cài đặt camera (S5) và PLC (S7). Sửa trên bản sao; "Lưu &amp; áp dụng" mới ghi file và tạo lại thiết bị.</summary>
    public partial class DeviceSettingsWindow : Window
    {
        private readonly DeviceSettings _edit;

        public sealed class KindOption
        {
            public string Key { get; set; }
            public string Label { get; set; }
            public override string ToString() => Label;
        }

        private DeviceSettingsWindow(IReadOnlyList<string> cameraIds)
        {
            InitializeComponent();
            _edit = AppServices.Devices.Clone();
            foreach (var id in cameraIds) { _edit.Camera(id); _edit.Plc.Channel(id); }
            // Chỉ hiện camera của trạm, theo thứ tự trên màn Run
            _edit.Cameras = cameraIds.Select(id => _edit.Camera(id)).ToList();
            _edit.Plc.Channels = cameraIds.Select(id => _edit.Plc.Channel(id)).ToList();

            KindBox.ItemsSource = new[]
            {
                new KindOption { Key = CameraKinds.Simulated, Label = "Ảnh giả lập (demo)" },
                new KindOption { Key = CameraKinds.Folder, Label = "Thư mục ảnh" },
                new KindOption { Key = CameraKinds.Mvs, Label = DeviceFactory.MvsBuilt ? "Camera MVS (Hikrobot)" : "Camera MVS — bản build này không hỗ trợ" },
            };
            CamList.ItemsSource = _edit.Cameras;
            CamList.SelectedIndex = 0;
            PlcForm.DataContext = _edit.Plc;
            FileText.Text = "Lưu tại " + AppServices.DevicesFile;
            HandshakeText.Text =
                "Handshake (giống SmartInspection): PLC ghi mã camera (vd 1 = CAM1) hoặc mã chạy tất cả vào Trigger chung — hoặc ghi khác 0 vào Trigger riêng của camera. " +
                "PC ghi Trạng thái = 1 (bận) → chụp + chạy flow đang kích hoạt → ghi Kết quả camera (1 OK / 2 NG / 3 lỗi) và Mã lỗi " +
                "(thứ tự \"Loại lỗi\" của node Kết quả NG: " + string.Join(", ", Devices.PlcService.DefectNames.Select((n, i) => $"{i} {n}").Skip(1)) + ") " +
                "→ Trạng thái = 2 (xong) → xóa Trigger. Mã không khớp camera nào: Trạng thái = 3. Camera có trigger riêng chạy song song.";
        }

        /// <summary>Mở hộp thoại; true khi đã lưu cấu hình mới.</summary>
        public static bool Edit(Window owner, IReadOnlyList<string> cameraIds)
        {
            var w = new DeviceSettingsWindow(cameraIds) { Owner = owner };
            return w.ShowDialog() == true;
        }

        private CameraSettings Current => CamList.SelectedItem as CameraSettings;

        private void OnCameraSelected(object sender, SelectionChangedEventArgs e)
        {
            CamForm.DataContext = Current;
            GrabImage.Source = null; GrabText.Text = "";
        }

        private void OnKindChanged(object sender, SelectionChangedEventArgs e) { }

        /// <summary>Quét camera MVS; chọn trong menu để điền Serial.</summary>
        private void OnScan(object sender, RoutedEventArgs e)
        {
            try
            {
                var list = DeviceFactory.ScanMvs();
                GrabText.Foreground = (System.Windows.Media.Brush)FindResource(list.Count > 0 ? "OkBrush" : "WarnBrush");
                GrabText.Text = list.Count == 0 ? "Không tìm thấy camera MVS nào (kiểm tra cáp, IP card mạng, MVS Client có đang mở camera?)"
                                                : $"Tìm thấy {list.Count} camera — chọn trong menu để điền Serial.";
                if (list.Count == 0) return;
                var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                foreach (var d in list)
                {
                    var item = new MenuItem { Header = d.Text };
                    var serial = d.Serial;
                    item.Click += (_, __) => { SerialBox.Text = serial; SerialBox.GetBindingExpression(TextBox.TextProperty)?.UpdateSource(); };
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
            }
            catch (Exception ex)
            {
                GrabText.Foreground = (System.Windows.Media.Brush)FindResource("NgBrush");
                GrabText.Text = ex.Message;
            }
        }

        private void OnBrowse(object sender, RoutedEventArgs e)
        {
            if (Current == null) return;
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Thư mục ảnh cho " + Current.CameraId, SelectedPath = Current.Folder ?? "" })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                Current.Folder = dlg.SelectedPath;
                CamForm.DataContext = null; CamForm.DataContext = Current;
            }
        }

        /// <summary>Chụp 1 ảnh bằng camera tạo từ cấu hình đang sửa (camera thật đang mở trên màn Run sẽ bị chiếm → báo người dùng).</summary>
        private async void OnTestGrab(object sender, RoutedEventArgs e)
        {
            var cfg = Current;
            if (cfg == null) return;
            ((Button)sender).IsEnabled = false;
            GrabText.Foreground = (System.Windows.Media.Brush)FindResource("MutedBrush");
            GrabText.Text = "Đang chụp…";
            try
            {
                var copy = Newtonsoft.Json.JsonConvert.DeserializeObject<CameraSettings>(Newtonsoft.Json.JsonConvert.SerializeObject(cfg));
                var result = await Task.Run(() =>
                {
                    var cam = CreateFor(copy, out var note);
                    try
                    {
                        if (!cam.Open()) return (null, (FrameInput)null, "Không mở được: " + cam.StatusText + note, false);
                        var sw = Stopwatch.StartNew();
                        var f = cam.Grab();
                        return (cam.StatusText, f, $"Chụp {sw.ElapsedMilliseconds} ms · {f.Width}×{f.Height}{note}", true);
                    }
                    catch (Exception ex) { return (null, null, ex.Message + note, false); }
                    finally { cam.Dispose(); }
                });
                GrabText.Foreground = (System.Windows.Media.Brush)FindResource(result.Item4 ? "OkBrush" : "NgBrush");
                GrabText.Text = (result.Item1 != null ? result.Item1 + "\n" : "") + result.Item3;
                GrabImage.Source = result.Item2 == null ? null : ToBitmap(result.Item2);
            }
            finally { ((Button)sender).IsEnabled = true; }
        }

        private static Flow.Runtime.ICamera CreateFor(CameraSettings cfg, out string note)
        {
            note = "";
            if (cfg.Kind == CameraKinds.Mvs)
            {
                note = "\nLưu ý: camera đang mở trên màn Run sẽ báo bận — đóng app khác đang dùng camera trước khi thử.";
                var c = DeviceFactory.CreateMvs(cfg, null);
                if (c != null) return c;
                throw new InvalidOperationException("Bản build này không có camera MVS (cần VisionPro).");
            }
            if (cfg.Kind == CameraKinds.Folder)
            {
                if (AppServices.OpenFolder == null) throw new InvalidOperationException("Đọc thư mục ảnh cần VisionPro.");
                if (!Directory.Exists(cfg.Folder)) throw new DirectoryNotFoundException("Thư mục không tồn tại: " + cfg.Folder);
                return new Flow.Runtime.SimulatedCamera(cfg.CameraId, AppServices.OpenFolder(cfg.Folder));
            }
            return new Flow.Runtime.SimulatedCamera(cfg.CameraId, new SimulatedFrameSource(), 7);
        }

        private static BitmapSource ToBitmap(FrameInput f)
        {
            using (var bmp = FrameImaging.ToBitmap?.Invoke(f.Image))
            {
                if (bmp == null) return null;
                using (var ms = new MemoryStream())
                {
                    bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                    ms.Position = 0;
                    var img = new BitmapImage();
                    img.BeginInit(); img.CacheOption = BitmapCacheOption.OnLoad; img.StreamSource = ms; img.EndInit(); img.Freeze();
                    return img;
                }
            }
        }

        private async void OnTestPlc(object sender, RoutedEventArgs e)
        {
            ((Button)sender).IsEnabled = false;
            PlcTestText.Text = "Đang kết nối…";
            var cfg = _edit.Plc;
            var (ok, msg) = await Task.Run(() => (Devices.PlcService.Test(cfg, out var m), m));
            PlcTestText.Foreground = (System.Windows.Media.Brush)FindResource(ok ? "OkBrush" : "NgBrush");
            PlcTestText.Text = msg;
            ((Button)sender).IsEnabled = true;
        }

        private void OnSave(object sender, RoutedEventArgs e)
        {
            // Đẩy giá trị ô đang sửa (DataGrid / TextBox) vào model trước khi kiểm tra
            ChannelGrid.CommitEdit(DataGridEditingUnit.Row, true);
            if (System.Windows.Input.Keyboard.FocusedElement is TextBox tb) tb.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();

            var err = _edit.Plc.Validate();
            if (_edit.Plc.Enabled && err != null) { TabPlc.IsChecked = true; MessageBox.Show(this, err, "PLC", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            var badFolder = _edit.Cameras.FirstOrDefault(c => c.Kind == CameraKinds.Folder && !Directory.Exists(c.Folder));
            if (badFolder != null)
            {
                TabCam.IsChecked = true; CamList.SelectedItem = badFolder;
                MessageBox.Show(this, $"{badFolder.CameraId}: thư mục ảnh không tồn tại.", "Camera", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            try { AppServices.SaveDevices(_edit); }
            catch (Exception ex) { MessageBox.Show(this, "Không lưu được cấu hình: " + ex.Message, "Lưu", MessageBoxButton.OK, MessageBoxImage.Error); return; }
            DialogResult = true;
        }
    }
}
