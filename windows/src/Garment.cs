using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace CordaWin
{
    internal enum GarmentKind { Picture, Note, Link, File }

    /// <summary>Una prenda: cada cosa que cuelga de la cuerda.</summary>
    internal sealed class Garment
    {
        public Guid Id = Guid.NewGuid();
        public GarmentKind Kind;
        public string Title = "";
        public string Text = "";
        public DateTime HungAt = DateTime.Now;
        public bool Pinned;

        // Solo para imágenes
        /// <summary>Entera. Si se había aligerado, se vuelve a leer del archivo; null si ya no está.</summary>
        public BitmapSource Picture
        {
            get => _whole ?? (_light ? Read() : null);
            set
            {
                _whole = value;
                _light = false;
                PixelWidth = value?.PixelWidth ?? 0;
                PixelHeight = value?.PixelHeight ?? 0;
            }
        }
        private BitmapSource _whole;
        private bool _light;
        /// <summary>El tamaño de la imagen, aunque no esté entera en memoria.</summary>
        public int PixelWidth { get; private set; }
        public int PixelHeight { get; private set; }
        public bool IsWhole => _whole != null;
        public BitmapSource Thumbnail;
        /// <summary>El archivo de la imagen. Si lo han borrado, la copia de reserva.</summary>
        public string FilePath
        {
            get => !string.IsNullOrEmpty(Spare) && !File.Exists(_file) ? Spare : _file;
            set => _file = value;
        }
        private string _file;
        /// <summary>Copia de una captura que está en una carpeta del usuario: aunque la borre de allí, sigue colgada.</summary>
        public string Spare;
        /// <summary>Es una captura que solo está en la cuerda: al descolgarla, su archivo va a la papelera.</summary>
        public bool OnlyHere;
        /// <summary>El archivo es una copia en la caché de Corda, no una captura del usuario.</summary>
        public bool FileIsCached;
        public string Fingerprint = "";
        /// <summary>Null si aún no se ha leído.</summary>
        public string RecognizedText;

        // Solo para archivos y carpetas
        public string[] Files = Array.Empty<string>();
        /// <summary>De dónde salió cada original, si se ha movido a la cuerda. Si no, null.</summary>
        public string[] MovedFrom;
        /// <summary>Los archivos son copias guardadas por Corda.</summary>
        public bool FilesAreCopies;
        /// <summary>Vista previa, icono y tamaño. Se lee aparte, porque el disco puede ser lento.</summary>
        public FileLook Look = new FileLook();
        /// <summary>Aún se está arrastrando: falta saber cómo se cuelga.</summary>
        public bool Undecided;

        /// <summary>Orden de llegada. No cambia al mover la prenda por la cuerda.</summary>
        public int Turn;

        public bool HasFile => Kind == GarmentKind.File
            ? Array.Exists(Files, FileKeeper.Exists)
            : !string.IsNullOrEmpty(FilePath) && File.Exists(FilePath);

        /// <summary>Una captura entera ocupa decenas de megas en memoria. Se queda la miniatura mientras el archivo esté.</summary>
        public void Lighten()
        {
            if (_whole == null || Thumbnail == null || !HasFile) return;
            _whole = null;
            _light = true;
        }

        private BitmapSource Read()
        {
            try { return HasFile ? Pictures.Decode(File.ReadAllBytes(FilePath)) : null; }
            catch { return null; }
        }

        public static Garment ForFiles(string[] paths)
        {
            string[] names = Array.ConvertAll(paths, FileKeeper.NameOf);
            return new Garment
            {
                Kind = GarmentKind.File,
                Title = names.Length > 1 ? Texts.T("{0} y {1} más", names[0], names.Length - 1) : names[0],
                Text = string.Join("\n", names),
                Files = paths
            };
        }

        public bool Matches(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            foreach (string word in query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!Contains(Title, word) && !Contains(Text, word) && !Contains(RecognizedText, word)) return false;
            }
            return true;
        }

        private static bool Contains(string text, string word)
        {
            // Sin distinguir mayúsculas ni tildes: "camion" encuentra "Camión".
            return System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(text ?? "", word,
                System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
        }
    }
}
