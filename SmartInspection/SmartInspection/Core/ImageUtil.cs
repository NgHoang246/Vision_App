using Cognex.VisionPro;
using Cognex.VisionPro.ImageFile;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace SmartInspection
{
    public static class ImageUtil
    {
        private static readonly string[] Extensions = { ".bmp", ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".idb", ".cdb" };

        public static string FileFilter => L.T("Ảnh", "Images") + "|*.bmp;*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.idb;*.cdb|" + L.T("Tất cả", "All files") + "|*.*";

        public static string[] ListImages(string folder)
        {
            return Directory.GetFiles(folder)
                .Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static ICogImage LoadImage(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg" || ext == ".png")
            {
                using (var bmp = new Bitmap(path))
                {
                    if (bmp.PixelFormat == PixelFormat.Format8bppIndexed) return new CogImage8Grey(bmp);
                    using (var rgb = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb))
                    {
                        using (var g = Graphics.FromImage(rgb)) g.DrawImage(bmp, 0, 0, bmp.Width, bmp.Height);
                        return new CogImage24PlanarColor(rgb);
                    }
                }
            }
            var tool = new CogImageFileTool();
            tool.Operator.Open(path, CogImageFileModeConstants.Read);
            tool.Run();
            ICogImage img = tool.OutputImage;
            tool.Operator.Close();
            if (img == null) throw new InvalidDataException(L.T("Không đọc được ảnh: ", "Cannot read image: ") + path);
            return img;
        }

        public static void SaveImage(ICogImage image, string path, ImageFormatType format)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (format == ImageFormatType.Bmp)
            {
                var file = new CogImageFile();
                file.Open(path, CogImageFileModeConstants.Write);
                file.Append(image);
                file.Close();
                return;
            }
            using (Bitmap bmp = image.ToBitmap()) SaveBitmap(bmp, path, format);
        }

        public static void SaveBitmap(Image bmp, string path, ImageFormatType format)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            bmp.Save(path, ToGdi(format));
        }

        public static ImageFormat ToGdi(ImageFormatType f)
        {
            if (f == ImageFormatType.Bmp) return ImageFormat.Bmp;
            if (f == ImageFormatType.Png) return ImageFormat.Png;
            return ImageFormat.Jpeg;
        }

        public static string Ext(ImageFormatType f)
        {
            if (f == ImageFormatType.Bmp) return ".bmp";
            if (f == ImageFormatType.Png) return ".png";
            return ".jpg";
        }

        public static bool ShouldSave(SaveImageMode mode, bool ok)
        {
            return mode == SaveImageMode.All || (mode == SaveImageMode.NGOnly && !ok) || (mode == SaveImageMode.OKOnly && ok);
        }

        // Xóa thư mục ảnh theo ngày (Images\yyyyMMdd) cũ hơn số ngày cài đặt.
        public static void CleanOldImages(string imageRoot, int keepDays)
        {
            if (keepDays <= 0 || !Directory.Exists(imageRoot)) return;
            DateTime limit = DateTime.Today.AddDays(-keepDays);
            foreach (string dir in Directory.GetDirectories(imageRoot))
            {
                DateTime d;
                if (DateTime.TryParseExact(Path.GetFileName(dir), "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out d) && d < limit)
                {
                    try { Directory.Delete(dir, true); AppLog.Info(L.T("Đã xóa ảnh cũ: ", "Old images deleted: ") + dir); }
                    catch (Exception ex) { AppLog.Error(L.F("Không xóa được {0}: {1}", "Cannot delete {0}: {1}", dir, ex.Message)); }
                }
            }
        }
    }
}
