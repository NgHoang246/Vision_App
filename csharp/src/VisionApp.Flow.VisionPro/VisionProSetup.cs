using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.CalibFix;
using Cognex.VisionPro.Caliper;
using Cognex.VisionPro.ImageFile;
using Cognex.VisionPro.PMAlign;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;

namespace VisionApp.Flow.VisionPro
{
    /// <summary>Đăng ký node VisionPro thật vào registry (thay node giả lập cùng Key).</summary>
    public static class VisionProSetup
    {
        public static VisionProToolStore Register(NodeRegistry registry, string toolFolder)
        {
            var store = new VisionProToolStore(toolFolder) { Registry = registry };
            registry.Register(new VpCameraNode(registry.Get("camera")));
            registry.Register(new VpPatMaxNode(store, registry.Get("patmax")));
            registry.Register(new VpFixtureNode(store, registry.Get("fixture")));
            registry.Register(new VpCaliperNode(store, registry.Get("caliper")));
            registry.Register(new VpBlobNode(store, registry.Get("blob")));
            registry.Register(new VpConvertNode(store, registry.Get("convert")));
            registry.Register(new VpFilterNode(store, registry.Get("filter")));
            registry.Register(new VpFindLineNode(store, registry.Get("findline")));
            registry.Register(new VpFindCircleNode(store, registry.Get("findcircle")));
            registry.Register(new VpHistogramNode(store, registry.Get("histogram")));
            registry.Register(new VpIdNode(store, registry.Get("idtool")));
            registry.Register(new VpOcrNode(store, registry.Get("ocr")));
            registry.Register(new VpToolBlockNode(store, registry.Get("toolblock")));
            VisionProTools2.Register(registry, store);
            FrameImaging.ToBitmap = o =>
            {
                var img = (o as FrameInput)?.Image ?? o;
                if (img is Bitmap own) return (Bitmap)own.Clone();
                return (img as ICogImage)?.ToBitmap();
            };
            FrameImaging.LoadFile = FolderFrameSource.LoadFile;
            FrameImaging.ToGray8 = o => ((o as FrameInput)?.Image ?? o) is CogImage8Grey g ? Tuple.Create(g.Width, g.Height, Px.Read(g)) : null;
            return store;
        }
    }

    /// <summary>
    /// Giữ một instance tool VisionPro cho mỗi node (pattern đã train, ROI, tham số nâng cao).
    /// Lưu bằng CogSerializer: {folder}\{camera}_{nodeId}.vpp, cạnh file flow JSON.
    /// </summary>
    public sealed class VisionProToolStore
    {
        private readonly Dictionary<string, object> _tools = new Dictionary<string, object>();

        public VisionProToolStore(string folder)
        {
            Folder = folder;
            Directory.CreateDirectory(folder);
        }

        public string Folder { get; }

        /// <summary>
        /// Khóa tool: đường dẫn trong thư mục tool của đúng bản flow (bản nháp / vN) nếu có; flow cũ / tạm: "&lt;camera&gt;_&lt;node&gt;" trong thư mục chung.
        /// </summary>
        private static string KeyOf(FlowDocument d, FlowNode n) =>
            string.IsNullOrEmpty(d.ToolDir) ? $"{d.CameraId}_{n.Id}" : Path.Combine(d.ToolDir, n.Id);
        private string PathOf(string key) => Path.IsPathRooted(key) ? key + ".vpp" : Path.Combine(Folder, key + ".vpp");
        /// <summary>File .vpp dùng chung kiểu cũ (trước khi tách theo phiên bản): đọc tạm khi bản chưa có tool riêng.</summary>
        private string LegacyPath(FlowDocument d, FlowNode n) => Path.Combine(Folder, $"{d.CameraId}_{n.Id}.vpp");

        private object LoadFile(FlowDocument d, FlowNode n, string path)
        {
            if (File.Exists(path)) return CogSerializer.LoadObjectFromFile(path);
            var legacy = LegacyPath(d, n);
            return !string.Equals(legacy, path, StringComparison.OrdinalIgnoreCase) && File.Exists(legacy) ? CogSerializer.LoadObjectFromFile(legacy) : null;
        }

        public T Get<T>(FlowDocument d, FlowNode n) where T : class, new()
        {
            var key = KeyOf(d, n);
            if (_tools.TryGetValue(key, out var o) && o is T t) return t;
            t = LoadFile(d, n, PathOf(key)) as T;
            t = t ?? new T();
            _tools[key] = t;
            return t;
        }

        /// <summary>Lấy tool đã có (bộ nhớ / .vpp đã lưu của node); nếu chưa có thì nạp bằng <paramref name="loader"/> (vd file .vpp người dùng chọn).</summary>
        public T GetOrLoad<T>(FlowDocument d, FlowNode n, Func<T> loader) where T : class
        {
            var key = KeyOf(d, n);
            if (_tools.TryGetValue(key, out var o) && o is T t) return t;
            t = LoadFile(d, n, PathOf(key)) as T;
            t = t ?? loader();
            _tools[key] = t;
            return t;
        }

        public object Find(FlowDocument d, FlowNode n) => _tools.TryGetValue(KeyOf(d, n), out var o) ? o : null;

        public void Save(FlowDocument d, FlowNode n)
        {
            var key = KeyOf(d, n);
            if (!_tools.TryGetValue(key, out var o)) return;
            var path = PathOf(key);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            SaveTool(o, path);
        }

        /// <summary>
        /// Lưu tool không kèm ảnh vào / kết quả (file nhỏ, không mang ảnh sản xuất theo). PatMax giữ ảnh train;
        /// ToolBlock lưu đầy đủ vì có thể chứa tool con cần ảnh. Ghi ra file tạm rồi thay, tránh hỏng file khi lỗi giữa chừng.
        /// </summary>
        internal static void SaveTool(object tool, string path)
        {
            var tmp = path + ".tmp";
            switch (tool)
            {
                case CogPMAlignTool pm:
                    var keep = pm.InputImage;
                    pm.InputImage = null;
                    try { CogSerializer.SaveObjectToFile(pm, tmp, typeof(System.Runtime.Serialization.Formatters.Binary.BinaryFormatter), CogSerializationOptionsConstants.InputImages); }
                    finally { pm.InputImage = keep; }
                    break;
                case Cognex.VisionPro.ToolBlock.CogToolBlock _:
                    CogSerializer.SaveObjectToFile(tool, tmp);
                    break;
                default:
                    CogSerializer.SaveObjectToFile(tool, tmp, typeof(System.Runtime.Serialization.Formatters.Binary.BinaryFormatter), CogSerializationOptionsConstants.Minimum);
                    break;
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>Panel cài đặt của node (null nếu node không có tool cấu hình được trong app).</summary>
        public Settings.ToolSettings Settings(FlowDocument d, FlowNode n, IDictionary<string, object> inputs) =>
            VisionProSettings.Build(this, Registry ?? NodeRegistry.CreateSimulated(), d, n, inputs);

        internal NodeRegistry Registry { get; set; }

        private readonly Dictionary<string, bool> _migrated = new Dictionary<string, bool>();
        private string MarkerOf(string key) => (Path.IsPathRooted(key) ? key : Path.Combine(Folder, key)) + ".params-migrated";

        /// <summary>
        /// Tham số cũ trong flow JSON đã được chuyển vào tool này (đánh dấu bằng file cạnh .vpp). Sau đó các khóa cũ còn sót
        /// trong JSON (flow chưa lưu lại) không được ghi đè lên giá trị chỉnh trong panel nữa.
        /// </summary>
        public bool IsMigrated(FlowDocument d, FlowNode n)
        {
            var key = KeyOf(d, n);
            if (!_migrated.TryGetValue(key, out var m))
                _migrated[key] = m = File.Exists(MarkerOf(key)) || File.Exists(Path.Combine(Folder, $"{d.CameraId}_{n.Id}.params-migrated"));
            return m;
        }

        public void MarkMigrated(FlowDocument d, FlowNode n)
        {
            var key = KeyOf(d, n);
            Directory.CreateDirectory(Path.GetDirectoryName(MarkerOf(key)));
            File.WriteAllText(MarkerOf(key), DateTime.Now.ToString("o"));
            _migrated[key] = true;
        }

        /// <summary>
        /// Mở editor VisionPro gốc của tool trong cửa sổ WinForms riêng (không có lỗi airspace).
        /// Trả về false nếu node không có editor. Đóng cửa sổ thì tool được lưu ra file .vpp.
        /// </summary>
        /// <param name="inputs">
        /// Giá trị cổng vào của node từ lần chạy các node phía trước (ảnh đã qua Fixture / Màu → xám, ROI, Pose…).
        /// Editor nhận đúng ảnh mà node sẽ xử lý, nên ROI vẽ trong editor nằm đúng hệ tọa độ lúc chạy.
        /// Không có (chưa chạy) thì dùng ảnh thử <paramref name="frame"/>.
        /// </param>
        public bool OpenEditor(FlowDocument d, FlowNode n, FrameInput frame, IDictionary<string, object> inputs = null)
        {
            object v = null, roiIn = null, poseIn = null;
            inputs?.TryGetValue("img", out v);
            inputs?.TryGetValue("roi", out roiIn);
            inputs?.TryGetValue("pose", out poseIn);
            var img = v as ICogImage ?? (v as FrameInput)?.Image as ICogImage ?? (v == null ? frame?.Image as ICogImage : null);
            var roi = roiIn as ICogRegion;
            var notes = new List<string>();
            if (img == null) notes.Add("chưa có ảnh vào (chạy flow F5 hoặc chọn ảnh thử trước)");

            // Công cụ cần ảnh xám 8-bit: ảnh màu thì báo thay vì gán sai kiểu
            CogImage8Grey Grey()
            {
                if (img == null || img is CogImage8Grey) return img as CogImage8Grey;
                notes.Add("ảnh vào là ảnh màu — thêm node Màu → xám phía trước");
                return null;
            }

            Control editor;
            switch (n.Type)
            {
                case "patmax":
                    var pm = Get<CogPMAlignTool>(d, n);
                    if (img != null)
                    {
                        pm.InputImage = img;
                        if (pm.Pattern.TrainImage == null || !pm.Pattern.Trained) pm.Pattern.TrainImage = img;
                    }
                    if (roi != null) pm.SearchRegion = roi;
                    editor = new CogPMAlignEditV2 { Subject = pm };
                    break;
                case "blob":
                    var bl = Get<CogBlobTool>(d, n);
                    if (img != null) bl.InputImage = img;
                    if (roi != null) bl.Region = roi;
                    editor = new CogBlobEditV2 { Subject = bl };
                    break;
                case "caliper":
                    var ca = Get<CogCaliperTool>(d, n);
                    var gc = Grey(); if (gc != null) ca.InputImage = gc;
                    if (roiIn is CogRectangleAffine ra) ca.Region = ra;
                    editor = new CogCaliperEditV2 { Subject = ca };
                    break;
                case "fixture":
                    var fx = Get<CogFixtureTool>(d, n);
                    if (img != null) fx.InputImage = img;
                    if (poseIn is ICogTransform2D pose) fx.RunParams.UnfixturedFromFixturedTransform = pose;
                    else notes.Add("Pose chưa nối — Fixture dùng Translation / Rotation đặt ở đây");
                    if (n.Params.TryGetValue("space", out var space) && !string.IsNullOrWhiteSpace(space)) fx.RunParams.FixturedSpaceName = space;
                    editor = new CogFixtureEditV2 { Subject = fx };
                    break;
                case "convert":
                    var cv = Get<Cognex.VisionPro.ImageProcessing.CogImageConvertTool>(d, n);
                    if (img != null) cv.InputImage = img;
                    editor = new Cognex.VisionPro.ImageProcessing.CogImageConvertEditV2 { Subject = cv };
                    break;
                case "filter":
                    var ip = Get<Cognex.VisionPro.ImageProcessing.CogIPOneImageTool>(d, n);
                    if (img != null) ip.InputImage = img;
                    if (roi != null) ip.Region = roi;
                    editor = new Cognex.VisionPro.ImageProcessing.CogIPOneImageEditV2 { Subject = ip };
                    break;
                case "findline":
                    var fl = Get<Cognex.VisionPro.Caliper.CogFindLineTool>(d, n);
                    var gl = Grey(); if (gl != null) fl.InputImage = gl;
                    editor = new Cognex.VisionPro.Caliper.CogFindLineEditV2 { Subject = fl };
                    break;
                case "findcircle":
                    var fc = Get<Cognex.VisionPro.Caliper.CogFindCircleTool>(d, n);
                    var gr = Grey(); if (gr != null) fc.InputImage = gr;
                    editor = new Cognex.VisionPro.Caliper.CogFindCircleEditV2 { Subject = fc };
                    break;
                case "histogram":
                    var hi = Get<Cognex.VisionPro.ImageProcessing.CogHistogramTool>(d, n);
                    if (img != null) hi.InputImage = img;
                    if (roi != null) hi.Region = roi;
                    editor = new Cognex.VisionPro.ImageProcessing.CogHistogramEditV2 { Subject = hi };
                    break;
                case "idtool":
                    var id = Get<Cognex.VisionPro.ID.CogIDTool>(d, n);
                    if (img != null) id.InputImage = img;
                    if (roi != null) id.Region = roi;
                    editor = new Cognex.VisionPro.ID.CogIDEditV2 { Subject = id };
                    break;
                case "ocr":
                    var oc = Get<Cognex.VisionPro.OCRMax.CogOCRMaxTool>(d, n);
                    if (img != null) oc.InputImage = img;
                    if (roiIn is CogRectangleAffine ro) oc.Region = ro;
                    editor = new Cognex.VisionPro.OCRMax.CogOCRMaxEditV2 { Subject = oc };
                    break;
                case "toolblock":
                    var file = n.Params.TryGetValue("file", out var f) ? f : null;
                    var tb = GetOrLoad(d, n, () => !string.IsNullOrWhiteSpace(file) && File.Exists(file)
                        ? (Cognex.VisionPro.ToolBlock.CogToolBlock)CogSerializer.LoadObjectFromFile(file)
                        : new Cognex.VisionPro.ToolBlock.CogToolBlock());
                    var inName = n.Params.TryGetValue("inName", out var nm) && !string.IsNullOrWhiteSpace(nm) ? nm : "InputImage";
                    if (img != null && tb.Inputs.Contains(inName)) tb.Inputs[inName].Value = img;
                    editor = new Cognex.VisionPro.ToolBlock.CogToolBlockEditV2 { Subject = tb };
                    break;
                case "rect": case "quad": case "peak":
                    var bb = Get<CogBlobTool>(d, n);
                    if (img != null) bb.InputImage = img;
                    if (roi != null) bb.Region = roi;
                    editor = new CogBlobEditV2 { Subject = bb };
                    break;
                case "arcdef":
                    var ac = Get<CogFindCircleTool>(d, n);
                    var ga = Grey(); if (ga != null) ac.InputImage = ga;
                    editor = new CogFindCircleEditV2 { Subject = ac };
                    break;
                case "linedef":
                    var ld = Get<CogFindLineTool>(d, n);
                    var gd = Grey(); if (gd != null) ld.InputImage = gd;
                    editor = new CogFindLineEditV2 { Subject = ld };
                    break;
                case "multiline":
                    var ml = Get<Cognex.VisionPro.MultiLineFinder.CogMultiLineFinderTool>(d, n);
                    var gm = Grey(); if (gm != null) ml.InputImage = gm;
                    if (roi != null) ml.Region = roi;
                    editor = new Cognex.VisionPro.MultiLineFinder.CogMultiLineFinderEditV2 { Subject = ml };
                    break;
                case "calboard": case "distort":
                    var cb = Get<CogCalibCheckerboardTool>(d, n);
                    if (img != null) { cb.InputImage = img; if (!cb.Calibration.Calibrated && img is CogImage8Grey cg) cb.Calibration.CalibrationImage = cg; }
                    editor = new CogCalibCheckerboardEditV2 { Subject = cb };
                    break;
                case "clarity":
                    var sh = Get<Cognex.VisionPro.ImageProcessing.CogImageSharpnessTool>(d, n);
                    var gs = Grey(); if (gs != null) sh.InputImage = gs;
                    if (roi != null) sh.Region = roi;
                    editor = new Cognex.VisionPro.ImageProcessing.CogImageSharpnessEditV2 { Subject = sh };
                    break;
                case "colorext":
                    var ce = Get<Cognex.VisionPro.ColorExtractor.CogColorExtractorTool>(d, n);
                    if (img is CogImage24PlanarColor ic) ce.InputImage = ic; else if (img != null) notes.Add("cần ảnh màu");
                    if (roi != null) ce.Region = roi;
                    editor = new Cognex.VisionPro.ColorExtractor.CogColorExtractorEditV2 { Subject = ce };
                    break;
                case "color":
                    var cm = Get<Cognex.VisionPro.ColorMatch.CogColorMatchTool>(d, n);
                    if (img is CogImage24PlanarColor im) cm.InputImage = im; else if (img != null) notes.Add("cần ảnh màu");
                    if (roi != null) cm.Region = roi;
                    editor = new Cognex.VisionPro.ColorMatch.CogColorMatchEditV2 { Subject = cm };
                    break;
                case "ocv":
                    var ov = Get<Cognex.VisionPro.OCVMax.CogOCVMaxTool>(d, n);
                    var go = Grey(); if (go != null) ov.InputImage = go;
                    if (roi != null) ov.Region = roi;
                    editor = new Cognex.VisionPro.OCVMax.CogOCVMaxEdit { Subject = ov };
                    break;
                case "defcontrast":
                    var pi = Get<Cognex.VisionPro.PatInspect.CogPatInspectTool>(d, n);
                    var gp = Grey(); if (gp != null) { pi.InputImage = gp; if (!pi.Pattern.Trained) pi.Pattern.TrainImage = gp; }
                    editor = new Cognex.VisionPro.PatInspect.CogPatInspectEditV2 { Subject = pi };
                    break;
                default: return false;
            }
            using (var form = new Form
            {
                Text = $"{n.Name} · editor VisionPro" + (notes.Count > 0 ? " — Lưu ý: " + string.Join("; ", notes) : ""),
                Width = 1200, Height = 820, StartPosition = FormStartPosition.CenterScreen,
            })
            {
                editor.Dock = DockStyle.Fill;
                form.Controls.Add(editor);
                form.ShowDialog();
            }
            Save(d, n);
            editor.Dispose();
            return true;
        }
    }

    /// <summary>
    /// Thư mục ảnh thật: .bmp/.tif/.idb/.cdb đọc bằng CogImageFile; .png/.jpg đọc qua System.Drawing.
    /// Nhãn golden set (tùy chọn): file labels.csv trong thư mục, mỗi dòng "tên_file,OK|NG".
    /// </summary>
    public sealed class FolderFrameSource : Versioning.ILabeledFrameSource
    {
        private Dictionary<string, string> _labels;

        public string Label(int index)
        {
            if (_labels == null)
            {
                _labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var csv = Path.Combine(Folder, "labels.csv");
                if (File.Exists(csv))
                    foreach (var line in File.ReadAllLines(csv))
                    {
                        var p = line.Split(',');
                        if (p.Length >= 2 && (p[1].Trim().ToUpperInvariant() == "OK" || p[1].Trim().ToUpperInvariant() == "NG"))
                            _labels[p[0].Trim()] = p[1].Trim().ToUpperInvariant();
                    }
            }
            if (index < 1 || index > _items.Count) return null;
            return _labels.TryGetValue(Path.GetFileName(_items[index - 1].File), out var l) ? l : null;
        }

        private static readonly string[] CogExt = { ".bmp", ".tif", ".tiff", ".idb", ".cdb" };
        private static readonly string[] BmpExt = { ".png", ".jpg", ".jpeg" };
        private readonly List<(string File, int Index)> _items = new List<(string, int)>();

        public FolderFrameSource(string folder)
        {
            Folder = folder;
            foreach (var f in Directory.EnumerateFiles(folder).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext == ".idb" || ext == ".cdb")
                {
                    var file = new CogImageFile();
                    try { file.Open(f, CogImageFileModeConstants.Read); for (var i = 0; i < file.Count; i++) _items.Add((f, i)); }
                    finally { file.Close(); }
                }
                else if (CogExt.Contains(ext) || BmpExt.Contains(ext)) _items.Add((f, 0));
            }
        }

        public string Folder { get; }
        public string Name => Path.GetFileName(Folder);

        /// <summary>Đọc 1 file ảnh (ảnh đầu tiên nếu là .idb/.cdb) — dùng cho "Kiểm tra bằng ảnh từ file".</summary>
        public static FrameInput LoadFile(string path)
        {
            ICogImage img;
            if (BmpExt.Contains(Path.GetExtension(path).ToLowerInvariant()))
            {
                using (var bmp = new Bitmap(path)) img = new CogImage8Grey(bmp);
            }
            else
            {
                var file = new CogImageFile();
                try { file.Open(path, CogImageFileModeConstants.Read); img = file[0]; }
                finally { file.Close(); }
            }
            return new FrameInput(0, img, img.Width, img.Height);
        }
        public int Count => Math.Max(1, _items.Count);

        public FrameInput Get(int index)
        {
            if (_items.Count == 0) return new FrameInput(index, null);
            var (path, i) = _items[Math.Max(0, Math.Min(_items.Count - 1, index - 1))];
            ICogImage img;
            if (BmpExt.Contains(Path.GetExtension(path).ToLowerInvariant()))
            {
                using (var bmp = new Bitmap(path)) img = new CogImage8Grey(bmp);
            }
            else
            {
                var file = new CogImageFile();
                try { file.Open(path, CogImageFileModeConstants.Read); img = file[i]; }
                finally { file.Close(); }
            }
            return new FrameInput(index, img, img.Width, img.Height);
        }
    }
}
