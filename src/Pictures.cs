using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace CuerdaWin
{
    /// <summary>Conversión y comparación de imágenes.</summary>
    internal static class Pictures
    {
        /// <summary>Imagen congelada, utilizable desde cualquier hilo, o null si los datos no son válidos.</summary>
        public static BitmapSource Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return null;
            try
            {
                using (MemoryStream stream = new MemoryStream(data))
                {
                    BitmapImage image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = stream;
                    image.EndInit();
                    image.Freeze();
                    return image;
                }
            }
            catch
            {
                return null;
            }
        }

        public static byte[] EncodePng(BitmapSource picture)
        {
            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using (MemoryStream stream = new MemoryStream())
            {
                encoder.Save(stream);
                return stream.ToArray();
            }
        }

        /// <summary>
        /// Huella de todos los píxeles, sin transparencia. Dos archivos distintos con la
        /// misma imagen coinciden, y dos capturas que solo cambian en un detalle, no.
        /// </summary>
        public static string Fingerprint(BitmapSource picture)
        {
            try
            {
                BitmapSource plain = new FormatConvertedBitmap(picture, PixelFormats.Bgr24, null, 0);
                int stride = (plain.PixelWidth * 3 + 3) & ~3;
                byte[] pixels = new byte[stride * plain.PixelHeight];
                plain.CopyPixels(pixels, stride, 0);
                return plain.PixelWidth + "x" + plain.PixelHeight + "-" + Convert.ToHexString(SHA256.HashData(pixels));
            }
            catch
            {
                return "";
            }
        }

        /// <summary>Para el portapapeles. Usa el archivo o, si ya no está, la imagen en memoria.</summary>
        public static Drawing.Bitmap ToDrawingBitmap(Garment garment)
        {
            byte[] data = garment.HasFile ? File.ReadAllBytes(garment.FilePath) : EncodePng(garment.Picture);
            using (MemoryStream stream = new MemoryStream(data))
            using (Drawing.Image image = Drawing.Image.FromStream(stream))
                return new Drawing.Bitmap(image);
        }
    }
}
