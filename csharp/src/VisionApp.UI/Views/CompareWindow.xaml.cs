using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Versioning;
using VisionApp.UI.ViewModels;

namespace VisionApp.UI.Views
{
    /// <summary>So sánh bản đang chạy ↔ bản nháp trên bộ ảnh hiện tại (golden set nếu có nhãn).</summary>
    public partial class CompareWindow : Window
    {
        public const int MaxImages = 160;
        public const double FalseAlarmTarget = 0.02;
        private readonly IFlowVersionHost _vm;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private sealed class ChangeItem
        {
            public CompareChange Change { get; set; }
            public string Text { get; set; }
            public Brush Brush { get; set; }
        }

        /// <summary>Mở cửa sổ so sánh (cần có bản đang chạy và bộ ảnh).</summary>
        public static void Open(Window owner, IFlowVersionHost vm)
        {
            if (vm.ActiveInfo == null) { MessageBox.Show(owner, "Luồng chưa có bản đang chạy để so sánh.", "So sánh"); return; }
            if (vm.FrameSource == null || vm.FrameSource.Count == 0) { MessageBox.Show(owner, "Không có bộ ảnh để so sánh.", "So sánh"); return; }
            new CompareWindow(vm) { Owner = owner }.Show();
        }

        public CompareWindow(IFlowVersionHost vm)
        {
            InitializeComponent();
            _vm = vm;
            var a = vm.ActiveInfo;
            TitleText.Text = $"So sánh v{a?.Version} ↔ v{vm.DraftVersion} nháp · {vm.FlowLabel}";
            BaseHeader.Text = $"v{a?.Version} đang chạy";
            DraftHeader.Text = $"v{vm.DraftVersion} nháp";
            var labeled = vm.FrameSource is ILabeledFrameSource;
            SourceText.Text = $"Nguồn ảnh: {vm.FrameSource.Name} · tối đa {Math.Min(MaxImages, vm.FrameSource.Count)} ảnh" +
                              (labeled ? " · có nhãn OK/NG (golden set)" : " · chưa có nhãn: chỉ liệt kê ảnh đổi kết quả (thêm labels.csv vào thư mục để tính tỉ lệ)");
            Loaded += async (_, __) => await Run();
            Closed += (_, __) => _cts.Cancel();
        }

        private async System.Threading.Tasks.Task Run()
        {
            var progress = new Progress<(int Done, int Total)>(p =>
            {
                Progress.Maximum = p.Total; Progress.Value = p.Done;
                ProgressText.Text = $"Đã chạy {p.Done}/{p.Total} ảnh…";
            });
            CompareResult r;
            try { r = await _vm.CompareAsync(MaxImages, progress, _cts.Token); }
            catch (Exception ex) { ProgressText.Text = "Không so sánh được: " + ex.Message; StopButton.IsEnabled = false; return; }
            StopButton.IsEnabled = false;
            if (r.Cancelled) { ProgressText.Text = $"Đã dừng sau {r.Count} ảnh — chưa ghi nhận kết quả so sánh"; return; }
            Show(r);
            ActivateButton.IsEnabled = true;
        }

        private void Show(CompareResult r)
        {
            ProgressText.Text = $"Xong {r.Count} ảnh ({r.Labeled} có nhãn) lúc {r.At:HH:mm:ss}";
            MetricsGrid.Visibility = Visibility.Visible;
            string P(double? x) => x.HasValue ? x.Value.ToString("P1") : "—";
            B1.Text = P(r.Base.Recall); D1.Text = P(r.Draft.Recall); C1.Text = Delta(r.Base.Recall, r.Draft.Recall, higherIsBetter: true);
            B2.Text = P(r.Base.FalseAlarm); D2.Text = P(r.Draft.FalseAlarm); C2.Text = Delta(r.Base.FalseAlarm, r.Draft.FalseAlarm, higherIsBetter: false);
            B3.Text = r.Base.Ng.ToString(); D3.Text = r.Draft.Ng.ToString(); C3.Text = (r.Draft.Ng - r.Base.Ng).ToString("+0;-0;0");
            B4.Text = $"{r.Base.AvgMs:0.0} ms"; D4.Text = $"{r.Draft.AvgMs:0.0} ms"; C4.Text = $"{r.Draft.AvgMs - r.Base.AvgMs:+0.0;-0.0;0} ms";
            C1.Foreground = Color(r.Base.Recall, r.Draft.Recall, true);
            C2.Foreground = Color(r.Base.FalseAlarm, r.Draft.FalseAlarm, false);
            if (r.Draft.FalseAlarm > FalseAlarmTarget)
                WarnText.Text = $"⚠ Báo nhầm của bản nháp {r.Draft.FalseAlarm:P1} vượt mục tiêu {FalseAlarmTarget:P0}.";
            if (r.Draft.Errors > 0)
                WarnText.Text += $" ⚠ Bản nháp có {r.Draft.Errors} ảnh ra LỖI (node lỗi / thiếu dữ liệu).";

            ChangesTitle.Text = $"{r.Changes.Count} ẢNH ĐỔI KẾT QUẢ" + (r.Changes.Count > 0 ? " — bấm đúp để mở trong editor · ✔ đúng nhãn, ✘ sai nhãn" : "");
            ChangesList.ItemsSource = r.Changes.Select(c => new ChangeItem
            {
                Change = c,
                Text = $"#{c.Index} {V(c.Base)}→{V(c.Draft)}" + (c.DraftCorrect == null ? "" : c.DraftCorrect.Value ? " ✔" : " ✘"),
                Brush = (Brush)FindResource(c.DraftCorrect == false ? "NgBrush" : c.DraftCorrect == true ? "OkBrush" : "FgBrush"),
            }).ToList();
        }

        private static string V(FlowVerdict v) => v == FlowVerdict.Ok ? "OK" : v == FlowVerdict.Ng ? "NG" : v == FlowVerdict.Error ? "LỖI" : "—";

        private static string Delta(double? a, double? b, bool higherIsBetter)
        {
            if (!a.HasValue || !b.HasValue) return "—";
            var d = (b.Value - a.Value) * 100;
            return Math.Abs(d) < 0.05 ? "0" : $"{(d > 0 ? "▲" : "▼")} {Math.Abs(d):0.0} điểm %";
        }

        private Brush Color(double? a, double? b, bool higherIsBetter)
        {
            if (!a.HasValue || !b.HasValue || Math.Abs(b.Value - a.Value) < 1e-9) return (Brush)FindResource("MutedBrush");
            var better = higherIsBetter ? b > a : b < a;
            return (Brush)FindResource(better ? "OkBrush" : "NgBrush");
        }

        private void OnStop(object sender, RoutedEventArgs e) => _cts.Cancel();

        private void OnOpenChange(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (!(ChangesList.SelectedItem is ChangeItem item)) return;
            _vm.OpenImage(item.Change.Index);
            Close();
        }

        private void OnActivate(object sender, RoutedEventArgs e)
        {
            Close();
            ActivateWindow.Open(Owner, _vm);
        }
    }
}
