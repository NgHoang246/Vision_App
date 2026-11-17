using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Settings
{
    /// <summary>
    /// Vùng loại trừ của module (VisionMaster: Mask area — đa giác tối đa 32 đỉnh, phần ảnh trong vùng không xử lý).
    /// Lưu trong tham số "mask" (JSON) của node, tọa độ pixel của ảnh vào. Không bám theo Hiệu chỉnh vị trí.
    /// </summary>
    public static class MaskList
    {
        public const string ParamId = "mask";
        public const int MaxVertices = 32;

        /// <summary>Mỗi đa giác là danh sách x0, y0, x1, y1…</summary>
        public static List<double[]> Read(FlowNode node)
        {
            if (node == null || !node.Params.TryGetValue(ParamId, out var json) || string.IsNullOrWhiteSpace(json)) return new List<double[]>();
            try { return (JsonConvert.DeserializeObject<List<double[]>>(json) ?? new List<double[]>()).Where(p => p != null && p.Length >= 6).ToList(); }
            catch { return new List<double[]>(); }
        }

        public static void Write(FlowNode node, IList<double[]> polys)
        {
            if (polys == null || polys.Count == 0) { node.Params.Remove(ParamId); return; }
            node.Params[ParamId] = JsonConvert.SerializeObject(polys.Select(p => p.Select(v => Math.Round(v, 1)).ToArray()), new JsonSerializerSettings { Culture = CultureInfo.InvariantCulture });
        }

        /// <summary>
        /// Ảnh mặt nạ w×h (theo hàng): 255 = xử lý, 0 = loại trừ (điểm có tâm pixel nằm trong đa giác, quy tắc chẵn lẻ).
        /// Đúng quy ước mặt nạ của VisionPro (0 = don't care).
        /// </summary>
        public static byte[] Rasterize(int w, int h, IEnumerable<double[]> polys)
        {
            var m = new byte[w * h];
            for (var i = 0; i < m.Length; i++) m[i] = 255;
            foreach (var p in polys)
            {
                var n = p.Length / 2;
                if (n < 3) continue;
                var xs = new List<double>();
                for (var y = 0; y < h; y++)
                {
                    var cy = y + 0.5; xs.Clear();
                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        double xi = p[2 * i], yi = p[2 * i + 1], xj = p[2 * j], yj = p[2 * j + 1];
                        if ((yi > cy) != (yj > cy)) xs.Add(xi + (cy - yi) / (yj - yi) * (xj - xi));
                    }
                    xs.Sort();
                    for (var k = 0; k + 1 < xs.Count; k += 2)
                    {
                        var x0 = Math.Max(0, (int)Math.Ceiling(xs[k] - 0.5)); var x1 = Math.Min(w - 1, (int)Math.Floor(xs[k + 1] - 0.5));
                        for (var x = x0; x <= x1; x++) m[y * w + x] = 0;
                    }
                }
            }
            return m;
        }
    }
}
