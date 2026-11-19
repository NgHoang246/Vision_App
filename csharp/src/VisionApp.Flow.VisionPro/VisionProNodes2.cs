using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ID;
using Cognex.VisionPro.ImageProcessing;
using Cognex.VisionPro.OCRMax;
using Cognex.VisionPro.ToolBlock;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Settings;

namespace VisionApp.Flow.VisionPro
{
    // Bản VisionPro thật của các tool bổ sung (cùng Key / cổng với Nodes.Simulated.SimulatedNodes2).
    // Tham số chi tiết (chuỗi phép lọc, vùng caliper, loại mã, font OCR…) chỉnh trong editor VisionPro gốc.

    public sealed class VpConvertNode : VisionProNode<CogImageConvertTool>
    {
        public VpConvertNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            ApplyLegacy(ctx, tool);
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var res = NodeResult.Of(NodeStatus.Ok, $"{tool.OutputImage.GetType().Name.Replace("CogImage", "")} · {tool.RunParams.RunMode}", tool.RunStatus.ProcessingTime);
            res.Outputs["img"] = tool.OutputImage;
            return res;
        }
    }

    public sealed class VpFilterNode : VisionProNode<CogIPOneImageTool>
    {
        public VpFilterNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var n = tool.Operators?.Count ?? 0;
            var res = NodeResult.Of(NodeStatus.Ok, n == 0 ? "Chưa có phép xử lý (thêm bằng \"Nâng cao…\")" : $"{n} phép xử lý", tool.RunStatus.ProcessingTime);
            res.Outputs["img"] = tool.OutputImage ?? img;
            return res;
        }
    }

    public sealed class VpFindLineNode : VisionProNode<CogFindLineTool>
    {
        public VpFindLineNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            if (!(img is CogImage8Grey grey)) return NodeResult.Of(NodeStatus.Error, "Tìm đường thẳng cần ảnh xám 8-bit (thêm node Màu → xám)");
            var tool = Tool(ctx);
            tool.InputImage = grey;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            CogLine line = null;
            try { line = tool.Results?.GetLine(); } catch { /* không đủ điểm để fit */ }
            if (line == null)
            {
                var miss = NodeResult.Of(NodeStatus.Ng, "Không tìm thấy đường", tool.RunStatus.ProcessingTime);
                miss.Outputs["found"] = false;
                return miss;
            }
            var g = new LineG(line.X, line.Y, line.Rotation);
            var res = NodeResult.Of(NodeStatus.Ok, $"Góc {g.AngleDeg:0.00}° · {tool.Results.Count} caliper", tool.RunStatus.ProcessingTime);
            res.Outputs["line"] = g; res.Outputs["ang"] = g.AngleDeg; res.Outputs["found"] = true;
            res.Graphics.Add(new OverlayGraphic
            {
                Kind = GraphicKind.Line, Color = GraphicColor.Ok,
                Points = { new PointD(line.X - 400 * Math.Cos(line.Rotation), line.Y - 400 * Math.Sin(line.Rotation)),
                           new PointD(line.X + 400 * Math.Cos(line.Rotation), line.Y + 400 * Math.Sin(line.Rotation)) },
            });
            return res;
        }
    }

    public sealed class VpFindCircleNode : VisionProNode<CogFindCircleTool>
    {
        public VpFindCircleNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            if (!(img is CogImage8Grey grey)) return NodeResult.Of(NodeStatus.Error, "Tìm đường tròn cần ảnh xám 8-bit (thêm node Màu → xám)");
            var tool = Tool(ctx);
            tool.InputImage = grey;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            CogCircle c = null;
            try { c = tool.Results?.GetCircle(); } catch { }
            if (c == null)
            {
                var miss = NodeResult.Of(NodeStatus.Ng, "Không tìm thấy đường tròn", tool.RunStatus.ProcessingTime);
                miss.Outputs["found"] = false;
                return miss;
            }
            var rmm = c.Radius * ctx.Number("scale");
            var res = NodeResult.Of(NodeStatus.Ok, $"Tâm ({c.CenterX:0.0}; {c.CenterY:0.0}) · R {rmm:0.000} · Ø {2 * rmm:0.000}", tool.RunStatus.ProcessingTime);
            res.Outputs["circle"] = new CircleG(c.CenterX, c.CenterY, c.Radius); res.Outputs["r"] = rmm; res.Outputs["d"] = 2 * rmm; res.Outputs["found"] = true;
            res.Graphics.Add(Cross(c.CenterX, c.CenterY, GraphicColor.Ok));
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Points = Nodes.Simulated.SimFindCircleNode.Ring(new PointD(c.CenterX, c.CenterY), c.Radius), Color = GraphicColor.Ok });
            return res;
        }
    }

    public sealed class VpHistogramNode : VisionProNode<CogHistogramTool>
    {
        public VpHistogramNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            var masks = new List<OverlayGraphic>();
            tool.RunParams.InputImageMask = Vp.Mask(ctx, img, masks);
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var h = tool.Result;
            var res = NodeResult.Of(NodeStatus.Ok, $"TB {h.Mean:0.0} · σ {h.StandardDeviation:0.00}", tool.RunStatus.ProcessingTime);
            AddOutline(res, tool.Region, img);
            res.Graphics.AddRange(masks);
            res.Details.Add(new DetailLine(null, $"TB {h.Mean:0.00} · σ {h.StandardDeviation:0.00} · min {h.Minimum} · max {h.Maximum}"));
            res.Outputs["mean"] = h.Mean; res.Outputs["std"] = h.StandardDeviation; res.Outputs["min"] = (double)h.Minimum; res.Outputs["max"] = (double)h.Maximum;
            return res;
        }
    }

    public sealed class VpIdNode : VisionProNode<CogIDTool>
    {
        public VpIdNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            var regions = RegionList.Read(ctx.Node);
            if (regions.Count > 0 && !(ctx.In("roi") is ICogRegion)) return RunRegions(tool, img, regions);
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var ok = tool.Results != null && tool.Results.Count > 0;
            var code = ok ? tool.Results[0].DecodedData.DecodedString : null;
            var res = NodeResult.Of(ok ? NodeStatus.Ok : NodeStatus.Ng, ok ? code : "Không đọc được mã (kiểm tra loại mã và vùng đọc)", tool.RunStatus.ProcessingTime);
            res.Outputs["found"] = ok;
            if (ok) res.Outputs["code"] = code;
            for (var i = 0; ok && i < tool.Results.Count && i < 20; i++)
            {
                var r = tool.Results[i];
                CogPolygon bounds = null;
                try { bounds = r.BoundsPolygon; } catch { }
                res.Graphics.Add(PolygonOf(bounds, img, GraphicColor.Ok) ?? Cross(r.CenterX, r.CenterY, GraphicColor.Ok));
                res.Details.Add(new DetailLine(true, $"#{i + 1}  {r.DecodedData.DecodedString} · {r.DecodedData.Symbology} · ({r.CenterX:0.0}; {r.CenterY:0.0})"));
            }
            res.Graphics.Add(Caption(ok ? code : "Không đọc được mã", ok ? GraphicColor.Ok : GraphicColor.Ng));
            AddOutline(res, tool.Region, img);
            var all = ok ? Enumerable.Range(0, tool.Results.Count).Select(i => tool.Results[i].DecodedData.DecodedString).ToList() : new List<string>();
            res.Outputs["codes"] = all;
            res.Outputs["count"] = (double)all.Count;
            return res;
        }

        /// <summary>
        /// Nhiều vùng: đọc lần lượt từng vùng (theo thứ tự trong danh sách), mỗi vùng lấy mã đầu tiên.
        /// "Các mã" giữ đúng thứ tự vùng (vùng không đọc được = chuỗi rỗng); OK khi mọi vùng đều đọc được.
        /// </summary>
        private static NodeResult RunRegions(CogIDTool tool, ICogImage img, List<NamedRegion> regions)
        {
            var own = tool.Region;
            var res = new NodeResult();
            var codes = new List<string>();
            var read = 0;
            double ms = 0;
            try
            {
                foreach (var nr in regions)
                {
                    var region = CogSpace.ToCog(nr);
                    tool.Region = region;
                    tool.Run();
                    ms += tool.RunStatus.ProcessingTime;
                    var outline = RegionOutline(region, img);
                    if (tool.RunStatus.Result == CogToolResultConstants.Error)
                    {
                        codes.Add("");
                        if (outline != null) { outline.Color = GraphicColor.Ng; res.Graphics.Add(outline); }
                        res.Details.Add(new DetailLine(false, $"{nr.Name}: lỗi {tool.RunStatus.Message}"));
                        continue;
                    }
                    var found = tool.Results != null && tool.Results.Count > 0;
                    if (outline != null) { outline.Color = found ? GraphicColor.Roi : GraphicColor.Ng; res.Graphics.Add(outline); }
                    if (!found)
                    {
                        codes.Add("");
                        res.Details.Add(new DetailLine(false, $"{nr.Name}: không đọc được"));
                        continue;
                    }
                    var r = tool.Results[0];
                    var text = r.DecodedData.DecodedString;
                    codes.Add(text);
                    read++;
                    CogPolygon bounds = null;
                    try { bounds = r.BoundsPolygon; } catch { }
                    res.Graphics.Add(PolygonOf(bounds, img, GraphicColor.Ok) ?? Cross(r.CenterX, r.CenterY, GraphicColor.Ok));
                    res.Details.Add(new DetailLine(true, $"{nr.Name}: {text} · {r.DecodedData.Symbology}"));
                }
            }
            finally { tool.Region = own; }

            var all = read == regions.Count;
            res.Status = all ? NodeStatus.Ok : NodeStatus.Ng;
            res.Ms = Math.Round(ms, 2);
            res.Summary = $"{read}/{regions.Count} vùng đọc được" + (read > 0 ? " · " + codes.First(c => c.Length > 0) : "");
            res.Outputs["found"] = all;
            var first = codes.FirstOrDefault(c => c.Length > 0);
            if (first != null) res.Outputs["code"] = first;
            res.Outputs["codes"] = codes;
            res.Outputs["count"] = (double)read;
            res.Graphics.Add(Caption(res.Summary, all ? GraphicColor.Ok : GraphicColor.Ng));
            return res;
        }
    }

    public sealed class VpOcrNode : VisionProNode<CogOCRMaxTool>
    {
        public VpOcrNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            if (ctx.In("roi") is CogRectangleAffine roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var text = tool.LineResult?.ResultString ?? "";
            var expect = ctx.Text("expect");
            var match = text.Length > 0 && (string.IsNullOrEmpty(expect) || string.Equals(expect, text, StringComparison.OrdinalIgnoreCase));
            var res = NodeResult.Of(match ? NodeStatus.Ok : NodeStatus.Ng,
                text.Length == 0 ? "Không đọc được chữ (train font bằng \"Nâng cao…\")" : match ? text : $"{text} ≠ {expect}", tool.RunStatus.ProcessingTime);
            res.Outputs["text"] = text; res.Outputs["found"] = text.Length > 0;
            AddOutline(res, tool.Region, img);
            if (text.Length > 0) res.Graphics.Add(Caption(text, match ? GraphicColor.Ok : GraphicColor.Ng));
            return res;
        }
    }

    /// <summary>Chạy job VisionPro cũ (.vpp): ảnh vào terminal input, đọc terminal Đạt / Score.</summary>
    public sealed class VpToolBlockNode : VisionProNode<CogToolBlock>
    {
        public VpToolBlockNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var file = ctx.Text("file");
            CogToolBlock tb;
            try
            {
                tb = string.IsNullOrWhiteSpace(file) ? Tool(ctx)
                    : Store.GetOrLoad(ctx.Document, ctx.Node, () => File.Exists(file)
                        ? (CogToolBlock)CogSerializer.LoadObjectFromFile(file)
                        : throw new FileNotFoundException("Không có file .vpp", file));
            }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, "Không nạp được ToolBlock: " + ex.Message); }

            var inName = ctx.Text("inName");
            if (!tb.Inputs.Contains(inName)) return NodeResult.Of(NodeStatus.Error, $"ToolBlock không có input \"{inName}\"");
            tb.Inputs[inName].Value = img;
            // Như SmartInspection: input "Model" kiểu chuỗi → gán tên recipe đang chạy để script trong ToolBlock chọn tham số
            for (var i = 0; i < tb.Inputs.Count; i++)
                if (string.Equals(tb.Inputs[i].Name, "Model", StringComparison.OrdinalIgnoreCase) && tb.Inputs[i].ValueType == typeof(string))
                    tb.Inputs[i].Value = ctx.Recipe ?? "";
            tb.Run();

            var runOk = tb.RunStatus.Result == CogToolResultConstants.Accept;
            var passName = ctx.Text("passName");
            bool? passOut = null;
            var pv = Output(tb, passName);
            if (pv is bool b) passOut = b;
            else if (pv != null && bool.TryParse(Convert.ToString(pv), out var b2)) passOut = b2;
            var judge = ctx.Text("judge");
            if (judge == Flow.Nodes.Simulated.SimToolBlockNode.JudgeBool && passOut == null && !string.IsNullOrWhiteSpace(passName))
                return NodeResult.Of(NodeStatus.Error, $"ToolBlock không có output Bool \"{passName}\"");
            if (tb.RunStatus.Result == CogToolResultConstants.Error && judge != Flow.Nodes.Simulated.SimToolBlockNode.JudgeBool)
                return NodeResult.Of(NodeStatus.Error, "ToolBlock lỗi: " + tb.RunStatus.Message);
            var pass = Flow.Nodes.Simulated.SimToolBlockNode.Judge(judge, runOk, passOut);

            var res = NodeResult.Of(pass ? NodeStatus.Ok : NodeStatus.Ng,
                pass ? "Đạt" : "Không đạt" + (string.IsNullOrEmpty(tb.RunStatus.Message) ? "" : " · " + tb.RunStatus.Message), tb.RunStatus.ProcessingTime);
            res.Outputs["pass"] = pass;
            foreach (var (port, param) in Flow.Nodes.Simulated.SimToolBlockNode.NumberOutputs)
            {
                var name = ctx.Text(param);
                if (string.IsNullOrWhiteSpace(name)) continue;
                var v = Output(tb, name);
                if (v == null) { res.Details.Add(new DetailLine(false, $"Không có output \"{name}\"")); continue; }
                try { var d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); res.Outputs[port] = d; res.Details.Add(new DetailLine(null, $"{name} = {d:0.###}")); }
                catch { res.Details.Add(new DetailLine(false, $"Output \"{name}\" không phải số ({v})")); }
            }
            var textName = ctx.Text("textName");
            if (!string.IsNullOrWhiteSpace(textName)) res.Outputs["text"] = Convert.ToString(Output(tb, textName)) ?? "";
            return res;
        }

        /// <summary>Giá trị output theo tên (không phân biệt hoa thường), null nếu không có.</summary>
        private static object Output(CogToolBlock tb, string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            for (var i = 0; i < tb.Outputs.Count; i++)
                if (string.Equals(tb.Outputs[i].Name, name, StringComparison.OrdinalIgnoreCase)) return tb.Outputs[i].Value;
            return null;
        }
    }
}
