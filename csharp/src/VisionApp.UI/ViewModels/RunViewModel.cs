using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Runtime;

namespace VisionApp.UI.ViewModels
{
    /// <summary>Màn Run (S2, Wireframe_UI.md; tham khảo màn chính SmartInspection): lưới camera, AUTO, chạy tất cả, bộ đếm, log.</summary>
    public sealed partial class RunViewModel : ObservableObject, Services.IPlcHost
    {
        private readonly MainViewModel _main;
        private readonly DispatcherTimer _autoTimer;
        private readonly string _counterFile;
        private readonly Dictionary<string, DateTime> _lastAuto = new Dictionary<string, DateTime>();

        public RunViewModel(MainViewModel main)
        {
            _main = main;
            _counterFile = AppServices.DataPath("counters.json");
            AppServices.DeviceLog = (level, text) => Log(level, text);
            var saved = CounterStore.Load(_counterFile);
            foreach (var ed in main.Cameras)
            {
                var ch = new CameraChannel(ed.CameraId, ed.CameraName, ed.Engine)
                {
                    Camera = AppServices.CreateCamera(ed.CameraId),
                    Counters = saved.TryGetValue(ed.CameraId, out var c) ? c : new Counters(),
                };
                OpenCamera(ch);
                if (ed.BaseDocument != null) ch.SetFlow(Flow.Serialization.FlowSerializer.Clone(ed.BaseDocument), ed.ActiveInfo);
                var tile = new CameraTileViewModel(this, ch, ed);
                ch.Completed += r => Application.Current.Dispatcher.BeginInvoke(new Action(() => OnCompleted(tile, r)));
                // Kích hoạt bản mới trong Setup → áp dụng ngay hoặc chờ đổi ca
                ed.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName != nameof(FlowEditorViewModel.ActiveInfo) || ed.ActiveInfo == null) return;
                    var doc = Flow.Serialization.FlowSerializer.Clone(ed.BaseDocument);
                    if (ed.ActiveInfo.Apply == "shift") { ch.SetPending(doc, ed.ActiveInfo); Log("info", $"{ch.CameraId}: v{ed.ActiveInfo.Version} chờ đổi ca"); }
                    else { ch.SetFlow(doc, ed.ActiveInfo); Log("info", $"{ch.CameraId}: đang chạy v{ed.ActiveInfo.Version}"); }
                    tile.Refresh();
                };
                Tiles.Add(tile);
                tile.Refresh();
            }
            _autoTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _autoTimer.Tick += (_, __) => AutoTick();
            Log("info", $"Màn Run sẵn sàng · {Tiles.Count(t => t.HasFlow)} camera có flow đang chạy");
        }

        public ObservableCollection<CameraTileViewModel> Tiles { get; } = new ObservableCollection<CameraTileViewModel>();
        public ObservableCollection<RunLogLine> LogLines { get; } = new ObservableCollection<RunLogLine>();

        [ObservableProperty] private CameraTileViewModel _zoomed;
        [ObservableProperty] private bool _isAuto;
        [ObservableProperty] private FlowVerdict _cycleVerdict = FlowVerdict.None;
        [ObservableProperty] private string _cycleText = "SẴN SÀNG";
        [ObservableProperty] private string _cycleInfo = "";
        [ObservableProperty] private bool _isRunningAll;
        [ObservableProperty] private bool _publishResults = true;

        public IEnumerable<CameraTileViewModel> VisibleTiles => Zoomed != null ? new[] { Zoomed } : (IEnumerable<CameraTileViewModel>)Tiles;
        public int Columns => Zoomed != null || Tiles.Count <= 1 ? 1 : 2;
        public int AutoIntervalMs { get; set; } = 1500;
        public string ModeText => IsAuto ? "AUTO" : "MANUAL";
        public long Total => Tiles.Sum(t => t.Channel.Counters.Total);
        public long Ok => Tiles.Sum(t => t.Channel.Counters.Ok);
        public long Ng => Tiles.Sum(t => t.Channel.Counters.Ng);
        public long Err => Tiles.Sum(t => t.Channel.Counters.Error);
        public string YieldText => Total == 0 ? "—" : $"{Ok * 100.0 / Total:0.0} %";
        public string CameraStatus => string.Join("\n", Tiles.Select(t => $"{t.CameraId}: {t.Channel.Camera?.StatusText}"));
        public string PlcStatus => AppServices.Plc?.StatusText ?? "PLC: chưa cấu hình (AUTO dùng trigger giả lập)";
        public string ServerStatus => $"Máy chủ: {AppServices.ServerUrl} · gửi {AppServices.Publisher.SentCount}, lỗi {AppServices.Publisher.FailedCount}, chờ {AppServices.Publisher.QueueLength}";

        partial void OnZoomedChanged(CameraTileViewModel value) { OnPropertyChanged(nameof(VisibleTiles)); OnPropertyChanged(nameof(Columns)); }
        private bool _plcOwned;

        partial void OnIsAutoChanged(bool value)
        {
            OnPropertyChanged(nameof(ModeText));
            if (value)
            {
                if (AppServices.Plc != null && AppServices.Plc.IsRunning)
                {
                    Log("err", "PLC đang dùng cho sản xuất ở màn VisionMaster — dừng AUTO ở đó trước");
                    Application.Current.Dispatcher.BeginInvoke(new Action(() => IsAuto = false));
                    return;
                }
                if (AppServices.Plc != null && AppServices.Plc.IsEnabled) { AppServices.Plc.Start(this); _plcOwned = true; Log("info", "Vào AUTO · lắng nghe trigger PLC"); }
                else { _autoTimer.Start(); Log("warn", $"Vào AUTO · chưa có PLC, dùng trigger giả lập mỗi {AutoIntervalMs} ms"); }
            }
            else
            {
                _autoTimer.Stop();
                if (_plcOwned) { AppServices.Plc?.Stop(); _plcOwned = false; }
                Log("info", "Dừng AUTO");
            }
            foreach (var t in Tiles) t.Refresh();
        }

        public void ToggleZoom(CameraTileViewModel t) => Zoomed = Zoomed == t ? null : t;

        /// <summary>Mở camera trên luồng nền (camera MVS có thể mất vài giây), cập nhật trạng thái khi xong.</summary>
        private void OpenCamera(CameraChannel ch)
        {
            var cam = ch.Camera;
            Task.Run(() =>
            {
                try { if (!cam.Open()) Log("err", $"{ch.CameraId}: không mở được camera — {cam.StatusText}"); }
                catch (Exception ex) { Log("err", $"{ch.CameraId}: {ex.Message}"); }
                Application.Current.Dispatcher.BeginInvoke(new Action(RefreshDevices));
            });
        }

        /// <summary>Cập nhật dòng trạng thái camera / PLC (gọi được từ luồng nền).</summary>
        public void RefreshDevices()
        {
            if (!Application.Current.Dispatcher.CheckAccess()) { Application.Current.Dispatcher.BeginInvoke(new Action(RefreshDevices)); return; }
            OnPropertyChanged(nameof(CameraStatus)); OnPropertyChanged(nameof(PlcStatus));
        }

        /// <summary>Sau khi lưu Cài đặt thiết bị: đóng camera cũ, tạo camera mới theo cấu hình.</summary>
        public void ReloadCameras()
        {
            foreach (var t in Tiles)
            {
                if (t.IsLive) t.ToggleLiveCommand.Execute(null);
                var old = t.Channel.ReplaceCamera(AppServices.CreateCamera(t.CameraId));
                try { old?.Dispose(); } catch { }
                OpenCamera(t.Channel);
            }
            Log("info", "Đã áp dụng cấu hình thiết bị mới");
            RefreshDevices();
        }

        [RelayCommand]
        private void OpenDevices()
        {
            if (IsAuto) { Log("warn", "Dừng AUTO trước khi sửa cấu hình thiết bị"); return; }
            if (!(_main.EnsureRole?.Invoke("engineer", "Cài đặt camera / PLC cần quyền Kỹ sư.") ?? false)) return;
            if (Views.DeviceSettingsWindow.Edit(Application.Current.MainWindow, Tiles.Select(t => t.CameraId).ToList()))
                ReloadCameras();
        }

        [RelayCommand]
        private void ToggleAuto() => IsAuto = !IsAuto;

        /// <summary>Chạy tất cả camera có flow (F5) — một "chu kỳ".</summary>
        [RelayCommand]
        private async Task RunAll()
        {
            if (IsAuto) { Log("warn", "Đang AUTO — dừng AUTO trước khi chạy tay"); return; }
            if (IsRunningAll) return;
            IsRunningAll = true;
            CycleText = "..."; CycleVerdict = FlowVerdict.None;
            try
            {
                var tiles = Tiles.Where(t => t.HasFlow && t.Channel.Enabled).ToList();
                if (tiles.Count == 0) { Log("warn", "Chưa camera nào có flow đang chạy — kích hoạt flow trong Setup"); CycleText = "SẴN SÀNG"; return; }
                foreach (var t in tiles) t.IsBusy = true;
                var results = await Task.Run(() => tiles.Select(t => t.Channel.Run()).ToList());
                FinishCycle(results);
            }
            finally { IsRunningAll = false; }
        }

        [RelayCommand]
        private void ResetCycle() { CycleVerdict = FlowVerdict.None; CycleText = "SẴN SÀNG"; CycleInfo = ""; }

        [RelayCommand]
        private void ResetCounters()
        {
            if (!(_main.EnsureRole?.Invoke("engineer", "Reset bộ đếm cần quyền Kỹ sư.") ?? false)) return;
            if (MessageBox.Show("Đặt lại bộ đếm của tất cả camera về 0?", "Reset bộ đếm", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            foreach (var t in Tiles) { t.Channel.Counters = new Counters(); t.Refresh(); }
            CounterStore.Save(_counterFile, Tiles.Select(t => t.Channel));
            RaiseCounters();
            Log("info", $"Reset bộ đếm bởi {AppServices.Session.User?.DisplayName}");
        }

        [RelayCommand]
        private void ApplyPending()
        {
            foreach (var t in Tiles.Where(x => x.Channel.PendingVersion != null))
            {
                var v = t.Channel.PendingVersion.Version;
                if (t.Channel.ApplyPending()) Log("info", $"{t.CameraId}: áp dụng v{v} (đổi ca)");
                t.Refresh();
            }
        }

        public bool HasPending => Tiles.Any(t => t.Channel.PendingVersion != null);

        /// <summary>Trigger giả lập khi AUTO mà chưa có PLC: mỗi camera chạy lần lượt theo chu kỳ.</summary>
        private void AutoTick()
        {
            foreach (var t in Tiles.Where(x => x.HasFlow && x.Channel.Enabled && !x.Channel.IsBusy && !x.IsLive))
            {
                if (_lastAuto.TryGetValue(t.CameraId, out var at) && (DateTime.Now - at).TotalMilliseconds < AutoIntervalMs) continue;
                _lastAuto[t.CameraId] = DateTime.Now;
                t.IsBusy = true;
                var ch = t.Channel;
                Task.Run(() => ch.Run(null, "auto"));
            }
        }

        /// <summary>Trigger từ PLC (gọi trên luồng PLC): chạy đồng bộ và trả kết quả để ghi về PLC.</summary>
        public ChannelResult TriggerFromPlc(string cameraId)
        {
            var t = Tiles.FirstOrDefault(x => string.Equals(x.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            if (t == null) return null;
            Application.Current.Dispatcher.BeginInvoke(new Action(() => t.IsBusy = true));
            return t.Channel.Run(null, "plc");
        }

        public IEnumerable<CameraChannel> Channels => Tiles.Select(t => t.Channel);

        public IReadOnlyList<string> AllCameras() => Tiles.Where(t => t.HasFlow && t.Channel.Enabled).Select(t => t.CameraId).ToList();

        private void FinishCycle(IList<ChannelResult> results)
        {
            var ng = results.Where(r => r.Verdict != FlowVerdict.Ok).ToList();
            CycleVerdict = results.Any(r => r.Verdict == FlowVerdict.Error) ? FlowVerdict.Error : ng.Count > 0 ? FlowVerdict.Ng : FlowVerdict.Ok;
            CycleText = CycleVerdict == FlowVerdict.Ok ? "OK" : CycleVerdict == FlowVerdict.Ng ? "NG" : "LỖI";
            CycleInfo = $"{results.Max(r => r.TotalMs):0} ms" + (ng.Count > 0 ? " · NG tại: " + string.Join(", ", ng.Select(r => r.CameraId)) : "");
            Log(CycleVerdict == FlowVerdict.Ok ? "info" : "warn", $"Chu kỳ: {CycleText} · {CycleInfo}");
        }

        private void OnCompleted(CameraTileViewModel tile, ChannelResult r)
        {
            tile.Apply(r);
            RaiseCounters();
            CounterStore.Save(_counterFile, Tiles.Select(t => t.Channel));
            if (r.Error != null) Log("err", $"{r.CameraId}: {r.Error}");
            else if (r.Source != "manual" || r.Verdict != FlowVerdict.Ok)
                Log(r.Verdict == FlowVerdict.Ok ? "info" : "warn", $"{r.CameraId}: {tile.VerdictText} · {r.TotalMs:0} ms · {tile.InfoLine2}");
            if (PublishResults && r.Run != null) Publish(r);
            // AUTO/PLC: mỗi trigger là một chu kỳ của camera đó → khối kết quả lớn theo lần gần nhất
            if (r.Source == "auto" || r.Source == "plc")
            {
                CycleVerdict = r.Verdict;
                CycleText = r.Verdict == FlowVerdict.Ok ? "OK" : r.Verdict == FlowVerdict.Ng ? "NG" : "LỖI";
                CycleInfo = $"{r.CameraId} · {r.TotalMs:0} ms · {r.Time:HH:mm:ss}";
            }
        }

        /// <summary>Gửi nền lên backend (hàng đợi Duyệt / Lịch sử). Không chặn chu kỳ; lỗi mạng chỉ tăng bộ đếm lỗi.</summary>
        private void Publish(ChannelResult r)
        {
            try
            {
                var station = AppServices.Station;
                var tile = Tiles.First(t => t.CameraId == r.CameraId);
                var info = new Publishing.StationInfo
                {
                    LineId = station.LineId, StationId = station.StationId, ProductCode = tile.Editor.Recipe,
                    RecipeVersion = station.RecipeVersion, FlowVersion = r.FlowVersion > 0 ? "v" + r.FlowVersion : "",
                };
                var ev = Publishing.InspectionEventFactory.FromRun(r.Run, tile.Editor.Registry, info, r.CameraId, AppServices.Ids, r.Time);
                var png = Controls.ImageExport.ToPng(r.Frame, tile.ImageSource);
                AppServices.Publisher.Enqueue(ev, png);
            }
            catch (Exception ex) { Log("err", "Gửi kết quả lên máy chủ: " + ex.Message); }
            OnPropertyChanged(nameof(ServerStatus));
        }

        private void RaiseCounters()
        {
            foreach (var n in new[] { nameof(Total), nameof(Ok), nameof(Ng), nameof(Err), nameof(YieldText), nameof(CameraStatus), nameof(ServerStatus), nameof(PlcStatus), nameof(HasPending) })
                OnPropertyChanged(n);
        }

        public void Log(string level, string text)
        {
            void Add()
            {
                LogLines.Insert(0, new RunLogLine { Time = DateTime.Now.ToString("HH:mm:ss"), Level = level, Text = text });
                while (LogLines.Count > 300) LogLines.RemoveAt(LogLines.Count - 1);
            }
            if (Application.Current.Dispatcher.CheckAccess()) Add(); else Application.Current.Dispatcher.BeginInvoke(new Action(Add));
        }
    }

    public sealed class RunLogLine
    {
        public string Time { get; set; }
        public string Level { get; set; }
        public string Text { get; set; }
    }

    /// <summary>Một ô camera trên màn Run.</summary>
    public sealed partial class CameraTileViewModel : ObservableObject
    {
        private readonly RunViewModel _run;
        private Action<FrameInput> _liveHandler;
        private DateTime _lastLive;

        public CameraTileViewModel(RunViewModel run, CameraChannel ch, FlowEditorViewModel editor)
        {
            _run = run; Channel = ch; Editor = editor;
        }

        public CameraChannel Channel { get; }
        public FlowEditorViewModel Editor { get; }
        public string CameraId => Channel.CameraId;
        public string Title => $"{Channel.CameraId} · {Channel.Name}";
        public bool HasFlow => Channel.Flow != null;
        public string VersionText => Channel.Version == null ? "chưa có flow" : $"v{Channel.Version.Version}" +
                                     (Channel.PendingVersion != null ? $" · v{Channel.PendingVersion.Version} chờ đổi ca" : "");
        public string CountersText => $"Tổng {Channel.Counters.Total} · OK {Channel.Counters.Ok} · NG {Channel.Counters.Ng}" +
                                      (Channel.Counters.Error > 0 ? $" · lỗi {Channel.Counters.Error}" : "") + $" · {Channel.Counters.Yield:0.0}%";
        public ObservableCollection<FlowVerdict> Recent { get; } = new ObservableCollection<FlowVerdict>();

        [ObservableProperty] private FrameInput _frame;
        [ObservableProperty] private BitmapSource _imageSource;
        [ObservableProperty] private IReadOnlyList<OverlayGraphic> _graphics = Array.Empty<OverlayGraphic>();
        [ObservableProperty] private FlowVerdict _verdict = FlowVerdict.None;
        [ObservableProperty] private string _verdictText = "---";
        [ObservableProperty] private string _infoLine1 = "";
        [ObservableProperty] private string _infoLine2 = "";
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private bool _isLive;

        partial void OnIsBusyChanged(bool value) { if (value) VerdictText = "..."; }

        public void Refresh()
        {
            OnPropertyChanged(nameof(HasFlow)); OnPropertyChanged(nameof(VersionText)); OnPropertyChanged(nameof(CountersText));
            if (!HasFlow && !IsBusy) { VerdictText = "---"; InfoLine1 = "Chưa có flow đang chạy · kích hoạt trong Setup"; }
        }

        public void Apply(ChannelResult r)
        {
            IsBusy = false;
            Verdict = r.Verdict;
            VerdictText = r.Verdict == FlowVerdict.Ok ? "OK" : r.Verdict == FlowVerdict.Ng ? "NG" : "LỖI";
            if (r.Frame != null) { Frame = r.Frame; ImageSource = ToBitmap(r.Frame); }
            Graphics = r.Run == null ? Array.Empty<OverlayGraphic>() : PickGraphics(r.Run);
            InfoLine1 = $"{r.Time:HH:mm:ss} · {r.TotalMs:0} ms" + (r.GrabMs > 0 ? $" (chụp {r.GrabMs:0})" : "") + (r.Frame != null ? $" · ảnh #{r.Frame.Index}" : "");
            InfoLine2 = r.Error ?? Highlights(r.Run);
            Recent.Insert(0, r.Verdict);
            while (Recent.Count > 16) Recent.RemoveAt(Recent.Count - 1);
            Refresh();
        }

        /// <summary>Đồ họa hiển thị: node NG/lỗi trước, rồi node đạt; tối đa 4 nhãn chữ để ô không rối.</summary>
        private static IReadOnlyList<OverlayGraphic> PickGraphics(FlowRun run)
        {
            var nodes = run.Results.Values.Where(x => x.Graphics.Count > 0)
                .OrderBy(x => x.Status == NodeStatus.Ng || x.Status == NodeStatus.Error ? 0 : 1).ToList();
            var shapes = nodes.SelectMany(n => n.Graphics.Where(g => g.Kind != GraphicKind.Label));
            var labels = nodes.SelectMany(n => n.Graphics.Where(g => g.Kind == GraphicKind.Label)).Take(4);
            return shapes.Concat(labels).ToList();
        }

        /// <summary>Tóm tắt: các node NG/lỗi; nếu đạt hết thì giá trị đo chính.</summary>
        private static string Highlights(FlowRun run)
        {
            if (run == null) return "";
            var d = run.Document;
            var bad = run.Order.Select(id => (n: d.Find(id), r: run.Results[id]))
                .Where(x => x.n.Type != "result" && x.n.Type != "condition" && (x.r.Status == NodeStatus.Ng || x.r.Status == NodeStatus.Error))
                .Select(x => $"{x.n.Name}: {x.r.Summary}").Take(2).ToList();
            if (bad.Count > 0) return string.Join(" · ", bad);
            return string.Join(" · ", run.Order.Select(id => (n: d.Find(id), r: run.Results[id]))
                .Where(x => x.n.Type == "caliper" || x.n.Type == "findcircle" || x.n.Type == "distpp" || x.n.Type == "distpl" || x.n.Type == "angle" || x.n.Type == "idtool")
                .Select(x => x.r.Summary).Take(2));
        }

        private static BitmapSource ToBitmap(FrameInput f)
        {
            var bmp = FrameImaging.ToBitmap?.Invoke(f.Image);
            if (bmp == null) return null;
            using (bmp)
            {
                var h = bmp.GetHbitmap();
                try
                {
                    var src = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally { DeleteObject(h); }
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr h);

        // ---------- menu chuột phải (giống ô điểm của SmartInspection) ----------

        [RelayCommand]
        private async Task RunOnce()
        {
            if (_run.IsAuto) { _run.Log("warn", "Đang AUTO — dừng AUTO trước khi chạy tay"); return; }
            if (IsLive) ToggleLive();
            IsBusy = true;
            await Task.Run(() => Channel.Run());
        }

        [RelayCommand]
        private async Task RunFromFile()
        {
            if (_run.IsAuto) return;
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Ảnh (*.bmp;*.png;*.jpg;*.tif;*.idb)|*.bmp;*.png;*.jpg;*.jpeg;*.tif;*.tiff;*.idb|Tất cả|*.*" };
            if (dlg.ShowDialog() != true) return;
            if (AppServices.LoadImageFile == null) { _run.Log("err", "Đọc ảnh file cần VisionPro"); return; }
            FrameInput frame;
            try { frame = AppServices.LoadImageFile(dlg.FileName); }
            catch (Exception ex) { _run.Log("err", $"Không đọc được ảnh: {ex.Message}"); return; }
            IsBusy = true;
            await Task.Run(() => Channel.Run(frame, "file"));
        }

        [RelayCommand]
        private void ToggleLive()
        {
            var cam = Channel.Camera;
            if (cam == null) return;
            if (IsLive) { cam.StopLive(); IsLive = false; VerdictText = "---"; return; }
            if (_run.IsAuto) return;
            _liveHandler = f =>
            {
                // Giới hạn ~15 khung/giây, bỏ khung khi UI chưa vẽ kịp
                if ((DateTime.Now - _lastLive).TotalMilliseconds < 66) return;
                _lastLive = DateTime.Now;
                Application.Current.Dispatcher.BeginInvoke(new Action(() => { Frame = f; ImageSource = ToBitmap(f); Graphics = Array.Empty<OverlayGraphic>(); }));
            };
            if (cam.StartLive(_liveHandler)) { IsLive = true; VerdictText = "LIVE"; }
            else _run.Log("warn", $"{CameraId}: camera không hỗ trợ Live");
        }

        [RelayCommand]
        private void SaveImage()
        {
            if (Frame == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png", FileName = $"{CameraId}_{DateTime.Now:yyyyMMdd_HHmmss}.png" };
            if (dlg.ShowDialog() != true) return;
            File.WriteAllBytes(dlg.FileName, Controls.ImageExport.ToPng(Frame, ImageSource));
            _run.Log("info", "Đã lưu ảnh " + dlg.FileName);
        }

        [RelayCommand]
        private void Zoom() => _run.ToggleZoom(this);
    }
}
