using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace VisionApp.UI.Services
{
    /// <summary>
    /// Tự khởi động backend trên máy này khi mở app: địa chỉ máy chủ là 127.0.0.1 / localhost mà chưa có gì nghe ở cổng đó
    /// → chạy <c>backend/.venv/Scripts/python.exe -m visionapp all --port N</c> (giống task "backend: run"), ẩn cửa sổ,
    /// log ghi vào <c>&lt;dữ liệu app&gt;/backend.log</c>. Đóng app thì tắt backend do chính app mở (backend chạy sẵn từ trước không đụng tới).
    /// Tắt tính năng: VISIONAPP_BACKEND_AUTOSTART=0. Thư mục backend: VISIONAPP_BACKEND_DIR, mặc định tìm ngược lên từ thư mục exe.
    /// </summary>
    public static class BackendLauncher
    {
        private static Process _proc;
        private static Task _starting = Task.CompletedTask;
        private static StreamWriter _log;

        /// <summary>Trạng thái cho nhật ký / tooltip.</summary>
        public static string Status { get; private set; } = "";

        public static void EnsureRunning(string serverUrl, Action<string, string> log)
        {
            if (Environment.GetEnvironmentVariable("VISIONAPP_BACKEND_AUTOSTART") == "0") return;
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var uri) || !uri.IsLoopback) return; // máy chủ ở máy khác: không tự chạy
            _starting = Task.Run(() =>
            {
                try { Start(uri, log); }
                catch (Exception ex) { Status = "Không tự chạy được backend: " + ex.Message; log?.Invoke("err", Status); }
            });
        }

        /// <summary>Chờ backend do app tự chạy sẵn sàng (đăng nhập ngay khi vừa mở app) — tối đa <paramref name="ms"/>.</summary>
        public static Task WaitReadyAsync(int ms = 20000) => Task.WhenAny(_starting, Task.Delay(ms));

        private static bool PortOpen(string host, int port)
        {
            try
            {
                using (var c = new TcpClient())
                {
                    var ar = c.BeginConnect(host, port, null, null);
                    return ar.AsyncWaitHandle.WaitOne(500) && c.Connected;
                }
            }
            catch { return false; }
        }

        /// <summary>Thư mục backend có .venv: VISIONAPP_BACKEND_DIR hoặc tìm "backend" ở các thư mục cha của exe.</summary>
        public static string FindBackendDir()
        {
            var env = Environment.GetEnvironmentVariable("VISIONAPP_BACKEND_DIR");
            if (!string.IsNullOrWhiteSpace(env)) return Python(env.Trim()) != null ? env.Trim() : null;
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (var i = 0; i < 9 && d != null; i++, d = d.Parent)
            {
                var b = Path.Combine(d.FullName, "backend");
                if (Python(b) != null) return b;
            }
            return null;
        }

        private static string Python(string backendDir)
        {
            var p = Path.Combine(backendDir, ".venv", "Scripts", "python.exe");
            return File.Exists(p) ? p : null;
        }

        private static void Start(Uri uri, Action<string, string> log)
        {
            var host = uri.Host == "localhost" ? "127.0.0.1" : uri.Host;
            if (PortOpen(host, uri.Port)) { Status = $"Backend đang chạy tại {uri}"; return; }
            var dir = FindBackendDir();
            if (dir == null)
            {
                Status = $"Không thấy backend ở {uri} và không tìm được thư mục backend (.venv) để tự chạy — chạy task \"backend: run\" hoặc đặt VISIONAPP_BACKEND_DIR";
                log?.Invoke("warn", Status);
                return;
            }
            var logPath = AppServices.DataPath("backend.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            _log = new StreamWriter(logPath, append: true) { AutoFlush = true };
            _log.WriteLine($"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss} app tự chạy backend: {dir} cổng {uri.Port}");
            var psi = new ProcessStartInfo(Python(dir), $"-m visionapp all --host {host} --port {uri.Port}")
            {
                WorkingDirectory = dir, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
            };
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) Write(e.Data); };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) Write(e.Data); };
            p.Exited += (_, __) => { Write($"==== backend thoát (mã {SafeExit(p)})"); };
            p.Start();
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            _proc = p;
            log?.Invoke("info", $"Tự chạy backend tại {uri} (log: {logPath})");
            for (var i = 0; i < 60 && !p.HasExited; i++)
            {
                if (PortOpen(host, uri.Port)) { Status = $"Backend đã chạy tại {uri}"; log?.Invoke("info", Status); return; }
                Thread.Sleep(500);
            }
            Status = p.HasExited ? $"Backend tự chạy bị thoát ngay — xem {logPath}" : $"Backend chưa trả lời sau 30 s — xem {logPath}";
            log?.Invoke("err", Status);
        }

        private static int SafeExit(Process p) { try { return p.ExitCode; } catch { return -1; } }

        private static void Write(string line)
        {
            try { lock (typeof(BackendLauncher)) _log?.WriteLine(line); } catch { }
        }

        /// <summary>Đóng app: tắt backend do app mở (backend chạy sẵn từ trước không bị tắt).</summary>
        public static void Stop()
        {
            var p = _proc; _proc = null;
            if (p == null) return;
            try { if (!p.HasExited) { p.Kill(); p.WaitForExit(3000); } } catch { }
            try { _log?.Dispose(); } catch { }
            _log = null;
        }
    }
}
