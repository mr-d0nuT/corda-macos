using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

namespace CuerdaWin
{
    /// <summary>Vigila las carpetas donde Windows guarda las capturas (Win + Impr Pant y Recortes).</summary>
    internal sealed class ScreenshotInbox : IDisposable
    {
        private static readonly HashSet<string> Extensions =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".bmp" };

        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();

        /// <summary>Ruta y contenido de una captura ya escrita del todo. Llega desde otro hilo.</summary>
        public event Action<string, byte[]> ScreenshotSaved;

        public ScreenshotInbox(IEnumerable<string> folders)
        {
            HashSet<string> watched = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string folder in folders)
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
                if (!watched.Add(full)) continue;
                try
                {
                    FileSystemWatcher watcher = new FileSystemWatcher(full) { NotifyFilter = NotifyFilters.FileName };
                    watcher.Created += (s, e) => Receive(e.FullPath);
                    watcher.EnableRaisingEvents = true;
                    _watchers.Add(watcher);
                }
                catch { }   // carpeta de red desconectada o sin permiso
            }
        }

        public static IEnumerable<string> DefaultFolders()
        {
            string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            yield return Native.ScreenshotsFolder();
            yield return Path.Combine(pictures, "Screenshots");
            yield return Path.Combine(pictures, "Capturas de pantalla");
        }

        private async void Receive(string path)
        {
            try
            {
                if (!Extensions.Contains(Path.GetExtension(path))) return;
                byte[] data = await ReadWhenReady(path);
                if (data != null) ScreenshotSaved?.Invoke(path, data);
            }
            catch { }
        }

        /// <summary>El aviso llega al crearse el archivo, cuando aún se está escribiendo.</summary>
        private static async Task<byte[]> ReadWhenReady(string path)
        {
            for (int wait = 120; wait <= 960; wait += 120)
            {
                await Task.Delay(wait);
                try
                {
                    using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (file.Length == 0) continue;
                        byte[] data = new byte[file.Length];
                        file.ReadExactly(data);
                        return data;
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return null;
        }

        public void Dispose()
        {
            foreach (FileSystemWatcher watcher in _watchers) watcher.Dispose();
        }
    }
}
