using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ID;
using Cognex.VisionPro.ImageProcessing;
using Cognex.VisionPro.OCRMax;
using Cognex.VisionPro.PMAlign;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Settings;

namespace VisionApp.Flow.VisionPro
{
    /// <summary>
    /// Đổi tọa độ giữa pixel ảnh ("#", gốc của cây hệ tọa độ) và một không gian của ảnh (mặc định "." = không gian đang chọn,
    /// vd hệ tọa độ Fixture). ROI của tool VisionPro nằm trong không gian ".", còn khung ảnh của app vẽ theo pixel.
    /// </summary>
    internal sealed class CogSpace
    {
        private readonly ICogTransform2D _toPixel, _fromPixel;

        public CogSpace(ICogImage image, string space = ".")
        {
            if (image == null) return;
            if (string.IsNullOrEmpty(space)) space = ".";
            try { _toPixel = image.GetTransform("#", space); _fromPixel = image.GetTransform(space, "#"); }
            catch { _toPixel = _fromPixel = null; } // tên không gian lạ → coi như pixel
        }

        public PointD ToPixel(double x, double y)
        {
            if (_toPixel == null) return new PointD(x, y);
            _toPixel.MapPoint(x, y, out var px, out var py);
            return new PointD(px, py);
        }

        public PointD FromPixel(PointD p)
        {
            if (_fromPixel == null) return p;
            _fromPixel.MapPoint(p.X, p.Y, out var x, out var y);
            return new PointD(x, y);
        }

        private static double Dist(PointD a, PointD b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Vùng VisionPro → hình theo pixel. null nếu vùng là kiểu app chưa sửa được (đa giác, vành khuyên…).</summary>
        public static RoiGeometry Read(object region, ICogImage image)
        {
            switch (region)
            {
                case null: return new RoiGeometry { Shape = RoiShape.Whole };
                case CogRectangleAffine ra:
                {
                    var s = new CogSpace(image, ra.SelectedSpaceName);
                    return RoiGeometry.FromCorners(s.ToPixel(ra.CornerOriginX, ra.CornerOriginY), s.ToPixel(ra.CornerXX, ra.CornerXY), s.ToPixel(ra.CornerYX, ra.CornerYY));
                }
                case CogRectangle r:
                {
                    var s = new CogSpace(image, r.SelectedSpaceName);
                    return RoiGeometry.FromCorners(s.ToPixel(r.X, r.Y), s.ToPixel(r.X + r.Width, r.Y), s.ToPixel(r.X, r.Y + r.Height));
                }
                case CogCircle c:
                {
                    var s = new CogSpace(image, c.SelectedSpaceName);
                    var center = s.ToPixel(c.CenterX, c.CenterY);
                    return RoiGeometry.Circle(center.X, center.Y, Dist(center, s.ToPixel(c.CenterX + c.Radius, c.CenterY)));
                }
                default: return null;
            }
        }

        /// <summary>Hình theo pixel → vùng VisionPro trong không gian "." của ảnh (Whole → null = cả ảnh).</summary>
        public static ICogRegion Write(RoiGeometry g, ICogImage image)
        {
            if (g == null || g.Shape == RoiShape.Whole) return null;
            var s = new CogSpace(image);
            if (g.Shape == RoiShape.Circle)
            {
                var c = s.FromPixel(new PointD(g.CX, g.CY));
                var edge = s.FromPixel(new PointD(g.CX + g.R, g.CY));
                var circle = new CogCircle { SelectedSpaceName = "." };
                circle.SetCenterRadius(c.X, c.Y, Math.Max(1e-3, Dist(c, edge)));
                return circle;
            }
            return WriteRect(g, image);
        }

        /// <summary>Vùng có tên (tọa độ ".") → vùng VisionPro trong không gian ".".</summary>
        public static ICogRegion ToCog(NamedRegion r)
        {
            if (r.Shape == RoiShape.Circle)
            {
                var c = new CogCircle { SelectedSpaceName = "." };
                c.SetCenterRadius(r.CX, r.CY, Math.Max(1e-3, r.R));
                return c;
            }
            var a = new CogRectangleAffine { SelectedSpaceName = "." };
            a.SetCenterLengthsRotationSkew(r.CX, r.CY, Math.Max(1e-3, r.W), Math.Max(1e-3, r.H), r.Angle, 0);
            return a;
        }

        /// <summary>Vùng VisionPro (không gian ".") → vùng có tên; null nếu kiểu vùng lạ.</summary>
        public static NamedRegion ToNamed(string name, ICogRegion region)
        {
            var g = Read(region, null);
            return g == null || g.Shape == RoiShape.Whole ? null : NamedRegion.From(name, g);
        }

        public static CogRectangleAffine WriteRect(RoiGeometry g, ICogImage image)
        {
            var s = new CogSpace(image);
            var k = g.Corners();
            var o = s.FromPixel(k[0]); var x = s.FromPixel(k[1]); var y = s.FromPixel(k[3]);
            var r = new CogRectangleAffine { SelectedSpaceName = "." };
            r.SetOriginCornerXCornerY(o.X, o.Y, x.X, x.Y, y.X, y.Y);
            return r;
        }
    }

    /// <summary>
    /// Tham số cũ trong flow JSON (ParamSpec.ToolOwned) ghi vào tool. Chỉ các tham số trước đây thật sự được áp dụng mới được ghi;
    /// tham số chưa từng có tác dụng (góc PatMax, phép lọc, số caliper, loại mã) chỉ bị bỏ để không đổi hành vi sản xuất.
    /// </summary>
    internal static class LegacyParams
    {
        public static void Apply(string type, object tool, Func<string, bool> has, Func<string, double> num, Func<string, string> text)
        {
            switch (tool)
            {
                case CogPMAlignTool pm when type == "patmax":
                    if (has("minScore")) pm.RunParams.AcceptThreshold = Clamp(num("minScore"), 0, 1);
                    if (has("count")) pm.RunParams.ApproximateNumberToFind = Math.Max(1, (int)num("count"));
                    break;
                case CogFixtureTool fx when type == "fixture":
                    if (has("space") && !string.IsNullOrWhiteSpace(text("space"))) fx.RunParams.FixturedSpaceName = text("space").Trim();
                    break;
                case CogCaliperTool ca when type == "caliper":
                    if (has("mode")) ca.RunParams.EdgeMode = text("mode") == "Một cạnh" ? CogCaliperEdgeModeConstants.SingleEdge : CogCaliperEdgeModeConstants.Pair;
                    if (has("contrast")) ca.RunParams.ContrastThreshold = Math.Max(0, num("contrast"));
                    break;
                case CogBlobTool bl when type == "blob":
                    var seg = bl.RunParams.SegmentationParams;
                    if (has("thr")) { seg.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold; seg.HardFixedThreshold = (int)Clamp(num("thr"), 0, 255); }
                    if (has("polarity")) seg.Polarity = text("polarity") == "Sáng trên nền tối" ? CogBlobSegmentationPolarityConstants.LightBlobs : CogBlobSegmentationPolarityConstants.DarkBlobs;
                    if (has("minArea")) bl.RunParams.ConnectivityMinPixels = Math.Max(1, (int)num("minArea"));
                    break;
                case CogImageConvertTool cv when type == "convert":
                    if (has("mode") && Enum.TryParse(text("mode"), out CogImageConvertRunModeConstants m)) cv.RunParams.RunMode = m;
                    break;
            }
        }

        /// <summary>
        /// Chuyển tham số cũ (chưa liên kết 🔗) vào tool rồi xóa khỏi node. Trả true nếu có thay đổi (cần lưu flow và .vpp).
        /// Tham số đang liên kết 🔗 giữ nguyên: vẫn ghi đè vào tool mỗi lần chạy.
        /// </summary>
        /// <param name="alreadyMigrated">
        /// Tool đã nhận tham số cũ từ trước (flow chưa được lưu sau lần chuyển đó) → chỉ xóa khóa cũ, không ghi đè giá trị đã chỉnh trong panel.
        /// </param>
        public static bool Migrate(FlowNode node, IEnumerable<ParamSpec> specs, object tool, bool alreadyMigrated = false)
        {
            var keys = specs.Where(p => p.ToolOwned && node.Params.ContainsKey(p.Id) && !node.Bindings.ContainsKey(p.Id)).Select(p => p.Id).ToList();
            if (keys.Count == 0) return false;
            if (!alreadyMigrated) Apply(node.Type, tool, keys.Contains,
                id => double.TryParse(node.Params[id], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0,
                id => node.Params[id]);
            foreach (var k in keys) node.Params.Remove(k);
            return true;
        }

        public static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));
    }

    internal static class ToolFieldExtensions
    {
        public static ToolField AsAdvanced(this ToolField f) { f.Advanced = true; return f; }
    }

    /// <summary>Dựng ToolSettings (schema trung lập) cho tool VisionPro của một node.</summary>
    internal static class VisionProSettings
    {
        /// <summary>Ảnh vào hiện tại của node; đổi sau mỗi lần chạy (ảnh thử khác, Pose khác) mà không phải dựng lại panel.</summary>
        internal sealed class InputRef
        {
            public ICogImage Image { get; set; }
            public static ICogImage ImageOf(IDictionary<string, object> inputs)
            {
                object v = null;
                inputs?.TryGetValue("img", out v);
                return v as ICogImage ?? (v as FrameInput)?.Image as ICogImage;
            }
        }

        private const double Deg = Math.PI / 180;

        public static ToolSettings Build(VisionProToolStore store, NodeRegistry registry, FlowDocument doc, FlowNode node, IDictionary<string, object> inputs)
        {
            var src = new InputRef { Image = InputRef.ImageOf(inputs) };
            // Chỉ khóa vùng khi cổng ROI thật sự đưa vào một vùng (dây nối tới cổng không có dữ liệu thì node vẫn dùng vùng của tool)
            object roiIn = null;
            inputs?.TryGetValue("roi", out roiIn);
            var roiLinked = roiIn is ICogRegion;

            var s = new ToolSettings { ImageWidth = src.Image?.Width ?? 0, ImageHeight = src.Image?.Height ?? 0, Save = () => store.Save(doc, node) };
            s.UpdateInputs = inp =>
            {
                var image = InputRef.ImageOf(inp);
                if (image == null) return;
                src.Image = image;
                s.ImageWidth = image.Width; s.ImageHeight = image.Height;
            };
            object tool;
            switch (node.Type)
            {
                case "patmax": tool = PatMax(s, store.Get<CogPMAlignTool>(doc, node), src, roiLinked); break;
                case "blob": tool = Blob(s, store.Get<CogBlobTool>(doc, node), src, roiLinked); break;
                case "caliper": tool = Caliper(s, store.Get<CogCaliperTool>(doc, node), src, roiLinked); break;
                case "fixture": tool = Fixture(s, store.Get<CogFixtureTool>(doc, node), doc.LinkInto(node.Id, "pose") != null, src); break;
                case "histogram":
                    var hi = store.Get<CogHistogramTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng đo", () => hi.Region, r => hi.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    tool = hi; break;
                case "convert": tool = Convert(s, store.Get<CogImageConvertTool>(doc, node)); break;
                case "idtool": tool = Id(s, store.Get<CogIDTool>(doc, node), src, roiLinked, node); break;
                case "findline": tool = FindLine(s, store.Get<CogFindLineTool>(doc, node), src); break;
                case "findcircle": tool = FindCircle(s, store.Get<CogFindCircleTool>(doc, node), src); break;
                case "filter":
                    var ip = store.Get<CogIPOneImageTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng xử lý", () => ip.Region, r => ip.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    s.Status = () => (ip.Operators?.Count ?? 0) == 0 ? "Chưa có phép xử lý · thêm bằng \"Nâng cao…\"" : $"{ip.Operators.Count} phép xử lý · sửa chuỗi phép bằng \"Nâng cao…\"";
                    tool = ip; break;
                case "ocr":
                    var oc = store.Get<CogOCRMaxTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng chữ", () => oc.Region, r => oc.Region = r as CogRectangleAffine, src, roiLinked, RoiShape.Rectangle));
                    s.Status = () => "Train font bằng \"Nâng cao…\"";
                    tool = oc; break;
                // ---- đợt 2 ----
                case "rect": case "quad": case "peak": tool = Blob(s, store.Get<CogBlobTool>(doc, node), src, roiLinked); break;
                case "arcdef": tool = FindCircle(s, store.Get<CogFindCircleTool>(doc, node), src); break;
                case "linedef": tool = FindLine(s, store.Get<CogFindLineTool>(doc, node), src); break;
                case "multiline":
                    var ml = store.Get<Cognex.VisionPro.MultiLineFinder.CogMultiLineFinderTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng tìm", () => ml.Region, r => ml.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle));
                    s.Status = () => "Tham số tìm đường (độ dài, tương phản…) ở \"Nâng cao…\"";
                    tool = ml; break;
                case "morph": case "binary": case "shade": case "normalize":
                    var op1 = store.Get<CogIPOneImageTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng xử lý", () => op1.Region, r => op1.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    tool = op1; break;
                case "clarity":
                    var sh = store.Get<Cognex.VisionPro.ImageProcessing.CogImageSharpnessTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng đánh giá", () => sh.Region, r => sh.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    tool = sh; break;
                case "colormeas":
                    var cmh = store.Get<CogHistogramTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng đo màu", () => cmh.Region, r => cmh.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    tool = cmh; break;
                case "colorext":
                    var ce = store.Get<Cognex.VisionPro.ColorExtractor.CogColorExtractorTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng", () => ce.Region, r => ce.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    s.Status = () => "Chọn màu cần trích bằng \"Nâng cao…\"";
                    tool = ce; break;
                case "color":
                    var cmt = store.Get<Cognex.VisionPro.ColorMatch.CogColorMatchTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng", () => cmt.Region, r => cmt.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                    s.Status = () => "Thêm màu mẫu (tên + vùng màu) bằng \"Nâng cao…\"";
                    tool = cmt; break;
                case "ocv":
                    var ov = store.Get<Cognex.VisionPro.OCVMax.CogOCVMaxTool>(doc, node);
                    s.Regions.Add(Region("region", "Vùng chữ", () => ov.Region, r => ov.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle));
                    s.Status = () => "Nhập chữ mẫu + train bằng \"Nâng cao…\"";
                    tool = ov; break;
                case "calboard": case "distort":
                    var cb = store.Get<CogCalibCheckerboardTool>(doc, node);
                    var warp = node.Type == "distort";
                    s.Status = () => cb.Calibration.Calibrated ? $"Đã hiệu chuẩn · {cb.Calibration.NumPoints} điểm · sai số {cb.Calibration.ComputedRMSError:0.0000} mm" : "Chưa hiệu chuẩn — đặt bàn cờ vào ảnh rồi bấm Hiệu chuẩn";
                    s.Actions.Add(new ToolAction("calibrate", "Hiệu chuẩn", () =>
                    {
                        var tile = node.Params.TryGetValue("tile", out var t) && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var tv) ? tv : 5;
                        string msg;
                        try { msg = VpCheckerboardNode.Calibrate(cb, src.Image, tile, warp); } catch (Exception ex) { msg = "Lỗi hiệu chuẩn: " + ex.Message; }
                        store.Save(doc, node);
                        return msg;
                    }) { Tip = "Dùng ảnh bàn cờ đang xem; cạnh ô lấy từ tham số" });
                    tool = cb; break;
                case "defcontrast":
                    var pi = store.Get<Cognex.VisionPro.PatInspect.CogPatInspectTool>(doc, node);
                    s.Regions.Add(Region("train", "Vùng kiểm tra", () => pi.Pattern.TrainRegion, r => pi.Pattern.TrainRegion = r, src, false, RoiShape.Rectangle, RoiShape.Circle));
                    s.Status = () => pi.Pattern.Trained ? "Đã có mẫu chuẩn · đổi vùng kiểm tra thì bấm Lấy mẫu chuẩn lại" : "Chưa có mẫu chuẩn — đặt chi tiết tốt rồi bấm Lấy mẫu chuẩn";
                    s.Actions.Add(new ToolAction("train", "Lấy mẫu chuẩn", () =>
                    {
                        string msg;
                        try { msg = VpContrastDefectNode.TrainGolden(pi, src.Image); } catch (Exception ex) { msg = "Lỗi lấy mẫu: " + ex.Message; }
                        store.Save(doc, node);
                        return msg;
                    }) { Tip = "Ảnh đang xem là ảnh chi tiết tốt" });
                    tool = pi; break;
                default: return null;
            }
            if (registry.TryGet(node.Type, out var type) && LegacyParams.Migrate(node, type.Params, tool, store.IsMigrated(doc, node)))
            {
                s.MigratedLegacy = true;
                store.Save(doc, node);
                store.MarkMigrated(doc, node);
            }
            return s;
        }

        // ---------------- helpers ----------------

        private static ToolField Num(string id, string label, Func<double> get, Action<double> set, double min, double max, double step = 1, int decimals = 0, string unit = null, string tip = null) =>
            new ToolField(id, label, FieldKind.Number)
            {
                Min = min, Max = max, Step = step, Decimals = decimals, Unit = unit, Tip = tip,
                Get = () => get(), Set = o => set(LegacyParams.Clamp(System.Convert.ToDouble(o, CultureInfo.InvariantCulture), min, max)),
            };

        private static ToolField Choice<T>(string id, string label, (string Label, T Value)[] options, Func<T> get, Action<T> set, string tip = null) =>
            new ToolField(id, label, FieldKind.Choice)
            {
                Options = options.Select(o => o.Label).ToArray(), Tip = tip,
                Get = () => { var cur = get(); return options.FirstOrDefault(o => Equals(o.Value, cur)).Label ?? cur?.ToString(); },
                Set = o => { var hit = options.FirstOrDefault(x => x.Label == (string)o); if (hit.Label != null) set(hit.Value); },
            };

        private static ToolField Bool(string id, string label, Func<bool> get, Action<bool> set) =>
            new ToolField(id, label, FieldKind.Bool) { Get = () => get(), Set = o => set((bool)o) };

        private static ToolRegion Region(string id, string label, Func<object> get, Action<ICogRegion> set, InputRef src, bool fromPort, params RoiShape[] shapes) =>
            new ToolRegion(id, label, shapes)
            {
                FromPort = fromPort,
                Tip = fromPort ? "Vùng lấy từ cổng ROI đang nối" : null,
                Get = () => CogSpace.Read(get(), src.Image),
                Set = g => set(CogSpace.Write(g, src.Image)),
            };

        private static readonly (string, CogCaliperPolarityConstants)[] Polarities =
        {
            ("Tối → sáng", CogCaliperPolarityConstants.DarkToLight),
            ("Sáng → tối", CogCaliperPolarityConstants.LightToDark),
            ("Bất kỳ", CogCaliperPolarityConstants.DontCare),
        };

        // ---------------- tools ----------------

        private static object PatMax(ToolSettings s, CogPMAlignTool pm, InputRef src, bool roiLinked)
        {
            var rp = pm.RunParams;
            s.Fields.Add(Num("minScore", "Score tối thiểu", () => rp.AcceptThreshold, x => rp.AcceptThreshold = x, 0, 1, 0.01, 2,
                tip: "Kết quả có score thấp hơn bị bỏ"));
            s.Fields.Add(Num("angle", "Góc cho phép", () => rp.ZoneAngle.Configuration == CogPMAlignZoneConstants.LowHigh ? Math.Round(rp.ZoneAngle.High / Deg, 1) : 0,
                x =>
                {
                    if (x <= 0) { rp.ZoneAngle.Configuration = CogPMAlignZoneConstants.Nominal; rp.ZoneAngle.Nominal = 0; }
                    else { rp.ZoneAngle.Configuration = CogPMAlignZoneConstants.LowHigh; rp.ZoneAngle.Low = -x * Deg; rp.ZoneAngle.High = x * Deg; }
                }, 0, 180, 1, 0, "±°", "0 = chỉ tìm đúng góc lúc train"));
            s.Fields.Add(Num("scale", "Co giãn cho phép", () => rp.ZoneScale.Configuration == CogPMAlignZoneConstants.LowHigh ? Math.Round((rp.ZoneScale.High - 1) * 100, 1) : 0,
                x =>
                {
                    if (x <= 0) { rp.ZoneScale.Configuration = CogPMAlignZoneConstants.Nominal; rp.ZoneScale.Nominal = 1; }
                    else { rp.ZoneScale.Configuration = CogPMAlignZoneConstants.LowHigh; rp.ZoneScale.Low = 1 - x / 100; rp.ZoneScale.High = 1 + x / 100; }
                }, 0, 50, 1, 0, "±%"));
            s.Fields.Add(Num("count", "Số kết quả", () => rp.ApproximateNumberToFind, x => rp.ApproximateNumberToFind = Math.Max(1, (int)x), 1, 100));
            s.Fields.Add(Num("timeout", "Giới hạn thời gian", () => rp.TimeoutEnabled ? rp.Timeout : 0,
                x => { rp.TimeoutEnabled = x > 0; if (x > 0) rp.Timeout = x; }, 0, 10000, 10, 0, "ms", "0 = không giới hạn"));
            s.Fields.Add(Num("contrast", "Tương phản tối thiểu", () => rp.ContrastThreshold, x => rp.ContrastThreshold = x, 0, 255, 1, 0,
                tip: "Bỏ kết quả có tương phản thấp hơn") .AsAdvanced());
            s.Fields.Add(Num("outside", "Cho phép nằm ngoài vùng", () => Math.Round(rp.OutsideRegionThreshold * 100, 1), x => rp.OutsideRegionThreshold = x / 100, 0, 100, 1, 0, "%",
                "Phần mẫu được phép nằm ngoài vùng tìm") .AsAdvanced());
            s.Fields.Add(Bool("clutter", "Tính cả nhiễu vào score", () => rp.ScoreUsingClutter, x => rp.ScoreUsingClutter = x).AsAdvanced());
            s.Fields.Add(Choice("runAlgo", "Thuật toán chạy", new[]
            {
                ("Tốt nhất đã train", CogPMAlignRunAlgorithmConstants.BestTrained),
                ("PatMax (chính xác)", CogPMAlignRunAlgorithmConstants.PatMax),
                ("PatQuick (nhanh)", CogPMAlignRunAlgorithmConstants.PatQuick),
            }, () => rp.RunAlgorithm, x => rp.RunAlgorithm = x).AsAdvanced());

            s.Regions.Add(Region("search", "Vùng tìm", () => pm.SearchRegion, r => pm.SearchRegion = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));

            // Vùng mẫu: sửa trên khung ảnh chỉ đổi bản nháp; chỉ khi bấm Train mới ghi vào pattern (tránh làm mất pattern đang chạy).
            var p = pm.Pattern;
            s.Fields.Add(Choice("trainAlgo", "Thuật toán train", new[]
            {
                ("PatMax + PatQuick", CogPMAlignTrainAlgorithmConstants.PatMaxAndPatQuick),
                ("PatMax", CogPMAlignTrainAlgorithmConstants.PatMax),
                ("PatQuick", CogPMAlignTrainAlgorithmConstants.PatQuick),
            }, () => p.TrainAlgorithm, x => p.TrainAlgorithm = x, "Đổi xong cần bấm Train lại").AsAdvanced());
            s.Fields.Add(Bool("ignorePol", "Bỏ qua cực tính", () => p.IgnorePolarity, x => p.IgnorePolarity = x).AsAdvanced());
            var trainSpace = p.TrainImage ?? src.Image;
            // Tool mới có sẵn vùng train 100×50 ở gốc (0,0) → chưa train thì đặt vùng mẫu giữa ảnh cho dễ thấy
            var pending = (p.Trained && p.TrainRegion != null ? CogSpace.Read(p.TrainRegion, trainSpace) : null)
                          ?? (src.Image != null ? RoiGeometry.Default(RoiShape.Rectangle, src.Image.Width, src.Image.Height) : null);
            s.Regions.Add(new ToolRegion("train", "Vùng mẫu (train)", RoiShape.Rectangle)
            {
                Tip = "Kéo vùng bao chi tiết rồi bấm Train",
                Get = () => pending,
                Set = g => pending = g,
            });
            s.Actions.Add(new ToolAction("train", "Train pattern", () =>
            {
                if (src.Image == null) return "Chưa có ảnh vào: chạy flow (F5) hoặc chọn ảnh thử trước";
                if (pending == null || pending.W < 8 || pending.H < 8) return "Vùng mẫu quá nhỏ";
                var region = CogSpace.WriteRect(pending, src.Image);
                var center = new CogSpace(src.Image).FromPixel(new PointD(pending.CX, pending.CY));
                p.TrainImage = src.Image;
                p.TrainRegion = region;
                p.Origin = new CogTransform2DLinear { TranslationX = center.X, TranslationY = center.Y };
                p.Train();
                return p.Trained ? $"Đã train pattern · {pending.W:0}×{pending.H:0} px" : "Train không thành công";
            }) { Tip = "Train pattern từ ảnh vào hiện tại, gốc tọa độ đặt ở tâm vùng mẫu" });
            const string vpp = "Mô hình VisionPro (*.vpp)|*.vpp";
            s.Actions.Add(new ToolAction("load", "Nạp mô hình…", vpp, false, path =>
            {
                var o = CogSerializer.LoadObjectFromFile(path);
                var pat = o as CogPMAlignPattern ?? (o as CogPMAlignTool)?.Pattern;
                if (pat == null) return "Tệp không chứa mô hình PatMax (CogPMAlignTool / CogPMAlignPattern)";
                if (!pat.Trained) return "Mô hình trong tệp chưa train";
                pm.Pattern = pat; p = pat;
                pending = p.TrainRegion != null ? CogSpace.Read(p.TrainRegion, p.TrainImage) : pending;
                return "Đã nạp mô hình từ " + System.IO.Path.GetFileName(path);
            }) { Tip = "Nạp pattern đã train từ tệp .vpp (CogPMAlignTool hoặc CogPMAlignPattern), vd từ máy khác" });
            s.Actions.Add(new ToolAction("export", "Xuất mô hình…", vpp, true, path =>
            {
                if (!p.Trained) return "Pattern chưa train";
                CogSerializer.SaveObjectToFile(p, path);
                return "Đã xuất mô hình ra " + System.IO.Path.GetFileName(path);
            }) { Tip = "Lưu pattern đã train ra tệp .vpp để dùng ở luồng / máy khác" });
            s.Status = () => p.Trained
                ? $"Pattern đã train" + (p.TrainRegion is CogRectangleAffine tr ? $" · {tr.SideXLength:0}×{tr.SideYLength:0}" : "")
                : "Pattern chưa train · kéo vùng mẫu rồi bấm Train";
            return pm;
        }

        private static object Blob(ToolSettings s, CogBlobTool bl, InputRef src, bool roiLinked)
        {
            var rp = bl.RunParams;
            var seg = rp.SegmentationParams;
            s.Fields.Add(Choice("polarity", "Cực tính", new[] { ("Tối trên nền sáng", CogBlobSegmentationPolarityConstants.DarkBlobs), ("Sáng trên nền tối", CogBlobSegmentationPolarityConstants.LightBlobs) },
                () => seg.Polarity, x => seg.Polarity = x));
            s.Fields.Add(Choice("thrMode", "Kiểu ngưỡng", new[]
            {
                ("Cố định", CogBlobSegmentationModeConstants.HardFixedThreshold),
                ("Tương đối (theo histogram)", CogBlobSegmentationModeConstants.HardRelativeThreshold),
                ("Tự động (động)", CogBlobSegmentationModeConstants.HardDynamicThreshold),
            }, () => seg.Mode, x => seg.Mode = x, "Tương đối: tự thích nghi khi ánh sáng thay đổi"));
            s.Fields.Add(Num("thr", "Ngưỡng", () => seg.HardFixedThreshold,
                x => { seg.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold; seg.HardFixedThreshold = (int)x; }, 0, 255,
                tip: "Ngưỡng xám cố định (0–255); chỉnh ngưỡng sẽ chuyển kiểu ngưỡng về Cố định"));
            s.Fields.Add(Num("thrRel", "Ngưỡng tương đối", () => seg.HardRelativeThreshold, x => seg.HardRelativeThreshold = (int)x, 0, 100, 1, 0, "%",
                "Dùng khi kiểu ngưỡng là Tương đối"));
            s.Fields.Add(Num("minArea", "Diện tích tối thiểu", () => rp.ConnectivityMinPixels, x => rp.ConnectivityMinPixels = Math.Max(1, (int)x), 1, 1000000, 1, 0, "px"));
            s.Fields.Add(Choice("cleanup", "Vùng nhỏ hơn", new[] { ("Bỏ đi", CogBlobConnectivityCleanupConstants.Prune), ("Lấp vào nền", CogBlobConnectivityCleanupConstants.Fill), ("Giữ nguyên", CogBlobConnectivityCleanupConstants.None) },
                () => rp.ConnectivityCleanup, x => rp.ConnectivityCleanup = x));
            s.Regions.Add(Region("region", "Vùng tìm", () => bl.Region, r => bl.Region = r, src, roiLinked, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
            s.Status = () => seg.Mode == CogBlobSegmentationModeConstants.HardFixedThreshold || seg.Mode == CogBlobSegmentationModeConstants.HardRelativeThreshold
                          || seg.Mode == CogBlobSegmentationModeConstants.HardDynamicThreshold
                ? null : $"Đang dùng kiểu ngưỡng {seg.Mode} (đặt trong editor); sửa Ngưỡng sẽ chuyển về ngưỡng cố định";
            return bl;
        }

        private static object Caliper(ToolSettings s, CogCaliperTool ca, InputRef src, bool roiLinked)
        {
            var rp = ca.RunParams;
            s.Fields.Add(Choice("mode", "Chế độ", new[] { ("Cặp cạnh", CogCaliperEdgeModeConstants.Pair), ("Một cạnh", CogCaliperEdgeModeConstants.SingleEdge) },
                () => rp.EdgeMode, x => rp.EdgeMode = x));
            s.Fields.Add(Choice("edge0", "Cạnh 1", Polarities, () => rp.Edge0Polarity, x => rp.Edge0Polarity = x, "Chiều đổi sáng theo hướng mũi tên"));
            s.Fields.Add(Choice("edge1", "Cạnh 2", Polarities, () => rp.Edge1Polarity, x => rp.Edge1Polarity = x, "Chỉ dùng ở chế độ Cặp cạnh"));
            s.Fields.Add(Num("contrast", "Tương phản tối thiểu", () => rp.ContrastThreshold, x => rp.ContrastThreshold = x, 0, 255));
            s.Fields.Add(Num("filter", "Lọc nhiễu (nửa nhân)", () => rp.FilterHalfSizeInPixels, x => rp.FilterHalfSizeInPixels = Math.Max(1, (int)x), 1, 50, 1, 0, "px").AsAdvanced());
            s.Fields.Add(Num("maxResults", "Số kết quả tối đa", () => rp.MaxResults, x => rp.MaxResults = Math.Max(1, (int)x), 1, 50));
            var region = Region("region", "Vùng đo", () => ca.Region, r => ca.Region = r as CogRectangleAffine, src, roiLinked, RoiShape.Rectangle);
            region.ShowDirection = true;
            region.Tip = roiLinked ? region.Tip : "Mũi tên = hướng tìm cạnh; xoay vùng để đổi hướng";
            s.Regions.Add(region);
            return ca;
        }

        private static object Fixture(ToolSettings s, CogFixtureTool fx, bool poseLinked, InputRef src)
        {
            var rp = fx.RunParams;
            s.Fields.Add(new ToolField("space", "Tên hệ tọa độ", FieldKind.Text)
            {
                Get = () => rp.FixturedSpaceName,
                Set = o => { var name = ((string)o ?? "").Trim(); if (name.Length > 0) rp.FixturedSpaceName = name; },
            });
            if (poseLinked)
            {
                s.Status = () => "Hệ tọa độ đi theo Pose nối vào";
                return fx;
            }
            CogTransform2DLinear T()
            {
                if (rp.UnfixturedFromFixturedTransform is CogTransform2DLinear t) return t;
                t = new CogTransform2DLinear();
                rp.UnfixturedFromFixturedTransform = t;
                return t;
            }
            s.Fields.Add(Num("tx", "Gốc X", () => T().TranslationX, x => T().TranslationX = x, -1e6, 1e6, 1, 2, "px"));
            s.Fields.Add(Num("ty", "Gốc Y", () => T().TranslationY, x => T().TranslationY = x, -1e6, 1e6, 1, 2, "px"));
            s.Fields.Add(Num("rot", "Góc xoay", () => Math.Round(T().Rotation / Deg, 3), x => T().Rotation = x * Deg, -360, 360, 0.1, 2, "°"));
            // Kéo gốc trên khung ảnh: tâm hình = gốc tọa độ, cạnh dài = trục X (xoay để đổi góc)
            s.Regions.Add(new ToolRegion("origin", "Gốc tọa độ", RoiShape.Rectangle)
            {
                ShowDirection = true,
                Tip = "Kéo để đặt gốc, kéo chấm tròn để xoay trục X (mũi tên)",
                Get = () =>
                {
                    var sp = new CogSpace(src.Image);
                    var o = sp.ToPixel(T().TranslationX, T().TranslationY);
                    var x = sp.ToPixel(T().TranslationX + Math.Cos(T().Rotation), T().TranslationY + Math.Sin(T().Rotation));
                    var size = Math.Max(30, (src.Image?.Width ?? 600) / 8.0);
                    return RoiGeometry.Rect(o.X, o.Y, size, size / 2, Math.Atan2(x.Y - o.Y, x.X - o.X));
                },
                Set = g =>
                {
                    var sp = new CogSpace(src.Image);
                    var o = sp.FromPixel(new PointD(g.CX, g.CY));
                    var x = sp.FromPixel(new PointD(g.CX + Math.Cos(g.Angle), g.CY + Math.Sin(g.Angle)));
                    T().TranslationX = o.X; T().TranslationY = o.Y;
                    T().Rotation = Math.Atan2(x.Y - o.Y, x.X - o.X);
                },
            });
            s.Status = () => "Pose chưa nối · gốc / góc cố định (kéo trên ảnh hoặc nhập số)";
            return fx;
        }

        private static object Convert(ToolSettings s, CogImageConvertTool cv)
        {
            s.Fields.Add(Choice("mode", "Chế độ", new[]
            {
                ("Độ sáng (Intensity)", CogImageConvertRunModeConstants.Intensity),
                ("Độ sáng theo trọng số RGB", CogImageConvertRunModeConstants.IntensityFromWeightedRGB),
                ("Kênh 0 (R)", CogImageConvertRunModeConstants.Plane0),
                ("Kênh 1 (G)", CogImageConvertRunModeConstants.Plane1),
                ("Kênh 2 (B)", CogImageConvertRunModeConstants.Plane2),
            }, () => cv.RunParams.RunMode, x => cv.RunParams.RunMode = x));
            return cv;
        }

        private static object Id(ToolSettings s, CogIDTool id, InputRef src, bool roiLinked, FlowNode node)
        {
            var rp = id.RunParams;
            // Quy tắc của CogIDTool: bật một mã 2D (DataMatrix / QR) thì mọi loại mã khác phải tắt → bật 2D tự tắt phần còn lại,
            // bật mã 1D tự tắt mã 2D (nếu không, tool báo lỗi lúc chạy)
            void On2D(Action enable) { rp.DisableAllCodes(); enable(); }
            void On1D(Action enable) { rp.DisableAll2DCodes(); enable(); }
            s.Fields.Add(Bool("dm", "DataMatrix", () => rp.DataMatrix.Enabled, x => { if (x) On2D(() => rp.DataMatrix.Enabled = true); else rp.DataMatrix.Enabled = false; }));
            s.Fields.Add(Bool("qr", "QR Code", () => rp.QRCode.Enabled, x => { if (x) On2D(() => rp.QRCode.Enabled = true); else rp.QRCode.Enabled = false; }));
            s.Fields.Add(Bool("c128", "Code 128", () => rp.Code128.Enabled, x => { if (x) On1D(() => rp.Code128.Enabled = true); else rp.Code128.Enabled = false; }));
            s.Fields.Add(Bool("c39", "Code 39", () => rp.Code39.Enabled, x => { if (x) On1D(() => rp.Code39.Enabled = true); else rp.Code39.Enabled = false; }).AsAdvanced());
            s.Fields.Add(Bool("i2of5", "Interleaved 2 of 5", () => rp.I2Of5.Enabled, x => { if (x) On1D(() => rp.I2Of5.Enabled = true); else rp.I2Of5.Enabled = false; }).AsAdvanced());
            s.Fields.Add(Bool("upc", "UPC / EAN", () => rp.UpcEan.Enabled, x => { if (x) On1D(() => rp.UpcEan.Enabled = true); else rp.UpcEan.Enabled = false; }).AsAdvanced());
            s.Fields.Add(Bool("pdf", "PDF417", () => rp.PDF417.Enabled, x => { if (x) On1D(() => rp.PDF417.Enabled = true); else rp.PDF417.Enabled = false; }).AsAdvanced());
            s.Fields.Add(Num("num", "Số mã cần đọc", () => rp.NumToFind, x => rp.NumToFind = Math.Max(1, (int)x), 1, 20));
            s.Fields.Add(Choice("mode", "Chế độ đọc", new[]
            {
                ("IDMax (mã khó, chậm hơn)", CogIDProcessingModeConstants.IDMax),
                ("IDQuick (mã rõ, nhanh)", CogIDProcessingModeConstants.IDQuick),
            }, () => rp.ProcessingMode, x => rp.ProcessingMode = x));
            s.Fields.Add(Num("timeout", "Giới hạn thời gian", () => rp.TimeoutEnabled ? rp.Timeout : 0,
                x => { rp.TimeoutEnabled = x > 0; if (x > 0) rp.Timeout = x; }, 0, 10000, 10, 0, "ms", "0 = không giới hạn").AsAdvanced());
            s.Fields.Add(Bool("partial", "Cho phép kết quả một phần", () => rp.AllowPartialResults, x => rp.AllowPartialResults = x).AsAdvanced());
            if (roiLinked)
            {
                s.Regions.Add(Region("region", "Vùng đọc", () => id.Region, r => id.Region = r, src, true, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle));
                s.Status = () => "Vùng lấy từ cổng ROI đang nối";
                return id;
            }
            MultiRegions(s, src, node, () => id.Region, r => id.Region = r, "Vùng đọc");
            s.Status = () => RegionList.Read(node).Count > 0
                ? $"{RegionList.Read(node).Count} vùng · đọc lần lượt từng vùng, mỗi vùng lấy 1 mã · OK khi đủ mọi vùng · chỉ bật một loại mã 2D"
                : "Một vùng · bấm \"+ Thêm vùng\" để đọc nhiều mã theo vị trí · chỉ bật một loại mã 2D";
            return id;
        }

        /// <summary>
        /// Nhiều vùng có tên (lưu trong flow JSON, tọa độ "."): danh sách rỗng = dùng một vùng của tool như cũ.
        /// Thêm vùng lần đầu: vùng của tool (nếu có) thành "Vùng 1", rồi thêm "Vùng 2" lệch sang phải.
        /// </summary>
        private static void MultiRegions(ToolSettings s, InputRef src, FlowNode node, Func<object> getOwn, Action<ICogRegion> setOwn, string singleLabel)
        {
            ToolRegion Item(NamedRegion nr)
            {
                var name = nr.Name;
                int Index() => RegionList.Read(node).FindIndex(x => x.Name == name);
                var item = new ToolRegion("r:" + name, name, RoiShape.Rectangle, RoiShape.Circle);
                item.Get = () =>
                {
                    var list = RegionList.Read(node); var i = Index();
                    return i < 0 ? null : CogSpace.Read(CogSpace.ToCog(list[i]), src.Image);
                };
                item.Set = g =>
                {
                    var list = RegionList.Read(node); var i = Index();
                    if (i < 0 || g == null || g.Shape == RoiShape.Whole) return;
                    var named = CogSpace.ToNamed(name, CogSpace.Write(g, src.Image));
                    if (named != null) { list[i] = named; RegionList.Write(node, list); }
                };
                item.Remove = () =>
                {
                    var list = RegionList.Read(node); var i = Index();
                    if (i < 0) return;
                    list.RemoveAt(i); RegionList.Write(node, list);
                    s.Regions.Remove(item);
                    if (list.Count == 0) s.Regions.Insert(0, Single());
                };
                item.Rename = newName =>
                {
                    newName = (newName ?? "").Trim();
                    var list = RegionList.Read(node); var i = Index();
                    if (i < 0 || newName.Length == 0 || list.Any(x => x.Name == newName)) return;
                    list[i].Name = newName; RegionList.Write(node, list);
                    name = newName; item.Label = newName;
                };
                return item;
            }

            ToolRegion Single() => Region("region", singleLabel, getOwn, setOwn, src, false, RoiShape.Whole, RoiShape.Rectangle, RoiShape.Circle);

            var existing = RegionList.Read(node);
            if (existing.Count == 0) s.Regions.Add(Single());
            else foreach (var nr in existing) s.Regions.Add(Item(nr));

            s.AddRegion = () =>
            {
                var list = RegionList.Read(node);
                var w = src.Image?.Width ?? 640; var h = src.Image?.Height ?? 480;
                if (list.Count == 0)
                {
                    // Vùng hiện có của tool thành vùng đầu tiên (giữ nguyên vị trí người dùng đã kéo)
                    var own = getOwn() is ICogRegion r ? CogSpace.ToNamed(RegionList.NextName(list), r) : null;
                    if (own != null) list.Add(own);
                    s.Regions.Clear();
                    foreach (var nr in list) s.Regions.Add(Item(nr));
                }
                // Vùng mới: cạnh vùng cuối (theo pixel), cỡ bằng vùng cuối hoặc 1/5 ảnh
                var last = list.Count > 0 ? CogSpace.Read(CogSpace.ToCog(list[list.Count - 1]), src.Image) : null;
                var g = last != null && last.Shape == RoiShape.Rectangle
                    ? RoiGeometry.Rect(Math.Min(w - last.W / 2, last.CX + last.W * 1.2), last.CY, last.W, last.H, last.Angle)
                    : RoiGeometry.Rect(w / 2.0, h / 2.0, w / 5.0, h / 5.0);
                var named = CogSpace.ToNamed(RegionList.NextName(list), CogSpace.Write(g, src.Image));
                list.Add(named);
                RegionList.Write(node, list);
                var item = Item(named);
                s.Regions.Add(item);
                return item;
            };
        }

        private static void CaliperCommon(ToolSettings s, Func<CogCaliper> rp, Func<int> getN, Action<int> setN, Func<int> getIgnore, Action<int> setIgnore,
            Func<double> getProj, Action<double> setProj)
        {
            s.Fields.Add(Num("calipers", "Số caliper", () => getN(), x => setN(Math.Max(2, (int)x)), 2, 200));
            s.Fields.Add(Num("ignore", "Số điểm được bỏ", () => getIgnore(), x => setIgnore(Math.Max(0, (int)x)), 0, 198,
                tip: "Số điểm lệch nhiều nhất được loại khi fit"));
            s.Fields.Add(Num("proj", "Bề rộng mỗi caliper", () => getProj(), x => setProj(Math.Max(0.5, x)), 0.5, 1000, 1, 1, "px"));
            s.Fields.Add(Choice("edge0", "Cực tính cạnh", Polarities, () => rp().Edge0Polarity, x => rp().Edge0Polarity = x));
            s.Fields.Add(Num("contrast", "Tương phản tối thiểu", () => rp().ContrastThreshold, x => rp().ContrastThreshold = x, 0, 255));
        }

        private static object FindLine(ToolSettings s, CogFindLineTool fl, InputRef src)
        {
            var rp = fl.RunParams;
            CaliperCommon(s, () => rp.CaliperRunParams, () => rp.NumCalipers, x => rp.NumCalipers = x, () => rp.NumToIgnore, x => rp.NumToIgnore = x,
                () => rp.CaliperProjectionLength, x => rp.CaliperProjectionLength = x);
            // Vùng chữ nhật: cạnh dài = đoạn thẳng dự kiến, cạnh ngắn = chiều dài tìm của caliper
            s.Regions.Add(new ToolRegion("line", "Đường dự kiến", RoiShape.Rectangle)
            {
                ShowDirection = false,
                Tip = "Cạnh dài là đường dự kiến, bề rộng vùng là chiều dài tìm cạnh",
                Get = () =>
                {
                    var seg = rp.ExpectedLineSegment;
                    if (seg == null) return src.Image != null ? RoiGeometry.Default(RoiShape.Rectangle, src.Image.Width, src.Image.Height) : null;
                    var sp = new CogSpace(src.Image, seg.SelectedSpaceName);
                    var dx = seg.EndX - seg.StartX; var dy = seg.EndY - seg.StartY;
                    var len = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy));
                    var nx = -dy / len * rp.CaliperSearchLength / 2; var ny = dx / len * rp.CaliperSearchLength / 2;
                    return RoiGeometry.FromCorners(sp.ToPixel(seg.StartX - nx, seg.StartY - ny), sp.ToPixel(seg.EndX - nx, seg.EndY - ny), sp.ToPixel(seg.StartX + nx, seg.StartY + ny));
                },
                Set = g =>
                {
                    var sp = new CogSpace(src.Image);
                    var k = g.Corners();
                    var o = sp.FromPixel(k[0]); var x = sp.FromPixel(k[1]); var y = sp.FromPixel(k[3]);
                    var hx = (y.X - o.X) / 2; var hy = (y.Y - o.Y) / 2;
                    var seg = new CogLineSegment { SelectedSpaceName = "." };
                    seg.SetStartEnd(o.X + hx, o.Y + hy, x.X + hx, x.Y + hy);
                    rp.ExpectedLineSegment = seg;
                    rp.CaliperSearchLength = Math.Max(1, Math.Sqrt(4 * (hx * hx + hy * hy)));
                },
            });
            return fl;
        }

        private static object FindCircle(ToolSettings s, CogFindCircleTool fc, InputRef src)
        {
            var rp = fc.RunParams;
            CaliperCommon(s, () => rp.CaliperRunParams, () => rp.NumCalipers, x => rp.NumCalipers = x, () => rp.NumToIgnore, x => rp.NumToIgnore = x,
                () => rp.CaliperProjectionLength, x => rp.CaliperProjectionLength = x);
            s.Fields.Add(Num("search", "Chiều dài tìm", () => rp.CaliperSearchLength, x => rp.CaliperSearchLength = Math.Max(1, x), 1, 2000, 1, 1, "px"));
            s.Fields.Add(Choice("dir", "Hướng tìm", new[] { ("Ra ngoài", CogFindCircleSearchDirectionConstants.Outward), ("Vào tâm", CogFindCircleSearchDirectionConstants.Inward) },
                () => rp.CaliperSearchDirection, x => rp.CaliperSearchDirection = x));
            s.Regions.Add(new ToolRegion("circle", "Đường tròn dự kiến", RoiShape.Circle)
            {
                Get = () =>
                {
                    var arc = rp.ExpectedCircularArc;
                    if (arc == null) return src.Image != null ? RoiGeometry.Default(RoiShape.Circle, src.Image.Width, src.Image.Height) : null;
                    return CogSpace.Read(new CogCircle { SelectedSpaceName = arc.SelectedSpaceName, CenterX = arc.CenterX, CenterY = arc.CenterY, Radius = arc.Radius }, src.Image);
                },
                Set = g =>
                {
                    var c = (CogCircle)CogSpace.Write(g, src.Image);
                    var old = rp.ExpectedCircularArc;
                    var arc = new CogCircularArc { SelectedSpaceName = "." };
                    arc.SetCenterRadiusAngleStartAngleSpan(c.CenterX, c.CenterY, c.Radius, old?.AngleStart ?? 0, old?.AngleSpan ?? 2 * Math.PI);
                    rp.ExpectedCircularArc = arc;
                },
            });
            return fc;
        }
    }
}
