using System;
using System.IO;
using System.Linq;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Samples;
using VisionApp.Flow.Versioning;
using Xunit;

namespace VisionApp.Flow.Tests
{
    public class VersioningTests : IDisposable
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va-versions-" + Guid.NewGuid().ToString("N"));

        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        [Fact]
        public void Activate_CreatesNewVersionsAndKeepsHistory()
        {
            var s = new FlowVersionStore(_dir);
            Assert.Null(s.Active("ABC-01", "CAM3"));
            s.SaveDraft("ABC-01", "CAM3", SampleFlows.Cam3(_reg));
            Assert.NotNull(s.LoadDraft("ABC-01", "CAM3"));

            var v1 = s.Activate("ABC-01", "CAM3", SampleFlows.Cam3Initial(_reg), "ks1", "Bản đầu", "now");
            var v2 = s.Activate("ABC-01", "CAM3", SampleFlows.Cam3(_reg), "ks2", "Hạ diện tích blob", "shift");

            Assert.Equal(1, v1.Version);
            Assert.Equal(2, v2.Version);
            Assert.Equal(2, s.Active("ABC-01", "CAM3").Version);
            Assert.Equal("ks2", s.Active("ABC-01", "CAM3").ActivatedBy);
            Assert.Null(s.LoadDraft("ABC-01", "CAM3")); // kích hoạt xóa bản nháp
            Assert.Equal("350", s.LoadVersion("ABC-01", "CAM3", 1).Nodes.Single(n => n.Type == "blob").Params["minArea"]);
            Assert.Equal(new[] { 2, 1 }, s.History("ABC-01", "CAM3").Select(h => h.Version));

            var v3 = s.Rollback("ABC-01", "CAM3", 1, "ks1", "báo nhầm nhiều");
            Assert.Equal(3, v3.Version);
            Assert.StartsWith("Quay về v1", v3.Note);
            Assert.Throws<ArgumentException>(() => s.Activate("ABC-01", "CAM3", SampleFlows.Cam3(_reg), "ks1", "  ", "now"));
        }

        [Fact]
        public void Compare_DraftCatchesMoreScratches()
        {
            var engine = new FlowEngine(_reg, SampleFlows.Globals());
            var r = FlowComparer.Compare(engine, SampleFlows.Cam3Initial(_reg), SampleFlows.Cam3(_reg), new SimulatedFrameSource(), 160);

            Assert.Equal(160, r.Count);
            Assert.Equal(160, r.Labeled);
            Assert.True(r.Draft.Recall >= r.Base.Recall, $"recall nháp {r.Draft.Recall} < đang chạy {r.Base.Recall}");
            Assert.True(r.Draft.Recall > r.Base.Recall);
            Assert.NotEmpty(r.Changes);
            // Ảnh 12 có 2 vết xước: bản đầu (chỉ blob ≥ 350 px) vẫn bắt được vết 412 px nên cả hai đều NG
            Assert.DoesNotContain(r.Changes, c => c.Index == 12);
            Assert.All(r.Changes, c => Assert.NotNull(c.DraftCorrect));
        }

        /// <summary>Đếm số lần đọc ảnh: mỗi bản phải chạy trên ảnh đọc riêng (tool VisionPro như Fixture sửa ảnh vào).</summary>
        private sealed class CountingSource : IFrameSource
        {
            private readonly SimulatedFrameSource _inner = new SimulatedFrameSource();
            public int Gets;
            public string Name => "đếm";
            public int Count => 5;
            public FrameInput Get(int index) { Gets++; return _inner.Get(index); }
        }

        [Fact]
        public void Compare_GivesEachVersionItsOwnFrame()
        {
            var engine = new FlowEngine(_reg, SampleFlows.Globals());
            var src = new CountingSource();
            var r = FlowComparer.Compare(engine, SampleFlows.Cam3(_reg), SampleFlows.Cam3(_reg), src, 5);
            Assert.Equal(5, r.Count);
            Assert.Equal(10, src.Gets);
            Assert.Empty(r.Changes);
        }

        [Fact]
        public void Compare_CanBeCancelled()
        {
            var engine = new FlowEngine(_reg, SampleFlows.Globals());
            var cts = new System.Threading.CancellationTokenSource();
            var r = FlowComparer.Compare(engine, SampleFlows.Cam3(_reg), SampleFlows.Cam3(_reg), new SimulatedFrameSource(), 480,
                (i, n) => { if (i == 10) cts.Cancel(); }, cts.Token);
            Assert.True(r.Cancelled);
            Assert.Equal(10, r.Count);
            Assert.Empty(r.Changes);
        }
    }
}
