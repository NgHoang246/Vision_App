using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VisionApp.Flow.Vm;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Menu Công cụ theo hướng dẫn VisionMaster / DobotVisionStudio: Hàng đợi dữ liệu, Hướng dẫn hiệu chuẩn, Xuất chương trình.
    public sealed partial class DemoApp
    {
        /// <summary>
        /// Hướng dẫn hiệu chuẩn 1 phím: chọn kiểu (tĩnh / động / ánh xạ) và camera → tạo luồng hiệu chuẩn dựng sẵn module,
        /// mở hộp tham số của module hiệu chuẩn kèm các bước cần làm.
        /// </summary>
        private void CalibGuideWin()
        {
            if (!CanEdit()) return;
            var kinds = new[]
            {
                ("calstatic", "Hiệu chuẩn tĩnh", "Camera đứng yên + bàn cờ → quan hệ pixel ↔ mm", "checker", "calboard",
                    "1. Đặt bàn cờ trong trường nhìn, chạy 1 lần (F5)\n2. Mở Hiệu chuẩn bàn cờ, nhập cỡ ô (mm), bấm Hiệu chuẩn\n3. Dùng Nạp hiệu chuẩn / Chuyển đổi hiệu chuẩn ở luồng đo"),
                ("caldyn", "Hiệu chuẩn động", "Robot / bàn trượt di chuyển mark tới N vị trí → N điểm", "points", "caln",
                    "1. Tạo mô hình cho mark ở Định vị mark\n2. Mỗi vị trí: chạy 1 lần, ghi tọa độ pixel của mark và tọa độ robot X/Y\n3. Nhập các cặp px,py,mmX,mmY vào Hiệu chuẩn N điểm (≥ 3 điểm)"),
                ("calmap", "Hiệu chuẩn ánh xạ", "Điểm ở camera A → tọa độ thật → camera B", "transform", "cammap",
                    "1. Hiệu chuẩn từng camera trước (tĩnh hoặc động), xuất tệp hiệu chuẩn\n2. Chọn tệp ở Hiệu chuẩn camera A / B\n3. Ánh xạ camera trả điểm theo pixel camera B"),
            };
            var sel = 0; var cam = DemoCatalog.Cams[0];
            var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            var steps = Txt("", 12, Muted, wrap: true);
            void Render()
            {
                cards.Children.Clear();
                for (var i = 0; i < kinds.Length; i++)
                {
                    var (_, title, sub, ic, _, _) = kinds[i]; var ii = i; var on = i == sel;
                    var card = new Border
                    {
                        Margin = new Thickness(0, 0, 12, 0), Padding = new Thickness(12), MinHeight = 110, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(on ? 2 : 1),
                        BorderBrush = on ? Accent : Line2, Background = Panel2, Cursor = System.Windows.Input.Cursors.Hand,
                        Child = VStack(Icon(ic, 30, on ? Accent : Muted), new Border { Height = 8 }, Txt(title, 14, Brushes.White, true), Txt(sub, 11.5, Muted, wrap: true)),
                    };
                    card.MouseLeftButtonUp += (_, __) => { sel = ii; Render(); };
                    cards.Children.Add(card);
                }
                steps.Text = kinds[sel].Item6;
            }
            Render();
            var body = new StackPanel { Margin = new Thickness(18, 14, 18, 10) };
            body.Children.Add(cards);
            body.Children.Add(Section("Nguồn ảnh"));
            body.Children.Add(Row("Camera", Combo(DemoCatalog.Cams, cam, v => cam = v, 260)));
            body.Children.Add(Section("Các bước"));
            body.Children.Add(new Border { Margin = new Thickness(24, 4, 14, 0), Child = steps });
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "calguide", Title = "Hướng dẫn hiệu chuẩn", Icon = "checker", W = 820, H = 470, Body = Scroll(body),
                FootLeft = Txt("Tạo một luồng hiệu chuẩn mới trong giải pháp đang mở", 12, Muted),
                Foot = new UIElement[]
                {
                    Btn("Hủy", () => w.Close()),
                    Btn("Tạo", () =>
                    {
                        var (k, title, _, _, calKey, how) = kinds[sel];
                        PushUndo();
                        var f = DSolution.MkFlow(title); f.Id = Bridge.NewFlowId(Recipe ?? "_", Sol.Flows);
                        SeedFlow(f, k, Array.IndexOf(DemoCatalog.Cams, cam) + 1);
                        Sol.Flows.Add(f); SwitchFlow(Sol.Flows.Count - 1);
                        w.Close();
                        Log($"Tạo luồng {title} · " + how.Replace("\n", " · "));
                        var calNode = f.Nodes.FirstOrDefault(n => n.K == calKey);
                        if (calNode != null) OpenPanel(calNode);
                        Toast($"Đã tạo luồng {title} · các bước ở Nhật ký");
                    }, primary: true),
                },
            });
        }

        /// <summary>
        /// Xuất chương trình (VisionMaster: Export Program): thư mục chạy độc lập gồm app, giải pháp đang mở, cấu hình thiết bị
        /// và cài đặt khởi động (mở thẳng Giao diện vận hành, nạp giải pháp này). Dữ liệu nằm trong thư mục xuất (chế độ portable).
        /// </summary>
        private void ExportWin()
        {
            if (Recipe == null) { Toast("Lưu giải pháp (đặt tên recipe) trước khi xuất chương trình"); return; }
            if (Sol.Flows.Any(Bridge.IsDirty)) { Toast("Giải pháp có thay đổi chưa lưu – bấm Lưu trước khi xuất"); return; }
            var name = Recipe; var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "VisionApp_" + Recipe);
            bool startRun = false, devices = true;
            var dirBox = Input(dir, v => dir = v.Trim(), 380);
            var browse = IconBtn("open", "Chọn thư mục", () =>
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Thư mục xuất chương trình" })
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK) { dir = System.IO.Path.Combine(dlg.SelectedPath, "VisionApp_" + name); dirBox.Text = dir; }
            });
            var body = VStack(Section("Chương trình"),
                Row("Tên", Input(name, v => name = v.Trim(), 240)),
                Row("Thư mục xuất", HStack(dirBox, browse)),
                Section("Khi mở chương trình"),
                Row("Giải pháp", Txt(Recipe + $" · {Sol.Flows.Count} luồng")),
                Row("Giao diện", Txt("Giao diện vận hành")),
                Row("Chạy sản xuất ngay", Switch(startRun, v => startRun = v)),
                Row("Kèm cấu hình thiết bị", Switch(devices, v => devices = v)),
                new TextBlock { Text = "Thư mục xuất gồm app (app\\), dữ liệu riêng (data\\: giải pháp, phiên bản luồng, cấu hình tool, thiết bị) và tệp chạy " +
                                      "<tên>.cmd. Chương trình xuất dùng dữ liệu trong thư mục của nó, không đụng dữ liệu của app này.",
                    Foreground = Muted, Margin = new Thickness(24, 8, 14, 0), TextWrapping = TextWrapping.Wrap });
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "export", Title = "Xuất chương trình", Icon = "save", W = 680, H = 470, Body = Scroll(body),
                Foot = new UIElement[]
                {
                    Btn("Hủy", () => w.Close()),
                    Btn("Xuất", () =>
                    {
                        if (name.Length == 0 || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) { Toast("Tên chương trình không hợp lệ"); return; }
                        try
                        {
                            var n = ProgramExport.Export(dir, name, Recipe, Bridge.Store.Root, AppServices.DataDir, AppDomain.CurrentDomain.BaseDirectory, startRun, devices);
                            w.Close(); Log($"Xuất chương trình {name} → {dir} ({n} tệp)"); Toast("Đã xuất chương trình · " + dir);
                        }
                        catch (Exception ex) { Toast("Không xuất được: " + ex.Message); }
                    }, primary: true),
                },
            });
        }
        /// <summary>Hàng đợi dữ liệu: STT, tên, kiểu, số dòng tối đa; xem số dòng đang có, xóa dữ liệu.</summary>
        private void QueueWin()
        {
            var defs = DataQueues.Defs;
            var holder = new ContentControl();
            void Render()
            {
                var c = new[] { false, false, false, false, false, true };
                var t = new Table(new[] { "STT", "Tên hàng đợi", "Kiểu dữ liệu", "Số dòng tối đa", "Đang có", "Thao tác" }, new[] { "50", "*", "110", "120", "90", "110" }, c);
                for (var i = 0; i < defs.Count; i++)
                {
                    var d = defs[i];
                    var cnt = DataQueues.Defs.Any(x => x.Name == d.Name) ? DataQueues.Count(d.Name).ToString() : "–";
                    t.AddRow(new object[]
                    {
                        i.ToString(), Input(d.Name, v => d.Name = v.Trim()), Combo(new[] { "int", "float", "string" }, d.Type, v => d.Type = v),
                        IntBox(d.Capacity, v => d.Capacity = Math.Max(1, v)), Txt(cnt, 12, Muted),
                        HStack(IconBtn("trash", "Xóa dữ liệu đang có", () => { DataQueues.Clear(d.Name); Render(); }), IconBtn("close", "Bỏ hàng đợi", () => { defs.Remove(d); Render(); })),
                    }, center: c);
                }
                holder.Content = defs.Count == 0
                    ? Empty("Chưa có hàng đợi. Bấm Thêm. Module Gửi dữ liệu (Gửi tới: Hàng đợi dữ liệu) đưa dữ liệu vào, module Nhận dữ liệu lấy ra theo thứ tự vào trước ra trước.")
                    : (UIElement)Scroll(t.Grid);
            }
            var add = Btn("Thêm", () => { var n = 0; while (defs.Any(x => x.Name == "queue" + n)) n++; defs.Add(new DataQueueDef { Name = "queue" + n }); Render(); }, icon: "plus");
            var clr = Btn("Xóa dữ liệu tất cả", () => { DataQueues.Clear(); Render(); }, icon: "trash");
            var top = new Border { Padding = new Thickness(12, 10, 12, 10), BorderBrush = Line, BorderThickness = new Thickness(0, 0, 0, 1), Child = HStack(add, new Border { Width = 8 }, clr) };
            var body = new DockPanel(); DockPanel.SetDock(top, Dock.Top); body.Children.Add(top); body.Children.Add(holder);
            Render();
            Win w = null;
            w = OpenWin(new WinOpts
            {
                Id = "queue", Title = "Hàng đợi dữ liệu", Icon = "csv", W = 820, H = 460, Body = body,
                FootLeft = Txt("Nhiều hàng đợi trong một module Nhận dữ liệu: chỉ lấy khi mọi hàng đợi đều có dữ liệu", 12, Muted),
                Foot = new UIElement[] { Btn("Lưu", () =>
                {
                    var names = defs.Select(d => d.Name).Where(n => n.Length > 0).ToList();
                    if (names.Count != defs.Count) { Toast("Tên hàng đợi không được để trống"); return; }
                    if (names.Distinct().Count() != names.Count) { Toast("Trùng tên hàng đợi"); return; }
                    DataQueues.Define(defs);
                    if (Recipe != null) { try { Bridge.SaveQueues(Recipe, DataQueues.Defs); } catch (Exception ex) { Toast("Không lưu được: " + ex.Message); return; } }
                    defs = DataQueues.Defs; Render();
                    Toast(Recipe != null ? $"Đã lưu {defs.Count} hàng đợi của {Recipe}" : "Đã cập nhật hàng đợi · lưu giải pháp để giữ lại");
                }, primary: true), Btn("Đóng", () => w.Close()) },
            });
        }
    }
}
