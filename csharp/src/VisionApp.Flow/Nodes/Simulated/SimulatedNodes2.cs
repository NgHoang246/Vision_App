using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes.Simulated
{
    // Node giả lập cho các tool VisionPro bổ sung. Bản thật: VisionApp.Flow.VisionPro (cùng Key, cùng cổng).

    internal static class P2
    {
        public static readonly PortSpec Img = new PortSpec("img", "Ảnh vào", PortType.Image);
        public static readonly PortSpec Roi = new PortSpec("roi", "ROI", PortType.Region, true);
        public static readonly PortSpec OutImg = new PortSpec("img", "Ảnh", PortType.Image);
        /// <summary>Chiều rộng 12 mm ≈ 900 px trong ảnh giả lập.</summary>
        public const string MmPerPx = "0.01333";
    }

    public sealed class SimConvertNode : NodeType
    {
        public override string Key => "convert";
        public override string Category => "Xử lý ảnh";
        public override string Label => "Màu → xám";
        public override string Icon => "◐";
        public override string ToolName => "CogImageConvertTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { P2.OutImg };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("mode", "Chế độ", ParamKind.Choice, "Intensity", null, "Intensity", "IntensityFromWeightedRGB", "Plane0", "Plane1", "Plane2") { ToolOwned = true },
        };

        public override NodeResult Execute(NodeContext ctx)
        {
            var res = NodeResult.Of(NodeStatus.Ok, "Ảnh xám 8-bit · " + ctx.Text("mode"), Sim.Ms(ctx.Random(), 2));
            res.Outputs["img"] = ctx.In("img");
            return res;
        }
    }

    public sealed class SimFilterNode : NodeType
    {
        public override string Key => "filter";
        public override string Category => "Xử lý ảnh";
        public override string Label => "Lọc / ngưỡng";
        public override string Icon => "▦";
        public override string ToolName => "CogIPOneImageTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[] { P2.OutImg };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("op", "Phép xử lý", ParamKind.Choice, "Gaussian", null, "Gaussian", "Median", "Ngưỡng", "Giãn (dilate)", "Co (erode)") { ToolOwned = true },
            new ParamSpec("k", "Kích thước nhân", ParamKind.Number, "3", "px") { ToolOwned = true },
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "op")} {ParamDisplay(n, "k")}px · chuỗi phép chỉnh trong editor VisionPro";

        public override NodeResult Execute(NodeContext ctx)
        {
            var res = NodeResult.Of(NodeStatus.Ok, $"{ctx.Text("op")} {ctx.Number("k"):0}px", Sim.Ms(ctx.Random(), 4));
            res.Outputs["img"] = ctx.In("img");
            return res;
        }
    }

    public sealed class SimFindLineNode : NodeType
    {
        public override string Key => "findline";
        public override string Category => "Định vị";
        public override string Label => "Tìm đường thẳng";
        public override string Icon => "╱";
        public override string ToolName => "CogFindLineTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("line", "Đường", PortType.Geometry),
            new PortSpec("ang", "Góc (°)", PortType.Number),
            new PortSpec("found", "Tìm thấy", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("calipers", "Số caliper", ParamKind.Number, "12") { ToolOwned = true },
            new ParamSpec("minFound", "Số caliper tối thiểu", ParamKind.Number, "8") { ToolOwned = true },
        };

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = Sim.Part(ctx);
            var r = ctx.Random();
            if (!p.Found) { var miss = NodeResult.Of(NodeStatus.Ng, "Không tìm thấy cạnh", Sim.Ms(r, 3)); miss.Outputs["found"] = false; return miss; }
            var o = p.Map(0.5, 0);
            var line = new LineG(o.X, o.Y, (p.AngleDeg + (r.NextDouble() - 0.5) * 0.1) * Math.PI / 180);
            var res = NodeResult.Of(NodeStatus.Ok, $"Cạnh trên · góc {line.AngleDeg:0.00}°", Sim.Ms(r, 3));
            res.Outputs["line"] = line; res.Outputs["ang"] = line.AngleDeg; res.Outputs["found"] = true;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Line, Points = { p.Map(0.03, 0), p.Map(0.97, 0) }, Color = GraphicColor.Ok });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = $"Góc {line.AngleDeg:0.00}°", Color = GraphicColor.Ok });
            return res;
        }
    }

    public sealed class SimFindCircleNode : NodeType
    {
        public override string Key => "findcircle";
        public override string Category => "Định vị";
        public override string Label => "Tìm đường tròn";
        public override string Icon => "○";
        public override string ToolName => "CogFindCircleTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("circle", "Đường tròn", PortType.Geometry),
            new PortSpec("r", "Bán kính", PortType.Number),
            new PortSpec("d", "Đường kính", PortType.Number),
            new PortSpec("found", "Tìm thấy", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("scale", "Hệ số (mm / pixel)", ParamKind.Number, P2.MmPerPx),
        };
        public override string Describe(FlowNode n) => $"Hệ số {ParamDisplay(n, "scale")} mm/px";

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = Sim.Part(ctx);
            var r = ctx.Random();
            if (!p.Found) { var miss = NodeResult.Of(NodeStatus.Ng, "Không tìm thấy lỗ", Sim.Ms(r, 4)); miss.Outputs["found"] = false; return miss; }
            var c = p.Map(0.75, 0.5);
            var rpx = 0.17 * SimulatedPart.HeightPx + (r.NextDouble() - 0.5) * 1.5;
            var rmm = rpx * ctx.Number("scale");
            var res = NodeResult.Of(NodeStatus.Ok, $"Tâm ({c.X:0.0}; {c.Y:0.0}) · R {rmm:0.000}", Sim.Ms(r, 4));
            res.Outputs["circle"] = new CircleG(c.X, c.Y, rpx); res.Outputs["r"] = rmm; res.Outputs["d"] = 2 * rmm; res.Outputs["found"] = true;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Cross, Points = { c }, Color = GraphicColor.Ok });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Points = Ring(c, rpx), Color = GraphicColor.Ok });
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Label, Text = $"R {rmm:0.000}", Color = GraphicColor.Ok });
            return res;
        }

        public static List<PointD> Ring(PointD c, double r)
        {
            var pts = new List<PointD>();
            for (var i = 0; i < 36; i++) { var a = i * Math.PI / 18; pts.Add(new PointD(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a))); }
            return pts;
        }
    }

    public sealed class SimHistogramNode : NodeType
    {
        public override string Key => "histogram";
        public override string Category => "Phát hiện";
        public override string Label => "Histogram";
        public override string Icon => "▥";
        public override string ToolName => "CogHistogramTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("mean", "Trung bình", PortType.Number),
            new PortSpec("std", "Độ lệch chuẩn", PortType.Number),
            new PortSpec("min", "Nhỏ nhất", PortType.Number),
            new PortSpec("max", "Lớn nhất", PortType.Number),
        };

        public override NodeResult Execute(NodeContext ctx)
        {
            var p = Sim.Part(ctx);
            var r = ctx.Random();
            var mean = Math.Round((p.Found ? 158 : 22) + (r.NextDouble() - 0.5) * 6, 1);
            var std = Math.Round(12 + r.NextDouble() * 3 + p.Scratches.Count * 2, 2);
            var res = NodeResult.Of(NodeStatus.Ok, $"TB {mean} · σ {std}", Sim.Ms(r, 1));
            res.Outputs["mean"] = mean; res.Outputs["std"] = std; res.Outputs["min"] = 18.0; res.Outputs["max"] = 231.0;
            return res;
        }
    }

    public sealed class SimIdNode : NodeType
    {
        public override string Key => "idtool";
        public override string Category => "Nhận dạng";
        public override string Label => "Mã vạch / 2D";
        public override string Icon => "▩";
        public override string ToolName => "CogIDTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("code", "Mã", PortType.String),
            new PortSpec("found", "Đọc được", PortType.Bool),
            new PortSpec("codes", "Các mã (theo vùng)", PortType.List),
            new PortSpec("count", "Số mã đọc được", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("sym", "Loại mã", ParamKind.Choice, "DataMatrix", null, "DataMatrix", "QR", "Code 128", "Tự nhận") { ToolOwned = true },
        };

        public override NodeResult Execute(NodeContext ctx)
        {
            var r = ctx.Random();
            var ok = Sim.Part(ctx).Found && r.NextDouble() > 0.03;
            var code = "ABC-01-2611-" + ctx.Frame.Index.ToString("00000");
            var regions = Settings.RegionList.Read(ctx.Node);
            var res = NodeResult.Of(ok ? NodeStatus.Ok : NodeStatus.Ng, ok ? code : "Không đọc được mã", Sim.Ms(r, 9));
            res.Outputs["found"] = ok;
            if (ok) res.Outputs["code"] = code;
            var codes = ok ? Enumerable.Range(1, Math.Max(1, regions.Count)).Select(i => code + (regions.Count > 1 ? "-" + i : "")).ToList() : new List<string>();
            res.Outputs["codes"] = codes;
            res.Outputs["count"] = (double)codes.Count;
            return res;
        }
    }

    public sealed class SimOcrNode : NodeType
    {
        public override string Key => "ocr";
        public override string Category => "Nhận dạng";
        public override string Label => "OCR";
        public override string Icon => "Aa";
        public override string ToolName => "CogOCRMaxTool";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img, P2.Roi };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("text", "Chuỗi", PortType.String),
            new PortSpec("found", "Đọc được", PortType.Bool),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[] { new ParamSpec("expect", "Chuỗi mong đợi (để trống = không so)", ParamKind.Text, "") };

        public override NodeResult Execute(NodeContext ctx)
        {
            var text = "LOT 2611-B";
            var expect = ctx.Text("expect");
            var match = string.IsNullOrEmpty(expect) || string.Equals(expect, text, StringComparison.OrdinalIgnoreCase);
            var res = NodeResult.Of(match ? NodeStatus.Ok : NodeStatus.Ng, match ? text : $"{text} ≠ {expect}", Sim.Ms(ctx.Random(), 7));
            res.Outputs["text"] = text; res.Outputs["found"] = true;
            return res;
        }
    }

    /// <summary>Nạp job VisionPro cũ (.vpp). Bản giả lập: đạt khi chi tiết không có lỗi.</summary>
    /// <summary>
    /// ToolBlock (.vpp) có sẵn — cách chấm giống SmartInspection: kết quả chạy (RunStatus), output Bool,
    /// hoặc cả hai; tối đa 4 output số và 1 output chữ đưa ra cổng để nối tiếp (vd vào node Kiểm tra giới hạn).
    /// </summary>
    public class SimToolBlockNode : NodeType
    {
        public const string JudgeBoth = "Chạy OK và output Đạt";
        public const string JudgeStatus = "Chỉ kết quả chạy";
        public const string JudgeBool = "Chỉ output Đạt";

        public override string Key => "toolblock";
        public override string Category => "Tương thích";
        public override string Label => "ToolBlock (.vpp)";
        public override string Icon => "⧉";
        public override string ToolName => "CogToolBlock";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { P2.Img };
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("pass", "Đạt", PortType.Bool),
            new PortSpec("score", "Giá trị 1", PortType.Number),
            new PortSpec("v2", "Giá trị 2", PortType.Number),
            new PortSpec("v3", "Giá trị 3", PortType.Number),
            new PortSpec("v4", "Giá trị 4", PortType.Number),
            new PortSpec("text", "Chuỗi", PortType.String),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("file", "File .vpp", ParamKind.Text, "") { Browse = "file:Job VisionPro (*.vpp)|*.vpp" },
            new ParamSpec("inName", "Tên input ảnh", ParamKind.Text, "InputImage"),
            new ParamSpec("judge", "Cách chấm", ParamKind.Choice, JudgeBoth, null, JudgeBoth, JudgeStatus, JudgeBool),
            new ParamSpec("passName", "Tên output Đạt (Bool)", ParamKind.Text, "Pass"),
            new ParamSpec("scoreName", "Output giá trị 1", ParamKind.Text, "Score"),
            new ParamSpec("v2Name", "Output giá trị 2", ParamKind.Text, ""),
            new ParamSpec("v3Name", "Output giá trị 3", ParamKind.Text, ""),
            new ParamSpec("v4Name", "Output giá trị 4", ParamKind.Text, ""),
            new ParamSpec("textName", "Output chuỗi", ParamKind.Text, ""),
        };

        /// <summary>Cặp (cổng, tham số tên output) cho 4 giá trị số.</summary>
        public static readonly (string Port, string Param)[] NumberOutputs = { ("score", "scoreName"), ("v2", "v2Name"), ("v3", "v3Name"), ("v4", "v4Name") };

        public override string Describe(FlowNode n)
        {
            var file = ParamDisplay(n, "file");
            var name = string.IsNullOrEmpty(file) ? "Chưa chọn file .vpp" : System.IO.Path.GetFileName(file);
            var judge = ParamDisplay(n, "judge");
            return name + (judge == JudgeStatus ? " · RunStatus" : judge == JudgeBool ? " · output Bool" : "");
        }

        /// <summary>Kết hợp kết quả chạy và output Bool theo cách chấm (passOutput = null khi ToolBlock không có output đó).</summary>
        public static bool Judge(string mode, bool runOk, bool? passOutput) =>
            mode == JudgeStatus ? runOk :
            mode == JudgeBool ? passOutput ?? runOk :
            runOk && (passOutput ?? true);

        public override NodeResult Execute(NodeContext ctx)
        {
            var part = Sim.Part(ctx);
            var r = ctx.Random();
            var defect = part.IsDefective;
            var pass = !defect;
            var res = NodeResult.Of(pass ? NodeStatus.Ok : NodeStatus.Ng, pass ? "Đạt" : "Không đạt", Sim.Ms(r, 24));
            res.Outputs["pass"] = pass;
            res.Outputs["score"] = Math.Round(0.8 + r.NextDouble() * 0.15, 2);
            res.Outputs["v2"] = Math.Round(part.WidthMm, 3);
            res.Outputs["v3"] = Math.Round(r.NextDouble() * 100, 1);
            res.Outputs["v4"] = Math.Round(r.NextDouble(), 3);
            res.Outputs["text"] = string.IsNullOrEmpty(ctx.Recipe) ? (pass ? "OK" : "NG") : ctx.Recipe;
            return res;
        }
    }
}
