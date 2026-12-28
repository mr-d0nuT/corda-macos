using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace CuerdaWin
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
        public BitmapSource Picture;
        public BitmapSource Thumbnail;
        public string FilePath;
        /// <summary>El archivo es una copia en la caché de Cuerda, no una captura del usuario.</summary>
        public bool FileIsCached;
        public string Fingerprint = "";
        public string RecognizedText = "";

        // Solo para archivos y carpetas
        public string[] Files = Array.Empty<string>();
        /// <summary>De dónde salió cada original, si se ha movido a la cuerda. Si no, null.</summary>
        public string[] MovedFrom;
        /// <summary>Los archivos son copias guardadas por Cuerda.</summary>
        public bool FilesAreCopies;
        /// <summary>Vista previa, icono y tamaño. Se lee aparte, porque el disco puede ser lento.</summary>
        public FileLook Look = new FileLook();
        /// <summary>Aún se está arrastrando: falta saber cómo se cuelga.</summary>
        public bool Undecided;

        /// <summary>Orden de llegada. No cambia al mover la prenda por la cuerda.</summary>
        public int Turn;

        /// <summary>Sigue colgada al reiniciar y ninguna prenda nueva la empuja.</summary>
        public bool Stays => Pinned || MovedFrom != null || FilesAreCopies;

        public bool HasFile => Kind == GarmentKind.File
            ? Array.Exists(Files, FileKeeper.Exists)
            : !string.IsNullOrEmpty(FilePath) && File.Exists(FilePath);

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
