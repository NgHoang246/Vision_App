using System;
using System.IO;
using VisionApp.Flow.Model;
using VisionApp.Flow.Serialization;
using VisionApp.Flow.Versioning;
using Xunit;

namespace VisionApp.Flow.Tests
{
    /// <summary>Kế hoạch test A5: tắt app / mất điện giữa lúc lưu không được làm hỏng tệp đang có.</summary>
    public class CrashSafeSaveTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "va_crash_" + Guid.NewGuid().ToString("N"));
        public CrashSafeSaveTests() { Directory.CreateDirectory(_dir); }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        [Fact]
        public void WriteInterruptedHalfway_OldFileStaysIntact()
        {
            var p = Path.Combine(_dir, "draft.flow.json");
            AtomicFile.WriteAllText(p, "{\"old\":1}");
            // Mất điện giữa chừng = quá trình ghi dừng sau khi đã ghi được một nửa
            Assert.ThrowsAny<IOException>(() => AtomicFile.Write(p, w => { w.Write("{\"new\":"); throw new IOException("mất điện"); }));
            Assert.Equal("{\"old\":1}", File.ReadAllText(p));
            AtomicFile.WriteAllText(p, "{\"new\":2}");
            Assert.Equal("{\"new\":2}", File.ReadAllText(p));
        }

        [Fact]
        public void LeftoverTempFromCrash_DoesNotBreakVersionHistory()
        {
            var store = new FlowVersionStore(_dir);
            var doc = new FlowDocument();
            store.SaveDraft("R", "CAM1", doc);
            store.Activate("R", "CAM1", doc, "test", "bản 1", "now");
            var camDir = Path.Combine(_dir, "R", "CAM1");
            // Lần lưu sau bị cắt điện: còn sót tệp tạm dở dang cạnh tệp thật
            File.WriteAllText(Path.Combine(camDir, "v2.meta.json.tmp"), "{\"Vers");
            File.WriteAllText(Path.Combine(camDir, "active.json.tmp"), "{");
            Assert.Single(store.History("R", "CAM1"));
            Assert.Equal(1, store.Active("R", "CAM1").Version);
            Assert.Equal(2, store.Activate("R", "CAM1", doc, "test", "bản 2", "now").Version);
        }

        [Fact]
        public void OneCorruptMetaFile_DoesNotBlockHistoryOrNewActivation()
        {
            var store = new FlowVersionStore(_dir);
            var doc = new FlowDocument();
            store.Activate("R", "CAM1", doc, "test", "bản 1", "now");
            store.Activate("R", "CAM1", doc, "test", "bản 2", "now");
            // Tệp hỏng từ bản app cũ (ghi thẳng, bị cắt giữa chừng)
            File.WriteAllText(Path.Combine(_dir, "R", "CAM1", "v1.meta.json"), "{\"Version\":1,\"Acti");
            Assert.Single(store.History("R", "CAM1"));
            Assert.Equal(2, store.Active("R", "CAM1").Version);
            Assert.Equal(3, store.Activate("R", "CAM1", doc, "test", "bản 3", "now").Version);
        }
    }
}
