using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using VisionApp.Flow.Model;
using VisionApp.Flow.Serialization;

namespace VisionApp.Flow.Versioning
{
    public sealed class FlowVersionInfo
    {
        public int Version { get; set; }
        public DateTimeOffset ActivatedAt { get; set; }
        public string ActivatedBy { get; set; }
        public string Note { get; set; }
        /// <summary>"now" = áp dụng ngay, "shift" = khi đổi ca.</summary>
        public string Apply { get; set; } = "now";
    }

    /// <summary>
    /// Lưu phiên bản flow theo recipe + camera (Plan.md mục 10.11 F4):
    /// {root}/{recipe}/{camera}/v{n}.flow.json + v{n}.meta.json, active.json trỏ bản đang chạy, draft.flow.json là bản nháp.
    /// Bản đã kích hoạt không bao giờ bị sửa; sửa = tạo bản nháp mới → kích hoạt thành v{n+1}.
    /// </summary>
    public sealed class FlowVersionStore
    {
        public FlowVersionStore(string root) { Root = root; }

        public string Root { get; }

        private string Dir(string recipe, string camera)
        {
            var d = Path.Combine(Root, Safe(recipe), Safe(camera));
            Directory.CreateDirectory(d);
            return d;
        }

        private static string Safe(string s) => string.Concat((s ?? "_").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        public FlowVersionInfo Active(string recipe, string camera)
        {
            var p = Path.Combine(Dir(recipe, camera), "active.json");
            if (!File.Exists(p)) return null;
            var v = JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(p))["version"];
            return Meta(recipe, camera, v);
        }

        public FlowVersionInfo Meta(string recipe, string camera, int version)
        {
            var p = Path.Combine(Dir(recipe, camera), $"v{version}.meta.json");
            return File.Exists(p) ? JsonConvert.DeserializeObject<FlowVersionInfo>(File.ReadAllText(p)) : null;
        }

        public FlowDocument LoadVersion(string recipe, string camera, int version) =>
            FlowSerializer.Load(Path.Combine(Dir(recipe, camera), $"v{version}.flow.json"));

        public FlowDocument LoadDraft(string recipe, string camera)
        {
            var p = Path.Combine(Dir(recipe, camera), "draft.flow.json");
            return File.Exists(p) ? FlowSerializer.Load(p) : null;
        }

        public void SaveDraft(string recipe, string camera, FlowDocument doc) =>
            FlowSerializer.Save(doc, Path.Combine(Dir(recipe, camera), "draft.flow.json"));

        public void DiscardDraft(string recipe, string camera)
        {
            var p = Path.Combine(Dir(recipe, camera), "draft.flow.json");
            if (File.Exists(p)) File.Delete(p);
        }

        public IReadOnlyList<FlowVersionInfo> History(string recipe, string camera) =>
            Directory.EnumerateFiles(Dir(recipe, camera), "v*.meta.json")
                .Select(f => JsonConvert.DeserializeObject<FlowVersionInfo>(File.ReadAllText(f)))
                .OrderByDescending(v => v.Version).ToList();

        public int NextVersion(string recipe, string camera) =>
            History(recipe, camera).Select(v => v.Version).DefaultIfEmpty(0).Max() + 1;

        /// <summary>Kích hoạt: ghi bản mới (không ghi đè bản cũ), trỏ active.json tới nó, xóa bản nháp.</summary>
        public FlowVersionInfo Activate(string recipe, string camera, FlowDocument doc, string user, string note, string apply)
        {
            if (string.IsNullOrWhiteSpace(note)) throw new ArgumentException("Cần ghi chú thay đổi");
            var dir = Dir(recipe, camera);
            var info = new FlowVersionInfo
            {
                Version = NextVersion(recipe, camera), ActivatedAt = DateTimeOffset.Now, ActivatedBy = user, Note = note.Trim(), Apply = apply,
            };
            var flowPath = Path.Combine(dir, $"v{info.Version}.flow.json");
            if (File.Exists(flowPath)) throw new IOException($"Bản v{info.Version} đã tồn tại");
            FlowSerializer.Save(doc, flowPath);
            File.WriteAllText(Path.Combine(dir, $"v{info.Version}.meta.json"), JsonConvert.SerializeObject(info, Formatting.Indented));
            File.WriteAllText(Path.Combine(dir, "active.json"), JsonConvert.SerializeObject(new { version = info.Version }));
            DiscardDraft(recipe, camera);
            return info;
        }

        /// <summary>Quay về một bản cũ: kích hoạt lại nội dung bản đó thành bản mới (giữ lịch sử).</summary>
        public FlowVersionInfo Rollback(string recipe, string camera, int version, string user, string note) =>
            Activate(recipe, camera, LoadVersion(recipe, camera, version), user, $"Quay về v{version}: {note}", "now");
    }
}
