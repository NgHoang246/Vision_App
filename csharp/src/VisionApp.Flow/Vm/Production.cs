using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Runtime;
using VisionApp.Flow.Serialization;
using VisionApp.Flow.Versioning;

namespace VisionApp.Flow.Vm
{
    /// <summary>Một luồng đã kích hoạt chạy trong kênh sản xuất (bản vN, Nguồn ảnh đổi thành "ảnh của lần chạy").</summary>
    public sealed class ProductionFlow
    {
        public string FlowId { get; set; }
        public string Name { get; set; }
        public FlowVersionInfo Version { get; set; }
        public FlowDocument Document { get; set; }
    }

    /// <summary>
    /// Kênh sản xuất của một camera (màn VisionMaster): trigger CAMn → chụp một ảnh → chạy mọi luồng đang bật có Nguồn ảnh = CAMn
    /// trên cùng ảnh đó → kết luận gộp (một luồng LỖI → LỖI; một luồng NG → NG; còn lại OK). Chạy tuần tự (khóa) theo camera.
    /// </summary>
    public sealed class ProductionChannel
    {
        private readonly object _lock = new object();

        public ProductionChannel(string cameraId) { CameraId = cameraId; }

        public string CameraId { get; }
        public List<ProductionFlow> Flows { get; } = new List<ProductionFlow>();
        public Counters Counters { get; set; } = new Counters();
        public bool IsBusy { get; private set; }
        public ChannelResult Last { get; private set; }

        /// <summary>Gộp kết luận các luồng.</summary>
        public static FlowVerdict Merge(IEnumerable<FlowVerdict> verdicts)
        {
            var list = verdicts.ToList();
            if (list.Count == 0 || list.Any(v => v == FlowVerdict.Error || v == FlowVerdict.None)) return FlowVerdict.Error;
            return list.Any(v => v == FlowVerdict.Ng) ? FlowVerdict.Ng : FlowVerdict.Ok;
        }

        /// <summary>Chụp (nếu không đưa ảnh) rồi chạy mọi luồng. Không ném lỗi: lỗi trả trong ChannelResult với kết luận LỖI.</summary>
        public ChannelResult Run(FlowEngine engine, Func<string, FrameInput> grab, FrameInput frame = null, string source = "plc")
        {
            lock (_lock)
            {
                IsBusy = true;
                var sw = Stopwatch.StartNew();
                var res = new ChannelResult { CameraId = CameraId, Source = source };
                try
                {
                    if (Flows.Count == 0) throw new InvalidOperationException($"{CameraId}: không có luồng nào đã kích hoạt dùng camera này");
                    if (frame == null)
                    {
                        frame = grab?.Invoke(CameraId) ?? throw new InvalidOperationException($"{CameraId}: không chụp được ảnh");
                        res.GrabMs = sw.Elapsed.TotalMilliseconds;
                    }
                    res.Frame = frame;
                    foreach (var f in Flows)
                    {
                        FlowRun run = null; var v = FlowVerdict.Error;
                        try
                        {
                            run = engine.RunToEnd(f.Document, frame);
                            v = run.Verdict == FlowVerdict.None ? FlowVerdict.Error : run.Verdict;
                        }
                        catch (Exception ex) { res.Error = $"{f.Name}: {ex.Message}"; }
                        res.Runs.Add(new FlowRunResult { FlowId = f.FlowId, FlowName = f.Name, Version = f.Version?.Version ?? 0, Run = run, Verdict = v });
                    }
                    res.Verdict = Merge(res.Runs.Select(r => r.Verdict));
                    var decisive = res.Runs.FirstOrDefault(r => r.Verdict == res.Verdict && r.Run != null) ?? res.Runs.FirstOrDefault(r => r.Run != null);
                    res.Run = decisive?.Run;
                    res.FlowVersion = decisive?.Version ?? 0;
                }
                catch (Exception ex)
                {
                    res.Error = ex.Message;
                    res.Verdict = FlowVerdict.Error;
                }
                res.TotalMs = Math.Round(sw.Elapsed.TotalMilliseconds, 1);
                Counters.Add(res.Verdict);
                Last = res;
                IsBusy = false;
                return res;
            }
        }
    }

    /// <summary>Dựng các kênh sản xuất từ bản đang chạy của mọi luồng trong recipe.</summary>
    public static class ProductionPlan
    {
        /// <summary>Camera của luồng: module Nguồn ảnh (node camera đang bật) chọn CAMn; null nếu luồng đọc ảnh file / không chọn camera.</summary>
        public static string CameraOf(FlowDocument d)
        {
            var cams = d.Nodes.Where(n => n.Type == "camera" && !n.Disabled).ToList();
            var cam = cams.Select(SimCameraNode.CameraOf).FirstOrDefault(c => c != null);
            // Flow CAM1…4 cũ: node camera chưa chọn camera → camera cùng tên luồng
            if (cam == null && cams.Count > 0) cam = LegacyCamera(d.CameraId);
            return cam?.ToUpperInvariant();
        }

        /// <summary>Mã luồng dạng CAM1…CAM4 (flow cũ, mỗi camera một flow) → mã camera đó; còn lại null.</summary>
        public static string LegacyCamera(string flowId) =>
            flowId != null && flowId.Length == 4 && flowId.StartsWith("CAM", StringComparison.OrdinalIgnoreCase) && char.IsDigit(flowId[3]) ? flowId.ToUpperInvariant() : null;

        /// <summary>Luồng đang bật (cờ "Tắt luồng" trên màn VisionMaster).</summary>
        public static bool IsEnabled(FlowDocument d) => !(d.Ui != null && d.Ui.TryGetValue("enabled", out var e) && e == "0");

        /// <summary>Bản để chạy sản xuất: Nguồn ảnh lấy ảnh của lần chạy (kênh chụp sẵn một ảnh dùng chung cho mọi luồng của camera).</summary>
        public static FlowDocument ForChannel(FlowDocument doc)
        {
            var d = FlowSerializer.Clone(doc);
            d.ToolDir = doc.ToolDir;
            foreach (var n in d.Nodes.Where(n => n.Type == "camera")) n.Params["cam"] = SimCameraNode.RunFrame;
            return d;
        }

        /// <summary>Kênh theo camera từ bản đang chạy (vN) của các luồng trong recipe. <paramref name="notes"/>: luồng bị bỏ qua và lý do.</summary>
        public static List<ProductionChannel> Build(FlowVersionStore store, string recipe, List<string> notes = null)
        {
            var byCam = new SortedDictionary<string, ProductionChannel>(StringComparer.OrdinalIgnoreCase);
            foreach (var id in RecipeStore.Flows(store.Root, recipe))
            {
                var a = store.Active(recipe, id);
                if (a == null) { notes?.Add($"{id}: chưa kích hoạt"); continue; }
                var doc = store.LoadVersion(recipe, id, a.Version);
                var name = string.IsNullOrWhiteSpace(doc.Name) ? id : doc.Name;
                if (!IsEnabled(doc)) { notes?.Add($"{name}: đang tắt"); continue; }
                var cam = CameraOf(doc);
                if (cam == null) { notes?.Add($"{name}: Nguồn ảnh không chọn camera"); continue; }
                if (!byCam.TryGetValue(cam, out var ch)) byCam[cam] = ch = new ProductionChannel(cam);
                ch.Flows.Add(new ProductionFlow { FlowId = id, Name = name, Version = a, Document = ForChannel(doc) });
            }
            return byCam.Values.ToList();
        }
    }
}
