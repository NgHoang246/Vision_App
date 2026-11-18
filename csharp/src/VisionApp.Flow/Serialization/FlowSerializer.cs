using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using VisionApp.Flow.Model;

namespace VisionApp.Flow.Serialization
{
    /// <summary>Lưu/mở flow dạng JSON. Tham số tool VisionPro (pattern đã train…) lưu riêng bằng CogSerializer cạnh file này.</summary>
    public static class FlowSerializer
    {
        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            NullValueHandling = NullValueHandling.Ignore,
            Converters = { new StringEnumConverter() },
        };

        public static string ToJson(FlowDocument doc) => JsonConvert.SerializeObject(doc, Settings);

        public static FlowDocument FromJson(string json)
        {
            var doc = JsonConvert.DeserializeObject<FlowDocument>(json, Settings);
            if (doc.SchemaVersion > FlowDocument.CurrentSchemaVersion)
                throw new InvalidDataException($"File flow dùng schema {doc.SchemaVersion}, app chỉ hỗ trợ tới {FlowDocument.CurrentSchemaVersion}.");
            // Chỗ chuyển đổi file cũ khi đổi schema (mục 10.11).
            doc.SchemaVersion = FlowDocument.CurrentSchemaVersion;
            return doc;
        }

        /// <summary>Bản sao (giữ cả thư mục tool của bản gốc).</summary>
        public static FlowDocument Clone(FlowDocument doc)
        {
            var c = FromJson(ToJson(doc));
            c.ToolDir = doc.ToolDir;
            return c;
        }

        public static void Save(FlowDocument doc, string path) => AtomicFile.WriteAllText(path, ToJson(doc));
        public static FlowDocument Load(string path) => FromJson(File.ReadAllText(path));
    }
}
