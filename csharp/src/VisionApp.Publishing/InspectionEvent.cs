using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Publishing
{
    /// <summary>Khớp schema InspectionEvent của backend (backend/visionapp/schemas.py).</summary>
    public sealed class InspectionEventDto
    {
        [JsonProperty("inspection_id")] public string InspectionId { get; set; }
        [JsonProperty("line_id")] public string LineId { get; set; }
        [JsonProperty("station_id")] public string StationId { get; set; }
        [JsonProperty("camera_id")] public string CameraId { get; set; }
        [JsonProperty("product_code")] public string ProductCode { get; set; }
        [JsonProperty("recipe_version")] public string RecipeVersion { get; set; } = "";
        [JsonProperty("lot_no")] public string LotNo { get; set; }
        [JsonProperty("serial_no")] public string SerialNo { get; set; }
        [JsonProperty("captured_at")] public DateTimeOffset CapturedAt { get; set; }
        [JsonProperty("fast")] public FastLayerDto Fast { get; set; }
    }

    public sealed class FastLayerDto
    {
        [JsonProperty("engine")] public string Engine { get; set; } = "visionpro";
        [JsonProperty("flow_version")] public string FlowVersion { get; set; } = "";
        [JsonProperty("result")] public string Result { get; set; }
        [JsonProperty("defect_type")] public string DefectType { get; set; }
        [JsonProperty("score")] public double? Score { get; set; }
        [JsonProperty("threshold")] public double? Threshold { get; set; }
        [JsonProperty("margin")] public double? Margin { get; set; }
        [JsonProperty("cycle_ms")] public double CycleMs { get; set; }
        [JsonProperty("details")] public Dictionary<string, object> Details { get; set; } = new Dictionary<string, object>();
    }

    public sealed class StationInfo
    {
        public string LineId { get; set; } = "LINE1";
        public string StationId { get; set; } = "ST2";
        public string ProductCode { get; set; } = "ABC-01";
        public string RecipeVersion { get; set; } = "";
        public string FlowVersion { get; set; } = "";
        public string LotNo { get; set; }
    }

    /// <summary>Sinh inspection_id. Cách đặt ID do người dùng quyết định sau (Plan.md 10.1) — đổi ở một chỗ này.</summary>
    public interface IIdGenerator { string Next(StationInfo station, string cameraId, DateTimeOffset at); }

    public sealed class DefaultIdGenerator : IIdGenerator
    {
        private int _seq;
        public string Next(StationInfo station, string cameraId, DateTimeOffset at) =>
            $"{station.LineId}-{station.StationId}-{cameraId}-{at.UtcDateTime:yyyyMMdd-HHmmss.fff}-{System.Threading.Interlocked.Increment(ref _seq)}";
    }

    /// <summary>Chuyển kết quả một lần chạy flow thành InspectionEvent gửi backend.</summary>
    public static class InspectionEventFactory
    {
        public static InspectionEventDto FromRun(FlowRun run, NodeRegistry registry, StationInfo station, string cameraId,
            IIdGenerator ids, DateTimeOffset? capturedAt = null)
        {
            var at = capturedAt ?? DateTimeOffset.UtcNow;
            var d = run.Document;
            var fast = new FastLayerDto
            {
                FlowVersion = station.FlowVersion,
                Result = run.Verdict == FlowVerdict.Ok ? "OK" : run.Verdict == FlowVerdict.Ng ? "NG" : "ERROR",
                CycleMs = run.TotalMs,
            };
            // Loại lỗi: từ node Kết quả NG đã chạy
            var ngNode = d.Nodes.FirstOrDefault(n => n.Type == "result" && ResultNode.IsNg(n)
                && run.Results.TryGetValue(n.Id, out var r) && r.Status == NodeStatus.Ng);
            if (ngNode != null && ngNode.Params.TryGetValue("defect", out var defect) && defect != "—") fast.DefectType = defect;

            // Giá trị đầu vào của các điều kiện → details + margin (độ sát ngưỡng) để backend định tuyến
            var margins = new List<double>();
            foreach (var cond in d.Nodes.Where(n => n.Type == "condition" && run.Results.ContainsKey(n.Id)))
            {
                foreach (var rule in cond.Rules)
                {
                    var link = d.LinkInto(cond.Id, rule.Source);
                    if (link == null || !run.Results.TryGetValue(link.FromNode, out var src)) continue;
                    var v = src.Output(link.FromPort);
                    var srcNode = d.Find(link.FromNode);
                    var port = registry.Get(srcNode.Type).Output(link.FromPort)?.Label ?? link.FromPort;
                    if (v != null && !(v is System.Collections.ICollection)) fast.Details[$"{srcNode.Name}.{port}"] = v;
                    var m = Margin(v, rule);
                    if (m.HasValue) margins.Add(m.Value);
                }
            }
            if (margins.Count > 0) fast.Margin = Math.Round(margins.Min(), 4);
            var errors = run.Results.Where(kv => kv.Value.Status == NodeStatus.Error).Select(kv => $"{d.Find(kv.Key)?.Name}: {kv.Value.Summary}").ToList();
            if (errors.Count > 0) fast.Details["errors"] = string.Join("; ", errors);

            return new InspectionEventDto
            {
                InspectionId = ids.Next(station, cameraId, at),
                LineId = station.LineId, StationId = station.StationId, CameraId = cameraId,
                ProductCode = station.ProductCode, RecipeVersion = station.RecipeVersion, LotNo = station.LotNo,
                CapturedAt = at, Fast = fast,
            };
        }

        /// <summary>
        /// Khoảng cách chuẩn hóa từ giá trị đo tới ngưỡng gần nhất: 0 = đúng ngưỡng, 1 = xa.
        /// Chỉ tính cho điều kiện số dạng khoảng / so sánh; điều kiện bằng (=, ≠) và Bool không có "độ sát".
        /// </summary>
        public static double? Margin(object value, ConditionRule rule)
        {
            if (!(value is double) && !(value is int)) return null;
            var v = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (!double.TryParse(rule.A, NumberStyles.Float, CultureInfo.InvariantCulture, out var a)) return null;
            switch (rule.Op)
            {
                case CompareOp.InRange:
                    if (!double.TryParse(rule.B, NumberStyles.Float, CultureInfo.InvariantCulture, out var b) || b <= a) return null;
                    var half = (b - a) / 2;
                    return Clamp01(Math.Min(Math.Abs(v - a), Math.Abs(b - v)) / half);
                case CompareOp.Greater:
                case CompareOp.Less:
                    return Clamp01(Math.Abs(v - a) / Math.Max(Math.Abs(a), 1e-9));
                default:
                    return null;
            }
        }

        private static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}
