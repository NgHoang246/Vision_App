using System;
using System.Collections.Generic;
using System.Linq;
using VisionApp.Flow.Nodes.Simulated;

namespace VisionApp.Flow.Nodes
{
    /// <summary>Danh sách loại node. Đăng ký node VisionPro thật bằng <see cref="Register"/> để thay node giả lập cùng Key.</summary>
    public sealed class NodeRegistry
    {
        public static readonly string[] CategoryOrder =
            {
                "Nguồn ảnh", "Thu nhận ảnh", "Xử lý ảnh", "Xử lý màu", "Định vị", "Đo lường", "Tạo hình học", "Hiệu chuẩn", "Tính toán",
                "Phát hiện", "Phát hiện lỗi", "Nhận dạng", "Học sâu", "Logic", "Kết quả & I/O", "Giao tiếp", "Tương thích",
            };

        private readonly Dictionary<string, NodeType> _types = new Dictionary<string, NodeType>(StringComparer.Ordinal);

        public static NodeRegistry CreateSimulated()
        {
            var r = new NodeRegistry();
            r.Register(new SimCameraNode());
            r.Register(new ImageFileNode());
            r.Register(new SimPatMaxNode());
            r.Register(new SimFixtureNode());
            r.Register(new SimCaliperNode());
            r.Register(new SimBlobNode());
            r.Register(new SimConvertNode());
            r.Register(new SimFilterNode());
            r.Register(new SimFindLineNode());
            r.Register(new SimFindCircleNode());
            r.Register(new SimHistogramNode());
            r.Register(new SimIdNode());
            r.Register(new SimOcrNode());
            r.Register(new SimToolBlockNode());
            r.Register(new ConditionNode());
            r.Register(new SwitchNode());
            r.Register(new ExpressionNode());
            r.Register(new LimitNode());
            r.Register(new VariableNode());
            r.Register(new DistancePointPointNode());
            r.Register(new DistancePointLineNode());
            r.Register(new AngleLineLineNode());
            r.Register(new ResultNode());
            r.Register(new PublishNode());
            r.Register(new SaveImageNode());
            r.Register(new LogNode());
            r.Register(new PlcWriteNode());
            // Module của giao diện kiểu VisionMaster chạy trong app (VmNodes.cs)
            foreach (var n in new NodeType[]
            {
                new CircleFitNode(), new LineFitNode(), new GeoGenNode(), new LineIntersectNode(),
                new AlignNode(), new RotCenterNode(), new CoordConvertNode(), new ScaleConvertNode(),
                new CalibNPointNode(), new LoadCalibNode(), new CameraMapNode(),
                new LogicOpNode(), new FormatNode(), new ScriptNode(), new GroupNode(), new TimerNode(), new DataSetNode(), new SaveTextNode(),
                new ParseNode(), new AssembleNode(), new SendNode(), new RecvNode(), new LoopNode(),
                new AngleBisectorNode(), new MedianLineNode(), new ParallelLineNode(), new PerpendicularNode(), new PointCircleNode(),
                new PointSetNode(), new PointSetAlignNode(), new LineAlignNode(), new StringCompareNode(), new ImageBufferNode(),
                new MultiGrabNode(), new LightNode(), new CameraIoNode(),
            }) r.Register(n);
            // Module xử lý ảnh: khai báo sẵn, bản VisionPro / OpenCV thay thế cùng khóa khi có thư viện
            foreach (var n in ImageTools.All()) r.Register(n);
            return r;
        }

        public void Register(NodeType type) => _types[type.Key] = type;

        public NodeType Get(string key) =>
            _types.TryGetValue(key, out var t) ? t : throw new KeyNotFoundException($"Không có loại node \"{key}\"");

        public bool TryGet(string key, out NodeType type) => _types.TryGetValue(key, out type);

        public IEnumerable<NodeType> All =>
            _types.Values.OrderBy(t => Array.IndexOf(CategoryOrder, t.Category)).ThenBy(t => t.Label);
    }
}
