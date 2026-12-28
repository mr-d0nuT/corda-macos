using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace CuerdaWin
{
    /// <summary>Lee el texto de las capturas con el OCR de Windows, sin conexión.</summary>
    internal static class TextRecognizer
    {
        private static readonly Lazy<OcrEngine> Engine = new Lazy<OcrEngine>(() =>
        {
            try
            {
                OcrEngine engine = OcrEngine.TryCreateFromUserProfileLanguages();
                if (engine == null && OcrEngine.AvailableRecognizerLanguages.Count > 0)
                    engine = OcrEngine.TryCreateFromLanguage(OcrEngine.AvailableRecognizerLanguages[0]);
                return engine;
            }
            catch
            {
                return null;
            }
        });

        public static async Task<string> ReadAsync(string path)
        {
            try
            {
                if (Engine.Value == null) return "";
                using (MemoryStream data = new MemoryStream(await File.ReadAllBytesAsync(path)))
                {
                    BitmapDecoder decoder = await BitmapDecoder.CreateAsync(data.AsRandomAccessStream());

                    // El motor rechaza imágenes muy grandes: se reducen en vez de quedarse sin texto.
                    double largest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
                    double scale = Math.Min(1.0, OcrEngine.MaxImageDimension / largest);
                    BitmapTransform transform = new BitmapTransform
                    {
                        ScaledWidth = (uint)Math.Max(1, Math.Floor(decoder.PixelWidth * scale)),
                        ScaledHeight = (uint)Math.Max(1, Math.Floor(decoder.PixelHeight * scale)),
                        InterpolationMode = BitmapInterpolationMode.Fant
                    };
                    using (SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync(
                        BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, transform,
                        ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage))
                    {
                        OcrResult result = await Engine.Value.RecognizeAsync(bitmap);
                        return result.Text ?? "";
                    }
                }
            }
            catch
            {
                return "";
            }
        }
    }
}
