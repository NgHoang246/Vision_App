#if HAS_VISIONPRO
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using Cognex.VisionPro;
using Cognex.VisionPro.Blob;
using Cognex.VisionPro.PMAlign;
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
    /// Thá»­ nghiá»‡m (khÃ´ng cháº¡y trong bá»™ test thÆ°á»ng): luá»“ng OK / NG cho áº£nh ImageOR6 "máº·t pháº³ng".
    /// Báº­t báº±ng biáº¿n mÃ´i trÆ°á»ng OR6_DIR = thÆ° má»¥c cÃ³ OK\, NG\, MIX\ ; OR6_OUT = thÆ° má»¥c ghi bÃ¡o cÃ¡o.
    /// Chá»‰ Ä‘á»c áº£nh gá»‘c.
    /// </summary>
    public class Or6Experiment
    {
        private readonly ITestOutputHelper _out;
        public Or6Experiment(ITestOutputHelper o) { _out = o; }

        private static CogImage8Grey Load(string path)
        {
            using (var bmp = new System.Drawing.Bitmap(path)) return new CogImage8Grey(bmp);
        }

        [Fact]
        public void Probe()
        {
            var root = Environment.GetEnvironmentVariable("OR6_DIR");
            var outDir = Environment.GetEnvironmentVariable("OR6_OUT");
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(outDir)) return;
            var only = Environment.GetEnvironmentVariable("OR6_ONLY");   // vd "NG_19,OK_13" Ä‘á»ƒ cháº¡y nhanh vÃ i áº£nh
            Directory.CreateDirectory(outDir);
            var toolDir = Path.Combine(outDir, "tools");
            var reg = NodeRegistry.CreateSimulated();
            var store = VisionProSetup.Register(reg, toolDir);
            var doc = new FlowDocument { CameraId = "L1", Name = "Máº·t pháº³ng OR6", ToolDir = Path.Combine(outDir, "flow_tools") };
            var b = new SampleFlows.Builder(reg, "L1", "Máº·t pháº³ng OR6");
            doc = b.Doc; doc.ToolDir = Path.Combine(outDir, "flow_tools");
            var cam = b.Node("camera", "Nguá»“n áº£nh", 40, 160);
            var pm = b.Node("patmax", "Khá»›p chi tiáº¿t", 300, 160);
            var hp = b.Node("morph", "Top-hat", 560, 160);
            var bl = b.Node("blob", "Váº¿t sÃ¡ng", 820, 160);
            b.Link(cam, "img", pm, "img"); b.Link(cam, "img", hp, "img"); b.Link(hp, "img", bl, "img");
            hp.Params["op"] = ImageTools.MorphTopWhite; hp.Params["w"] = hp.Params["h"] = Environment.GetEnvironmentVariable("OR6_K") ?? "81";
            bl.Params["maxCount"] = "1000000";
            bl.Params["polarity"] = "SÃ¡ng trÃªn ná»n tá»‘i"; bl.Params["thr"] = Environment.GetEnvironmentVariable("OR6_T") ?? "45"; bl.Params["minArea"] = "60";
            pm.Params["minScore"] = Environment.GetEnvironmentVariable("OR6_MIN") ?? "0.2"; pm.Params["angle"] = "180";

            // Train PatMax trÃªn má»™t áº£nh OK: vÃ¹ng bao cáº£ chi tiáº¿t
            var trainFile = Path.Combine(root, "OK", Environment.GetEnvironmentVariable("OR6_TRAIN") ?? "OK_9.bmp");
            var tImg = Load(trainFile);
            var pmt = store.Get<CogPMAlignTool>(doc, pm);
            var half = double.Parse(Environment.GetEnvironmentVariable("OR6_HALF") ?? "1880", System.Globalization.CultureInfo.InvariantCulture);
            pmt.Pattern.TrainImage = tImg;
            pmt.Pattern.TrainRegion = new CogRectangle { X = tImg.Width / 2.0 - half, Y = tImg.Height / 2.0 - half, Width = 2 * half, Height = 2 * half };
            pmt.Pattern.Origin.TranslationX = tImg.Width / 2.0; pmt.Pattern.Origin.TranslationY = tImg.Height / 2.0;
            pmt.Pattern.TrainAlgorithm = CogPMAlignTrainAlgorithmConstants.PatMax;
            var sw = Stopwatch.StartNew();
            pmt.Pattern.Train();
            _out.WriteLine($"train {pmt.Pattern.Trained} {sw.ElapsedMilliseconds} ms");
            pmt.RunParams.AcceptThreshold = 0.3;
            pmt.RunParams.ApproximateNumberToFind = 1;
            pmt.RunParams.ZoneAngle.Configuration = CogPMAlignZoneConstants.LowHigh;
            pmt.RunParams.ZoneAngle.Low = -Math.PI; pmt.RunParams.ZoneAngle.High = Math.PI;

            var blt = store.Get<CogBlobTool>(doc, bl);
            var seg = blt.RunParams.SegmentationParams;
            seg.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            seg.HardFixedThreshold = int.Parse(Environment.GetEnvironmentVariable("OR6_T") ?? "175");
            seg.Polarity = CogBlobSegmentationPolarityConstants.LightBlobs;
            blt.RunParams.ConnectivityMinPixels = 60;

            var engine = new FlowEngine(reg, SampleFlows.Globals());
            var files = new[] { "OK", "NG" }.SelectMany(d => Directory.GetFiles(Path.Combine(root, d), "*.bmp").Select(f => (Label: d, Path: f)))
                .Where(f => string.IsNullOrEmpty(only) || only.Split(',').Contains(Path.GetFileNameWithoutExtension(f.Path))).ToList();
            var lines = new List<string> { "label,file,score,tx,ty,rot,nblob,blobs(area:acirc:dist)" };
            var i = 0;
            foreach (var f in files)
            {
                var img = Load(f.Path);
                sw.Restart();
                var run = engine.RunToEnd(doc, new FrameInput(++i, img, img.Width, img.Height));
                var t = sw.ElapsedMilliseconds;
                var rp = run.Results[pm.Id];
                var score = rp.Outputs.TryGetValue("score", out var s) ? Convert.ToDouble(s) : 0;
                var pose = rp.Outputs.TryGetValue("pose", out var po) ? po as CogTransform2DLinear : null;
                double cx = pose?.TranslationX ?? img.Width / 2.0, cy = pose?.TranslationY ?? img.Height / 2.0;
                var rb = run.Results[bl.Id];
                var blobs = rb.Outputs.TryGetValue("blobs", out var bo) ? (List<CogBlobResult>)bo : new List<CogBlobResult>();
                var desc = blobs.Select(x => (A: x.Area, Ac: SafeAcirc(x), D: Math.Sqrt(Math.Pow(x.CenterOfMassX - cx, 2) + Math.Pow(x.CenterOfMassY - cy, 2))))
                    .OrderByDescending(x => x.A).Take(40)
                    .Select(x => string.Format(CultureInfo.InvariantCulture, "{0:0}:{1:0.00}:{2:0}", x.A, x.Ac, x.D));
                lines.Add(string.Format(CultureInfo.InvariantCulture, "{0},{1},{2:0.000},{3:0},{4:0},{5:0.0},{6},{7}", f.Label, Path.GetFileName(f.Path), score, cx, cy,
                    (pose?.Rotation ?? 0) * 180 / Math.PI, blobs.Count, string.Join(" ", desc)));
                _out.WriteLine($"{Path.GetFileName(f.Path)} score {score:0.000} [{rp.Status} {rp.Summary}] blobs {blobs.Count} {t} ms Â· {rb.Summary}");
            }
            File.WriteAllLines(Path.Combine(outDir, "probe.csv"), lines);
        }


        /// <summary>
        /// Dựng luồng thật (lưu thành recipe trong OR6_OUT\recipes) rồi chạy hết thư mục MIX bằng engine:
        /// Ảnh từ file (thư mục MIX) → Blob "Đếm lỗ bắt vít" (lỗ tối 8000–40000 px) → Điều kiện số lỗ ∈ [3; 6] → OK / NG.
        /// </summary>
        [Fact]
        public void BuildAndValidate()
        {
            var root = Environment.GetEnvironmentVariable("OR6_DIR");
            var outDir = Environment.GetEnvironmentVariable("OR6_OUT");
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(outDir)) return;
            const string recipe = "OR6_MatPhang", flowId = "L1";
            var storeRoot = Path.Combine(outDir, "recipes");
            if (Directory.Exists(Path.Combine(storeRoot, recipe))) Directory.Delete(Path.Combine(storeRoot, recipe), true);
            var fvs = new VisionApp.Flow.Versioning.FlowVersionStore(storeRoot);
            var reg = NodeRegistry.CreateSimulated();
            var store = VisionProSetup.Register(reg, Path.Combine(outDir, "tools_legacy"));
            var mix = Path.Combine(root, "MIX");

            var b = new SampleFlows.Builder(reg, flowId, "Mặt phẳng OR6");
            var doc = b.Doc; doc.ToolDir = fvs.ToolDir(recipe, flowId, null);
            var src = b.Node("imagefile", "Nguồn ảnh MIX", 60, 160);
            src.Params["src"] = ImageFileNode.SrcFolder; src.Params["path"] = mix;
            var holes = b.Node("blob", "Đếm lỗ bắt vít", 330, 160);
            holes.Params["polarity"] = "Tối trên nền sáng"; holes.Params["thr"] = "50"; holes.Params["minArea"] = "8000"; holes.Params["maxCount"] = "1000";
            var cond = b.Node("condition", "Đạt?", 600, 160);
            cond.Rules.Clear();
            cond.Rules.Add(new ConditionRule { Source = "A", Op = CompareOp.InRange, A = "2", B = "6" });
            // Học sâu: phát hiện bất thường bề mặt (PatchCore, train trên ảnh OK) — chỉ khi có file mô hình
            var modelPath = Environment.GetEnvironmentVariable("OR6_MODEL");
            var thresh = Environment.GetEnvironmentVariable("OR6_THRESH") ?? "3.54";
            FlowNode anom = null;
            if (!string.IsNullOrEmpty(modelPath))
            {
                OpenCvSetup.Register(reg);
                anom = b.Node("dlanom", "Bất thường bề mặt", 330, 300);
                anom.Params["model"] = modelPath; anom.Params["size"] = Environment.GetEnvironmentVariable("OR6_SIZE") ?? "1024"; anom.Params["thresh"] = thresh;
                cond.Rules.Add(new ConditionRule { Source = "B", Op = CompareOp.Less, A = thresh });
            }
            var ok = b.Node("result", "Kết quả OK", 870, 80);
            var ng = b.Node("result", "Kết quả NG", 870, 260); ng.Params["res"] = "NG";
            b.Link(src, "img", holes, "img"); b.Link(holes, "count", cond, "A");
            if (anom != null) { b.Link(src, "img", anom, "img"); b.Link(anom, "score", cond, "B"); }
            b.Link(cond, "t", ok, "run"); b.Link(cond, "f", ng, "run");

            // Lỗ bắt vít: 4 lỗ tròn tối ~12000–22000 px; lỗ giữa (~500000 px) và nền ngoài chi tiết bị loại theo diện tích
            var bt = store.Get<CogBlobTool>(doc, holes);
            var rp = bt.RunParams;
            rp.SegmentationParams.Mode = CogBlobSegmentationModeConstants.HardFixedThreshold;
            rp.SegmentationParams.HardFixedThreshold = 50;
            rp.SegmentationParams.Polarity = CogBlobSegmentationPolarityConstants.DarkBlobs;
            rp.ConnectivityMinPixels = 8000;
            rp.RunTimeMeasures.Add(new CogBlobMeasure
            {
                Measure = CogBlobMeasureConstants.Area, Mode = CogBlobMeasureModeConstants.Filter,
                FilterMode = CogBlobFilterModeConstants.IncludeBlobsInRange, FilterRangeLow = 8000, FilterRangeHigh = 40000,
            });
            rp.RunTimeMeasures.Add(new CogBlobMeasure
            {
                Measure = CogBlobMeasureConstants.Acircularity, Mode = CogBlobMeasureModeConstants.Filter,
                FilterMode = CogBlobFilterModeConstants.IncludeBlobsInRange, FilterRangeLow = 0, FilterRangeHigh = 1.6,
            });
            // Chỉ xét vành có 4 lỗ (cách tâm ảnh ~1150 px, loại lỗ xa ~1330 px); chi tiết luôn nằm giữa ảnh (lệch < 50 px)
            bt.Region = new CogCircularAnnulusSection { CenterX = 1921, CenterY = 1921, Radius = 950, RadialScale = 1560.0 / 950, AngleStart = 0, AngleSpan = 2 * Math.PI };
            store.Save(doc, holes);
            store.MarkMigrated(doc, holes);
            fvs.SaveDraft(recipe, flowId, doc);

            // Chạy như "Chạy liên tục": mỗi lần sang ảnh kế tiếp trong MIX
            var engine = new FlowEngine(reg, SampleFlows.Globals());
            var files = ImageFileNode.ListImages(mix);
            var rows = new List<string> { "file,label,verdict,holes,ms,anomaly,blobs" };
            int tp = 0, tn = 0, fp = 0, fn = 0;
            var wrong = new List<string>();
            var dummy = new FrameInput(0, null);
            for (var i = 0; i < files.Count; i++)
            {
                var sw = Stopwatch.StartNew();
                var run = engine.RunToEnd(doc, dummy);
                var name = Convert.ToString(run.Results[src.Id].Output("name"));
                var label = name.Contains("_NG_") ? "NG" : "OK";
                var verdict = run.Verdict == FlowVerdict.Ok ? "OK" : "NG";
                var cnt = run.Results[holes.Id].Output("count");
                var bl2 = run.Results[holes.Id].Output("blobs") as List<CogBlobResult>;
                var det = bl2 == null ? "" : string.Join(" ", bl2.Select(x => string.Format(CultureInfo.InvariantCulture, "{0:0}/{1:0.00}/{2:0}", x.Area, SafeAcirc(x), Math.Sqrt(Math.Pow(x.CenterOfMassX - 1921, 2) + Math.Pow(x.CenterOfMassY - 1921, 2)))));
                var an = anom == null ? "" : Convert.ToString(run.Results[anom.Id].Output("score"), CultureInfo.InvariantCulture);
                rows.Add($"{name},{label},{verdict},{cnt},{sw.ElapsedMilliseconds},{an},{det}");
                if (label == "NG" && verdict == "NG") tp++; else if (label == "OK" && verdict == "OK") tn++;
                else { if (label == "OK") fp++; else fn++; wrong.Add($"{name} → {verdict} (lỗ {cnt}, bất thường {an})"); }
            }
            File.WriteAllLines(Path.Combine(outDir, "mix_result.csv"), rows);
            _out.WriteLine($"MIX {files.Count} ảnh · OK đúng {tn} · NG bắt được {tp} · OK bị loại nhầm {fp} · NG lọt {fn}");
            foreach (var w in wrong) _out.WriteLine("  sai: " + w);
        }

        private static double SafeAcirc(CogBlobResult b) { try { return b.Acircularity; } catch { return -1; } }
    }
}
#endif
