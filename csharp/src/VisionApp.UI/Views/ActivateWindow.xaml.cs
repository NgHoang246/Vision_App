using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using VisionApp.Flow.Engine;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    /// <summary>Kích hoạt bản nháp (wireframe S4-i): kiểm tra hợp lệ, cảnh báo so sánh, ghi chú bắt buộc, áp dụng ngay / khi đổi ca.</summary>
    public partial class ActivateWindow : Window
    {
        private readonly IFlowVersionHost _vm;
        private bool _hasErrors;

        private sealed class Check
        {
            public string Mark { get; set; }
            public string Text { get; set; }
            public Brush Bg { get; set; }
            public Brush Fg { get; set; }
        }

        private ActivateWindow(IFlowVersionHost vm)
        {
            InitializeComponent();
            _vm = vm;
            TitleText.Text = $"Kích hoạt luồng {vm.FlowLabel} · {vm.Recipe} v{vm.DraftVersion}";
            WhoText.Text = $"Người kích hoạt: {AppServices.Session.DisplayText} · ghi vào audit log";
            NowRadio.Content = $"Ngay (luồng {vm.FlowLabel} dừng khoảng 1 giây)";
            GoButton.Content = $"Kích hoạt v{vm.DraftVersion}";
            BuildChecks();
        }

        /// <summary>Mở cửa sổ kích hoạt; yêu cầu quyền Kỹ sư (Plan.md mục 10.2). true: đã kích hoạt.</summary>
        public static bool Open(Window owner, IFlowVersionHost vm)
        {
            if (!LoginWindow.Ensure(owner, "engineer", "Kích hoạt luồng cần quyền Kỹ sư.")) return false;
            return new ActivateWindow(vm) { Owner = owner }.ShowDialog() == true;
        }

        private void BuildChecks()
        {
            var list = new List<Check>();
            Brush R(string k) => (Brush)FindResource(k);
            void Add(string kind, string text) => list.Add(new Check
            {
                Mark = kind == "ok" ? "✔" : kind == "ng" ? "✘" : "⚠", Text = text,
                Bg = R(kind == "ok" ? "OkBrush" : kind == "ng" ? "NgBrush" : "WarnSoftBrush"),
                Fg = kind == "warn" ? R("WarnBrush") : Brushes.White,
            });

            var doc = _vm.Document;
            var rep = FlowValidator.Validate(doc, _vm.Registry);
            _hasErrors = !rep.IsValid;
            if (rep.IsValid)
            {
                if (doc.Nodes.Exists(n => n.Type == "result")) Add("ok", "Mọi nhánh đều kết thúc bằng node Kết quả");
                Add("ok", "Không còn cổng bắt buộc chưa nối");
            }
            foreach (var e in rep.Errors) Add("ng", e);
            foreach (var w in rep.Warnings) Add("warn", w);

            if (_vm.ActiveInfo != null)
            {
                var c = _vm.LastCompare;
                if (c == null)
                {
                    Add("warn", "Chưa so sánh với bản đang chạy trên bộ ảnh");
                    CompareButton.Visibility = Visibility.Visible;
                }
                else
                {
                    Add("ok", $"Đã so sánh trên {c.Count} ảnh lúc {c.At:HH:mm} · {c.Changes.Count} ảnh đổi kết quả");
                    if (c.Draft.FalseAlarm > CompareWindow.FalseAlarmTarget) Add("warn", $"Báo nhầm {c.Draft.FalseAlarm:P1} vượt mục tiêu {CompareWindow.FalseAlarmTarget:P0}");
                    if (c.Draft.Recall < c.Base.Recall) Add("warn", $"Bắt lỗi giảm: {c.Base.Recall:P1} → {c.Draft.Recall:P1}");
                }
            }
            else Add("ok", "Bản đầu tiên của luồng này");
            if (_vm.IsDirty) Add("warn", "Có thay đổi chưa lưu nháp — sẽ được kích hoạt theo nội dung đang mở");

            Checks.ItemsSource = list;
            if (_hasErrors) ErrorText.Text = "Sửa các lỗi ở trên trước khi kích hoạt.";
        }

        private void OnNoteChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) =>
            GoButton.IsEnabled = !_hasErrors && !string.IsNullOrWhiteSpace(NoteBox.Text);

        private void OnCompare(object sender, RoutedEventArgs e)
        {
            Close();
            CompareWindow.Open(Owner, _vm);
        }

        private async void OnGo(object sender, RoutedEventArgs e)
        {
            GoButton.IsEnabled = false;
            try
            {
                await _vm.ActivateAsync(NoteBox.Text, NowRadio.IsChecked == true);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ErrorText.Text = ex.Message;
                GoButton.IsEnabled = true;
            }
        }
    }
}
