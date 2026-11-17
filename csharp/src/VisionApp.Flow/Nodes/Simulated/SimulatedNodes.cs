using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes.Simulated
{
    // Node giả lập cho 5 tool VisionPro đầu tiên. Khi có VisionPro, thay bằng node thật cùng Key
    // (xem VisionApp.Flow.VisionPro). Thời gian xử lý ở đây là giả lập.

    internal static class Sim
    {
        public static double Ms(Random r, double baseMs) => Math.Round(baseMs * (0.85 + r.NextDouble() * 0.3), 1);
        /// <summary>
        /// Chi tiết giả lập mà node đo: ảnh ở cổng vào (ảnh camera đã chụp, đúng ảnh đang hiển thị), không có thì ảnh của lần chạy.
        /// Đo trên ảnh thử khi camera đã chụp ảnh khác → đồ họa lệch khỏi chi tiết trên khung ảnh.
        /// </summary>
        public static SimulatedPart Part(NodeContext ctx) =>
            (ctx.In("img") as FrameInput)?.Image as SimulatedPart ?? ctx.Frame.Image as SimulatedPart;
    }

    public sealed class SimCameraNode : NodeType
    {
        public override string Key => "camera";
        public override string Category => "Nguồn ảnh";
        public override string Label => "Camera";
        public override string Icon => "◉";
        public override string ToolName => "CogAcqFifo";
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh", PortType.Image),
            new PortSpec("bright", "Độ sáng TB", PortType.Number),
        };
        public const string RunFrame = "Ảnh của lần chạy";

        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("cam", "Camera", ParamKind.Choice, RunFrame, null, RunFrame, "CAM1", "CAM2", "CAM3", "CAM4"),
            new ParamSpec("exposure", "Exposure", ParamKind.Number, "800", "µs"),
            new ParamSpec("gain", "Gain", ParamKind.Number, "2", "dB"),
            new ParamSpec("trigger", "Trigger", ParamKind.Choice, "PLC (Ethernet)", null, "PLC (Ethernet)", "Phần mềm"),
        };
        public override string Describe(FlowNode n) => $"Exposure {ParamDisplay(n, "exposure")} µs · {ParamDisplay(n, "trigger")}";

        /// <summary>Camera node chọn ("CAM1"…); null = dùng ảnh của lần chạy (flow cũ / kênh sản xuất đã chụp sẵn).</summary>
        public static string CameraOf(FlowNode n) =>
            n.Params.TryGetValue("cam", out var c) && c != null && c.StartsWith("CAM", StringComparison.OrdinalIgnoreCase) ? c : null;

        /// <summary>
        /// Ảnh cho node: chụp từ camera đã chọn qua <see cref="FrameImaging.Grab"/> (khi app có gán), ngược lại là ảnh của lần chạy.
        /// Ném lỗi nếu chụp không được.
        /// </summary>
        public static FrameInput Source(NodeContext ctx)
        {
            var cam = CameraOf(ctx.Node);
            if (cam == null || FrameImaging.Grab == null) return ctx.Frame;
            // Chạy lại ngầm khi chỉnh tham số (HoldImage): dùng lại ảnh vừa chụp, không chụp ảnh mới — nếu không, khung ảnh
            // đổi sang ảnh mới trong khi kết quả các module khác vẫn của ảnh cũ (đồ họa lệch).
            var key = $"{ctx.Document.CameraId}|{ctx.Node.Id}|{cam}";
            if (ctx.HoldImage && LastGrab.TryGetValue(key, out var held)) return held;
            var f = FrameImaging.Grab(cam) ?? throw new InvalidOperationException($"{cam}: không chụp được ảnh");
            LastGrab[key] = f;
            return f;
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, FrameInput> LastGrab =
            new System.Collections.Concurrent.ConcurrentDictionary<string, FrameInput>();

        public override NodeResult Execute(NodeContext ctx)
        {
            var r = ctx.Random();
            FrameInput frame;
            try { frame = Source(ctx); }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, ex.Message); }
            var res = NodeResult.Of(NodeStatus.Ok, $"{frame.Width}×{frame.Height} · Mono8" + (CameraOf(ctx.Node) is string c ? " · " + c : ""), Sim.Ms(r, 11));
            res.Outputs["img"] = frame;
            res.Outputs["bright"] = Math.Round(124 + r.NextDouble() * 9, 1);
            return res;
        }
    }

    public sealed class SimPatMaxNode : NodeType
    {
        public override string Key => "patmax";
        public override string Category => "Định vị";
        public override string Label => "PatMax";
        public override string Icon => "◎";
        public override string ToolName => "CogPMAlignTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh vào", PortType.Image),
            new PortSpec("roi", "ROI", PortType.Region, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("pose", "Pose", PortType.Pose),
            new PortSpec("score", "Score", PortType.Number),
            new PortSpec("found", "Tìm thấy", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("minScore", "Score tối thiểu", ParamKind.Number, "0.7") { ToolOwned = true },
            new ParamSpec("angle", "Góc cho phép", ParamKind.Number, "15", "±°") { ToolOwned = true },
            new ParamSpec("count", "Số kết quả", ParamKind.Number, "1") { ToolOwned = true },
            new ParamSpec("pattern", "Pattern", ParamKind.Text, "Đã train · 312×188 px") { ToolOwned = true },
        };
        public override string Describe(FlowNode n) => $"Score ≥ {ParamDisplay(n, "minScore")} · ±{ParamDisplay(n, "angle")}°";

        public override NodeResult Execute(NodeContext ctx)
        {
            var r = ctx.Random();
            var p = Sim.Part(ctx);
            var score = p.Found ? Math.Round(0.9 + r.NextDouble() * 0.08, 2) : Math.Round(0.25 + r.NextDouble() * 0.2, 2);
            var found = p.Found && score >= ctx.Number("minScore");
            var res = new NodeResult { Ms = Sim.Ms(r, 8), Status = found ? NodeStatus.Ok : NodeStatus.Ng };
            res.Outputs["score"] = score;
            res.Outputs["found"] = found;
            if (found)
            {
                var pose = new Pose { X = p.CenterX, Y = p.CenterY, AngleDeg = p.AngleDeg };
                res.Outputs["pose"] = pose;
                res.Summary = $"Score {score:0.00} · {pose}";
                res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Points = p.Rect(-0.01, -0.02, 1.01, 1.02), Color = GraphicColor.Ok });
                res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Cross, Points = { new PointD(p.CenterX, p.CenterY) }, Color = GraphicColor.Ok });
                res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = $"Score {score:0.00}", Color = GraphicColor.Ok });
            }
            else
            {
                res.Summary = $"Không tìm thấy (score {score:0.00})";
                res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = "Không tìm thấy chi tiết", Color = GraphicColor.Ng });
            }
            return res;
        }
    }

    public sealed class SimFixtureNode : NodeType
    {
        public override string Key => "fixture";
        public override string Category => "Định vị";
        public override string Label => "Fixture";
        public override string Icon => "⌖";
        public override string ToolName => "CogFixtureTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh vào", PortType.Image),
            new PortSpec("pose", "Pose", PortType.Pose, true), // không nối: dùng phép biến đổi đặt trong editor VisionPro
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh theo chi tiết", PortType.Image),
            new PortSpec("roiEdge", "Vùng gờ trái", PortType.Region),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("space", "Hệ tọa độ", ParamKind.Text, "ChiTiet") { ToolOwned = true } };

        /// <summary>Pose có nối nhưng node phía trước không cho Pose (vd PatMax không tìm thấy) → lỗi; không lặng lẽ dùng biến đổi cố định.</summary>
        public static NodeResult PoseMissing(NodeContext ctx) =>
            ctx.Document.LinkInto(ctx.Node.Id, "pose") != null && ctx.In("pose") == null
                ? NodeResult.Of(NodeStatus.Error, "Thiếu Pose (node phía trước không tìm thấy chi tiết)") : null;

        public override NodeResult Execute(NodeContext ctx)
        {
            var miss = PoseMissing(ctx);
            if (miss != null) return miss;
            var p = Sim.Part(ctx);
            var res = NodeResult.Of(NodeStatus.Ok, $"Hệ tọa độ {ctx.Text("space")}", Sim.Ms(ctx.Random(), 1));
            res.Outputs["img"] = ctx.In("img");
            res.Outputs["roiEdge"] = new RegionRef { Name = "Vùng gờ trái", U0 = 0, V0 = 0, U1 = 0.3, V1 = 1 };
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { p.Map(0, 0), p.Map(0.12, 0) }, Color = GraphicColor.Info });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { p.Map(0, 0), p.Map(0, 0.18) }, Color = GraphicColor.Ok });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = $"Hệ tọa độ {ctx.Text("space")}", Color = GraphicColor.Info });
            return res;
        }
    }

    public sealed class SimCaliperNode : NodeType
    {
        public override string Key => "caliper";
        public override string Category => "Đo lường";
        public override string Label => "Caliper";
        public override string Icon => "⟷";
        public override string ToolName => "CogCaliperTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh vào", PortType.Image),
            new PortSpec("roi", "ROI", PortType.Region, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("width", "Độ rộng", PortType.Number),
            new PortSpec("edges", "Các cạnh", PortType.List),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("mode", "Chế độ", ParamKind.Choice, "Cặp cạnh", null, "Cặp cạnh", "Một cạnh") { ToolOwned = true },
            new ParamSpec("expected", "Độ rộng dự kiến", ParamKind.Number, "12", "mm"),
            new ParamSpec("contrast", "Tương phản tối thiểu", ParamKind.Number, "20") { ToolOwned = true },
        };
        public override string Describe(FlowNode n) => $"Dự kiến {ParamDisplay(n, "expected")} mm";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = Sim.Part(ctx);
            var w = Math.Round(p.WidthMm, 3);
            var res = NodeResult.Of(NodeStatus.Ok, $"Độ rộng {w:0.000} mm", Sim.Ms(ctx.Random(), 3));
            res.Outputs["width"] = w;
            res.Outputs["edges"] = new List<double> { 0, w };
            var inTol = Math.Abs(w - ctx.Number("expected")) <= 0.1;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Points = p.Rect(0.36, -0.03, 0.43, 1.03), Color = GraphicColor.Roi, Dashed = true });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { p.Map(0.35, 0), p.Map(0.44, 0) }, Color = GraphicColor.Info });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { p.Map(0.35, 1), p.Map(0.44, 1) }, Color = GraphicColor.Info });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = $"Độ rộng {w:0.000} mm", Color = inTol ? GraphicColor.Ok : GraphicColor.Ng });
            return res;
        }
    }

    public sealed class SimBlobNode : NodeType
    {
        public override string Key => "blob";
        public override string Category => "Phát hiện";
        public override string Label => "Blob";
        public override string Icon => "▣";
        public override string ToolName => "CogBlobTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh vào", PortType.Image),
            new PortSpec("roi", "ROI", PortType.Region, true),
        };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("count", "Số blob", PortType.Number),
            new PortSpec("maxArea", "Diện tích max", PortType.Number),
            new PortSpec("blobs", "Danh sách blob", PortType.List),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("thr", "Ngưỡng", ParamKind.Number, "40") { ToolOwned = true },
            new ParamSpec("polarity", "Cực tính", ParamKind.Choice, "Tối trên nền sáng", null, "Tối trên nền sáng", "Sáng trên nền tối") { ToolOwned = true },
            new ParamSpec("minArea", "Diện tích tối thiểu", ParamKind.Number, "20", "px") { ToolOwned = true },
            new ParamSpec("maxCount", "Số blob cho phép", ParamKind.Number, "0"),
        };
        public override string Describe(FlowNode n) => $"Ngưỡng {ParamDisplay(n, "thr")} · ≤ {ParamDisplay(n, "maxCount")} blob";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = Sim.Part(ctx);
            var cand = p.Scratches.ToList();
            if (p.Dust != null) cand.Add(p.Dust);
            var blobs = cand.Where(m => m.AreaPx >= ctx.Number("minArea")).ToList();
            var max = blobs.Count == 0 ? 0 : Math.Round(blobs.Max(b => b.AreaPx));
            var ng = blobs.Count > ctx.Number("maxCount");
            var res = new NodeResult
            {
                Status = ng ? NodeStatus.Ng : NodeStatus.Ok,
                Ms = Sim.Ms(ctx.Random(), 6),
                Summary = blobs.Count == 0 ? "Không có blob" : $"{blobs.Count} blob · max {max:0} px",
            };
            res.Outputs["count"] = (double)blobs.Count;
            res.Outputs["maxArea"] = max;
            res.Outputs["blobs"] = blobs;
            var roi = ctx.In<RegionRef>("roi");
            if (roi != null) res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Points = p.Rect(roi.U0 + 0.003, roi.V0 + 0.005, roi.U1 - 0.003, roi.V1 - 0.005), Color = GraphicColor.Roi, Dashed = true });
            foreach (var b in blobs)
                res.Graphics.Add(new OverlayGraphic
                {
                    Kind = GraphicKind.Polygon,
                    Points = p.Rect(Math.Min(b.U, b.EndU) - 0.006, Math.Min(b.V, b.EndV) - 0.012, Math.Max(b.U, b.EndU) + 0.006, Math.Max(b.V, b.EndV) + 0.012),
                    Color = b.IsDust ? GraphicColor.Roi : GraphicColor.Ng,
                });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = res.Summary, Color = blobs.Count > 0 ? GraphicColor.Ng : GraphicColor.Ok });
            return res;
        }
    }
}
