using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Vm;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>
    /// Bảng ánh xạ module của giao diện kiểu VisionMaster (khóa DemoCatalog) ↔ loại node của engine.
    /// Module không có trong bảng chạy bằng node giả lập "vm:&lt;khóa&gt;" (<see cref="PlaceholderNode"/>).
    /// </summary>
    public static class ToolMap
    {
        private static readonly Dictionary<string, string> ToEngineMap = new Dictionary<string, string>
        {
            // Nguồn ảnh: "camera" hoặc "imagefile" tùy tham số "Nguồn ảnh" (xem EngineType)
            ["fastmatch"] = "patmax", ["pattern"] = "patmax",
            ["fixture"] = "fixture",
            ["circle"] = "findcircle", ["diameter"] = "findcircle",
            ["line"] = "findline",
            ["caliper"] = "caliper", ["edge"] = "caliper",
            ["blob"] = "blob",
            ["distance"] = "distpp", ["l2c"] = "distpl", ["angle"] = "angle",
            ["histogram"] = "histogram", ["intensity"] = "histogram",
            ["barcode"] = "idtool", ["qr"] = "idtool",
            ["ocr"] = "ocr",
            ["filter"] = "filter", ["colortrans"] = "convert",
            ["cond"] = "condition", ["branch"] = "switch", ["branchstr"] = "switch",
            ["varcalc"] = "expr", ["var"] = "var",
            ["save"] = "saveimg", ["imgout"] = "saveimg",
            ["limit"] = "limit", ["result"] = "result", ["log"] = "log", ["toolblock"] = "toolblock", ["publish"] = "publish",
            ["plc"] = "plcwrite",
            // Cùng engine với module gần nghĩa (VisionPro): Định vị Mark = khớp mẫu, Khoảng cách cạnh = Caliper (cặp cạnh),
            // OCR / đọc mã "học sâu" = OCRMax / CogID của VisionPro
            ["mark"] = "patmax", ["edgedist"] = "caliper", ["dlocr"] = "ocr", ["dlcode"] = "idtool",
        };

        /// <summary>Module có node engine cùng khóa (VmNodes.cs trong VisionApp.Flow, node OpenCV).</summary>
        private static readonly HashSet<string> SameKey = new HashSet<string>
        {
            "circlefit", "linefit", "geogen", "edgex", "align", "rotc", "coord", "scale", "caln", "loadcal", "cammap",
            "logicop", "format", "script", "group", "timer", "dataset", "savetext", "parse", "assemble", "send", "recv", "loop",
            "anglebis", "medianline", "parline", "perpline", "p2c", "ptset", "ptalign", "linealign", "strcmp", "imgbuffer",
            "pixelcount", "enhance", "geotrans", "copyfill", "framemean", "ringexp",
            "multi", "light", "camio",
            "rect", "quad", "peak", "multiline", "calboard", "distort",
            "combine", "morph", "binary", "compute", "clarity", "shade", "normalize",
            "colorext", "colormeas", "color", "ocv", "arcdef", "linedef", "defcontrast",
            "dlcls", "dldet", "dlseg", "dlanom",
        };

        /// <summary>Engine → module mặc định khi mở flow cũ (node chưa có thông tin giao diện).</summary>
        private static readonly Dictionary<string, string> ToDemoMap = new Dictionary<string, string>
        {
            ["camera"] = "camera", ["imagefile"] = "camera",
            ["patmax"] = "fastmatch", ["fixture"] = "fixture", ["findcircle"] = "circle", ["findline"] = "line",
            ["caliper"] = "caliper", ["blob"] = "blob", ["distpp"] = "distance", ["distpl"] = "l2c", ["angle"] = "angle",
            ["histogram"] = "histogram", ["idtool"] = "qr", ["ocr"] = "ocr", ["filter"] = "filter", ["convert"] = "colortrans",
            ["condition"] = "cond", ["switch"] = "branchstr", ["expr"] = "varcalc", ["var"] = "var", ["saveimg"] = "save",
            ["limit"] = "limit", ["result"] = "result", ["log"] = "log", ["toolblock"] = "toolblock", ["publish"] = "publish",
            ["plcwrite"] = "plc",
        };

        public const string SrcParam = "Nguồn ảnh", CamParam = "Camera liên kết", SrcLocal = "Ảnh cục bộ", SrcCamera = "Camera";

        /// <summary>Module này có engine thật (không phải giả lập).</summary>
        public static bool IsReal(string demoKey) => demoKey == "camera" || ToEngineMap.ContainsKey(demoKey) || SameKey.Contains(demoKey);

        /// <summary>Loại node engine của module.</summary>
        public static string EngineType(DNode n)
        {
            if (n.K == "camera")
                return n.Params.TryGetValue(SrcParam, out var src) && src == SrcLocal ? "imagefile" : "camera";
            if (SameKey.Contains(n.K)) return n.K;
            return ToEngineMap.TryGetValue(n.K, out var t) ? t : PlaceholderNode.Prefix + n.K;
        }

        /// <summary>Khóa module cho node của flow cũ (không có thông tin giao diện).</summary>
        public static string DemoKey(FlowNode fn)
        {
            if (fn.Type != null && fn.Type.StartsWith(PlaceholderNode.Prefix, StringComparison.Ordinal)) return fn.Type.Substring(PlaceholderNode.Prefix.Length);
            if (fn.Type != null && SameKey.Contains(fn.Type)) return fn.Type;
            return fn.Type != null && ToDemoMap.TryGetValue(fn.Type, out var k) && DemoCatalog.Tool.ContainsKey(k) ? k : "script";
        }

        /// <summary>Mã camera (CAM1…) ↔ chuỗi hiển thị trong ô "Camera liên kết".</summary>
        public static string CamCode(string display)
        {
            var i = Array.IndexOf(DemoCatalog.Cams, display);
            return i >= 0 ? "CAM" + (i + 1) : null;
        }

        public static string CamDisplay(string code)
        {
            if (code == null || !code.StartsWith("CAM", StringComparison.OrdinalIgnoreCase) || !int.TryParse(code.Substring(3), out var i)) return null;
            return i >= 1 && i <= DemoCatalog.Cams.Length ? DemoCatalog.Cams[i - 1] : null;
        }

        /// <summary>Đăng ký node giả lập cho mọi module trong catalog chưa có engine thật (để engine chạy được cả luồng).</summary>
        public static void RegisterPlaceholders(NodeRegistry reg)
        {
            foreach (var t in DemoCatalog.Tool.Values.Where(t => !IsReal(t.K)))
                if (!reg.TryGet(PlaceholderNode.Prefix + t.K, out _)) reg.Register(new PlaceholderNode(t.K, t.N));
        }
    }
}
