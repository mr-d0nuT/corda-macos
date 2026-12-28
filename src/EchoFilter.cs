using System;
using System.Collections.Generic;

namespace CuerdaWin
{
    /// <summary>
    /// Reconoce los ecos de una misma captura. La herramienta Recortes escribe cada
    /// recorte dos veces en el portapapeles y además lo guarda como archivo: sin este
    /// filtro, una captura colgaría tres prendas.
    /// </summary>
    internal sealed class EchoFilter
    {
        /// <summary>Margen para la segunda copia y el archivo, que pueden tardar en un disco lento.</summary>
        public static readonly TimeSpan WhileHanging = TimeSpan.FromSeconds(12);
        /// <summary>Si ya se ha descolgado, solo se callan los ecos inmediatos: volver a copiarla la cuelga.</summary>
        public static readonly TimeSpan AfterTakenDown = TimeSpan.FromSeconds(3);

        private readonly Dictionary<string, DateTime> _seen = new Dictionary<string, DateTime>();

        public bool IsEcho(string fingerprint, bool hanging, bool newest, DateTime now)
        {
            if (string.IsNullOrEmpty(fingerprint)) return false;
            foreach (string old in new List<string>(_seen.Keys))
            {
                if (now - _seen[old] > WhileHanging) _seen.Remove(old);
            }

            bool echo = newest;
            if (_seen.TryGetValue(fingerprint, out DateTime last))
                echo |= now - last <= (hanging ? WhileHanging : AfterTakenDown);
            _seen[fingerprint] = now;
            return echo;
        }
    }
}
