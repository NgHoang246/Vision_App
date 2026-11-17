using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VisionApp.Flow.Vm
{
    /// <summary>Khai báo một hàng đợi dữ liệu (VisionMaster: Data Queue — tên, kiểu, số dòng tối đa).</summary>
    public sealed class DataQueueDef
    {
        public string Name { get; set; } = "queue0";
        /// <summary>int / float / string.</summary>
        public string Type { get; set; } = "float";
        public int Capacity { get; set; } = 100;
    }

    /// <summary>
    /// Hàng đợi dữ liệu dùng chung giữa các luồng (vào trước ra trước). Module Gửi dữ liệu đưa vào, module Nhận dữ liệu lấy ra.
    /// Lấy nhiều hàng đợi một lần: chỉ lấy khi mọi hàng đợi đều có dữ liệu (giữ đúng thứ tự ghép dữ liệu giữa các luồng).
    /// </summary>
    public static class DataQueues
    {
        private static readonly object Lock = new object();
        private static readonly Dictionary<string, (DataQueueDef Def, Queue<object> Q)> Map = new Dictionary<string, (DataQueueDef, Queue<object>)>(StringComparer.Ordinal);

        /// <summary>Đặt danh sách hàng đợi; hàng đợi giữ tên và kiểu thì giữ dữ liệu đang có.</summary>
        public static void Define(IEnumerable<DataQueueDef> defs)
        {
            lock (Lock)
            {
                var old = new Dictionary<string, (DataQueueDef Def, Queue<object> Q)>(Map);
                Map.Clear();
                foreach (var d in defs.Where(d => !string.IsNullOrWhiteSpace(d.Name)))
                {
                    var name = d.Name.Trim();
                    var keep = old.TryGetValue(name, out var o) && o.Def.Type == d.Type ? o.Q : new Queue<object>();
                    while (keep.Count > Math.Max(1, d.Capacity)) keep.Dequeue();
                    Map[name] = (new DataQueueDef { Name = name, Type = d.Type, Capacity = Math.Max(1, d.Capacity) }, keep);
                }
            }
        }

        public static List<DataQueueDef> Defs { get { lock (Lock) return Map.Values.Select(v => v.Def).ToList(); } }

        public static int Count(string name) { lock (Lock) return Map.TryGetValue(name, out var q) ? q.Q.Count : 0; }

        public static void Clear(string name = null)
        {
            lock (Lock) foreach (var kv in Map.Where(kv => name == null || kv.Key == name)) kv.Value.Q.Clear();
        }

        /// <summary>Chuyển giá trị theo kiểu hàng đợi; null nếu không chuyển được (vd chữ vào hàng đợi số).</summary>
        public static object Convert(string type, object v)
        {
            if (type == "string") return v is double d ? d.ToString("0.######", CultureInfo.InvariantCulture) : System.Convert.ToString(v, CultureInfo.InvariantCulture) ?? "";
            double x;
            if (v is double dd) x = dd;
            else if (v is bool b) x = b ? 1 : 0;
            else if (!double.TryParse(System.Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out x)) return null;
            return type == "int" ? Math.Round(x) : x;
        }

        public static bool Enqueue(string name, object value, out string error)
        {
            error = null;
            lock (Lock)
            {
                if (!Map.TryGetValue(name, out var q)) { error = $"Chưa có hàng đợi \"{name}\" (Công cụ › Hàng đợi dữ liệu)"; return false; }
                var v = Convert(q.Def.Type, value);
                if (v == null) { error = $"\"{value}\" không phải kiểu {q.Def.Type} của hàng đợi {name}"; return false; }
                if (q.Q.Count >= q.Def.Capacity) { error = $"Hàng đợi {name} đầy ({q.Def.Capacity} dòng)"; return false; }
                q.Q.Enqueue(v);
                return true;
            }
        }

        /// <summary>Lấy (hoặc chỉ xem, <paramref name="peek"/>) phần tử đầu của mọi hàng đợi; một hàng đợi trống thì không lấy gì.</summary>
        public static bool TryTake(IList<string> names, bool peek, out object[] values, out string error)
        {
            values = null; error = null;
            lock (Lock)
            {
                foreach (var n in names)
                {
                    if (!Map.TryGetValue(n, out var q)) { error = $"Chưa có hàng đợi \"{n}\""; return false; }
                    if (q.Q.Count == 0) { error = $"Hàng đợi {n} trống"; return false; }
                }
                values = names.Select(n => peek ? Map[n].Q.Peek() : Map[n].Q.Dequeue()).ToArray();
                return true;
            }
        }
    }
}
