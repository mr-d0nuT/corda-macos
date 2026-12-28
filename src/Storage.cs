using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CuerdaWin
{
    /// <summary>Lo que se elige en el menú de la bandeja.</summary>
    internal sealed class Settings
    {
        public bool HangPictures { get; set; } = true;
        public bool HangNotes { get; set; } = true;
        public bool HangLinks { get; set; } = true;
    }

    /// <summary>
    /// Ajustes y prendas fijadas, en %LOCALAPPDATA%\Cuerda. Lo que no se fija no se
    /// guarda: desaparece al cerrar la aplicación.
    /// </summary>
    internal sealed class Storage
    {
        private sealed class PinnedRecord
        {
            public GarmentKind Kind { get; set; }
            public string Title { get; set; }
            public string Text { get; set; }
            public string FilePath { get; set; }
            public bool FileIsCached { get; set; }
            public DateTime HungAt { get; set; }
        }

        private readonly string _folder;

        public Storage(string folder)
        {
            _folder = folder;
            Directory.CreateDirectory(CacheFolder);
        }

        public string CacheFolder => Path.Combine(_folder, "Cache");
        private string SettingsFile => Path.Combine(_folder, "ajustes.json");
        private string PinnedFile => Path.Combine(_folder, "fijadas.json");

        public Settings LoadSettings() => Load<Settings>(SettingsFile) ?? new Settings();
        public void SaveSettings(Settings settings) => Save(SettingsFile, settings);

        public void SavePinned(IEnumerable<Garment> pinned)
        {
            List<PinnedRecord> records = new List<PinnedRecord>();
            foreach (Garment g in pinned)
            {
                records.Add(new PinnedRecord
                {
                    Kind = g.Kind, Title = g.Title, Text = g.Text,
                    FilePath = g.FilePath, FileIsCached = g.FileIsCached, HungAt = g.HungAt
                });
            }
            Save(PinnedFile, records);
        }

        public List<Garment> LoadPinned()
        {
            List<Garment> garments = new List<Garment>();
            foreach (PinnedRecord r in Load<List<PinnedRecord>>(PinnedFile) ?? new List<PinnedRecord>())
            {
                Garment g = new Garment
                {
                    Kind = r.Kind, Title = r.Title ?? "", Text = r.Text ?? "", Pinned = true,
                    FilePath = r.FilePath, FileIsCached = r.FileIsCached, HungAt = r.HungAt
                };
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
