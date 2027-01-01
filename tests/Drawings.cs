using System;
using System.Collections.Generic;
using System.Linq;
using Point = System.ValueTuple<double, double>;

namespace CordaWin
{
    /// <summary>Un dedo que dibuja como una persona, torcido y sin cerrar del todo, o que mueve el puntero.</summary>
    internal sealed class DrawingFinger
    {
        private ulong _seed;
        private double _now = 10;
        private readonly List<string> _found = new List<string>();
        public readonly StepReader Reader = new StepReader { Fewest = 1 };

        public DrawingFinger(ulong seed) => _seed = seed;

        /// <summary>Azar que sale siempre igual.</summary>
        private double Pick(double from, double to)
        {
            unchecked
            {
                _seed += 0x9E3779B97F4A7C15UL;
                ulong z = _seed;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return from + (to - from) * ((z ^ (z >> 31)) >> 11) / (1UL << 53);
            }
        }

        private bool Chance(double part) => Pick(0, 1) < part;

        /// <summary>Los dibujos entendidos desde la última vez.</summary>
        public string Said()
        {
            string said = string.Join(" ", _found);
            _found.Clear();
            return said;
        }

        private void Feed(params Finger[] fingers)
        {
            _now += 0.01;
            _found.AddRange(Reader.Feed(fingers.ToList(), _now).Where(e => e.Kind == StepEventKind.Step).Select(e => e.Step.Move));
        }

        public void Rest(double seconds)
        {
            for (int i = 0; i < (int)(seconds * 100); i++) Feed();
        }

        private Finger Touch(Point p) => new Finger(1, p.Item1 + Pick(-0.1, 0.1), p.Item2 + Pick(-0.1, 0.1));
        private static double Distance(Point a, Point b) => Math.Sqrt((b.Item1 - a.Item1) * (b.Item1 - a.Item1) + (b.Item2 - a.Item2) * (b.Item2 - a.Item2));

        /// <summary>Recorre el camino arrancando y frenando poco a poco, y levanta el dedo.</summary>
        public void Follow(IReadOnlyList<Point> path, double time, double still = 0)
        {
            double[] lengths = new double[path.Count];
            for (int i = 1; i < path.Count; i++) lengths[i] = lengths[i - 1] + Distance(path[i - 1], path[i]);
            int frames = Math.Max(4, (int)(time * 100)), leg = 0;
            for (int frame = 0; frame <= frames; frame++)
            {
                double part = (double)frame / frames, wanted = lengths[^1] * (0.75 * part + 0.25 * part * part * (3 - 2 * part));
                while (leg < path.Count - 2 && lengths[leg + 1] < wanted) leg++;
                double along = Math.Min(1, Math.Max(0, (wanted - lengths[leg]) / Math.Max(0.0001, lengths[leg + 1] - lengths[leg])));
                Feed(Touch((path[leg].Item1 + (path[leg + 1].Item1 - path[leg].Item1) * along, path[leg].Item2 + (path[leg + 1].Item2 - path[leg].Item2) * along)));
            }
            for (int i = 0; i < (int)(still * 100); i++) Feed(Touch(path[^1]));
            Feed();
        }

        // ---------------------------------------------------------------- dibujar

        /// <summary>120 puntos perfectos, cerrados, en una caja de dos por dos.</summary>
        private List<Point> Perfect(string symbol)
        {
            List<Point> Round(Func<double, Point> place) => Enumerable.Range(0, 120).Select(i => place(i / 60.0 * Math.PI)).ToList();
            List<Point> Corners(params Point[] points)
            {
                int each = 120 / points.Length;
                return Enumerable.Range(0, 120).Select(i =>
                {
                    Point a = points[i / each], b = points[(i / each + 1) % points.Length];
                    double part = (double)(i % each) / each;
                    return (a.Item1 + (b.Item1 - a.Item1) * part, a.Item2 + (b.Item2 - a.Item2) * part);
                }).ToList();
            }
            switch (symbol)
            {
                case Symbols.Infinity:
                    // Dos maneras de hacerlo: más redondo o más estirado.
                    double tall = Pick(0.7, 1.2);
                    bool round = Chance(0.5);
                    return Round(a =>
                    {
                        double s = Math.Sin(a), c = Math.Cos(a), below = round ? 1 + s * s : 1;
                        return (c / below, tall * (round ? 1.2 : 0.9) * s * c / below);
                    });
                case Symbols.Triangle: return Corners((-1, -0.85), (1, -0.85), (Pick(-0.15, 0.15), 0.85));
                case Symbols.Square: return Corners((-1, -0.9), (1, -0.9), (1, 0.9), (-1, 0.9));
                case Symbols.Star: return Corners(Enumerable.Range(0, 5).Select(i => (Math.Cos((90 + 144 * i) * Math.PI / 180), Math.Sin((90 + 144 * i) * Math.PI / 180))).ToArray());
                default:
                    double dip = Pick(0.35, 0.6);
                    return Round(a =>
                    {
                        double s = Math.Sin(a), c = Math.Cos(a);
                        return (s * s * s, (13 * c - 5 * Math.Cos(2 * a) - 2 * Math.Cos(3 * a) - Math.Cos(4 * a)) / 16 - (dip - 0.45) * Math.Exp(-s * s * 8) * (c > 0 ? 1 : 0));
                    });
            }
        }

        public void Draw(string symbol)
        {
            Rest(0.7);
            double size = Pick(13, 24), tilt = Pick(-9, 9) * Math.PI / 180, cx = Pick(45, 85), cy = Pick(34, 46);
            Point Put(Point p) => (cx + size * (p.Item1 * Math.Cos(tilt) - p.Item2 * Math.Sin(tilt)), cy + size * (p.Item1 * Math.Sin(tilt) + p.Item2 * Math.Cos(tilt)));
            if (symbol == Symbols.Cross || symbol == Symbols.X)
            {
                Point[][] lines = symbol == Symbols.Cross
                    ? new[] { new Point[] { (-1, 0), (1, 0) }, new Point[] { (0, 1), (0, -1) } }
                    : new[] { new Point[] { (-0.8, 0.8), (0.8, -0.8) }, new Point[] { (0.8, 0.8), (-0.8, -0.8) } };
                if (Chance(0.5)) Array.Reverse(lines);
                for (int i = 0; i < 2; i++)
                {
                    Point from = lines[i][0], to = lines[i][1];
                    double mx = Pick(-0.25, 0.25), my = Pick(-0.25, 0.25), scale = Pick(0.8, 1.2), bend = Pick(-0.08, 0.08);
                    Point middle = (-(to.Item2 - from.Item2) * bend / 2, (to.Item1 - from.Item1) * bend / 2);
                    Follow(new[] { from, middle, to }.Select(p => Put((p.Item1 * scale + mx, p.Item2 * scale + my))).ToList(), Pick(0.15, 0.4));
                    if (i == 0) Rest(Pick(0.12, 0.35));
                }
                Rest(0.1);
                return;
            }
            List<Point> points = Perfect(symbol);
            // Lo natural es empezar por una punta; los redondos, por donde sea.
            int corner = symbol switch { Symbols.Triangle => 40, Symbols.Square => 30, Symbols.Star => 24, Symbols.Heart => 60, _ => 1 };
            int start = (int)Pick(0, 119.9) / corner * corner;
            points = points.Skip(start).Concat(points.Take(start)).ToList();
            if (Chance(0.5)) points.Reverse(1, points.Count - 1);
            // Sin llegar a cerrar, o pasándose.
            int extra = (int)Pick(-7, 7);
            points = extra < 0 ? points.Take(120 + extra).ToList() : points.Concat(points.Take(extra + 1)).ToList();
            double wide = Pick(0.85, 1.15);
            double[] waves = Enumerable.Range(0, 12).Select(i => i % 2 == 0 ? Pick(-0.045, 0.045) : Pick(0, 6.28)).ToArray();
            points = points.Select((p, index) =>
            {
                double part = index / 120.0 * 2 * Math.PI, x = p.Item1 * wide, y = p.Item2;
                for (int i = 0; i < 3; i++)
                {
                    x += waves[i * 4] * Math.Sin(part * (i + 1) + waves[i * 4 + 1]);
                    y += waves[i * 4 + 2] * Math.Sin(part * (i + 1) + waves[i * 4 + 3]);
                }
                return Put((x, y));
            }).ToList();
            // Las esquinas nunca salen del todo en punta.
            int soft = (int)Pick(0, 3);
            List<Point> sharp = points;
            points = sharp.Select((p, index) =>
            {
                List<Point> near = sharp.Skip(Math.Max(0, index - soft)).Take(Math.Min(sharp.Count - 1, index + soft) - Math.Max(0, index - soft) + 1).ToList();
                return (near.Average(n => n.Item1), near.Average(n => n.Item2));
            }).ToList();
            Follow(points, Pick(0.6, 2.2));
            Rest(0.1);
        }

        // ---------------------------------------------------------------- mover el puntero

        public enum Habit { Aim, Clutch, Circle, Shake, Wander, Lasso, Zigzag }

        private static Point Clip(double x, double y) => (Math.Min(128, Math.Max(2, x)), Math.Min(78, Math.Max(2, y)));

        private static IEnumerable<Point> Arc(Point from, double angle, double length, double bend) => Enumerable.Range(0, 11).Select(i =>
        {
            double part = i / 10.0, off = bend * length * Math.Sin(part * Math.PI);
            return Clip(from.Item1 + length * part * Math.Cos(angle) - off * Math.Sin(angle), from.Item2 + length * part * Math.Sin(angle) + off * Math.Cos(angle));
        });

        /// <summary>Lo que se hace a todas horas con un dedo.</summary>
        public void Live(Habit habit)
        {
            Rest(Pick(0.08, 0.9));
            double x = Pick(25, 105), y = Pick(15, 65), angle = Pick(0, 6.28);
            switch (habit)
            {
                case Habit.Aim:
                case Habit.Wander:
                    List<Point> path = new List<Point> { (x, y) };
                    for (int i = (int)(habit == Habit.Aim ? Pick(1, 3.9) : Pick(3, 9)); i > 0; i--)
                    {
                        path.AddRange(Arc(path[^1], angle, Math.Exp(Pick(1, 3.8)), Pick(-0.2, 0.2)).Skip(1));
                        angle = habit == Habit.Aim ? Pick(0, 6.28) : angle + Pick(-2.6, 2.6);
                    }
                    Follow(path, Pick(0.15, 2), Chance(0.5) ? Pick(0, 0.4) : 0);
                    break;
                case Habit.Clutch:
                    for (int i = (int)Pick(2, 4.9); i > 0; i--)
                    {
                        Follow(Arc((Pick(25, 105), Pick(15, 65)), angle + Pick(-0.4, 0.4), Pick(14, 45), Pick(-0.1, 0.1)).ToList(), Pick(0.12, 0.4));
                        Rest(Pick(0.08, 0.35));
                    }
                    break;
                case Habit.Circle:
                    double size = Pick(6, 22), tall = Pick(0.6, 1.3), turns = Pick(0.8, 3), way = Chance(0.5) ? 1 : -1;
                    Follow(Enumerable.Range(0, 61).Select(i => angle + way * i / 60.0 * turns * 2 * Math.PI).Select(a => Clip(x + size * Math.Cos(a), y + size * tall * Math.Sin(a))).ToList(), turns * Pick(0.35, 0.9));
                    break;
                case Habit.Shake:
                case Habit.Zigzag:
                    double wide = Pick(10, 40), drift = habit == Habit.Shake ? Pick(0, 2) : Pick(4, 14);
                    int times = (int)Pick(3, 8);
                    Follow(Enumerable.Range(0, times + 1).Select(i =>
                    {
                        double side = i % 2 == 0 ? -0.5 : 0.5, ahead = drift * i;
                        return Clip(x + wide * side * Math.Cos(angle) - ahead * Math.Sin(angle), y + wide * side * Math.Sin(angle) + ahead * Math.Cos(angle));
                    }).ToList(), times * Pick(0.08, 0.25));
                    break;
                case Habit.Lasso:
                    // Rodear algo con el puntero, a ojo.
                    double around = Pick(10, 26);
                    (double Part, double Turn)[] waves = Enumerable.Range(0, 4).Select(i => (Pick(-0.2, 0.2), Pick(0, 6.28))).ToArray();
                    Follow(Enumerable.Range(0, 71).Select(i =>
                    {
                        double a = angle + i / 70.0 * 2 * Math.PI, far = around * (1 + waves.Select((w, n) => w.Part * Math.Sin((n + 1) * a + w.Turn)).Sum());
                        return Clip(x + far * Math.Cos(a), y + far * Math.Sin(a));
                    }).ToList(), Pick(0.6, 2));
                    break;
            }
        }
    }
}
