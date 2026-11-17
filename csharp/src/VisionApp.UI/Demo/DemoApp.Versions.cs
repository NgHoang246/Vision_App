using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using VisionApp.Flow.Nodes;
using VisionApp.UI.Demo.Bridge;
using VisionApp.UI.Views;
using static VisionApp.UI.Demo.DemoUi;

namespace VisionApp.UI.Demo
{
    // Phiên bản luồng (kích hoạt / so sánh / nhãn trên tab) và phân quyền sửa trên màn VisionMaster.
    public sealed partial class DemoApp
    {
        // ---------------- phân quyền ----------------

        /// <summary>Được sửa giải pháp: không khóa và người đăng nhập có quyền Kỹ sư trở lên. Người vận hành chỉ chạy và xem.</summary>
        public bool EditAllowed => !Sol.Locked && AppServices.Session.AtLeast("engineer");

        public string ReadOnlyReason => Sol.Locked ? "Giải pháp đang khóa – bấm “Khóa” để mở khóa chỉnh sửa" : "Chỉ xem – sửa giải pháp cần quyền Kỹ sư";

        /// <summary>
        /// Kiểm tra trước khi sửa. Chưa đủ quyền: <paramref name="prompt"/> = true thì mở cửa sổ đăng nhập Kỹ sư, false thì chỉ báo
        /// (dùng giữa thao tác chuột, không mở hộp thoại).
        /// </summary>
        public bool CanEdit(bool prompt = true)
        {
            if (Sol.Locked) { Toast(ReadOnlyReason); return false; }
            if (AppServices.Session.AtLeast("engineer")) return true;
            if (!prompt) { Toast(ReadOnlyReason); return false; }
            if (!LoginWindow.Ensure(W, "engineer", "Sửa giải pháp cần quyền Kỹ sư.")) return false;
            OnSessionChanged();
            return true;
        }

        private bool _sessionHooked;

        private void HookSession()
        {
            if (_sessionHooked) return;
            _sessionHooked = true;
            AppServices.Session.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(Services.SessionService.User)) W.Dispatcher.BeginInvoke(new Action(OnSessionChanged));
            };
        }

        /// <summary>Đổi người dùng / khóa: cập nhật thanh công cụ, tiêu đề; hộp tham số đang mở dựng lại theo quyền mới.</summary>
        public void OnSessionChanged()
        {
            UpdRunUI(); UpdTitle();
            if (_pnl != null) { var n = _pnl.N; ClosePanel(null); OpenPanel(n); }
        }

        // ---------------- nhãn phiên bản trên tab ----------------

        private readonly List<(DFlow F, TextBlock T, FrameworkElement Tab)> _verLabels = new List<(DFlow, TextBlock, FrameworkElement)>();

        private TextBlock VersionTag(DFlow f, FrameworkElement tab)
        {
            var t = Txt("", 10, Muted);
            t.Margin = new Thickness(0, 0, 6, 0);
            t.VerticalAlignment = VerticalAlignment.Center;
            _verLabels.Add((f, t, tab));
            return t;
        }

        /// <summary>Cập nhật chữ phiên bản trên các tab (gọi mỗi giây và sau khi lưu / kích hoạt).</summary>
        public void UpdVersionLabels()
        {
            if (Bridge == null) return;
            foreach (var (f, t, tab) in _verLabels)
            {
                (string Short, string Long, bool Running) v;
                try { v = Bridge.VersionLabel(f); } catch (Exception ex) { v = ("?", ex.Message, false); }
                t.Text = v.Short;
                t.Foreground = v.Running && !v.Short.Contains("nháp") ? Ok : Muted;
                tab.ToolTip = v.Long + "\nChuột phải: menu luồng (Kích hoạt, So sánh…) · Double-click: đổi tên";
            }
        }

        // ---------------- kích hoạt / so sánh ----------------

        private VmVersionHost Host(DFlow f) => new VmVersionHost(Bridge, f, W.Vm.FlowEngine,
            m => { Toast(m); Log(m); }, (fl, folder, idx) => OpenCompareImage(fl, folder, idx));

        private bool NeedRecipe()
        {
            if (Recipe != null) return true;
            Toast("Lưu giải pháp (đặt tên recipe) trước khi kích hoạt / so sánh");
            return false;
        }

        public void ActivateFlow(DFlow f)
        {
            if (!NeedRecipe()) return;
            if (!LoginWindow.Ensure(W, "engineer", "Kích hoạt luồng cần quyền Kỹ sư.")) return;
            OnSessionChanged();
            if (ActivateWindow.Open(W, Host(f))) OnActivated(Bridge.Active(f), f);
            UpdVersionLabels();
        }

        public void CompareFlow(DFlow f)
        {
            if (!NeedRecipe()) return;
            if (Bridge.Active(f) == null) { Toast($"{f.Name} chưa có bản đang chạy để so sánh"); return; }
            CompareWindow.Open(W, Host(f));
        }

        /// <summary>Mở ảnh đổi kết quả từ cửa sổ So sánh: luồng đọc thư mục ảnh thì nhảy tới đúng ảnh và chạy lại luồng.</summary>
        private async void OpenCompareImage(DFlow fl, string folder, int index)
        {
            var i = Sol.Flows.IndexOf(fl);
            if (i < 0) { Toast("Luồng không còn trên màn"); return; }
            if (i != Sol.Cur) SwitchFlow(i);
            var doc = Bridge.ToDocument(fl);
            var node = folder == null ? null : doc.Nodes.FirstOrDefault(n => n.Type == "imagefile" && !n.Disabled);
            if (node == null) { Toast($"Ảnh #{index} của bộ so sánh – luồng không đọc thư mục ảnh nên không mở được ở đây"); return; }
            List<string> files;
            try { files = ImageFileNode.ListImages(folder); } catch (Exception ex) { Toast(ex.Message); return; }
            if (index < 1 || index > files.Count) { Toast($"Ảnh #{index} không có trong thư mục (tệp .idb / .cdb nhiều ảnh?)"); return; }
            ImageFileNode.Seek(fl.Id, node.Id, folder, index - 1);
            if (Running) return;
            Running = true; UpdRunUI();
            try { await RunFlow(fl, true, advance: false); }
            finally { Running = false; }
            Log($"So sánh: mở ảnh #{index} {System.IO.Path.GetFileName(files[index - 1])} · {fl.Name}");
            RenderResults(); RenderTree(); View?.Redraw(); Canvas.InvalidateVisual(); UpdRunUI();
        }
    }
}
