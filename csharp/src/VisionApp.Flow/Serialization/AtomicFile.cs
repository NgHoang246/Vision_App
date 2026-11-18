using System;
using System.IO;
using System.Text;

namespace VisionApp.Flow.Serialization
{
    /// <summary>
    /// Ghi tệp an toàn khi mất điện / tắt app đột ngột: ghi ra tệp tạm (.tmp), đẩy xuống đĩa, rồi thay tệp thật trong một bước.
    /// Bị ngắt giữa chừng thì tệp cũ vẫn nguyên, chỉ còn sót tệp .tmp (lần ghi sau ghi đè).
    /// File.WriteAllText thì xóa trắng tệp cũ trước khi ghi → ngắt giữa chừng là mất cả bản cũ lẫn bản mới.
    /// </summary>
    public static class AtomicFile
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);

        public static void WriteAllText(string path, string text) => Write(path, w => w.Write(text));

        public static void Write(string path, Action<TextWriter> write)
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            try
            {
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
                using (var w = new StreamWriter(fs, Utf8))
                {
                    write(w);
                    w.Flush();
                    fs.Flush(true);
                }
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
                throw;
            }
            if (File.Exists(path)) File.Replace(tmp, path, null, true);
            else File.Move(tmp, path);
        }
    }
}
