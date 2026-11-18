using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Hiệu chuẩn pixel → tọa độ thực (mm): phép chiếu 3×3 (H), kèm tham số méo ống kính nếu có (ma trận camera K, hệ số méo D).
    /// Là dữ liệu của cổng kiểu "Hiệu chuẩn"; lưu thành file JSON (.calib) cạnh cấu hình tool nên đi theo phiên bản luồng.
    /// </summary>
    public sealed class CalibG
    {
        /// <summary>Ma trận 3×3 theo hàng: [x' y' w']ᵀ = H · [x y 1]ᵀ.</summary>
        public double[] H { get; set; } = { 1, 0, 0, 0, 1, 0, 0, 0, 1 };
        /// <summary>Ma trận camera 3×3 theo hàng (null: không có hiệu chuẩn méo).</summary>
        public double[] K { get; set; }
        /// <summary>Hệ số méo k1, k2, p1, p2, k3.</summary>
        public double[] D { get; set; }
        /// <summary>Sai số khớp trung bình (đơn vị thực).</summary>
        public double Rms { get; set; }
        public string Unit { get; set; } = "mm";
        public string Note { get; set; }

        public PointG Map(double x, double y)
        {
            var w = H[6] * x + H[7] * y + H[8];
            if (Math.Abs(w) < 1e-12) w = 1e-12;
            return new PointG((H[0] * x + H[1] * y + H[2]) / w, (H[3] * x + H[4] * y + H[5]) / w);
        }

        /// <summary>Tỉ lệ đơn vị thực / pixel quanh điểm (x, y) (trung bình hai trục).</summary>
        public double ScaleAt(double x, double y)
        {
            var o = Map(x, y); var a = Map(x + 1, y); var b = Map(x, y + 1);
            return (GeometryMath.Distance(o, a) + GeometryMath.Distance(o, b)) / 2;
        }

        /// <summary>Tỉ lệ đại diện (tại gốc ảnh). Với hiệu chuẩn tuyến tính thì như nhau ở mọi điểm.</summary>
        public double Scale => ScaleAt(0, 0);

        public CalibG Invert()
        {
            var m = H;
            var det = m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]);
            if (Math.Abs(det) < 1e-15) throw new InvalidOperationException("Hiệu chuẩn suy biến (không đảo được)");
            var i = new[]
            {
                (m[4] * m[8] - m[5] * m[7]) / det, (m[2] * m[7] - m[1] * m[8]) / det, (m[1] * m[5] - m[2] * m[4]) / det,
                (m[5] * m[6] - m[3] * m[8]) / det, (m[0] * m[8] - m[2] * m[6]) / det, (m[2] * m[3] - m[0] * m[5]) / det,
                (m[3] * m[7] - m[4] * m[6]) / det, (m[1] * m[6] - m[0] * m[7]) / det, (m[0] * m[4] - m[1] * m[3]) / det,
            };
            return new CalibG { H = i, Unit = "px" };
        }

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "Hiệu chuẩn {0:0.#####} {1}/px", Scale, Unit);

        public void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Serialization.AtomicFile.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
        }

        public static CalibG Load(string path) => JsonConvert.DeserializeObject<CalibG>(File.ReadAllText(path));

        /// <summary>File hiệu chuẩn của một node: &lt;thư mục tool của bản&gt;/&lt;node&gt;.calib (đi theo phiên bản như .vpp).</summary>
        public static string PathFor(Model.FlowDocument doc, Model.FlowNode node)
        {
            var dir = string.IsNullOrEmpty(doc?.ToolDir) ? Path.Combine(Path.GetTempPath(), "VisionApp", "calib", doc?.CameraId ?? "_") : doc.ToolDir;
            return Path.Combine(dir, node.Id + ".calib");
        }

        /// <summary>
        /// Khớp phép biến đổi affine (bình phương tối thiểu) từ các cặp điểm pixel → thực. Cần ≥ 3 cặp không thẳng hàng
        /// (2 cặp: tỉ lệ + xoay + tịnh tiến, không lật).
        /// </summary>
        public static CalibG FitAffine(IList<(double px, double py, double wx, double wy)> pts)
        {
            if (pts.Count < 2) throw new InvalidOperationException("Cần ít nhất 2 cặp điểm");
            if (pts.Count == 2)
            {
                // Đồng dạng: w = s·R·p + t
                double dx = pts[1].px - pts[0].px, dy = pts[1].py - pts[0].py, ex = pts[1].wx - pts[0].wx, ey = pts[1].wy - pts[0].wy;
                var d2 = dx * dx + dy * dy;
                if (d2 < 1e-12) throw new InvalidOperationException("Hai điểm pixel trùng nhau");
                var a = (ex * dx + ey * dy) / d2; var b = (ey * dx - ex * dy) / d2;
                return new CalibG { H = new[] { a, -b, pts[0].wx - a * pts[0].px + b * pts[0].py, b, a, pts[0].wy - b * pts[0].px - a * pts[0].py, 0, 0, 1 } };
            }
            // Giải hai hệ 3 ẩn (a b c) và (d e f) bằng phương trình chuẩn
            double sxx = 0, sxy = 0, sx = 0, syy = 0, sy = 0, n = pts.Count, bx0 = 0, bx1 = 0, bx2 = 0, by0 = 0, by1 = 0, by2 = 0;
            foreach (var p in pts)
            {
                sxx += p.px * p.px; sxy += p.px * p.py; sx += p.px; syy += p.py * p.py; sy += p.py;
                bx0 += p.px * p.wx; bx1 += p.py * p.wx; bx2 += p.wx;
                by0 += p.px * p.wy; by1 += p.py * p.wy; by2 += p.wy;
            }
            var A = new[] { sxx, sxy, sx, sxy, syy, sy, sx, sy, n };
            var rx = Solve3(A, new[] { bx0, bx1, bx2 }); var ry = Solve3(A, new[] { by0, by1, by2 });
            var c = new CalibG { H = new[] { rx[0], rx[1], rx[2], ry[0], ry[1], ry[2], 0, 0, 1 } };
            double e = 0;
            foreach (var p in pts) { var m = c.Map(p.px, p.py); e += (m.X - p.wx) * (m.X - p.wx) + (m.Y - p.wy) * (m.Y - p.wy); }
            c.Rms = Math.Sqrt(e / pts.Count);
            return c;
        }

        private static double[] Solve3(double[] a, double[] b)
        {
            double Det(double[] m) => m[0] * (m[4] * m[8] - m[5] * m[7]) - m[1] * (m[3] * m[8] - m[5] * m[6]) + m[2] * (m[3] * m[7] - m[4] * m[6]);
            var d = Det(a);
            if (Math.Abs(d) < 1e-9) throw new InvalidOperationException("Các điểm thẳng hàng hoặc trùng nhau — không hiệu chuẩn được");
            var r = new double[3];
            for (var k = 0; k < 3; k++)
            {
                var m = (double[])a.Clone();
                m[k] = b[0]; m[3 + k] = b[1]; m[6 + k] = b[2];
                r[k] = Det(m) / d;
            }
            return r;
        }
    }
}
