using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace CordaWin
{
    /// <summary>Lo que se elige en el menú de la bandeja.</summary>
    internal sealed class Settings
    {
        public bool HangPictures { get; set; } = true;
        public bool HangNotes { get; set; } = true;
        public bool HangLinks { get; set; } = true;
        public bool HangFiles { get; set; } = true;
        /// <summary>Las capturas no se quedan en su carpeta: el archivo se guarda en la de Corda.</summary>
        public bool ScreenshotsOnlyHere { get; set; }
        public EdgeSettings Edges { get; set; } = new EdgeSettings();
        public List<CustomGesture> Gestures { get; set; } = new List<CustomGesture>();
        /// <summary>"es", "ca", "en" o null para seguir el idioma de Windows.</summary>
        public string Language { get; set; }
        public bool CheckUpdates { get; set; } = true;
        public DateTime LastUpdateCheck { get; set; }
    }

    /// <summary>
    /// Los ajustes y todo lo que cuelga, que sigue ahí al reiniciar, en %LOCALAPPDATA%\Corda.
    /// </summary>
    internal sealed class Storage
    {
        private sealed class KeptRecord
        {
            public GarmentKind Kind { get; set; }
            public string Title { get; set; }
            public string Text { get; set; }
            public string FilePath { get; set; }
            public bool FileIsCached { get; set; }
            public DateTime HungAt { get; set; }
            public bool Pinned { get; set; } = true;   // la versión 2.0 solo guardaba lo fijado
            public string[] Files { get; set; }
            public string[] MovedFrom { get; set; }
            public bool FilesAreCopies { get; set; }
            // Desde la 2.4
            public string Spare { get; set; }
            public bool OnlyHere { get; set; }
            public string Fingerprint { get; set; }
            public string RecognizedText { get; set; }
        }

        private readonly string _folder;
        private readonly Func<string, string> _current;

        /// <param name="current">Dónde está ahora un archivo guardado con la ruta de antes.</param>
        public Storage(string folder, Func<string, string> current = null)
        {
            _folder = folder;
            _current = current ?? (path => path);
            Directory.CreateDirectory(CacheFolder);
        }

        public string CacheFolder => Path.Combine(_folder, "Cache");
        public string CopiesFolder => Path.Combine(_folder, "Archivos");
        public string UpdatesFolder => Path.Combine(_folder, "Actualizacion");
        private string SettingsFile => Path.Combine(_folder, "ajustes.json");
        /// <summary>Se llama así porque hasta la 2.3 solo se guardaba lo fijado.</summary>
        private string KeptFile => Path.Combine(_folder, "fijadas.json");

        public Settings LoadSettings()
        {
            Settings settings = Load<Settings>(SettingsFile) ?? new Settings();
            settings.Edges ??= new EdgeSettings();
            settings.Gestures ??= new List<CustomGesture>();
            settings.Gestures.RemoveAll(g => g == null);
            return settings;
        }

        /// <summary>El instalador apunta en qué idioma se ha usado. Cuenta una vez, y nunca por delante del menú.</summary>
        public void TakeInstallerLanguage(Settings settings, string note)
        {
            try
            {
                if (!File.Exists(note)) return;
                if (settings.Language == null)
                {
                    settings.Language = Texts.FromInstaller(File.ReadAllText(note));
                    SaveSettings(settings);
                }
                File.Delete(note);
            }
            catch { }
        }
        public void SaveSettings(Settings settings) => Save(SettingsFile, settings);

        public void SaveKept(IEnumerable<Garment> kept)
        {
            List<KeptRecord> records = new List<KeptRecord>();
            foreach (Garment g in kept)
            {
                records.Add(new KeptRecord
                {
                    Pinned = g.Pinned, Files = g.Files, MovedFrom = g.MovedFrom, FilesAreCopies = g.FilesAreCopies,
                    Kind = g.Kind, Title = g.Title, Text = g.Text,
                    FilePath = g.FilePath, FileIsCached = g.FileIsCached, HungAt = g.HungAt,
                    Spare = g.Spare, OnlyHere = g.OnlyHere, Fingerprint = g.Fingerprint, RecognizedText = g.RecognizedText
                });
            }
            Save(KeptFile, records);
        }

        /// <summary>Las imágenes se leen a la vez en todos los núcleos: con cientos colgadas, una detrás de otra tardaría.</summary>
        public List<Garment> LoadKept()
        {
            List<KeptRecord> records = Load<List<KeptRecord>>(KeptFile) ?? new List<KeptRecord>();
            // Las que se quedan enteras en memoria son las últimas en llegar.
            HashSet<KeptRecord> recent = new HashSet<KeptRecord>(records.Where(r => r.Kind == GarmentKind.Picture)
                .OrderByDescending(r => r.HungAt).Take(Clothesline.WholePictures));
            Garment[] garments = new Garment[records.Count];
            Parallel.For(0, records.Count, i => garments[i] = Restore(records[i], recent.Contains(records[i])));
            return garments.Where(g => g != null).ToList();
        }

        private Garment Restore(KeptRecord r, bool whole)
        {
            Garment g = new Garment
            {
                Kind = r.Kind, Title = r.Title ?? "", Text = r.Text ?? "", Pinned = r.Pinned,
                FilePath = _current(r.FilePath), FileIsCached = r.FileIsCached, HungAt = r.HungAt,
                Spare = _current(r.Spare), OnlyHere = r.OnlyHere, RecognizedText = r.RecognizedText,
                Files = Array.ConvertAll(r.Files ?? Array.Empty<string>(), path => _current(path)), MovedFrom = r.MovedFrom, FilesAreCopies = r.FilesAreCopies
            };
            // Un archivo que falta no se descarta: puede estar en un disco sin conectar.
            if (g.Kind == GarmentKind.File) return g.Files.Length > 0 ? g : null;
            if (g.Kind != GarmentKind.Picture) return g;
            BitmapSource picture = Decode(g.FilePath) ?? Decode(g.Spare);
            if (picture == null) return null;
            g.Picture = picture;
            g.Fingerprint = string.IsNullOrEmpty(r.Fingerprint) ? Pictures.Fingerprint(picture) : r.Fingerprint;
            g.Thumbnail = GarmentArt.Thumbnail(g);
            if (!whole) g.Lighten();
            return g;
        }

        private static BitmapSource Decode(string path)
        {
            try { return File.Exists(path) ? Pictures.Decode(File.ReadAllBytes(path)) : null; }
            catch { return null; }
        }

        /// <summary>Borra de la caché las copias de sesiones anteriores que ya no cuelgan.</summary>
        public void CleanCache(ICollection<string> keep)
        {
            try
            {
                foreach (string file in Directory.GetFiles(CacheFolder, "captura_*"))
                {
                    if (keep.Contains(file) || File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-1)) continue;
                    try { File.Delete(file); }
                    catch { }
                }
            }
            catch { }
        }

        private static T Load<T>(string file) where T : class
        {
            try { return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file)) : null; }
            catch { return null; }   // archivo dañado: se empieza de cero
        }

        private static void Save(string file, object value)
        {
            try
            {
                // Se escribe aparte y se sustituye, para no dejarlo a medias si se apaga el equipo.
                string draft = file + ".tmp";
                File.WriteAllText(draft, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(draft, file, true);
            }
            catch { }
        }
    }
}
