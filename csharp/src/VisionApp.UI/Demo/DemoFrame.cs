using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace VisionApp.UI.Demo
{
    /// <summary>Tư thế của chi tiết trong một khung hình giả lập (dịch, xoay, lỗi).</summary>
    public sealed class DFramePose
    {
        public int No;
        public double Dx, Dy, Ang;
        public string Defect;
        public double Cx => 640 + Dx;
        public double Cy => 470 + Dy;
        public double HoleB => Defect == "hole" ? 50 : 62;

        /// <summary>Điểm (lx, ly) trong hệ tọa độ chi tiết → tọa độ ảnh.</summary>
        public Point P(double lx, double ly)
        {
            var a = Ang * Math.PI / 180; var c = Math.Cos(a); var s = Math.Sin(a);
            return new Point(Cx + lx * c - ly * s, Cy + lx * s + ly * c);
        }
    }

    /// <summary>Ảnh giả lập 1280×960 (chép từ demo): chi tiết kim loại 2 lỗ, chữ LOT, mã vạch, QR; 20% khung có lỗi.</summary>
    public static class DemoFrame
    {
        /// <summary>Kích thước ảnh giả lập.</summary>
        public const int SimW = 1280, SimH = 960;
        /// <summary>Kích thước ảnh đang hiển thị (ảnh thật nếu có, không thì ảnh giả lập).</summary>
        public static int W => Real?.PixelWidth ?? SimW;
        public static int H => Real?.PixelHeight ?? SimH;

        private static BitmapSource _real;
        /// <summary>Ảnh thật từ engine (ảnh ra / ảnh vào của module); null = hiện ảnh giả lập.</summary>
        public static BitmapSource Real
        {
            get => _real;
            set
            {
                // Không chép cả ảnh ra mảng 32 bit (ảnh 3840² = 59 MB mỗi lần đổi ảnh); giá trị pixel đọc từng điểm khi cần
                _real = value;
            }
        }
        public const double MmPx = 0.05;
        private static readonly Random Rnd = new Random();
        private static int _frameNo;

        private static BitmapSource _sim;
        /// <summary>Ảnh đang hiện: ảnh thật, không có thì ảnh giả lập (chỉ vẽ khi cần — mỗi tấm 1280×960×4 byte).</summary>
        public static BitmapSource Image { get { if (_real == null) EnsureSim(); return _real ?? _sim; } private set => _sim = value; }
        private static DFramePose _pending;
        /// <summary>Đặt tư thế ảnh giả lập; chỉ vẽ khi khung ảnh cần.</summary>
        public static void SetPose(DFramePose f) => _pending = f;
        private static void EnsureSim() { var p = _pending; if (p != null) { _pending = null; Draw(p); } }
        private static byte[] _px;

        public static double R(double a, double b) => a + Rnd.NextDouble() * (b - a);

        public static Func<double> Lcg(double seed)
        {
            var s = seed;
            return () => (s = (s * 1664525 + 1013904223) % 4294967296) / 4294967296;
        }

        private static readonly List<(double P, double W)> Bars = MakeBars();
        private static readonly bool[,] Qrm = MakeQr();

        private static List<(double, double)> MakeBars()
        {
            var r = Lcg(7); var a = new List<(double, double)>(); double p = 0;
            while (p < 160) { var w = 2 + Math.Floor(r() * 4); var g = 2 + Math.Floor(r() * 3); a.Add((p, w)); p += w + g; }
            return a;
        }

        private static bool[,] MakeQr()
        {
            var r = Lcg(42); const int n = 21; var m = new bool[n, n];
            for (var y = 0; y < n; y++) for (var x = 0; x < n; x++) m[y, x] = r() < .5;
            void Fin(int ox, int oy)
            {
                for (var y = -1; y < 8; y++) for (var x = -1; x < 8; x++)
                {
                    int X = ox + x, Y = oy + y;
                    if (X < 0 || Y < 0 || X >= n || Y >= n) continue;
                    var d = Math.Max(Math.Abs(x - 3), Math.Abs(y - 3));
                    m[Y, X] = d != 2 && d != 4;
                }
            }
            Fin(0, 0); Fin(14, 0); Fin(0, 14);
            return m;
        }

        public static DFramePose NewFrame(bool random)
        {
            var f = new DFramePose { No = ++_frameNo, Dx = random ? R(-14, 14) : 0, Dy = random ? R(-10, 10) : 0, Ang = random ? R(-1.2, 1.2) : 0 };
            if (random && Rnd.NextDouble() < .2) f.Defect = new[] { "hole", "qr", "text" }[Rnd.Next(3)];
            _pending = f; // vẽ khi khung ảnh cần ảnh giả lập (luồng dùng ảnh thật thì không vẽ)
            return f;
        }

        private static SolidColorBrush B(string hex, double a = 1)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex); c.A = (byte)Math.Round(a * 255);
            var b = new SolidColorBrush(c); b.Freeze(); return b;
        }
        private static Pen Pn(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }

        public static void Draw(DFramePose f)
        {
            var dv = new DrawingVisual();
            using (var x = dv.RenderOpen())
            {
                var bg = new RadialGradientBrush { MappingMode = BrushMappingMode.Absolute, Center = new Point(640, 470), GradientOrigin = new Point(640, 470), RadiusX = 820, RadiusY = 820 };
                bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#4d4d4d"), 80.0 / 820));
                bg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#1a1a1a"), 1));
                x.DrawRectangle(bg, null, new Rect(0, 0, W, H));
                var faint = Pn(B("#ffffff", .035), 1);
                for (var i = 20; i < W; i += 40) x.DrawLine(faint, new Point(i, 0), new Point(i, H));

                x.PushTransform(new TranslateTransform(f.Cx, f.Cy));
                x.PushTransform(new RotateTransform(f.Ang));
                x.DrawRoundedRectangle(B("#000000", .4), null, new Rect(-292, -190, 600, 400), 18, 18);
                var pg = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(-300, -200), EndPoint = new Point(300, 200) };
                pg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#cfd3d8"), 0));
                pg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#aab0b7"), .55));
                pg.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#8c929a"), 1));
                x.DrawRoundedRectangle(pg, Pn(B("#5d636b"), 2), new Rect(-300, -200, 600, 400), 18, 18);
                x.DrawRoundedRectangle(null, Pn(B("#ffffff", .28), 1.5), new Rect(-290, -190, 580, 380), 14, 14);

                void Hole(double hx, double hy, double r)
                {
                    x.DrawEllipse(B("#141516"), Pn(B("#4a4f55"), 4), new Point(hx, hy), r, r);
                    var g = new StreamGeometry();
                    using (var c = g.Open())
                    {
                        double a0 = 3.6, a1 = 5.4, rr = r - 6;
                        c.BeginFigure(new Point(hx + rr * Math.Cos(a0), hy + rr * Math.Sin(a0)), false, false);
                        c.ArcTo(new Point(hx + rr * Math.Cos(a1), hy + rr * Math.Sin(a1)), new Size(rr, rr), 0, false, SweepDirection.Clockwise, true, false);
                    }
                    x.DrawGeometry(null, Pn(B("#ffffff", .18), 2), g);
                }
                Hole(-150, -60, 62); Hole(150, -60, f.HoleB);
                foreach (var (sx, sy) in new[] { (-272.0, -172.0), (272.0, -172.0), (-272.0, 172.0), (272.0, 172.0) })
                {
                    x.DrawEllipse(B("#727880"), null, new Point(sx, sy), 9, 9);
                    x.DrawLine(Pn(B("#3d4247"), 2), new Point(sx - 5, sy - 3), new Point(sx + 5, sy + 3));
                }
                var dark = B("#2b2e33");
                var ft = new FormattedText("LOT 2611-A", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 40, dark, 1.0);
                x.DrawText(ft, new Point(-270, 130 - ft.Baseline));
                if (f.Defect == "text") x.DrawRectangle(B("#a3a9b0"), null, new Rect(-150, 94, 24, 42));
                var barB = B("#202327");
                foreach (var (p, w) in Bars) x.DrawRectangle(barB, null, new Rect(-30 + p, 60, w, 64));
                var digits = new FormattedText("8935001234567", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Consolas"), 13, barB, 1.0);
                x.DrawText(digits, new Point(-18, 142 - digits.Baseline));
                const double cs = 90.0 / 21;
                x.DrawRectangle(B("#f0f0f0"), null, new Rect(170, 50, 100, 100));
                var qb = B("#1d1f22");
                for (var yy = 0; yy < 21; yy++) for (var xx = 0; xx < 21; xx++) if (Qrm[yy, xx]) x.DrawRectangle(qb, null, new Rect(175 + xx * cs, 55 + yy * cs, cs + .3, cs + .3));
                if (f.Defect == "qr")
                {
                    x.PushTransform(new RotateTransform(.5 * 180 / Math.PI, 222, 102));
                    x.DrawEllipse(B("#8c8c8c", .9), null, new Point(222, 102), 34, 20);
                    x.Pop();
                }
                x.Pop(); x.Pop();

                var rn = Lcg(f.No * 97 + 3);
                var noise = new Brush[32];
                for (var i = 0; i < 4500; i++)
                {
                    var v = (int)(rn() * 255); var lvl = v / 8;
                    var nb = noise[lvl] ?? (noise[lvl] = B("#" + (lvl * 8).ToString("X2") + (lvl * 8).ToString("X2") + (lvl * 8).ToString("X2"), .07));
                    x.DrawRectangle(nb, null, new Rect(rn() * W, rn() * H, 1.5, 1.5));
                }
            }
            var rtb = new RenderTargetBitmap(SimW, SimH, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            Image = rtb;
            _px = new byte[SimW * SimH * 4];
            rtb.CopyPixels(_px, SimW * 4, 0);
        }

        /// <summary>Màu tại điểm ảnh (R, G, B).</summary>
        public static (byte R, byte G, byte B) Pixel(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return (0, 0, 0);
            if (_real != null)
            {
                try
                {
                    var c = new FormatConvertedBitmap(new CroppedBitmap(_real, new System.Windows.Int32Rect(x, y, 1, 1)), PixelFormats.Bgra32, null, 0);
                    var px = new byte[4]; c.CopyPixels(px, 4, 0);
                    return (px[2], px[1], px[0]);
                }
                catch { return (0, 0, 0); }
            }
            EnsureSim();
            if (_px == null) return (0, 0, 0);
            var i = (y * SimW + x) * 4;
            return (_px[i + 2], _px[i + 1], _px[i]);
        }

        /// <summary>Điểm cạnh của chi tiết (để vẽ đặc trưng khi tạo mô hình).</summary>
        public static List<Point> ContourPts(DFramePose f)
        {
            var pts = new List<Point>();
            for (var x = -280; x <= 280; x += 20) { pts.Add(f.P(x, -200)); pts.Add(f.P(x, 200)); }
            for (var y = -180; y <= 180; y += 20) { pts.Add(f.P(-300, y)); pts.Add(f.P(300, y)); }
            for (var a = 0; a < 360; a += 12)
            {
                var t = a * Math.PI / 180;
                pts.Add(f.P(-150 + 62 * Math.Cos(t), -60 + 62 * Math.Sin(t)));
                pts.Add(f.P(150 + f.HoleB * Math.Cos(t), -60 + f.HoleB * Math.Sin(t)));
            }
            return pts;
        }
    }
}
