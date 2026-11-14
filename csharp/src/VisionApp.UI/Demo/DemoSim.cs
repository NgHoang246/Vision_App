using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;

namespace VisionApp.UI.Demo
{
    /// <summary>Kết quả GIẢ LẬP của từng tool (chép từ demo). Tool thật sẽ thay ở bước sau.</summary>
    public static class DemoSim
    {
        public sealed class Ctx
        {
            public DFramePose F;
            public DFlow Flow;
            public DSolution Sol;
            public Dictionary<string, DResult> Res = new Dictionary<string, DResult>();
            public Action<string, string, string> CommLog = (_, __, ___) => { };
        }

        private static readonly CultureInfo Iv = CultureInfo.InvariantCulture;
        public static string F2(double v) => v.ToString("0.00", Iv);
        public static string F3(double v) => v.ToString("0.000", Iv);
        private static double R(double a, double b) => DemoFrame.R(a, b);
        private static string Pad(int n) => n.ToString("000000");
        private static string N0(double v) => Math.Round(v).ToString("#,0", new CultureInfo("vi-VN"));

        private static DShape Poly(string c, params Point[] p) => new DShape { T = "poly", C = c, Pts = p.ToList() };
        private static DShape Line(Point a, Point b, string c, bool arrow = false, bool both = false) => new DShape { T = "line", X1 = a.X, Y1 = a.Y, X2 = b.X, Y2 = b.Y, C = c, Arrow = arrow, Both = both };
        private static DShape Text(Point p, string s, string c) => new DShape { T = "text", X = p.X, Y = p.Y, S = s, C = c };
        private static DShape Text(double x, double y, string s, string c) => new DShape { T = "text", X = x, Y = y, S = s, C = c };
        private static DShape Circle(Point p, double r, string c) => new DShape { T = "circle", X = p.X, Y = p.Y, R = r, C = c };
        private static DShape Cross(Point p, double size, string c) => new DShape { T = "cross", X = p.X, Y = p.Y, Size = size, C = c };
        private static DShape Pts(List<Point> p, string c) => new DShape { T = "pts", Pts = p, C = c };
        private static Point Pt(double x, double y) => new Point(x, y);

        public static string Gv(DSolution sol, string name) => sol.Gvars.FirstOrDefault(g => g.Name == name)?.Val ?? "";

        private static List<DRow> Gen(string k, DFramePose f, DSolution sol)
        {
            DRow r(string a, string b) => new DRow(a, b);
            switch (k)
            {
                case "multi": return new List<DRow> { r("Số ảnh", "2"), r("Kích thước ra", "2560 × 960") };
                case "imgout": return new List<DRow> { r("Đường dẫn", "D:\\VisionOut\\cam1.bmp") };
                case "light": return new List<DRow> { r("Bộ điều khiển", "Light-0 · COM5"), r("Kênh 1 / 2", "128 / 96") };
                case "rect": return new List<DRow> { r("Tâm X", F2(f.Cx)), r("Tâm Y", F2(f.Cy)), r("Rộng (px)", "600.0"), r("Cao (px)", "400.0"), r("Góc (°)", F3(f.Ang)) };
                case "peak": return new List<DRow> { r("Số đỉnh", "3"), r("Đỉnh lớn nhất", "218") };
                case "edgex": { var p = f.P(-300, -200); return new List<DRow> { r("Giao điểm X", F2(p.X)), r("Giao điểm Y", F2(p.Y)), r("Góc (°)", "90.00") }; }
                case "quad": return new List<DRow> { r("Số tứ giác", "1"), r("Diện tích (px²)", "240 000") };
                case "geogen": return new List<DRow> { r("Hình", "Điểm (640, 470)") };
                case "dlseg": return new List<DRow> { r("Số vùng", "2"), r("Diện tích vùng (px²)", "24 152") };
                case "dlcls": return new List<DRow> { r("Lớp", "Hàng tốt"), r("Điểm tin cậy", "0.982") };
                case "calboard": return new List<DRow> { r("Tỷ lệ (mm/px)", "0.0500"), r("Sai số RMS (px)", "0.12"), r("Số điểm góc", "63") };
                case "caln": return new List<DRow> { r("Số điểm", "9"), r("Sai số RMS (mm)", "0.018") };
                case "distort": return new List<DRow> { r("Sai số RMS (px)", "0.21") };
                case "cammap": return new List<DRow> { r("Ma trận", "3×3 · đã nạp") };
                case "loadcal": return new List<DRow> { r("Tệp", "calib_cam1.iwcal"), r("Tỷ lệ (mm/px)", "0.0500") };
                case "align": return new List<DRow> { r("Độ lệch X (mm)", "0.012"), r("Độ lệch Y (mm)", "-0.034"), r("Độ lệch R (°)", "0.218") };
                case "rotc": return new List<DRow> { r("Tâm xoay X", "152.31"), r("Tâm xoay Y", "-48.72") };
                case "coord": return new List<DRow> { r("X thế giới (mm)", F3(f.Cx * DemoFrame.MmPx)), r("Y thế giới (mm)", F3(f.Cy * DemoFrame.MmPx)), r("R (°)", F3(f.Ang)) };
                case "scale": return new List<DRow> { r("Hệ số", "0.0500 mm/px") };
                case "varcalc":
                    double.TryParse(Gv(sol, "KhoangCach"), NumberStyles.Float, Iv, out var kc);
                    return new List<DRow> { r("Biểu thức", "KhoangCach * 1000"), r("Kết quả", Math.Round(kc * 1000).ToString(Iv)) };
                case "combine": return new List<DRow> { r("Ảnh ra", "1280 × 960") };
                case "morph": return new List<DRow> { r("Phép", "Đóng 5 × 5") };
                case "binary": return new List<DRow> { r("Ngưỡng", "90") };
                case "filter": return new List<DRow> { r("Bộ lọc", "Gauss 5 × 5") };
                case "compute": return new List<DRow> { r("Phép", "A − B") };
                case "clarity": return new List<DRow> { new DRow("Độ nét", "0.83", null, "c", .83) };
                case "shade": return new List<DRow> { r("Mức hiệu chỉnh", "Tự động") };
                case "normalize": return new List<DRow> { r("Kiểu", "Histogram") };
                case "colorext": return new List<DRow> { r("Số vùng màu", "1"), r("Diện tích (px²)", "182 400") };
                case "colormeas": return new List<DRow> { r("L*a*b*", "72.4, −0.8, −2.1") };
                case "colortrans": return new List<DRow> { r("Không gian", "RGB → HSV") };
                case "color": return new List<DRow> { r("Màu TB (R,G,B)", "176, 181, 188"), r("Lớp màu", "Bạc (nhôm)"), r("Độ tin cậy", "0.97") };
                case "branch": return new List<DRow> { r("Nhánh thực thi", "Nhánh 1") };
                case "branchstr": return new List<DRow> { r("Chuỗi vào", "T1"), r("Nhánh thực thi", "Nhánh 1") };
                case "logicop": return new List<DRow> { r("Phép", "AND"), r("Kết quả", "1") };
                case "format": return new List<DRow> { r("Chuỗi ra", $"{(Gv(sol, "MaQR") is string q && q.Length > 0 ? q : "-")};{Gv(sol, "KhoangCach")}") };
                case "script": return new List<DRow> { r("out0", "1"), r("out1", "\"OK\"") };
                case "group": return new List<DRow> { r("Số module con", "3") };
                case "timer": return new List<DRow> { r("Thời gian (ms)", "27.41") };
                case "dataset": return new List<DRow> { r("Số dòng", "128") };
                case "savetext": return new List<DRow> { r("Tệp", "D:\\VisionData\\result.txt") };
                case "loop": return new List<DRow> { r("Số vòng lặp", "1 / 1") };
                case "camio": return new List<DRow> { r("Line1 (ra)", "Cao"), r("Line2 (ra)", "Thấp") };
                case "parse": return new List<DRow> { r("Chuỗi nhận", "T1;0"), r("Trường 1", "T1"), r("Trường 2", "0") };
                case "assemble": return new List<DRow> { r("Chuỗi ra", "#OK;15.003#") };
                default: return new List<DRow> { r("Số kết quả", "1") };
            }
        }

        public static DResult Simulate(DNode n, Ctx ctx)
        {
            var f = ctx.F; var fl = ctx.Flow; var res = new DResult(); var ok = true;
            var rows = res.Rows; var ov = res.Ov;
            Point P(double x, double y) => f.P(x, y);
            switch (n.K)
            {
                case "camera":
                    rows.Add(new DRow("Camera", n.Params.TryGetValue("Camera liên kết", out var cam) ? cam : DemoCatalog.Cams[0]));
                    rows.Add(new DRow("Độ phân giải", "1280 × 960")); rows.Add(new DRow("Định dạng pixel", "Mono8"));
                    rows.Add(new DRow("Phơi sáng (µs)", n.Params.TryGetValue("Thời gian phơi sáng (µs)", out var ex) ? ex : "5000"));
                    rows.Add(new DRow("Số khung hình", "#" + f.No));
                    break;
                case "fastmatch": case "pattern": case "mark":
                {
                    var sc = R(.93, .985); var c = P(0, 0);
                    ov.Add(Poly("auto", P(-300, -200), P(300, -200), P(300, 200), P(-300, 200)));
                    ov.Add(Cross(c, 18, "auto"));
                    ov.Add(Text(P(-300, -206), $"{n.Name}  {F3(sc)}", "auto"));
                    rows.Add(new DRow("Số lượng tìm thấy", "1", null, "n", 1)); rows.Add(new DRow("Điểm khớp", F3(sc), null, "score", sc));
                    rows.Add(new DRow("Tâm X (px)", F2(c.X))); rows.Add(new DRow("Tâm Y (px)", F2(c.Y))); rows.Add(new DRow("Góc (°)", F3(f.Ang))); rows.Add(new DRow("Tỷ lệ", "1.000"));
                    break;
                }
                case "fixture":
                {
                    Point c = P(0, 0), ax = P(140, 0), ay = P(0, -140);
                    ov.Add(Line(c, ax, "info", true)); ov.Add(Line(c, ay, "info", true));
                    ov.Add(Text(ax.X + 4, ax.Y + 6, "X", "info")); ov.Add(Text(ay.X + 4, ay.Y, "Y", "info"));
                    rows.Add(new DRow("Gốc X (px)", F2(c.X))); rows.Add(new DRow("Gốc Y (px)", F2(c.Y))); rows.Add(new DRow("Góc (°)", F3(f.Ang))); rows.Add(new DRow("Chế độ", "Dịch + Xoay"));
                    break;
                }
                case "line": case "linefit": case "edge": case "linedef":
                {
                    Point a = P(-300, -200), b = P(300, -200); var pts = new List<Point>();
                    for (var i = 0; i < 12; i++) pts.Add(P(-270 + i * 49, -200 + R(-1, 1)));
                    var st = R(.2, .6);
                    ov.Add(Line(a, b, "auto")); ov.Add(Pts(pts, "ok"));
                    rows.Add(new DRow("Điểm đầu", $"({F2(a.X)}, {F2(a.Y)})")); rows.Add(new DRow("Điểm cuối", $"({F2(b.X)}, {F2(b.Y)})"));
                    rows.Add(new DRow("Góc (°)", F3(f.Ang), null, "a", f.Ang)); rows.Add(new DRow("Độ thẳng (px)", F2(st), null, "st", st)); rows.Add(new DRow("Số điểm hợp lệ", "12 / 12"));
                    if (n.K == "linedef") rows.Add(new DRow("Số lỗi", "0", true));
                    break;
                }
                case "multiline":
                    ov.Add(Line(P(-300, -200), P(300, -200), "auto")); ov.Add(Line(P(-300, 200), P(300, 200), "auto"));
                    rows.Add(new DRow("Số đường", "2")); rows.Add(new DRow("Góc 1 (°)", F3(f.Ang))); rows.Add(new DRow("Góc 2 (°)", F3(f.Ang)));
                    break;
                case "circle": case "circlefit":
                {
                    var c = P(-150, -60); var r = 62 + R(-.4, .4); var fe = R(.3, 1.1); var pts = new List<Point>();
                    for (var a = 0; a < 24; a++) { var t = a / 24.0 * Math.PI * 2; pts.Add(Pt(c.X + (r + R(-.8, .8)) * Math.Cos(t), c.Y + (r + R(-.8, .8)) * Math.Sin(t))); }
                    ov.Add(Circle(c, r, "blue")); ov.Add(Pts(pts, "ok")); ov.Add(Cross(c, 8, "auto")); ov.Add(Text(c.X - r, c.Y - r - 4, $"R {F2(r)} px", "auto"));
                    rows.Add(new DRow("Tâm X (px)", F2(c.X), null, "cx", c.X)); rows.Add(new DRow("Tâm Y (px)", F2(c.Y), null, "cy", c.Y));
                    rows.Add(new DRow("Bán kính (px)", F2(r), null, "r", r)); rows.Add(new DRow("Bán kính (mm)", F3(r * DemoFrame.MmPx)));
                    rows.Add(new DRow("Sai số khớp", F3(fe), null, "fe", fe)); rows.Add(new DRow("Số điểm biên", "24", null, "np", 24));
                    break;
                }
                case "arcdef":
                {
                    ok = f.Defect != "hole"; var c = P(150, -60);
                    ov.Add(Circle(c, f.HoleB, "auto")); ov.Add(Text(c.X - f.HoleB, c.Y - f.HoleB - 4, ok ? "Cạnh cung OK" : "Lỗi bán kính", "auto"));
                    rows.Add(new DRow("Số lỗi", ok ? "0" : "1", ok)); rows.Add(new DRow("Độ lệch lớn nhất (px)", ok ? F2(R(.3, .9)) : "12.00"));
                    break;
                }
                case "blob":
                {
                    Point A = P(-150, -60), Bp = P(150, -60);
                    DShape Box(Point c, double r) => Poly("auto", Pt(c.X - r, c.Y - r), Pt(c.X + r, c.Y - r), Pt(c.X + r, c.Y + r), Pt(c.X - r, c.Y + r));
                    var a2 = Math.Round(Math.PI * f.HoleB * f.HoleB);
                    ov.Add(Box(A, 62)); ov.Add(Box(Bp, f.HoleB)); ov.Add(Text(A.X - 62, A.Y - 66, "#1", "auto")); ov.Add(Text(Bp.X - f.HoleB, Bp.Y - f.HoleB - 4, "#2", "auto"));
                    rows.Add(new DRow("Số blob", "2", null, "n", 2)); rows.Add(new DRow("Diện tích #1 (px²)", N0(Math.PI * 62 * 62))); rows.Add(new DRow("Diện tích #2 (px²)", N0(a2), null, "area", a2));
                    break;
                }
                case "caliper": case "edgedist":
                {
                    var w = 600 * DemoFrame.MmPx + R(-.05, .05);
                    Point m1 = P(-300, 0), m2 = P(300, 0);
                    ov.Add(Line(P(-300, -30), P(-300, 30), "auto")); ov.Add(Line(P(300, -30), P(300, 30), "auto")); ov.Add(Line(m1, m2, "auto", true, true));
                    ov.Add(Text((m1.X + m2.X) / 2 - 40, m1.Y - 6, $"{F3(w)} mm", "auto"));
                    rows.Add(new DRow("Độ rộng (mm)", F3(w), null, "w", w)); rows.Add(new DRow("Số cặp cạnh", "1")); rows.Add(new DRow("Độ tương phản", "86"));
                    break;
                }
                case "distance":
                {
                    Point a = P(-150, -60), b = P(150, -60);
                    var d = (b - a).Length * DemoFrame.MmPx + R(-.03, .03); res.Data = F3(d);
                    ov.Add(Line(a, b, "auto", true, true)); ov.Add(Text((a.X + b.X) / 2 - 40, (a.Y + b.Y) / 2 - 6, $"{F3(d)} mm", "auto"));
                    rows.Add(new DRow("Khoảng cách (mm)", F3(d), null, "d", d)); rows.Add(new DRow("Khoảng cách (px)", F2(d / DemoFrame.MmPx)));
                    rows.Add(new DRow("Sai lệch so với 15 mm", (d - 15 >= 0 ? "+" : "") + F3(d - 15)));
                    break;
                }
                case "l2c":
                {
                    Point c = P(-150, -60), p = P(-150, -200); var d = 140 * DemoFrame.MmPx + R(-.02, .02);
                    ov.Add(Line(c, p, "auto", true, true)); ov.Add(Text(p.X + 6, (c.Y + p.Y) / 2, $"{F3(d)} mm", "auto"));
                    rows.Add(new DRow("Khoảng cách (mm)", F3(d), null, "d", d)); rows.Add(new DRow("Điểm chiếu X", F2(p.X))); rows.Add(new DRow("Điểm chiếu Y", F2(p.Y)));
                    break;
                }
                case "angle":
                {
                    var v = f.Ang + R(-.05, .05); Point a = P(-300, -200), b = P(-120, -200);
                    ov.Add(Line(a, b, "auto")); ov.Add(Line(a, Pt(a.X + 180, a.Y), "info")); ov.Add(Text(a.X, a.Y - 8, $"{F3(v)}°", "auto"));
                    rows.Add(new DRow("Góc (°)", F3(v), null, "a", v)); rows.Add(new DRow("Đường 1", "Tìm đường thẳng")); rows.Add(new DRow("Đường 2", "Trục X ảnh"));
                    break;
                }
                case "diameter":
                {
                    var c = P(150, -60); var r = f.HoleB + R(-.4, .4); var d = 2 * r * DemoFrame.MmPx; res.Data = F3(d);
                    ov.Add(Circle(c, r, "auto")); ov.Add(Line(Pt(c.X - r, c.Y), Pt(c.X + r, c.Y), "auto", true, true)); ov.Add(Text(c.X - r, c.Y - r - 4, $"Ø {F3(d)} mm", "auto"));
                    rows.Add(new DRow("Đường kính (mm)", F3(d), null, "d", d)); rows.Add(new DRow("Đường kính (px)", F2(2 * r))); rows.Add(new DRow("Độ tròn", F3(R(.975, .995))));
                    break;
                }
                case "intensity": case "histogram":
                {
                    var r = n.Roi ?? new DRoi(0, 0, DemoFrame.W, DemoFrame.H);
                    double s = 0, s2 = 0, c = 0; int mn = 255, mx = 0;
                    for (var y = r.Y; y < r.Y + Math.Max(1, r.H); y += 2)
                        for (var x = r.X; x < r.X + Math.Max(1, r.W); x += 2)
                        {
                            var g = DemoFrame.Pixel(x, y).R; s += g; s2 += g * g; c++; mn = Math.Min(mn, g); mx = Math.Max(mx, g);
                        }
                    var m = c == 0 ? 0 : s / c; var sd = c == 0 ? 0 : Math.Sqrt(Math.Max(0, s2 / c - m * m));
                    rows.Add(new DRow("Độ xám trung bình", F2(m), null, "m", m)); rows.Add(new DRow("Độ lệch chuẩn", F2(sd))); rows.Add(new DRow("Nhỏ nhất / lớn nhất", $"{mn} / {mx}"));
                    break;
                }
                case "barcode":
                    ov.Add(Poly("auto", P(-36, 54), P(146, 54), P(146, 148), P(-36, 148))); ov.Add(Text(P(-36, 48), "8935001234567", "auto"));
                    rows.Add(new DRow("Số mã", "1", true)); rows.Add(new DRow("Nội dung", "8935001234567")); rows.Add(new DRow("Loại mã", "EAN-13")); rows.Add(new DRow("Chất lượng", "B"));
                    res.Data = "8935001234567";
                    break;
                case "qr": case "dlcode":
                {
                    ok = f.Defect != "qr"; var s = ok ? $"VM-2611-{Pad(f.No)}" : "—"; res.Data = s;
                    ov.Add(Poly("auto", P(166, 46), P(274, 46), P(274, 154), P(166, 154))); ov.Add(Text(P(166, 40), ok ? s : "Không đọc được", "auto"));
                    rows.Add(new DRow("Số mã", ok ? "1" : "0", ok)); rows.Add(new DRow("Nội dung", s)); rows.Add(new DRow("Chất lượng (ISO 15415)", ok ? "A" : "—")); rows.Add(new DRow("Loại mã", "QR Code · 21×21"));
                    break;
                }
                case "ocr": case "dlocr":
                {
                    ok = f.Defect != "text"; var s = ok ? "LOT 2611-A" : "LOT 26?1-A"; var sc = ok ? R(.88, .96) : .41; res.Data = s;
                    ov.Add(Poly("auto", P(-276, 90), P(-44, 90), P(-44, 140), P(-276, 140))); ov.Add(Text(P(-276, 84), $"{s}  ({F2(sc)})", "auto"));
                    rows.Add(new DRow("Chuỗi đọc được", s, ok)); rows.Add(new DRow("Chuỗi mong đợi", "LOT 2611-A")); rows.Add(new DRow("Điểm tin cậy", F2(sc), null, "sc", sc)); rows.Add(new DRow("Số ký tự", "10"));
                    break;
                }
                case "ocv":
                {
                    ok = f.Defect != "text";
                    ov.Add(Poly("auto", P(-276, 90), P(-44, 90), P(-44, 140), P(-276, 140)));
                    if (!ok) { var d = P(-138, 115); ov.Add(Circle(d, 26, "ng")); ov.Add(Text(d.X - 26, d.Y - 30, "Thiếu nét ký tự", "ng")); }
                    rows.Add(new DRow("Số ký tự lỗi", ok ? "0" : "1", ok)); rows.Add(new DRow("Điểm chất lượng in", ok ? F2(R(.9, .97)) : "0.52"));
                    break;
                }
                case "defcontrast":
                {
                    ok = f.Defect != "qr";
                    if (!ok) { var d = P(222, 102); ov.Add(Circle(d, 38, "ng")); ov.Add(Text(d.X - 38, d.Y - 42, "Vết bẩn", "ng")); }
                    rows.Add(new DRow("Số vùng lỗi", ok ? "0" : "1", ok)); rows.Add(new DRow("Diện tích lỗi (px²)", ok ? "0" : "2 136"));
                    break;
                }
                case "dldet":
                {
                    void Bx(Point c, double r, string s)
                    {
                        ov.Add(Poly("blue", Pt(c.X - r, c.Y - r), Pt(c.X + r, c.Y - r), Pt(c.X + r, c.Y + r), Pt(c.X - r, c.Y + r)));
                        ov.Add(Text(c.X - r, c.Y - r - 3, s, "blue"));
                    }
                    Bx(P(-150, -60), 66, "lỗ 0.99"); Bx(P(150, -60), f.HoleB + 4, "lỗ 0.98"); Bx(P(220, 100), 52, "mã QR 0.97");
                    rows.Add(new DRow("Số đối tượng", "3")); rows.Add(new DRow("Lớp", "lỗ ×2, mã QR ×1"));
                    break;
                }
                case "dlanom":
                {
                    var bad = f.Defect != null; var sc = bad ? R(.72, .9) : R(.05, .2);
                    if (bad)
                    {
                        var d = f.Defect == "text" ? P(-138, 115) : f.Defect == "qr" ? P(222, 102) : P(150, -60);
                        ov.Add(Circle(d, 45, "ng")); ov.Add(Text(d.X - 45, d.Y - 49, $"Bất thường {F2(sc)}", "ng"));
                    }
                    rows.Add(new DRow("Điểm bất thường", F3(sc), null, "sc", sc)); rows.Add(new DRow("Vùng bất thường", bad ? "1" : "0"));
                    break;
                }
                case "cond":
                {
                    var bad = fl.Ancestors(n).Where(m => ctx.Res.TryGetValue(m.Id, out var x) && !x.Ok).ToList();
                    ok = bad.Count == 0;
                    rows.Add(new DRow("Biểu thức", "Tất cả module phía trên = OK")); rows.Add(new DRow("Kết quả", ok ? "1" : "0", ok)); rows.Add(new DRow("Số điều kiện NG", bad.Count.ToString()));
                    foreach (var m in bad) rows.Add(new DRow("  ↳ NG tại", $"{m.No} {m.Name}", false));
                    break;
                }
                case "send": case "plc":
                {
                    var anc = fl.Ancestors(n);
                    var all = anc.All(m => !ctx.Res.TryGetValue(m.Id, out var x) || x.Ok);
                    var qn = anc.FirstOrDefault(m => m.K == "qr"); var dn = anc.FirstOrDefault(m => m.K == "distance");
                    var q = qn != null && ctx.Res.TryGetValue(qn.Id, out var qr) ? qr.Data : "-";
                    var d = dn != null && ctx.Res.TryGetValue(dn.Id, out var dr) ? dr.Data : "-";
                    var msg = $"{(all ? "OK" : "NG")};{q};{d}"; var dev = ctx.Sol.Devices[0];
                    rows.Add(new DRow("Thiết bị", $"1 {dev.Name} · {dev.Ip}:{dev.Port}", dev.On)); rows.Add(new DRow("Chuỗi gửi", msg));
                    rows.Add(new DRow("Kết quả gửi", all ? "OK" : "NG", all)); rows.Add(new DRow("Phản hồi", "ACK", true));
                    ctx.CommLog("TX", $"{dev.Ip}:{dev.Port}", msg); ctx.CommLog("RX", $"{dev.Ip}:{dev.Port}", "ACK");
                    break;
                }
                case "save":
                {
                    var all = fl.Ancestors(n).All(m => !ctx.Res.TryGetValue(m.Id, out var x) || x.Ok);
                    rows.Add(new DRow("Điều kiện lưu", n.Params.TryGetValue("Lưu khi", out var w) ? w : "Chỉ NG"));
                    rows.Add(new DRow("Trạng thái", all ? "Bỏ qua (sản phẩm OK)" : "Đã lưu"));
                    rows.Add(new DRow("Đường dẫn", all ? "—" : $"D:\\VisionImages\\{DateTime.Now:yyyy-MM-dd}\\NG_{Pad(f.No)}.bmp"));
                    break;
                }
            }
            if (rows.Count == 0) rows.AddRange(Gen(n.K, f, ctx.Sol));
            foreach (var kv in n.Checks)
            {
                if (!kv.Value.On) continue;
                var row = rows.FirstOrDefault(r => r.Key == kv.Key);
                if (row == null) continue;
                var pass = row.Num >= kv.Value.Min && row.Num <= kv.Value.Max;
                row.Ok = pass; if (!pass) ok = false;
            }
            foreach (var o in ov) if (o.C == "auto") o.C = ok ? "ok" : "ng";
            res.Ok = ok;
            res.Ms = (DemoCatalog.BaseMs.TryGetValue(n.K, out var bm) ? bm : .1) * R(.85, 1.15);
            return res;
        }
    }
}
