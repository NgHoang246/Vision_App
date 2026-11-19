using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;

namespace VisionApp.UI.Demo
{
    /// <summary>
    /// Chạy thử dài (VISIONAPP_UI_TEST=soak): chạy liên tục mọi luồng, ghi RAM / handle / thời gian vòng / độ trễ giao diện ra CSV,
    /// tùy chọn bấm ngẫu nhiên trên giao diện trong lúc chạy. Để chạy qua đêm không cần người ngồi.
    ///   VISIONAPP_SOAK_MIN   thời gian chạy (phút, mặc định 30)
    ///   VISIONAPP_SOAK_EVERY chu kỳ ghi (giây, mặc định 60)
    ///   VISIONAPP_SOAK_UI    1 = bấm ngẫu nhiên (chọn module, mở / đóng hộp tham số, đổi tab, đổi luồng, thu / phóng cửa sổ, mở cửa sổ con)
    ///   VISIONAPP_SOAK_CSV   tệp kết quả (mặc định &lt;thư mục dữ liệu&gt;\soak.csv)
    /// </summary>
    public sealed partial class DemoApp
    {
        [DllImport("user32.dll")] private static extern int GetGuiResources(IntPtr hProcess, int flags);

        private static int EnvInt(string k, int d) => int.TryParse(Environment.GetEnvironmentVariable(k), out var v) && v > 0 ? v : d;

        private void Soak()
        {
            var minutes = EnvInt("VISIONAPP_SOAK_MIN", 30);
            var every = EnvInt("VISIONAPP_SOAK_EVERY", 60);
            var ui = Environment.GetEnvironmentVariable("VISIONAPP_SOAK_UI") == "1";
            // Chạy ngầm khi người dùng đang làm việc: cửa sổ ra ngoài màn hình (vẫn dựng / vẽ đầy đủ), chỉ đổi cỡ, không phóng to
            var quiet = Environment.GetEnvironmentVariable("VISIONAPP_SOAK_QUIET") == "1";
            if (quiet) { W.WindowState = WindowState.Normal; W.Width = 1600; W.Height = 900; W.Left = -6000; W.Top = 0; }
            var csv = Environment.GetEnvironmentVariable("VISIONAPP_SOAK_CSV") ?? AppServices.DataPath("soak.csv");
            Directory.CreateDirectory(Path.GetDirectoryName(csv));
            File.WriteAllText(csv, "time,min,cycles,ok,ng,cycle_ms,private_mb,managed_mb,gdi,user,handles,threads,ui_lag_max_ms,ui_lag_avg_ms,ui_actions,ui_errors,app_errors\n");
            var errLog = App.LogFile;
            long ErrCount() { try { return File.Exists(errLog) ? File.ReadLines(errLog).LongCount(l => l.StartsWith("[")) : 0; } catch { return -1; } }
            var err0 = ErrCount();

            // Độ trễ giao diện: hẹn 100 ms, đo lệch thực tế
            var sw = Stopwatch.StartNew(); double lagMax = 0, lagSum = 0; int lagN = 0; var lastTick = sw.Elapsed.TotalMilliseconds;
            var lag = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(100) };
            lag.Tick += (_, __) => { var now = sw.Elapsed.TotalMilliseconds; var d = Math.Max(0, now - lastTick - 100); lastTick = now; lagMax = Math.Max(lagMax, d); lagSum += d; lagN++; };
            lag.Start();

            // Bấm ngẫu nhiên
            var rnd = new Random(12345); int actions = 0, uiErrors = 0;
            DispatcherTimer act = null;
            if (ui)
            {
                act = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(300) };
                act.Tick += (_, __) =>
                {
                    try
                    {
                        actions++;
                        var nodes = Sol.F.Nodes;
                        switch (rnd.Next(10))
                        {
                            case 0: case 1: case 2: if (nodes.Count > 0) Select(nodes[rnd.Next(nodes.Count)]); break;
                            case 3: if (nodes.Count > 0) OpenPanel(nodes[rnd.Next(nodes.Count)]); break;
                            // Chạy lại module của hộp tham số ở luồng nền (như sau Train / Nạp / Xuất mô hình / đổi tham số), hoặc đóng hộp
                            case 4: if (_pnl != null) { if (rnd.Next(2) == 0) RealRerun(now: true); else ClosePanel(false); } break;
                            case 5: _imgTab = rnd.Next(2) == 0 ? "img" : "res"; UpdImgTab(); break;
                            case 6: _resTab = new[] { "cur", "hist", "help" }[rnd.Next(3)]; BuildResultsZone(); break;
                            case 7: if (Sol.Flows.Count > 1) SwitchFlow(rnd.Next(Sol.Flows.Count)); break;
                            case 8:
                                if (quiet) { W.Width = 1100 + rnd.Next(700); W.Height = 680 + rnd.Next(300); }
                                else if (W.WindowState == WindowState.Maximized) W.WindowState = WindowState.Normal;
                                else if (rnd.Next(3) == 0) W.WindowState = WindowState.Maximized;
                                else { W.Width = 1100 + rnd.Next(700); W.Height = 680 + rnd.Next(300); }
                                break;
                            case 9: if (_wins.Count > 0) CloseTopWin(); else if (rnd.Next(2) == 0) CommWin(); else GvarWin(); break;
                        }
                    }
                    catch (Exception ex) { uiErrors++; App.Log(ex); }
                };
                act.Start();
            }

            var proc = Process.GetCurrentProcess();
            int lastCycle = Cycle; var lastT = sw.Elapsed.TotalSeconds; var start = DateTime.Now;
            void Sample()
            {
                proc.Refresh();
                var t = sw.Elapsed.TotalSeconds; var dc = Cycle - lastCycle;
                var cycleMs = dc > 0 ? (t - lastT) * 1000 / dc : 0;
                lastCycle = Cycle; lastT = t;
                var ci = CultureInfo.InvariantCulture;
                var line = string.Join(",", DateTime.Now.ToString("HH:mm:ss"), ((DateTime.Now - start).TotalMinutes).ToString("0.0", ci), Cycle, OkCount, NgCount,
                    cycleMs.ToString("0", ci), (proc.PrivateMemorySize64 / 1048576.0).ToString("0", ci), (GC.GetTotalMemory(false) / 1048576.0).ToString("0", ci),
                    GetGuiResources(proc.Handle, 0), GetGuiResources(proc.Handle, 1), proc.HandleCount, proc.Threads.Count,
                    lagMax.ToString("0", ci), (lagN > 0 ? lagSum / lagN : 0).ToString("0.0", ci), actions, uiErrors, ErrCount() - err0);
                File.AppendAllText(csv, line + "\n");
                lagMax = 0; lagSum = 0; lagN = 0;
            }

            var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(every) };
            tick.Tick += (_, __) =>
            {
                Sample();
                if ((DateTime.Now - start).TotalMinutes < minutes) return;
                tick.Stop(); lag.Stop(); act?.Stop(); StopRun();
                File.AppendAllText(csv, "# XONG\n");
                Log("SOAK XONG", true);
                if (Environment.GetEnvironmentVariable("VISIONAPP_SOAK_EXIT") == "1")
                    W.Dispatcher.BeginInvoke(new Action(() => Environment.Exit(0)), DispatcherPriority.ApplicationIdle);
            };
            Sample();
            tick.Start();
            RunLoop(Sol.Flows.Where(f => f.Enabled).ToList());
        }
    }
}
