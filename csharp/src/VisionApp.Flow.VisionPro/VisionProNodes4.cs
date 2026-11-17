using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Cognex.VisionPro;
using Cognex.VisionPro.ImageProcessing;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.VisionPro
{
    // Tool theo hướng dẫn VisionMaster / DobotVisionStudio còn thiếu (nhóm D), chạy bằng VisionPro:
    // Đếm pixel, Tăng cường ảnh, Biến đổi hình học, Sao chép và tô, Trung bình khung, Giãn vòng.

    internal static class Px
    {
        public static byte[] Read(CogImage8Grey g)
        {
            int w = g.Width, h = g.Height; var a = new byte[w * h];
            var m = g.Get8GreyPixelMemory(CogImageDataModeConstants.Read, 0, 0, w, h);
            for (var y = 0; y < h; y++) Marshal.Copy(m.Scan0 + y * m.Stride, a, y * w, w);
            return a;
        }

        public static CogImage8Grey Write(int w, int h, byte[] a)
        {
            var g = new CogImage8Grey(w, h);
            var m = g.Get8GreyPixelMemory(CogImageDataModeConstants.Write, 0, 0, w, h);
            for (var y = 0; y < h; y++) Marshal.Copy(a, y * w, m.Scan0 + y * m.Stride, w);
            return g;
        }
    }

    /// <summary>Đếm pixel: số pixel có mức xám trong [dưới, trên] trong vùng (histogram VisionPro).</summary>
    public sealed class VpPixelCountNode : VisionProNode<CogHistogramTool>
    {
        public VpPixelCountNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var tool = Tool(ctx);
            tool.InputImage = grey;
            if (ctx.In("roi") is ICogRegion roi) tool.Region = roi;
            var masks = new List<OverlayGraphic>();
            tool.RunParams.InputImageMask = Vp.Mask(ctx, grey, masks);
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var hist = tool.Result.GetHistogram();
            int lo = Math.Max(0, (int)ctx.Number("lo")), hi = Math.Min(255, (int)ctx.Number("hi"));
            long n = 0; for (var i = lo; i <= hi && i < hist.Length; i++) n += hist[i];
            var total = Math.Max(1, tool.Result.NumSamples);
            var ratio = n * 100.0 / total;
            var res = NodeResult.Of(NodeStatus.Ok, $"{n} pixel trong [{lo}; {hi}] · {ratio:0.00} %", tool.RunStatus.ProcessingTime);
            res.Outputs["count"] = (double)n; res.Outputs["ratio"] = Math.Round(ratio, 3);
            AddOutline(res, tool.Region, grey); res.Graphics.AddRange(masks);
            return res;
        }
    }

    /// <summary>Tăng cường ảnh: v' = (v − 128)·tương phản + 128 + độ sáng, rồi gamma (bảng tra mức xám).</summary>
    public sealed class VpEnhanceNode : VisionProNode<CogIPOneImageTool>
    {
        public VpEnhanceNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }

        public static int Lut(int v, double gain, double offset, double gamma)
        {
            var x = (v - 128) * gain + 128 + offset;
            x = Math.Max(0, Math.Min(255, x));
            if (gamma > 0 && Math.Abs(gamma - 1) > 1e-6) x = 255 * Math.Pow(x / 255, 1 / gamma);
            return (int)Math.Round(x);
        }

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            double g = ctx.Number("gain"), o = ctx.Number("offset"), ga = ctx.Number("gamma");
            return Vp.RunOperator(Tool(ctx), img, Vp.Map(v => Lut(v, g, o, ga)), ctx.In("roi") as ICogRegion, $"Tương phản ×{g:0.##} · sáng {o:+0;-0;0} · gamma {ga:0.##}");
        }
    }

    /// <summary>Biến đổi hình học: xoay 90 / 180 / 270°, lật trên – dưới / trái – phải.</summary>
    public sealed class VpGeoTransformNode : VisionProNode<CogIPOneImageTool>
    {
        public VpGeoTransformNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var op = ctx.Text("op");
            var c = op == ImageTools.GeoRot180 ? CogIPOneImageFlipRotateOperationConstants.Rotate180Deg
                  : op == ImageTools.GeoRot270 ? CogIPOneImageFlipRotateOperationConstants.Rotate270Deg
                  : op == ImageTools.GeoFlipH ? CogIPOneImageFlipRotateOperationConstants.Flip   // Flip của VisionPro = lật trái – phải
                  : op == ImageTools.GeoFlipV ? CogIPOneImageFlipRotateOperationConstants.FlipAndRotate180Deg
                  : CogIPOneImageFlipRotateOperationConstants.Rotate90Deg;
            return Vp.RunOperator(Tool(ctx), img, new CogIPOneImageFlipRotate { OperationInPixelSpace = c }, null, op);
        }
    }

    /// <summary>Sao chép và tô: tô một vùng chữ nhật bằng mức xám (che vùng không xét) hoặc cắt vùng ra ảnh mới.</summary>
    public sealed class VpCopyFillNode : VisionProNode<CogIPOneImageTool>
    {
        public VpCopyFillNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            int W = grey.Width, H = grey.Height;
            int x0 = Math.Max(0, (int)ctx.Number("x")), y0 = Math.Max(0, (int)ctx.Number("y"));
            int x1 = Math.Min(W, x0 + Math.Max(1, (int)ctx.Number("w"))), y1 = Math.Min(H, y0 + Math.Max(1, (int)ctx.Number("h")));
            if (x1 <= x0 || y1 <= y0) return NodeResult.Of(NodeStatus.Error, "Vùng nằm ngoài ảnh");
            var src = Px.Read(grey);
            CogImage8Grey outImg; string sum;
            if (ctx.Text("mode") == ImageTools.CropRect)
            {
                int w = x1 - x0, h = y1 - y0; var a = new byte[w * h];
                for (var y = 0; y < h; y++) Array.Copy(src, (y0 + y) * W + x0, a, y * w, w);
                outImg = Px.Write(w, h, a); sum = $"Cắt {w}×{h} tại ({x0}; {y0})";
            }
            else
            {
                var v = (byte)Math.Max(0, Math.Min(255, (int)ctx.Number("value")));
                for (var y = y0; y < y1; y++) for (var x = x0; x < x1; x++) src[y * W + x] = v;
                outImg = Px.Write(W, H, src); sum = $"Tô {x1 - x0}×{y1 - y0} = {v}";
            }
            var res = NodeResult.Of(NodeStatus.Ok, sum, 0.1);
            res.Outputs["img"] = outImg;
            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Color = GraphicColor.Info, Pixel = true, Points = { new PointD(x0, y0), new PointD(x1, y0), new PointD(x1, y1), new PointD(x0, y1) } });
            return res;
        }
    }

    /// <summary>Trung bình khung: trung bình N ảnh gần nhất (giảm nhiễu); ảnh khác cỡ thì bắt đầu lại.</summary>
    public sealed class VpFrameMeanNode : VisionProNode<CogIPOneImageTool>
    {
        public VpFrameMeanNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        private static readonly ConcurrentDictionary<string, List<byte[]>> Buf = new ConcurrentDictionary<string, List<byte[]>>();
        private static readonly ConcurrentDictionary<string, (int W, int H)> Size = new ConcurrentDictionary<string, (int, int)>();

        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var grey = Vp.Grey(img, out var bad); if (bad != null) return bad;
            var key = ctx.Document.CameraId + "|" + ctx.Node.Id;
            int W = grey.Width, H = grey.Height, n = Math.Max(1, Math.Min(64, (int)ctx.Number("n")));
            var list = Buf.GetOrAdd(key, _ => new List<byte[]>());
            byte[] mean; int count;
            lock (list)
            {
                if (!Size.TryGetValue(key, out var sz) || sz.W != W || sz.H != H) { list.Clear(); Size[key] = (W, H); }
                var px = Px.Read(grey);
                var frames = ctx.HoldImage ? list.Concat(list.Count == 0 ? new[] { px } : new byte[0][]).ToList() : null;
                if (!ctx.HoldImage) { list.Add(px); while (list.Count > n) list.RemoveAt(0); frames = list; }
                count = frames.Count;
                var sum = new int[W * H];
                foreach (var f in frames) for (var i = 0; i < sum.Length; i++) sum[i] += f[i];
                mean = new byte[sum.Length];
                for (var i = 0; i < sum.Length; i++) mean[i] = (byte)((sum[i] + count / 2) / count);
            }
            var res = NodeResult.Of(NodeStatus.Ok, $"Trung bình {count}/{n} khung", 0.1);
            res.Outputs["img"] = Px.Write(W, H, mean); res.Outputs["n"] = (double)count;
            return res;
        }
    }

    /// <summary>Giãn vòng: trải vành khuyên (tâm, bán kính trong / ngoài, góc) thành ảnh chữ nhật (VisionPro PolarUnwrap).</summary>
    public sealed class VpRingExpandNode : VisionProNode<CogPolarUnwrapTool>
    {
        public VpRingExpandNode(VisionProToolStore s, NodeType spec) : base(s, spec) { }
        protected override NodeResult ExecuteReal(NodeContext ctx)
        {
            var img = Image(ctx.In("img")); if (img == null) return NeedRealImage();
            var c = GeometryMath.AsPoint(ctx.In("c"));
            double cx = c?.X ?? ctx.Number("cx"), cy = c?.Y ?? ctx.Number("cy"), r1 = Math.Max(1, ctx.Number("r1")), r2 = ctx.Number("r2");
            if (r2 <= r1) return NodeResult.Of(NodeStatus.Error, "Bán kính ngoài phải lớn hơn bán kính trong");
            var span = ctx.Number("span"); if (span <= 0 || span > 360) span = 360;
            var sec = new CogCircularAnnulusSection { SelectedSpaceName = "#" };
            sec.SetCenterRadiusAngleStartAngleSpanRadialScale(cx, cy, r1, ctx.Number("start") * Math.PI / 180, span * Math.PI / 180, r2 / r1);
            var tool = Tool(ctx);
            tool.InputImage = img; tool.Region = sec;
            tool.Run();
            var fail = CheckRun(tool); if (fail != null) return fail;
            var o = tool.OutputImage;
            var res = NodeResult.Of(NodeStatus.Ok, $"Vành ({cx:0}; {cy:0}) R {r1:0}–{r2:0} → {o.Width}×{o.Height}", tool.RunStatus.ProcessingTime);
            res.Outputs["img"] = o;
            foreach (var r in new[] { r1, r2 })
                res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Color = GraphicColor.Info, Pixel = true, Points = Nodes.Simulated.SimFindCircleNode.Ring(new PointD(cx, cy), r) });
            return res;
        }
    }
}
