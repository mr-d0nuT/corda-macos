using System;
using System.Collections.Generic;
using System.Linq;
using Point = System.ValueTuple<double, double>;

namespace CordaWin
{
    /// <summary>
    /// Lo que se puede dibujar con un solo dedo. Son pocos y a propósito: un círculo, una uve o un zigzag
    /// salen solos al mover el puntero.
    /// </summary>
    internal static class Symbols
    {
        public const string Infinity = "infinity", Cross = "cross", X = "x", Triangle = "triangle", Square = "square", Star = "star", Heart = "heart";
        public static readonly string[] All = { Infinity, Cross, X, Triangle, Square, Star, Heart };

        public static string Sign(string symbol) => symbol switch
        {
            Infinity => "∞",
            Cross => "+",
            X => "✕",
            Triangle => "△",
            Square => "□",
            Star => "☆",
            _ => "♡"
        };

        public static string Signs => string.Join(" ", All.Select(Sign));
    }

    /// <summary>Un trazo de un dedo, en milímetros y con la «y» hacia arriba.</summary>
    internal sealed class Stroke
    {
        /// <summary>Lo más pequeño que se admite, por su lado largo.</summary>
        private const double Smallest = 18;
        private const int Count = 64;

        private readonly List<Point> _points;
        private readonly double _left, _bottom, _width, _height, _length;

        public Stroke(IEnumerable<Point> points)
        {
            _points = points.ToList();
            _left = _points.Min(p => p.Item1);
            _bottom = _points.Min(p => p.Item2);
            _width = _points.Max(p => p.Item1) - _left;
            _height = _points.Max(p => p.Item2) - _bottom;
            for (int i = 1; i < _points.Count; i++) _length += Distance(_points[i - 1], _points[i]);
        }

        private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);
        private static double Distance(Point a, Point b) => Length(b.Item1 - a.Item1, b.Item2 - a.Item2);

        private double Size => Math.Max(_width, _height);

        /// <summary>Da bastantes vueltas como para querer ser un dibujo.</summary>
        public bool IsScribble => Size >= Smallest && _length > 2.2 * Length(_width, _height);

        // ---------------------------------------------------------------- de un trazo

        /// <summary>
        /// Lo que ha de medir, a lo ancho por cada uno de alto; lo que gira en total, en grados; lo que se puede
        /// apartar del modelo, y lo cerca que ha de pasar de sus puntas.
        /// </summary>
        private readonly record struct Rule(double Narrow, double Wide, double TurnLeast, double TurnMost, double Far, double Tip);

        private static Rule RuleOf(string symbol) => symbol switch
        {
            Symbols.Infinity => new Rule(1.25, 4.5, 0, 130, 0.14, 1),
            Symbols.Triangle => new Rule(0.55, 2, 200, 440, 0.11, 0.16),
            Symbols.Square => new Rule(0.5, 2.2, 230, 440, 0.11, 0.14),
            Symbols.Star => new Rule(0.65, 1.55, 500, 860, 0.13, 0.25),
            _ => new Rule(0.65, 1.7, 0, 800, 0.08, 0.13)    // en la muesca del corazón el giro puede salir para los dos lados
        };

        /// <summary>Se parece a uno de los dibujos, y a ninguno de los que no valen. Null si no es nada.</summary>
        public string Symbol()
        {
            if (Size < Smallest || Math.Min(_width, _height) < 6 || Distance(_points[0], _points[^1]) >= 0.35 * Size) return null;
            double aspect = _width / _height;
            (double total, double sum) = Turned();
            bool Possible(string symbol)
            {
                Rule r = RuleOf(symbol);
                return aspect >= r.Narrow && aspect <= r.Wide && Math.Abs(total) >= r.TurnLeast && Math.Abs(total) <= r.TurnMost;
            }
            if (!Models.Any(m => m.Symbol != null && Possible(m.Symbol))) return null;
            Point[] mine = Evenly();
            Model best = null;
            double nearest = double.PositiveInfinity;
            foreach (Model model in Models)
            {
                double distance = Apart(mine, model.Points);
                if (distance < nearest) (best, nearest) = (model, distance);
            }
            if (best?.Symbol == null || !Possible(best.Symbol)) return null;
            Rule rule = RuleOf(best.Symbol);
            if (nearest >= rule.Far || !best.Tips.All(tip => mine.Any(p => Distance(p, tip) < rule.Tip))) return null;
            return best.Symbol switch
            {
                Symbols.Infinity => sum >= 330 ? best.Symbol : null,
                Symbols.Triangle or Symbols.Square => Straight(mine) > 0.42 ? best.Symbol : null,
                _ => best.Symbol
            };
        }

        /// <summary>Lo que gira de un tramo al siguiente, en radianes.</summary>
        private static double Turn(Point a, Point b, Point c)
        {
            double ux = b.Item1 - a.Item1, uy = b.Item2 - a.Item2, vx = c.Item1 - b.Item1, vy = c.Item2 - b.Item2;
            return Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
        }

        /// <summary>Qué parte del dibujo va recta. Un redondel gira todo el rato; un cuadrado, solo en las puntas.</summary>
        private static double Straight(Point[] points)
        {
            const int near = 4;
            int straight = 0, places = points.Length - 2 * near;
            for (int i = near; i < points.Length - near; i++)
                if (Math.Abs(Turn(points[i - near], points[i], points[i + near])) < 15 * Math.PI / 180) straight++;
            return (double)straight / places;
        }

        /// <summary>Lo que gira en total, y sumando igual a un lado que a otro.</summary>
        private (double Total, double Sum) Turned()
        {
            double stride = Math.Max(3, Size / 10), total = 0, sum = 0;
            List<Point> corners = new List<Point> { _points[0] };
            foreach (Point point in _points) if (Distance(corners[^1], point) >= stride) corners.Add(point);
            for (int i = 2; i < corners.Count; i++)
            {
                double angle = Turn(corners[i - 2], corners[i - 1], corners[i]) * 180 / Math.PI;
                total += angle;
                sum += Math.Abs(angle);
            }
            return (total, sum);
        }

        /// <summary>Estirado hasta que todo el trazo ocupe un cuadrado de uno por uno.</summary>
        private Point Fitted(Point p) => ((p.Item1 - _left) / Math.Max(_width, 0.001), (p.Item2 - _bottom) / Math.Max(_height, 0.001));

        /// <summary>Además, repartido en puntos a la misma distancia.</summary>
        private Point[] Evenly()
        {
            double step = _length / Count, walked = 0;
            List<Point> even = new List<Point> { _points[0] };
            for (int i = 1; i < _points.Count; i++)
            {
                Point from = _points[i - 1], to = _points[i];
                double leg = Distance(from, to);
                while (even.Count < Count && leg > 0 && walked + leg >= step * even.Count)
                {
                    double along = (step * even.Count - walked) / leg;
                    even.Add((from.Item1 + (to.Item1 - from.Item1) * along, from.Item2 + (to.Item2 - from.Item2) * along));
                }
                walked += leg;
            }
            while (even.Count < Count) even.Add(_points[^1]);
            return even.Select(Fitted).ToArray();
        }

        /// <summary>Se puede empezar por cualquier sitio y dibujar en los dos sentidos.</summary>
        private static double Apart(Point[] mine, Point[] model)
        {
            double best = double.PositiveInfinity;
            foreach (int way in new[] { 1, Count - 1 })
                for (int start = 0; start < Count; start++)
                {
                    double sum = 0;
                    int place = start;
                    foreach (Point point in mine)
                    {
                        sum += Distance(point, model[place]);
                        if (sum >= best) break;
                        place = (place + way) % Count;
                    }
                    best = Math.Min(best, sum);
                }
            return best / Count;
        }

        /// <param name="Symbol">Null en los que se confundirían con alguno: si se parece más a ellos, no es nada.</param>
        /// <param name="Tips">Por donde tiene que pasar: es lo que distingue un cuadrado de un redondel.</param>
        private sealed record Model(string Symbol, Point[] Points, Point[] Tips);

        private static readonly Model[] Models = MakeModels();

        private static Model[] MakeModels()
        {
            Point[] Round(Func<double, Point> place) => Enumerable.Range(0, 181).Select(i => place(i / 90.0 * Math.PI)).ToArray();
            Point[] Corners(params Point[] points) => points.Append(points[0]).ToArray();
            Point[] none = Array.Empty<Point>();
            Point[] triangle = { (0, 0), (1, 0), (0.5, 1) }, square = { (0, 0), (1, 0), (1, 1), (0, 1) };
            Point[] star = Enumerable.Range(0, 5).Select(i => (Math.Cos((90 + 144 * i) * Math.PI / 180), Math.Sin((90 + 144 * i) * Math.PI / 180))).ToArray();
            (string Symbol, Point[] Points, Point[] Tips)[] shapes =
            {
                (Symbols.Infinity, Round(a => (Math.Cos(a), Math.Sin(a) * Math.Cos(a))), none),
                (Symbols.Triangle, Corners(triangle), triangle),
                (Symbols.Square, Corners(square), square),
                (Symbols.Star, Corners(star), star),
                (Symbols.Heart, Round(a => (16 * Math.Pow(Math.Sin(a), 3), 13 * Math.Cos(a) - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a))), new Point[] { (0, 5), (0, -17) }),
                (null, Round(a => (Math.Cos(a), Math.Sin(a))), none),
                (null, Round(a => (Math.Sin(a) * Math.Cos(a), Math.Cos(a))), none),
                (null, Corners((0, 1), (1, 1), (0.5, 0)), none),
                (null, Corners((0, 0), (1, 1), (1, 0)), none),
                (null, Corners((0, 0), (1, 1), (0, 1)), none),
                (null, Corners((0.5, 0), (1, 0.5), (0.5, 1), (0, 0.5)), none)
            };
            List<Model> models = new List<Model>();
            foreach ((string symbol, Point[] points, Point[] tips) in shapes)
                foreach (int degrees in new[] { -9, 0, 9 })    // nadie dibuja del todo derecho
                {
                    double c = Math.Cos(degrees * Math.PI / 180), s = Math.Sin(degrees * Math.PI / 180);
                    Point Tilted(Point p) => (p.Item1 * c - p.Item2 * s, p.Item1 * s + p.Item2 * c);
                    Stroke whole = new Stroke(points.Select(Tilted));
                    models.Add(new Model(symbol, whole.Evenly(), tips.Select(t => whole.Fitted(Tilted(t))).ToArray()));
                }
            return models.ToArray();
        }

        // ---------------------------------------------------------------- de dos trazos

        /// <summary>Recto: el principio o el final de una cruz.</summary>
        public bool IsLine
        {
            get
            {
                double reach = Distance(_points[0], _points[^1]);
                return reach >= 14 && _length < reach * 1.12;
            }
        }

        /// <summary>Dos rayas que se cortan por el medio: derechas o en aspa. Null si no.</summary>
        public static string Crossing(Stroke one, Stroke two)
        {
            if (!one.IsLine || !two.IsLine) return null;
            (double ax, double ay) = one._points[0];
            (double bx, double by) = one._points[^1];
            (double cx, double cy) = two._points[0];
            (double dx, double dy) = two._points[^1];
            double ux = bx - ax, uy = by - ay, vx = dx - cx, vy = dy - cy;
            double first = Length(ux, uy), second = Length(vx, vy), area = ux * vy - uy * vx;
            if (Math.Max(first, second) >= 2 * Math.Min(first, second) || Math.Abs(area) <= 0.85 * first * second) return null;
            double along = ((cx - ax) * vy - (cy - ay) * vx) / area, across = ((cx - ax) * uy - (cy - ay) * ux) / area;
            if (along < 0.25 || along > 0.75 || across < 0.25 || across > 0.75) return null;
            // Grados desde la horizontal o la vertical, la que esté más cerca: de 0 a 45.
            double Tilt(double x, double y) => Math.Atan2(Math.Min(Math.Abs(x), Math.Abs(y)), Math.Max(Math.Abs(x), Math.Abs(y))) * 180 / Math.PI;
            if (Tilt(ux, uy) < 18 && Tilt(vx, vy) < 18) return Symbols.Cross;
            return Tilt(ux, uy) > 24 && Tilt(vx, vy) > 24 ? Symbols.X : null;
        }
    }
}
