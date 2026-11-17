using System;
using System.Collections.Generic;
using System.IO.Ports;
using System.Linq;
using System.Threading;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Khai báo (khóa, cổng, tham số) của các module xử lý ảnh chạy bằng VisionPro hoặc OpenCV. Bản này đăng ký sẵn trong
    /// registry để flow mở / lưu được ở mọi máy; khi có thư viện thì bản thật (VisionApp.Flow.VisionPro / VisionApp.Flow.OpenCv)
    /// thay thế cùng khóa. Chạy bản này nghĩa là thiếu thư viện hoặc ảnh không phải ảnh thật → báo lỗi rõ ràng.
    /// </summary>
    public sealed class ImageToolSpec : NodeType
    {
        private readonly string _key, _cat, _label, _icon, _tool, _need;
        public ImageToolSpec(string key, string category, string label, string icon, string tool, string need,
            PortSpec[] inputs, PortSpec[] outputs, ParamSpec[] parameters)
        {
            _key = key; _cat = category; _label = label; _icon = icon; _tool = tool; _need = need;
            Inputs = inputs; Outputs = outputs; Params = parameters;
        }
        public override string Key => _key;
        public override string Category => _cat;
        public override string Label => _label;
        public override string Icon => _icon;
        public override string ToolName => _tool;
        public override IReadOnlyList<PortSpec> Inputs { get; }
        public override IReadOnlyList<PortSpec> Outputs { get; }
        public override IReadOnlyList<ParamSpec> Params { get; }
        public override NodeResult Execute(NodeContext ctx) =>
            NodeResult.Of(NodeStatus.Error, ctx.In("img") is FrameInput f && f.Image is Simulated.SimulatedPart || ctx.Frame?.Image is Simulated.SimulatedPart && ctx.In("img") == null
                ? "Cần ảnh thật (camera / ảnh cục bộ) — ảnh giả lập không chạy được tool này"
                : _need);
    }

    public static class ImageTools
    {
        private const string Vp = "Cần VisionPro 9.0 (máy này chưa có hoặc chưa có license)";
        private const string Cv = "Cần thư viện OpenCV (VisionApp.Flow.OpenCv) — bản build này chưa có";

        private static PortSpec I(string id, string label, PortType t, bool optional = false) => new PortSpec(id, label, t, optional);
        private static ParamSpec N(string id, string label, string def, string unit = null) => new ParamSpec(id, label, ParamKind.Number, def, unit);
        private static ParamSpec C(string id, string label, params string[] o) => new ParamSpec(id, label, ParamKind.Choice, o[0], null, o);
        private static ParamSpec T(string id, string label, string def) => new ParamSpec(id, label, ParamKind.Text, def);
        private static readonly PortSpec Img = I("img", "Ảnh vào", PortType.Image);
        private static readonly PortSpec Roi = I("roi", "ROI", PortType.Region, true);
        private static readonly PortSpec OutImg = I("img", "Ảnh ra", PortType.Image);

        private static ImageToolSpec V(string key, string cat, string label, string icon, string tool, PortSpec[] ins, PortSpec[] outs, params ParamSpec[] ps) =>
            new ImageToolSpec(key, cat, label, icon, tool, Vp, ins, outs, ps);
        private static ImageToolSpec O(string key, string cat, string label, string icon, PortSpec[] ins, PortSpec[] outs, params ParamSpec[] ps) =>
            new ImageToolSpec(key, cat, label, icon, "OpenCV DNN", Cv, ins, outs, ps);

        public const string MorphErode = "Co (erode)", MorphDilate = "Giãn (dilate)", MorphOpen = "Mở (open)", MorphClose = "Đóng (close)",
            MorphGrad = "Gradient (giãn − co)", MorphTopWhite = "Top-hat sáng (gốc − mở)", MorphTopBlack = "Top-hat tối (đóng − gốc)";
        public const string CmpAdd = "A + B", CmpSub = "A − B", CmpAbs = "|A − B|", CmpMin = "min(A, B)", CmpMax = "max(A, B)", CmpAddK = "A + hằng số", CmpMulK = "A × hằng số";
        public const string DirUp = "Lên trên", DirDown = "Xuống dưới", DirLeft = "Sang trái", DirRight = "Sang phải";
        public const string GeoRot90 = "Xoay 90°", GeoRot180 = "Xoay 180°", GeoRot270 = "Xoay 270°", GeoFlipV = "Lật trên – dưới", GeoFlipH = "Lật trái – phải";
        public const string FillRect = "Tô vùng chữ nhật", CropRect = "Cắt vùng chữ nhật";

        /// <summary>Tất cả module (đăng ký trong NodeRegistry.CreateSimulated).</summary>
        public static IEnumerable<NodeType> All()
        {
            // ---- Định vị (VisionPro: Blob, MultiLineFinder) ----
            yield return V("rect", "Định vị", "Tìm hình chữ nhật", "▭", "CogBlobTool", new[] { Img, Roi },
                new[] { I("rect", "Hình chữ nhật", PortType.Geometry), I("center", "Tâm", PortType.Geometry), I("w", "Rộng", PortType.Number), I("h", "Cao", PortType.Number),
                        I("ang", "Góc (°)", PortType.Number), I("found", "Tìm thấy", PortType.Bool) },
                N("minArea", "Diện tích tối thiểu", "500", "px"), C("pick", "Chọn đối tượng", "Lớn nhất", "Gần tâm vùng nhất"));
            yield return V("quad", "Định vị", "Tìm tứ giác", "⬠", "CogBlobTool", new[] { Img, Roi },
                new[] { I("p1", "Góc 1", PortType.Geometry), I("p2", "Góc 2", PortType.Geometry), I("p3", "Góc 3", PortType.Geometry), I("p4", "Góc 4", PortType.Geometry),
                        I("area", "Diện tích", PortType.Number), I("found", "Tìm thấy", PortType.Bool) },
                N("minArea", "Diện tích tối thiểu", "500", "px"));
            yield return V("peak", "Định vị", "Tìm đỉnh", "⌃", "CogBlobTool", new[] { Img, Roi },
                new[] { I("pt", "Điểm đỉnh", PortType.Geometry), I("x", "X", PortType.Number), I("y", "Y", PortType.Number), I("found", "Tìm thấy", PortType.Bool) },
                C("dir", "Hướng tìm đỉnh", DirUp, DirDown, DirLeft, DirRight), N("minArea", "Diện tích tối thiểu", "100", "px"));
            yield return V("multiline", "Định vị", "Tìm nhiều đường", "≡", "CogMultiLineFinderTool", new[] { Img, Roi },
                new[] { I("line", "Đường 1", PortType.Geometry), I("line2", "Đường 2", PortType.Geometry), I("lines", "Các đường", PortType.List), I("count", "Số đường", PortType.Number) },
                N("minCount", "Số đường tối thiểu (0 = không kiểm)", "0"));

            // ---- Hiệu chuẩn (VisionPro CalibFix) ----
            yield return V("calboard", "Hiệu chuẩn", "Hiệu chuẩn bàn cờ", "▦", "CogCalibCheckerboardTool", new[] { Img },
                new[] { OutImg, I("cal", "Hiệu chuẩn", PortType.Calib), I("scale", "Tỉ lệ (mm/px)", PortType.Number), I("rms", "Sai số (mm)", PortType.Number) },
                N("tile", "Cạnh ô bàn cờ", "5", "mm"));
            yield return V("distort", "Hiệu chuẩn", "Hiệu chuẩn méo", "⌗", "CogCalibCheckerboardTool", new[] { Img },
                new[] { OutImg, I("cal", "Hiệu chuẩn", PortType.Calib), I("scale", "Tỉ lệ (mm/px)", PortType.Number), I("rms", "Sai số (mm)", PortType.Number) },
                N("tile", "Cạnh ô bàn cờ", "5", "mm"));

            // ---- Xử lý ảnh (VisionPro ImageProcessing) ----
            yield return V("combine", "Xử lý ảnh", "Ghép ảnh", "⧉", "Ghép ảnh xám", new[] { I("img", "Ảnh A", PortType.Image), I("img2", "Ảnh B", PortType.Image) },
                new[] { OutImg }, C("mode", "Kiểu ghép", "Ngang (A | B)", "Dọc (A trên B)"));
            yield return V("morph", "Xử lý ảnh", "Hình thái học", "◐", "VisionPro · hình thái học", new[] { Img, Roi }, new[] { OutImg },
                C("op", "Phép", MorphErode, MorphDilate, MorphOpen, MorphClose, MorphGrad, MorphTopWhite, MorphTopBlack), N("w", "Kích thước nhân X", "3", "px"), N("h", "Kích thước nhân Y", "3", "px"));
            yield return V("binary", "Xử lý ảnh", "Nhị phân hóa", "◑", "VisionPro · bảng tra điểm ảnh", new[] { Img, Roi },
                new[] { OutImg, I("white", "Tỉ lệ điểm trắng (%)", PortType.Number) },
                N("lo", "Ngưỡng dưới", "128"), N("hi", "Ngưỡng trên", "255"), C("invert", "Đảo", "Không", "Có"));
            yield return V("compute", "Xử lý ảnh", "Phép toán ảnh", "±", "VisionPro · phép toán ảnh", new[] { I("img", "Ảnh A", PortType.Image), I("img2", "Ảnh B", PortType.Image, true) },
                new[] { OutImg }, C("op", "Phép toán", CmpAbs, CmpSub, CmpAdd, CmpMin, CmpMax, CmpAddK, CmpMulK), N("k", "Hằng số", "0"));
            yield return V("clarity", "Xử lý ảnh", "Đánh giá độ nét", "◎", "CogImageSharpnessTool", new[] { Img, Roi },
                new[] { I("score", "Độ nét", PortType.Number) },
                C("mode", "Phương pháp", "Năng lượng gradient", "Band-pass", "Tự tương quan", "Chênh lệch tuyệt đối"), N("min", "Độ nét tối thiểu (0 = không kiểm)", "0"));
            yield return V("shade", "Xử lý ảnh", "Hiệu chỉnh bóng", "◒", "VisionPro · lọc thông cao", new[] { Img, Roi }, new[] { OutImg },
                N("k", "Kích thước nhân lọc nền", "31", "px"));
            yield return V("normalize", "Xử lý ảnh", "Chuẩn hóa ảnh", "▥", "VisionPro · cân bằng histogram", new[] { Img, Roi }, new[] { OutImg });

            // ---- Theo hướng dẫn VisionMaster (nhóm D) ----
            yield return V("pixelcount", "Đo lường", "Đếm pixel", "▦", "CogHistogramTool", new[] { Img, Roi },
                new[] { I("count", "Số pixel trong ngưỡng", PortType.Number), I("ratio", "Tỉ lệ (%)", PortType.Number) },
                N("lo", "Mức xám dưới", "200"), N("hi", "Mức xám trên", "255"));
            yield return V("enhance", "Xử lý ảnh", "Tăng cường ảnh", "◐", "VisionPro · bảng tra mức xám", new[] { Img, Roi }, new[] { OutImg },
                N("gain", "Tương phản", "1.5", "×"), N("offset", "Độ sáng", "0"), N("gamma", "Gamma", "1"));
            yield return V("geotrans", "Xử lý ảnh", "Biến đổi hình học", "⟲", "CogIPOneImageFlipRotate", new[] { Img }, new[] { OutImg },
                C("op", "Phép biến đổi", GeoRot90, GeoRot180, GeoRot270, GeoFlipV, GeoFlipH));
            yield return V("copyfill", "Xử lý ảnh", "Sao chép và tô", "▣", "VisionPro · điểm ảnh", new[] { Img }, new[] { OutImg },
                C("mode", "Kiểu", FillRect, CropRect), N("x", "X", "0", "px"), N("y", "Y", "0", "px"), N("w", "Rộng", "100", "px"), N("h", "Cao", "100", "px"), N("value", "Mức xám tô", "0"));
            yield return V("framemean", "Xử lý ảnh", "Trung bình khung", "≋", "VisionPro · điểm ảnh", new[] { Img }, new[] { OutImg, I("n", "Số khung đã gộp", PortType.Number) },
                N("n", "Số khung lấy trung bình", "4"));
            yield return V("ringexp", "Xử lý ảnh", "Giãn vòng", "◌", "CogPolarUnwrapTool", new[] { Img, I("c", "Tâm (đường tròn / điểm)", PortType.Geometry, true) }, new[] { OutImg },
                N("cx", "Tâm X (khi không nối)", "320", "px"), N("cy", "Tâm Y (khi không nối)", "240", "px"), N("r1", "Bán kính trong", "50", "px"), N("r2", "Bán kính ngoài", "100", "px"),
                N("start", "Góc bắt đầu", "0", "°"), N("span", "Góc quét", "360", "°"));

            // ---- Xử lý màu (VisionPro Color) ----
            yield return V("colorext", "Xử lý màu", "Trích xuất màu", "◍", "CogColorExtractorTool", new[] { I("img", "Ảnh màu", PortType.Image), Roi },
                new[] { I("img", "Ảnh vùng màu (xám)", PortType.Image), I("count", "Số điểm màu", PortType.Number) },
                N("minCount", "Số điểm tối thiểu (0 = không kiểm)", "0"), N("maxCount", "Số điểm tối đa (0 = không kiểm)", "0"));
            yield return V("colormeas", "Xử lý màu", "Đo màu", "◉", "VisionPro · histogram màu", new[] { I("img", "Ảnh màu", PortType.Image), Roi },
                new[] { I("r", "R", PortType.Number), I("g", "G", PortType.Number), I("b", "B", PortType.Number), I("dist", "Lệch so với màu chuẩn", PortType.Number) },
                N("refR", "Màu chuẩn R", "-1"), N("refG", "Màu chuẩn G", "-1"), N("refB", "Màu chuẩn B", "-1"), N("tol", "Lệch tối đa (0 = không kiểm)", "0"));
            yield return V("color", "Xử lý màu", "Nhận dạng màu", "◕", "CogColorMatchTool", new[] { I("img", "Ảnh màu", PortType.Image), Roi },
                new[] { I("name", "Màu khớp nhất", PortType.String), I("score", "Điểm khớp", PortType.Number) },
                N("minScore", "Điểm khớp tối thiểu", "0.5"), T("expect", "Màu mong đợi (trống = không kiểm)", ""));

            // ---- Phát hiện lỗi (VisionPro OCVMax, Caliper, PatInspect) ----
            yield return V("ocv", "Phát hiện lỗi", "Kiểm tra ký tự (OCV)", "Ⓐ", "CogOCVMaxTool", new[] { Img, Roi },
                new[] { I("pass", "Đạt", PortType.Bool), I("score", "Điểm kiểm tra", PortType.Number) }, N("minScore", "Điểm tối thiểu", "0.5"));
            yield return V("arcdef", "Phát hiện lỗi", "Lỗi cạnh cung", "◜", "CogFindCircleTool", new[] { Img },
                new[] { I("count", "Số điểm lỗi", PortType.Number), I("maxDev", "Lệch lớn nhất", PortType.Number), I("circle", "Đường tròn", PortType.Geometry) },
                N("tol", "Lệch cho phép", "2", "px"), N("maxCount", "Số điểm lỗi cho phép", "0"));
            yield return V("linedef", "Phát hiện lỗi", "Lỗi cạnh thẳng", "⌇", "CogFindLineTool", new[] { Img },
                new[] { I("count", "Số điểm lỗi", PortType.Number), I("maxDev", "Lệch lớn nhất", PortType.Number), I("line", "Đường", PortType.Geometry) },
                N("tol", "Lệch cho phép", "2", "px"), N("maxCount", "Số điểm lỗi cho phép", "0"));
            yield return V("defcontrast", "Phát hiện lỗi", "Tương phản lỗi", "◩", "CogPatInspectTool", new[] { Img, I("pose", "Pose (căn theo chi tiết)", PortType.Pose, true) },
                new[] { I("count", "Số vùng lỗi", PortType.Number), I("maxArea", "Diện tích lỗi lớn nhất", PortType.Number), I("img", "Ảnh sai khác", PortType.Image) },
                N("thresh", "Ngưỡng sai khác", "40"), N("minArea", "Diện tích lỗi tối thiểu", "20", "px"), N("maxCount", "Số vùng lỗi cho phép", "0"));

            // ---- Học sâu (OpenCV DNN, mô hình ONNX) ----
            var model = new ParamSpec("model", "File mô hình (.onnx)", ParamKind.Text, "") { Browse = "file:Mô hình ONNX (*.onnx)|*.onnx" };
            yield return O("dlcls", "Học sâu", "Phân loại ảnh", "🧠", new[] { Img, Roi },
                new[] { I("cls", "Lớp", PortType.String), I("score", "Độ tin cậy", PortType.Number), I("idx", "Chỉ số lớp", PortType.Number) },
                model, T("labels", "Tên lớp (cách nhau dấu phẩy)", "OK,NG"), N("size", "Cỡ ảnh vào mô hình", "224", "px"),
                T("okClass", "Lớp được coi là OK (trống = không kiểm)", "OK"), N("minScore", "Độ tin cậy tối thiểu", "0.5"));
            yield return O("dldet", "Học sâu", "Phát hiện đối tượng", "▣", new[] { Img, Roi },
                new[] { I("count", "Số đối tượng", PortType.Number), I("boxes", "Các khung", PortType.List), I("best", "Lớp tin cậy nhất", PortType.String) },
                model, T("labels", "Tên lớp (cách nhau dấu phẩy)", "loi"), N("size", "Cỡ ảnh vào mô hình", "640", "px"),
                N("conf", "Ngưỡng tin cậy", "0.5"), N("maxCount", "Số đối tượng cho phép", "0"));
            yield return O("dlseg", "Học sâu", "Phân vùng ảnh", "▩", new[] { Img, Roi },
                new[] { I("img", "Ảnh vùng (mặt nạ)", PortType.Image), I("ratio", "Tỉ lệ vùng (%)", PortType.Number), I("area", "Diện tích vùng", PortType.Number) },
                model, N("cls", "Lớp cần đo (chỉ số)", "1"), N("size", "Cỡ ảnh vào mô hình", "512", "px"), N("maxRatio", "Tỉ lệ vùng tối đa % (0 = không kiểm)", "0"));
            yield return O("dlanom", "Học sâu", "Phát hiện bất thường", "⚠", new[] { Img, Roi },
                new[] { I("score", "Điểm bất thường", PortType.Number), I("img", "Bản đồ bất thường", PortType.Image) },
                model, N("size", "Cỡ ảnh vào mô hình", "256", "px"), N("thresh", "Ngưỡng bất thường", "0.5"));
        }
    }

    // ================= Thiết bị: chạy trong app (không cần thư viện ảnh) =================

    /// <summary>Thu nhiều ảnh: chụp N ảnh liên tiếp từ camera đã chọn (vd chụp nhiều lần với đèn khác nhau, lấy ảnh rõ nhất).</summary>
    public sealed class MultiGrabNode : AppNode
    {
        public MultiGrabNode() : base("multi", "Thu nhận ảnh", "Thu nhiều ảnh", "⧈") { }
        public override string ToolName => "Camera";
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            Out("img", "Ảnh cuối", PortType.Image), Out("img1", "Ảnh 1", PortType.Image), Out("imgs", "Các ảnh", PortType.List), Out("count", "Số ảnh", PortType.Number),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Pick("cam", "Camera", "CAM1", "CAM2", "CAM3", "CAM4"), Num("count", "Số ảnh", "3"), Num("interval", "Cách nhau", "100", "ms"),
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "cam")} × {ParamDisplay(n, "count")}";

        public override NodeResult Execute(NodeContext ctx)
        {
            var grab = FrameImaging.Grab;
            if (grab == null) return Err("Chưa có camera (app chưa gán nguồn chụp)");
            var n = Math.Max(1, Math.Min(20, (int)ctx.Number("count")));
            var gap = Math.Max(0, (int)ctx.Number("interval"));
            var list = new List<object>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                for (var i = 0; i < n; i++)
                {
                    if (i > 0 && gap > 0) Thread.Sleep(gap);
                    var f = grab(ctx.Text("cam")) ?? throw new InvalidOperationException("Không chụp được ảnh");
                    list.Add(f.Image is Simulated.SimulatedPart ? (object)f : f.Image);
                }
            }
            catch (Exception ex) { return Err($"{ctx.Text("cam")}: {ex.Message}"); }
            var res = NodeResult.Of(NodeStatus.Ok, $"{list.Count} ảnh từ {ctx.Text("cam")}", sw.Elapsed.TotalMilliseconds);
            res.Outputs["img"] = list[list.Count - 1]; res.Outputs["img1"] = list[0]; res.Outputs["imgs"] = list; res.Outputs["count"] = (double)list.Count;
            return res;
        }
    }

    /// <summary>
    /// Nguồn sáng: gửi lệnh ASCII tới bộ điều khiển đèn qua cổng COM (vd OPT "SA0255#", CCS, Hikrobot). Mẫu lệnh dùng
    /// {ch} (kênh) và {v} (độ sáng), có định dạng {v:000}. Gửi mỗi lần module chạy (trước module chụp ảnh).
    /// </summary>
    public sealed class LightNode : AppNode
    {
        public LightNode() : base("light", "Thu nhận ảnh", "Nguồn sáng", "💡") { }
        public override string ToolName => "Cổng COM";
        private static readonly object Lock = new object();
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("v", "Độ sáng (thay tham số)", PortType.Number, true) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Txt("port", "Cổng COM", "COM5"), Num("baud", "Tốc độ baud", "9600"), Num("ch", "Kênh", "1"), Num("v", "Độ sáng (0–255)", "200"),
            Txt("cmd", "Mẫu lệnh", "S{ch:A}{v:0000}#"), Num("delay", "Chờ sau khi gửi", "20", "ms"),
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "port")} · kênh {ParamDisplay(n, "ch")} = {ParamDisplay(n, "v")}";

        /// <summary>Lệnh theo mẫu: {ch} số kênh, {ch:A} kênh dạng chữ (1 → A), {v} / {v:0000} độ sáng.</summary>
        public static string Command(string template, int ch, int v)
        {
            var s = template ?? "";
            s = s.Replace("{ch:A}", ((char)('A' + Math.Max(0, ch - 1))).ToString()).Replace("{ch}", ch.ToString());
            var i = s.IndexOf("{v", StringComparison.Ordinal);
            while (i >= 0)
            {
                var close = s.IndexOf('}', i);
                if (close < 0) break;
                var f = s.Substring(i + 2, close - i - 2).TrimStart(':');
                s = s.Substring(0, i) + (f.Length > 0 ? v.ToString(f) : v.ToString()) + s.Substring(close + 1);
                i = s.IndexOf("{v", StringComparison.Ordinal);
            }
            return AssembleNode.Unescape(s);
        }

        public override NodeResult Execute(NodeContext ctx)
        {
            var v = (int)Math.Round(Fmt.D(ctx.In("v")) ?? ctx.Number("v"));
            v = Math.Max(0, Math.Min(255, v));
            var cmd = Command(ctx.Text("cmd"), (int)ctx.Number("ch"), v);
            var shown = cmd.Replace("\r", "\\r").Replace("\n", "\\n");
            if (ctx.HoldImage) return NodeResult.Of(NodeStatus.Ok, $"\"{shown}\" (chạy lại — không gửi)", 0);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                lock (Lock)
                    using (var port = new SerialPort(ctx.Text("port").Trim(), (int)ctx.Number("baud")) { WriteTimeout = 500 })
                    {
                        port.Open();
                        port.Write(cmd);
                    }
                var delay = (int)ctx.Number("delay");
                if (delay > 0) Thread.Sleep(Math.Min(delay, 2000));
            }
            catch (Exception ex) { return Err($"{ctx.Text("port")}: {ex.Message}"); }
            return NodeResult.Of(NodeStatus.Ok, $"Đã gửi \"{shown}\" → {ctx.Text("port")}", sw.Elapsed.TotalMilliseconds);
        }
    }

    /// <summary>IO camera: bật / tắt một line output của camera (đèn, xi lanh đánh dấu…). Cần camera có IO (MVS).</summary>
    public sealed class CameraIoNode : AppNode
    {
        public CameraIoNode() : base("camio", "Giao tiếp", "IO camera", "⏻") { }
        public override string ToolName => "Camera IO";
        public override IReadOnlyList<PortSpec> Inputs { get; } = new[] { In("on", "Bật (thay tham số)", PortType.Bool, true) };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            Pick("cam", "Camera", "CAM1", "CAM2", "CAM3", "CAM4"), Num("line", "Line output", "1"), Pick("state", "Trạng thái", "Bật", "Tắt", "Xung"), Num("pulse", "Độ dài xung", "100", "ms"),
        };
        public override string Describe(FlowNode n) => $"{ParamDisplay(n, "cam")} line {ParamDisplay(n, "line")} · {ParamDisplay(n, "state")}";

        public override NodeResult Execute(NodeContext ctx)
        {
            var set = FrameImaging.SetOutput;
            if (set == null) return Err("Chưa có camera (app chưa gán IO camera)");
            var cam = ctx.Text("cam"); var line = (int)ctx.Number("line"); var state = ctx.Text("state");
            var on = ctx.In("on") is bool b ? b : state != "Tắt";
            try
            {
                set(cam, line, on);
                if (state == "Xung" && on) { Thread.Sleep(Math.Max(1, Math.Min(5000, (int)ctx.Number("pulse")))); set(cam, line, false); }
            }
            catch (Exception ex) { return Err($"{cam}: {ex.Message}"); }
            return NodeResult.Of(NodeStatus.Ok, $"{cam} line {line} = {(state == "Xung" && on ? "xung" : on ? "bật" : "tắt")}", 0.5);
        }
    }
}
