using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using VisionApp.Devices;
using VisionApp.Flow.Vm;
using VisionApp.UI.Demo.Bridge;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Cửa sổ Camera / Giao tiếp (PLC Modbus TCP) / Trigger: đọc, ghi cấu hình thiết bị của trạm (devices.json).
    public sealed partial class DemoApp
    {
        private static readonly string[] CamIds = { "CAM1", "CAM2", "CAM3", "CAM4" };

        /// <summary>Sửa cấu hình thiết bị: cần quyền Kỹ sư và không đang AUTO.</summary>
        private bool CanEditDevices()
        {
            if (Auto) { Toast("Dừng sản xuất (Giao diện vận hành › Dừng) trước khi sửa cấu hình thiết bị"); return false; }
            return Views.LoginWindow.Ensure(W, "engineer", "Cài đặt camera / PLC cần quyền Kỹ sư.");
        }

        /// <summary>Lưu cấu hình: tạo lại PLC, đóng camera cũ (lần chụp sau dùng cấu hình mới).</summary>
        private bool SaveDevices(DeviceSettings d)
        {
            if (!CanEditDevices()) return false;
            var err = (d.Plc.Enabled ? d.Plc.Validate() : null) ?? d.Comm?.Validate();
            if (err != null) { Toast(err); return false; }
            try
            {
                AppServices.SaveDevices(d);
                Eng.CloseCameras();
                RestartComm();
            }
            catch (Exception ex) { Toast("Không lưu được: " + ex.Message); return false; }
            Log("Đã lưu cấu hình thiết bị (devices.json)");
            Toast("Đã lưu cấu hình thiết bị");
            UpdDeviceStatus();
            return true;
        }

        private static DeviceSettings EditCopy()
        {
            var d = AppServices.Devices.Clone();
            foreach (var id in CamIds) { d.Camera(id); d.Plc.Channel(id); }
            d.Plc.Channels = CamIds.Select(id => d.Plc.Channel(id)).ToList();
            return d;
        }

        private static TextBox IntBox(int value, Action<int> set, double width = 90)
        {
            var b = Input(value.ToString(CultureInfo.InvariantCulture), v => { if (int.TryParse(v.Trim(), out var x)) set(x); }, width, mono: true);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        private static TextBox NumBox(double value, Action<double> set, double width = 90)
        {
            var b = Input(value.ToString("0.###", CultureInfo.InvariantCulture), v => { if (double.TryParse(v.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x)) set(x); }, width, mono: true);
            b.HorizontalAlignment = HorizontalAlignment.Left;
            return b;
        }

        /// <summary>Luồng của recipe đang mở có Nguồn ảnh = camera này (bản trên màn và bản đang chạy).</summary>
        private string FlowsUsing(string cam)
        {
            var list = new List<string>();
            foreach (var f in Sol.Flows)
            {
                string c;
                try { c = ProductionPlan.CameraOf(Bridge.ToDocument(f)); } catch { continue; }
                if (!string.Equals(c, cam, StringComparison.OrdinalIgnoreCase)) continue;
                var a = Bridge.Active(f);
                list.Add(f.Name + (a == null ? " (chưa kích hoạt)" : $" (v{a.Version})"));
            }
            return list.Count == 0 ? "—" : string.Join(", ", list);
        }

        // ---------------- Camera ----------------

        private static readonly string[] KindLabels = { "Giả lập", "Thư mục ảnh", "Camera MVS (Hikrobot)" };
        private static readonly string[] KindCodes = { CameraKinds.Simulated, CameraKinds.Folder, CameraKinds.Mvs };

        private void CamWin()
        {
            var d = EditCopy();
            var sel = 0; var side = new StackPanel(); var main = new ContentControl();
            var dirty = false;
            void Render()
            {
                side.Children.Clear();
                for (var i = 0; i < CamIds.Length; i++)
                {
                    var ii = i; var pc = AppServices.Cameras.Peek(CamIds[i]);
                    var dot = pc == null ? Hex("#777777") : pc.LastError != null ? Ng : pc.IsConnected ? Ok : Hex("#777777");
                    side.Children.Add(VTab(HStack(Dot(dot), Txt($"Cam{i + 1}", 12, i == sel ? Brushes.White : Hex("#BBBBBB"))), i == sel, () => { sel = ii; Render(); }));
                }
                var id = CamIds[sel]; var c = d.Camera(id);
                var p = new StackPanel();
                p.Children.Add(Section("Thông tin"));
                p.Children.Add(Row("Tên", Txt($"Cam{sel + 1} ({id})")));
                var ki = Math.Max(0, Array.IndexOf(KindCodes, c.Kind));
                p.Children.Add(Row("Giao tiếp", Combo(KindLabels, KindLabels[ki], v => { c.Kind = KindCodes[Array.IndexOf(KindLabels, v)]; dirty = true; Render(); }, 220)));
                var pc2 = AppServices.Cameras.Peek(id);
                var on = pc2 != null && pc2.IsConnected && pc2.LastError == null;
                var stText = pc2 == null ? "Chưa mở" : pc2.LastError != null ? "Lỗi: " + pc2.LastError : pc2.IsConnected ? "Đã kết nối" : "Mất kết nối";
                // Nút trước, chữ trạng thái xuống dòng được (lỗi MVS có thể dài)
                var reBtn = Btn(on ? "Chụp lại" : "Kết nối lại", () => { if (dirty) { Toast("Lưu cấu hình trước"); return; } TestGrab(id, Render); }, small: true);
                reBtn.VerticalAlignment = VerticalAlignment.Top; reBtn.Margin = new Thickness(0, 0, 10, 0);
                var stT = Txt(stText, 12, on ? Ok : pc2?.LastError != null ? Ng : Muted, wrap: true);
                var st = new DockPanel(); DockPanel.SetDock(reBtn, Dock.Left); st.Children.Add(reBtn); st.Children.Add(stT);
                p.Children.Add(Row("Trạng thái", st));
                if (c.Kind == CameraKinds.Mvs)
                {
                    var serial = Input(c.Serial, v => { c.Serial = v.Trim(); dirty = true; }, 180, mono: true);
                    var scan = Btn("Quét", null, small: true);
                    scan.Click += (_, __) =>
                    {
                        IReadOnlyList<(string Serial, string Text)> found;
                        try { found = DeviceFactory.ScanMvs(); } catch (Exception ex) { Toast(ex.Message); return; }
                        if (found.Count == 0) { Toast("Không thấy camera MVS nào"); return; }
                        ShowMenu(found.Select(f => new MI { T = f.Text, Fn = () => { c.Serial = f.Serial; dirty = true; Render(); } }), scan, PlacementMode.Bottom);
                    };
                    scan.Margin = new Thickness(8, 0, 0, 0);
                    p.Children.Add(Row("Địa chỉ (serial)", HStack(serial, scan)));
                    p.Children.Add(Section("Thông số chụp"));
                    p.Children.Add(Row("Phơi sáng (µs)", NumBox(c.ExposureUs, v => { c.ExposureUs = v; dirty = true; })));
                    p.Children.Add(Row("Độ lợi (dB)", NumBox(c.Gain, v => { c.Gain = v; dirty = true; })));
                    p.Children.Add(Row("Chờ ảnh tối đa (ms)", IntBox(c.GrabTimeoutMs, v => { c.GrabTimeoutMs = Math.Max(100, v); dirty = true; })));
                    p.Children.Add(Row("Số lần chụp lại", IntBox(c.GrabRetries, v => { c.GrabRetries = Math.Max(0, v); dirty = true; })));
                    p.Children.Add(Row("Ép Mono8", Switch(c.ForceMono8, v => { c.ForceMono8 = v; dirty = true; })));
                    var lines = Input(c.LightLines, v => { c.LightLines = v; dirty = true; }, 120, mono: true); lines.HorizontalAlignment = HorizontalAlignment.Left;
                    lines.ToolTip = "Line output bật đèn khi chụp, cách nhau dấu phẩy (vd 1,2). Trống = không dùng";
                    p.Children.Add(Row("Line bật đèn", lines));
                    p.Children.Add(Row("Trễ sau bật đèn (ms)", IntBox(c.LightDelayMs, v => { c.LightDelayMs = Math.Max(0, v); dirty = true; })));
                }
                else if (c.Kind == CameraKinds.Folder)
                {
                    var folder = Input(c.Folder, v => { c.Folder = v.Trim(); dirty = true; }, 320, mono: true);
                    var browse = Btn("…", () =>
                    {
                        using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = $"Thư mục ảnh cho {id} (mỗi lần chụp lấy ảnh kế tiếp)", SelectedPath = c.Folder ?? "" })
                            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { c.Folder = dlg.SelectedPath; dirty = true; Render(); }
                    }, small: true);
                    browse.Margin = new Thickness(8, 0, 0, 0);
                    p.Children.Add(Row("Địa chỉ (thư mục)", HStack(folder, browse)));
                    p.Children.Add(Row("", Txt("Mỗi lần chụp lấy ảnh kế tiếp trong thư mục (thử sản xuất khi chưa có camera).", 11.5, Muted, wrap: true)));
                }
                else p.Children.Add(Row("", Txt("Ảnh mô phỏng có sẵn trong app (không cần camera).", 11.5, Muted)));

                p.Children.Add(Section("Luồng dùng camera"));
                p.Children.Add(Row("Luồng", Txt(FlowsUsing(id), 12, null, wrap: true)));
                main.Content = Scroll(p);
            }
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "cam", Title = "Quản lý camera", Icon = "camera", W = 860, H = 600, Body = VTabs(side, main), FootLeft = Txt("Tối đa 4 camera / trạm · lưu vào devices.json", 12, Muted),
                Foot = new UIElement[]
                {
                    Btn("Chụp thử", () => { if (dirty) { Toast("Lưu cấu hình trước khi chụp thử"); return; } TestGrab(CamIds[sel], Render); }, icon: "camera"),
                    Btn("Lưu", () => { if (SaveDevices(d)) { dirty = false; d = EditCopy(); Render(); } }, primary: true),
                    Btn("Đóng", () => w.Close()),
                },
            });
        }

        /// <summary>Chụp một ảnh từ camera dùng chung (luồng nền) và hiện lên khung ảnh.</summary>
        private async void TestGrab(string cam, Action after)
        {
            Toast($"Đang chụp {cam}…");
            var sw = Stopwatch.StartNew();
            try
            {
                var f = await Task.Run(() => Eng.Grab(cam));
                var ms = sw.Elapsed.TotalMilliseconds;
                var img = EngineRun.ToSource(f);
                if (img != null) { HistIdx = null; UpdHistBadge(); DemoFrame.Real = img; FitIfResized(); View?.Redraw(); }
                Toast($"{cam}: {f.Width}×{f.Height} · {ms:0} ms");
                Log($"Chụp thử {cam}: {f.Width}×{f.Height} · {ms:0} ms");
            }
            catch (Exception ex)
            {
                var m = ex.Message.StartsWith(cam, StringComparison.OrdinalIgnoreCase) ? ex.Message : $"{cam}: {ex.Message}";
                Toast(m); Log("Chụp thử " + m, false);
            }
            after?.Invoke(); UpdDeviceStatus();
        }

        // ---------------- Giao tiếp (bố cục VisionMaster: Thiết bị / Nhận / Gửi / Heartbeat / Phản hồi) ----------------

        /// <summary>Ô địa chỉ thanh ghi "D [100]".</summary>
        private static UIElement RegBox(int value, Action<int> set, double width = 70) => HStack(Txt("D ", 12, Muted), IntBox(value, set, width));
    }
}
