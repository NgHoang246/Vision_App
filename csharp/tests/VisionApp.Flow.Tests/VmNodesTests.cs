using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Module chạy trong app của giao diện VisionMaster (VmNodes.cs): hình học, tính toán, hiệu chuẩn, logic, giao tiếp.</summary>
    public class VmNodesTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();

        /// <summary>Chạy một module với đầu vào cho sẵn và tham số.</summary>
        private NodeResult Run(string type, Dictionary<string, object> inputs, Dictionary<string, string> p = null, Func<string, string> global = null)
        {
            var doc = new FlowDocument { CameraId = "L1" };
            var node = SampleFlows.NewNode(_reg, type, "n1", 0, 0);
            foreach (var kv in p ?? new Dictionary<string, string>()) node.Params[kv.Key] = kv.Value;
            doc.Nodes.Add(node);
            var t = _reg.Get(type);
            var ctx = new NodeContext(doc, node, SimulatedImages.Frame(1), inputs,
                id => node.Params.TryGetValue(id, out var v) ? v : t.Params.FirstOrDefault(x => x.Id == id)?.Default)
            { Global = global ?? (_ => null) };
            return t.Execute(ctx);
        }

        private static Dictionary<string, object> In(params (string, object)[] kv) => kv.ToDictionary(x => x.Item1, x => x.Item2);

        [Fact]
        public void CircleFit_RecoversCircle()
        {
            var pts = Enumerable.Range(0, 5).Select(i => (object)new PointG(300 + 50 * Math.Cos(i * 1.2), 200 + 50 * Math.Sin(i * 1.2))).ToArray();
            var r = Run("circlefit", In(("p1", pts[0]), ("p2", pts[1]), ("p3", pts[2]), ("p4", pts[3]), ("p5", pts[4])));
            Assert.Equal(NodeStatus.Ok, r.Status);
            Assert.Equal(300, (double)r.Output("cx"), 3);
            Assert.Equal(200, (double)r.Output("cy"), 3);
            Assert.Equal(50, (double)r.Output("r"), 3);
            Assert.Equal(NodeStatus.Error, Run("circlefit", In(("p1", new PointG(0, 0)), ("p2", new PointG(1, 1)), ("p3", new PointG(2, 2)))).Status);
        }

        [Fact]
        public void LineFit_And_Intersect()
        {
            var r = Run("linefit", In(("p1", new PointG(0, 0)), ("p2", new PointG(10, 10)), ("p3", new PointG(20, 20))));
            Assert.Equal(45, (double)r.Output("ang"), 6);
            var a = new LineG(0, 0, 0); var b = new LineG(5, -3, Math.PI / 2);
            var x = Run("edgex", In(("a", a), ("b", b)));
            Assert.Equal(5, (double)x.Output("x"), 6);
            Assert.Equal(0, (double)x.Output("y"), 6);
            Assert.Equal(90, (double)x.Output("ang"), 6);
            Assert.Equal(NodeStatus.Ng, Run("edgex", In(("a", a), ("b", new LineG(0, 5, 0)))).Status); // song song
        }

        [Fact]
        public void CalibNPoint_FitsAffine_AndConvertsPoints()
        {
            // pixel → mm: 0.05 mm/px, gốc lệch (10; 20)
            var cal = Run("caln", In(), new Dictionary<string, string> { ["pairs"] = "0,0,10,20; 1000,0,60,20; 0,1000,10,70; 1000,1000,60,70" });
            Assert.Equal(NodeStatus.Ok, cal.Status);
            Assert.Equal(0.05, (double)cal.Output("scale"), 6);
            var c = (CalibG)cal.Output("cal");
            var conv = Run("coord", In(("geo", new CircleG(500, 500, 100)), ("cal", c)));
            Assert.Equal(35, (double)conv.Output("x"), 6);
            Assert.Equal(45, (double)conv.Output("y"), 6);
            Assert.Equal(5, (double)conv.Output("r"), 6);
            var back = Run("coord", In(("geo", new PointG(35, 45)), ("cal", c)), new Dictionary<string, string> { ["dir"] = CoordConvertNode.ToPixel });
            Assert.Equal(500, (double)back.Output("x"), 6);
            Assert.Equal(12.5, (double)Run("scale", In(("val", 250.0), ("cal", c))).Output("out"), 6);

            // Lưu / nạp file .calib
            var path = Path.Combine(Path.GetTempPath(), "va-" + Guid.NewGuid().ToString("N") + ".calib");
            try
            {
                c.Save(path);
                var load = Run("loadcal", In(), new Dictionary<string, string> { ["path"] = path });
                Assert.Equal(0.05, (double)load.Output("scale"), 6);
            }
            finally { File.Delete(path); }
            Assert.Equal(NodeStatus.Error, Run("caln", In(), new Dictionary<string, string> { ["pairs"] = "0,0,0,0; 1,1,1,1; 2,2,2,2" }).Status); // thẳng hàng
        }

        [Fact]
        public void Align_ComputesOffset_AndTolerance()
        {
            var r = Run("align", In(("pose", new Pose { X = 105, Y = 98, AngleDeg = 2 })),
                new Dictionary<string, string> { ["refX"] = "100", ["refY"] = "100", ["refA"] = "0", ["tolXY"] = "3" });
            Assert.Equal(5, (double)r.Output("dx"), 6);
            Assert.Equal(-2, (double)r.Output("dy"), 6);
            Assert.Equal(2, (double)r.Output("da"), 6);
            Assert.Equal(NodeStatus.Ng, r.Status); // lệch 5.39 > 3
        }

        [Fact]
        public void Logic_Format_Script()
        {
            Assert.Equal(NodeStatus.Ng, Run("logicop", In(("a", true), ("b", false))).Status);
            Assert.True((bool)Run("logicop", In(("a", true), ("b", false)), new Dictionary<string, string> { ["op"] = "OR" }).Output("out"));

            var f = Run("format", In(("a", 12.3456), ("b", "QR1")), new Dictionary<string, string> { ["fmt"] = "{a:0.00};{b};{Var.Ma}" }, n => n == "Ma" ? "X9" : null);
            Assert.Equal("12.35;QR1;X9", f.Output("text"));

            var s = Run("script", In(("a", 3.0), ("b", 4.0)), new Dictionary<string, string> { ["code"] = "h = sqrt(a*a + b*b)\ny1 = h\nok = y1 > 10" });
            Assert.Equal(5, (double)s.Output("y1"), 6);
            Assert.Equal(NodeStatus.Ng, s.Status);
            Assert.Equal(NodeStatus.Error, Run("script", In(), new Dictionary<string, string> { ["code"] = "y1 == 3" }).Status);
        }

        [Fact]
        public void Parse_And_Assemble_RoundTrip()
        {
            var a = Run("assemble", In(("a", "OK"), ("b", 12.5)), new Dictionary<string, string> { ["prefix"] = "@", ["sep"] = ",", ["suffix"] = "#", ["check"] = "Không" });
            Assert.Equal("@OK,12.5#", a.Output("text"));
            var p = Run("parse", In(("text", "@OK,12.5#")), new Dictionary<string, string> { ["sep"] = ",", ["prefix"] = "@", ["suffix"] = "#" });
            Assert.Equal("OK", p.Output("f1"));
            Assert.Equal(12.5, (double)p.Output("n2"), 6);
            Assert.Equal(2.0, p.Output("count"));
        }

        [Fact]
        public void Send_And_SaveText_OnlyActInProduction()
        {
            var old = PlcHooks.Write;
            try
            {
                PlcHooks.Write = null;
                var s = Run("send", In(("a", "OK")), new Dictionary<string, string> { ["host"] = "127.0.0.1", ["port"] = "1" });
                Assert.Equal(NodeStatus.Ok, s.Status);
                Assert.False((bool)s.Output("sent"));
                var dir = Path.Combine(Path.GetTempPath(), "va-txt-" + Guid.NewGuid().ToString("N"));
                Run("savetext", In(("a", 1.0)), new Dictionary<string, string> { ["folder"] = dir });
                Assert.False(Directory.Exists(dir));
                PlcHooks.Write = (_, __) => { };
                Run("savetext", In(("a", 1.0)), new Dictionary<string, string> { ["folder"] = dir });
                Assert.Single(Directory.GetFiles(dir));
                Directory.Delete(dir, true);
            }
            finally { PlcHooks.Write = old; }
        }

        [Fact]
        public void RotCenter_And_DataSet_Accumulate()
        {
            RotCenterNode.Reset(); DataSetNode.Reset();
            NodeResult r = null;
            foreach (var deg in new[] { 0, 30, 60 })
                r = Run("rotc", In(("pt", new PointG(500 + 100 * Math.Cos(deg * Math.PI / 180), 400 + 100 * Math.Sin(deg * Math.PI / 180)))));
            Assert.True((bool)r.Output("done"));
            Assert.Equal(500, (double)r.Output("cx"), 3);
            Assert.Equal(400, (double)r.Output("cy"), 3);

            NodeResult d = null;
            foreach (var v in new[] { 1.0, 2.0, 3.0 }) d = Run("dataset", In(("val", v)), new Dictionary<string, string> { ["size"] = "2" });
            Assert.Equal(2.0, d.Output("n"));
            Assert.Equal(2.5, (double)d.Output("mean"), 6);
        }

        [Fact]
        public void EveryCatalogKey_HasEngineOrIsDocumentedPlaceholder()
        {
            foreach (var k in new[] { "circlefit", "linefit", "geogen", "edgex", "align", "rotc", "coord", "scale", "caln", "loadcal", "cammap",
                                      "logicop", "format", "script", "group", "timer", "dataset", "savetext", "parse", "assemble", "send" })
                Assert.True(_reg.TryGet(k, out _), k);
        }
    }
}
