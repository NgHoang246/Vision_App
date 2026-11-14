using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using VisionApp.Flow.Engine;
using VisionApp.Flow.Model;
using VisionApp.Flow.Nodes;
using VisionApp.Flow.Nodes.Simulated;
using VisionApp.Flow.Samples;
using VisionApp.Publishing;
using Xunit;

namespace VisionApp.Flow.Tests
{
    public class PublishingTests
    {
        private readonly NodeRegistry _reg = NodeRegistry.CreateSimulated();

        [Theory]
        [InlineData(12.02, 0.8)]   // trong [11.9;12.1], cách biên 0.08 / nửa khoảng 0.1
        [InlineData(12.00, 1.0)]   // giữa khoảng
        [InlineData(12.10, 0.0)]   // đúng biên
        [InlineData(12.30, 1.0)]   // ngoài khoảng xa → không "sát ngưỡng"
        public void Margin_InRange(double v, double expected)
        {
            var m = InspectionEventFactory.Margin(v, new ConditionRule { Op = CompareOp.InRange, A = "11.9", B = "12.1" });
            Assert.Equal(expected, m.Value, 3);
        }

        [Fact]
        public void Margin_EqualAndBool_AreNotNearThreshold()
        {
            Assert.Null(InspectionEventFactory.Margin(2.0, new ConditionRule { Op = CompareOp.Equal, A = "0" }));
            Assert.Null(InspectionEventFactory.Margin(true, new ConditionRule { Op = CompareOp.Equal, A = "đúng" }));
        }

        [Fact]
        public void Factory_BuildsEventFromSampleRun()
        {
            var d = SampleFlows.Cam3(_reg);
            var run = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(d, SimulatedImages.Frame(12));
            var ev = InspectionEventFactory.FromRun(run, _reg, new StationInfo { FlowVersion = "v4" }, "CAM3", new DefaultIdGenerator(),
                new DateTimeOffset(2026, 11, 13, 10, 41, 7, 512, TimeSpan.Zero));

            Assert.Equal("NG", ev.Fast.Result);
            Assert.Equal("Xước", ev.Fast.DefectType);
            Assert.Equal(0.8, ev.Fast.Margin.Value, 3);
            Assert.Equal(12.02, (double)ev.Fast.Details["Đo độ rộng.Độ rộng"], 3);
            Assert.StartsWith("LINE1-ST2-CAM3-20261113-104107.512-", ev.InspectionId);
        }

        private sealed class FakeHandler : HttpMessageHandler
        {
            public int Calls;
            public string LastBody;
            public Func<int, HttpStatusCode> Status = _ => HttpStatusCode.Accepted;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            {
                var n = Interlocked.Increment(ref Calls);
                LastBody = await request.Content.ReadAsStringAsync();
                var code = Status(n);
                return new HttpResponseMessage(code)
                {
                    Content = new StringContent(code == HttpStatusCode.Accepted
                        ? "{\"inspection_id\":\"x\",\"status\":\"QUEUED_CLAUDE\",\"routed_to_claude\":true,\"route_reason\":\"ng\"}"
                        : "{\"detail\":\"err\"}"),
                };
            }
        }

        private static InspectionEventDto Dto() => new InspectionEventDto
        {
            InspectionId = "x", LineId = "L", StationId = "S", CameraId = "CAM3", ProductCode = "ABC-01",
            CapturedAt = DateTimeOffset.UtcNow, Fast = new FastLayerDto { Result = "NG" },
        };

        [Fact]
        public async Task SendAsync_PostsMultipartAndParsesResponse()
        {
            var h = new FakeHandler();
            using (var p = new InspectionPublisher("http://test", "key", handler: h))
            {
                var r = await p.SendAsync(Dto(), new byte[] { 1, 2, 3 });
                Assert.True(r.Ok);
                Assert.True(r.RoutedToClaude);
                Assert.Equal("ng", r.RouteReason);
                Assert.Contains("\"inspection_id\":\"x\"", h.LastBody);
                Assert.Contains("name=event", h.LastBody);
            }
        }

        [Fact]
        public void Enqueue_RetriesServerErrorsInBackground()
        {
            var h = new FakeHandler { Status = n => n < 2 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Accepted };
            using (var p = new InspectionPublisher("http://test", handler: h))
            using (var done = new ManualResetEventSlim())
            {
                PublishResult got = null;
                p.Published += r => { got = r; done.Set(); };
                Assert.True(p.Enqueue(Dto(), new byte[] { 1 }));
                Assert.True(done.Wait(TimeSpan.FromSeconds(10)));
                Assert.True(got.Ok);
                Assert.Equal(2, h.Calls);
                Assert.Equal(1, p.SentCount);
            }
        }

        [Fact]
        public void Enqueue_DoesNotRetryClientErrors()
        {
            var h = new FakeHandler { Status = _ => (HttpStatusCode)422 };
            using (var p = new InspectionPublisher("http://test", handler: h))
            using (var done = new ManualResetEventSlim())
            {
                p.Published += _ => done.Set();
                p.Enqueue(Dto(), new byte[] { 1 });
                Assert.True(done.Wait(TimeSpan.FromSeconds(10)));
                Assert.Equal(1, h.Calls);
                Assert.Equal(1, p.FailedCount);
            }
        }

        /// <summary>Chạy với backend thật: đặt VISIONAPP_E2E_SERVER=http://127.0.0.1:8000.</summary>
        [Fact]
        public async Task EndToEnd_WithRunningBackend()
        {
            var server = Environment.GetEnvironmentVariable("VISIONAPP_E2E_SERVER");
            if (string.IsNullOrEmpty(server)) return; // không có server: bỏ qua
            var d = SampleFlows.Cam3(_reg);
            var run = new FlowEngine(_reg, SampleFlows.Globals()).RunToEnd(d, SimulatedImages.Frame(12));
            var ev = InspectionEventFactory.FromRun(run, _reg, new StationInfo(), "CAM3", new DefaultIdGenerator());
            var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAAAAAA6fptVAAAACklEQVR4nGNgAAAAAgABSK+kcQAAAABJRU5ErkJggg==");
            using (var p = new InspectionPublisher(server, Environment.GetEnvironmentVariable("VISIONAPP_API_KEY")))
            {
                var r = await p.SendAsync(ev, png);
                Assert.True(r.Ok, r.Error);
                Assert.Equal("QUEUED_CLAUDE", r.Status);
            }
        }
    }
}
