using System;
using System.IO;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using Xunit;

namespace VisionApp.Flow.Tests
{
    // FrameImaging.LoadFile là static → chạy tuần tự trong 1 collection
    [Collection("FrameImaging")]
    public class ImageSourceTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private FlowEngine Engine() => new FlowEngine(_reg, SampleFlows.Globals());

        private static FlowNode N(SampleFlows.Builder b, string type, string name) => b.Node(type, name, 0, 0);

        private static string TempDir(params string[] files)
        {
            var dir = Path.Combine(Path.GetTempPath(), "vaimg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            foreach (var f in files) File.WriteAllText(Path.Combine(dir, f), "x");
            return dir;
        }

        [Fact]
        public void ImageFile_FolderMode_CyclesThroughImagesInNameOrder()
        {
            var dir = TempDir("b.png", "a.bmp", "ghichu.txt", "c.jpg");
            var old = FrameImaging.LoadFile;
            FrameImaging.LoadFile = p => new FrameInput(0, "IMG:" + Path.GetFileName(p), 640, 480);
            try
            {
                var b = new SampleFlows.Builder(_reg, "CAM1", "f");
                var src = N(b, "imagefile", "Ảnh mẫu");
                src.Params["src"] = ImageFileNode.SrcFolder; src.Params["path"] = dir;
                var names = new string[4];
                for (var i = 0; i < 4; i++)
                {
                    var r = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1)).Results[src.Id];
                    Assert.Equal(NodeStatus.Ok, r.Status);
                    names[i] = (string)r.Output("name");
                    Assert.Equal("IMG:" + names[i], ((FrameInput)r.Output("img")).Image);
                }
                Assert.Equal(new[] { "a.bmp", "b.png", "c.jpg", "a.bmp" }, names); // bỏ file không phải ảnh, quay vòng
            }
            finally { FrameImaging.LoadFile = old; Directory.Delete(dir, true); }
        }

        [Fact]
        public void ImageFile_FolderMode_HoldImageKeepsCurrentImage()
        {
            var dir = TempDir("a.bmp", "b.png", "c.jpg");
            var old = FrameImaging.LoadFile;
            FrameImaging.LoadFile = p => new FrameInput(0, "IMG:" + Path.GetFileName(p), 640, 480);
            try
            {
                var b = new SampleFlows.Builder(_reg, "CAM1", "f");
                var src = N(b, "imagefile", "Ảnh mẫu");
                src.Params["src"] = ImageFileNode.SrcFolder; src.Params["path"] = dir;
                var engine = Engine();
                string Run(bool hold)
                {
                    var run = engine.Start(b.Doc, SimulatedImages.Frame(1));
                    run.HoldImage = hold;
                    while (!run.IsDone) engine.Step(run);
                    return (string)run.Results[src.Id].Output("name");
                }
                Assert.Equal("a.bmp", Run(false));
                Assert.Equal("b.png", Run(false));
                // Chỉnh tham số trong panel → chạy lại ngầm nhiều lần: vẫn ảnh đang xem
                Assert.Equal("b.png", Run(true));
                Assert.Equal("b.png", Run(true));
                Assert.Equal("c.jpg", Run(false)); // người dùng bấm Chạy: sang ảnh kế
            }
            finally { FrameImaging.LoadFile = old; Directory.Delete(dir, true); }
        }

        [Fact]
        public void ImageFile_FolderMode_RunOnceKeepsImage_LoopAdvances()
        {
            var dir = TempDir("a.bmp", "b.png", "c.jpg");
            var old = FrameImaging.LoadFile;
            FrameImaging.LoadFile = p => new FrameInput(0, "IMG:" + Path.GetFileName(p), 640, 480);
            try
            {
                var b = new SampleFlows.Builder(_reg, "CAM1", "f2");
                var src = N(b, "imagefile", "Ảnh mẫu");
                src.Params["src"] = ImageFileNode.SrcFolder; src.Params["path"] = dir;
                var engine = Engine();
                string Run(bool keep)
                {
                    var run = engine.Start(b.Doc, SimulatedImages.Frame(1));
                    run.KeepImage = keep;
                    while (!run.IsDone) engine.Step(run);
                    return (string)run.Results[src.Id].Output("name");
                }
                Assert.Equal("a.bmp", Run(true));  // Chạy 1 lần đầu tiên: ảnh đầu
                Assert.Equal("a.bmp", Run(true));  // Chạy 1 lần nữa: vẫn ảnh đó
                Assert.Equal("b.png", Run(false)); // Chạy liên tục: ảnh kế tiếp mỗi vòng
                Assert.Equal("c.jpg", Run(false));
                Assert.Equal("c.jpg", Run(true));  // dừng rồi Chạy 1 lần: ảnh đang xem
                Assert.Equal("a.bmp", Run(false)); // hết thư mục quay lại đầu
            }
            finally { FrameImaging.LoadFile = old; Directory.Delete(dir, true); }
        }

        [Fact]
        public void ImageFile_ReportsMissingPathAndFile()
        {
            var old = FrameImaging.LoadFile;
            FrameImaging.LoadFile = p => new FrameInput(0, "IMG", 10, 10);
            try
            {
                var b = new SampleFlows.Builder(_reg, "CAM1", "f");
                var src = N(b, "imagefile", "Ảnh");
                Assert.Equal(NodeStatus.Error, Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1)).Results[src.Id].Status);
                src.Params["path"] = @"Z:\khong\co\anh.bmp";
                var r = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1)).Results[src.Id];
                Assert.Equal(NodeStatus.Error, r.Status);
                Assert.Contains("Không có file", r.Summary);
            }
            finally { FrameImaging.LoadFile = old; }
        }

        [Fact]
        public void NeedsCamera_FalseOnlyWhenFlowReadsFromFiles()
        {
            var old = FrameImaging.LoadFile;
            FrameImaging.LoadFile = p => new FrameInput(0, "IMG", 10, 10);
            try
            {
                var b = new SampleFlows.Builder(_reg, "CAM1", "f");
                var cam = N(b, "camera", "Camera");
                Assert.True(ImageFileNode.NeedsCamera(b.Doc));
                N(b, "imagefile", "Ảnh");
                Assert.True(ImageFileNode.NeedsCamera(b.Doc)); // còn node Camera đang bật
                cam.Disabled = true;
                Assert.False(ImageFileNode.NeedsCamera(b.Doc));
                FrameImaging.LoadFile = null; // bản không có VisionPro: luôn chụp camera
                Assert.True(ImageFileNode.NeedsCamera(b.Doc));
            }
            finally { FrameImaging.LoadFile = old; }
        }

        [Fact]
        public void Fixture_RunsWithoutPose_AndInputsOfReturnsUpstreamValues()
        {
            var b = new SampleFlows.Builder(_reg, "CAM3", "f");
            var cam = N(b, "camera", "Camera");
            var fx = N(b, "fixture", "Fixture");
            var id = N(b, "idtool", "Mã vạch");
            b.Link(cam, "img", fx, "img");
            b.Link(fx, "img", id, "img");
            b.Link(fx, "roiEdge", id, "roi");
            var run = Engine().RunToEnd(b.Doc, SimulatedImages.Frame(1));
            Assert.NotEqual(NodeStatus.Error, run.Results[fx.Id].Status); // Pose không bắt buộc

            var inputs = FlowEngine.InputsOf(_reg, b.Doc, id, run.Results);
            Assert.Same(run.Results[fx.Id].Output("img"), inputs["img"]);
            Assert.IsType<RegionRef>(inputs["roi"]);
            Assert.Empty(FlowEngine.InputsOf(_reg, b.Doc, cam, run.Results));
        }
    }
}
