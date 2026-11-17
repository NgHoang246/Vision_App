using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Devices;
using VisionApp.Flow.Vm;
using Xunit;

namespace VisionApp.Flow.Tests
{
    // Cửa sổ hệ thống theo hướng dẫn VisionMaster / DobotVisionStudio: biến toàn cục (nhập / xuất), script toàn cục, bộ điều khiển đèn.
    public class GlobalToolsTests
    {
        [Fact]
        public void GlobalCsv_RoundTrip_KeepsCommasQuotesAndOrder()
        {
            var rows = new[]
            {
                new GlobalVarRow { Name = "KetQua", Type = "int", Value = "1", Remark = "1 = OK, 0 = NG" },
                new GlobalVarRow { Name = "Chuoi", Type = "string", Value = "a,\"b\"", Remark = "" },
                new GlobalVarRow { Name = "KhoangCach", Type = "float", Value = "15.02", Remark = "mm" },
            };
            var back = GlobalCsv.Read("﻿" + GlobalCsv.Write(rows));
            Assert.Equal(rows.Select(r => r.Name), back.Select(r => r.Name));
            Assert.Equal("a,\"b\"", back[1].Value);
            Assert.Equal("1 = OK, 0 = NG", back[0].Remark);
        }

        [Theory]
        [InlineData("Tên,Kiểu\n,int", "thiếu tên")]
        [InlineData("a,double,1", "không hợp lệ")]
        [InlineData("a,int,1\na,int,2", "trùng tên")]
        public void GlobalCsv_RejectsBadRows(string csv, string msg)
        {
            var ex = Assert.Throws<System.FormatException>(() => GlobalCsv.Read(csv));
            Assert.Contains(msg, ex.Message);
        }

        private static (GlobalScript S, Dictionary<string, string> Vars, List<string> Log) Host(string src)
        {
            var vars = new Dictionary<string, string> { ["KhoangCach"] = "15.3", ["Dem"] = "0" };
            var log = new List<string>();
            var s = new GlobalScript();
            var errs = s.Load(src, n => vars.TryGetValue(n, out var v) ? v : null, (n, v) => vars[n] = v, log.Add);
            Assert.Empty(errs);
            return (s, vars, log);
        }

        [Fact]
        public void GlobalScript_InitOnce_ProcessEachRun_ReadsAndWritesGlobals()
        {
            const string src = @"using System; using VisionApp.Script;
public class S : ScriptBase {
  int n;
  public override void Init() { SetInt(""Dem"", 100); }
  public override bool Process() {
    n++; SetInt(""Dem"", GetInt(""Dem"") + 1);
    int k = 0; GetGlobalVariableIntValue(""Dem"", ref k);
    if (Math.Abs(GetFloat(""KhoangCach"") - 15.0) > 0.15) Log(string.Format(""lech {0:F1} lan {1}"", GetFloat(""KhoangCach""), n));
    return k > 100;
  }
}";
            var (s, vars, log) = Host(src);
            Assert.Equal("100", vars["Dem"]);
            Assert.True(s.Process(out var e1)); Assert.Null(e1);
            Assert.True(s.Process(out _));
            Assert.Equal("102", vars["Dem"]);
            Assert.Equal(new[] { "lech 15.3 lan 1", "lech 15.3 lan 2" }, log);
        }

        [Fact]
        public void GlobalScript_CompileError_ReportsLine_AndKeepsPreviousScript()
        {
            var (s, _, _) = Host("using VisionApp.Script; public class A : ScriptBase { public override bool Process() { return true; } }");
            var errs = s.Load("using VisionApp.Script;\npublic class B : ScriptBase {\n public override bool Process() { return x; } }", _ => "", (a, b) => { }, _ => { });
            Assert.Contains(errs, e => e.StartsWith("Dòng 3"));
            Assert.True(s.IsReady);
            Assert.True(s.Process(out _));
        }

        [Fact]
        public void GlobalScript_RuntimeException_ReturnedAsError()
        {
            var (s, _, _) = Host("using VisionApp.Script; public class A : ScriptBase { public override bool Process() { throw new System.Exception(\"hỏng\"); } }");
            Assert.False(s.Process(out var err));
            Assert.Equal("hỏng", err);
        }

        [Fact]
        public void LightSettings_JsonRoundTrip_DoesNotDuplicateChannels()
        {
            var d = new DeviceSettings();
            var l = LightSettings.New("Đèn A"); l.Channels[1].On = false; l.Channels[2].Value = 300;
            d.Lights.Add(l);
            var back = JsonConvert.DeserializeObject<DeviceSettings>(JsonConvert.SerializeObject(d));
            back = JsonConvert.DeserializeObject<DeviceSettings>(JsonConvert.SerializeObject(back));
            Assert.Equal(4, back.Lights[0].Channels.Count);
            Assert.Equal(new[] { (1, 128), (2, 0), (3, 255), (4, 128) }, back.Lights[0].Levels().ToArray());
            Assert.Equal("SA0128#", Nodes.LightNode.Command(back.Lights[0].Command, 1, 128));
        }
    }
}
