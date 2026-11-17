using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace VisionApp.UI.Demo
{
    // Danh mục tool GIẢ LẬP của giao diện kiểu VisionMaster (chép từ demo Plan_App/Demo/visionmaster-ui.html).
    // Tool thật sẽ được lên kế hoạch sau; ở đây chỉ có dữ liệu giả để chốt giao diện.

    public sealed class DTool
    {
        public DTool(string k, string n, string i, DGroup g) { K = k; N = n; I = i; G = g; }
        public string K { get; }
        public string N { get; }
        public string I { get; }
        public DGroup G { get; }
    }

    public sealed class DGroup
    {
        public string Id, Name, Icon, Desc;
        public Color Color;
        public Brush Brush;
        public List<DTool> Tools = new List<DTool>();
    }

    /// <summary>Một trường tham số trong hộp tham số. Label bắt đầu bằng "#" = tiêu đề nhóm.</summary>
    public sealed class DField
    {
        public DField(string label, string type = null, object def = null, object opt = null) { Label = label; Type = type; Def = def; Opt = opt; }
        public string Label, Type;
        public object Def, Opt;
    }

    public static class DemoCatalog
    {
        public static readonly List<DGroup> Groups = new List<DGroup>();
        public static readonly Dictionary<string, DTool> Tool = new Dictionary<string, DTool>();

        private static void G(string id, string name, string icon, string color, string desc, params string[][] tools)
        {
            var c = (Color)ColorConverter.ConvertFromString(color);
            var b = new SolidColorBrush(c); b.Freeze();
            var g = new DGroup { Id = id, Name = name, Icon = icon, Color = c, Brush = b, Desc = desc };
            foreach (var t in tools) { var dt = new DTool(t[0], t[1], t[2], g); g.Tools.Add(dt); Tool[dt.K] = dt; }
            Groups.Add(g);
        }
        private static string[] T(string k, string n, string i) => new[] { k, n, i };

        static DemoCatalog()
        {
            G("src", "Thu nhận ảnh", "camera", "#4fc3f7", "Lấy ảnh từ camera, thư mục hoặc nhiều nguồn; điều khiển nguồn sáng.",
                T("camera", "Nguồn ảnh", "camera"), T("multi", "Thu nhiều ảnh", "layers"), T("imgout", "Xuất ảnh", "imgout"), T("light", "Nguồn sáng", "bulb"), T("imgbuffer", "Bộ đệm ảnh", "layers"));
            G("loc", "Định vị", "locate", "#ffb74d", "Tìm vị trí, góc của đối tượng; tạo hệ tọa độ để các công cụ sau bám theo.",
                T("fastmatch", "Khớp nhanh", "target"), T("pattern", "Khớp chính xác cao", "target2"), T("mark", "Định vị Mark", "mark"), T("circle", "Tìm vòng tròn", "circle"),
                T("line", "Tìm đường thẳng", "line"), T("blob", "Phân tích Blob", "blob"), T("caliper", "Caliper", "caliper"), T("edge", "Tìm cạnh", "edge"),
                T("fixture", "Hiệu chỉnh vị trí", "axes"), T("rect", "Tìm hình chữ nhật", "rectq"), T("peak", "Tìm đỉnh", "peak"), T("edgex", "Giao điểm cạnh", "cross2"),
                T("quad", "Tìm tứ giác", "quad"), T("multiline", "Tìm nhiều đường", "lines"),
                T("anglebis", "Tìm phân giác", "angle"), T("medianline", "Tìm đường giữa", "lines"), T("parline", "Tính đường song song", "lines"), T("perpline", "Tìm đường vuông góc", "cross2"));
            G("mea", "Đo lường", "ruler", "#81c784", "Đo khoảng cách, góc, đường kính, cường độ sáng và so với dung sai.",
                T("distance", "Đo tâm–tâm (C2C)", "ruler"), T("l2c", "Đo đường–tròn", "l2c"), T("angle", "Đo đường–đường", "angle"), T("diameter", "Đo đường kính", "diameter"),
                T("edgedist", "Khoảng cách cạnh", "caliper"), T("intensity", "Đo cường độ", "contrast"), T("histogram", "Histogram", "histo"),
                T("p2c", "Đo điểm–tròn", "l2c"), T("pixelcount", "Đếm pixel", "histo"));
            G("geo", "Tạo hình học", "shapes", "#bcaaa4", "Tạo điểm, đường, đường tròn từ kết quả của công cụ khác.",
                T("circlefit", "Khớp đường tròn", "circle"), T("linefit", "Khớp đường thẳng", "line"), T("geogen", "Tạo hình học", "shapes"));
            G("rec", "Nhận dạng", "eye", "#ce93d8", "Đọc mã vạch, mã 2D và ký tự (OCR).",
                T("barcode", "Đọc mã vạch", "barcode"), T("qr", "Đọc mã 2D", "qr"), T("ocr", "Nhận dạng ký tự", "ocr"), T("dlocr", "OCR học sâu", "ocr"), T("dlcode", "Đọc mã học sâu", "qr"));
            G("dl", "Học sâu", "brain", "#ff8a65", "Phân vùng, phát hiện, phân loại và phát hiện bất thường bằng mô hình học sâu.",
                T("dlseg", "Phân vùng ảnh", "brain"), T("dldet", "Phát hiện đối tượng", "dldet"), T("dlcls", "Phân loại ảnh", "brain"), T("dlanom", "Phát hiện bất thường", "warn"));
            G("cal", "Hiệu chuẩn", "checker", "#4db6ac", "Chuyển từ pixel sang mm, hiệu chuẩn camera–robot.",
                T("calboard", "Hiệu chuẩn bàn cờ", "checker"), T("caln", "Hiệu chuẩn N điểm", "points"), T("distort", "Hiệu chuẩn méo", "grid"), T("cammap", "Ánh xạ camera", "transform"), T("loadcal", "Nạp hiệu chuẩn", "open"));
            G("calc", "Tính toán", "sigma", "#e6d36a", "Căn chỉnh, tính tâm xoay, chuyển đổi tọa độ, tính toán biến.",
                T("align", "Căn chỉnh 1 điểm", "points"), T("rotc", "Tính tâm xoay", "loop"), T("coord", "Chuyển đổi hiệu chuẩn", "transform"), T("scale", "Chuyển đổi tỷ lệ", "ruler"), T("varcalc", "Tính toán biến", "sigma"),
                T("var", "Đọc biến toàn cục", "sigma"), T("ptalign", "Căn chỉnh tập điểm", "points"), T("linealign", "Căn chỉnh đường thẳng", "line"));
            G("proc", "Xử lý ảnh", "image", "#90a4ae", "Tiền xử lý ảnh trước khi đưa vào công cụ phân tích.",
                T("combine", "Ghép ảnh", "layers"), T("morph", "Hình thái học", "morph"), T("binary", "Nhị phân hóa", "binary"), T("filter", "Lọc ảnh", "filter"),
                T("compute", "Phép toán ảnh", "sigma"), T("clarity", "Đánh giá độ nét", "eye"), T("shade", "Hiệu chỉnh bóng", "contrast"), T("normalize", "Chuẩn hóa ảnh", "histo"),
                T("enhance", "Tăng cường ảnh", "contrast"), T("geotrans", "Biến đổi hình học", "transform"), T("copyfill", "Sao chép và tô", "rectq"), T("framemean", "Trung bình khung", "layers"),
                T("ringexp", "Giãn vòng", "circle"));
            G("color", "Xử lý màu", "palette", "#f06292", "Trích xuất, đo và nhận dạng màu.",
                T("colorext", "Trích xuất màu", "drop"), T("colormeas", "Đo màu", "palette"), T("colortrans", "Chuyển đổi màu", "transform"), T("color", "Nhận dạng màu", "palette"));
            G("def", "Phát hiện lỗi", "warn", "#ef5350", "Kiểm tra lỗi ký tự in, lỗi cạnh, vết bẩn, tương phản lỗi.",
                T("ocv", "Kiểm tra ký tự (OCV)", "ocr"), T("arcdef", "Lỗi cạnh cung", "circle"), T("linedef", "Lỗi cạnh thẳng", "line"), T("defcontrast", "Tương phản lỗi", "contrast"));
            G("logic", "Logic", "logic", "#f48fb1", "Điều kiện, rẽ nhánh, định dạng chuỗi, script, vòng lặp.",
                T("cond", "Kiểm tra điều kiện", "logic"), T("branch", "Rẽ nhánh", "branch"), T("branchstr", "Rẽ nhánh chuỗi", "branch"), T("logicop", "Logic", "logic"),
                T("format", "Định dạng chuỗi", "text"), T("script", "Script", "code"), T("group", "Nhóm", "group"), T("timer", "Đo thời gian", "clock"),
                T("dataset", "Tập dữ liệu", "csv"), T("savetext", "Lưu văn bản", "save"), T("loop", "Vòng lặp", "loop"), T("strcmp", "So sánh chuỗi", "text"), T("ptset", "Tập điểm", "points"),
                T("limit", "Kiểm tra giới hạn", "ruler"), T("result", "Kết quả → PLC", "plc"), T("log", "Ghi nhật ký", "text"), T("toolblock", "Job VisionPro (.vpp)", "code"));
            G("comm", "Giao tiếp", "network", "#9fa8da", "Gửi/nhận dữ liệu với PLC, robot, máy tính; lưu ảnh.",
                T("send", "Gửi dữ liệu", "send"), T("recv", "Nhận dữ liệu", "recv"), T("plc", "Gửi PLC", "plc"), T("camio", "IO camera", "plc"), T("parse", "Phân tích giao thức", "code"),
                T("assemble", "Đóng gói giao thức", "code"), T("save", "Lưu ảnh", "save"), T("publish", "Gửi máy chủ (Claude)", "send"));
        }

        public static readonly Dictionary<string, string> BaseMap = new Dictionary<string, string>
        {
            ["fastmatch"] = "pattern", ["mark"] = "pattern", ["circlefit"] = "circle", ["arcdef"] = "circle", ["linefit"] = "line", ["edge"] = "line",
            ["linedef"] = "line", ["multiline"] = "line", ["edgedist"] = "caliper", ["dlcode"] = "qr", ["dlocr"] = "ocr", ["ocv"] = "ocr", ["plc"] = "send",
            ["colormeas"] = "color", ["colorext"] = "color", ["histogram"] = "intensity",
        };
        public static string Base(string k) => BaseMap.TryGetValue(k, out var b) ? b : k;

        private static readonly HashSet<string> NoImgGroups = new HashSet<string> { "logic", "comm", "calc", "cal" };
        public static bool IsImgTool(string k) => !NoImgGroups.Contains(Tool[k].G.Id) && Tool[k].G.Id != "src";

        public static readonly HashSet<string> RoiKinds = new HashSet<string>
        {
            "pattern","fastmatch","mark","circle","circlefit","arcdef","line","linefit","edge","linedef","multiline","blob","caliper","edgedist","diameter","qr","dlcode",
            "barcode","ocr","dlocr","ocv","color","colorext","colormeas","intensity","histogram","defcontrast","rect","quad","peak","dlseg","dldet","dlanom","dlcls",
            "binary","morph","filter","clarity",
        };

        private static readonly Dictionary<string, DRoi> RoiDef = new Dictionary<string, DRoi>
        {
            ["pattern"] = new DRoi(310, 240, 660, 460), ["circle"] = new DRoi(400, 320, 180, 180, "circle"), ["diameter"] = new DRoi(700, 320, 180, 180, "circle"),
            ["line"] = new DRoi(380, 245, 520, 50), ["blob"] = new DRoi(400, 320, 480, 180), ["caliper"] = new DRoi(310, 440, 660, 60), ["qr"] = new DRoi(795, 505, 130, 130),
            ["barcode"] = new DRoi(595, 515, 200, 110), ["ocr"] = new DRoi(355, 550, 260, 70), ["color"] = new DRoi(580, 290, 120, 40), ["intensity"] = new DRoi(580, 290, 120, 40),
            ["defcontrast"] = new DRoi(780, 490, 160, 160), ["rect"] = new DRoi(310, 240, 660, 460), ["quad"] = new DRoi(310, 240, 660, 460),
        };
        public static DRoi DefRoi(string k)
        {
            if (RoiDef.TryGetValue(k, out var r) || RoiDef.TryGetValue(Base(k), out r)) return r.Clone();
            return RoiKinds.Contains(k) ? new DRoi(300, 230, 680, 480) : null;
        }

        /// <summary>Kiểm tra kết quả (tab Kết quả): key, nhãn, min, max, bật mặc định.</summary>
        public static readonly Dictionary<string, (string Key, string Label, double Min, double Max, bool On)[]> Checks =
            new Dictionary<string, (string, string, double, double, bool)[]>
            {
                ["pattern"] = new[] { ("n", "Kiểm tra số lượng", 1.0, 1.0, true), ("score", "Kiểm tra điểm khớp", .5, 1.0, true) },
                ["circle"] = new[] { ("r", "Kiểm tra bán kính (px)", 58.0, 66.0, false), ("cx", "Kiểm tra tâm X", 0, 1280, false), ("cy", "Kiểm tra tâm Y", 0, 960, false),
                                     ("fe", "Kiểm tra sai số khớp", 0, 1.5, false), ("np", "Kiểm tra số điểm biên", 18, 24, false) },
                ["line"] = new[] { ("a", "Kiểm tra góc (°)", -5.0, 5.0, false), ("st", "Kiểm tra độ thẳng (px)", 0.0, 1.0, false) },
                ["blob"] = new[] { ("n", "Kiểm tra số blob", 2.0, 2.0, true), ("area", "Kiểm tra diện tích #2 (px²)", 10000, 14000, false) },
                ["caliper"] = new[] { ("w", "Kiểm tra độ rộng (mm)", 29.9, 30.1, true) },
                ["distance"] = new[] { ("d", "Kiểm tra khoảng cách (mm)", 14.8, 15.2, true) },
                ["angle"] = new[] { ("a", "Kiểm tra góc (°)", -2.0, 2.0, true) },
                ["l2c"] = new[] { ("d", "Kiểm tra khoảng cách (mm)", 6.9, 7.1, true) },
                ["diameter"] = new[] { ("d", "Kiểm tra đường kính (mm)", 6.0, 6.4, true) },
                ["intensity"] = new[] { ("m", "Kiểm tra độ xám TB", 120.0, 230.0, false) },
                ["ocr"] = new[] { ("sc", "Kiểm tra điểm tin cậy", .7, 1.0, true) },
                ["dlanom"] = new[] { ("sc", "Kiểm tra điểm bất thường", 0.0, .5, true) },
                ["clarity"] = new[] { ("c", "Kiểm tra độ nét", .6, 1.0, true) },
            };
        public static (string Key, string Label, double Min, double Max, bool On)[] ChecksOf(string k) =>
            Checks.TryGetValue(k, out var c) || Checks.TryGetValue(Base(k), out c) ? c : new (string, string, double, double, bool)[0];

        public static readonly Dictionary<string, string> Help = new Dictionary<string, string>
        {
            ["camera"] = "Lấy ảnh đầu vào cho luồng: từ camera (GigE/USB3), thư mục ảnh cục bộ hoặc SDK. Có thể liên kết phơi sáng/độ lợi với biến toàn cục để đổi khi đang chạy.",
            ["fastmatch"] = "Khớp mẫu dựa trên đặc trưng cạnh. Tạo mô hình ở tab “Mô hình đặc trưng”, sau đó công cụ trả về tâm, góc, tỷ lệ và điểm khớp của đối tượng. Thường đặt ngay sau nguồn ảnh và trước “Hiệu chỉnh vị trí”.",
            ["pattern"] = "Khớp mẫu độ chính xác cao (sub-pixel), chậm hơn Khớp nhanh nhưng chính xác hơn về vị trí và góc.",
            ["fixture"] = "Tạo hệ tọa độ từ kết quả định vị (tâm + góc). Các công cụ phía sau bật “Hiệu chỉnh vị trí” sẽ tự dịch/xoay ROI theo vật.",
            ["circle"] = "Đặt các caliper dọc theo vòng ROI để tìm điểm biên rồi khớp đường tròn. Trả về tâm, bán kính, sai số khớp, số điểm biên.",
            ["line"] = "Đặt các caliper dọc ROI để tìm điểm biên rồi khớp đường thẳng; loại điểm ngoại lai theo tỷ lệ.",
            ["blob"] = "Nhị phân hóa trong ROI rồi tìm các vùng liên thông; lọc theo diện tích, chu vi, độ tròn…",
            ["distance"] = "Đo khoảng cách giữa hai điểm/tâm đường tròn; so với dung sai ở tab Kết quả để ra OK/NG.",
            ["diameter"] = "Đo đường kính đường tròn tìm được, đổi ra mm bằng hệ số hiệu chuẩn.",
            ["qr"] = "Đọc mã 2D (QR, Data Matrix). Trả về nội dung, số mã, chất lượng theo ISO 15415.",
            ["ocr"] = "Nhận dạng ký tự in dựa trên thư viện phông đã huấn luyện; so với chuỗi mong đợi.",
            ["cond"] = "Kiểm tra nhiều điều kiện (kết quả module, biến toàn cục) và ra 1 kết quả tổng OK/NG.",
            ["send"] = "Gửi dữ liệu tới máy khác qua TCP, tới thiết bị giao tiếp, vào hàng đợi dữ liệu hoặc biến toàn cục. Hàng đợi / biến: tên thứ k nhận giá trị cổng thứ k (a, b, c, d).",
            ["recv"] = "Nhận dữ liệu từ hàng đợi dữ liệu, biến toàn cục hoặc thiết bị giao tiếp, đưa ra cổng a…d. Nhiều hàng đợi: chỉ lấy khi mọi hàng đợi đều có dữ liệu.",
            ["loop"] = "Chạy lại các module phía sau với chỉ số i từ giá trị đầu tới giá trị cuối theo bước. Kết quả hiển thị là của vòng cuối; gom giá trị các vòng bằng Tập dữ liệu.",
            ["anglebis"] = "Hai đường thẳng → giao điểm và đường phân giác của góc nhọn giữa chúng.",
            ["medianline"] = "Hai đường gần song song → đường ở giữa, khoảng cách và góc lệch giữa hai đường.",
            ["parline"] = "Đường song song với đường gốc: qua một điểm (nếu nối) hoặc cách đường gốc một khoảng.",
            ["perpline"] = "Đường vuông góc với đường gốc qua một điểm; trả chân đường vuông góc và khoảng cách.",
            ["p2c"] = "Khoảng cách từ điểm tới đường tròn và tới tâm; điểm nằm trong hay ngoài.",
            ["pixelcount"] = "Đếm số pixel có mức xám trong khoảng [dưới; trên] trong ROI (trừ vùng loại trừ) và tỉ lệ phần trăm.",
            ["ptset"] = "Gom tối đa 8 điểm thành một tập điểm (cho Căn chỉnh tập điểm), kèm trọng tâm.",
            ["ptalign"] = "So tập điểm hiện tại với tập điểm chuẩn → lệch X, Y, góc và sai số (phép dời hình bình phương tối thiểu).",
            ["linealign"] = "So đường hiện tại với đường chuẩn (điểm + góc) → lệch góc và khoảng cách.",
            ["strcmp"] = "So chuỗi vào với danh sách chuỗi chuẩn (khớp hoàn toàn / chứa / bắt đầu bằng) → khớp chuẩn thứ mấy.",
            ["imgbuffer"] = "Giữ N ảnh gần nhất, xuất ảnh hiện tại và ảnh lần trước (so sánh hai lần chụp, Phép toán ảnh).",
            ["enhance"] = "Tăng tương phản / độ sáng / gamma bằng bảng tra mức xám.",
            ["geotrans"] = "Xoay ảnh 90 / 180 / 270° hoặc lật trên – dưới, trái – phải.",
            ["copyfill"] = "Tô một vùng chữ nhật bằng mức xám (che vùng không xét) hoặc cắt vùng đó thành ảnh mới.",
            ["framemean"] = "Trung bình N ảnh gần nhất để giảm nhiễu (ảnh xám cùng cỡ).",
            ["ringexp"] = "Trải vành khuyên quanh tâm thành ảnh chữ nhật (kiểm tra mép tròn, chữ in vòng).",
            ["save"] = "Lưu ảnh gốc hoặc ảnh kèm kết quả theo điều kiện (tất cả / chỉ OK / chỉ NG).",
        };

        // ---------------- tham số từng tool ----------------
        public static readonly string[] Cams = { "Cam1 · GigE 192.168.10.11", "Cam2 · GigE 192.168.10.12", "Cam3 · USB3 S/N 0A41", "Cam4 · GigE 192.168.10.14" };
        private static readonly string[] Pol = { "Sáng → Tối", "Tối → Sáng", "Bất kỳ" };
        private static readonly string[] EdgeK = { "Mạnh nhất", "Đầu tiên", "Cuối cùng" };
        private static DField F(string label, string type = null, object def = null, object opt = null) => new DField(label, type, def, opt);
        private static string[] O(params string[] s) => s;

        public sealed class ParamSet { public DField[] Basic; public DField[] Run; }

        public static readonly Dictionary<string, ParamSet> Params = new Dictionary<string, ParamSet>
        {
            ["camera"] = new ParamSet
            {
                Basic = new[] { F("#Thông số cơ bản"), F("Nguồn ảnh", "sel", "Camera", O("Camera", "Ảnh cục bộ", "SDK")), F("Camera liên kết", "cam", Cams[0]),
                                F("Phơi sáng (µs)", "link", "5000"), F("Độ lợi (dB)", "link", "0"), F("Xuất Mono8", "chk", true), F("#Cài đặt trigger"), F("Lọc trigger ký tự", "chk", false) },
                Run = new[] { F("Thời gian phơi sáng (µs)", "num", 5000), F("Độ lợi (dB)", "num", 0), F("Gamma", "num", 1), F("Timeout lấy ảnh (ms)", "num", 1000), F("Số ảnh đệm", "num", 3) },
            },
            ["pattern"] = new ParamSet
            {
                Run = new[] { F("Điểm khớp tối thiểu", "range", .5, new[] { 0, 1, .01 }), F("Số lượng tìm tối đa", "num", 1), F("Phân cực", "sel", "Cùng phân cực", O("Cùng phân cực", "Bất kỳ")),
                              F("Góc bắt đầu (°)", "num", -180), F("Góc kết thúc (°)", "num", 180), F("Tỷ lệ bắt đầu", "num", 1), F("Tỷ lệ kết thúc", "num", 1),
                              F("Ngưỡng chồng lấn (%)", "num", 50), F("Sắp xếp", "sel", "Theo điểm", O("Theo điểm", "Theo X", "Theo Y")), F("Thời gian chờ (ms)", "num", 0) },
            },
            ["fixture"] = new ParamSet
            {
                Basic = new[] { F("#Nguồn hiệu chỉnh"), F("Điểm gốc", "sel", "Khớp nhanh 1 · Tâm", O("Khớp nhanh 1 · Tâm", "Nhập tay")),
                                F("Góc gốc", "sel", "Khớp nhanh 1 · Góc", O("Khớp nhanh 1 · Góc", "0°")), F("Chế độ", "sel", "Dịch + Xoay", O("Chỉ dịch", "Dịch + Xoay", "Dịch + Xoay + Tỷ lệ")) },
                Run = new[] { F("Hiệu chỉnh tỷ lệ", "chk", false) },
            },
            ["circle"] = new ParamSet
            {
                Run = new[] { F("Bán kính nhỏ nhất (px)", "num", 40), F("Bán kính lớn nhất (px)", "num", 90), F("Kiểu cạnh", "sel", "Mạnh nhất", EdgeK), F("Phân cực", "sel", "Sáng → Tối", Pol),
                              F("Ngưỡng cạnh", "num", 15), F("Kích thước lọc", "num", 1), F("Số caliper", "num", 24), F("Chiều rộng chiếu (px)", "num", 8), F("Tỷ lệ loại điểm (%)", "num", 10),
                              F("Hướng tìm", "sel", "Từ trong ra", O("Từ trong ra", "Từ ngoài vào")) },
            },
            ["line"] = new ParamSet
            {
                Run = new[] { F("Kiểu cạnh", "sel", "Mạnh nhất", EdgeK), F("Phân cực", "sel", "Tối → Sáng", Pol), F("Ngưỡng cạnh", "num", 15), F("Kích thước lọc", "num", 1),
                              F("Số caliper", "num", 12), F("Chiều rộng chiếu (px)", "num", 8), F("Tỷ lệ loại điểm (%)", "num", 10), F("Góc dung sai (°)", "num", 5) },
            },
            ["blob"] = new ParamSet
            {
                Run = new[] { F("Ngưỡng thấp", "num", 0), F("Ngưỡng cao", "num", 90), F("Phân cực", "sel", "Vật tối", O("Vật tối", "Vật sáng")), F("Số blob tối đa", "num", 10),
                              F("Diện tích nhỏ nhất", "num", 500), F("Diện tích lớn nhất", "num", 100000), F("Lấp lỗ", "chk", true),
                              F("Sắp xếp", "sel", "Diện tích giảm dần", O("Diện tích giảm dần", "Theo X", "Theo Y")) },
            },
            ["caliper"] = new ParamSet
            {
                Run = new[] { F("Chế độ", "sel", "Cặp cạnh", O("Cạnh đơn", "Cặp cạnh")), F("Phân cực cạnh 1", "sel", "Tối → Sáng", Pol), F("Phân cực cạnh 2", "sel", "Sáng → Tối", Pol),
                              F("Độ rộng dự kiến (px)", "num", 600), F("Ngưỡng cạnh", "num", 20), F("Kích thước lọc", "num", 2) },
            },
            ["distance"] = new ParamSet
            {
                Basic = new[] { F("#Đối tượng đo"), F("Đối tượng 1", "sel", "Tìm vòng tròn 1 · Tâm lỗ A", O("Tìm vòng tròn 1 · Tâm lỗ A")),
                                F("Đối tượng 2", "sel", "Tìm vòng tròn 1 · Tâm lỗ B", O("Tìm vòng tròn 1 · Tâm lỗ B")) },
                Run = new[] { F("Đơn vị", "sel", "mm", O("px", "mm")), F("Hệ số (mm/px)", "num", .05) },
            },
            ["l2c"] = new ParamSet
            {
                Basic = new[] { F("#Đối tượng đo"), F("Đường thẳng", "sel", "Tìm đường thẳng 1", O("Tìm đường thẳng 1")), F("Đường tròn", "sel", "Tìm vòng tròn 1", O("Tìm vòng tròn 1")) },
                Run = new[] { F("Đơn vị", "sel", "mm", O("px", "mm")) },
            },
            ["angle"] = new ParamSet
            {
                Basic = new[] { F("#Đối tượng đo"), F("Đường 1", "sel", "Tìm đường thẳng 1", O("Tìm đường thẳng 1")), F("Đường 2", "sel", "Trục X ảnh", O("Trục X ảnh", "Tìm đường thẳng 2")) },
                Run = new[] { F("Đơn vị", "sel", "Độ", O("Độ", "Radian")) },
            },
            ["intensity"] = new ParamSet { Run = new[] { F("Kênh", "sel", "Xám", O("Xám", "R", "G", "B")) } },
            ["qr"] = new ParamSet
            {
                Run = new[] { F("Loại mã", "sel", "QR Code", O("QR Code", "Data Matrix", "Tất cả")), F("Số mã tối đa", "num", 1), F("Phân cực", "sel", "Tự động", O("Tự động", "Đen trên trắng", "Trắng trên đen")),
                              F("Chế độ gương", "sel", "Tự động", O("Tự động", "Bình thường", "Gương")), F("Kích thước module (px)", "txt", "3 – 15"), F("Thời gian chờ (ms)", "num", 100) },
            },
            ["barcode"] = new ParamSet
            {
                Run = new[] { F("Loại mã", "sel", "EAN-13", O("Code128", "Code39", "EAN-13", "ITF")), F("Số mã tối đa", "num", 1), F("Kiểm tra checksum", "chk", true), F("Độ rộng thanh tối thiểu (px)", "num", 2) },
            },
            ["ocr"] = new ParamSet
            {
                Basic = new[] { F("#Phông chữ"), F("Thư viện phông", "sel", "LOT_FONT (đã huấn luyện)", O("LOT_FONT (đã huấn luyện)", "Phông mặc định")) },
                Run = new[] { F("Chuỗi mong đợi", "txt", "LOT 2611-A"), F("Chiều cao ký tự (px)", "txt", "30 – 50"), F("Phân cực", "sel", "Chữ tối nền sáng", O("Chữ tối nền sáng", "Chữ sáng nền tối")), F("Độ rộng nét (px)", "num", 5) },
            },
            ["color"] = new ParamSet { Run = new[] { F("Không gian màu", "sel", "HSV", O("RGB", "HSV", "Lab")), F("Số lớp màu", "num", 3) } },
            ["cond"] = new ParamSet
            {
                Basic = new[] { F("#Điều kiện"), F("Biểu thức", "txt", "Tất cả module phía trên = OK"), F("Kiểu kết hợp", "sel", "Tất cả (AND)", O("Tất cả (AND)", "Bất kỳ (OR)")) },
                Run = new[] { F("Khi thiếu dữ liệu", "sel", "Xem là NG", O("Xem là NG", "Bỏ qua")) },
            },
            ["send"] = new ParamSet
            {
                Basic = new[] { F("#Đầu ra"), F("Kiểu xuất", "sel", "Giao tiếp", O("Giao tiếp", "Biến toàn cục", "Ghi PLC")), F("Thiết bị", "dev", ""), F("Dữ liệu gửi", "txt", "{KetQua};{MaQR};{KhoangCach}") },
                Run = new[] { F("Thời gian chờ (ms)", "num", 200), F("Chờ phản hồi ACK", "chk", true), F("Số lần gửi lại", "num", 2) },
            },
            ["save"] = new ParamSet
            {
                Basic = new[] { F("#Lưu ảnh"), F("Thư mục", "txt", "D:\\VisionImages\\{date}"), F("Lưu khi", "sel", "Chỉ NG", O("Tất cả", "Chỉ OK", "Chỉ NG")), F("Định dạng", "sel", "BMP", O("BMP", "JPG", "PNG")), F("Lưu kèm lớp kết quả", "chk", true) },
                Run = new[] { F("Dung lượng tối đa (GB)", "num", 50), F("Xóa ảnh cũ sau (ngày)", "num", 30) },
            },
            ["format"] = new ParamSet { Basic = new[] { F("#Định dạng"), F("Chuỗi định dạng", "txt", "{MaQR};{KhoangCach:F3}") } },
            ["script"] = new ParamSet { Basic = new[] { F("#Script"), F("Mã script", "btn", "Mở trình soạn thảo…") } },
            ["dlanom"] = new ParamSet { Run = new[] { F("Mô hình", "sel", "anomaly_partA.bin", O("anomaly_partA.bin")), F("Ngưỡng điểm", "range", .5, new[] { 0, 1, .01 }) } },
        };
        public static readonly DField[] DefRun = { F("#Chung"), F("Bật module", "chk", true), F("Thời gian chờ (ms)", "num", 500) };

        public static ParamSet ParamsOf(string k)
        {
            if (Params.TryGetValue(k, out var p)) return p;
            if (k == "diameter" || k == "arcdef") return Params["circle"];
            return Params.TryGetValue(Base(k), out p) ? p : new ParamSet();
        }

        public static bool HasModel(string k) => k == "fastmatch" || k == "pattern" || k == "mark";

        public static readonly Dictionary<string, double> BaseMs = new Dictionary<string, double>
        {
            ["camera"] = 8.6, ["multi"] = 15.2, ["imgout"] = 2.1, ["light"] = .4, ["fastmatch"] = 6.4, ["pattern"] = 11.8, ["mark"] = 4.2, ["fixture"] = .08, ["line"] = 1.4, ["linefit"] = .2,
            ["edge"] = .9, ["multiline"] = 2.6, ["circle"] = 1.9, ["circlefit"] = .2, ["blob"] = 2.6, ["caliper"] = .9, ["rect"] = 3.1, ["peak"] = .8, ["edgex"] = .6, ["quad"] = 3.3,
            ["distance"] = .06, ["l2c"] = .07, ["angle"] = .05, ["diameter"] = .2, ["edgedist"] = .9, ["intensity"] = .4, ["histogram"] = .5, ["geogen"] = .05, ["barcode"] = 2.8,
            ["qr"] = 4.7, ["ocr"] = 5.4, ["dlocr"] = 12.5, ["dlcode"] = 9.8, ["dlseg"] = 21.3, ["dldet"] = 18.7, ["dlcls"] = 9.1, ["dlanom"] = 16.4, ["calboard"] = .15, ["caln"] = .12,
            ["distort"] = 3.2, ["cammap"] = .1, ["loadcal"] = .3, ["align"] = .05, ["rotc"] = .05, ["coord"] = .05, ["scale"] = .04, ["varcalc"] = .03, ["combine"] = 1.2, ["morph"] = 1.3,
            ["binary"] = .9, ["filter"] = 1.6, ["compute"] = 1.1, ["clarity"] = .9, ["shade"] = 2.2, ["normalize"] = 1.4, ["colorext"] = 2.1, ["colormeas"] = .8, ["colortrans"] = 1.9,
            ["color"] = .8, ["ocv"] = 6.1, ["arcdef"] = 2.4, ["linedef"] = 1.8, ["defcontrast"] = 3.6, ["cond"] = .04, ["branch"] = .03, ["branchstr"] = .03, ["logicop"] = .02,
            ["format"] = .05, ["script"] = .35, ["group"] = .1, ["timer"] = .01, ["dataset"] = .08, ["savetext"] = .6, ["loop"] = .05, ["send"] = 1.2, ["recv"] = .05, ["plc"] = 1.6, ["camio"] = .4,
            ["parse"] = .1, ["assemble"] = .1, ["save"] = 3.3,
        };

        public static IEnumerable<DTool> AllTools => Groups.SelectMany(g => g.Tools);
    }
}
