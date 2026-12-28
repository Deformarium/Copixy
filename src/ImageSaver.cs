using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace Copixy
{
    /// <summary>Writes screenshots to files: used by Save in the capture window and by the whole-screen hotkeys.</summary>
    static class ImageSaver
    {
        /// <summary>The save folder from the settings (created if needed), or Pictures when it can't be used.</summary>
        public static string Folder(Settings s)
        {
            try { Directory.CreateDirectory(s.SaveFolder); return s.SaveFolder; }
            catch { return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures); }
        }

        public static void Write(Bitmap bmp, string path, bool jpg, int quality)
        {
            if (!jpg) { bmp.Save(path, ImageFormat.Png); return; }
            var codec = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
            using (var ep = new EncoderParameters(1))
            {
                ep.Param[0] = new EncoderParameter(Encoder.Quality, (long)quality);
                bmp.Save(path, codec, ep);
            }
        }

        /// <summary>Saves without a dialog, with the name and format from the settings; returns the path.</summary>
        public static string Auto(Settings s, Bitmap bmp)
        {
            string folder = Folder(s), ext = s.Format == "jpg" ? "jpg" : "png";
            int num;
            string path = Path.Combine(folder, s.NextFreeName(folder, ext, out num) + "." + ext);
            Write(bmp, path, ext == "jpg", s.JpgQuality);
            if (s.AddNumber) s.Counter = num + 1;
            s.Save();
            return path;
        }
    }
}
