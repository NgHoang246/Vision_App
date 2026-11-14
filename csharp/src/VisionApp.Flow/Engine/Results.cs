using System.Collections.Generic;

namespace VisionApp.Flow.Engine
{
    public enum NodeStatus { Idle, Pending, Running, Ok, Ng, Error, Skipped, Disabled }

    /// <summary>Kết quả cuối của flow cho một lần trigger.</summary>
    public enum FlowVerdict { None, Ok, Ng, Error }

    public sealed class NodeResult
    {
        public NodeStatus Status { get; set; }
        public Dictionary<string, object> Outputs { get; } = new Dictionary<string, object>();
        /// <summary>Thời gian xử lý (ms). Node thật để 0, engine tự đo.</summary>
        public double Ms { get; set; }
        /// <summary>Một dòng mô tả kết quả chính, hiện trên node và bảng kết quả.</summary>
        public string Summary { get; set; } = "";
        /// <summary>Đồ họa dạng dữ liệu để VisionImageView tự vẽ (không phụ thuộc đồ họa VisionPro).</summary>
        public List<OverlayGraphic> Graphics { get; } = new List<OverlayGraphic>();
        /// <summary>Chi tiết thêm, ví dụ kết quả từng điều kiện.</summary>
        public List<DetailLine> Details { get; } = new List<DetailLine>();

        public static NodeResult Of(NodeStatus status, string summary, double ms = 0) =>
            new NodeResult { Status = status, Summary = summary, Ms = ms };

        public object Output(string port) => Outputs.TryGetValue(port, out var v) ? v : null;
    }

    public sealed class DetailLine
    {
        public DetailLine(bool? ok, string text) { Ok = ok; Text = text; }
        /// <summary>null = bỏ qua.</summary>
        public bool? Ok { get; }
        public string Text { get; }
    }

    public struct PointD
    {
        public PointD(double x, double y) { X = x; Y = y; }
        public double X { get; }
        public double Y { get; }
    }

    public enum GraphicKind { Polygon, Line, Cross, Label }
    public enum GraphicColor { Ok, Ng, Roi, Info, Muted }

    /// <summary>Một hình vẽ trên ảnh, tọa độ theo pixel ảnh gốc.</summary>
    public sealed class OverlayGraphic
    {
        public GraphicKind Kind { get; set; }
        public List<PointD> Points { get; set; } = new List<PointD>();
        public GraphicColor Color { get; set; } = GraphicColor.Info;
        public bool Dashed { get; set; }
        /// <summary>Tọa độ đã là pixel ảnh gốc (engine không đổi hệ tọa độ nữa).</summary>
        public bool Pixel { get; set; }
        public string Text { get; set; }
    }

    /// <summary>Ảnh đầu vào của một lần chạy. Image là ICogImage khi chạy thật, SimulatedPart khi giả lập.</summary>
    public sealed class FrameInput
    {
        public FrameInput(int index, object image, int width = 2448, int height = 2048)
        {
            Index = index; Image = image; Width = width; Height = height;
        }
        public int Index { get; }
        public object Image { get; }
        public int Width { get; }
        public int Height { get; }
    }
}
