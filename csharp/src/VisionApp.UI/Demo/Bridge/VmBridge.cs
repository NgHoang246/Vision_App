using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Serialization;
using VisionApp.Flow.Versioning;
using VisionApp.Flow.Vm;

namespace VisionApp.UI.Demo.Bridge
{
    /// <summary>
    /// Nối giao diện kiểu VisionMaster với engine: luồng trên màn (DFlow) ↔ FlowDocument lưu theo recipe (bản nháp / phiên bản).
    /// FlowDocument là nơi lưu; DFlow chỉ là bản hiển thị. Thông tin riêng của giao diện (ROI giả lập, hiển thị, gán biến…)
    /// lưu kèm trong tham số "vm" của node nên mở lại không mất.
    /// </summary>
    public sealed class VmBridge
    {
        public const string MetaKey = "vm";
        private static readonly JsonSerializerSettings Js = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore, Culture = CultureInfo.InvariantCulture };

        public VmBridge(NodeRegistry registry, FlowVersionStore store)
        {
            Registry = registry; Store = store;
            ToolMap.RegisterPlaceholders(registry);
        }

        public NodeRegistry Registry { get; }
        public FlowVersionStore Store { get; }
        /// <summary>Bản lưu gần nhất của từng luồng (giữ tham số engine / ToolSettings không hiện trên màn).</summary>
        public Dictionary<string, FlowDocument> Docs { get; } = new Dictionary<string, FlowDocument>();
        /// <summary>Recipe đang mở (để luồng mới biết thư mục tool của bản nháp).</summary>
        public string Recipe { get; set; }

        // ---------------- trạng thái lưu / phiên bản ----------------

        // Nội dung (JSON FlowDocument) lúc mở / lưu nháp / kích hoạt gần nhất của từng luồng: khác nội dung hiện tại = chưa lưu
        private readonly Dictionary<string, string> _saved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // So sánh gần nhất của từng luồng, kèm nội dung lúc so sánh (sửa luồng sau đó thì kết quả hết hiệu lực)
        private readonly Dictionary<string, (string Json, CompareResult Result)> _compare = new Dictionary<string, (string, CompareResult)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Giải pháp mẫu chưa lưu: bỏ mọi thông tin của recipe đang mở.</summary>
        public void Reset() { Docs.Clear(); _saved.Clear(); _compare.Clear(); Recipe = null; }

        private string Json(DFlow fl) => FlowSerializer.ToJson(ToDocument(fl));

        public void MarkSaved(DFlow fl) => _saved[fl.Id] = Json(fl);

        /// <summary>Luồng có thay đổi chưa lưu nháp (luồng mới chưa lưu lần nào cũng tính là chưa lưu).</summary>
        public bool IsDirty(DFlow fl) => !_saved.TryGetValue(fl.Id, out var s) || s != Json(fl);

        public void SetCompare(DFlow fl, CompareResult r) => _compare[fl.Id] = (Json(fl), r);

        public CompareResult LastCompare(DFlow fl) =>
            _compare.TryGetValue(fl.Id, out var c) && c.Json == Json(fl) ? c.Result : null;

        /// <summary>Bản đang chạy của luồng (null: chưa kích hoạt / giải pháp chưa lưu).</summary>
        public FlowVersionInfo Active(DFlow fl) => Recipe == null ? null : Store.Active(Recipe, fl.Id);

        /// <summary>Chữ phiên bản trên tab luồng: "v3", "v3 → nháp*", "nháp*" (* = chưa lưu) và giải thích đầy đủ.</summary>
        public (string Short, string Long, bool Running) VersionLabel(DFlow fl)
        {
            if (Recipe == null) return ("chưa lưu", "Giải pháp chưa lưu – bấm Lưu để đặt tên recipe", false);
            var a = Active(fl);
            var dirty = IsDirty(fl);
            var star = dirty ? "*" : "";
            if (a == null)
                return ("nháp" + star, $"Chưa kích hoạt lần nào · bản nháp v{Store.NextVersion(Recipe, fl.Id)}" + (dirty ? " (có thay đổi chưa lưu)" : ""), false);
            var draft = dirty || Store.HasDraft(Recipe, fl.Id);
            var run = $"v{a.Version} đang chạy · kích hoạt {a.ActivatedAt:dd/MM HH:mm} bởi {a.ActivatedBy}" + (string.IsNullOrWhiteSpace(a.Note) ? "" : $" · \"{a.Note}\"");
            if (!draft) return ($"v{a.Version}", run, true);
            return ($"v{a.Version} → nháp{star}", run + $"\nĐang sửa bản nháp v{Store.NextVersion(Recipe, fl.Id)}" + (dirty ? " (có thay đổi chưa lưu)" : " (đã lưu nháp, chưa kích hoạt)"), true);
        }

        // ---------------- DFlow → FlowDocument ----------------

        /// <summary>
        /// Đồng bộ luồng trên màn vào FlowDocument của luồng — cập nhật tại chỗ (giữ nguyên đối tượng FlowNode khi loại không đổi),
        /// để hộp tham số / ToolSettings đang mở luôn ghi vào đúng node. Tham số engine, lựa chọn đầu vào, kiểm tra kết quả giữ nguyên.
        /// </summary>
        public FlowDocument ToDocument(DFlow fl)
        {
            if (!Docs.TryGetValue(fl.Id, out var doc))
            {
                doc = new FlowDocument { CameraId = fl.Id, ToolDir = Recipe != null ? Store.ToolDir(Recipe, fl.Id, null) : null };
                Docs[fl.Id] = doc;
            }
            doc.Name = fl.Name;
            doc.Ui["enabled"] = fl.Enabled ? "1" : "0";
            doc.Ui["stopOnNg"] = fl.StopOnNG ? "1" : "0";
            doc.Ui["interval"] = fl.Interval.ToString(CultureInfo.InvariantCulture);
            var nodes = new List<FlowNode>();
            foreach (var n in fl.Nodes)
            {
                var type = ToolMap.EngineType(n);
                var fn = doc.Find(n.Id);
                if (fn == null || fn.Type != type)
                    fn = Registry.TryGet(type, out _) ? SampleFlows.NewNode(Registry, type, n.Id, 0, 0) : new FlowNode { Id = n.Id, Type = type };
                fn.Name = n.Name; fn.X = n.X; fn.Y = n.Y; fn.Disabled = !n.Enabled;
                ApplySource(n, fn);
                fn.Params[MetaKey] = JsonConvert.SerializeObject(n, Js);
                nodes.Add(fn);
            }
            doc.Nodes.Clear(); doc.Nodes.AddRange(nodes);
            doc.Sequence.Clear();
            foreach (var e in fl.Edges) doc.Sequence.Add(new FlowEdge { From = e.From, To = e.To });
            // Dây dữ liệu: giữ lựa chọn còn hợp lệ, còn lại tự nối từ module phía trên
            VmFlow.AutoLinkAll(doc, Registry);
            return doc;
        }

        /// <summary>
        /// Module "Nguồn ảnh": chọn camera → tham số cam của node camera (chưa chọn: camera hiện trong ô, mặc định Cam1 — chạy đúng
        /// như thấy); ảnh cục bộ → node "Ảnh từ file" (đường dẫn sửa ở hộp tham số).
        /// </summary>
        private static void ApplySource(DNode n, FlowNode fn)
        {
            if (fn.Type != "camera") return;
            var disp = n.Params.TryGetValue(ToolMap.CamParam, out var c) ? c : DemoCatalog.Cams[0];
            fn.Params["cam"] = ToolMap.CamCode(disp) ?? "CAM1";
        }

        // ---------------- FlowDocument → DFlow ----------------

        public DFlow ToDemo(string flowId, FlowDocument doc)
        {
            VmFlow.DeriveSequence(doc);
            Docs[flowId] = doc;
            var fl = new DFlow { Id = flowId, Name = string.IsNullOrWhiteSpace(doc.Name) ? flowId : doc.Name };
            if (doc.Ui.TryGetValue("enabled", out var en)) fl.Enabled = en != "0";
            if (doc.Ui.TryGetValue("stopOnNg", out var sn)) fl.StopOnNG = sn == "1";
            if (doc.Ui.TryGetValue("interval", out var iv) && int.TryParse(iv, out var ms)) fl.Interval = ms;
            var order = FlowGraph.Order(doc);
            foreach (var fn in order.Select(doc.Find).Concat(doc.Nodes.Where(x => !order.Contains(x.Id))).Where(x => x != null))
            {
                DNode n = null;
                if (fn.Params.TryGetValue(MetaKey, out var meta))
                    try { n = JsonConvert.DeserializeObject<DNode>(meta, Js); } catch { n = null; }
                if (n == null || n.K == null || !DemoCatalog.Tool.ContainsKey(n.K)) n = Fresh(fn);
                n.Id = fn.Id; n.Name = fn.Name ?? n.Name; n.X = fn.X; n.Y = fn.Y; n.No = fl.Nodes.Count;
                if (fn.Disabled) n.Params["Bật module"] = "False"; else n.Params.Remove("Bật module");
                FromSource(fn, n, flowId);
                fl.Nodes.Add(n);
                fl.Cnt[n.K] = (fl.Cnt.TryGetValue(n.K, out var c) ? c : 0) + 1;
            }
            fl.Seq = fl.Nodes.Count;
            foreach (var e in doc.Sequence) fl.Edges.Add(new DEdge { Id = "e" + (++fl.Eseq), From = e.From, To = e.To });
            return fl;
        }

        /// <summary>Node của flow cũ (dựng bằng flow editor trước): tạo module tương ứng, ROI mặc định.</summary>
        private static DNode Fresh(FlowNode fn)
        {
            var k = ToolMap.DemoKey(fn);
            var n = new DNode { Id = fn.Id, K = k, Name = fn.Name, Roi = DemoCatalog.DefRoi(k) };
            foreach (var ck in DemoCatalog.ChecksOf(k)) n.Checks[ck.Key] = new DCheck { On = ck.On, Min = ck.Min, Max = ck.Max };
            if (DemoCatalog.HasModel(k)) n.Tpl = DemoCatalog.DefRoi("pattern");
            return n;
        }

        private static void FromSource(FlowNode fn, DNode n, string flowId)
        {
            if (fn.Type == "imagefile") { n.Params[ToolMap.SrcParam] = ToolMap.SrcLocal; return; }
            if (fn.Type != "camera") return;
            n.Params[ToolMap.SrcParam] = ToolMap.SrcCamera;
            // Flow CAM1…4 cũ (node camera chưa chọn camera): Nguồn ảnh = camera cùng tên luồng
            var disp = ToolMap.CamDisplay(fn.Params.TryGetValue("cam", out var cam) ? cam : null) ?? ToolMap.CamDisplay(ProductionPlan.LegacyCamera(flowId));
            if (disp != null) n.Params[ToolMap.CamParam] = disp;
        }

        // ---------------- recipe ----------------

        /// <summary>Mở mọi luồng của recipe: bản nháp, không có thì bản sao của bản đang chạy.</summary>
        public List<DFlow> LoadRecipe(string recipe)
        {
            Docs.Clear(); _saved.Clear(); _compare.Clear();
            Recipe = recipe;
            var list = new List<DFlow>();
            foreach (var id in RecipeStore.Flows(Store.Root, recipe))
            {
                var doc = Store.LoadDraft(recipe, id);
                if (doc == null)
                {
                    var active = Store.Active(recipe, id);
                    if (active == null) continue;
                    doc = Store.DraftFrom(recipe, id, Store.LoadVersion(recipe, id, active.Version));
                }
                if (string.IsNullOrEmpty(doc.CameraId)) doc.CameraId = id;
                if (doc.ToolDir == null) doc.ToolDir = Store.ToolDir(recipe, id, null);
                var fl = ToDemo(id, doc);
                MarkSaved(fl);
                list.Add(fl);
            }
            return list;
        }

        /// <summary>
        /// Lưu bản nháp mọi luồng. Luồng đã bị xóa khỏi màn: chưa từng kích hoạt thì xóa hẳn; đã kích hoạt thì chỉ bỏ bản nháp
        /// (bản đang chạy giữ nguyên, sẽ hiện lại khi mở). Trả về tên các luồng đã kích hoạt không xóa được.
        /// </summary>
        public List<string> SaveRecipe(string recipe, IEnumerable<DFlow> flows)
        {
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.Equals(Recipe, recipe, StringComparison.OrdinalIgnoreCase))
            {
                // Lưu sang recipe khác: chép cấu hình tool của từng luồng sang thư mục bản nháp của recipe mới
                foreach (var kv in Docs)
                {
                    var to = Store.ToolDir(recipe, kv.Key, null);
                    var from = kv.Value.ToolDir;
                    if (!string.IsNullOrEmpty(from) && System.IO.Directory.Exists(from))
                    {
                        System.IO.Directory.CreateDirectory(to);
                        foreach (var f in System.IO.Directory.EnumerateFiles(from)) System.IO.File.Copy(f, System.IO.Path.Combine(to, System.IO.Path.GetFileName(f)), true);
                    }
                    kv.Value.ToolDir = to;
                }
                Recipe = recipe;
            }
            foreach (var fl in flows)
            {
                var doc = ToDocument(fl);
                if (doc.ToolDir == null) doc.ToolDir = Store.ToolDir(recipe, fl.Id, null);
                Store.SaveDraft(recipe, fl.Id, doc);
                Store.PruneDraftTools(recipe, fl.Id, doc.Nodes.Select(n => n.Id)); // xóa node → xóa .vpp của node đó
                Docs[fl.Id] = doc;
                MarkSaved(fl);
                keep.Add(fl.Id);
            }
            var stuck = new List<string>();
            foreach (var id in RecipeStore.Flows(Store.Root, recipe).Where(id => !keep.Contains(id)))
            {
                if (Store.Active(recipe, id) == null)
                {
                    try { System.IO.Directory.Delete(System.IO.Path.Combine(Store.Root, recipe, id), true); } catch { /* đang mở bởi chương trình khác */ }
                }
                else { Store.DiscardDraft(recipe, id); stuck.Add(id); }
                Docs.Remove(id);
            }
            return stuck;
        }

        // ---------------- biến toàn cục (theo recipe) ----------------

        public string GlobalsPath(string recipe) => System.IO.Path.Combine(Store.Root, recipe, "globals.json");

        /// <summary>Biến toàn cục đã lưu của recipe (null: chưa lưu lần nào → dùng bộ mặc định).</summary>
        public List<DGvar> LoadGlobals(string recipe)
        {
            var p = GlobalsPath(recipe);
            if (!System.IO.File.Exists(p)) return null;
            try { return JsonConvert.DeserializeObject<List<DGvar>>(System.IO.File.ReadAllText(p), Js); }
            catch { return null; }
        }

        public void SaveGlobals(string recipe, List<DGvar> vars)
        {
            var p = GlobalsPath(recipe);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
            Flow.Serialization.AtomicFile.WriteAllText(p, JsonConvert.SerializeObject(vars, Formatting.Indented, Js));
        }

        // ---------------- hàng đợi dữ liệu (theo recipe) ----------------

        public string QueuesPath(string recipe) => System.IO.Path.Combine(Store.Root, recipe, "data_queues.json");

        public List<Flow.Vm.DataQueueDef> LoadQueues(string recipe)
        {
            var p = QueuesPath(recipe);
            if (!System.IO.File.Exists(p)) return new List<Flow.Vm.DataQueueDef>();
            try { return JsonConvert.DeserializeObject<List<Flow.Vm.DataQueueDef>>(System.IO.File.ReadAllText(p)) ?? new List<Flow.Vm.DataQueueDef>(); }
            catch { return new List<Flow.Vm.DataQueueDef>(); }
        }

        public void SaveQueues(string recipe, IEnumerable<Flow.Vm.DataQueueDef> defs)
        {
            var p = QueuesPath(recipe);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
            Flow.Serialization.AtomicFile.WriteAllText(p, JsonConvert.SerializeObject(defs, Formatting.Indented));
        }

        // ---------------- script toàn cục (theo recipe) ----------------

        public string ScriptPath(string recipe) => System.IO.Path.Combine(Store.Root, recipe, "global_script.cs");

        /// <summary>Script toàn cục đã lưu của recipe (null: chưa có).</summary>
        public string LoadScript(string recipe)
        {
            var p = ScriptPath(recipe);
            return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null;
        }

        /// <summary>Lưu script; null / trống thì xóa tệp (giải pháp không dùng script).</summary>
        public void SaveScript(string recipe, string source)
        {
            var p = ScriptPath(recipe);
            if (string.IsNullOrWhiteSpace(source)) { if (System.IO.File.Exists(p)) System.IO.File.Delete(p); return; }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
            Flow.Serialization.AtomicFile.WriteAllText(p, source);
        }

        /// <summary>Đưa biến toàn cục của giải pháp vào engine (node Đọc biến, liên kết 🔗, biểu thức dùng "Var.Ten").</summary>
        public static void SyncEngine(IEnumerable<DGvar> vars, IList<GlobalVariable> engine)
        {
            engine.Clear();
            foreach (var g in vars.Where(g => !string.IsNullOrWhiteSpace(g.Name)))
                engine.Add(new GlobalVariable
                {
                    Name = g.Name.Trim(), Value = g.Val ?? "",
                    Type = g.Type == "string" ? PortType.String : g.Type == "bool" ? PortType.Bool : PortType.Number,
                });
        }

        /// <summary>Mã luồng mới chưa dùng trong recipe và trên màn: L1, L2…</summary>
        public string NewFlowId(string recipe, IEnumerable<DFlow> onScreen)
        {
            var used = new HashSet<string>(RecipeStore.Flows(Store.Root, recipe).Concat(onScreen.Select(f => f.Id)), StringComparer.OrdinalIgnoreCase);
            for (var i = 1; ; i++) if (!used.Contains("L" + i)) return "L" + i;
        }
    }
}
