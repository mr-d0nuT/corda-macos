using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CuerdaWin
{
    /// <summary>Cómo se presenta un archivo: su icono o miniatura de Windows y una línea de detalle.</summary>
    internal static class FileLook
    {
        private const int IconSize = 128;

        public static string Describe(string[] paths)
        {
            if (paths.Length > 1) return paths.Length + " elementos";
            try
            {
                if (Directory.Exists(paths[0])) return "Carpeta";
                FileInfo file = new FileInfo(paths[0]);
                if (!file.Exists) return "No está en su sitio";
                string type = file.Extension.TrimStart('.').ToUpperInvariant();
                return (type.Length == 0 || type.Length > 6 ? "Archivo" : type) + " · " + Size(file.Length);
            }
            catch
            {
                return "Archivo";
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

        /// <summary>Imagen congelada, o null si Windows no da ninguna. Puede tardar: mejor fuera del hilo principal.</summary>
        public static BitmapSource Icon(string path)
        {
            IntPtr bitmap = IntPtr.Zero;
            try
            {
                Guid id = typeof(IShellItemImageFactory).GUID;
                SHCreateItemFromParsingName(path, IntPtr.Zero, ref id, out IShellItemImageFactory factory);
                factory.GetImage(new NativeSize { Width = IconSize, Height = IconSize }, 0, out bitmap);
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
