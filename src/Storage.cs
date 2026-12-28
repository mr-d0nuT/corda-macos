using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CordaWin
{
    /// <summary>Lo que se elige en el menú de la bandeja.</summary>
    internal sealed class Settings
    {
        public bool HangPictures { get; set; } = true;
        public bool HangNotes { get; set; } = true;
        public bool HangLinks { get; set; } = true;
        public bool HangFiles { get; set; } = true;
        /// <summary>"es", "ca" o null para seguir el idioma de Windows.</summary>
        public string Language { get; set; }
        public bool CheckUpdates { get; set; } = true;
        public DateTime LastUpdateCheck { get; set; }
    }

    /// <summary>
    /// Ajustes, prendas fijadas y archivos movidos o copiados a la cuerda, en
    /// %LOCALAPPDATA%\Corda. Lo demás no se guarda: desaparece al cerrar la aplicación.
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
        private string KeptFile => Path.Combine(_folder, "fijadas.json");

        public Settings LoadSettings() => Load<Settings>(SettingsFile) ?? new Settings();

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
                    FilePath = g.FilePath, FileIsCached = g.FileIsCached, HungAt = g.HungAt
                });
            }
            Save(KeptFile, records);
        }

        public List<Garment> LoadKept()
        {
            List<Garment> garments = new List<Garment>();
            foreach (KeptRecord r in Load<List<KeptRecord>>(KeptFile) ?? new List<KeptRecord>())
            {
                Garment g = new Garment
                {
                    Kind = r.Kind, Title = r.Title ?? "", Text = r.Text ?? "", Pinned = r.Pinned,
                    FilePath = _current(r.FilePath), FileIsCached = r.FileIsCached, HungAt = r.HungAt,
                    Files = Array.ConvertAll(r.Files ?? Array.Empty<string>(), path => _current(path)), MovedFrom = r.MovedFrom, FilesAreCopies = r.FilesAreCopies
                };
                // Un archivo que falta no se descarta: puede estar en un disco sin conectar.
                if (g.Kind == GarmentKind.File && g.Files.Length == 0) continue;
                if (g.Kind == GarmentKind.Picture)
                {
                    try { g.Picture = g.HasFile ? Pictures.Decode(File.ReadAllBytes(g.FilePath)) : null; }
                    catch { }
                    if (g.Picture == null) continue;
                    g.Fingerprint = Pictures.Fingerprint(g.Picture);
                }
                garments.Add(g);
            }
            return garments;
        }

        /// <summary>Borra de la caché las copias de sesiones anteriores que ya no cuelgan.</summary>
        public void CleanCache(ICollection<string> keep)
        {
            try
            {
                foreach (string file in Directory.GetFiles(CacheFolder, "captura_*.png"))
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
