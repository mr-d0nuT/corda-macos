using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows;
using ComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;
using IDataObject = System.Windows.IDataObject;

namespace CuerdaWin
{
    /// <summary>
    /// Lo que se suelta sobre la cuerda. Las carpetas dan rutas; el correo y los
    /// navegadores dan "archivos virtuales", que no existen en el disco hasta que se piden.
    /// </summary>
    internal sealed class DroppedData
    {
        private const string Descriptors = "FileGroupDescriptorW";
        private const string Contents = "FileContents";
        // Medidas de FILEDESCRIPTORW
        private const int DescriptorSize = 592, AttributesAt = 36, SizeHighAt = 64, SizeLowAt = 68, NameAt = 72, NameLength = 520;

        public List<string> Files { get; } = new List<string>();
        /// <summary>No hay original que enlazar ni mover: los archivos ya son copias de Cuerda.</summary>
        public bool AlreadyCopied { get; private set; }
        public string Text { get; private set; } = "";

        public static bool CanRead(IDataObject data)
        {
            return data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent(Descriptors) || data.GetDataPresent(DataFormats.UnicodeText);
        }

        /// <summary>
        /// Qué se está arrastrando, para enseñarlo antes de soltarlo. Solo pide los nombres:
        /// el contenido de un adjunto puede tardar.
        /// </summary>
        public static Garment Preview(IDataObject data)
        {
            Garment garment;
            if (data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
            {
                garment = Garment.ForFiles(paths);
            }
            else
            {
                string text = data.GetData(DataFormats.UnicodeText) as string ?? "";
                List<(string Name, long Size, int Index)> files = Describe(data);
                garment = files.Count == 0 || IsLink(files, text)
                    ? Intake.ForText(text.Trim())
                    : Garment.ForFiles(files.Select(f => f.Name).ToArray());
            }
            garment.Undecided = true;
            return garment;
        }

        /// <summary>Un enlace arrastrado desde el navegador llega como un archivo .url: interesa la dirección.</summary>
        private static bool IsLink(List<(string Name, long Size, int Index)> files, string text)
        {
            return text.Length > 0 && files.Count == 1 && files[0].Name.EndsWith(".url", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Hay que llamarlo mientras se suelta: después, el programa de origen ya no responde.</summary>
        public static DroppedData Read(IDataObject data, FileKeeper keeper)
        {
            DroppedData dropped = new DroppedData();
            if (data.GetData(DataFormats.FileDrop) is string[] paths && paths.Length > 0)
            {
                // Los compresores sueltan archivos temporales y los borran enseguida.
                dropped.AlreadyCopied = paths.Any(IsTemporary);
                dropped.Files.AddRange(dropped.AlreadyCopied ? keeper.Copy(paths) : paths.ToList());
                return dropped;
            }

            string text = data.GetData(DataFormats.UnicodeText) as string ?? "";
            List<(string Name, long Size, int Index)> files = Describe(data);
            if (files.Count == 0 || IsLink(files, text))
            {
                dropped.Text = text.Trim();
                return dropped;
            }
            foreach ((string name, long size, int index) in files)
            {
                string path = keeper.NewCopyPath(name);
                using (FileStream file = File.Create(path)) CopyContents((ComDataObject)data, index, size, file);
                dropped.Files.Add(path);
            }
            dropped.AlreadyCopied = true;
            return dropped;
        }

        private static bool IsTemporary(string path)
        {
            string temporary = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(path).StartsWith(temporary, StringComparison.OrdinalIgnoreCase);
        }

        private static List<(string, long, int)> Describe(IDataObject data)
        {
            List<(string, long, int)> files = new List<(string, long, int)>();
            if (!data.GetDataPresent(Descriptors) || !(data.GetData(Descriptors) is MemoryStream stream)) return files;
            byte[] bytes = stream.ToArray();
            int count = bytes.Length < 4 ? 0 : BitConverter.ToInt32(bytes, 0);
            for (int i = 0; i < count && 4 + (i + 1) * DescriptorSize <= bytes.Length; i++)
            {
                int start = 4 + i * DescriptorSize;
                uint flags = BitConverter.ToUInt32(bytes, start);
                bool folder = (flags & 0x04) != 0 && (BitConverter.ToInt32(bytes, start + AttributesAt) & 0x10) != 0;
                if (folder) continue;
                long size = (flags & 0x40) == 0 ? -1 :
                    ((long)BitConverter.ToUInt32(bytes, start + SizeHighAt) << 32) | BitConverter.ToUInt32(bytes, start + SizeLowAt);
                files.Add((SafeName(Encoding.Unicode.GetString(bytes, start + NameAt, NameLength)), size, i));
            }
            return files;
        }

        /// <summary>Solo el nombre: el programa de origen no debe poder elegir la carpeta.</summary>
        internal static string SafeName(string name)
        {
            int end = name.IndexOf('\0');
            if (end >= 0) name = name.Substring(0, end);
            name = name.Substring(name.LastIndexOfAny(new[] { '\\', '/', ':' }) + 1);
            char[] invalid = Path.GetInvalidFileNameChars();
            name = string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c)).Trim(' ', '.');
            if (name.Length > 120)
            {
                string extension = Path.GetExtension(name);
                if (extension.Length > 12) extension = "";
                name = name.Substring(0, 120 - extension.Length) + extension;
            }
            return name.Length == 0 ? "archivo" : name;
        }

        private static void CopyContents(ComDataObject data, int index, long size, Stream target)
        {
            FORMATETC format = new FORMATETC
            {
                cfFormat = unchecked((short)DataFormats.GetDataFormat(Contents).Id),
                dwAspect = DVASPECT.DVASPECT_CONTENT,
                lindex = index,
                tymed = TYMED.TYMED_ISTREAM | TYMED.TYMED_HGLOBAL
            };
            data.GetData(ref format, out STGMEDIUM medium);
            try
            {
                if (medium.tymed == TYMED.TYMED_ISTREAM) CopyStream(medium.unionmember, target);
                else if (medium.tymed == TYMED.TYMED_HGLOBAL) CopyMemory(medium.unionmember, size, target);
                else throw new NotSupportedException();
            }
            finally
            {
                ReleaseStgMedium(ref medium);
            }
        }

        private static void CopyStream(IntPtr pointer, Stream target)
        {
            IStream source = (IStream)Marshal.GetObjectForIUnknown(pointer);
            // Algunos programas lo entregan con el cursor al final; otros no dejan moverlo.
            try { source.Seek(0, 0, IntPtr.Zero); }
            catch { }
            byte[] buffer = new byte[81920];
            IntPtr read = Marshal.AllocCoTaskMem(sizeof(int));
            try
            {
                while (true)
                {
                    Marshal.WriteInt32(read, 0);
                    source.Read(buffer, buffer.Length, read);
                    int count = Marshal.ReadInt32(read);
                    if (count <= 0) return;
                    target.Write(buffer, 0, count);
                }
            }
            finally
            {
                Marshal.FreeCoTaskMem(read);
            }
        }

        private static void CopyMemory(IntPtr handle, long size, Stream target)
        {
            // Windows redondea el bloque hacia arriba: manda el tamaño declarado, si lo hay.
            long available = (long)GlobalSize(handle);
            byte[] bytes = new byte[size >= 0 ? Math.Min(size, available) : available];
            IntPtr start = GlobalLock(handle);
            try { Marshal.Copy(start, bytes, 0, bytes.Length); }
            finally { GlobalUnlock(handle); }
            target.Write(bytes, 0, bytes.Length);
        }

        [DllImport("ole32.dll")] private static extern void ReleaseStgMedium(ref STGMEDIUM medium);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern UIntPtr GlobalSize(IntPtr handle);
    }
}
