using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

namespace SmartInspection
{
    // =========================================================================
    // Toàn bộ cấu hình được lưu ra XML và chỉnh trực tiếp trên phần mềm
    // (PropertyGrid / DataGridView) - không cần sửa code khi đổi dự án.
    // =========================================================================

    public enum JudgeMode
    {
        [LocDescription("Theo RunStatus của ToolBlock", "By ToolBlock RunStatus")] RunStatus,
        [LocDescription("Theo 1 Output bool của ToolBlock", "By a ToolBlock bool Output")] OutputBool,
        [LocDescription("Theo giới hạn Min/Max các Output", "By Output Min/Max limits")] Limits,
        [LocDescription("RunStatus + giới hạn Min/Max", "RunStatus + Min/Max limits")] RunStatusAndLimits,
        [LocDescription("Output bool + giới hạn Min/Max", "Bool Output + Min/Max limits")] OutputBoolAndLimits
    }

    public enum SaveImageMode { None, NGOnly, OKOnly, All }
    public enum ImageFormatType { Jpg, Bmp, Png }
    public enum LogRowMode
    {
        [LocDescription("1 dòng cho mỗi chu kỳ (tất cả điểm)", "1 row per cycle (all points)")] PerCycle,
        [LocDescription("1 dòng cho mỗi điểm kiểm tra", "1 row per inspection point")] PerPoint
    }

    public enum LogSource
    {
        RowNo,          // Số thứ tự dòng trong file
        Date,           // Ngày
        Time,           // Giờ
        DateTime,       // Ngày giờ
        Recipe,         // Tên recipe / model
        CycleResult,    // OK/NG tổng
        CycleTimeMs,    // Thời gian chu kỳ
        PointName,      // Tên điểm (PerPoint) hoặc tên điểm chỉ định
        PointResult,    // OK/NG của điểm
        PointValue,     // Giá trị Output (Field = tên Output)
        PointTimeMs,    // Thời gian xử lý của điểm
        PointMessage,   // Lỗi / thông báo của điểm
        ImagePath,      // Đường dẫn ảnh đã lưu
        Constant,       // Hằng số (Field = nội dung)
        Counter         // Bộ đếm: Field = Total / OK / NG / Yield
    }

    public class CameraConfig
    {
        [LocCategory("1. Chung", "1. General"), LocDisplayName("Tên camera", "Camera name"), LocDescription("Tên dùng để gán cho điểm kiểm tra", "Name used to assign the camera to inspection points")]
        public string Name { get; set; } = "CAM1";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Sử dụng", "Enabled")]
        public bool Enabled { get; set; } = true;

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Serial Number", "Serial Number"), LocDescription("Bấm 'Quét camera' để chọn từ danh sách", "Press 'Scan cameras' to pick from the list")]
        [TypeConverter(typeof(CameraSerialConverter))]
        public string SerialNumber { get; set; } = "";

        [LocCategory("2. Thông số", "2. Parameters"), LocDisplayName("Exposure (us)", "Exposure (us)")]
        public double ExposureUs { get; set; } = 5000;

        [LocCategory("2. Thông số", "2. Parameters"), LocDisplayName("Gain", "Gain")]
        public double Gain { get; set; } = 0;

        [LocCategory("2. Thông số", "2. Parameters"), LocDisplayName("Timeout chụp (ms)", "Grab timeout (ms)")]
        public int GrabTimeoutMs { get; set; } = 3000;

        [LocCategory("2. Thông số", "2. Parameters"), LocDisplayName("Ép ảnh Mono8", "Force Mono8"), LocDescription("Chuyển mọi định dạng sang ảnh xám 8 bit", "Convert every pixel format to 8-bit grey")]
        public bool ForceMono8 { get; set; } = false;

        [LocCategory("3. Đèn", "3. Light"), LocDisplayName("Line đèn", "Light lines"), LocDescription("Các line output của camera dùng bật đèn, cách nhau dấu phẩy. VD: 1,2. Để trống = không dùng", "Camera output lines that switch the light, comma separated. E.g. 1,2. Empty = not used")]
        public string LightLines { get; set; } = "";

        [LocCategory("3. Đèn", "3. Light"), LocDisplayName("Trễ sau bật đèn (ms)", "Delay after light on (ms)")]
        public int LightDelayMs { get; set; } = 10;

        [LocCategory("4. Mô phỏng", "4. Simulation"), LocDisplayName("Chạy mô phỏng", "Simulation mode"), LocDescription("Không dùng camera, lấy ảnh lần lượt từ thư mục", "No camera: take images one by one from a folder")]
        public bool Simulation { get; set; } = false;

        [LocCategory("4. Mô phỏng", "4. Simulation"), LocDisplayName("Thư mục ảnh mô phỏng", "Simulation image folder")]
        [Editor(typeof(System.Windows.Forms.Design.FolderNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string SimulationFolder { get; set; } = "";

        public override string ToString() { return Name + (Enabled ? "" : L.T(" (tắt)", " (off)")); }

        public int[] GetLightLines()
        {
            if (string.IsNullOrWhiteSpace(LightLines)) return new int[0];
            return LightLines.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => { int v; return int.TryParse(s.Trim(), out v) ? v : -1; })
                .Where(v => v >= 0).ToArray();
        }
    }

    public class OutputSpec
    {
        [LocDisplayName("Tên hiển thị", "Display name"), LocDescription("Tên dùng trong log Excel (Field của cột PointValue)", "Name used in the Excel log (Field of a PointValue column)")]
        public string Name { get; set; } = "Value";

        [LocDisplayName("Terminal Output", "Output terminal"), LocDescription("Tên Output trong ToolBlock", "Output name in the ToolBlock")]
        [TypeConverter(typeof(ToolBlockOutputConverter))]
        public string Terminal { get; set; } = "";

        [LocDisplayName("Kiểm tra giới hạn", "Check limits")]
        public bool CheckLimit { get; set; } = false;

        [LocDisplayName("Min", "Min")]
        public double Min { get; set; } = 0;

        [LocDisplayName("Max", "Max")]
        public double Max { get; set; } = 100;

        [LocDisplayName("Số chữ số thập phân", "Decimals")]
        public int Decimals { get; set; } = 3;

        [LocDisplayName("Hiển thị trên màn hình", "Show on screen")]
        public bool ShowOnScreen { get; set; } = true;

        public override string ToString()
        {
            return CheckLimit ? $"{Name} [{Terminal}] ({Min} ~ {Max})" : $"{Name} [{Terminal}]";
        }
    }

    public class InspectionPoint
    {
        [LocCategory("1. Chung", "1. General"), LocDisplayName("Tên điểm kiểm tra", "Point name")]
        public string Name { get; set; } = "Point1";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Sử dụng", "Enabled")]
        public bool Enabled { get; set; } = true;

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Camera", "Camera")]
        [TypeConverter(typeof(CameraNameConverter))]
        public string CameraName { get; set; } = "CAM1";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("File ToolBlock (.vpp)", "ToolBlock file (.vpp)"), LocDescription("Tên file trong thư mục recipe hoặc đường dẫn tuyệt đối", "File name inside the recipe folder, or an absolute path")]
        public string ToolBlockFile { get; set; } = "Point1.vpp";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Tên Input ảnh", "Image input name"), LocDescription("Tên Input terminal nhận ảnh của ToolBlock", "Name of the ToolBlock input terminal that receives the image")]
        public string InputImageTerminal { get; set; } = "InputImage";

        [LocCategory("2. Chụp ảnh", "2. Acquisition"), LocDisplayName("Exposure (us)", "Exposure (us)"), LocDescription("<= 0: dùng giá trị của camera", "<= 0: use the camera value")]
        public double ExposureUs { get; set; } = 0;

        [LocCategory("2. Chụp ảnh", "2. Acquisition"), LocDisplayName("Gain", "Gain"), LocDescription("< 0: dùng giá trị của camera", "< 0: use the camera value")]
        public double Gain { get; set; } = -1;

        [LocCategory("2. Chụp ảnh", "2. Acquisition"), LocDisplayName("Trễ trước khi chụp (ms)", "Delay before grab (ms)")]
        public int DelayBeforeGrabMs { get; set; } = 0;

        [LocCategory("3. Phán định", "3. Judgement"), LocDisplayName("Kiểu phán định OK/NG", "OK/NG judgement mode")]
        [TypeConverter(typeof(EnumDescriptionConverter))]
        public JudgeMode Judge { get; set; } = JudgeMode.RunStatus;

        [LocCategory("3. Phán định", "3. Judgement"), LocDisplayName("Output bool kết quả", "Result bool Output"), LocDescription("Dùng với kiểu 'Output bool'. true / số khác 0 / \"OK\" = OK", "Used with 'bool Output' mode. true / non-zero / \"OK\" = OK")]
        [TypeConverter(typeof(ToolBlockOutputConverter))]
        public string JudgeTerminal { get; set; } = "Result";

        [LocCategory("3. Phán định", "3. Judgement"), LocDisplayName("Danh sách Output", "Outputs"), LocDescription("Các giá trị lấy ra từ ToolBlock để hiển thị, kiểm tra giới hạn và ghi log", "Values read from the ToolBlock for display, limit checks and logging")]
        public List<OutputSpec> Outputs { get; set; } = new List<OutputSpec>();

        [LocCategory("4. Hiển thị", "4. Display"), LocDisplayName("Record hiển thị", "Display record"), LocDescription("Tên SubRecord của LastRunRecord. Để trống = record đầu tiên", "SubRecord name of the LastRunRecord. Empty = first record")]
        public string DisplayRecord { get; set; } = "";

        [LocCategory("5. Lưu ảnh", "5. Image saving"), LocDisplayName("Lưu ảnh gốc", "Save raw image")]
        public SaveImageMode SaveImage { get; set; } = SaveImageMode.NGOnly;

        [LocCategory("5. Lưu ảnh", "5. Image saving"), LocDisplayName("Lưu ảnh có đồ họa kết quả", "Save image with graphics")]
        public SaveImageMode SaveGraphicImage { get; set; } = SaveImageMode.None;

        [LocCategory("5. Lưu ảnh", "5. Image saving"), LocDisplayName("Định dạng ảnh", "Image format")]
        public ImageFormatType ImageFormat { get; set; } = ImageFormatType.Jpg;

        [LocCategory("6. PLC", "6. PLC"), LocDisplayName("Mã trigger từ PLC", "PLC trigger code"), LocDescription("Giá trị PLC ghi vào thanh ghi Trigger để chạy điểm này. 0 = tự động theo thứ tự (1,2,3...)", "Value the PLC writes to the Trigger register to run this point. 0 = automatic by order (1,2,3...)")]
        public int PlcTriggerCode { get; set; } = 0;

        [LocCategory("6. PLC", "6. PLC"), LocDisplayName("Thanh ghi kết quả", "Result register"), LocDescription("Địa chỉ ghi kết quả điểm này (1=OK, 2=NG). -1 = không ghi", "Address receiving this point's result (1=OK, 2=NG). -1 = not written")]
        public int PlcResultRegister { get; set; } = -1;

        [LocCategory("6. PLC", "6. PLC"), LocDisplayName("Thanh ghi giá trị", "Value register"), LocDescription("Địa chỉ bắt đầu ghi các Output (x Hệ số, kiểu int32 2 word). -1 = không ghi", "Start address for the Outputs (x scale, int32 as 2 words). -1 = not written")]
        public int PlcValueRegister { get; set; } = -1;

        [LocCategory("6. PLC", "6. PLC"), LocDisplayName("Hệ số nhân giá trị", "Value scale")]
        public double PlcValueScale { get; set; } = 1000;

        public override string ToString() { return Name + (Enabled ? "" : L.T(" (tắt)", " (off)")); }
    }

    public class LogColumn
    {
        public string Header { get; set; } = "Column";
        public LogSource Source { get; set; } = LogSource.Constant;
        public string Point { get; set; } = "";
        public string Field { get; set; } = "";
        public string Format { get; set; } = "";
        public int Width { get; set; } = 14;
    }

    public class LogConfig
    {
        [LocCategory("1. Chung", "1. General"), LocDisplayName("Ghi log Excel", "Excel logging")]
        public bool Enabled { get; set; } = true;

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Thư mục log", "Log folder"), LocDescription("Để trống = <Thư mục dữ liệu>\\Logs", "Empty = <Data folder>\\Logs")]
        [Editor(typeof(System.Windows.Forms.Design.FolderNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string Folder { get; set; } = "";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Tên file", "File name"), LocDescription("Biến: {recipe} {yyyy} {MM} {dd} {HH} {shift}. VD: {recipe}_{yyyy}{MM}{dd}", "Variables: {recipe} {yyyy} {MM} {dd} {HH} {shift}. E.g. {recipe}_{yyyy}{MM}{dd}")]
        public string FileNamePattern { get; set; } = "{recipe}_{yyyy}{MM}{dd}";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Kiểu ghi dòng", "Row mode")]
        [TypeConverter(typeof(EnumDescriptionConverter))]
        public LogRowMode RowMode { get; set; } = LogRowMode.PerCycle;

        [LocCategory("2. Bảng", "2. Sheet"), LocDisplayName("Tên Sheet", "Sheet name")]
        public string SheetName { get; set; } = "Data";

        [LocCategory("2. Bảng", "2. Sheet"), LocDisplayName("Tiêu đề (dòng 1)", "Title (row 1)"), LocDescription("Để trống = không có dòng tiêu đề. Có thể dùng biến {recipe} {date}", "Empty = no title row. Variables {recipe} {date} can be used")]
        public string Title { get; set; } = "INSPECTION REPORT - {recipe} - {date}";

        [LocCategory("2. Bảng", "2. Sheet"), LocDisplayName("Tô màu OK/NG", "Color OK/NG")]
        public bool ColorResult { get; set; } = true;

        [LocCategory("2. Bảng", "2. Sheet"), LocDisplayName("Chữ OK", "OK text")]
        public string OkText { get; set; } = "OK";

        [LocCategory("2. Bảng", "2. Sheet"), LocDisplayName("Chữ NG", "NG text")]
        public string NgText { get; set; } = "NG";

        [LocCategory("3. Ca", "3. Shift"), LocDisplayName("Giờ bắt đầu ca ngày", "Day shift start hour"), LocDescription("Dùng cho biến {shift} và cắt file theo ngày sản xuất. VD 8 = file của ngày tính từ 8h sáng", "Used for {shift} and to split files by production day. E.g. 8 = the day's file starts at 8 AM")]
        public int DayStartHour { get; set; } = 0;

        [Browsable(false)]
        public List<LogColumn> Columns { get; set; } = new List<LogColumn>();
    }

    public class PlcConfig
    {
        [LocCategory("1. Kết nối", "1. Connection"), LocDisplayName("Sử dụng PLC (Modbus TCP)", "Use PLC (Modbus TCP)")]
        public bool Enabled { get; set; } = false;

        [LocCategory("1. Kết nối", "1. Connection"), LocDisplayName("IP", "IP")]
        public string Ip { get; set; } = "192.168.1.10";

        [LocCategory("1. Kết nối", "1. Connection"), LocDisplayName("Port", "Port")]
        public int Port { get; set; } = 502;

        [LocCategory("1. Kết nối", "1. Connection"), LocDisplayName("Unit ID", "Unit ID")]
        public int UnitId { get; set; } = 1;

        [LocCategory("1. Kết nối", "1. Connection"), LocDisplayName("Chu kỳ đọc (ms)", "Poll interval (ms)")]
        public int PollMs { get; set; } = 20;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Thanh ghi Trigger", "Trigger register"), LocDescription("PLC ghi mã điểm (hoặc mã 'chạy tất cả') vào đây để chụp", "PLC writes the point code (or the 'run all' code) here to trigger")]
        public int TriggerRegister { get; set; } = 100;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Mã chạy tất cả điểm", "Run-all code")]
        public int RunAllCode { get; set; } = 99;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Thanh ghi trạng thái", "Status register"), LocDescription("PC ghi: 1 = Busy, 2 = Xong, 3 = Lỗi", "PC writes: 1 = Busy, 2 = Done, 3 = Error")]
        public int StatusRegister { get; set; } = 101;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Thanh ghi kết quả tổng", "Cycle result register"), LocDescription("PC ghi 1 = OK, 2 = NG khi hết chu kỳ. -1 = không ghi", "PC writes 1 = OK, 2 = NG at cycle end. -1 = not written")]
        public int CycleResultRegister { get; set; } = 102;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Thanh ghi kết quả lần chạy", "Last result register"), LocDescription("PC ghi kết quả của lần trigger vừa xong (1 OK / 2 NG). -1 = không ghi", "PC writes the result of the finished trigger (1 OK / 2 NG). -1 = not written")]
        public int LastResultRegister { get; set; } = 103;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("PC tự xóa Trigger", "PC clears Trigger"), LocDescription("true: PC ghi 0 vào thanh ghi Trigger sau khi xong. false: chờ PLC tự xóa", "true: PC writes 0 to the Trigger register when done. false: wait for the PLC to clear it")]
        public bool PcClearTrigger { get; set; } = true;

        [LocCategory("2. Handshake", "2. Handshake"), LocDisplayName("Thanh ghi Heartbeat", "Heartbeat register"), LocDescription("PC tăng giá trị mỗi giây. -1 = không dùng", "PC increments the value every second. -1 = not used")]
        public int HeartbeatRegister { get; set; } = -1;
    }

    public class Recipe
    {
        public string Name { get; set; } = "Default";
        public List<InspectionPoint> Points { get; set; } = new List<InspectionPoint>();
        public LogConfig Log { get; set; } = new LogConfig();
    }

    public class GeneralConfig
    {
        [LocCategory("1. Chung", "1. General"), LocDisplayName("Ngôn ngữ / Language", "Language / Ngôn ngữ"), LocDescription("Áp dụng sau khi khởi động lại phần mềm", "Applied after restarting the software")]
        [TypeConverter(typeof(EnumDescriptionConverter))]
        public AppLanguage Language { get; set; } = AppLanguage.Vietnamese;

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Tên máy / tiêu đề", "Machine name / title")]
        public string MachineName { get; set; } = "SMART INSPECTION";

        [LocCategory("1. Chung", "1. General"), LocDisplayName("Thư mục dữ liệu", "Data folder"), LocDescription("Chứa Recipes, Logs, Images", "Contains Recipes, Logs, Images")]
        [Editor(typeof(System.Windows.Forms.Design.FolderNameEditor), typeof(System.Drawing.Design.UITypeEditor))]
        public string DataRoot { get; set; } = @"C:\SmartInspection";

        [LocCategory("2. Ảnh", "2. Images"), LocDisplayName("Số ngày giữ ảnh", "Days to keep images"), LocDescription("Ảnh cũ hơn sẽ bị xóa khi khởi động. 0 = không xóa", "Older images are deleted at startup. 0 = never delete")]
        public int KeepImageDays { get; set; } = 30;

        [LocCategory("3. Chu kỳ", "3. Cycle"), LocDisplayName("Chu kỳ kết thúc khi đủ điểm", "Cycle ends when all points done"), LocDescription("true: chu kỳ kết thúc khi tất cả điểm đang dùng đã có kết quả", "true: the cycle ends when every enabled point has a result")]
        public bool CycleEndsWhenAllPointsDone { get; set; } = true;

        [LocCategory("3. Chu kỳ", "3. Cycle"), LocDisplayName("Số cột hiển thị", "Display columns"), LocDescription("0 = tự động", "0 = automatic")]
        public int DisplayColumns { get; set; } = 0;
    }

    public class AppConfig
    {
        public GeneralConfig General { get; set; } = new GeneralConfig();
        public string CurrentRecipe { get; set; } = "Default";
        public List<CameraConfig> Cameras { get; set; } = new List<CameraConfig>();
        public PlcConfig Plc { get; set; } = new PlcConfig();

        [XmlIgnore] public static string ConfigPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Config", "AppConfig.xml");

        [XmlIgnore] public string RecipeRoot => Path.Combine(General.DataRoot, "Recipes");
        public string RecipeFolder(string recipe) { return Path.Combine(RecipeRoot, recipe); }
        public string RecipeFile(string recipe) { return Path.Combine(RecipeFolder(recipe), "recipe.xml"); }

        public CameraConfig FindCamera(string name)
        {
            return Cameras.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        public static AppConfig Load()
        {
            AppConfig cfg = XmlStore.Load<AppConfig>(ConfigPath);
            if (cfg == null)
            {
                cfg = new AppConfig();
                cfg.Cameras.Add(new CameraConfig { Name = "CAM1" });
                cfg.Save();
            }
            return cfg;
        }

        public void Save() { XmlStore.Save(ConfigPath, this); }

        public List<string> ListRecipes()
        {
            if (!Directory.Exists(RecipeRoot)) return new List<string>();
            return Directory.GetDirectories(RecipeRoot)
                .Where(d => File.Exists(Path.Combine(d, "recipe.xml")))
                .Select(Path.GetFileName).OrderBy(n => n).ToList();
        }

        public Recipe LoadRecipe(string name)
        {
            Recipe r = XmlStore.Load<Recipe>(RecipeFile(name));
            if (r == null)
            {
                r = CreateDefaultRecipe(name);
                SaveRecipe(r);
            }
            r.Name = name;
            return r;
        }

        public void SaveRecipe(Recipe r) { XmlStore.Save(RecipeFile(r.Name), r); }

        public Recipe CreateDefaultRecipe(string name)
        {
            var r = new Recipe { Name = name };
            r.Points.Add(new InspectionPoint
            {
                Name = "Point1",
                CameraName = Cameras.Count > 0 ? Cameras[0].Name : "CAM1",
                ToolBlockFile = "Point1.vpp"
            });
            r.Log.Columns = DefaultColumns(r);
            return r;
        }

        public static List<LogColumn> DefaultColumns(Recipe r)
        {
            var cols = new List<LogColumn>
            {
                new LogColumn { Header = L.T("STT", "No."), Source = LogSource.RowNo, Width = 7 },
                new LogColumn { Header = L.T("Ngày", "Date"), Source = LogSource.Date, Format = "yyyy-MM-dd", Width = 12 },
                new LogColumn { Header = L.T("Giờ", "Time"), Source = LogSource.Time, Format = "HH:mm:ss", Width = 10 },
                new LogColumn { Header = "Model", Source = LogSource.Recipe, Width = 14 },
            };
            if (r.Log.RowMode == LogRowMode.PerPoint)
            {
                cols.Add(new LogColumn { Header = L.T("Điểm", "Point"), Source = LogSource.PointName, Width = 14 });
                cols.Add(new LogColumn { Header = L.T("Kết quả", "Result"), Source = LogSource.PointResult, Width = 10 });
                cols.Add(new LogColumn { Header = L.T("Thời gian (ms)", "Time (ms)"), Source = LogSource.PointTimeMs, Width = 12 });
            }
            else
            {
                foreach (var p in r.Points)
                {
                    cols.Add(new LogColumn { Header = p.Name, Source = LogSource.PointResult, Point = p.Name, Width = 10 });
                    foreach (var o in p.Outputs)
                        cols.Add(new LogColumn { Header = p.Name + " " + o.Name, Source = LogSource.PointValue, Point = p.Name, Field = o.Name, Format = "0.000", Width = 12 });
                }
                cols.Add(new LogColumn { Header = L.T("Tổng", "Total"), Source = LogSource.CycleResult, Width = 10 });
                cols.Add(new LogColumn { Header = "Cycle (ms)", Source = LogSource.CycleTimeMs, Width = 11 });
            }
            return cols;
        }
    }

    public static class XmlStore
    {
        public static T Load<T>(string path) where T : class
        {
            try
            {
                if (!File.Exists(path)) return null;
                var ser = new XmlSerializer(typeof(T));
                using (var fs = File.OpenRead(path)) return (T)ser.Deserialize(fs);
            }
            catch (Exception ex)
            {
                AppLog.Error(L.F("Lỗi đọc cấu hình {0}: {1}", "Cannot read configuration {0}: {1}", path, ex.Message));
                return null;
            }
        }

        public static void Save<T>(string path, T obj)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            var ser = new XmlSerializer(typeof(T));
            using (var fs = File.Create(tmp)) ser.Serialize(fs, obj);
            if (File.Exists(path))
            {
                File.Copy(path, path + ".bak", true);
                File.Delete(path);
            }
            File.Move(tmp, path);
        }

        public static T Clone<T>(T obj)
        {
            var ser = new XmlSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                ser.Serialize(ms, obj);
                ms.Position = 0;
                return (T)ser.Deserialize(ms);
            }
        }
    }
}
