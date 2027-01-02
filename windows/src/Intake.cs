using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace CordaWin
{
    /// <summary>Convierte lo que llega en prendas y decide si merece colgarse.</summary>
    internal sealed class Intake
    {
        private static readonly Regex WebAddress = new Regex(@"^https?://\S+$", RegexOptions.IgnoreCase);

        private readonly Clothesline _line;
        private readonly Settings _settings;
        private readonly string _cacheFolder;
        private readonly FileKeeper _keeper;
        private readonly EchoFilter _echoes = new EchoFilter();

        /// <summary>Una prenda nueva, lista para colgar.</summary>
        public event Action<Garment> Arrived;

        /// <param name="cacheFolder">Donde se guardan las imágenes que solo están en el portapapeles.</param>
        public Intake(Clothesline line, Settings settings, string cacheFolder, FileKeeper keeper)
        {
            _keeper = keeper;
            _line = line;
            _settings = settings;
            _cacheFolder = cacheFolder;
        }

        /// <param name="path">Archivo del usuario, o null si solo está en el portapapeles.</param>
        public void Picture(byte[] data, string path)
        {
            BitmapSource picture = Pictures.Decode(data);
            if (picture == null) return;

            string fingerprint = Pictures.Fingerprint(picture);
            Garment hanging = _line.FindPicture(fingerprint);
            if (_echoes.IsEcho(fingerprint, hanging != null, hanging != null && hanging == _line.Newest, DateTime.UtcNow))
            {
                if (path == null || hanging == null) return;
                if (hanging.FileIsCached)
                {
                    // El archivo definitivo llega el último: la prenda pasa a apuntar a él.
                    Attach(path, data, hanging);
                    hanging.Title = Path.GetFileName(path);
                    _line.NotifyEdited();
                }
                else if (hanging.FilePath != path && OnlyOnTheLine(path))
                {
                    FileKeeper.Recycle(path);   // la misma captura otra vez: ya cuelga
                }
                return;
            }

            Garment garment = new Garment { Kind = GarmentKind.Picture, Picture = picture, Fingerprint = fingerprint };
            if (path != null) Attach(path, data, garment);
            else
            {
                garment.FilePath = Save(data, ".png");
                garment.FileIsCached = true;
            }
            garment.Title = Path.GetFileName(path ?? garment.FilePath);
            Arrived?.Invoke(garment);
        }

        /// <summary>La captura se queda en su carpeta, con una copia por si la borran, o se muda a la de Corda.</summary>
        private void Attach(string path, byte[] data, Garment garment)
        {
            string own = garment.FileIsCached ? garment.FilePath : null;
            garment.FileIsCached = false;
            if (OnlyOnTheLine(path))
            {
                try
                {
                    garment.FilePath = _keeper.Take(path);
                    garment.OnlyHere = true;
                    return;
                }
                catch { }   // otro programa la tiene abierta: se queda donde está
            }
            garment.FilePath = path;
            try { garment.Spare = own ?? Save(data, Path.GetExtension(path)); }
            catch { }   // sin sitio en el disco, sigue valiendo la original
        }

        /// <summary>
        /// Solo se muda una captura recién hecha. Lo que se copia a esa carpeta, o baja a ella
        /// desde OneDrive, conserva su fecha y no se toca.
        /// </summary>
        private bool OnlyOnTheLine(string path)
        {
            if (!_settings.ScreenshotsOnlyHere) return false;
            try { return DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < TimeSpan.FromMinutes(2); }
            catch { return false; }
        }

        private string Save(byte[] data, string extension)
        {
            string path = NewCachePath(_cacheFolder, extension);
            File.WriteAllBytes(path, data);
            return path;
        }

        /// <summary>Un nombre libre en la caché, que se limpia sola de lo que ya no cuelga.</summary>
        public static string NewCachePath(string folder, string extension)
        {
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, "captura_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6) + extension);
        }

        public void Text(string text)
        {
            if (IsLink(text) ? !_settings.HangLinks : !_settings.HangNotes) return;
            if (_line.Newest != null && _line.Newest.Kind != GarmentKind.File && _line.Newest.Text == text) return;
            Arrived?.Invoke(ForText(text));
        }

        /// <summary>Archivos copiados con Ctrl + C: cuelgan como acceso directo.</summary>
        public void Files(string[] paths)
        {
            if (!_settings.HangFiles || paths.Length == 0) return;
            if (_line.Newest != null && _line.Newest.Files.AsSpan().SequenceEqual(paths)) return;
            Arrived?.Invoke(Garment.ForFiles(paths));
        }

        private static bool IsLink(string text) => WebAddress.IsMatch(text) && Uri.IsWellFormedUriString(text, UriKind.Absolute);

        public static Garment ForText(string text)
        {
            bool link = IsLink(text);
            return new Garment
            {
                Kind = link ? GarmentKind.Link : GarmentKind.Note,
                Title = link ? new Uri(text).Host : FirstLine(text),
                Text = text
            };
        }

        public static string FirstLine(string text)
        {
            string line = text.Trim().Split('\n')[0].Trim();
            return line.Length > 60 ? line.Substring(0, 60) : line;
        }
    }
}
