using System;

namespace VisionApp.Flow.Nodes
{
    // Kiểu dữ liệu cổng "Hình học": node giả lập và node VisionPro đều xuất các lớp này
    // (node thật chuyển CogLine / CogCircle sang đây) để node đo lường dùng chung.

    public sealed class PointG
    {
        public PointG(double x, double y) { X = x; Y = y; }
        public double X { get; }
        public double Y { get; }
        public override string ToString() => $"Điểm ({X:0.0}; {Y:0.0})";
    }

    /// <summary>Đường thẳng qua (X, Y) theo góc AngleRad (radian, hệ tọa độ ảnh).</summary>
    public sealed class LineG
    {
        public LineG(double x, double y, double angleRad) { X = x; Y = y; AngleRad = angleRad; }
        public double X { get; }
        public double Y { get; }
        public double AngleRad { get; }
        public double AngleDeg => AngleRad * 180 / Math.PI;
        public override string ToString() => $"Đường qua ({X:0.0}; {Y:0.0}) góc {AngleDeg:0.00}°";
    }

    public sealed class CircleG
    {
        public CircleG(double x, double y, double r) { X = x; Y = y; R = r; }
        public double X { get; }
        public double Y { get; }
        public double R { get; }
        public override string ToString() => $"Tròn tâm ({X:0.0}; {Y:0.0}) R {R:0.00}";
    }

    /// <summary>Hình chữ nhật xoay: tâm, rộng (trục X), cao, góc (radian).</summary>
    public sealed class RectG
    {
        public RectG(double cx, double cy, double w, double h, double angleRad) { X = cx; Y = cy; W = w; H = h; AngleRad = angleRad; }
        public double X { get; }
        public double Y { get; }
        public double W { get; }
        public double H { get; }
        public double AngleRad { get; }
        public override string ToString() => $"Chữ nhật tâm ({X:0.0}; {Y:0.0}) {W:0.0}×{H:0.0} góc {AngleRad * 180 / Math.PI:0.00}°";
    }

    public static class GeometryMath
    {
        /// <summary>Lấy điểm từ giá trị hình học: điểm, tâm đường tròn, hoặc điểm gốc của đường.</summary>
        public static PointG AsPoint(object g)
        {
            switch (g)
            {
                case PointG p: return p;
                case CircleG c: return new PointG(c.X, c.Y);
                case LineG l: return new PointG(l.X, l.Y);
                case RectG r: return new PointG(r.X, r.Y);
                default: return null;
            }
        }

        public static double Distance(PointG a, PointG b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

        /// <summary>Khoảng cách vuông góc từ điểm tới đường thẳng.</summary>
        public static double Distance(PointG p, LineG l)
        {
            double dx = Math.Cos(l.AngleRad), dy = Math.Sin(l.AngleRad);
            return Math.Abs((p.X - l.X) * dy - (p.Y - l.Y) * dx);
        }

        /// <summary>Góc nhọn giữa hai đường (0..90 độ).</summary>
        public static double AngleDeg(LineG a, LineG b)
        {
            var d = Math.Abs(a.AngleRad - b.AngleRad) % Math.PI;
            if (d > Math.PI / 2) d = Math.PI - d;
            return d * 180 / Math.PI;
        }
    }
}
