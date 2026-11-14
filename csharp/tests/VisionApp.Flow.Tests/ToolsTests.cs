using System;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using Xunit;

namespace VisionApp.Flow.Tests
{
    public class ToolsTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private FlowEngine Engine() => new FlowEngine(_reg, SampleFlows.Globals());

        [Theory]
        [InlineData("1 + 2 * 3", 7)]
        [InlineData("(1 + 2) * 3", 9)]
        [InlineData("2 ^ 3 ^ 2", 512)]
        [InlineData("-a + b", 1)]
        [InlineData("max(a, b, 10) - min(a, b)", 8)]
        [InlineData("clamp(a * 10, 0, 15)", 15)]
        [InlineData("abs(a - b) <= 1", 1)]
        [InlineData("round(1.23456, 2)", 1.23)]
        [InlineData("Var.X * 1.5", 60)]
        public void Expression_Evaluates(string expr, double expected)
        {
            double? Var(string n) => n == "a" ? 2 : n == "b" ? 3 : n == "Var.X" ? 40 : (double?)null;
            Assert.Equal(expected, Expression.Evaluate(expr, Var), 6);
        }

        [Theory]
        [InlineData("1 +")]
        [InlineData("foo")]
        [InlineData("1 / 0")]
        [InlineData("sqrt(1, 2)")]
        [InlineData("(1 + 2")]
        [InlineData("system(1)")]
        public void Expression_RejectsBadInput(string expr) =>
            Assert.ThrowsAny<Exception>(() => Expression.Evaluate(expr, _ => null));

        [Fact]
        public void Registry_HasAllPlannedTools()
        {
            var keys = _reg.All.Select(t => t.Key).ToList();
            foreach (var k in new[] { "camera", "convert", "filter", "patmax", "fixture", "findline", "findcircle", "caliper", "distpp", "distpl", "angle",
                                      "blob", "histogram", "idtool", "ocr", "condition", "switch", "expr", "var", "result", "publish", "saveimg", "log", "toolblock", "limit" })
                Assert.Contains(k, keys);
            // Thư viện sắp theo nhóm
            Assert.Equal("Nguồn ảnh", _reg.All.First().Category);
        }

        private static FlowNode N(SampleFlows.Builder b, string type, string name) => b.Node(type, name, 0, 0);

        [Fact]
        public void Measurement_HoleToEdgeDistance_AndAngle()
        {
            var b = new SampleFlows.Builder(_reg, "CAM9", "đo");
            var cam = N(b, "camera", "Ảnh");
            var line = N(b, "findline", "Cạnh trên");
            var circ = N(b, "findcircle", "Lỗ");
            var dist = N(b, "distpl", "Tâm lỗ → cạnh");
            var ang = N(b, "angle", "Góc");
            var line2 = N(b, "findline", "Cạnh trên 2");
            b.Link(cam, "img", line, "img"); b.Link(cam, "img", circ, "img"); b.Link(cam, "img", line2, "img");
            b.Link(circ, "circle", dist, "a"); b.Link(line, "line", dist, "b");
            b.Link(line, "line", ang, "a"); b.Link(line2, "line", ang, "b");
            var good = Enumerable.Range(1, 100).First(i => SimulatedImages.Part(i).Found);
            var run = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(good));

            // Lỗ ở giữa chiều cao (450 px) cách cạnh trên ≈ 450 px
            var d = (double)run.Results[dist.Id].Output("d");
            Assert.InRange(d, 440, 460);
            Assert.InRange((double)run.Results[ang.Id].Output("ang"), 0, 0.5);
            Assert.InRange((double)run.Results[circ.Id].Output("r"), 2.0, 2.1); // 0.17 × 900 px × 0.01333 mm/px
        }

        [Fact]
        public void Switch_RoutesByCode()
        {
            var b = new SampleFlows.Builder(_reg, "CAM2", "mã");
            var cam = N(b, "camera", "Ảnh");
            var id = N(b, "idtool", "Đọc mã");
            var sw = N(b, "switch", "Theo sản phẩm");
            var r1 = N(b, "result", "OK ABC-01");
            var r2 = N(b, "result", "OK ABC-02");
            var rx = N(b, "result", "NG lạ"); rx.Params["res"] = "NG";
            b.Link(cam, "img", id, "img"); b.Link(id, "code", sw, "val");
            b.Link(sw, "c1", r1, "run"); b.Link(sw, "c2", r2, "run"); b.Link(sw, "d", rx, "run");
            Assert.True(FlowValidator.Validate(b.Doc, _reg).IsValid);

            var i = Enumerable.Range(1, 200).First(k => Engine().RunToEnd(b.Doc, SimulatedImages.Frame(k)).Results[id.Id].Status == NodeStatus.Ok);
            var run = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(i));
            Assert.Equal(NodeStatus.Ok, run.Results[r1.Id].Status);
            Assert.Equal(NodeStatus.Skipped, run.Results[r2.Id].Status);
            Assert.Equal(FlowVerdict.Ok, run.Verdict);

            // Bỏ nhánh "khác" → validator báo
            b.Doc.Links.RemoveAll(l => l.FromNode == sw.Id && l.FromPort == "d");
            Assert.Contains(FlowValidator.Validate(b.Doc, _reg).Errors, e => e.Contains("khác"));
        }

        [Fact]
        public void ExpressionAndVariableNodes()
        {
            var b = new SampleFlows.Builder(_reg, "CAM3", "bt");
            var cam = N(b, "camera", "Ảnh");
            var cal = N(b, "caliper", "Đo rộng");
            var v = N(b, "var", "Ngưỡng"); v.Params["name"] = "NguongXuoc";
            var ex = N(b, "expr", "Sai lệch"); ex.Params["expr"] = "abs(a - 12) * 1000 + b * 0 + Var.DungSaiRong";
            b.Link(cam, "img", cal, "img"); b.Link(cal, "width", ex, "a"); b.Link(v, "v", ex, "b");
            var run = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(12));
            Assert.Equal(40.0, run.Results[v.Id].Output("v"));
            Assert.Equal(20.1, (double)run.Results[ex.Id].Output("y"), 3); // |12.02 − 12| × 1000 + 0.1

            ex.Params["expr"] = "a +* 2";
            Assert.Equal(NodeStatus.Error, Engine().RunToEnd(b.Doc, SimulatedImages.Frame(12)).Results[ex.Id].Status);
            v.Params["name"] = "KhongCo";
            Assert.Equal(NodeStatus.Error, Engine().RunToEnd(b.Doc, SimulatedImages.Frame(12)).Results[v.Id].Status);
        }

        [Fact]
        public void ParamBinding_ExpressionUsesFullEvaluator()
        {
            var d = SampleFlows.Cam3(_reg);
            var blob = d.Nodes.Single(n => n.Type == "blob");
            blob.Bindings["thr"] = new ParamBinding { Kind = BindingKind.Expression, Expression = "max(Var.NguongXuoc, 20) + 5" };
            Assert.Equal(45.0, Engine().ResolveParam(blob, "thr", null));
        }
    
        [Fact]
        public void LimitNode_ChecksEachConnectedValue()
        {
            var b = new SampleFlows.Builder(_reg, "CAM3", "gh");
            var cam = N(b, "camera", "Ảnh");
            var cal = N(b, "caliper", "Đo rộng");
            var blob = N(b, "blob", "Xước");
            var lim = N(b, "limit", "Giới hạn");
            lim.Params["minA"] = "11.9"; lim.Params["maxA"] = "12.1";
            lim.Params["minB"] = "0"; lim.Params["maxB"] = "0";
            b.Link(cam, "img", cal, "img"); b.Link(cam, "img", blob, "img");
            b.Link(cal, "width", lim, "a"); b.Link(blob, "count", lim, "b");
            var good = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1));
            var widthOk = Math.Abs((double)good.Results[cal.Id].Output("width") - 12) <= 0.1;
            var blobs = (double)good.Results[blob.Id].Output("count");
            var r = good.Results[lim.Id];
            Assert.Equal(widthOk && blobs == 0, (bool)r.Output("ok"));
            Assert.Equal(2, r.Details.Count);

            lim.Params["maxA"] = "11"; // max < min → lỗi cấu hình
            Assert.Equal(NodeStatus.Error, Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1)).Results[lim.Id].Status);
            lim.Params["minA"] = "0"; lim.Params["maxA"] = "1"; // chắc chắn ngoài
            var bad = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1)).Results[lim.Id];
            Assert.Equal(NodeStatus.Ng, bad.Status);
            Assert.True((double)bad.Output("ngCount") >= 1);
            Assert.True((double)bad.Output("margin") < 0);
        }

        [Theory]
        [InlineData(SimToolBlockNode.JudgeBoth, true, true, true)]
        [InlineData(SimToolBlockNode.JudgeBoth, true, false, false)]
        [InlineData(SimToolBlockNode.JudgeBoth, false, true, false)]
        [InlineData(SimToolBlockNode.JudgeBoth, true, null, true)]
        [InlineData(SimToolBlockNode.JudgeStatus, true, false, true)]
        [InlineData(SimToolBlockNode.JudgeBool, false, true, true)]
        [InlineData(SimToolBlockNode.JudgeBool, true, false, false)]
        public void ToolBlock_JudgeModes(string mode, bool runOk, bool? passOut, bool expected) =>
            Assert.Equal(expected, SimToolBlockNode.Judge(mode, runOk, passOut));

        [Fact]
        public void ToolBlock_ExposesValuesAndRecipe()
        {
            var b = new SampleFlows.Builder(_reg, "CAM3", "tb");
            var cam = N(b, "camera", "Ảnh");
            var tb = N(b, "toolblock", "TB");
            b.Link(cam, "img", tb, "img");
            var engine = Engine(); engine.Recipe = "ABC-01";
            var r = engine.RunToEnd(b.Doc, SimulatedImages.Frame(3)).Results[tb.Id];
            Assert.NotNull(r.Output("score")); Assert.NotNull(r.Output("v4"));
            Assert.Equal("ABC-01", r.Output("text"));
        }
}
}
