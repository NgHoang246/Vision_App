using System;
using System.Collections.Generic;
using System.Threading;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Versioning
{
    /// <summary>Nguồn ảnh có nhãn (golden set): Label trả "OK", "NG" hoặc null nếu ảnh chưa có nhãn.</summary>
    public interface ILabeledFrameSource : IFrameSource
    {
        string Label(int index);
    }

    public sealed class CompareMetrics
    {
        public int Tp, Fn, Fp, Tn, Ng, Errors;
        public double TotalMs;
        public int Count;
        /// <summary>Tỉ lệ bắt được lỗi trên ảnh có nhãn NG.</summary>
        public double? Recall => Tp + Fn > 0 ? (double)Tp / (Tp + Fn) : (double?)null;
        /// <summary>Tỉ lệ báo nhầm trên ảnh có nhãn OK.</summary>
        public double? FalseAlarm => Fp + Tn > 0 ? (double)Fp / (Fp + Tn) : (double?)null;
        public double AvgMs => Count > 0 ? TotalMs / Count : 0;
    }

    public sealed class CompareChange
    {
        public int Index { get; set; }
        public FlowVerdict Base { get; set; }
        public FlowVerdict Draft { get; set; }
        public string Label { get; set; }
        /// <summary>Kết quả mới có đúng với nhãn không (null nếu ảnh chưa có nhãn).</summary>
        public bool? DraftCorrect { get; set; }
    }

    public sealed class CompareResult
    {
        public int Count { get; set; }
        public int Labeled { get; set; }
        public CompareMetrics Base { get; } = new CompareMetrics();
        public CompareMetrics Draft { get; } = new CompareMetrics();
        public List<CompareChange> Changes { get; } = new List<CompareChange>();
        public DateTimeOffset At { get; set; } = DateTimeOffset.Now;
        public bool Cancelled { get; set; }
    }

    /// <summary>Chạy bản đang chạy và bản nháp trên cùng bộ ảnh (Plan.md mục 10.11 F4, demo HTML "So sánh").</summary>
    public static class FlowComparer
    {
        /// <summary>Kết quả không phải OK (NG, LỖI, không có node Kết quả) đều tính là bị loại.</summary>
        public static bool Rejects(FlowVerdict v) => v != FlowVerdict.Ok;

        public static CompareResult Compare(FlowEngine engine, FlowDocument baseDoc, FlowDocument draftDoc, IFrameSource source,
            int maxImages, Action<int, int> progress = null, CancellationToken ct = default)
        {
            var labeled = source as ILabeledFrameSource;
            var n = Math.Min(maxImages, source.Count);
            var res = new CompareResult { Count = 0 };
            for (var i = 1; i <= n; i++)
            {
                if (ct.IsCancellationRequested) { res.Cancelled = true; break; }
                var label = labeled?.Label(i);
                // Mỗi bản đọc ảnh riêng: tool có thể sửa ảnh vào (vd Fixture VisionPro thêm hệ tọa độ vào ảnh),
                // dùng chung một ảnh thì bản chạy sau bị ảnh hưởng bởi bản chạy trước
                var rb = engine.RunToEnd(baseDoc, source.Get(i));
                var rd = engine.RunToEnd(draftDoc, source.Get(i));
                Add(res.Base, rb, label);
                Add(res.Draft, rd, label);
                res.Count++;
                if (label != null) res.Labeled++;
                if (rb.Verdict != rd.Verdict)
                    res.Changes.Add(new CompareChange
                    {
                        Index = i, Base = rb.Verdict, Draft = rd.Verdict, Label = label,
                        DraftCorrect = label == null ? (bool?)null : Rejects(rd.Verdict) == (label == "NG"),
                    });
                progress?.Invoke(i, n);
            }
            return res;
        }

        private static void Add(CompareMetrics m, FlowRun run, string label)
        {
            m.Count++;
            m.TotalMs += run.TotalMs;
            var rej = Rejects(run.Verdict);
            if (rej) m.Ng++;
            if (run.Verdict == FlowVerdict.Error) m.Errors++;
            if (label == "NG") { if (rej) m.Tp++; else m.Fn++; }
            else if (label == "OK") { if (rej) m.Fp++; else m.Tn++; }
        }
    }
}
