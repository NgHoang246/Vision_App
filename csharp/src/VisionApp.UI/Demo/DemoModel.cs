using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace VisionApp.UI.Demo
{
    // Mô hình dữ liệu của giao diện kiểu VisionMaster (giải pháp → luồng → module một cổng vào / một cổng ra).

    public sealed class DRoi
    {
        public DRoi() { }
        public DRoi(int x, int y, int w, int h, string shape = "rect") { X = x; Y = y; W = w; H = h; Shape = shape; }
        public int X, Y, W, H;
        public string Shape = "rect";
        /// <summary>Góc xoay của chữ nhật quanh tâm (độ, chiều kim đồng hồ trên ảnh).</summary>
        public double A;
        public DRoi Clone() => new DRoi(X, Y, W, H, Shape) { A = A };
    }

    public sealed class DCheck { public bool On; public double Min, Max; }

    public enum DStatus { Idle, Run, Ok, Ng }

    public sealed class DNode
    {
        public string Id, K, Name;
        public int No;
        public double X, Y;
        public Dictionary<string, string> Params = new Dictionary<string, string>();
        public DRoi Roi;
        public string RoiMode = "draw";
        public Dictionary<string, DCheck> Checks = new Dictionary<string, DCheck>();
        /// <summary>Phần hiển thị lên ảnh bị tắt (shape / center / pts / text).</summary>
        public Dictionary<string, bool> Disp = new Dictionary<string, bool>();
        /// <summary>Nhãn kết quả → tên biến toàn cục.</summary>
        public Dictionary<string, string> Bind = new Dictionary<string, string>();
        public DRoi Tpl;
        [JsonIgnore] public DStatus St = DStatus.Idle;
        [JsonIgnore] public DResult Res;

        public bool Enabled => !(Params.TryGetValue("Bật module", out var v) && v == "False");
        public bool DispOn(string cat) => !(Disp.TryGetValue(cat, out var off) && !off);
    }

    public sealed class DEdge { public string Id, From, To; }

    public sealed class DView { public double X, Y, S = 1; }

    public sealed class DFlow
    {
        public string Id = "f" + Guid.NewGuid().ToString("N").Substring(0, 6), Name;
        public List<DNode> Nodes = new List<DNode>();
        public List<DEdge> Edges = new List<DEdge>();
        public int Seq, Eseq;
        public Dictionary<string, int> Cnt = new Dictionary<string, int>();
        public DView View;
        public int Runs;
        public double? LastMs, ToolMs, AlgMs;
        public bool Enabled = true, StopOnNG;
        public int Interval = 200;

        public DNode Node(string id) => Nodes.FirstOrDefault(n => n.Id == id);

        public List<DNode> Ancestors(DNode n)
        {
            var outSet = new HashSet<string>(); var st = new Stack<string>(); st.Push(n.Id);
            while (st.Count > 0) { var id = st.Pop(); foreach (var e in Edges) if (e.To == id && outSet.Add(e.From)) st.Push(e.From); }
            return outSet.Select(Node).Where(x => x != null).ToList();
        }

        public bool Reaches(DNode from, DNode to)
        {
            var st = new Stack<string>(); st.Push(from.Id); var seen = new HashSet<string>();
            while (st.Count > 0) { var id = st.Pop(); if (id == to.Id) return true; if (!seen.Add(id)) continue; foreach (var e in Edges) if (e.From == id) st.Push(e.To); }
            return false;
        }

        /// <summary>Thứ tự chạy: từ trên xuống, cùng hàng từ trái sang.</summary>
        public List<DNode> Topo()
        {
            var indeg = Nodes.ToDictionary(n => n.Id, n => 0);
            foreach (var e in Edges) if (indeg.ContainsKey(e.To)) indeg[e.To]++;
            var q = new List<DNode>(Nodes.Where(n => indeg[n.Id] == 0).OrderBy(n => n.Y).ThenBy(n => n.X));
            var res = new List<DNode>();
            while (q.Count > 0)
            {
                var n = q[0]; q.RemoveAt(0); res.Add(n);
                foreach (var m in Edges.Where(e => e.From == n.Id).Select(e => Node(e.To)).Where(m => m != null).OrderBy(m => m.X))
                    if (--indeg[m.Id] == 0) q.Add(m);
            }
            return res;
        }
    }

    public sealed class DGvar { public string Name, Type, Val, Remark; }

    public sealed class DDevice { public string Name, Type, Ip; public int Port; public bool On, Upload, Recon; }

    public sealed class DSolution
    {
        public string Name;
        public List<DFlow> Flows = new List<DFlow>();
        public int Cur;
        public bool Locked;
        public int Nid;
        public string Script;
        public List<DGvar> Gvars = new List<DGvar>
        {
            new DGvar { Name = "KetQua", Type = "int", Val = "0", Remark = "1 = OK, 0 = NG" },
            new DGvar { Name = "KhoangCach", Type = "float", Val = "0", Remark = "mm" },
            new DGvar { Name = "MaQR", Type = "string", Val = "", Remark = "Nội dung mã QR" },
            new DGvar { Name = "SoLuongOK", Type = "int", Val = "0", Remark = "Hệ thống tự đếm" },
            new DGvar { Name = "SoLuongNG", Type = "int", Val = "0", Remark = "Hệ thống tự đếm" },
        };
        public List<DDevice> Devices = new List<DDevice>
        {
            new DDevice { Name = "TCP Client", Type = "TCP Client", Ip = "192.168.1.10", Port = 9600, On = true, Upload = true, Recon = true },
            new DDevice { Name = "Modbus TCP", Type = "Modbus", Ip = "192.168.1.20", Port = 502, On = false, Upload = false, Recon = true },
            new DDevice { Name = "COM3", Type = "Serial", Ip = "COM3", Port = 115200, On = true, Upload = true, Recon = false },
        };

        [JsonIgnore] public DFlow F => Flows[Math.Max(0, Math.Min(Cur, Flows.Count - 1))];

        public static DFlow MkFlow(string name) => new DFlow { Name = name };

        public DNode AddNode(DFlow fl, string k, double x, double y, string name = null)
        {
            var t = DemoCatalog.Tool[k];
            fl.Cnt[k] = (fl.Cnt.TryGetValue(k, out var c) ? c : 0) + 1;
            var n = new DNode { Id = "n" + (++Nid), No = fl.Seq++, K = k, Name = name ?? $"{t.N} {fl.Cnt[k]}", X = Math.Round(x), Y = Math.Round(y), Roi = DemoCatalog.DefRoi(k) };
            foreach (var ck in DemoCatalog.ChecksOf(k)) n.Checks[ck.Key] = new DCheck { On = ck.On, Min = ck.Min, Max = ck.Max };
            if (DemoCatalog.HasModel(k)) n.Tpl = DemoCatalog.DefRoi("pattern");
            fl.Nodes.Add(n);
            return n;
        }

        public static bool ConnectIn(DFlow fl, DNode a, DNode b)
        {
            if (a == b || fl.Edges.Any(e => e.From == a.Id && e.To == b.Id) || fl.Reaches(b, a)) return false;
            fl.Edges.Add(new DEdge { Id = "e" + (++fl.Eseq), From = a.Id, To = b.Id });
            return true;
        }

        private static readonly JsonSerializerSettings Js = new JsonSerializerSettings { Formatting = Formatting.None, NullValueHandling = NullValueHandling.Ignore };
        public string ToJson() => JsonConvert.SerializeObject(this, Js);
        public static DSolution FromJson(string json) => JsonConvert.DeserializeObject<DSolution>(json, Js);
        public static string FlowJson(DFlow f) => JsonConvert.SerializeObject(f, Js);
        public static DFlow FlowFromJson(string s) => JsonConvert.DeserializeObject<DFlow>(s, Js);
    }

    // ---------------- dữ liệu giả lập ----------------

    /// <summary>Một hình vẽ chồng lên ảnh (tọa độ ảnh). C = ok / ng / info / blue / auto.</summary>
    public sealed class DShape
    {
        public string T, C = "ok", S;
        public List<System.Windows.Point> Pts;
        public double X, Y, R, X1, Y1, X2, Y2, Size;
        public bool Arrow, Both;
        public string Cat => T == "cross" ? "center" : T == "pts" ? "pts" : T == "text" ? "text" : "shape";
    }

    /// <summary>Một dòng kết quả: nhãn, giá trị, trạng thái (null = không kiểm tra), khóa kiểm tra, giá trị số.</summary>
    public sealed class DRow
    {
        public DRow(string label, string value, bool? ok = null, string key = null, double num = 0) { Label = label; Value = value; Ok = ok; Key = key; Num = num; }
        public string Label, Value, Key;
        public bool? Ok;
        public double Num;
    }

    public sealed class DResult
    {
        public bool Ok = true;
        public List<DRow> Rows = new List<DRow>();
        public List<DShape> Ov = new List<DShape>();
        public string Data;
        public double Ms;
    }

    public sealed class DHist
    {
        public int No;
        public string Time, Flow;
        public DFramePose Pose;
        /// <summary>Ảnh thật của lần chạy (null: ảnh giả lập dựng lại từ Pose).</summary>
        [JsonIgnore] public System.Windows.Media.Imaging.BitmapSource Img;
        public bool Ok;
        public double Ms;
        public Dictionary<string, (bool Ok, List<DRow> Rows, List<DShape> Ov)> Res = new Dictionary<string, (bool, List<DRow>, List<DShape>)>();
    }
}
