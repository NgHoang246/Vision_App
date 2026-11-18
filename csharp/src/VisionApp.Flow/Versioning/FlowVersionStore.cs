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

        /// <summary>Thư mục của luồng, không tạo mới (chỉ để đọc / kiểm tra).</summary>
        private string Peek(string recipe, string camera) => Path.Combine(Root, Safe(recipe), Safe(camera));

        /// <summary>Luồng có bản nháp đã lưu (draft.flow.json) không.</summary>
        public bool HasDraft(string recipe, string camera) => File.Exists(Path.Combine(Peek(recipe, camera), "draft.flow.json"));

        private static string Safe(string s) => string.Concat((s ?? "_").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));

        public FlowVersionInfo Active(string recipe, string camera)
        {
            var p = Path.Combine(Peek(recipe, camera), "active.json");
            if (!File.Exists(p)) return null;
            var v = JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(p))["version"];
            return Meta(recipe, camera, v);
        }

        public FlowVersionInfo Meta(string recipe, string camera, int version)
        {
            var p = Path.Combine(Peek(recipe, camera), $"v{version}.meta.json");
            return File.Exists(p) ? ReadMeta(p) : null;
        }

        public FlowDocument LoadVersion(string recipe, string camera, int version)
        {
            var doc = FlowSerializer.Load(Path.Combine(Dir(recipe, camera), $"v{version}.flow.json"));
            doc.ToolDir = ToolDir(recipe, camera, version);
            return doc;
        }

        /// <summary>Thư mục cấu hình tool (.vpp) của bản nháp (<paramref name="version"/> null) hoặc của phiên bản vN.</summary>
        public string ToolDir(string recipe, string camera, int? version) =>
            Path.Combine(Dir(recipe, camera), version == null ? "draft" : "v" + version, "tools");

        /// <summary>
        /// Bản nháp mới dựng từ một bản (vd bản đang chạy): bản sao trỏ tới thư mục tool của bản nháp; thư mục đó chưa có tool
        /// thì chép tool của bản gốc sang, để sửa bản nháp không đụng tới bản đang chạy.
        /// </summary>
        public FlowDocument DraftFrom(string recipe, string camera, FlowDocument source)
        {
            var draft = FlowSerializer.Clone(source);
            draft.ToolDir = ToolDir(recipe, camera, null);
            if (!string.IsNullOrEmpty(source.ToolDir) && !string.Equals(source.ToolDir, draft.ToolDir, StringComparison.OrdinalIgnoreCase)
                && (!Directory.Exists(draft.ToolDir) || !Directory.EnumerateFiles(draft.ToolDir).Any()))
                CopyTools(source.ToolDir, draft.ToolDir);
            return draft;
        }

        /// <summary>Xóa cấu hình tool của các node không còn trong bản nháp.</summary>
        public void PruneDraftTools(string recipe, string camera, IEnumerable<string> nodeIds)
        {
            var dir = ToolDir(recipe, camera, null);
            if (!Directory.Exists(dir)) return;
            var keep = new HashSet<string>(nodeIds, StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.EnumerateFiles(dir).ToList())
                if (!keep.Contains(Path.GetFileNameWithoutExtension(f))) File.Delete(f);
        }

        private static void CopyTools(string from, string to)
        {
            if (string.IsNullOrEmpty(from) || !Directory.Exists(from)) return;
            Directory.CreateDirectory(to);
            foreach (var f in Directory.EnumerateFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        }

        public FlowDocument LoadDraft(string recipe, string camera)
        {
            var p = Path.Combine(Dir(recipe, camera), "draft.flow.json");
            if (!File.Exists(p)) return null;
            var doc = FlowSerializer.Load(p);
            doc.ToolDir = ToolDir(recipe, camera, null);
            return doc;
        }

        public void SaveDraft(string recipe, string camera, FlowDocument doc) =>
            FlowSerializer.Save(doc, Path.Combine(Dir(recipe, camera), "draft.flow.json"));

        public void DiscardDraft(string recipe, string camera)
        {
            var p = Path.Combine(Dir(recipe, camera), "draft.flow.json");
            if (File.Exists(p)) File.Delete(p);
        }

        /// <summary>Lịch sử phiên bản; tệp meta hỏng (vd. ghi dở do mất điện ở bản app cũ) bị bỏ qua thay vì làm hỏng cả danh sách.</summary>
        public IReadOnlyList<FlowVersionInfo> History(string recipe, string camera) =>
            Directory.EnumerateFiles(Dir(recipe, camera), "v*.meta.json")
                .Select(ReadMeta).Where(v => v != null)
                .OrderByDescending(v => v.Version).ToList();

        private static FlowVersionInfo ReadMeta(string path)
        {
            try { return JsonConvert.DeserializeObject<FlowVersionInfo>(File.ReadAllText(path)); }
            catch (Exception ex) when (ex is JsonException || ex is IOException) { return null; }
        }

        /// <summary>Số bản kế tiếp theo tên tệp v{n}.flow.json / v{n}.meta.json (kể cả tệp meta hỏng) → không bao giờ dùng lại số đã có.</summary>
        public int NextVersion(string recipe, string camera) =>
            Directory.EnumerateFiles(Dir(recipe, camera), "v*.json")
                .Select(f => Path.GetFileName(f).Split('.')[0].Substring(1))
                .Select(s => int.TryParse(s, out var n) ? n : 0)
                .DefaultIfEmpty(0).Max() + 1;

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
            // Tool của bản được kích hoạt (thường là bản nháp) chép thành bộ tool riêng của vN — bản đang chạy chỉ đọc bộ này
            CopyTools(string.IsNullOrEmpty(doc.ToolDir) ? ToolDir(recipe, camera, null) : doc.ToolDir, ToolDir(recipe, camera, info.Version));
            AtomicFile.WriteAllText(Path.Combine(dir, $"v{info.Version}.meta.json"), JsonConvert.SerializeObject(info, Formatting.Indented));
            AtomicFile.WriteAllText(Path.Combine(dir, "active.json"), JsonConvert.SerializeObject(new { version = info.Version }));
            DiscardDraft(recipe, camera);
            return info;
        }

        /// <summary>Quay về một bản cũ: kích hoạt lại nội dung bản đó thành bản mới (giữ lịch sử).</summary>
        public FlowVersionInfo Rollback(string recipe, string camera, int version, string user, string note) =>
            Activate(recipe, camera, LoadVersion(recipe, camera, version), user, $"Quay về v{version}: {note}", "now");
    }
}
