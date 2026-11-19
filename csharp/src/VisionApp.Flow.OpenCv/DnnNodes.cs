using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenCvSharp;
using OpenCvSharp.Dnn;
using OpenCvSharp.Extensions;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.OpenCv
{
    /// <summary>Đăng ký module chạy bằng OpenCV (thay bản khai báo cùng khóa trong ImageTools).</summary>
    public static class OpenCvSetup
    {
        public static void Register(NodeRegistry r)
        {
            r.Register(new DnnClassifyNode(r.Get("dlcls")));
            r.Register(new DnnDetectNode(r.Get("dldet")));
            r.Register(new DnnSegmentNode(r.Get("dlseg")));
            r.Register(new DnnAnomalyNode(r.Get("dlanom")));
        }

        public static string Version => Cv2.GetVersionString();
    }

    /// <summary>Khung chung: ảnh vào → Mat (theo ROI nếu có), mô hình ONNX nạp một lần theo đường dẫn + thời điểm sửa file.</summary>
    public abstract class DnnNode : NodeType
    {
        private readonly NodeType _spec;
        private static readonly ConcurrentDictionary<string, (DateTime Stamp, Net Net)> Nets = new ConcurrentDictionary<string, (DateTime, Net)>();
        private static readonly object RunLock = new object();

        protected DnnNode(NodeType spec) { _spec = spec; }
        public override string Key => _spec.Key;
        public override string Category => _spec.Category;
        public override string Label => _spec.Label;
        public override string Icon => _spec.Icon;
        public override string ToolName => "OpenCV DNN " + OpenCvSetup.Version;
        public override IReadOnlyList<PortSpec> Inputs => _spec.Inputs;
        public override IReadOnlyList<PortSpec> Outputs => _spec.Outputs;
        public override IReadOnlyList<ParamSpec> Params => _spec.Params;
        public override string Describe(FlowNode node) => Path.GetFileName(ParamDisplay(node, "model")) is string m && m.Length > 0 ? m : "Chưa chọn mô hình";

        protected static NodeResult Err(string m) => NodeResult.Of(NodeStatus.Error, m);

        /// <summary>Mô hình ONNX đã nạp (nạp lại khi file đổi).</summary>
        protected static Net LoadNet(string path)
        {
            var stamp = File.GetLastWriteTimeUtc(path);
            if (Nets.TryGetValue(path, out var c) && c.Stamp == stamp) return c.Net;
            var net = CvDnn.ReadNetFromOnnx(path) ?? throw new InvalidOperationException("Không đọc được mô hình");
            Nets[path] = (stamp, net);
            return net;
        }

        /// <summary>Ảnh của cổng vào → Mat BGR 8 bit. Ảnh giả lập (không có điểm ảnh thật) → null.</summary>
        public static Mat ToMat(object v)
        {
            if (v is Bitmap b) return BitmapConverter.ToMat(b);
            var bmp = FrameImaging.ToBitmap?.Invoke(v);
            if (bmp == null) return null;
            using (bmp) return BitmapConverter.ToMat(bmp);
        }

        /// <summary>Khung chữ nhật (pixel) của vùng ROI VisionPro nối vào cổng ROI (đọc qua reflection: CogRectangle, CogRectangleAffine, CogCircle).</summary>
        public static Rect? RoiRect(object roi, int w, int h)
        {
            if (roi == null) return null;
            var t = roi.GetType();
            double G(string p) => System.Convert.ToDouble(t.GetProperty(p)?.GetValue(roi) ?? double.NaN, CultureInfo.InvariantCulture);
            double x0, y0, x1, y1;
            if (t.GetProperty("SideXLength") != null)
            {
                double cx = G("CenterX"), cy = G("CenterY"), sx = G("SideXLength"), sy = G("SideYLength"), rot = G("Rotation");
                var ex = Math.Abs(sx * Math.Cos(rot)) / 2 + Math.Abs(sy * Math.Sin(rot)) / 2; var ey = Math.Abs(sx * Math.Sin(rot)) / 2 + Math.Abs(sy * Math.Cos(rot)) / 2;
                x0 = cx - ex; x1 = cx + ex; y0 = cy - ey; y1 = cy + ey;
            }
            else if (t.GetProperty("Width") != null && t.GetProperty("X") != null) { x0 = G("X"); y0 = G("Y"); x1 = x0 + G("Width"); y1 = y0 + G("Height"); }
            else if (t.GetProperty("Radius") != null) { double cx = G("CenterX"), cy = G("CenterY"), r = G("Radius"); x0 = cx - r; x1 = cx + r; y0 = cy - r; y1 = cy + r; }
            else return null;
            if (double.IsNaN(x0 + y0 + x1 + y1)) return null;
            var rx = (int)Math.Max(0, Math.Floor(x0)); var ry = (int)Math.Max(0, Math.Floor(y0));
            var rw = (int)Math.Min(w - rx, Math.Ceiling(x1) - rx); var rh = (int)Math.Min(h - ry, Math.Ceiling(y1) - ry);
            return rw > 1 && rh > 1 ? new Rect(rx, ry, rw, rh) : (Rect?)null;
        }

        public sealed override NodeResult Execute(NodeContext ctx)
        {
            var path = ctx.Text("model").Trim().Trim('"');
            if (path.Length == 0) return Err("Chưa chọn file mô hình (.onnx)");
            if (!File.Exists(path)) return Err("Không có file mô hình: " + path);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Mat full;
            try { full = ToMat(ctx.In("img")); } catch (Exception ex) { return Err("Không đọc được ảnh vào: " + ex.Message); }
            if (full == null) return Err("Cần ảnh thật (camera / ảnh cục bộ) — ảnh giả lập không có điểm ảnh");
            using (full)
            {
                var roi = RoiRect(ctx.In("roi"), full.Width, full.Height);
                using (var img = roi.HasValue ? new Mat(full, roi.Value) : full.Clone())
                {
                    try
                    {
                        Net net;
                        lock (RunLock) net = LoadNet(path);
                        var size = Math.Max(16, (int)ctx.Number("size"));
                        NodeResult res;
                        lock (net) res = Infer(ctx, net, img, size, roi ?? new Rect(0, 0, full.Width, full.Height));
                        res.Ms = sw.Elapsed.TotalMilliseconds;
                        if (roi.HasValue) res.Graphics.Insert(0, Box(roi.Value.X, roi.Value.Y, roi.Value.Width, roi.Value.Height, GraphicColor.Roi, true));
                        return res;
                    }
                    catch (OpenCVException ex) { return Err("OpenCV: " + ex.Message + " — kiểm tra mô hình / cỡ ảnh vào"); }
                    catch (Exception ex) { return Err(ex.Message); }
                }
            }
        }

        protected abstract NodeResult Infer(NodeContext ctx, Net net, Mat img, int size, Rect area);

        /// <summary>
        /// Tiền xử lý chuẩn: đổi cỡ size×size, RGB, chia 255. Ảnh lớn hơn size thu nhỏ bằng INTER_AREA trước (BlobFromImage chỉ nội suy
        /// tuyến tính, thu nhỏ nhiều lần bị răng cưa / mất chi tiết nhỏ — mô hình train với ảnh thu nhỏ kiểu area cho điểm lệch).
        /// </summary>
        protected static Mat Blob(Mat img, int size)
        {
            if (img.Width <= size && img.Height <= size) return CvDnn.BlobFromImage(img, 1.0 / 255, new OpenCvSharp.Size(size, size), new Scalar(0, 0, 0), swapRB: true, crop: false);
            using (var small = new Mat())
            {
                Cv2.Resize(img, small, new OpenCvSharp.Size(size, size), 0, 0, InterpolationFlags.Area);
                return CvDnn.BlobFromImage(small, 1.0 / 255, new OpenCvSharp.Size(size, size), new Scalar(0, 0, 0), swapRB: true, crop: false);
            }
        }

        protected static float[] Data(Mat m)
        {
            var n = (int)m.Total();
            var a = new float[n];
            using (var flat = m.Reshape(1, 1)) flat.GetArray(out a);
            return a;
        }

        protected static int[] Dims(Mat m) => Enumerable.Range(0, m.Dims).Select(m.Size).ToArray();

        protected static string[] Labels(NodeContext ctx) =>
            ctx.Text("labels").Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();

        protected static OverlayGraphic Box(double x, double y, double w, double h, GraphicColor c, bool dashed = false) => new OverlayGraphic
        {
            Kind = GraphicKind.Polygon, Color = c, Dashed = dashed, Pixel = true,
            Points = { new PointD(x, y), new PointD(x + w, y), new PointD(x + w, y + h), new PointD(x, y + h) },
        };

        protected static OverlayGraphic Tag(string text, GraphicColor c) => new OverlayGraphic { Kind = GraphicKind.Label, Text = text, Color = c };

        protected static Mat Grey8(int h, int w, byte[] data)
        {
            var m = new Mat(h, w, MatType.CV_8UC1);
            m.SetArray(data);
            return m;
        }

        /// <summary>Mat 1 kênh 8 bit → Bitmap xám (để hiển thị / đưa sang tool VisionPro phía sau).</summary>
        protected static Bitmap ToBitmap(Mat grey8) => BitmapConverter.ToBitmap(grey8);
    }

    /// <summary>Phân loại ảnh: mô hình phân loại ONNX (đầu ra N lớp) → lớp có xác suất cao nhất.</summary>
    public sealed class DnnClassifyNode : DnnNode
    {
        public DnnClassifyNode(NodeType spec) : base(spec) { }

        public static float[] Softmax(float[] v)
        {
            // Đầu ra đã là xác suất (0..1, tổng ≈ 1) thì giữ nguyên
            if (v.All(x => x >= 0 && x <= 1) && Math.Abs(v.Sum() - 1) < 1e-3) return v;
            var m = v.Max(); var e = v.Select(x => Math.Exp(x - m)).ToArray(); var s = e.Sum();
            return e.Select(x => (float)(x / s)).ToArray();
        }

        protected override NodeResult Infer(NodeContext ctx, Net net, Mat img, int size, Rect area)
        {
            using (var blob = Blob(img, size))
            {
                net.SetInput(blob);
                using (var o = net.Forward())
                {
                    var p = Softmax(Data(o));
                    var best = Array.IndexOf(p, p.Max());
                    var labels = Labels(ctx);
                    var name = best < labels.Length ? labels[best] : "lớp " + best;
                    var ok = ctx.Text("okClass").Trim();
                    var ng = p[best] < ctx.Number("minScore") || (ok.Length > 0 && !string.Equals(ok, name, StringComparison.OrdinalIgnoreCase));
                    var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, $"{name} · {p[best]:0.000}");
                    res.Outputs["cls"] = name; res.Outputs["score"] = (double)p[best]; res.Outputs["idx"] = (double)best;
                    foreach (var i in Enumerable.Range(0, p.Length).OrderByDescending(i => p[i]).Take(5))
                        res.Details.Add(new DetailLine(null, $"{(i < labels.Length ? labels[i] : "lớp " + i)}: {p[i]:0.000}"));
                    res.Graphics.Add(Tag($"{name} {p[best]:0.00}", ng ? GraphicColor.Ng : GraphicColor.Ok));
                    return res;
                }
            }
        }
    }

    /// <summary>Phát hiện đối tượng: mô hình YOLO (v5: [1, N, 5+lớp] · v8: [1, 4+lớp, N]) → khung + NMS. Số đối tượng vượt cho phép → NG.</summary>
    public sealed class DnnDetectNode : DnnNode
    {
        public DnnDetectNode(NodeType spec) : base(spec) { }

        public sealed class Det { public RectG Box; public int Cls; public float Score; }

        /// <summary>Giải mã đầu ra YOLO (tọa độ theo ảnh vào mô hình size×size) → khung trong ảnh gốc (đã nhân tỉ lệ, cộng gốc vùng).</summary>
        public static List<Det> Decode(float[] d, int[] dims, int size, Rect area, float conf, float nms)
        {
            if (dims.Length < 3) throw new InvalidOperationException("Đầu ra mô hình không phải dạng YOLO [1, ?, ?]");
            int a = dims[1], b = dims[2];
            var v8 = a < b;                          // v8: [1, 4+C, N]; v5: [1, N, 5+C]
            int n = v8 ? b : a, f = v8 ? a : b;
            var nc = v8 ? f - 4 : f - 5;
            if (nc < 1) throw new InvalidOperationException("Đầu ra mô hình không đủ cột cho lớp");
            float At(int i, int k) => v8 ? d[k * n + i] : d[i * f + k];
            var boxes = new List<Rect2d>(); var scores = new List<float>(); var classes = new List<int>();
            double sx = (double)area.Width / size, sy = (double)area.Height / size;
            for (var i = 0; i < n; i++)
            {
                var obj = v8 ? 1f : At(i, 4);
                var off = v8 ? 4 : 5;
                int best = 0; float bs = 0;
                for (var c = 0; c < nc; c++) { var s = At(i, off + c); if (s > bs) { bs = s; best = c; } }
                var score = bs * obj;
                if (score < conf) continue;
                double cx = At(i, 0) * sx, cy = At(i, 1) * sy, w = At(i, 2) * sx, h = At(i, 3) * sy;
                boxes.Add(new Rect2d(cx - w / 2, cy - h / 2, w, h)); scores.Add(score); classes.Add(best);
            }
            if (boxes.Count == 0) return new List<Det>();
            CvDnn.NMSBoxes(boxes, scores, conf, nms, out var keep);
            return keep.Select(k => new Det
            {
                Cls = classes[k], Score = scores[k],
                Box = new RectG(area.X + boxes[k].X + boxes[k].Width / 2, area.Y + boxes[k].Y + boxes[k].Height / 2, boxes[k].Width, boxes[k].Height, 0),
            }).OrderByDescending(x => x.Score).ToList();
        }

        protected override NodeResult Infer(NodeContext ctx, Net net, Mat img, int size, Rect area)
        {
            using (var blob = Blob(img, size))
            {
                net.SetInput(blob);
                using (var o = net.Forward())
                {
                    var dets = Decode(Data(o), Dims(o), size, area, (float)ctx.Number("conf"), 0.45f);
                    var labels = Labels(ctx);
                    string Name(int c) => c < labels.Length ? labels[c] : "lớp " + c;
                    var ng = dets.Count > ctx.Number("maxCount");
                    var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, dets.Count == 0 ? "Không có đối tượng" : $"{dets.Count} đối tượng · " + string.Join(", ", dets.Take(3).Select(x => $"{Name(x.Cls)} {x.Score:0.00}")));
                    res.Outputs["count"] = (double)dets.Count;
                    res.Outputs["boxes"] = dets.Select(x => x.Box).ToList();
                    if (dets.Count > 0) res.Outputs["best"] = Name(dets[0].Cls);
                    foreach (var x in dets.Take(100))
                    {
                        res.Graphics.Add(Box(x.Box.X - x.Box.W / 2, x.Box.Y - x.Box.H / 2, x.Box.W, x.Box.H, ng ? GraphicColor.Ng : GraphicColor.Ok));
                        res.Details.Add(new DetailLine(null, $"{Name(x.Cls)} {x.Score:0.000} · tâm ({x.Box.X:0}; {x.Box.Y:0}) {x.Box.W:0}×{x.Box.H:0}"));
                    }
                    return res;
                }
            }
        }
    }

    /// <summary>Phân vùng ảnh: mô hình phân đoạn [1, C, H, W] (C &gt; 1: argmax · C = 1: sigmoid &gt; 0.5) → mặt nạ lớp chọn, tỉ lệ diện tích.</summary>
    public sealed class DnnSegmentNode : DnnNode
    {
        public DnnSegmentNode(NodeType spec) : base(spec) { }

        /// <summary>Mặt nạ 0/255 (H×W) của lớp <paramref name="cls"/> từ đầu ra [1, C, H, W].</summary>
        public static byte[] Mask(float[] d, int c, int h, int w, int cls)
        {
            var m = new byte[h * w];
            for (var i = 0; i < h * w; i++)
            {
                bool on;
                if (c == 1) { var x = d[i]; on = (x < 0 || x > 1 ? 1 / (1 + Math.Exp(-x)) : x) > 0.5; }
                else
                {
                    int best = 0; var bv = float.MinValue;
                    for (var k = 0; k < c; k++) { var x = d[k * h * w + i]; if (x > bv) { bv = x; best = k; } }
                    on = best == cls;
                }
                m[i] = on ? (byte)255 : (byte)0;
            }
            return m;
        }

        protected override NodeResult Infer(NodeContext ctx, Net net, Mat img, int size, Rect area)
        {
            using (var blob = Blob(img, size))
            {
                net.SetInput(blob);
                using (var o = net.Forward())
                {
                    var dims = Dims(o);
                    if (dims.Length != 4) throw new InvalidOperationException("Đầu ra mô hình phân vùng phải dạng [1, lớp, cao, rộng]");
                    int c = dims[1], h = dims[2], w = dims[3];
                    var mask = Mask(Data(o), c, h, w, Math.Max(0, (int)ctx.Number("cls")));
                    using (var small = Grey8(h, w, mask))
                    using (var big = new Mat())
                    {
                        Cv2.Resize(small, big, new OpenCvSharp.Size(area.Width, area.Height), 0, 0, InterpolationFlags.Nearest);
                        var area1 = Cv2.CountNonZero(big);
                        var ratio = area1 * 100.0 / (area.Width * area.Height);
                        var max = ctx.Number("maxRatio");
                        var res = NodeResult.Of(max > 0 && ratio > max ? NodeStatus.Ng : NodeStatus.Ok, $"Vùng {ratio:0.00}% ({area1} px)");
                        res.Outputs["ratio"] = Math.Round(ratio, 3); res.Outputs["area"] = (double)area1;
                        res.Outputs["img"] = ToBitmap(big);
                        Cv2.FindContours(big, out var contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxSimple);
                        foreach (var ct in contours.OrderByDescending(x => x.Length).Take(50))
                            res.Graphics.Add(new OverlayGraphic { Kind = GraphicKind.Polygon, Color = GraphicColor.Ng, Pixel = true, Points = ct.Select(p => new PointD(p.X + area.X, p.Y + area.Y)).ToList() });
                        return res;
                    }
                }
            }
        }
    }

    /// <summary>Phát hiện bất thường: mô hình ONNX trả điểm (1 số) hoặc bản đồ bất thường [1, 1, H, W] → điểm = giá trị lớn nhất.</summary>
    public sealed class DnnAnomalyNode : DnnNode
    {
        public DnnAnomalyNode(NodeType spec) : base(spec) { }

        protected override NodeResult Infer(NodeContext ctx, Net net, Mat img, int size, Rect area)
        {
            using (var blob = Blob(img, size))
            {
                net.SetInput(blob);
                using (var o = net.Forward())
                {
                    var d = Data(o); var dims = Dims(o);
                    var score = d.Length == 0 ? 0 : d.Max();
                    var ng = score > ctx.Number("thresh");
                    var res = NodeResult.Of(ng ? NodeStatus.Ng : NodeStatus.Ok, $"Điểm bất thường {score:0.0000}");
                    res.Outputs["score"] = (double)score;
                    if (dims.Length == 4 && dims[2] > 1 && dims[3] > 1)
                    {
                        int h = dims[2], w = dims[3];
                        float lo = d.Min(), hi = Math.Max(d.Max(), lo + 1e-6f);
                        var bytes = d.Take(h * w).Select(x => (byte)Math.Round((x - lo) / (hi - lo) * 255)).ToArray();
                        using (var small = Grey8(h, w, bytes))
                        using (var big = new Mat())
                        {
                            Cv2.Resize(small, big, new OpenCvSharp.Size(area.Width, area.Height));
                            res.Outputs["img"] = ToBitmap(big);
                        }
                    }
                    res.Graphics.Add(Tag($"Bất thường {score:0.000}", ng ? GraphicColor.Ng : GraphicColor.Ok));
                    return res;
                }
            }
        }
    }
}
