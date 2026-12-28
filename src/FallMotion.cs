using System;
using System.Windows.Media;

namespace CuerdaWin
{
    /// <summary>
    /// Cómo cae una prenda al descolgarla. Primero se abre la pinza de la derecha y la
    /// tela gira colgada de la otra; al soltarse también esa, cae por su peso, dando
    /// vueltas y ondeando, y se desvanece antes de llegar abajo.
    /// </summary>
    internal static class FallMotion
    {
        private const double SwingTime = 0.17;
        private const double DropTime = 0.68;
        public const double Duration = SwingTime + DropTime;

        private const double SwingAngle = 24.0;     // grados al abrirse la segunda pinza
        private const double Gravity = 2350.0;      // puntos/s²
        private const double PinTime = 0.24;

        /// <summary>Lo más abajo que llega el punto de cuelgue.</summary>
        public const double Depth = 0.5 * Gravity * DropTime * DropTime;

        /// <param name="hanging">Postura que tenía colgada; el movimiento parte justo de ella.</param>
        /// <param name="pinOffset">Distancia de las pinzas al centro.</param>
        public static Matrix ClothAt(double time, Matrix hanging, double pinOffset)
        {
            double swing = Math.Min(1.0, time / SwingTime);
            double angle = SwingAngle * swing * swing;
            double falling = Math.Max(0.0, time - SwingTime);

            // Sigue girando con la velocidad que llevaba, cada vez menos por el aire.
            double spin = 2.0 * SwingAngle / SwingTime;
            angle += spin * 0.22 * (1.0 - Math.Exp(-falling / 0.22));

            Matrix m = Matrix.Identity;
            m.Skew(Math.Sin(falling * 15.0) * 8.0 * Math.Min(1.0, falling * 5.0), 0);
            m.Append(hanging);
            System.Windows.Point held = hanging.Transform(new System.Windows.Point(-pinOffset, 0));
            m.RotateAt(angle, held.X, held.Y);
            m.Translate(-46.0 * falling + 9.0 * Math.Sin(falling * 8.0), 0.5 * Gravity * falling * falling);
            return m;
        }

        public static double ClothOpacity(double time)
        {
            double k = Math.Max(0.0, Math.Min(1.0, (time - SwingTime - DropTime * 0.45) / (DropTime * 0.55)));
            return 1.0 - k * k * (3.0 - 2.0 * k);
        }

        /// <summary>Cada pinza da un saltito al abrirse y desaparece. Devuelve su avance, de 0 a 1.</summary>
        public static double PinProgress(double time, bool right)
        {
            return Math.Max(0.0, Math.Min(1.0, (time - (right ? 0.0 : SwingTime)) / PinTime));
        }
    }
}
