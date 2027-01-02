using System;
using System.Collections.Generic;
using System.IO;

namespace CordaWin
{
    /// <summary>
    /// Hasta la 2.2 la aplicación se llamaba Cuerda. Aquí se mudan sus carpetas, para que quien la
    /// tenía siga con lo suyo. Lo demás del cambio de nombre lo hace el instalador.
    /// </summary>
    internal sealed class FormerName
    {
        private readonly List<(string Former, string Folder)> _moves = new List<(string, string)>();

        /// <summary>
        /// La primera vez, la carpeta de antes pasa a llamarse como ahora. Devuelve la que hay que
        /// usar: si no se puede mudar, la de antes, y se vuelve a intentar al arrancar otra vez.
        /// </summary>
        public string Adopt(string former, string folder)
        {
            _moves.Add((former, folder));
            if (!Directory.Exists(former) || Directory.Exists(folder)) return folder;
            try
            {
                Directory.Move(former, folder);
                return folder;
            }
            catch
            {
                return former;
            }
        }

        /// <summary>Lo guardado se anotó con la ruta de antes. Dice dónde está ahora.</summary>
        public string Current(string path)
        {
            if (string.IsNullOrEmpty(path) || FileKeeper.Exists(path)) return path;
            foreach ((string former, string folder) in _moves)
            {
                if (!path.StartsWith(former + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
                string now = folder + path.Substring(former.Length);
                if (FileKeeper.Exists(now)) return now;
            }
            return path;
        }
    }
}
