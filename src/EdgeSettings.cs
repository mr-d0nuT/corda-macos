namespace CordaWin
{
    // Se guardan por su número: los valores nuevos, siempre al final.

    /// <summary>Lo que se regula deslizando el dedo por un borde del panel táctil.</summary>
    internal enum EdgeControl
    {
        None, Volume, Brightness, Tracks,
        /// <summary>Hacia abajo baja la cuerda y hacia arriba la recoge. Solo en los lados.</summary>
        Line
    }

    /// <summary>Lo que se hace con un doble toque en una esquina.</summary>
    internal enum EdgeAction { None, Mute, PlayPause, NextTrack, PreviousTrack, ShowLine, SearchLine, TaskView, ScreenSaver, SleepScreen, Lock }

    internal enum Edge { Left, Right, Top, Bottom }

    /// <summary>Los sitios donde cuenta un doble toque.</summary>
    internal enum TapSpot { TopLeft, TopRight, BottomLeft, BottomRight, Bottom }

    internal enum EdgeWidth { Narrow, Normal, Wide }

    /// <summary>Qué parte de los lados cuenta, desde abajo.</summary>
    internal enum EdgeArea { Whole, ThreeQuarters, Half }

    internal sealed class EdgeSettings
    {
        public bool Enabled { get; set; }
        public EdgeControl Left { get; set; } = EdgeControl.Brightness;
        public EdgeControl Right { get; set; } = EdgeControl.Volume;
        public EdgeControl Top { get; set; }
        public EdgeControl Bottom { get; set; } = EdgeControl.Tracks;
        // Vacías de fábrica: al pulsar tocando, dos toques en una esquina también son un doble clic.
        public EdgeAction TopLeft { get; set; }
        public EdgeAction TopRight { get; set; }
        public EdgeAction BottomLeft { get; set; }
        public EdgeAction BottomRight { get; set; }
        public EdgeAction BottomTap { get; set; }
        public EdgeWidth Width { get; set; } = EdgeWidth.Normal;
        public EdgeArea Area { get; set; }
        /// <summary>Ajuste fino siempre, sin mantener Ctrl.</summary>
        public bool Fine { get; set; }
        /// <summary>Solo cuenta con Mayús pulsada.</summary>
        public bool NeedsKey { get; set; }
        public bool HoldsPointer { get; set; } = true;

        public EdgeControl Control(Edge edge)
        {
            return edge switch { Edge.Left => Left, Edge.Right => Right, Edge.Top => Top, _ => Bottom };
        }

        public EdgeAction Action(TapSpot spot)
        {
            return spot switch
            {
                TapSpot.TopLeft => TopLeft,
                TapSpot.TopRight => TopRight,
                TapSpot.BottomLeft => BottomLeft,
                TapSpot.BottomRight => BottomRight,
                _ => BottomTap
            };
        }
    }
}
