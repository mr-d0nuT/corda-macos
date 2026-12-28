using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace CuerdaWin
{
    /// <summary>
    /// Una pinza de madera vista de frente y girada un poco, para que se vea el canto. Son
    /// dos dibujos: la pala de atrás va detrás de la prenda y de la cuerda; la de delante,
    /// con el muelle, por encima. El origen es el punto de la cuerda que abraza.
    /// </summary>
    internal static class ClothesPin
    {
        private const double Axis = -8.0;           // altura del muelle, sobre el que giran las palas
        private const double Turn = 0.62;           // cuánto desplaza la profundidad hacia un lado
        private const double Raise = 0.2;           // y hacia arriba: se mira un poco desde lo alto
        private const double Spread = 0.27;         // cuánto se separan las puntas al abrirla

        /// <summary>Perfil de una pala, de arriba abajo: altura, cara de fuera, cara de dentro y media anchura.</summary>
        private static readonly (double Y, double Out, double In, double Half)[] Profile =
        {
            (-20.0, 5.6, 4.0, 3.1), (-19.2, 6.1, 3.8, 4.1), (-11.0, 4.9, 1.9, 4.2), (-8.0, 4.0, 1.4, 4.2),
            (-5.0, 4.5, 1.1, 4.2), (-2.0, 4.4, 0.6, 4.2), (0.0, 4.3, 1.5, 4.2), (2.0, 4.1, 0.6, 4.1),
            (3.5, 3.9, 0.2, 4.1), (13.2, 2.2, 0.2, 3.7), (14.0, 1.6, 0.4, 2.9)
        };

        private readonly struct Tones
        {
            public readonly Color Light, Face, Inside, Side, Line;

            public Tones(bool pinned)
            {
                Light = pinned ? Color.FromRgb(246, 142, 116) : Color.FromRgb(252, 228, 184);
                Face = pinned ? Color.FromRgb(220, 88, 64) : Color.FromRgb(236, 199, 142);
                Inside = pinned ? Color.FromRgb(170, 58, 40) : Color.FromRgb(196, 150, 94);
                Side = pinned ? Color.FromRgb(146, 44, 30) : Color.FromRgb(174, 124, 70);
                Line = pinned ? Color.FromRgb(96, 26, 16) : Color.FromRgb(108, 72, 34);
            }
        }

        /// <param name="open">0 cerrada, 1 abierta del todo.</param>
        public static void DrawBack(DrawingContext dc, bool pinned, double open)
        {
            Tones t = new Tones(pinned);
            // De la pala de atrás se ve su cara de dentro, en sombra, y el canto.
            dc.DrawGeometry(Theme.Brush(t.Inside), Edge(t), Face(1, open, p => p.In));
            dc.DrawGeometry(Theme.Brush(t.Side), Edge(t), Side(1, open));
            dc.DrawGeometry(Theme.Brush(t.Light), Edge(t), Cap(1, open));
        }

        public static void DrawFront(DrawingContext dc, bool pinned, double open)
        {
            Tones t = new Tones(pinned);
            Geometry face = Face(-1, open, p => p.Out), side = Side(-1, open);
            for (int i = 0; i < 3; i++)
            {
                // Sombra sobre la prenda, más suave cuanto más lejos.
                dc.PushTransform(new TranslateTransform(1.0 + i * 0.7, 1.2 + i * 0.8));
                dc.DrawGeometry(Theme.Brush(24, 0, 0, 0), null, face);
                dc.DrawGeometry(Theme.Brush(24, 0, 0, 0), null, side);
                dc.Pop();
            }
            DrawCoil(dc);
            dc.DrawGeometry(Theme.Brush(t.Side), Edge(t), side);
            dc.DrawGeometry(Theme.Brush(t.Light), Edge(t), Cap(-1, open));
            LinearGradientBrush wood = new LinearGradientBrush(t.Light, t.Face, new Point(0, 0), new Point(0.75, 0.55));
            wood.Freeze();
            dc.DrawGeometry(wood, Edge(t), face);

            // Vetas a lo largo de la cara y el brillo del borde iluminado
            Pen grain = new Pen(Theme.Brush(80, t.Side.R, t.Side.G, t.Side.B), 0.5);
            Pen shine = Round(Theme.Brush(170, 255, 252, 242), 0.7);
            Point At(double x, int row) => Project(x, Profile[row].Y, -Profile[row].Out, -1, open);
            dc.DrawLine(grain, At(-0.9, 1), At(-0.6, 2));
            dc.DrawLine(grain, At(1.9, 1), At(1.5, 2));
            dc.DrawLine(grain, At(-0.7, 5), At(-0.9, 9));
            dc.DrawLine(grain, At(1.7, 4), At(1.2, 9));
            dc.DrawLine(shine, At(-3.2, 1), At(-3.3, 2));
            dc.DrawLine(shine, At(-3.3, 5), At(-2.9, 9));

            // El alambre cruza la cara por su muesca y entra por el canto hasta el muelle.
            Point left = At(-4.5, 3), right = At(4.4, 3), coil = Project(4.4, Axis, 0, 0, 0);
            StreamGeometry wire = new StreamGeometry();
            using (StreamGeometryContext c = wire.Open())
            {
                c.BeginFigure(left, false, false);
                c.LineTo(right, true, true);
                c.LineTo(coil + new Vector(0, -1.7), true, true);
            }
            wire.Freeze();
            dc.DrawGeometry(null, Round(Theme.Brush(Color.FromRgb(78, 80, 88)), 2.3), wire);
            dc.DrawGeometry(null, Round(Theme.Brush(Color.FromRgb(188, 192, 200)), 1.4), wire);
            dc.DrawLine(Round(Theme.Brush(Color.FromRgb(246, 248, 251)), 0.5), left + new Vector(0.3, -0.35), right + new Vector(-0.4, -0.35));
        }

        /// <summary>La espiral, entre las dos palas, asoma por los lados.</summary>
        private static void DrawCoil(DrawingContext dc)
        {
            Brush dark = Theme.Brush(Color.FromRgb(78, 80, 88)), steel = Theme.Brush(Color.FromRgb(188, 192, 200));
            Point end = Project(4.4, Axis, 0, 0, 0);
            dc.DrawLine(new Pen(dark, 5.4), Project(-5.0, Axis, 0, 0, 0), end);
            dc.DrawLine(new Pen(steel, 4.2), Project(-4.7, Axis, 0, 0, 0), end);
            dc.DrawEllipse(steel, new Pen(dark, 0.7), end, 1.9, 2.7);
            dc.DrawEllipse(Theme.Brush(Color.FromRgb(58, 50, 42)), new Pen(dark, 0.4), end, 0.8, 1.3);
        }

        // ---------------------------------------------------------------- formas

        /// <param name="leg">-1 la pala de delante, 1 la de atrás, 0 el muelle.</param>
        private static Point Project(double x, double y, double depth, int leg, double open)
        {
            depth += leg * Spread * open * (y - Axis);
            return new Point(x + Turn * depth, y - Raise * depth);
        }

        private static Geometry Face(int leg, double open, Func<(double Y, double Out, double In, double Half), double> depth)
        {
            return Shape(Profile.Select(p => Project(-p.Half, p.Y, leg * depth(p), leg, open))
                .Concat(Profile.Reverse().Select(p => Project(p.Half, p.Y, leg * depth(p), leg, open))).ToArray());
        }

        private static Geometry Side(int leg, double open)
        {
            return Shape(Profile.Select(p => Project(p.Half, p.Y, leg * p.Out, leg, open))
                .Concat(Profile.Reverse().Select(p => Project(p.Half, p.Y, leg * p.In, leg, open))).ToArray());
        }

        /// <summary>El corte de arriba.</summary>
        private static Geometry Cap(int leg, double open)
        {
            var p = Profile[0];
            return Shape(Project(-p.Half, p.Y, leg * p.Out, leg, open), Project(p.Half, p.Y, leg * p.Out, leg, open),
                Project(p.Half, p.Y, leg * p.In, leg, open), Project(-p.Half, p.Y, leg * p.In, leg, open));
        }

        private static Geometry Shape(params Point[] points)
        {
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open())
            {
                c.BeginFigure(points[0], true, true);
                c.PolyLineTo(points, true, true);
            }
            shape.Freeze();
            return shape;
        }

        private static Pen Edge(Tones t) => new Pen(Theme.Brush(140, t.Line.R, t.Line.G, t.Line.B), 0.55) { LineJoin = PenLineJoin.Round };

        private static Pen Round(Brush brush, double width)
        {
            return new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        }
    }
}
