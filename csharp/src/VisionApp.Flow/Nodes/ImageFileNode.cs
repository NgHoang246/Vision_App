using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Nodes
{
    /// <summary>
    /// Nguồn ảnh từ file (thay cho Camera): một file cố định, hoặc lần lượt từng ảnh trong thư mục (mỗi lần chạy lấy ảnh kế tiếp).
    /// Dùng để dựng / chỉnh flow trên ảnh mẫu, chạy lại ảnh NG đã lưu, hoặc chạy trạm không có camera.
    /// </summary>
    public sealed class ImageFileNode : NodeType
    {
        public const string SrcFile = "Một file";
        public const string SrcFolder = "Thư mục (lần lượt)";
        public static readonly string[] Extensions = { ".bmp", ".png", ".jpg", ".jpeg", ".tif", ".tiff", ".idb", ".cdb" };

        // Vị trí ảnh hiện tại của mỗi node chế độ thư mục (theo camera + node + thư mục)
        private static readonly ConcurrentDictionary<string, int> Cursor = new ConcurrentDictionary<string, int>();
        // Ảnh đã đọc (đọc lại khi file đổi): theo file ở chế độ một file, theo node ở chế độ thư mục
        private static readonly ConcurrentDictionary<string, (string File, DateTime Stamp, FrameInput Frame)> Cache = new ConcurrentDictionary<string, (string, DateTime, FrameInput)>();

        public override string Key => "imagefile";
        public override string Category => "Nguồn ảnh";
        public override string Label => "Ảnh từ file";
        public override string Icon => "🖼";
        public override string ToolName => "File / thư mục ảnh";
        public override IReadOnlyList<PortSpec> Outputs { get; } = new[]
        {
            new PortSpec("img", "Ảnh", PortType.Image),
            new PortSpec("name", "Tên file", PortType.String),
        };
        public override IReadOnlyList<ParamSpec> Params { get; } = new[]
        {
            new ParamSpec("src", "Nguồn", ParamKind.Choice, SrcFile, null, SrcFile, SrcFolder),
            new ParamSpec("path", "Đường dẫn", ParamKind.Text, "") { Browse = "image" },
        };

        public override string Describe(FlowNode n)
        {
            var p = ParamDisplay(n, "path");
            return string.IsNullOrWhiteSpace(p) ? "Chưa chọn file" : (ParamDisplay(n, "src") == SrcFolder ? "Thư mục " : "") + Path.GetFileName(p.TrimEnd('\\', '/'));
        }

        /// <summary>Flow cần ảnh camera không: false khi flow lấy ảnh hoàn toàn từ node "Ảnh từ file" (không có node Camera đang bật).</summary>
        public static bool NeedsCamera(FlowDocument d) =>
            FrameImaging.LoadFile == null
            || d.Nodes.Any(n => n.Type == "camera" && !n.Disabled)
            || !d.Nodes.Any(n => n.Type == "imagefile" && !n.Disabled);

        /// <summary>Ảnh mà node "Ảnh từ file" đã đọc trong lần chạy (ưu tiên node trong <paramref name="among"/> nếu có), null nếu không có.</summary>
        public static FrameInput FrameOf(FlowDocument d, IDictionary<string, NodeResult> results, IEnumerable<string> among = null)
        {
            var ids = among ?? d.Nodes.Select(n => n.Id);
            foreach (var id in ids)
            {
                var n = d.Find(id);
                if (n?.Type != "imagefile" || !results.TryGetValue(id, out var r)) continue;
                if (r.Output("img") is FrameInput f && f.Image != null && !(f.Image is Simulated.SimulatedPart)) return f;
            }
            return null;
        }

        /// <summary>
        /// Đặt ảnh hiện tại của node chế độ thư mục (vị trí từ 0, theo <see cref="ListImages"/>); lần chạy giữ ảnh (HoldImage) kế tiếp
        /// sẽ đọc đúng ảnh này. Dùng khi mở ảnh đổi kết quả từ cửa sổ So sánh.
        /// </summary>
        public static void Seek(string flowId, string nodeId, string path, int index) =>
            Cursor[$"{flowId}|{nodeId}|{(path ?? "").Trim().Trim('"').ToLowerInvariant()}"] = Math.Max(0, index);

        /// <summary>Danh sách file ảnh trong thư mục, sắp theo tên.</summary>
        public static List<string> ListImages(string folder) =>
            Directory.EnumerateFiles(folder)
                .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();

        public override NodeResult Execute(NodeContext ctx)
        {
            var path = (ctx.Text("path") ?? "").Trim().Trim('"');
            var folderMode = ctx.Text("src") == SrcFolder;
            if (path.Length == 0)
                return NodeResult.Of(NodeStatus.Error, folderMode ? "Chưa chọn thư mục ảnh (nút thư mục ở Tham số)" : "Chưa chọn ảnh (nút ảnh ở Tham số)");

            if (FrameImaging.LoadFile == null)
            {
                // Bản build không có VisionPro: chuyển tiếp ảnh thử để flow vẫn chạy được
                var sim = NodeResult.Of(NodeStatus.Ok, "Ảnh giả lập (đọc file ảnh cần VisionPro)", 0.1);
                sim.Outputs["img"] = ctx.Frame;
                sim.Outputs["name"] = Path.GetFileName(path);
                return sim;
            }

            string file, pos = "";
            if (folderMode)
            {
                if (!Directory.Exists(path)) return NodeResult.Of(NodeStatus.Error, "Thư mục không tồn tại: " + path);
                var files = ListImages(path);
                if (files.Count == 0) return NodeResult.Of(NodeStatus.Error, "Thư mục không có ảnh (.bmp .png .jpg .tif .idb .cdb)");
                var key = $"{ctx.Document.CameraId}|{ctx.Node.Id}|{path.ToLowerInvariant()}";
                // Chạy liên tục: sang ảnh kế tiếp. Chạy 1 lần / chạy lại ngầm (chỉnh tham số trong panel): giữ ảnh đang xem.
                var i = (ctx.HoldImage || ctx.KeepImage ?Cursor.GetOrAdd(key, 0) : Cursor.AddOrUpdate(key, 0, (_, v) => (v + 1) % files.Count)) % files.Count;
                file = files[i];
                pos = $" · {i + 1}/{files.Count}";
            }
            else
            {
                if (!File.Exists(path)) return NodeResult.Of(NodeStatus.Error, "Không có file: " + path);
                file = path;
            }

            FrameInput frame;
            try
            {
                var stamp = File.GetLastWriteTimeUtc(file);
                // Một file: nhớ theo file. Thư mục: chỉ nhớ ảnh đang xem của node (chạy lại giữ ảnh → cùng đối tượng ảnh)
                var cacheKey = folderMode ? $"{ctx.Document.CameraId}|{ctx.Node.Id}|dir" : file;
                if (Cache.TryGetValue(cacheKey, out var c) && c.Stamp == stamp && c.File == file) frame = c.Frame;
                else
                {
                    frame = FrameImaging.LoadFile(file);
                    Cache[cacheKey] = (file, stamp, frame);
                }
            }
            catch (Exception ex) { return NodeResult.Of(NodeStatus.Error, $"Không đọc được {Path.GetFileName(file)}: {ex.Message}"); }

            var res = NodeResult.Of(NodeStatus.Ok, $"{Path.GetFileName(file)} · {frame.Width}×{frame.Height}{pos}");
            res.Outputs["img"] = frame;
            res.Outputs["name"] = Path.GetFileName(file);
            return res;
        }
    }
}
