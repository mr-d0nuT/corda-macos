using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace CuerdaWin
{
    /// <summary>Convierte lo que llega en prendas y decide si merece colgarse.</summary>
    internal sealed class Intake
    {
        private static readonly Regex WebAddress = new Regex(@"^https?://\S+$", RegexOptions.IgnoreCase);

        private readonly Clothesline _line;
        private readonly Settings _settings;
        private readonly string _cacheFolder;
        private readonly EchoFilter _echoes = new EchoFilter();

        /// <summary>Una prenda nueva, lista para colgar.</summary>
        public event Action<Garment> Arrived;

        public Intake(Clothesline line, Settings settings, string cacheFolder)
        {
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
                // El archivo definitivo llega el último: la prenda pasa a apuntar a él.
                if (path != null && hanging != null && hanging.FileIsCached)
                {
                    hanging.FilePath = path;
                    hanging.FileIsCached = false;
                    hanging.Title = Path.GetFileName(path);
                }
                return;
            }

            bool cached = path == null;
            if (cached)
            {
                Directory.CreateDirectory(_cacheFolder);
                path = Path.Combine(_cacheFolder, "captura_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png");
                File.WriteAllBytes(path, data);
            }
            Arrived?.Invoke(new Garment
            {
                Kind = GarmentKind.Picture,
                Title = Path.GetFileName(path),
                Picture = picture,
                FilePath = path,
                FileIsCached = cached,
                Fingerprint = fingerprint
            });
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
