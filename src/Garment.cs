using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace CuerdaWin
{
    internal enum GarmentKind { Picture, Note, Link }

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

        public bool HasFile => !string.IsNullOrEmpty(FilePath) && File.Exists(FilePath);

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
