using Cognex.VisionPro;
using Cognex.VisionPro.ToolBlock;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace SmartInspection
{
    public class ValueItem
    {
        public string Name;
        public object Raw;
        public double? Number;
        public string Text;
        public bool? InLimit;   // null = không kiểm tra giới hạn
        public bool Show;
    }

    public class PointResult
    {
        public int Index;
        public string PointName;
        public bool Ok;
        public string Message = "";
        public List<ValueItem> Values = new List<ValueItem>();
        public double TimeMs;
        public DateTime Time;
        public ICogImage Image;
        public ICogRecord Record;
        public ICogRecord RootRecord;   // LastRunRecord đầy đủ (để chọn record khác)
        public string ImagePath = "";
        public string GraphicImagePath = "";   // UI lưu ảnh có đồ họa vào đây (nếu khác rỗng)
        public ImageFormatType ImageFormat;

        public ValueItem Find(string name)
        {
            return Values.FirstOrDefault(v => string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public class CycleResult
    {
        public long CycleNo;
        public DateTime Start = DateTime.Now;
        public DateTime End;
        public string Recipe;
        public readonly Dictionary<string, PointResult> Points = new Dictionary<string, PointResult>(StringComparer.OrdinalIgnoreCase);
        public bool Ok => Points.Count > 0 && Points.Values.All(p => p.Ok);
        public double TimeMs => (End - Start).TotalMilliseconds;
    }

    public class Counters
    {
        public long Total { get; set; }
        public long Ok { get; set; }
        public long Ng { get; set; }
        public double Yield => Total == 0 ? 0 : Ok * 100.0 / Total;
    }

    // =========================================================================
    // Động cơ kiểm tra: chụp ảnh -> chạy ToolBlock -> phán định -> lưu ảnh/log.
    // Số điểm, ToolBlock, cách phán định... đều lấy từ Recipe (cài trên phần mềm).
    // =========================================================================
    public class InspectionEngine : IDisposable
    {
        private readonly object runLock = new object();
        private readonly Dictionary<string, IGrabber> cameras = new Dictionary<string, IGrabber>(StringComparer.OrdinalIgnoreCase);
        private CogToolBlock[] toolBlocks = new CogToolBlock[0];
        private CycleResult cycle;
        private long cycleNo;

        public AppConfig Config { get; private set; }
        public Recipe Recipe { get; private set; }
        public ExcelLogger Logger { get; private set; }
        public Counters Counters { get; private set; } = new Counters();
        public bool IsBusy { get; private set; }

        public event Action<PointResult> PointCompleted;
        public event Action<CycleResult> CycleCompleted;
        public event Action CountersChanged;

        private string CounterPath => Path.Combine(Config.General.DataRoot, "counter.xml");
        public string ImageRoot => Path.Combine(Config.General.DataRoot, "Images");

        public InspectionEngine(AppConfig config)
        {
            Config = config;
            Logger = new ExcelLogger();
            Counters = XmlStore.Load<Counters>(CounterPath) ?? new Counters();
        }

        // ------------------------------------------------------------------
        // Khởi tạo / nạp lại
        // ------------------------------------------------------------------
        public void OpenCameras()
        {
            CloseCameras();
            foreach (var c in Config.Cameras.Where(c => c.Enabled))
            {
                IGrabber g = c.Simulation ? (IGrabber)new SimulationCamera(c) : new MvsCamera(c);
                cameras[c.Name] = g;
                try { g.Open(); }
                catch (Exception ex) { AppLog.Error($"{c.Name}: {ex.Message}"); }
            }
        }

        public void CloseCameras()
        {
            foreach (var g in cameras.Values)
            {
                try { g.Dispose(); } catch { }
            }
            cameras.Clear();
        }

        public IGrabber GetCamera(string name)
        {
            IGrabber g;
            return name != null && cameras.TryGetValue(name, out g) ? g : null;
        }

        public IEnumerable<IGrabber> Cameras => cameras.Values;

        public void LoadRecipe(string name)
        {
            lock (runLock)
            {
                Recipe = Config.LoadRecipe(name);
                Config.CurrentRecipe = name;
                toolBlocks = new CogToolBlock[Recipe.Points.Count];
                for (int i = 0; i < Recipe.Points.Count; i++)
                    toolBlocks[i] = LoadToolBlock(Recipe.Points[i]);
                Logger.Configure(Recipe, LogFolder());
                ResetCycle();
                AppLog.Info(L.F("Đã nạp recipe '{0}' ({1} điểm).", "Recipe '{0}' loaded ({1} points).", name, Recipe.Points.Count));
            }
        }

        public string LogFolder()
        {
            return string.IsNullOrWhiteSpace(Recipe.Log.Folder) ? Path.Combine(Config.General.DataRoot, "Logs") : Recipe.Log.Folder;
        }

        public string ToolBlockPath(InspectionPoint p)
        {
            if (string.IsNullOrWhiteSpace(p.ToolBlockFile)) p.ToolBlockFile = p.Name + ".vpp";
            return Path.IsPathRooted(p.ToolBlockFile) ? p.ToolBlockFile : Path.Combine(Config.RecipeFolder(Recipe.Name), p.ToolBlockFile);
        }

        private CogToolBlock LoadToolBlock(InspectionPoint p)
        {
            string path = ToolBlockPath(p);
            if (!File.Exists(path))
            {
                AppLog.Error(L.F("{0}: chưa có ToolBlock ({1}). Vào Cài đặt > Sửa ToolBlock để tạo.",
                    "{0}: no ToolBlock yet ({1}). Go to Settings > Edit ToolBlock to create one.", p.Name, path));
                return null;
            }
            try
            {
                var tb = CogSerializer.LoadObjectFromFile(path) as CogToolBlock;
                if (tb == null) AppLog.Error(L.F("{0}: file không phải CogToolBlock: {1}", "{0}: file is not a CogToolBlock: {1}", p.Name, path));
                return tb;
            }
            catch (Exception ex)
            {
                AppLog.Error(L.F("{0}: lỗi nạp ToolBlock: {1}", "{0}: ToolBlock load error: {1}", p.Name, ex.Message));
                return null;
            }
        }

        public static CogToolBlock CreateEmptyToolBlock(string inputName)
        {
            var tb = new CogToolBlock();
            tb.Inputs.Add(new CogToolBlockTerminal(string.IsNullOrWhiteSpace(inputName) ? "InputImage" : inputName, typeof(ICogImage)));
            tb.Outputs.Add(new CogToolBlockTerminal("Result", typeof(bool)));
            return tb;
        }

        public CogToolBlock GetToolBlock(int index)
        {
            return index >= 0 && index < toolBlocks.Length ? toolBlocks[index] : null;
        }

        public void SetToolBlock(int index, CogToolBlock tb, bool save)
        {
            lock (runLock)
            {
                if (index < 0 || index >= toolBlocks.Length) return;
                toolBlocks[index] = tb;
                if (save)
                {
                    string path = ToolBlockPath(Recipe.Points[index]);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    CogSerializer.SaveObjectToFile(tb, path);
                    AppLog.Info(L.T("Đã lưu ToolBlock: ", "ToolBlock saved: ") + path);
                }
            }
        }

        // Hàm chụp manual cho 1 điểm (dùng trong cửa sổ sửa ToolBlock), theo exposure/gain/trễ của điểm
        public Func<ICogImage> ManualGrabber(InspectionPoint p)
        {
            return () =>
            {
                IGrabber cam = GetCamera(p.CameraName);
                if (cam == null) throw new InvalidOperationException(NoCameraMessage(p.CameraName));
                if (p.DelayBeforeGrabMs > 0) System.Threading.Thread.Sleep(p.DelayBeforeGrabMs);
                return cam.Grab(p.ExposureUs, p.Gain);
            };
        }

        private static string NoCameraMessage(string camera)
        {
            return L.F("Camera '{0}' chưa được cài hoặc đang tắt.", "Camera '{0}' is not configured or is disabled.", camera);
        }

        public static List<string> ListOutputs(CogToolBlock tb)
        {
            var list = new List<string>();
            if (tb == null) return list;
            for (int i = 0; i < tb.Outputs.Count; i++) list.Add(tb.Outputs[i].Name);
            return list;
        }

        // ------------------------------------------------------------------
        // Chạy kiểm tra
        // ------------------------------------------------------------------
        public int FindPointIndexByPlcCode(int code)
        {
            for (int i = 0; i < Recipe.Points.Count; i++)
            {
                var p = Recipe.Points[i];
                int c = p.PlcTriggerCode > 0 ? p.PlcTriggerCode : i + 1;
                if (c == code) return i;
            }
            return -1;
        }

        public PointResult RunPoint(int index, ICogImage image = null)
        {
            lock (runLock)
            {
                IsBusy = true;
                try
                {
                    return RunPointCore(index, image, true);
                }
                finally { IsBusy = false; }
            }
        }

        public CycleResult RunAll()
        {
            lock (runLock)
            {
                IsBusy = true;
                try
                {
                    ResetCycle();
                    for (int i = 0; i < Recipe.Points.Count; i++)
                        if (Recipe.Points[i].Enabled) RunPointCore(i, null, false);
                    return FinishCycle();
                }
                finally { IsBusy = false; }
            }
        }

        public void ResetCycle()
        {
            lock (runLock)
            {
                cycle = new CycleResult { CycleNo = ++cycleNo, Recipe = Recipe?.Name };
            }
        }

        public CycleResult CurrentCycle => cycle;

        private PointResult RunPointCore(int index, ICogImage image, bool autoFinishCycle)
        {
            var p = Recipe.Points[index];
            var res = new PointResult { Index = index, PointName = p.Name, Time = DateTime.Now, ImageFormat = p.ImageFormat };
            var sw = Stopwatch.StartNew();
            try
            {
                if (image == null)
                {
                    IGrabber cam = GetCamera(p.CameraName);
                    if (cam == null) throw new InvalidOperationException(NoCameraMessage(p.CameraName));
                    if (p.DelayBeforeGrabMs > 0) System.Threading.Thread.Sleep(p.DelayBeforeGrabMs);
                    image = cam.Grab(p.ExposureUs, p.Gain);
                }
                res.Image = image;

                CogToolBlock tb = toolBlocks[index];
                if (tb == null) throw new InvalidOperationException(L.T("Chưa có ToolBlock cho điểm này.", "This point has no ToolBlock."));

                SetInputImage(tb, p.InputImageTerminal, image);
                SetModelInput(tb, Recipe.Name);
                tb.Run();
                ICogRecord root;
                res.Record = PickRecord(tb, p.DisplayRecord, out root);
                res.RootRecord = root;
                Judge(p, tb, res);
            }
            catch (Exception ex)
            {
                res.Ok = false;
                res.Message = ex.Message;
                AppLog.Error($"{p.Name}: {ex.Message}");
            }
            res.TimeMs = sw.Elapsed.TotalMilliseconds;
            SaveImages(p, res);

            if (cycle == null) ResetCycle();
            // Điểm đã có kết quả trong chu kỳ này mà lại được chụp -> chốt chu kỳ cũ (sản phẩm mới)
            if (autoFinishCycle && cycle.Points.ContainsKey(p.Name)) FinishCycle();
            cycle.Points[p.Name] = res;

            if (Recipe.Log.RowMode == LogRowMode.PerPoint) SafeLog(cycle, res);
            Raise(PointCompleted, res);

            if (autoFinishCycle && Config.General.CycleEndsWhenAllPointsDone &&
                Recipe.Points.Where(x => x.Enabled).All(x => cycle.Points.ContainsKey(x.Name)))
                FinishCycle();
            return res;
        }

        public CycleResult FinishCycle()
        {
            lock (runLock)
            {
                CycleResult done = cycle;
                if (done == null || done.Points.Count == 0) return done;
                done.End = DateTime.Now;
                Counters.Total++;
                if (done.Ok) Counters.Ok++; else Counters.Ng++;
                SaveCounters();
                if (Recipe.Log.RowMode == LogRowMode.PerCycle) SafeLog(done, null);
                ResetCycle();
                Raise(CycleCompleted, done);
                var h = CountersChanged;
                if (h != null) h();
                return done;
            }
        }

        public void ResetCounters()
        {
            Counters = new Counters();
            SaveCounters();
            var h = CountersChanged;
            if (h != null) h();
        }

        private void SaveCounters()
        {
            try { XmlStore.Save(CounterPath, Counters); } catch { }
        }

        private void SafeLog(CycleResult c, PointResult p)
        {
            try { Logger.Write(c, p, Counters); }
            catch (Exception ex) { AppLog.Error(L.T("Lỗi ghi log Excel: ", "Excel log error: ") + ex.Message); }
        }

        private static void Raise<T>(Action<T> handler, T arg)
        {
            if (handler == null) return;
            try { handler(arg); }
            catch (Exception ex) { AppLog.Error(L.T("Lỗi xử lý sự kiện: ", "Event handler error: ") + ex.Message); }
        }

        // ToolBlock có Input "Model" kiểu string -> tự gán tên recipe đang chạy
        private static void SetModelInput(CogToolBlock tb, string model)
        {
            for (int i = 0; i < tb.Inputs.Count; i++)
            {
                if (string.Equals(tb.Inputs[i].Name, "Model", StringComparison.OrdinalIgnoreCase) &&
                    tb.Inputs[i].ValueType == typeof(string))
                {
                    tb.Inputs[i].Value = model;
                    return;
                }
            }
        }

        private static void SetInputImage(CogToolBlock tb, string name, ICogImage image)
        {
            for (int i = 0; i < tb.Inputs.Count; i++)
            {
                if (string.Equals(tb.Inputs[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    tb.Inputs[i].Value = image;
                    return;
                }
            }
            // Không có terminal đúng tên -> dùng terminal ảnh đầu tiên
            for (int i = 0; i < tb.Inputs.Count; i++)
            {
                if (typeof(ICogImage).IsAssignableFrom(tb.Inputs[i].ValueType))
                {
                    tb.Inputs[i].Value = image;
                    return;
                }
            }
            throw new InvalidOperationException(L.F("ToolBlock không có Input ảnh '{0}'.", "ToolBlock has no image Input '{0}'.", name));
        }

        private static ICogRecord PickRecord(CogToolBlock tb, string name, out ICogRecord root)
        {
            root = tb.CreateLastRunRecord();
            if (root == null || root.SubRecords == null || root.SubRecords.Count == 0) return root;
            if (!string.IsNullOrWhiteSpace(name))
            {
                ICogRecord found = FindRecord(root, name.Trim(), "");
                if (found != null) return found;
                AppLog.Error(L.F("Không tìm thấy record hiển thị '{0}', dùng record đầu tiên.", "Display record '{0}' not found, using the first record.", name));
            }
            return root.SubRecords[0];
        }

        // Tìm record theo đường dẫn đầy đủ (VD: CogPMAlignTool1.InputImage) hoặc theo RecordKey, ở mọi tầng
        public static ICogRecord FindRecord(ICogRecord root, string name)
        {
            return root == null || string.IsNullOrWhiteSpace(name) ? null : FindRecord(root, name.Trim(), "");
        }

        private static ICogRecord FindRecord(ICogRecord rec, string name, string path)
        {
            if (rec.SubRecords == null) return null;
            for (int i = 0; i < rec.SubRecords.Count; i++)
            {
                ICogRecord sub = rec.SubRecords[i];
                string full = path.Length == 0 ? sub.RecordKey : path + "." + sub.RecordKey;
                if (string.Equals(full, name, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sub.RecordKey, name, StringComparison.OrdinalIgnoreCase))
                    return sub;
                ICogRecord deeper = FindRecord(sub, name, full);
                if (deeper != null) return deeper;
            }
            return null;
        }

        // Danh sách record có ảnh (hiển thị được) của lần chạy, dùng cho menu chọn graphic
        public static List<string> ListImageRecords(ICogRecord root)
        {
            var list = new List<string>();
            if (root != null) CollectImageRecords(root, "", list);
            return list;
        }

        private static void CollectImageRecords(ICogRecord rec, string path, List<string> list)
        {
            if (rec.SubRecords == null) return;
            for (int i = 0; i < rec.SubRecords.Count; i++)
            {
                ICogRecord sub = rec.SubRecords[i];
                string full = path.Length == 0 ? sub.RecordKey : path + "." + sub.RecordKey;
                if (sub.Content is ICogImage) list.Add(full);
                CollectImageRecords(sub, full, list);
            }
        }

        private static object GetOutput(CogToolBlock tb, string terminal)
        {
            for (int i = 0; i < tb.Outputs.Count; i++)
                if (string.Equals(tb.Outputs[i].Name, terminal, StringComparison.OrdinalIgnoreCase))
                    return tb.Outputs[i].Value;
            throw new KeyNotFoundException(L.F("ToolBlock không có Output '{0}'.", "ToolBlock has no Output '{0}'.", terminal));
        }

        public static bool ToBool(object v)
        {
            if (v == null) return false;
            if (v is bool) return (bool)v;
            var s = v as string;
            if (s != null)
            {
                s = s.Trim();
                return s.Equals("OK", StringComparison.OrdinalIgnoreCase) || s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";
            }
            double d;
            return TryNumber(v, out d) && d != 0;
        }

        public static bool TryNumber(object v, out double d)
        {
            d = 0;
            if (v == null) return false;
            if (v is bool) { d = (bool)v ? 1 : 0; return true; }
            if (v is IConvertible && !(v is string))
            {
                try { d = Convert.ToDouble(v); return true; } catch { return false; }
            }
            return double.TryParse(v.ToString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d);
        }

        private static void Judge(InspectionPoint p, CogToolBlock tb, PointResult res)
        {
            bool ok = true;
            var messages = new List<string>();

            foreach (var o in p.Outputs)
            {
                var item = new ValueItem { Name = o.Name, Show = o.ShowOnScreen };
                try
                {
                    item.Raw = GetOutput(tb, o.Terminal);
                    double d;
                    if (TryNumber(item.Raw, out d) && !(item.Raw is bool))
                    {
                        item.Number = d;
                        item.Text = d.ToString("F" + Math.Max(0, Math.Min(10, o.Decimals)));
                    }
                    else item.Text = item.Raw == null ? "" : item.Raw.ToString();

                    if (o.CheckLimit)
                    {
                        item.InLimit = item.Number.HasValue && item.Number.Value >= o.Min && item.Number.Value <= o.Max;
                        if (item.InLimit == false) messages.Add(L.F("{0}={1} ngoài [{2}~{3}]", "{0}={1} out of [{2}~{3}]", o.Name, item.Text, o.Min, o.Max));
                    }
                }
                catch (Exception ex)
                {
                    item.Text = "ERR";
                    if (o.CheckLimit) item.InLimit = false;
                    messages.Add(ex.Message);
                }
                res.Values.Add(item);
            }

            bool limitsOk = res.Values.All(v => v.InLimit != false);
            bool statusOk = tb.RunStatus.Result == CogToolResultConstants.Accept;
            Func<bool> boolOk = () => ToBool(GetOutput(tb, p.JudgeTerminal));

            switch (p.Judge)
            {
                case JudgeMode.RunStatus: ok = statusOk; break;
                case JudgeMode.OutputBool: ok = boolOk(); break;
                case JudgeMode.Limits: ok = limitsOk; break;
                case JudgeMode.RunStatusAndLimits: ok = statusOk && limitsOk; break;
                case JudgeMode.OutputBoolAndLimits: ok = boolOk() && limitsOk; break;
            }
            if (!statusOk && !string.IsNullOrEmpty(tb.RunStatus.Message)) messages.Insert(0, tb.RunStatus.Message);
            res.Ok = ok;
            res.Message = string.Join("; ", messages);
        }

        private void SaveImages(InspectionPoint p, PointResult res)
        {
            bool raw = res.Image != null && ImageUtil.ShouldSave(p.SaveImage, res.Ok);
            bool graphic = res.Record != null && ImageUtil.ShouldSave(p.SaveGraphicImage, res.Ok);
            if (!raw && !graphic) return;

            string dir = Path.Combine(ImageRoot, res.Time.ToString("yyyyMMdd"), Safe(Recipe.Name), Safe(p.Name), res.Ok ? "OK" : "NG");
            string baseName = res.Time.ToString("HHmmss_fff");
            if (graphic) res.GraphicImagePath = Path.Combine(dir, baseName + "_G" + ImageUtil.Ext(p.ImageFormat));
            if (raw)
            {
                res.ImagePath = Path.Combine(dir, baseName + ImageUtil.Ext(p.ImageFormat));
                ICogImage img = res.Image;
                string path = res.ImagePath;
                ImageFormatType fmt = p.ImageFormat;
                Task.Run(() =>
                {
                    try { ImageUtil.SaveImage(img, path, fmt); }
                    catch (Exception ex) { AppLog.Error(L.T("Lỗi lưu ảnh: ", "Image save error: ") + ex.Message); }
                });
            }
        }

        public static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s;
        }

        public void Dispose()
        {
            CloseCameras();
            Logger.Dispose();
        }
    }
}
