using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CSharp;

namespace VisionApp.Script
{
    /// <summary>
    /// Lớp cha của script toàn cục (VisionMaster: Global Script). Người dùng viết lớp kế thừa, ghi đè Init() (chạy một lần
    /// sau khi biên dịch) và Process() (chạy sau mỗi lần chạy giải pháp). Đọc / ghi biến toàn cục bằng Get…/Set….
    /// </summary>
    public abstract class ScriptBase
    {
        internal Func<string, string> Getter;
        internal Action<string, string> Setter;
        internal Action<string> Printer;

        public virtual void Init() { }
        public abstract bool Process();

        public string GetString(string name) => Getter?.Invoke(name) ?? "";
        public int GetInt(string name) => (int)Math.Round(GetFloat(name));
        public double GetFloat(string name) => double.TryParse(GetString(name), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
        public void SetString(string name, string value) => Setter?.Invoke(name, value ?? "");
        public void SetInt(string name, int value) => SetString(name, value.ToString(CultureInfo.InvariantCulture));
        public void SetFloat(string name, double value) => SetString(name, value.ToString("R", CultureInfo.InvariantCulture));
        /// <summary>Ghi một dòng vào Nhật ký (VisionMaster: ConsoleWrite).</summary>
        public void Log(string text) => Printer?.Invoke(text ?? "");

        // Tên hàm như SDK VisionMaster (trả 0 = thành công)
        public int GetGlobalVariableIntValue(string paramName, ref int paramValue) { paramValue = GetInt(paramName); return 0; }
        public int GetGlobalVariableFloatValue(string paramName, ref float paramValue) { paramValue = (float)GetFloat(paramName); return 0; }
        public int GetGlobalVariableStringValue(string paramName, ref string paramValue) { paramValue = GetString(paramName); return 0; }
        public int SetGlobalVariableIntValue(string paramName, int paramValue) { SetInt(paramName, paramValue); return 0; }
        public int SetGlobalVariableFloatValue(string paramName, float paramValue) { SetFloat(paramName, paramValue); return 0; }
        public int SetGlobalVariableStringValue(string paramName, string paramValue) { SetString(paramName, paramValue); return 0; }
        public void ConsoleWrite(string content) => Log(content);
    }
}

namespace VisionApp.Flow.Vm
{
    /// <summary>Biên dịch và chạy script toàn cục (C# 5, .NET Framework). Một phiên bản đã biên dịch giữ trạng thái giữa các lần Process().</summary>
    public sealed class GlobalScript
    {
        private Script.ScriptBase _inst;

        public string Source { get; private set; }
        public bool IsReady => _inst != null;

        /// <summary>Biên dịch; trả danh sách lỗi ("Dòng n: …"), rỗng = thành công.</summary>
        public static List<string> Compile(string source, out Script.ScriptBase instance)
        {
            instance = null;
            var errors = new List<string>();
            if (string.IsNullOrWhiteSpace(source)) { errors.Add("Script trống"); return errors; }
            using (var p = new CSharpCodeProvider())
            {
                var opt = new CompilerParameters { GenerateInMemory = true, GenerateExecutable = false, TreatWarningsAsErrors = false };
                foreach (var a in new[] { "System.dll", "System.Core.dll", typeof(Script.ScriptBase).Assembly.Location }) opt.ReferencedAssemblies.Add(a);
                var r = p.CompileAssemblyFromSource(opt, source);
                foreach (CompilerError e in r.Errors) if (!e.IsWarning) errors.Add($"Dòng {e.Line}: {e.ErrorText}");
                if (errors.Count > 0) return errors;
                var types = r.CompiledAssembly.GetTypes().Where(t => !t.IsAbstract && typeof(Script.ScriptBase).IsAssignableFrom(t)).ToList();
                if (types.Count == 0) { errors.Add("Không có lớp nào kế thừa ScriptBase"); return errors; }
                try { instance = (Script.ScriptBase)Activator.CreateInstance(types[0]); }
                catch (Exception ex) { errors.Add("Không tạo được lớp " + types[0].Name + ": " + (ex.InnerException ?? ex).Message); }
            }
            return errors;
        }

        /// <summary>Biên dịch rồi gọi Init(). Lỗi: giữ phiên bản cũ (nếu có) và trả danh sách lỗi.</summary>
        public List<string> Load(string source, Func<string, string> get, Action<string, string> set, Action<string> log)
        {
            var errors = Compile(source, out var inst);
            if (errors.Count > 0) return errors;
            inst.Getter = get; inst.Setter = set; inst.Printer = log;
            try { inst.Init(); }
            catch (Exception ex) { return new List<string> { "Init(): " + ex.Message }; }
            _inst = inst; Source = source;
            return errors;
        }

        public void Unload() { _inst = null; Source = null; }

        /// <summary>Gọi Process(); null nếu chưa nạp. Lỗi trong script trả về qua error.</summary>
        public bool? Process(out string error)
        {
            error = null;
            if (_inst == null) return null;
            try { return _inst.Process(); }
            catch (Exception ex) { error = ex.Message; return false; }
        }
    }
}
