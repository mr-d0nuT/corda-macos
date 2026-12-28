using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;
using Imaging = Windows.Graphics.Imaging;
using static CuerdaWin.Texts;

namespace CuerdaWin
{
    /// <summary>Con qué forma cuelga un archivo.</summary>
    internal enum FileShape { Sheet, Page, Photo, Folder }

    /// <summary>
    /// Cómo se ve un archivo: la primera página si es un documento, la miniatura si es una
    /// foto o un vídeo y, si no hay nada mejor, su icono. Lee del disco: fuera del hilo principal.
    /// </summary>
    internal sealed class FileLook
    {
        private const int IconSize = 128;
        private const int PreviewSize = 512;
        /// <summary>Lo más ancha que cuelga una foto.</summary>
        public const double PhotoWidth = 134;
        private static readonly string[] TextTypes =
        {
            ".txt", ".md", ".csv", ".log", ".json", ".xml", ".html", ".css", ".js", ".ts", ".cs", ".py", ".java",
            ".c", ".cpp", ".h", ".sql", ".ini", ".yml", ".yaml", ".toml", ".ps1", ".sh", ".bat", ".srt"
        };
        private static readonly string[] PhotoTypes =
        {
            ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".avif", ".tif", ".tiff", ".svg", ".raw", ".cr2", ".nef"
        };
        private static readonly string[] VideoTypes = { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".m4v" };

        public FileShape Shape = FileShape.Sheet;
        public BitmapSource Picture;
        /// <summary>El comienzo de un documento de texto, para dibujarlo en la hoja.</summary>
        public string PageText = "";
        public string Detail = "";
        public bool Missing;

        public static bool IsVideo(string path) => VideoTypes.Contains(Extension(path));

        private static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();

        /// <summary>
        /// Lee en un hilo propio, que se cierra al acabar. WPF deja una ventana oculta en cada
        /// hilo en que crea una imagen: en los de Task.Run nadie la cierra, y al salir falla.
        /// </summary>
        public static Task<FileLook> ReadAsync(string[] paths)
        {
            TaskCompletionSource<FileLook> done = new TaskCompletionSource<FileLook>(TaskCreationOptions.RunContinuationsAsynchronously);
            Thread thread = new Thread(() =>
            {
                FileLook look = new FileLook();
                try { look = Read(paths); }
                catch { }
                finally
                {
                    Dispatcher.CurrentDispatcher.InvokeShutdown();
                    done.SetResult(look);
                }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);   // lo piden las vistas previas de Windows
            thread.Start();
            return done.Task;
        }

        internal static FileLook Read(string[] paths)
        {
            string path = paths[0];
            FileLook look = new FileLook { Detail = Describe(paths) };
            look.Load(path);
            // Reducir ahora y con calidad: al dibujar, la letra pequeña saldría a trozos.
            if (look.Picture != null)
                look.Picture = look.Shape == FileShape.Sheet
                    ? Pictures.Shrink(look.Picture, IconSize * 0.6, IconSize * 0.6)
                    : Pictures.Shrink(look.Picture, PhotoWidth * GarmentArt.Detail, 92 * GarmentArt.Detail);
            return look;
        }

        private void Load(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Shape = FileShape.Folder;
                    return;
                }
                if (!File.Exists(path))
                {
                    Missing = true;
                    return;
                }
                // Un archivo que solo está en la nube se descargaría entero al abrirlo.
                if (!IsOnlineOnly(path)) ReadPage(path);
                if (Shape == FileShape.Page) return;
                if (PhotoTypes.Contains(Extension(path)) && !IsOnlineOnly(path)) Picture = Original(path);
                if (Picture != null)
                {
                    Shape = FileShape.Photo;
                    return;
                }

                Picture = FromShell(path, PreviewSize, true);
                if (Picture != null)
                    Shape = PhotoTypes.Contains(Extension(path)) || IsVideo(path) ? FileShape.Photo : FileShape.Page;
                else
                    Picture = FromShell(path, IconSize, false);
            }
            catch { }
        }

        /// <summary>
        /// La propia foto, no la miniatura que guarda Windows, que viene comprimida. Sale ya
        /// derecha y con sus colores. Null si no se puede leer: entonces sirve la de Windows.
        /// </summary>
        private static BitmapSource Original(string path)
        {
            try
            {
                // En otro hilo solo se sacan los píxeles; la imagen se crea en este.
                (byte[] pixels, int width, int height) = Task.Run(async () =>
                {
                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        Imaging.BitmapDecoder decoder = await Imaging.BitmapDecoder.CreateAsync(file.AsRandomAccessStream());
                        // Se deja margen para que la última reducción, la más cuidada, la haga Shrink.
                        double scale = Math.Min(1.0, 1600.0 / Math.Max(decoder.PixelWidth, decoder.PixelHeight));
                        Imaging.BitmapTransform transform = new Imaging.BitmapTransform
                        {
                            ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale)),
                            ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale)),
                            InterpolationMode = Imaging.BitmapInterpolationMode.Fant
                        };
                        Imaging.PixelDataProvider data = await decoder.GetPixelDataAsync(Imaging.BitmapPixelFormat.Bgra8,
                            Imaging.BitmapAlphaMode.Premultiplied, transform, Imaging.ExifOrientationMode.RespectExifOrientation,
                            Imaging.ColorManagementMode.ColorManageToSRgb);
                        // Una foto girada por la cámara sale con el ancho y el alto cambiados.
                        bool turned = decoder.OrientedPixelWidth != decoder.PixelWidth;
                        return (data.DetachPixelData(), (int)(turned ? transform.ScaledHeight : transform.ScaledWidth),
                            (int)(turned ? transform.ScaledWidth : transform.ScaledHeight));
                    }
                }).GetAwaiter().GetResult();
                BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
                image.Freeze();
                return image;
            }
            catch
            {
                return null;
            }
        }

        internal static string Describe(string[] paths)
        {
            if (paths.Length > 1) return T("{0} elementos", paths.Length);
            try
            {
                if (Directory.Exists(paths[0])) return T("Carpeta");
                FileInfo file = new FileInfo(paths[0]);
                return file.Exists ? Size(file.Length) : T("No está en su sitio");
            }
            catch
            {
                return "";
            }
        }

        internal static string Size(long bytes)
        {
            string[] units = { "bytes", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024; unit++; }
            return value.ToString(unit == 0 || value >= 100 ? "0" : "0.#") + " " + units[unit];
        }

        private static bool IsOnlineOnly(string path)
        {
            const int recallOnOpen = 0x40000, recallOnAccess = 0x400000;
            int attributes = (int)File.GetAttributes(path);
            return (attributes & (recallOnOpen | recallOnAccess | (int)System.IO.FileAttributes.Offline)) != 0;
        }

        // ---------------------------------------------------------------- primera página

        private void ReadPage(string path)
        {
            try
            {
                string type = Extension(path);
                if (type == ".pdf") Picture = Pictures.Decode(Task.Run(() => FirstPdfPage(path)).GetAwaiter().GetResult());
                else if (type == ".docx") PageText = WordText(path);
                else if (TextTypes.Contains(type)) PageText = StartOf(path);
            }
            catch { }   // dañado, protegido o en uso: se queda con el icono
            if (Picture != null || PageText.Length > 0) Shape = FileShape.Page;
        }

        private static async Task<byte[]> FirstPdfPage(string path)
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(path).AsTask().ConfigureAwait(false);
            PdfDocument document = await PdfDocument.LoadFromFileAsync(file).AsTask().ConfigureAwait(false);
            if (document.PageCount == 0) return null;
            using (PdfPage page = document.GetPage(0))
            using (InMemoryRandomAccessStream image = new InMemoryRandomAccessStream())
            {
                PdfPageRenderOptions options = new PdfPageRenderOptions { DestinationWidth = PreviewSize * 3 };
                await page.RenderToStreamAsync(image, options).AsTask().ConfigureAwait(false);
                using (Stream source = image.AsStreamForRead())
                using (MemoryStream copy = new MemoryStream())
                {
                    source.Position = 0;
                    source.CopyTo(copy);
                    return copy.ToArray();
                }
            }
        }

        /// <summary>El texto de un Word, sin formato. Un .docx es un .zip con un XML dentro.</summary>
        private static string WordText(string path)
        {
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Read))
            {
                ZipArchiveEntry entry = zip.GetEntry("word/document.xml");
                if (entry == null) return "";
                using (StreamReader reader = new StreamReader(entry.Open()))
                {
                    char[] start = new char[60000];
                    string xml = new string(start, 0, reader.ReadBlock(start, 0, start.Length));
                    int body = xml.IndexOf("<w:body", StringComparison.Ordinal);
                    if (body > 0) xml = xml.Substring(body);
                    xml = Regex.Replace(xml, @"</w:p>|<w:br\s*/>", "\n");
                    xml = Regex.Replace(xml, @"<w:instrText.*?</w:instrText>", "", RegexOptions.Singleline);
                    return Clip(System.Net.WebUtility.HtmlDecode(Regex.Replace(xml, @"<[^>]*>?", "")));
                }
            }
        }

        private static string StartOf(string path)
        {
            byte[] bytes = new byte[6000];
            int count;
            using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                count = file.Read(bytes, 0, bytes.Length);
            string text;
            using (StreamReader reader = new StreamReader(new MemoryStream(bytes, 0, count), Encoding.UTF8, true)) text = reader.ReadToEnd();
            // Sin contar un carácter partido al final, un archivo que no es UTF-8 suele ser de Windows de los de antes.
            if (text.TrimEnd('\uFFFD').Contains('\uFFFD')) text = Encoding.Latin1.GetString(bytes, 0, count);
            return text.Contains('\0') ? "" : Clip(text);
        }

        private static string Clip(string text)
        {
            text = text.Replace("\r\n", "\n").Replace('\t', ' ').Trim();
            return text.Length > 1600 ? text.Substring(0, 1600) : text;
        }

        // ---------------------------------------------------------------- imágenes de Windows

        private static BitmapSource FromShell(string path, int size, bool onlyPreview)
        {
            const int thumbnailOnly = 0x8;
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                Guid id = typeof(IShellItemImageFactory).GUID;
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref id, out IShellItemImageFactory factory);
                factory.GetImage(new NativeSize { Width = size, Height = size }, onlyPreview ? thumbnailOnly : 0, out bitmap);
                return Convert(bitmap);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            }
        }

        /// <summary>Lee los píxeles a mano para no perder la transparencia.</summary>
        private static BitmapSource Convert(IntPtr bitmap)
        {
            GetObject(bitmap, Marshal.SizeOf<NativeBitmap>(), out NativeBitmap info);
            BitmapHeader header = new BitmapHeader
            {
                Size = Marshal.SizeOf<BitmapHeader>(),
                Width = info.Width, Height = -info.Height,   // negativo: de arriba abajo
                Planes = 1, BitCount = 32
            };
            byte[] pixels = new byte[info.Width * info.Height * 4];
            IntPtr screen = GetDC(IntPtr.Zero);
            try
            {
                if (GetDIBits(screen, bitmap, 0, (uint)info.Height, pixels, ref header, 0) == 0) return null;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, screen);
            }
            bool transparency = false;
            for (int i = 3; i < pixels.Length && !transparency; i += 4) transparency = pixels[i] != 0;
            BitmapSource image = BitmapSource.Create(info.Width, info.Height, 96, 96,
                transparency ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, pixels, info.Width * 4);
            image.Freeze();
            return image;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeSize { public int Width; public int Height; }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeBitmap
        {
            public int Type, Width, Height, Stride;
            public short Planes, BitsPixel;
            public IntPtr Bits;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, ImageSize, XPerMeter, YPerMeter, Used, Important;
        }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            void GetImage(NativeSize size, int flags, out IntPtr bitmap);
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IShellItemImageFactory item);
        [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr handle, int size, out NativeBitmap info);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr dc, IntPtr bitmap, uint start, uint lines, byte[] bits, ref BitmapHeader header, uint usage);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
