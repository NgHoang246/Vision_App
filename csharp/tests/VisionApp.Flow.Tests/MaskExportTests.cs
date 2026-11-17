using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using VisionApp.Flow.Model;
using VisionApp.Flow.Settings;
using VisionApp.Flow.Vm;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Vùng loại trừ (mặt nạ đa giác) và Xuất chương trình.</summary>
    public class MaskExportTests
    {
        [Fact]
        public void Mask_RoundTrip_AndRasterize_ExcludesInsidePolygon()
        {
            var node = new FlowNode { Id = "n1", Type = "blob" };
            MaskList.Write(node, new[] { new double[] { 2, 2, 6, 2, 6, 6, 2, 6 }, new double[] { 0, 0, 1 } }); // đa giác 2 đỉnh bị bỏ khi đọc
            var polys = MaskList.Read(node);
            Assert.Single(polys);
            var m = MaskList.Rasterize(10, 10, polys);
            int At(int x, int y) => m[y * 10 + x];
            Assert.Equal(0, At(3, 3)); Assert.Equal(0, At(5, 5)); Assert.Equal(0, At(2, 2));
            Assert.Equal(255, At(6, 6)); Assert.Equal(255, At(1, 3)); Assert.Equal(255, At(9, 9));
            Assert.Equal(16, m.Count(b => b == 0)); // 4×4 pixel có tâm trong hình vuông 2…6

            MaskList.Write(node, null);
            Assert.False(node.Params.ContainsKey(MaskList.ParamId));
        }

        [Fact]
        public void Mask_Triangle_ClipsToImage()
        {
            var m = MaskList.Rasterize(8, 8, new[] { new double[] { -5, -5, 15, -5, -5, 15 } }); // cạnh huyền x + y = 10
            Assert.Equal(0, m[0]);
            Assert.Equal(255, m[7 * 8 + 7]);
        }

        [Fact]
        public void Export_CopiesAppRecipeAndWritesPortableStartup()
        {
            var root = Path.Combine(Path.GetTempPath(), "va-export-" + Guid.NewGuid().ToString("N"));
            try
            {
                var app = Path.Combine(root, "bin"); var data = Path.Combine(root, "appdata"); var flows = Path.Combine(data, "Flows");
                Directory.CreateDirectory(Path.Combine(app, "x64"));
                File.WriteAllText(Path.Combine(app, "VisionApp.exe"), "exe"); File.WriteAllText(Path.Combine(app, "x64", "lib.dll"), "dll");
                Directory.CreateDirectory(Path.Combine(flows, "ABC", "L1"));
                File.WriteAllText(Path.Combine(flows, "ABC", "L1", "draft.json"), "{}");
                Directory.CreateDirectory(Path.Combine(flows, "KHAC"));
                File.WriteAllText(Path.Combine(data, "devices.json"), "{\"Plc\":{}}");
                File.WriteAllText(Path.Combine(data, "ui-settings.json"), "{\"Accent\":\"#FF7A1A\",\"Recipe\":\"KHAC\"}");

                var outDir = Path.Combine(root, "out", "VisionApp_ABC");
                var n = ProgramExport.Export(outDir, "ABC", "ABC", flows, data, app, true, true);
                Assert.True(n >= 6);
                Assert.True(File.Exists(Path.Combine(outDir, "app", "x64", "lib.dll")));
                Assert.True(File.Exists(Path.Combine(outDir, "data", "Flows", "ABC", "L1", "draft.json")));
                Assert.False(Directory.Exists(Path.Combine(outDir, "data", "Flows", "KHAC"))); // chỉ giải pháp đang mở
                Assert.True(File.Exists(Path.Combine(outDir, "data", "devices.json")));
                Assert.True(File.Exists(Path.Combine(outDir, "ABC.cmd")));
                var ui = JObject.Parse(File.ReadAllText(Path.Combine(outDir, "data", "ui-settings.json")));
                Assert.Equal("ABC", (string)ui["FixedRecipe"]); Assert.True((bool)ui["StartOp"]); Assert.True((bool)ui["StartRun"]); Assert.Equal("#FF7A1A", (string)ui["Accent"]);
                Assert.Equal(Path.Combine(outDir, "data"), ProgramExport.PortableDataDir(Path.Combine(outDir, "app")));
                Assert.Null(ProgramExport.PortableDataDir(app));

                // Thư mục đã có dữ liệu / nằm trong app → từ chối
                Assert.Throws<IOException>(() => ProgramExport.Export(outDir, "ABC", "ABC", flows, data, app, false, false));
                Assert.Throws<ArgumentException>(() => ProgramExport.Export(Path.Combine(app, "sub"), "ABC", "ABC", flows, data, app, false, false));
            }
            finally { try { Directory.Delete(root, true); } catch { } }
        }
    }
}
