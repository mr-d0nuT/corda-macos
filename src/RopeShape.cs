using System;

namespace CuerdaWin
{
    /// <summary>La curva de la cuerda: una catenaria de lado a lado de la pantalla.</summary>
    internal readonly struct RopeShape
    {
        private const double EndHeight = 17.0;
        private const double Tension = 1.2;

        private readonly double _width;
        private readonly double _sag;

        public RopeShape(double width)
        {
            _width = Math.Max(1.0, width);
            _sag = Math.Max(10.0, Math.Min(24.0, _width / 80.0));
        }

        public double HeightAt(double x)
        {
            double u = x / _width * 2.0 - 1.0;
            return EndHeight + _sag * (1.0 - (Math.Cosh(Tension * u) - 1.0) / (Math.Cosh(Tension) - 1.0));
        }

        /// <summary>Inclinación en grados: cada prenda cuelga siguiendo la cuerda.</summary>
        public double SlopeAt(double x)
        {
            return Math.Atan2(HeightAt(x + 1.0) - HeightAt(x - 1.0), 2.0) * 180.0 / Math.PI;
        }
    }
}
