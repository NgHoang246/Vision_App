using System;
using System.Collections.Generic;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Settings
{
    // Schema cài đặt tool, trung lập với engine (VisionPro hôm nay, OpenCV sau này).
    // Engine cung cấp ToolSettings cho một node; UI (panel Inspector + khung ảnh) chỉ làm việc với schema này,
    // đọc/ghi thẳng vào tool của engine. Tool là nơi giữ tham số duy nhất (không lưu trùng trong flow JSON).

    public enum FieldKind { Number, Choice, Bool, Text }

    /// <summary>Một tham số của tool. Get/Set đọc ghi thẳng vào tool (Number: double, Choice/Text: string, Bool: bool).</summary>
    public sealed class ToolField
    {
        public ToolField(string id, string label, FieldKind kind) { Id = id; Label = label; Kind = kind; }

        public string Id { get; }
        public string Label { get; }
        public FieldKind Kind { get; }
        public string Unit { get; set; }
        public string Tip { get; set; }
        /// <summary>Tham số ít dùng: hộp tham số gom vào tab "Tham số chạy", cửa sổ chỉnh tool hiện đầy đủ.</summary>
        public bool Advanced { get; set; }
        public double Min { get; set; } = double.MinValue;
        public double Max { get; set; } = double.MaxValue;
        public double Step { get; set; } = 1;
        /// <summary>Số chữ số thập phân hiển thị (Number).</summary>
        public int Decimals { get; set; }
        public IReadOnlyList<string> Options { get; set; } = Array.Empty<string>();
        public Func<object> Get { get; set; }
        public Action<object> Set { get; set; }
        /// <summary>Có thanh trượt (Number có Min/Max hữu hạn).</summary>
        public bool HasRange => Kind == FieldKind.Number && Min > double.MinValue && Max < double.MaxValue;
    }

    public enum RoiShape { Whole, Rectangle, Circle }

    /// <summary>Hình ROI theo pixel ảnh (gốc trái trên). Rectangle: tâm, kích thước, góc xoay (rad, theo chiều kim đồng hồ trên ảnh).</summary>
    public sealed class RoiGeometry
    {
        public RoiShape Shape { get; set; }
        public double CX { get; set; }
        public double CY { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        public double Angle { get; set; }
        public double R { get; set; }

        public RoiGeometry Clone() => (RoiGeometry)MemberwiseClone();

        public static RoiGeometry Rect(double cx, double cy, double w, double h, double angle = 0) =>
            new RoiGeometry { Shape = RoiShape.Rectangle, CX = cx, CY = cy, W = w, H = h, Angle = angle };

        public static RoiGeometry Circle(double cx, double cy, double r) => new RoiGeometry { Shape = RoiShape.Circle, CX = cx, CY = cy, R = r };

        /// <summary>ROI mặc định khi chọn hình mới: giữa ảnh, khoảng 1/3 kích thước ảnh.</summary>
        public static RoiGeometry Default(RoiShape shape, double imageW, double imageH)
        {
            switch (shape)
            {
                case RoiShape.Rectangle: return Rect(imageW / 2, imageH / 2, imageW / 3, imageH / 3);
                case RoiShape.Circle: return Circle(imageW / 2, imageH / 2, Math.Min(imageW, imageH) / 6);
                default: return new RoiGeometry { Shape = RoiShape.Whole };
            }
        }

        /// <summary>4 góc của hình chữ nhật xoay (theo thứ tự gốc, X, đối, Y).</summary>
        public PointD[] Corners()
        {
            var c = Math.Cos(Angle); var s = Math.Sin(Angle);
            PointD P(double u, double v) => new PointD(CX + u * c - v * s, CY + u * s + v * c);
            return new[] { P(-W / 2, -H / 2), P(W / 2, -H / 2), P(W / 2, H / 2), P(-W / 2, H / 2) };
        }

        /// <summary>Chữ nhật xoay từ 3 góc: gốc, góc theo trục X, góc theo trục Y.</summary>
        public static RoiGeometry FromCorners(PointD origin, PointD cornerX, PointD cornerY)
        {
            var ux = cornerX.X - origin.X; var uy = cornerX.Y - origin.Y;
            var vx = cornerY.X - origin.X; var vy = cornerY.Y - origin.Y;
            return Rect(origin.X + (ux + vx) / 2, origin.Y + (uy + vy) / 2,
                Math.Sqrt(ux * ux + uy * uy), Math.Sqrt(vx * vx + vy * vy), Math.Atan2(uy, ux));
        }
    }

    /// <summary>Một vùng (ROI) của tool: vùng tìm kiếm, vùng train… Get/Set theo pixel ảnh vào của node.</summary>
    public sealed class ToolRegion
    {
        public ToolRegion(string id, string label, params RoiShape[] shapes) { Id = id; Label = label; Shapes = shapes; }
        public string Id { get; }
        public string Label { get; set; }
        /// <summary>Xóa vùng này (null = không xóa được).</summary>
        public Action Remove { get; set; }
        /// <summary>Đổi tên vùng (null = tên cố định).</summary>
        public Action<string> Rename { get; set; }
        /// <summary>Các hình được phép; có Whole = được chọn "cả ảnh" (không giới hạn vùng).</summary>
        public IReadOnlyList<RoiShape> Shapes { get; }
        public string Tip { get; set; }
        public Func<RoiGeometry> Get { get; set; }
        public Action<RoiGeometry> Set { get; set; }
        /// <summary>Vùng do cổng ROI đang nối quyết định (chỉ xem, không sửa được).</summary>
        public bool FromPort { get; set; }
        /// <summary>Hướng tìm cạnh (Caliper): vẽ mũi tên theo trục X của hình chữ nhật.</summary>
        public bool ShowDirection { get; set; }
    }

    /// <summary>Thao tác một lần (vd Train pattern). Run trả về thông báo cho người dùng.</summary>
    public sealed class ToolAction
    {
        public ToolAction(string id, string label, Func<string> run) { Id = id; Label = label; Run = run; }
        /// <summary>Thao tác cần một tệp (nạp / xuất mô hình): giao diện hỏi đường dẫn theo <paramref name="filter"/> rồi gọi <paramref name="runFile"/>.</summary>
        public ToolAction(string id, string label, string filter, bool save, Func<string, string> runFile)
        {
            Id = id; Label = label; FileFilter = filter; SaveFile = save; RunFile = runFile;
        }
        public string Id { get; }
        public string Label { get; }
        public string Tip { get; set; }
        public Func<string> Run { get; }
        /// <summary>Bộ lọc hộp chọn tệp (vd "Mô hình (*.vpp)|*.vpp"); null = thao tác không cần tệp.</summary>
        public string FileFilter { get; }
        /// <summary>true: hộp lưu tệp (xuất); false: hộp mở tệp (nạp).</summary>
        public bool SaveFile { get; }
        public Func<string, string> RunFile { get; }
    }

    public sealed class ToolSettings
    {
        public List<ToolField> Fields { get; } = new List<ToolField>();
        public List<ToolRegion> Regions { get; } = new List<ToolRegion>();
        public List<ToolAction> Actions { get; } = new List<ToolAction>();
        /// <summary>Thêm một vùng mới vào <see cref="Regions"/> (null = tool chỉ có các vùng cố định).</summary>
        public Func<ToolRegion> AddRegion { get; set; }
        /// <summary>Trạng thái ngắn của tool (vd "Pattern đã train · 312×188 px"). Đọc lại mỗi khi panel làm mới.</summary>
        public Func<string> Status { get; set; }
        /// <summary>Ghi tool ra đĩa (.vpp với VisionPro).</summary>
        public Action Save { get; set; }
        /// <summary>Kích thước ảnh vào (pixel), dùng cho ROI mặc định.</summary>
        public int ImageWidth { get; set; }
        public int ImageHeight { get; set; }
        /// <summary>Cập nhật giá trị cổng vào (ảnh vào mới sau mỗi lần chạy) mà không dựng lại settings.</summary>
        public Action<IDictionary<string, object>> UpdateInputs { get; set; }
        /// <summary>Tham số cũ trong flow JSON đã chuyển vào tool lúc tạo settings (cần lưu flow).</summary>
        public bool MigratedLegacy { get; set; }
    }

    /// <summary>
    /// Engine cung cấp settings cho node (null nếu node không có tool cấu hình được).
    /// <paramref name="inputs"/>: giá trị cổng vào của node (ảnh đã qua Fixture / Màu → xám…), để đổi tọa độ ROI và train.
    /// </summary>
    public delegate ToolSettings ToolSettingsProvider(FlowDocument doc, FlowNode node, IDictionary<string, object> inputs);
}
