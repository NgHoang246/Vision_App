using System;
using System.Collections.Generic;
using VisionApp.Flow.Engine;

namespace VisionApp.Flow.Nodes.Simulated
{
    /// <summary>
    /// Ảnh giả lập một chi tiết kim loại (dùng khi chưa có camera/VisionPro).
    /// Tọa độ theo pixel ảnh 2448×2048; chiều rộng thật 12 mm ≈ 900 px.
    /// </summary>
    public sealed class SimulatedPart
    {
        public const double ImageW = 2448, ImageH = 2048, LengthPx = 1500, HeightPx = 900;

        public bool Found { get; set; }
        public double CenterX { get; set; }
        public double CenterY { get; set; }
        public double AngleDeg { get; set; }
        /// <summary>Chiều rộng đo được (mm), danh định 12.000.</summary>
        public double WidthMm { get; set; }
        public List<Mark> Scratches { get; } = new List<Mark>();
        public Mark Dust { get; set; }

        public bool IsDefective => !Found || Math.Abs(WidthMm - 12) > 0.1 || Scratches.Count > 0;

        /// <summary>Điểm (u, v) trong khung chi tiết (0..1) → pixel ảnh.</summary>
        public PointD Map(double u, double v)
        {
            var x = -LengthPx / 2 + u * LengthPx;
            var y = -HeightPx / 2 + v * HeightPx;
            var a = AngleDeg * Math.PI / 180;
            return new PointD(CenterX + x * Math.Cos(a) - y * Math.Sin(a), CenterY + x * Math.Sin(a) + y * Math.Cos(a));
        }

        public List<PointD> Rect(double u0, double v0, double u1, double v1) =>
            new List<PointD> { Map(u0, v0), Map(u1, v0), Map(u1, v1), Map(u0, v1) };

        public sealed class Mark
        {
            public double U { get; set; }
            public double V { get; set; }
            /// <summary>Độ dài theo tỉ lệ chiều dài chi tiết.</summary>
            public double Len { get; set; }
            public double AngleRad { get; set; }
            public double AreaPx { get; set; }
            public bool IsDust { get; set; }
            public double EndU => U + Math.Cos(AngleRad) * Len;
            public double EndV => V + Math.Sin(AngleRad) * Len * (LengthPx / HeightPx);
        }
    }

    /// <summary>Thư mục ảnh giả lập: 480 ảnh, ảnh số 12 có 2 vết xước (giống demo HTML).</summary>
    public static class SimulatedImages
    {
        public const int Count = 480;

        public static FrameInput Frame(int index) => new FrameInput(index, Part(index));

        public static SimulatedPart Part(int i)
        {
            var r = new Random(i * 9973 + 17);
            var p = new SimulatedPart
            {
                Found = i == 12 || r.NextDouble() > 0.03,
                AngleDeg = (r.NextDouble() - 0.5) * 3,
                CenterX = SimulatedPart.ImageW / 2 + (r.NextDouble() - 0.5) * 200,
                CenterY = SimulatedPart.ImageH / 2 + (r.NextDouble() - 0.5) * 160,
                WidthMm = 12 + (r.NextDouble() - 0.5) * 0.22,
            };
            var n = r.NextDouble() < 0.08 ? (r.NextDouble() < 0.6 ? 1 : 2) : 0;
            if (r.NextDouble() < 0.05)
                p.Dust = new SimulatedPart.Mark { U = 0.05 + r.NextDouble() * 0.2, V = 0.2 + r.NextDouble() * 0.6, Len = 0.004, AreaPx = 30 + r.NextDouble() * 40, IsDust = true };
            if (i == 12) { p.WidthMm = 12.02; n = 2; p.Dust = null; }
            for (var k = 0; k < n; k++)
                p.Scratches.Add(new SimulatedPart.Mark
                {
                    U = 0.03 + r.NextDouble() * 0.17, V = 0.15 + r.NextDouble() * 0.7,
                    Len = 0.05 + r.NextDouble() * 0.07, AngleRad = (r.NextDouble() - 0.5) * 0.9,
                    AreaPx = 180 + r.NextDouble() * 260,
                });
            if (i == 12) { p.Scratches[0].AreaPx = 412; p.Scratches[1].AreaPx = 236; }
            return p;
        }
    }

    public sealed class Pose
    {
        public double X { get; set; }
        public double Y { get; set; }
        public double AngleDeg { get; set; }
        public override string ToString() => $"({X:0.0}; {Y:0.0}; {AngleDeg:0.0}°)";
    }

    public sealed class RegionRef
    {
        public string Name { get; set; }
        public double U0 { get; set; }
        public double V0 { get; set; }
        public double U1 { get; set; }
        public double V1 { get; set; }
        public override string ToString() => Name;
    }
}
