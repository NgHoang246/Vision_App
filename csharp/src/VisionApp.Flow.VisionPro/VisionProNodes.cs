using System;
using System.Collections.Generic;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.PMAlign;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.VisionPro
{
    // Node chạy tool VisionPro 9.0 thật. Cùng Key, cổng và tham số với node giả lập trong VisionApp.Flow,
    // nên flow đã dựng bằng bản giả lập chạy được ngay với bản thật.
    // Tool (pattern đã train, ROI, tham số nâng cao) lưu trong VisionProToolStore, sửa bằng editor VisionPro gốc.

    public abstract class VisionProNode<TTool> : NodeType where TTool : class, ICogTool, new()
    {
        private readonly NodeType _sim;
        protected VisionProNode(VisionProToolStore store, NodeType simulated) { Store = store; _sim = simulated; }

        protected VisionProToolStore Store { get; }
        public override string Key => _sim.Key;
        public override string Category => _sim.Category;
        public override string Label => _sim.Label;
        public override string Icon => _sim.Icon;
        public override string ToolName => _sim.ToolName;
        public override IReadOnlyList<PortSpec> Inputs => _sim.Inputs;
        public override IReadOnlyList<PortSpec> Outputs => _sim.Outputs;
        public override IReadOnlyList<ParamSpec> Params => _sim.Params;
        /// <summary>
        /// Mô tả trên thẻ node. Tham số đã chuyển vào tool thì mô tả của bản giả lập (đọc từ flow JSON) không còn đúng
        /// → chỉ hiện tiêu chí của app (vd số blob cho phép), không hiện tham số tool.
        /// </summary>
        public override string Describe(FlowNode node) =>
            _sim.Params.Any(p => p.ToolOwned && !node.Params.ContainsKey(p.Id)) ? DescribeMigrated(node) : _sim.Describe(node);

        protected virtual string DescribeMigrated(FlowNode node) => ToolName;

        public TTool Tool(NodeContext ctx) => Store.Get<TTool>(ctx.Document, ctx.Node);

        /// <summary>
        /// Ảnh giả lập → chạy bản giả lập (để flow mẫu vẫn chạy được); ảnh thật → chạy tool VisionPro.
        /// Xét ảnh ở cổng vào trước (node "Ảnh từ file" cho ảnh thật dù ảnh thử đang là giả lập), không có thì xét ảnh thử.
        /// </summary>
        public sealed override NodeResult Execute(NodeContext ctx)
        {
            var input = ctx.In("img");
            var real = input != null ? Image(input) != null : !(ctx.Frame.Image is Nodes.Simulated.SimulatedPart);
            if (!real) return _sim.Execute(ctx);
            var res = ExecuteReal(ctx);
            ToPixel(res, Image(input));
            return res;
        }

        /// <summary>
        /// Kết quả tool nằm trong không gian "." của ảnh vào (vd hệ tọa độ Fixture); khung ảnh của app vẽ theo pixel → đổi về pixel.
        /// </summary>
        private static void ToPixel(NodeResult res, ICogImage img)
        {
            if (res == null || img == null || res.Graphics.Count == 0) return;
            var space = new CogSpace(img);
            foreach (var g in res.Graphics.Where(g => !g.Pixel))
                for (var i = 0; i < g.Points.Count; i++) g.Points[i] = space.ToPixel(g.Points[i].X, g.Points[i].Y);
        }

        /// <summary>
        /// Tham số cũ (ParamSpec.ToolOwned) còn trong flow JSON hoặc đang liên kết 🔗 → ghi vào tool trước khi chạy.
        /// Flow đã chuyển sang panel cài đặt không còn các khóa này nên tool giữ đúng giá trị đã chỉnh.
        /// </summary>
        protected void ApplyLegacy(NodeContext ctx, object tool)
        {
            // Khóa cũ còn sót trong JSON của flow chưa lưu lại sau khi chuyển → bỏ qua; liên kết 🔗 thì luôn áp dụng
            var migrated = Store.IsMigrated(ctx.Document, ctx.Node);
            LegacyParams.Apply(ctx.Node.Type, tool, id => ctx.Node.Bindings.ContainsKey(id) || (!migrated && ctx.Node.Params.ContainsKey(id)), ctx.Number, ctx.Text);
        }

        protected abstract NodeResult ExecuteReal(NodeContext ctx);

        protected static ICogImage Image(object v)
        {
            var o = (v as FrameInput)?.Image ?? v;
            if (o is ICogImage ci) return ci;
            // Ảnh do module OpenCV trả ra (mặt nạ phân vùng, bản đồ bất thường…) → ảnh VisionPro
            if (o is System.Drawing.Bitmap b)
                return b.PixelFormat == System.Drawing.Imaging.PixelFormat.Format8bppIndexed ? (ICogImage)new CogImage8Grey(b) : new CogImage24PlanarColor(b);
            return null;
        }

        protected static NodeResult NeedRealImage() =>
            NodeResult.Of(NodeStatus.Error, "Cần ảnh thật: chọn \"Thư mục ảnh…\" ở góc dưới phải");

        /// <summary>Lỗi của tool → NodeResult lỗi; null nếu chạy được.</summary>
        protected static NodeResult CheckRun(ICogTool tool)
        {
            var st = tool.RunStatus;
            if (st != null && st.Result == CogToolResultConstants.Error)
                return NodeResult.Of(NodeStatus.Error, Friendly(st.Message), st.ProcessingTime);
            return null;
        }

        /// <summary>Lỗi "chưa có mẫu" của VisionPro (tiếng Anh) → hướng dẫn tiếng Việt; lỗi khác giữ nguyên.</summary>
        public static string Friendly(string m)
        {
            m = m ?? "";
            if (m.IndexOf("reference color", StringComparison.OrdinalIgnoreCase) >= 0 || m.IndexOf("active color", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Chưa có màu mẫu — thêm màu mẫu (tên + vùng màu) bằng \"Nâng cao…\" trong hộp tham số";
            if (m.Trim().TrimEnd('.').Equals("Not Trained", StringComparison.OrdinalIgnoreCase))
                return "Chưa train — nhập mẫu và train bằng \"Nâng cao…\" trong hộp tham số";
            return "VisionPro: " + m;
        }

        protected static OverlayGraphic Cross(double x, double y, GraphicColor c) =>
            new OverlayGraphic { Kind = GraphicKind.Cross, Points = { new PointD(x, y) }, Color = c };

        protected static OverlayGraphic Caption(string text, GraphicColor c) =>
            new OverlayGraphic { Kind = GraphicKind.Label, Text = text, Color = c };

        protected static OverlayGraphic Poly(GraphicColor c, params PointD[] pts) =>
            new OverlayGraphic { Kind = GraphicKind.Polygon, Points = pts.ToList(), Color = c };

        protected static OverlayGraphic Line(GraphicColor c, PointD a, PointD b) =>
            new OverlayGraphic { Kind = GraphicKind.Line, Points = { a, b }, Color = c };

        /// <summary>Viền vùng của tool (đã đổi về pixel theo không gian của chính vùng); null nếu cả ảnh / kiểu vùng lạ.</summary>
        protected static OverlayGraphic RegionOutline(object region, ICogImage img)
        {
            var g = CogSpace.Read(region, img);
            if (g == null || g.Shape == Settings.RoiShape.Whole)
            {
                if (!(region is CogPolygon poly)) return null;
                var sp = new CogSpace(img, poly.SelectedSpaceName);
                var pts = Enumerable.Range(0, poly.NumVertices).Select(i => sp.ToPixel(poly.GetVertexX(i), poly.GetVertexY(i))).ToArray();
                return new OverlayGraphic { Kind = GraphicKind.Polygon, Points = pts.ToList(), Color = GraphicColor.Roi, Dashed = true, Pixel = true };
            }
            var points = g.Shape == Settings.RoiShape.Circle
                ? Nodes.Simulated.SimFindCircleNode.Ring(new PointD(g.CX, g.CY), g.R)
                : g.Corners().ToList();
            return new OverlayGraphic { Kind = GraphicKind.Polygon, Points = points, Color = GraphicColor.Roi, Dashed = true, Pixel = true };
        }

        protected static void AddOutline(NodeResult res, object region, ICogImage img)
        {
            var o = RegionOutline(region, img);
            if (o != null) res.Graphics.Insert(0, o);
        }

        /// <summary>Đa giác VisionPro (vd viền mã vạch) theo không gian của nó → pixel.</summary>
        protected static OverlayGraphic PolygonOf(CogPolygon poly, ICogImage img, GraphicColor c)
        {
            if (poly == null || poly.NumVertices < 2) return null;
            var sp = new CogSpace(img, poly.SelectedSpaceName);
            return new OverlayGraphic
            {
                Kind = GraphicKind.Polygon, Color = c, Pixel = true,
                Points = Enumerable.Range(0, poly.NumVertices).Select(i => sp.ToPixel(poly.GetVertexX(i), poly.GetVertexY(i))).ToList(),
            };
        }
    }

    public sealed class VpCameraNode : NodeType
    {
        private readonly NodeType _sim;
        public VpCameraNode(NodeType simulated) { _sim = simulated; }
        public override string Key => _sim.Key;
        public override string Category => _sim.Category;
        public override string Label => _sim.Label;
        public override string Icon => _sim.Icon;
        public override string ToolName => _sim.ToolName;
        public override IReadOnlyList<PortSpec> Outputs => _sim.Outputs;
        public override IReadOnlyList<ParamSpec> Params => _sim.Params;
        public override string Describe(FlowNode node) => _sim.Describe(node);

        /// <summary>
        /// Trong editor: lấy ảnh thử (thư mục ảnh). Lúc sản xuất: CameraChannel thu ảnh bằng CogAcqFifo theo trigger
        /// rồi đưa vào FrameInput, node này chỉ chuyển tiếp ảnh.
        /// </summary>
        public override NodeResult Execute(NodeContext ctx)
        {
            // Node chọn camera (CAM1…) thì tự chụp; không chọn thì dùng ảnh của lần chạy như trước
            FrameInput frame;
            try { frame = Nodes.Simulated.SimCameraNode.Source(ctx); }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, ex.Message); }
            if (!(frame?.Image is ICogImage img)) return _sim.Execute(ctx); // ảnh giả lập → dùng bản giả lập
            var cam = Nodes.Simulated.SimCameraNode.CameraOf(ctx.Node);
            var res = NodeResult.Of(NodeStatus.Ok, $"{img.Width}×{img.Height} · {img.GetType().Name.Replace("CogImage", "")}" + (cam != null ? " · " + cam : ""));
            res.Outputs["img"] = img;
            return res;
        }
    }

    public sealed class VpPatMaxNode : VisionProNode<CogPMAlignTool>
    {
        public VpPatMaxNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            if (tool.Pattern == null || !tool.Pattern.Trained)
                return NodeResult.Of(NodeStatus.Error, "Pattern chưa train: kéo vùng mẫu trong panel rồi bấm Train");
            tool.InputImage = img;
            ApplyLegacy(ctx, tool);
            if (ctx.In("roi") is ICogRegion roi) tool.SearchRegion = roi;
            var masks = new List<OverlayGraphic>();
            tool.RunParams.SearchImageMask = Vp.Mask(ctx, img, masks);
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;

            var found = tool.Results != null && tool.Results.Count > 0;
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime, Status = found ? NodeStatus.Ok : NodeStatus.Ng };
            res.Outputs["found"] = found;
            if (found)
            {
                var r = tool.Results[0];
                var pose = r.GetPose();
                res.Outputs["pose"] = pose;
                res.Outputs["score"] = r.Score;
                res.Summary = $"Score {r.Score:0.00} · ({pose.TranslationX:0.0}; {pose.TranslationY:0.0}; {pose.Rotation * 180 / Math.PI:0.0}°)"
                              + (tool.Results.Count > 1 ? $" · {tool.Results.Count} kết quả" : "");
                // Khung mẫu tại từng vị trí tìm thấy (theo không gian ảnh vào; engine đổi về pixel)
                var box = PatternBox(tool);
                for (var i = 0; i < tool.Results.Count && i < 50; i++)
                {
                    var ri = tool.Results[i];
                    var pi = ri.GetPose();
                    if (box != null) res.Graphics.Add(Poly(GraphicColor.Ok, box.Select(p => { pi.MapPoint(p.X, p.Y, out var x, out var y); return new PointD(x, y); }).ToArray()));
                    res.Graphics.Add(Cross(pi.TranslationX, pi.TranslationY, GraphicColor.Ok));
                    res.Details.Add(new DetailLine(null, $"#{i + 1}  score {ri.Score:0.000} · X {pi.TranslationX:0.00} · Y {pi.TranslationY:0.00} · {pi.Rotation * 180 / Math.PI:0.00}°"));
                }
                res.Graphics.Add(Caption($"Score {r.Score:0.00}", GraphicColor.Ok));
            }
            else
            {
                res.Outputs["score"] = 0.0;
                res.Summary = "Không tìm thấy";
                res.Graphics.Add(Caption("Không tìm thấy chi tiết", GraphicColor.Ng));
            }
            AddOutline(res, tool.SearchRegion, img);
            res.Graphics.AddRange(masks);
            return res;
        }

        /// <summary>4 góc vùng mẫu trong hệ tọa độ pattern (gốc = Origin lúc train).</summary>
        private static PointD[] PatternBox(CogPMAlignTool t)
        {
            var g = CogSpace.Read(t.Pattern.TrainRegion, null);
            var inv = (t.Pattern.Origin as CogTransform2DLinear)?.Invert();
            if (g == null || g.Shape != Settings.RoiShape.Rectangle || inv == null) return null;
            return g.Corners().Select(p => { inv.MapPoint(p.X, p.Y, out var x, out var y); return new PointD(x, y); }).ToArray();
        }
    }

    public sealed class VpFixtureNode : VisionProNode<CogFixtureTool>
    {
        public VpFixtureNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var miss = Nodes.Simulated.SimFixtureNode.PoseMissing(ctx);
            if (miss != null) return miss;
            var tool = Tool(ctx);
            tool.InputImage = img;
            // Có nối Pose (vd từ PatMax): hệ tọa độ đi theo chi tiết. Không nối: dùng phép biến đổi đặt trong editor VisionPro.
            var pose = ctx.In("pose") as ICogTransform2D;
            var linked = pose != null;
            if (linked) tool.RunParams.UnfixturedFromFixturedTransform = pose;
            ApplyLegacy(ctx, tool);
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            var res = NodeResult.Of(NodeStatus.Ok, $"Hệ tọa độ {tool.RunParams.FixturedSpaceName}" + (linked ? "" : " · biến đổi cố định"), tool.RunStatus.ProcessingTime);
            res.Outputs["img"] = tool.OutputImage;
            // Trục hệ tọa độ chi tiết: X xanh dương, Y xanh lá (ánh xạ fixtured → không gian ảnh vào)
            var t = tool.RunParams.UnfixturedFromFixturedTransform;
            if (t != null)
            {
                var len = Math.Max(20, img.Width * 0.1);
                PointD M(double x, double y) { t.MapPoint(x, y, out var u, out var v); return new PointD(u, v); }
                var o = M(0, 0);
                res.Graphics.Add(Line(GraphicColor.Info, o, M(len, 0)));
                res.Graphics.Add(Line(GraphicColor.Ok, o, M(0, len)));
                res.Graphics.Add(Cross(o.X, o.Y, GraphicColor.Info));
                res.Details.Add(new DetailLine(null, $"Gốc ({o.X:0.00}; {o.Y:0.00})" + (t is CogTransform2DLinear lt ? $" · góc {lt.Rotation * 180 / Math.PI:0.00}°" : "")));
            }
            // "Vùng gờ trái": ROI thật được vẽ trong editor của tool phía sau (theo hệ tọa độ fixture) nên không xuất ở đây.
            return res;
        }
    }

    public sealed class VpCaliperNode : VisionProNode<CogCaliperTool>
    {
        public VpCaliperNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            if (!(img is CogImage8Grey grey)) return NodeResult.Of(NodeStatus.Error, "Caliper cần ảnh xám 8-bit (thêm node Màu → xám)");
            var tool = Tool(ctx);
            tool.InputImage = grey;
            ApplyLegacy(ctx, tool);
            if (ctx.In("roi") is CogRectangleAffine roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;
            if (tool.Results == null || tool.Results.Count == 0)
                return NodeResult.Of(NodeStatus.Ng, "Không tìm thấy cạnh", tool.RunStatus.ProcessingTime);
            var r = tool.Results[0];
            var res = NodeResult.Of(NodeStatus.Ok, $"Độ rộng {r.Width:0.000}", tool.RunStatus.ProcessingTime);
            // Vạch cạnh vuông góc hướng tìm (dọc trục Y của vùng), dài bằng bề rộng vùng
            if (tool.Region is CogRectangleAffine reg)
            {
                var dx = reg.CornerYX - reg.CornerOriginX; var dy = reg.CornerYY - reg.CornerOriginY;
                var n = Math.Sqrt(dx * dx + dy * dy);
                if (n > 0) { dx = dx / n * reg.SideYLength / 2; dy = dy / n * reg.SideYLength / 2; }
                void Edge(CogCaliperEdge e) { if (e != null) res.Graphics.Add(Line(GraphicColor.Ok, new PointD(e.PositionX - dx, e.PositionY - dy), new PointD(e.PositionX + dx, e.PositionY + dy))); }
                for (var i = 0; i < tool.Results.Count && i < 50; i++) { Edge(tool.Results[i].Edge0); Edge(tool.Results[i].Edge1); }
            }
            for (var i = 0; i < tool.Results.Count && i < 20; i++)
                res.Details.Add(new DetailLine(null, $"#{i + 1}  rộng {tool.Results[i].Width:0.000} · score {tool.Results[i].Score:0.000} · ({tool.Results[i].PositionX:0.0}; {tool.Results[i].PositionY:0.0})"));
            AddOutline(res, tool.Region, grey);
            res.Outputs["width"] = r.Width; // đơn vị theo không gian đã chọn (pixel hoặc mm nếu đã hiệu chuẩn)
            res.Outputs["edges"] = Enumerable.Range(0, tool.Results.Count).Select(i => tool.Results[i].Width).ToList();
            res.Graphics.Add(Cross(r.PositionX, r.PositionY, GraphicColor.Info));
            res.Graphics.Add(Caption($"Độ rộng {r.Width:0.000}", GraphicColor.Info));
            return res;
        }
    }

    public sealed class VpBlobNode : VisionProNode<CogBlobTool>
    {
        public VpBlobNode(VisionProToolStore s, NodeType sim) : base(s, sim) { }
        protected override string DescribeMigrated(FlowNode node) => $"≤ {ParamDisplay(node, "maxCount")} blob";

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            tool.InputImage = img;
            ApplyLegacy(ctx, tool);
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            var masks = new List<OverlayGraphic>();
            tool.RunParams.InputImageMask = Vp.Mask(ctx, img, masks);
            tool.Run();
            var fail = CheckRun(tool);
            if (fail != null) return fail;

            var blobs = tool.Results?.GetBlobs();
            var list = new List<CogBlobResult>();
            if (blobs != null) for (var i = 0; i < blobs.Count; i++) list.Add(blobs[i]);
            var max = list.Count == 0 ? 0 : list.Max(b => b.Area);
            var ng = list.Count > ctx.Number("maxCount");
            var res = new NodeResult
            {
                Status = ng ? NodeStatus.Ng : NodeStatus.Ok,
                Ms = tool.RunStatus.ProcessingTime,
                Summary = list.Count == 0 ? "Không có blob" : $"{list.Count} blob · max {max:0} px",
            };
            res.Outputs["count"] = (double)list.Count;
            res.Outputs["maxArea"] = Math.Round(max);
            res.Outputs["blobs"] = list;
            foreach (var b in list.Take(200))
            {
                CogPolygon edge = null;
                try { edge = b.GetBoundary(); } catch { /* blob không có viền */ }
                res.Graphics.Add(PolygonOf(edge, img, GraphicColor.Ng) ?? Cross(b.CenterOfMassX, b.CenterOfMassY, GraphicColor.Ng));
            }
            var k = 0;
            foreach (var b in list.OrderByDescending(b => b.Area).Take(20))
                res.Details.Add(new DetailLine(null, $"#{++k}  diện tích {b.Area:0} · tâm ({b.CenterOfMassX:0.0}; {b.CenterOfMassY:0.0})"));
            AddOutline(res, tool.Region, img);
            res.Graphics.AddRange(masks);
            res.Graphics.Add(Caption(res.Summary, list.Count > 0 ? GraphicColor.Ng : GraphicColor.Ok));
            return res;
        }
    }
}
