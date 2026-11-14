using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes.Simulated;

namespace VisionApp.UI.ViewModels
{
    // Chạy flow trong editor: 1 lần, liên tục, từng bước, breakpoint, chạy đến đây.
    // Lưu ý: node giả lập chạy rất nhanh nên chạy trên UI thread. Khi dùng tool VisionPro thật,
    // chuyển engine.Step sang thread nền (Task.Run) và chỉ cập nhật VM trên Dispatcher.
    public sealed partial class FlowEditorViewModel
    {
        private const int AnimationDelayMs = 60;

        private void StartRun(string runTo = null)
        {
            _run = _engine.Start(Document, Frame, runTo);
            IsPaused = false;
            ApplyResults();
        }

        [RelayCommand]
        private async Task Run()
        {
            if (IsBusy) return;
            if (_run == null || _run.IsDone) StartRun();
            await RunToEndAsync();
        }

        private async Task<bool> RunToEndAsync()
        {
            var run = _run;
            IsBusy = true; _stopRequested = false;
            try
            {
                while (!run.IsDone)
                {
                    if (_stopRequested || _run != run) return false;
                    var id = run.NextNodeId;
                    var node = Node(id);
                    if (node != null && node.IsBreakpoint && run.BreakpointsHit.Add(id))
                    {
                        node.Apply(null, running: true);
                        Select(node);
                        IsPaused = true;
                        Message = $"Dừng tại breakpoint \"{node.Name}\" · F5 chạy tiếp, F10 chạy từng bước";
                        return false;
                    }
                    node?.Apply(null, running: true);
                    await Task.Delay(AnimationDelayMs);
                    if (_run != run) return false;
                    var r = _engine.Step(run);
                    node?.Apply(r);
                    UpdateWires();
                }
                FinishRun();
                AddHistory();
                return true;
            }
            finally { IsBusy = false; }
        }

        /// <summary>
        /// Chạy lại cả flow ngay, không hiệu ứng từng node và bỏ qua breakpoint: dùng khi chỉnh tham số / ROI trong panel
        /// để thấy kết quả tức thì. Lần chạy dở (nếu có) bị bỏ.
        /// </summary>
        public void RerunNow()
        {
            if (IsBusy) _stopRequested = true;
            IsLooping = false;
            _run = _engine.Start(Document, Frame);
            _run.HoldImage = true; // chỉnh tham số: chạy lại trên đúng ảnh đang xem
            IsPaused = false;
            while (!_run.IsDone)
            {
                var node = Node(_run.NextNodeId);
                var r = _engine.Step(_run);
                node?.Apply(r);
            }
            UpdateWires();
            FinishRun();
        }

        /// <summary>Nút Chạy trong cửa sổ chỉnh tool: chạy lại trên ảnh đang xem.</summary>
        [RelayCommand]
        private void Rerun() { if (!IsBusy) RerunNow(); }

        [RelayCommand]
        private void Step()
        {
            if (IsBusy) return;
            if (_run == null || _run.IsDone) StartRun();
            var node = Node(_run.NextNodeId);
            var r = _engine.Step(_run);
            node?.Apply(r);
            UpdateWires();
            if (_run.IsDone) { FinishRun(); AddHistory(); Message = $"Xong · kết quả {VerdictText}"; }
            else
            {
                IsPaused = true;
                var next = Node(_run.NextNodeId);
                next?.Apply(null, running: true);
                Message = $"Bước {_run.Index}/{_run.Order.Count}: {node?.Name} — tiếp theo: {next?.Name}";
            }
            if (node != null) Select(node);
            RefreshResults();
        }

        [RelayCommand]
        private void Stop()
        {
            _stopRequested = true;
            IsLooping = false;
            if (!IsBusy && _run != null && !_run.IsDone) { _run = null; IsPaused = false; ApplyResults(); }
        }

        [RelayCommand]
        private async Task RunLoop()
        {
            if (IsBusy || IsLooping) return;
            IsLooping = true;
            while (IsLooping)
            {
                StartRun();
                if (!await RunToEndAsync() || !IsLooping) break;
                await Task.Delay(500);
                if (!IsLooping) break;
                ImageIndex = ImageIndex % ImageCount + 1;
            }
            IsLooping = false;
        }

        [RelayCommand]
        private async Task RunToSelected()
        {
            if (IsBusy || SelectedNode == null) return;
            StartRun(SelectedNode.Id);
            await RunToEndAsync();
        }

        [RelayCommand]
        private async Task PrevImage() { if (IsBusy) return; ImageIndex = (ImageIndex + ImageCount - 2) % ImageCount + 1; await Run(); }

        [RelayCommand]
        private async Task NextImage() { if (IsBusy) return; ImageIndex = ImageIndex % ImageCount + 1; await Run(); }

        /// <summary>Chọn thư mục ảnh thật làm ảnh thử (cần VisionPro).</summary>
        [RelayCommand]
        private void ChooseImageFolder()
        {
            if (AppServices.OpenFolder == null)
            {
                System.Windows.MessageBox.Show("Cần cài VisionPro 9.0 để đọc ảnh thật. Đang dùng ảnh giả lập.", "Thư mục ảnh");
                return;
            }
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Chọn thư mục ảnh thử (.bmp, .tif, .idb, .cdb, .png, .jpg)" })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                try
                {
                    var src = AppServices.OpenFolder(dlg.SelectedPath);
                    if (src.Count == 0 || src.Get(1).Image == null) { Message = "Thư mục không có ảnh đọc được."; return; }
                    FrameSource = src;
                    Message = $"Ảnh thử: {dlg.SelectedPath} ({src.Count} ảnh)";
                }
                catch (System.Exception ex) { Message = "Không đọc được thư mục ảnh: " + ex.Message; }
            }
        }

        [RelayCommand]
        private void UseSimulatedImages() => FrameSource = new SimulatedFrameSource();

        /// <summary>Gửi kết quả lần chạy hiện tại + ảnh lên backend (thử đường dữ liệu tới Claude / màn Duyệt).</summary>
        [RelayCommand]
        private async Task SendToServer()
        {
            if (_run == null || !_run.IsDone) { Message = "Chạy flow (F5) trước khi gửi."; return; }
            try
            {
                var ev = Publishing.InspectionEventFactory.FromRun(_run, Registry, AppServices.Station, CameraId, AppServices.Ids);
                var png = Controls.ImageExport.ToPng(DisplayFrame, ImageSource);
                Message = $"Đang gửi {ev.InspectionId} tới {AppServices.ServerUrl}…";
                var r = await AppServices.Publisher.SendAsync(ev, png);
                Message = r.Ok ? $"Đã gửi · {r}" : $"{r} (backend: {AppServices.ServerUrl})";
            }
            catch (System.Exception ex) { Message = "Không gửi được: " + ex.Message; }
        }

        private void FinishRun()
        {
            IsPaused = false;
            Verdict = _run.Verdict;
            VerdictText = Verdict == FlowVerdict.Ok ? "OK" : Verdict == FlowVerdict.Ng ? "NG" : Verdict == FlowVerdict.Error ? "LỖI" : "—";
            TotalText = $"{_run.TotalMs:0.#} ms · ảnh {ImageIndex}";
            var err = _run.Results.FirstOrDefault(kv => kv.Value.Status == NodeStatus.Error);
            Message = err.Key == null
                ? $"{CameraId} ảnh {ImageIndex}: {VerdictText} · {_run.TotalMs:0.#} ms"
                : $"{CameraId} ảnh {ImageIndex}: node \"{Document.Find(err.Key)?.Name}\" lỗi — {err.Value.Summary}";
            RefreshResults();
            OnSelectionChanged();
        }

        /// <summary>Đẩy kết quả lần chạy hiện tại (hoặc trạng thái chưa chạy) lên node, dây và bảng kết quả.</summary>
        private void ApplyResults()
        {
            foreach (var n in Nodes)
            {
                NodeResult r = null;
                _run?.Results.TryGetValue(n.Id, out r);
                n.Apply(r);
            }
            if (_run == null) { Verdict = FlowVerdict.None; VerdictText = "—"; TotalText = "Chưa chạy"; }
            UpdateWires();
            RefreshResults();
        }

        private void UpdateWires()
        {
            foreach (var c in Connections)
            {
                NodeResult src = null;
                _run?.Results.TryGetValue(c.Link.FromNode, out src);
                var value = src?.Output(c.Link.FromPort);
                if (src == null || src.Status == NodeStatus.Pending || src.Status == NodeStatus.Idle) c.State = WireState.Idle;
                else if (src.Status == NodeStatus.Skipped || src.Status == NodeStatus.Disabled || src.Status == NodeStatus.Error
                         || (c.PortType == PortType.Flow && !(value is bool b && b))) c.State = WireState.Dead;
                else c.State = WireState.Active;
                c.ValueTip = $"{c.Output.Node.Name}.{c.Output.Spec.Label} → {c.Input.Node.Name}.{c.Input.Spec.Label}\n" +
                             $"{PortTypes.Label(c.PortType)} · {Format(value, c.PortType)}";
            }
        }

        private void RefreshResults()
        {
            Results.Clear();
            var order = _run?.Order ?? FlowGraph.Order(Document);
            foreach (var id in order)
            {
                var n = Document.Find(id);
                if (n == null) continue;
                NodeResult r = null;
                _run?.Results.TryGetValue(id, out r);
                var st = r?.Status ?? NodeStatus.Idle;
                var ran = st != NodeStatus.Idle && st != NodeStatus.Pending;
                Results.Add(new ResultRow
                {
                    NodeId = id, Name = n.Name, TypeLabel = Registry.Get(n.Type).Label, Status = st,
                    StatusText = StatusText(st), MsText = ran ? $"{r.Ms:0.#} ms" : "—", Summary = ran ? r.Summary : "",
                });
            }
            BuildResultTree();
            OnPropertyChanged(nameof(TotalMs)); OnPropertyChanged(nameof(ToolMs));
        }

        /// <summary>Thời gian của lần chạy hiện tại (thanh công cụ luồng): tổng / công cụ (node có tool VisionPro).</summary>
        public string TotalMs => _run == null ? "—" : $"{_run.TotalMs:0.##} ms";
        public string ToolMs => _run == null ? "—"
            : $"{_run.Results.Where(kv => Document.Find(kv.Key) is FlowNode n && Registry.TryGet(n.Type, out var t) && t.HasVisionProEditor).Sum(kv => kv.Value.Ms):0.##} ms";

        public static string StatusText(NodeStatus s)
        {
            switch (s)
            {
                case NodeStatus.Ok: return "✔ Đạt";
                case NodeStatus.Ng: return "✘ Không đạt";
                case NodeStatus.Error: return "Lỗi";
                case NodeStatus.Skipped: return "Bỏ qua";
                case NodeStatus.Disabled: return "Tắt";
                case NodeStatus.Pending: return "Chờ";
                case NodeStatus.Running: return "Đang chạy";
                default: return "Chưa chạy";
            }
        }
    }
}
