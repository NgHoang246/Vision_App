using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Settings
{
    /// <summary>Một vùng có tên của node nhiều vùng (vd QR1, QR2…). Tọa độ theo hệ tọa độ ảnh vào của tool (".").</summary>
    public sealed class NamedRegion
    {
        public string Name { get; set; }
        public RoiShape Shape { get; set; } = RoiShape.Rectangle;
        public double CX { get; set; }
        public double CY { get; set; }
        public double W { get; set; }
        public double H { get; set; }
        /// <summary>Góc xoay (rad).</summary>
        public double Angle { get; set; }
        public double R { get; set; }

        public RoiGeometry ToGeometry() => new RoiGeometry { Shape = Shape, CX = CX, CY = CY, W = W, H = H, Angle = Angle, R = R };

        public static NamedRegion From(string name, RoiGeometry g) =>
            new NamedRegion { Name = name, Shape = g.Shape, CX = g.CX, CY = g.CY, W = g.W, H = g.H, Angle = g.Angle, R = g.R };
    }

    /// <summary>
    /// Danh sách vùng của node lưu trong tham số "regions" (JSON) của flow: đi theo phiên bản flow, có trong Undo / Nhân bản.
    /// Danh sách rỗng = node dùng một vùng như cũ (vùng của tool).
    /// </summary>
    public static class RegionList
    {
        public const string ParamId = "regions";

        public static List<NamedRegion> Read(FlowNode node)
        {
            if (node == null || !node.Params.TryGetValue(ParamId, out var json) || string.IsNullOrWhiteSpace(json)) return new List<NamedRegion>();
            try { return JsonConvert.DeserializeObject<List<NamedRegion>>(json) ?? new List<NamedRegion>(); }
            catch { return new List<NamedRegion>(); }
        }

        public static void Write(FlowNode node, IList<NamedRegion> list)
        {
            if (list == null || list.Count == 0) { node.Params.Remove(ParamId); return; }
            node.Params[ParamId] = JsonConvert.SerializeObject(list, new JsonSerializerSettings { Culture = CultureInfo.InvariantCulture });
        }

        /// <summary>Tên mặc định chưa dùng: "Vùng 1", "Vùng 2"…</summary>
        public static string NextName(IEnumerable<NamedRegion> list)
        {
            var used = new HashSet<string>(list.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
            for (var i = 1; ; i++) if (!used.Contains("Vùng " + i)) return "Vùng " + i;
        }
    }
}
