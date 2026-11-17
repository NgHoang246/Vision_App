#if HAS_VISIONPRO
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Cognex.VisionPro;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.OpenCv;
using VisionApp.Flow.Samples;
using VisionApp.Flow.VisionPro;
using Xunit;
using Xunit.Abstractions;

namespace VisionApp.Flow.Tests
{
    /// <summary>
    /// Chạy thử mọi loại module (VisionPro, OpenCV, trong app) với tham số mặc định trên ảnh tổng hợp: không module nào được
    /// ném ngoại lệ ra ngoài; in bảng trạng thái để xem module nào báo lỗi và vì sao.
    /// </summary>
    public class AllToolsSmokeTests
    {
        private readonly ITestOutputHelper _out;
        public AllToolsSmokeTests(ITestOutputHelper o) { _out = o; }

        // Có tác dụng ra ngoài (ghi tệp, mạng, cổng COM, camera) — không chạy trong test
        private static readonly HashSet<string> Skip = new HashSet<string> { "camera", "imagefile", "saveimg", "savetext", "publish", "light", "camio", "plcwrite", "multi", "send" };

        private static Bitmap Scene()
        {
            var bmp = new Bitmap(640, 480, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(40, 40, 40));
                g.FillRectangle(new SolidBrush(Color.FromArgb(210, 200, 60)), 160, 140, 320, 200);
                g.FillEllipse(new SolidBrush(Color.FromArgb(30, 30, 30)), 280, 200, 80, 80);
                g.DrawString("LOT 26", new Font("Arial", 28, FontStyle.Bold), Brushes.White, 200, 380);
            }
            return bmp;
        }

        private static object Input(PortSpec p, ICogImage grey, ICogImage color)
        {
            var l = p.Label.ToLowerInvariant();
            switch (p.Type)
            {
                case PortType.Image: return l.Contains("màu") ? color : grey;
                case PortType.Pose: return new CogTransform2DLinear { TranslationX = 320, TranslationY = 240 };
                case PortType.Geometry:
                    return l.Contains("tròn") ? (object)new CircleG(320, 240, 40) : l.Contains("đường") ? (object)new LineG(320, 240, 0.3) : new PointG(320, 240);
                case PortType.Number: return 5.0;
                case PortType.Bool: return true;
                case PortType.String: case PortType.Value: return "OK";
                case PortType.List: return new List<object> { new PointG(100, 100), new PointG(200, 100), new PointG(100, 200) };
                case PortType.Calib: return new CalibG();
                default: return null;
            }
        }

        [Fact]
        public void EveryTool_RunsWithDefaults_WithoutThrowing()
        {
            var dir = Path.Combine(Path.GetTempPath(), "va-smoke-" + Guid.NewGuid().ToString("N"));
            try
            {
                var reg = NodeRegistry.CreateSimulated();
                VisionProSetup.Register(reg, dir);
                OpenCvSetup.Register(reg);
                CogImage8Grey grey; CogImage24PlanarColor color;
                using (var b = Scene()) { color = new CogImage24PlanarColor(b); grey = Cognex.VisionPro.CogImageConvert.GetIntensityImage(color, 0, 0, 640, 480); }
                var doc = new FlowDocument { CameraId = "SMOKE", ToolDir = Path.Combine(dir, "tools") };
                var crashes = new List<string>(); var rows = new List<string>();
                foreach (var t in reg.All.Where(t => !Skip.Contains(t.Key) && !t.Key.StartsWith("vm:")))
                {
                    var node = SampleFlows.NewNode(reg, t.Key, "n_" + t.Key, 0, 0);
                    doc.Nodes.Add(node);
                    var ins = new Dictionary<string, object>();
                    foreach (var p in t.Inputs.Where(p => p.Type != PortType.Flow && p.Type != PortType.Region)) { var v = Input(p, grey, color); if (v != null) ins[p.Id] = v; }
                    for (var pass = 1; pass <= 2; pass++)
                    {
                        try
                        {
                            var ctx = new NodeContext(doc, node, new FrameInput(1, grey), ins,
                                k => node.Params.TryGetValue(k, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == k)?.Default) { Global = _ => "1", SetGlobal = (_, __) => true };
                            var r = t.Execute(ctx);
                            if (pass == 2) rows.Add($"{t.Category,-14} {t.Key,-12} {r.Status,-8} {(r.Summary ?? "").Replace("\n", " ")}");
                        }
                        catch (Exception ex) { crashes.Add($"{t.Key} (lần {pass}): {ex.GetType().Name}: {ex.Message}"); break; }
                    }
                }
                foreach (var r in rows) _out.WriteLine(r);
                File.WriteAllLines(Path.Combine(Path.GetTempPath(), "va-smoke-report.txt"), rows.Concat(new[] { "--- NGOẠI LỆ ---" }).Concat(crashes));
                Assert.True(crashes.Count == 0, "Module ném ngoại lệ:\n" + string.Join("\n", crashes));
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }
    }
}
#endif
