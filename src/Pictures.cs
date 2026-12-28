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

        /// <summary>
        /// Miniatura lo más clara posible: se reduce de una vez desde el original y se
        /// afila un poco, porque al reducir se ablandan las letras y los bordes.
        /// </summary>
        public static BitmapSource Shrink(BitmapSource picture, double width, double height)
        {
            double scale = Math.Min(width / picture.PixelWidth, height / picture.PixelHeight);
            BitmapSource small = scale >= 1 ? picture : new TransformedBitmap(picture, new ScaleTransform(scale, scale));
            small = new FormatConvertedBitmap(small, PixelFormats.Pbgra32, null, 0);
            int w = small.PixelWidth, h = small.PixelHeight, stride = w * 4;
            byte[] pixels = new byte[stride * h];
            small.CopyPixels(pixels, stride, 0);
            if (scale < 0.7) pixels = Sharpen(pixels, w, h);
            BitmapSource result = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
            result.Freeze();
            return result;
        }

        private static byte[] Sharpen(byte[] source, int w, int h)
        {
            const double strength = 0.9;
            byte[] result = (byte[])source.Clone();
            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int i = (y * w + x) * 4;
                    for (int c = i; c < i + 3; c++)
                    {
                        int around = 0;
                        for (int row = -w * 4; row <= w * 4; row += w * 4) around += source[c + row - 4] + source[c + row] + source[c + row + 4];
                        double value = source[c] + strength * (source[c] - around / 9.0);
                        // Con transparencia, el color nunca pasa de la opacidad.
                        result[c] = (byte)Math.Max(0, Math.Min(source[i + 3], value));
                    }
                }
            }
            return result;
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
