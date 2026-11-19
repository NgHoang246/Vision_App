using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ColorExtractor;
using Cognex.VisionPro.ColorMatch;
using Cognex.VisionPro.ImageProcessing;
using Cognex.VisionPro.MultiLineFinder;
using Cognex.VisionPro.OCVMax;
using Cognex.VisionPro.PatInspect;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.VisionPro
{
    // Đợt 2: module của giao diện VisionMaster chạy bằng tool VisionPro (cùng khóa với khai báo ImageTools trong VisionApp.Flow).
    // Tool lưu trong VisionProToolStore như các node VisionPro khác (vùng ROI, mẫu đã train, màu đã học…).

    internal static class Vp
    {
        public static double Deg(double rad) => rad * 180 / Math.PI;

        /// <summary>Ảnh xám 8 bit, hoặc null kèm thông báo khi ảnh màu.</summary>
        public static CogImage8Grey Grey(ICogImage img, out NodeResult fail)
        {
            fail = img is CogImage8Grey ? null : NodeResult.Of(NodeStatus.Error, "Cần ảnh xám 8-bit — thêm module Chuyển đổi màu (→ xám) phía trước");
            return img as CogImage8Grey;
        }

        public static CogImage24PlanarColor Color(ICogImage img, out NodeResult fail)
        {
            fail = img is CogImage24PlanarColor ? null : NodeResult.Of(NodeStatus.Error, "Cần ảnh màu (camera màu / ảnh màu)");
            return img as CogImage24PlanarColor;
        }

        /// <summary>Chạy một phép xử lý ảnh (operator) trên ảnh vào bằng CogIPOneImageTool của node (giữ vùng xử lý của tool).</summary>
        public static NodeResult RunOperator(CogIPOneImageTool tool, ICogImage img, ICogIPOneImageOperator op, ICogRegion roi, string summary)
        {
            tool.InputImage = img;
            if (roi != null) tool.Region = roi;
            tool.Operators.Clear();
            tool.Operators.Add(op);
            tool.Run();
            var st = tool.RunStatus;
            if (st != null && st.Result == CogToolResultConstants.Error) return NodeResult.Of(NodeStatus.Error, "VisionPro: " + st.Message, st.ProcessingTime);
            var res = NodeResult.Of(NodeStatus.Ok, summary, st?.ProcessingTime ?? 0);
            res.Outputs["img"] = tool.OutputImage;
            return res;
        }

        /// <summary>Bảng tra 256 mức → phép biến đổi điểm ảnh (ngưỡng, cộng / nhân hằng số).</summary>
        public static CogIPOneImagePixelMap Map(Func<int, int> f)
        {
            var lut = new byte[256];
            for (var i = 0; i < 256; i++) lut[i] = (byte)Math.Max(0, Math.Min(255, f(i)));
            var m = new CogIPOneImagePixelMap();
            m.SetMap(lut);
            return m;
        }

        /// <summary>Blob được chọn: lớn nhất, hoặc gần tâm vùng nhất.</summary>
        public static CogBlobResult PickBlob(CogBlobTool tool, bool nearCenter, double minArea)
        {
            var blobs = tool.Results?.GetBlobs();
            if (blobs == null || blobs.Count == 0) return null;
            var list = Enumerable.Range(0, blobs.Count).Select(i => blobs[i]).Where(b => b.Area >= minArea).ToList();
            if (list.Count == 0) return null;
            // Blob chạm mép ảnh / mép vùng tìm thường là nền bị cắt, không phải vật: bỏ qua nếu còn blob khác
            var inner = list.Where(b => !TouchesBorder(b, tool)).ToList();
            if (inner.Count > 0) list = inner;
            if (!nearCenter) return list.OrderByDescending(b => b.Area).First();
            double cx, cy;
            if (tool.Region is CogRectangleAffine r) { cx = r.CenterX; cy = r.CenterY; }
            else if (tool.Region is CogRectangle rr) { cx = rr.X + rr.Width / 2; cy = rr.Y + rr.Height / 2; }
            else if (tool.Region is CogCircle c) { cx = c.CenterX; cy = c.CenterY; }
            else { cx = tool.InputImage.Width / 2.0; cy = tool.InputImage.Height / 2.0; }
            return list.OrderBy(b => (b.CenterOfMassX - cx) * (b.CenterOfMassX - cx) + (b.CenterOfMassY - cy) * (b.CenterOfMassY - cy)).First();
        }

        private static bool TouchesBorder(CogBlobResult b, CogBlobTool tool)
        {
            var img = tool.InputImage;
            if (img == null) return false;
            var space = new CogSpace(img);
            PointD[] box;
            try { box = Corners(b.GetBoundingBox(CogBlobAxisConstants.PixelAlignedNoExclude)).Select(p => space.ToPixel(p.X, p.Y)).ToArray(); }
            catch { return false; }
            double x0 = 0, y0 = 0, x1 = img.Width, y1 = img.Height;
            var roi = CogSpace.Read(tool.Region, img);
            if (roi != null && roi.Shape != Settings.RoiShape.Whole)
            {
                var k = roi.Corners();
                x0 = Math.Max(x0, k.Min(p => p.X)); y0 = Math.Max(y0, k.Min(p => p.Y));
                x1 = Math.Min(x1, k.Max(p => p.X)); y1 = Math.Min(y1, k.Max(p => p.Y));
            }
            const double m = 2;
            return box.Any(p => p.X <= x0 + m || p.Y <= y0 + m || p.X >= x1 - m || p.Y >= y1 - m);
        }

        /// <summary>
        /// Chữ nhật diện tích nhỏ nhất bao các điểm (bao lồi + xoay theo từng cạnh bao lồi). Góc theo thứ tự gốc, X, đối diện, Y
        /// như <see cref="Corners(CogRectangleAffine)"/>. Khác hộp theo trục quán tính: không xoay lệch khi vật không đối xứng.
        /// </summary>
        public static (PointD[] Corners, double CX, double CY, double W, double H, double Angle) MinAreaRect(IList<PointD> pts)
        {
            var hull = Hull(pts);
            if (hull.Count < 3)
            {
                double minX = pts.Min(p => p.X), maxX = pts.Max(p => p.X), minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
                return (new[] { new PointD(minX, minY), new PointD(maxX, minY), new PointD(maxX, maxY), new PointD(minX, maxY) },
                    (minX + maxX) / 2, (minY + maxY) / 2, maxX - minX, maxY - minY, 0);
            }
            double best = double.MaxValue, bAng = 0, bU0 = 0, bU1 = 0, bV0 = 0, bV1 = 0;
            for (var i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var c = hull[(i + 1) % hull.Count];
                var ang = Math.Atan2(c.Y - a.Y, c.X - a.X);
                double cos = Math.Cos(ang), sin = Math.Sin(ang);
                double u0 = double.MaxValue, u1 = double.MinValue, v0 = double.MaxValue, v1 = double.MinValue;
                foreach (var p in hull)
                {
                    var u = p.X * cos + p.Y * sin; var v = -p.X * sin + p.Y * cos;
                    u0 = Math.Min(u0, u); u1 = Math.Max(u1, u); v0 = Math.Min(v0, v); v1 = Math.Max(v1, v);
                }
                var area = (u1 - u0) * (v1 - v0);
                if (area < best) { best = area; bAng = ang; bU0 = u0; bU1 = u1; bV0 = v0; bV1 = v1; }
            }
            double co = Math.Cos(bAng), si = Math.Sin(bAng);
            PointD P(double u, double v) => new PointD(u * co - v * si, u * si + v * co);
            var k = new[] { P(bU0, bV0), P(bU1, bV0), P(bU1, bV1), P(bU0, bV1) };
            var cen = P((bU0 + bU1) / 2, (bV0 + bV1) / 2);
            double w = bU1 - bU0, h = bV1 - bV0;
            // Đưa góc về (-45°; 45°]: cạnh X là cạnh gần nằm ngang. Xoay hệ 90° = đổi W / H và xoay vòng thứ tự góc.
            while (bAng > Math.PI / 4) { bAng -= Math.PI / 2; k = new[] { k[3], k[0], k[1], k[2] }; var s = w; w = h; h = s; }
            while (bAng <= -Math.PI / 4) { bAng += Math.PI / 2; k = new[] { k[1], k[2], k[3], k[0] }; var s = w; w = h; h = s; }
            return (k, cen.X, cen.Y, w, h, bAng);
        }

        /// <summary>
        /// 4 góc của tứ giác bất kỳ (hình thang, bình hành, tứ giác lệch) từ viền blob: bao lồi → bỏ dần đỉnh ít ảnh hưởng nhất tới
        /// diện tích tới khi còn 4 đỉnh → khớp đường thẳng từng cạnh (bỏ vùng gần góc) và lấy giao điểm các cạnh kề (dưới pixel).
        /// Thứ tự: bắt đầu từ góc gần trên-trái nhất, đi theo chiều bao lồi. null nếu không đủ điểm.
        /// </summary>
        public static PointD[] Quadrilateral(IList<PointD> pts)
        {
            var q = Hull(pts);
            if (q.Count < 4) return null;
            double Tri(PointD a, PointD b, PointD c) => Math.Abs((b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X));
            while (q.Count > 4)
            {
                var k = 0; var best = double.MaxValue;
                for (var i = 0; i < q.Count; i++) { var a = Tri(q[(i + q.Count - 1) % q.Count], q[i], q[(i + 1) % q.Count]); if (a < best) { best = a; k = i; } }
                q.RemoveAt(k);
            }
            // Khớp từng cạnh bằng điểm viền nằm gần cạnh thô (cách < 3 px, trong đoạn 15–85 %)
            var lines = new (double X, double Y, double DX, double DY)?[4];
            for (var i = 0; i < 4; i++)
            {
                PointD a = q[i], b = q[(i + 1) % 4];
                double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-9) return null;
                dx /= len; dy /= len;
                var sel = pts.Where(p => { double u = (p.X - a.X) * dx + (p.Y - a.Y) * dy, v = -(p.X - a.X) * dy + (p.Y - a.Y) * dx; return Math.Abs(v) < 3 && u > 0.15 * len && u < 0.85 * len; }).ToList();
                if (sel.Count < 5) continue;
                double mx = sel.Average(p => p.X), my = sel.Average(p => p.Y), sxx = 0, sxy = 0, syy = 0;
                foreach (var p in sel) { sxx += (p.X - mx) * (p.X - mx); sxy += (p.X - mx) * (p.Y - my); syy += (p.Y - my) * (p.Y - my); }
                var th = 0.5 * Math.Atan2(2 * sxy, sxx - syy);
                lines[i] = (mx, my, Math.Cos(th), Math.Sin(th));
            }
            var c = new PointD[4];
            for (var i = 0; i < 4; i++)
            {
                var l1 = lines[(i + 3) % 4]; var l2 = lines[i];   // góc i = giao cạnh trước và cạnh sau nó
                c[i] = q[i];
                if (l1 == null || l2 == null) continue;
                var A = l1.Value; var B = l2.Value;
                var den = A.DX * B.DY - A.DY * B.DX;
                if (Math.Abs(den) < 1e-6) continue;
                var t = ((B.X - A.X) * B.DY - (B.Y - A.Y) * B.DX) / den;
                var p = new PointD(A.X + t * A.DX, A.Y + t * A.DY);
                if (Math.Abs(p.X - q[i].X) + Math.Abs(p.Y - q[i].Y) < 20) c[i] = p;   // giao điểm hợp lý mới nhận
            }
            var s = Enumerable.Range(0, 4).OrderBy(i => c[i].X + c[i].Y).First();
            return Enumerable.Range(0, 4).Select(i => c[(s + i) % 4]).ToArray();
        }

        /// <summary>Bao lồi (monotone chain), ngược chiều kim đồng hồ.</summary>
        private static List<PointD> Hull(IList<PointD> pts)
        {
            var p = pts.Distinct().OrderBy(q => q.X).ThenBy(q => q.Y).ToList();
            if (p.Count < 3) return p;
            double Cr(PointD o, PointD a, PointD b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);
            var h = new PointD[2 * p.Count]; var k = 0;
            foreach (var q in p) { while (k >= 2 && Cr(h[k - 2], h[k - 1], q) <= 0) k--; h[k++] = q; }
            for (int i = p.Count - 2, t = k + 1; i >= 0; i--) { while (k >= t && Cr(h[k - 2], h[k - 1], p[i]) <= 0) k--; h[k++] = p[i]; }
            return h.Take(k - 1).ToList();
        }

        public static PointD[] Corners(CogRectangleAffine r) => new[]
        {
            new PointD(r.CornerOriginX, r.CornerOriginY), new PointD(r.CornerXX, r.CornerXY),
            new PointD(r.CornerOppositeX, r.CornerOppositeY), new PointD(r.CornerYX, r.CornerYY),
        };

        public static List<PointD> Boundary(CogBlobResult b)
        {
            CogPolygon p = null;
            try { p = b.GetBoundary(); } catch { }
            if (p == null) return new List<PointD>();
            return Enumerable.Range(0, p.NumVertices).Select(i => new PointD(p.GetVertexX(i), p.GetVertexY(i))).ToList();
        }

        /// <summary>
        /// Vùng loại trừ của node (tham số "mask") → ảnh mặt nạ VisionPro cùng cỡ ảnh vào (0 = không xét, 255 = xét); null nếu không có.
        /// Kèm viền các vùng loại trừ để vẽ lên ảnh.
        /// </summary>
        public static CogImage8Grey Mask(NodeContext ctx, ICogImage img, ICollection<OverlayGraphic> outlines)
        {
            var polys = Settings.MaskList.Read(ctx.Node);
            if (polys.Count == 0 || img == null) return null;
            int w = img.Width, h = img.Height;
            var bytes = Settings.MaskList.Rasterize(w, h, polys);
            var m = new CogImage8Grey(w, h);
            var mm = m.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, w, h);
            for (var y = 0; y < h; y++) Marshal.Copy(bytes, y * w, mm.Scan0 + y * mm.Stride, w);
            foreach (var p in polys)
                outlines?.Add(new OverlayGraphic
                {
                    Kind = GraphicKind.Polygon, Color = GraphicColor.Ng, Dashed = true, Pixel = true,
                    Points = Enumerable.Range(0, p.Length / 2).Select(i => new PointD(p[2 * i], p[2 * i + 1])).ToList(),
                });
            return m;
        }

        /// <summary>Nối ngang / dọc hai ảnh xám (sao chép từng hàng điểm ảnh).</summary>
        public static CogImage8Grey Concat(CogImage8Grey a, CogImage8Grey b, bool horizontal)
        {
            int w = horizontal ? a.Width + b.Width : Math.Max(a.Width, b.Width), h = horizontal ? Math.Max(a.Height, b.Height) : a.Height + b.Height;
            var dst = new CogImage8Grey(w, h);
            var dm = dst.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, w, h);
            {
                void Copy(CogImage8Grey src, int ox, int oy)
                {
                    var sm = src.Get8GreyPixelMemory(CogImageDataModeConstants.Read, 0, 0, src.Width, src.Height);
                    {
                        var row = new byte[src.Width];
                        for (var y = 0; y < src.Height; y++)
                        {
                            Marshal.Copy(sm.Scan0 + y * sm.Stride, row, 0, src.Width);
                            Marshal.Copy(row, 0, dm.Scan0 + (y + oy) * dm.Stride + ox, src.Width);
                        }
                    }
                }
                Copy(a, 0, 0);
                Copy(b, horizontal ? a.Width : 0, horizontal ? 0 : a.Height);
            }
            return dst;
        }
    }

    // ================= Định vị =================

    /// <summary>Tìm hình chữ nhật: blob lớn nhất (hoặc gần tâm vùng) → khung bao theo trục chính (góc xoay).</summary>
    public sealed class VpRectNode : VisionProNode<CogBlobTool>
    {
        public VpRectNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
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
            var fail = CheckRun(tool); if (fail != null) return fail;
            var b = Vp.PickBlob(tool, ctx.Text("pick") != "Lớn nhất", ctx.Number("minArea"));
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            AddOutline(res, tool.Region, img);
            res.Graphics.AddRange(masks);
            var edge = b == null ? null : Vp.Boundary(b);
            res.Outputs["found"] = b != null && edge.Count >= 3;
            if (b == null || edge.Count < 3) { res.Status = NodeStatus.Ng; res.Summary = "Không tìm thấy đối tượng"; return res; }
            var box = Vp.MinAreaRect(edge);
            var ang = Vp.Deg(box.Angle);
            res.Status = NodeStatus.Ok;
            res.Summary = $"Tâm ({box.CX:0.0}; {box.CY:0.0}) · {box.W:0.0} × {box.H:0.0} · {ang:0.00}°";
            res.Outputs["rect"] = new RectG(box.CX, box.CY, box.W, box.H, box.Angle);
            res.Outputs["center"] = new PointG(box.CX, box.CY);
            res.Outputs["w"] = box.W; res.Outputs["h"] = box.H; res.Outputs["ang"] = ang;
            res.Graphics.Add(Poly(GraphicColor.Ok, box.Corners));
            res.Graphics.Add(Cross(box.CX, box.CY, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tìm tứ giác: blob lớn nhất → 4 góc thật trên biên (điểm biên gần 4 góc khung bao nhất).</summary>
    public sealed class VpQuadNode : VisionProNode<CogBlobTool>
    {
        public VpQuadNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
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
            var fail = CheckRun(tool); if (fail != null) return fail;
            var b = Vp.PickBlob(tool, false, ctx.Number("minArea"));
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            AddOutline(res, tool.Region, img);
            res.Graphics.AddRange(masks);
            res.Outputs["found"] = b != null;
            var edge = b == null ? null : Vp.Boundary(b);
            if (b == null || edge.Count < 4) { res.Status = NodeStatus.Ng; res.Summary = "Không tìm thấy đối tượng"; return res; }
            // Góc tứ giác thật (không phải góc hộp chữ nhật bao ngoài: sai với hình thang / bình hành)
            var corners = Vp.Quadrilateral(edge);
            if (corners == null) { res.Status = NodeStatus.Ng; res.Summary = "Không tìm thấy đối tượng"; return res; }
            for (var i = 0; i < 4; i++) res.Outputs["p" + (i + 1)] = new PointG(corners[i].X, corners[i].Y);
            res.Outputs["area"] = b.Area;
            res.Status = NodeStatus.Ok;
            res.Summary = "4 góc: " + string.Join(" ", corners.Select(c => $"({c.X:0};{c.Y:0})"));
            res.Graphics.Add(Poly(GraphicColor.Ok, corners));
            foreach (var c in corners) res.Graphics.Add(Cross(c.X, c.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tìm đỉnh: điểm biên xa nhất theo hướng chọn (đỉnh nhô lên / mép thấp nhất…) của blob lớn nhất.</summary>
    public sealed class VpPeakNode : VisionProNode<CogBlobTool>
    {
        public VpPeakNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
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
            var fail = CheckRun(tool); if (fail != null) return fail;
            var b = Vp.PickBlob(tool, false, ctx.Number("minArea"));
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            AddOutline(res, tool.Region, img);
            res.Graphics.AddRange(masks);
            var edge = b == null ? new List<PointD>() : Vp.Boundary(b);
            res.Outputs["found"] = edge.Count > 0;
            if (edge.Count == 0) { res.Status = NodeStatus.Ng; res.Summary = "Không tìm thấy đối tượng"; return res; }
            var dir = ctx.Text("dir");
            var p = dir == ImageTools.DirDown ? edge.OrderByDescending(q => q.Y).First()
                  : dir == ImageTools.DirLeft ? edge.OrderBy(q => q.X).First()
                  : dir == ImageTools.DirRight ? edge.OrderByDescending(q => q.X).First()
                  : edge.OrderBy(q => q.Y).First();
            res.Status = NodeStatus.Ok;
            res.Summary = $"Đỉnh ({p.X:0.0}; {p.Y:0.0})";
            res.Outputs["pt"] = new PointG(p.X, p.Y); res.Outputs["x"] = p.X; res.Outputs["y"] = p.Y;
            res.Graphics.Add(Poly(GraphicColor.Info, edge.Where((_, i) => i % Math.Max(1, edge.Count / 400) == 0).ToArray()));
            res.Graphics.Add(Cross(p.X, p.Y, GraphicColor.Ok));
            return res;
        }
    }

    /// <summary>Tìm nhiều đường thẳng trong vùng (CogMultiLineFinderTool).</summary>
    public sealed class VpMultiLineNode : VisionProNode<CogMultiLineFinderTool>
    {
        public VpMultiLineNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            var grey = Vp.Grey(img, out var bad); if (img == null) return NeedRealImage(); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = grey;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var lines = new List<LineG>();
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            var rs = tool.Results;
            for (var i = 0; rs != null && i < rs.Count; i++)
            {
                var seg = rs[i].FoundLine;
                if (seg == null) continue;
                var l = new LineG((seg.StartX + seg.EndX) / 2, (seg.StartY + seg.EndY) / 2, Math.Atan2(seg.EndY - seg.StartY, seg.EndX - seg.StartX));
                lines.Add(l);
                res.Graphics.Add(Line(GraphicColor.Ok, new PointD(seg.StartX, seg.StartY), new PointD(seg.EndX, seg.EndY)));
                res.Details.Add(new DetailLine(null, $"#{lines.Count}  ({l.X:0.0}; {l.Y:0.0}) góc {l.AngleDeg:0.00}° · RMS {rs[i].RMSError:0.00}"));
            }
            AddOutline(res, tool.Region, grey);
            var min = ctx.Number("minCount");
            res.Status = min > 0 && lines.Count < min ? NodeStatus.Ng : NodeStatus.Ok;
            res.Summary = $"{lines.Count} đường";
            if (lines.Count > 0) res.Outputs["line"] = lines[0];
            if (lines.Count > 1) res.Outputs["line2"] = lines[1];
            res.Outputs["lines"] = lines; res.Outputs["count"] = (double)lines.Count;
            return res;
        }
    }

    // ================= Hiệu chuẩn =================

    /// <summary>
    /// Hiệu chuẩn bàn cờ (tuyến tính) / hiệu chuẩn méo (phối cảnh + méo xuyên tâm): CogCalibCheckerboardTool. Bấm "Hiệu chuẩn"
    /// trong hộp tham số với ảnh bàn cờ đang xem; sau đó mỗi lần chạy, ảnh ra mang hệ tọa độ mm và cổng Hiệu chuẩn đổi điểm px → mm.
    /// </summary>
    public sealed class VpCheckerboardNode : VisionProNode<CogCalibCheckerboardTool>
    {
        private readonly bool _warp;
        public VpCheckerboardNode(VisionProToolStore s, NodeType spec, bool warp) : base(s, spec) { _warp = warp; }

        /// <summary>Đặt chế độ + cỡ ô, hiệu chuẩn bằng ảnh <paramref name="img"/> (thao tác "Hiệu chuẩn" của hộp tham số).</summary>
        public static string Calibrate(CogCalibCheckerboardTool tool, ICogImage img, double tile, bool warp)
        {
            if (img == null) return "Chưa có ảnh bàn cờ — chạy module phía trước trước";
            if (!(img is CogImage8Grey grey)) return "Hiệu chuẩn bàn cờ cần ảnh xám 8-bit";
            var c = tool.Calibration;
            c.ComputationMode = warp ? CogCalibFixComputationModeConstants.PerspectiveAndRadialWarp : CogCalibFixComputationModeConstants.Linear;
            if (tile > 0) { c.PhysicalTileSizeX = tile; c.PhysicalTileSizeY = tile; }
            c.CalibrationImage = grey;
            var note = "";
            try { c.Calibrate(); }
            catch (Cognex.VisionPro.Exceptions.CogCalibFixNoFiducialException)
            {
                // Bàn cờ thường (không có dấu fiducial Cognex): hiệu chuẩn không fiducial, gốc / hướng trục do VisionPro chọn theo lưới
                c.FiducialMark = CogCalibCheckerboardFiducialConstants.None;
                try { c.Calibrate(); note = " · bàn cờ không có dấu fiducial (gốc tọa độ theo lưới)"; }
                catch (Exception ex) { return "Không hiệu chuẩn được: không thấy đủ ô bàn cờ (" + ex.Message.Split('\n')[0].Trim() + ")"; }
            }
            catch (Exception ex) { return "Không hiệu chuẩn được: không thấy đủ ô bàn cờ (" + ex.Message.Split('\n')[0].Trim() + ")"; }
            return c.Calibrated ? $"Đã hiệu chuẩn · {c.NumPoints} điểm · sai số {c.ComputedRMSError:0.0000} mm{note}" : "Không hiệu chuẩn được (không thấy đủ ô bàn cờ)";
        }

        /// <summary>Phép px → mm gần đúng (affine bình phương tối thiểu trên các điểm lưới) cho module tính toán của app.</summary>
        public static CalibG ToCalib(CogCalibCheckerboard c)
        {
            if (c.ComputationMode != CogCalibFixComputationModeConstants.Linear && c.CalibrationImage != null)
            {
                // Hiệu chuẩn méo: lấy mẫu phép đổi đầy đủ của VisionPro (pixel → mm) để module tính toán của app cũng hết méo
                var t = c.GetComputedUncalibratedFromCalibratedTransform().InvertBase();
                var w = CalibG.FromMapping((x, y) => { t.MapPoint(x, y, out var mx, out var my); return new PointG(mx, my); },
                    c.CalibrationImage.Width, c.CalibrationImage.Height);
                w.Note = "Bàn cờ · có hiệu chỉnh méo"; w.Rms = c.ComputedRMSError;
                return w;
            }
            var pts = new List<(double, double, double, double)>();
            for (var i = 0; i < c.NumPoints; i++)
                pts.Add((c.GetUncalibratedPointX(i), c.GetUncalibratedPointY(i), c.GetRawCalibratedPointX(i), c.GetRawCalibratedPointY(i)));
            var g = CalibG.FitAffine(pts);
            g.Note = "Bàn cờ"; g.Rms = c.ComputedRMSError;
            return g;
        }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img"));
            if (img == null) return NeedRealImage();
            var tool = Tool(ctx);
            if (!tool.Calibration.Calibrated) return NodeResult.Of(NodeStatus.Error, "Chưa hiệu chuẩn: đặt ảnh bàn cờ rồi bấm \"Hiệu chuẩn\" trong hộp tham số");
            tool.InputImage = img;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            CalibG cal;
            try { cal = ToCalib(tool.Calibration); } catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, ex.Message); }
            var res = NodeResult.Of(NodeStatus.Ok, $"{cal.Scale:0.#####} mm/px · sai số {tool.Calibration.ComputedRMSError:0.0000} mm" + (_warp ? " · có hiệu chỉnh méo" : ""), tool.RunStatus.ProcessingTime);
            res.Outputs["img"] = tool.OutputImage; res.Outputs["cal"] = cal; res.Outputs["scale"] = cal.Scale; res.Outputs["rms"] = tool.Calibration.ComputedRMSError;
            return res;
        }
    }

    // ================= Xử lý ảnh =================

    public sealed class VpCombineNode : VisionProNode<CogIPOneImageTool>
    {
        public VpCombineNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var a = Vp.Grey(Image(ctx.In("img")), out var badA); var b = Vp.Grey(Image(ctx.In("img2")), out var badB);
            if (Image(ctx.In("img")) == null || Image(ctx.In("img2")) == null) return NeedRealImage();
            if (badA != null) return badA; if (badB != null) return badB;
            var h = ctx.Text("mode").StartsWith("Ngang");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var o = Vp.Concat(a, b, h);
            var res = NodeResult.Of(NodeStatus.Ok, $"{o.Width}×{o.Height} ({(h ? "ngang" : "dọc")})", sw.Elapsed.TotalMilliseconds);
            res.Outputs["img"] = o;
            return res;
        }
    }

    public sealed class VpMorphNode : VisionProNode<CogIPOneImageTool>
    {
        public VpMorphNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var op = ctx.Text("op");
            var m = new CogIPOneImageGreyMorphologyNxM
            {
                KernelWidth = Math.Max(1, (int)ctx.Number("w")) | 1, KernelHeight = Math.Max(1, (int)ctx.Number("h")) | 1,
                Operation = op == ImageTools.MorphDilate ? CogIPOneImageMorphologyOperationConstants.Dilate
                          : op == ImageTools.MorphOpen ? CogIPOneImageMorphologyOperationConstants.Open
                          : op == ImageTools.MorphClose ? CogIPOneImageMorphologyOperationConstants.Close
                          : op == ImageTools.MorphGrad ? CogIPOneImageMorphologyOperationConstants.DilateMinusErode
                          : op == ImageTools.MorphTopWhite ? CogIPOneImageMorphologyOperationConstants.OriginalMinusOpen
                          : op == ImageTools.MorphTopBlack ? CogIPOneImageMorphologyOperationConstants.CloseMinusOriginal
                          : CogIPOneImageMorphologyOperationConstants.Erode,
            };
            return Vp.RunOperator(Tool(ctx), img, m, ctx.In("roi") as ICogRegion, $"{op} {m.KernelWidth}×{m.KernelHeight}");
        }
    }

    public sealed class VpBinaryNode : VisionProNode<CogIPOneImageTool>
    {
        public VpBinaryNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            int lo = (int)ctx.Number("lo"), hi = (int)ctx.Number("hi"); var inv = ctx.Text("invert") == "Có";
            var res = Vp.RunOperator(Tool(ctx), grey, Vp.Map(v => (v >= lo && v <= hi) != inv ? 255 : 0), ctx.In("roi") as ICogRegion, $"Ngưỡng [{lo}; {hi}]" + (inv ? " · đảo" : ""));
            if (res.Output("img") is CogImage8Grey o)
            {
                var hist = new CogHistogramTool { InputImage = o };
                hist.Run();
                var white = hist.Result != null && hist.Result.NumSamples > 0 ? hist.Result.GetHistogram()[255] * 100.0 / hist.Result.NumSamples : 0;
                res.Outputs["white"] = Math.Round(white, 2);
                res.Summary += $" · trắng {white:0.0}%";
            }
            return res;
        }
    }

    public sealed class VpComputeNode : VisionProNode<CogIPOneImageTool>
    {
        public VpComputeNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var a = Image(ctx.In("img")); if (a == null) return NeedRealImage();
            var op = ctx.Text("op"); var k = ctx.Number("k");
            if (op == ImageTools.CmpAddK) return Vp.RunOperator(Tool(ctx), a, Vp.Map(v => (int)Math.Round(v + k)), null, $"A + {k}");
            if (op == ImageTools.CmpMulK) return Vp.RunOperator(Tool(ctx), a, Vp.Map(v => (int)Math.Round(v * k)), null, $"A × {k}");
            var b = Image(ctx.In("img2"));
            if (b == null) return NodeResult.Of(NodeStatus.Error, $"Phép {op} cần nối Ảnh B");
            ICogTool t; ICogImage outImg;
            if (op == ImageTools.CmpAdd) { var x = new CogIPTwoImageAddTool { InputImageA = a, InputImageB = b }; x.Run(); t = x; outImg = x.OutputImage; }
            else if (op == ImageTools.CmpMin || op == ImageTools.CmpMax)
            {
                var x = new CogIPTwoImageMinMaxTool { InputImageA = a, InputImageB = b };
                x.RunParams.Operation = op == ImageTools.CmpMin ? CogIPTwoImageMinMaxOperationConstants.Min : CogIPTwoImageMinMaxOperationConstants.Max;
                x.Run(); t = x; outImg = x.OutputImage;
            }
            else
            {
                var x = new CogIPTwoImageSubtractTool { InputImageA = a, InputImageB = b };
                x.RunParams.OverflowMode = op == ImageTools.CmpAbs ? CogIPTwoImageSubtractOverflowModeConstants.Absolute : CogIPTwoImageSubtractOverflowModeConstants.Bounded;
                x.Run(); t = x; outImg = x.OutputImage;
            }
            var fail = CheckRun(t); if (fail != null) return fail;
            var res = NodeResult.Of(NodeStatus.Ok, op, t.RunStatus.ProcessingTime);
            res.Outputs["img"] = outImg;
            return res;
        }
    }

    public sealed class VpShadeNode : VisionProNode<CogIPOneImageTool>
    {
        public VpShadeNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var k = Math.Max(3, (int)ctx.Number("k")) | 1;
            return Vp.RunOperator(Tool(ctx), img, new CogIPOneImageHighPassFilter { KernelWidth = k, KernelHeight = k }, ctx.In("roi") as ICogRegion, $"Lọc nền {k}×{k}");
        }
    }

    public sealed class VpNormalizeNode : VisionProNode<CogIPOneImageTool>
    {
        public VpNormalizeNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            return Vp.RunOperator(Tool(ctx), img, new CogIPOneImageEqualize(), ctx.In("roi") as ICogRegion, "Cân bằng histogram");
        }
    }

    public sealed class VpClarityNode : VisionProNode<CogImageSharpnessTool>
    {
        public VpClarityNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            var mode = ctx.Text("mode");
            tool.RunParams.Mode = mode == "Band-pass" ? CogImageSharpnessModeConstants.BandPass
                                : mode == "Tự tương quan" ? CogImageSharpnessModeConstants.AutoCorrelation
                                : mode == "Chênh lệch tuyệt đối" ? CogImageSharpnessModeConstants.AbsDiff
                                : CogImageSharpnessModeConstants.GradientEnergy;
            tool.InputImage = grey;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var min = ctx.Number("min");
            var res = NodeResult.Of(min > 0 && tool.Score < min ? NodeStatus.Ng : NodeStatus.Ok, $"Độ nét {tool.Score:0.0000}", tool.RunStatus.ProcessingTime);
            res.Outputs["score"] = tool.Score;
            AddOutline(res, tool.Region, grey);
            return res;
        }
    }

    // ================= Xử lý màu =================

    public sealed class VpColorExtractNode : VisionProNode<CogColorExtractorTool>
    {
        public VpColorExtractNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var col = Vp.Color(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = col;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var r = tool.Results?.OverallResult;
            var count = r != null && r.PixelCountValid ? r.PixelCount : 0;
            double min = ctx.Number("minCount"), max = ctx.Number("maxCount");
            var ng = (min > 0 && count < min) || (max > 0 && count > max);
            var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, $"{count} điểm màu", tool.RunStatus.ProcessingTime);
            res.Outputs["count"] = (double)count;
            if (r?.GreyscaleImage != null) res.Outputs["img"] = r.GreyscaleImage;
            AddOutline(res, tool.Region, col);
            return res;
        }
    }

    /// <summary>Đo màu trung bình R, G, B trong vùng (histogram từng kênh màu), so với màu chuẩn nếu có.</summary>
    public sealed class VpColorMeasureNode : VisionProNode<CogHistogramTool>
    {
        public VpColorMeasureNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var col = Vp.Color(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var mean = new double[3];
            var planes = new[] { CogImagePlaneConstants.Red, CogImagePlaneConstants.Green, CogImagePlaneConstants.Blue };
            for (var i = 0; i < 3; i++)
            {
                tool.InputImage = col.GetPlane(planes[i]);
                tool.Run();
                var fail = CheckRun(tool); if (fail != null) return fail;
                mean[i] = tool.Result.Mean;
            }
            var res = new NodeResult { Status = NodeStatus.Ok, Ms = sw.Elapsed.TotalMilliseconds, Summary = $"R {mean[0]:0.0} · G {mean[1]:0.0} · B {mean[2]:0.0}" };
            res.Outputs["r"] = mean[0]; res.Outputs["g"] = mean[1]; res.Outputs["b"] = mean[2];
            double rr = ctx.Number("refR"), rg = ctx.Number("refG"), rb = ctx.Number("refB");
            if (rr >= 0 && rg >= 0 && rb >= 0)
            {
                var d = Math.Sqrt((mean[0] - rr) * (mean[0] - rr) + (mean[1] - rg) * (mean[1] - rg) + (mean[2] - rb) * (mean[2] - rb));
                res.Outputs["dist"] = d;
                res.Summary += $" · lệch {d:0.0}";
                var tol = ctx.Number("tol");
                if (tol > 0 && d > tol) res.Status = NodeStatus.Ng;
            }
            AddOutline(res, tool.Region, col);
            return res;
        }
    }

    public sealed class VpColorMatchNode : VisionProNode<CogColorMatchTool>
    {
        public VpColorMatchNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var col = Vp.Color(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = col;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var best = tool.Result?.ResultOfBestMatch;
            if (best == null) return NodeResult.Of(NodeStatus.Error, "Chưa có màu mẫu — thêm màu bằng \"Nâng cao…\"", tool.RunStatus.ProcessingTime);
            var name = best.Color?.GetType().GetProperty("Name")?.GetValue(best.Color) as string ?? best.Color?.ToString() ?? "?";
            var expect = ctx.Text("expect").Trim();
            var ng = best.MatchScore < ctx.Number("minScore") || (expect.Length > 0 && !string.Equals(expect, name, StringComparison.OrdinalIgnoreCase));
            var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, $"{name} · {best.MatchScore:0.000}", tool.RunStatus.ProcessingTime);
            res.Outputs["name"] = name; res.Outputs["score"] = best.MatchScore;
            AddOutline(res, tool.Region, col);
            return res;
        }
    }

    // ================= Phát hiện lỗi =================

    public sealed class VpOcvNode : VisionProNode<CogOCVMaxTool>
    {
        public VpOcvNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = grey;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var r = tool.Result;
            if (r == null) return NodeResult.Of(NodeStatus.Error, "Chưa có mẫu chữ — train bằng \"Nâng cao…\"", tool.RunStatus.ProcessingTime);
            var pass = r.Verified && r.VerificationScore >= ctx.Number("minScore");
            var res = NodeResult.Of(pass ? NodeStatus.Ok : NodeStatus.Ng, (pass ? "Đạt" : "Không đạt") + $" · {r.VerificationScore:0.000}", tool.RunStatus.ProcessingTime);
            res.Outputs["pass"] = pass; res.Outputs["score"] = r.VerificationScore;
            AddOutline(res, tool.Region, grey);
            return res;
        }
    }

    /// <summary>Lỗi cạnh cung: tìm đường tròn (CogFindCircleTool) rồi đếm điểm cạnh lệch khỏi đường tròn quá dung sai (mẻ, lồi).</summary>
    public sealed class VpArcDefectNode : VisionProNode<CogFindCircleTool>
    {
        public VpArcDefectNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = grey;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var rs = tool.Results;
            var c = rs?.GetCircle();
            if (c == null) return NodeResult.Of(NodeStatus.Ng, "Không tìm được đường tròn", tool.RunStatus.ProcessingTime);
            double tol = ctx.Number("tol"), maxDev = 0; var bads = 0;
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            for (var i = 0; i < rs.Count; i++)
            {
                if (!rs[i].Found) continue;
                var d = Math.Abs(rs[i].DistanceToCircle);
                maxDev = Math.Max(maxDev, d);
                if (d > tol) { bads++; res.Graphics.Add(Cross(rs[i].X, rs[i].Y, GraphicColor.Ng)); }
            }
            res.Graphics.Insert(0, new OverlayGraphic { Kind = GraphicKind.Polygon, Color = GraphicColor.Ok, Points = Nodes.Simulated.SimFindCircleNode.Ring(new PointD(c.CenterX, c.CenterY), c.Radius) });
            res.Status = bads > ctx.Number("maxCount") ? NodeStatus.Ng : NodeStatus.Ok;
            res.Summary = $"{bads} điểm lỗi · lệch lớn nhất {maxDev:0.00}";
            res.Outputs["count"] = (double)bads; res.Outputs["maxDev"] = maxDev; res.Outputs["circle"] = new CircleG(c.CenterX, c.CenterY, c.Radius);
            return res;
        }
    }

    /// <summary>Lỗi cạnh thẳng: tìm đường thẳng (CogFindLineTool) rồi đếm điểm cạnh lệch khỏi đường quá dung sai.</summary>
    public sealed class VpLineDefectNode : VisionProNode<CogFindLineTool>
    {
        public VpLineDefectNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = grey;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var rs = tool.Results;
            var l = rs?.GetLine();
            if (l == null) return NodeResult.Of(NodeStatus.Ng, "Không tìm được đường thẳng", tool.RunStatus.ProcessingTime);
            double tol = ctx.Number("tol"), maxDev = 0; var bads = 0;
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime };
            for (var i = 0; i < rs.Count; i++)
            {
                if (!rs[i].Found) continue;
                var d = Math.Abs(rs[i].DistanceToLine);
                maxDev = Math.Max(maxDev, d);
                if (d > tol) { bads++; res.Graphics.Add(Cross(rs[i].X, rs[i].Y, GraphicColor.Ng)); }
            }
            var seg = rs.GetLineSegment();
            if (seg != null) res.Graphics.Insert(0, Line(GraphicColor.Ok, new PointD(seg.StartX, seg.StartY), new PointD(seg.EndX, seg.EndY)));
            res.Status = bads > ctx.Number("maxCount") ? NodeStatus.Ng : NodeStatus.Ok;
            res.Summary = $"{bads} điểm lỗi · lệch lớn nhất {maxDev:0.00}";
            res.Outputs["count"] = (double)bads; res.Outputs["maxDev"] = maxDev; res.Outputs["line"] = new LineG(l.X, l.Y, l.Rotation);
            return res;
        }
    }

    /// <summary>
    /// Tương phản lỗi: so ảnh với ảnh mẫu tốt (CogPatInspectTool, căn theo Pose nếu nối) → ảnh sai khác → vùng sai khác vượt ngưỡng
    /// là lỗi (vết bẩn, xước, thiếu in). Lấy ảnh mẫu bằng "Lấy mẫu chuẩn" trong hộp tham số.
    /// </summary>
    public sealed class VpContrastDefectNode : VisionProNode<CogPatInspectTool>
    {
        public VpContrastDefectNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }

        public static string TrainGolden(CogPatInspectTool tool, ICogImage img)
        {
            if (!(img is CogImage8Grey g)) return img == null ? "Chưa có ảnh — chạy module phía trước trước" : "Cần ảnh xám 8-bit";
            tool.Pattern.TrainImage = g;
            // Vùng mẫu mặc định của PatInspect là ô 100×100 ở góc ảnh → chưa chỉnh thì kiểm tra cả ảnh
            if (!(tool.Pattern.TrainRegion is CogRectangle r) || (r.X == 0 && r.Y == 0 && r.Width == 100 && r.Height == 100))
                tool.Pattern.TrainRegion = new CogRectangle { X = 0, Y = 0, Width = g.Width, Height = g.Height };
            tool.Pattern.Train();
            return tool.Pattern.Trained ? $"Đã lấy mẫu chuẩn · {g.Width}×{g.Height}" : "Không lấy được mẫu";
        }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            if (!tool.Pattern.Trained) return NodeResult.Of(NodeStatus.Error, "Chưa có mẫu chuẩn: bấm \"Lấy mẫu chuẩn\" trên ảnh tốt");
            tool.InputImage = grey;
            if (ctx.In("pose") is CogTransform2DLinear pose) tool.Pose = pose;
            tool.RunParams.DifferenceImages = CogPatInspectDifferenceImageConstants.Absolute;
            tool.RunParams.ComputeCorrelationScore = true;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var diff = tool.Result?.GetDifferenceImage(CogPatInspectDifferenceImageConstants.Absolute);
            if (diff == null) return NodeResult.Of(NodeStatus.Error, "Không có ảnh sai khác", tool.RunStatus.ProcessingTime);
            var blob = new CogBlobTool { InputImage = diff };
            var seg = blob.RunParams.SegmentationParams;
            seg.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            seg.HardFixedThreshold = (int)Math.Max(1, Math.Min(255, ctx.Number("thresh")));
            seg.Polarity = CogBlobSegmentationPolarityConstants.LightBlobs;
            blob.RunParams.ConnectivityMinPixels = Math.Max(1, (int)ctx.Number("minArea"));
            blob.Run();
            var blobs = blob.Results?.GetBlobs();
            var n = blobs?.Count ?? 0;
            var res = new NodeResult { Ms = tool.RunStatus.ProcessingTime + blob.RunStatus.ProcessingTime };
            double maxA = 0;
            for (var i = 0; i < n; i++)
            {
                maxA = Math.Max(maxA, blobs[i].Area);
                CogPolygon edge = null;
                try { edge = blobs[i].GetBoundary(); } catch { }
                res.Graphics.Add(PolygonOf(edge, diff, GraphicColor.Ng) ?? Cross(blobs[i].CenterOfMassX, blobs[i].CenterOfMassY, GraphicColor.Ng));
            }
            res.Status = n > ctx.Number("maxCount") ? NodeStatus.Ng : NodeStatus.Ok;
            res.Summary = n == 0 ? $"Không có vùng sai khác · tương quan {tool.Result.CorrelationScore:0.000}" : $"{n} vùng sai khác · lớn nhất {maxA:0} px";
            res.Outputs["count"] = (double)n; res.Outputs["maxArea"] = maxA; res.Outputs["img"] = diff;
            return res;
        }
    }

    /// <summary>Đăng ký các module VisionPro đợt 2 (thay bản khai báo cùng khóa).</summary>
    public static class VisionProTools2
    {
        public static void Register(NodeRegistry r, VisionProToolStore s)
        {
            NodeType Spec(string k) => r.Get(k);
            foreach (var n in new NodeType[]
            {
                new VpRectNode(s, Spec("rect")), new VpQuadNode(s, Spec("quad")), new VpPeakNode(s, Spec("peak")), new VpMultiLineNode(s, Spec("multiline")),
                new VpCheckerboardNode(s, Spec("calboard"), false), new VpCheckerboardNode(s, Spec("distort"), true),
                new VpCombineNode(s, Spec("combine")), new VpMorphNode(s, Spec("morph")), new VpBinaryNode(s, Spec("binary")), new VpComputeNode(s, Spec("compute")),
                new VpClarityNode(s, Spec("clarity")), new VpShadeNode(s, Spec("shade")), new VpNormalizeNode(s, Spec("normalize")),
                new VpColorExtractNode(s, Spec("colorext")), new VpColorMeasureNode(s, Spec("colormeas")), new VpColorMatchNode(s, Spec("color")),
                new VpOcvNode(s, Spec("ocv")), new VpArcDefectNode(s, Spec("arcdef")), new VpLineDefectNode(s, Spec("linedef")), new VpContrastDefectNode(s, Spec("defcontrast")),
                new VpPixelCountNode(s, Spec("pixelcount")), new VpEnhanceNode(s, Spec("enhance")), new VpGeoTransformNode(s, Spec("geotrans")),
                new VpCopyFillNode(s, Spec("copyfill")), new VpFrameMeanNode(s, Spec("framemean")), new VpRingExpandNode(s, Spec("ringexp")),
            }) r.Register(n);
        }
    }
}
