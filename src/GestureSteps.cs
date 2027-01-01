using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>
    /// Una parte de un gesto: lo que pasa desde que se apoyan los dedos hasta que se levantan todos. El
    /// movimiento es una de las palabras de abajo, uno de Symbols si es un solo dedo, o los tramos del camino, como «DR»: abajo y a la derecha.
    /// </summary>
    internal readonly record struct GestureStep(int Fingers, string Move)
    {
        public const string Tap = "tap", Hold = "hold", Clockwise = "cw", CounterClockwise = "ccw", Pinch = "pinch", Spread = "spread";
        private static readonly string[] Words = { Tap, Hold, Clockwise, CounterClockwise, Pinch, Spread };

        public bool IsPath => Fingers > 1 && Array.IndexOf(Words, Move) < 0;

        public override string ToString() => Fingers + ":" + Move;

        /// <summary>«4:tap 3:DR». Vacío si algo no se entiende.</summary>
        public static GestureStep[] Parse(string codes)
        {
            List<GestureStep> steps = new List<GestureStep>();
            foreach (string code in (codes ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] parts = code.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[0], out int fingers) || fingers < 1 || fingers > StepReader.Most) return Array.Empty<GestureStep>();
                if (fingers == 1 && Array.IndexOf(Symbols.All, parts[1]) < 0) return Array.Empty<GestureStep>();
                GestureStep step = new GestureStep(fingers, parts[1]);
                if (parts[1].Length == 0 || step.IsPath && parts[1].Any(c => "UDLR".IndexOf(c) < 0)) return Array.Empty<GestureStep>();
                steps.Add(step);
            }
            return steps.ToArray();
        }

        public string Title => Fingers == 1 ? Symbols.Sign(Move) : Move switch
        {
            Tap => T("toque"),
            Hold => T("mantener"),
            Clockwise => "↻",
            CounterClockwise => "↺",
            Pinch => T("juntar"),
            Spread => T("separar"),
            _ => Move.Replace('U', '↑').Replace('D', '↓').Replace('L', '←').Replace('R', '→')
        };

        /// <summary>«4 dedos: toque + toque»</summary>
        public static string TitleOf(IReadOnlyList<GestureStep> steps)
        {
            string text = "";
            int fingers = 0;
            foreach (GestureStep step in steps)
            {
                if (text.Length > 0) text += " + ";
                if (step.Fingers == 1) text += T("1 dedo: ");
                else if (step.Fingers != fingers) text += T("{0} dedos: ", step.Fingers);
                fingers = step.Fingers;
                text += step.Title;
            }
            return text;
        }
    }

    internal enum StepEventKind
    {
        /// <summary>Se ha apoyado algún dedo.</summary>
        Began,
        Step,
        /// <summary>Se está usando el equipo con normalidad.</summary>
        Other,
        /// <summary>Con dedos bastantes, pero no se entiende.</summary>
        Unclear,
        /// <summary>Con un dedo, algo que no es ningún dibujo conocido.</summary>
        Scribble
    }

    internal readonly record struct StepEvent(StepEventKind Kind, GestureStep Step = default);

    /// <summary>
    /// Convierte los dedos en pasos. No sabe qué hace cada gesto. Con uno se mueve el puntero: solo cuentan
    /// los dibujos de Symbols, hechos de una vez. Con dos se desplaza, se amplía y se hace clic derecho: solo se
    /// miran si hay algún gesto que los use, tienen que ser rápidos y han de ir encadenados (IsEveryday). Con tres o más no hay esas dudas.
    /// </summary>
    internal sealed class StepReader
    {
        public const int Pair = 2, Most = 5;
        private const double TapTime = 0.35, HoldTime = 0.6;
        /// <summary>Milímetros. Hasta Still los dedos no se han movido.</summary>
        private const double Still = 6, Stretch = 7;
        /// <summary>Lo que se espera a que se apoyen todos los dedos antes de dar por hecho que no es un gesto.</summary>
        private const double Landing = 0.12;
        /// <summary>Con dos dedos, más tiempo es estar desplazándose.</summary>
        private const double Quick = 1.5;

        /// <summary>Un dibujo: lo que puede durar y lo que se puede parar el dedo.</summary>
        private const double ShortestDrawing = 0.25, LongestDrawing = 2.6, Rest = 0.25;
        /// <summary>Lo que se puede tardar en hacer la segunda raya de una cruz, y lo que puede durar cada una.</summary>
        public const double Between = 0.45;
        private const double Line = 0.6;

        /// <summary>Los dedos a partir de los que se mira: uno, dos o tres.</summary>
        public int Fewest = 3;

        /// <summary>Nunca más de tres: los de una mano no se apoyan todos a la vez.</summary>
        public static int FewestFor(IEnumerable<GestureStep[]> gestures) => gestures.SelectMany(g => g).Select(s => s.Fingers).Append(3).Min();

        /// <summary>
        /// Lo que se hace con dos dedos a todas horas, y saltaría sin querer: un solo paso, o varios sin
        /// ningún toque, pausa ni círculo, que es desplazarse y ampliar.
        /// </summary>
        public static bool IsEveryday(IReadOnlyCollection<GestureStep> steps)
        {
            if (steps.Any(s => s.Fingers != Pair)) return false;
            return steps.Count < 2 || steps.All(s => s.IsPath || s.Move == GestureStep.Pinch || s.Move == GestureStep.Spread);
        }

        private sealed class Contact
        {
            public double StartedAt;
            public int Fingers;
            public bool Spoiled, Said;
            public List<Finger> Last = new List<Finger>();
            public readonly Dictionary<int, (double X, double Y)> Landed = new Dictionary<int, (double, double)>();
            /// <summary>
            /// El camino del conjunto, sumando lo que avanzan los dedos que siguen apoyados: así no salta
            /// cuando se apoya o se levanta uno.
            /// </summary>
            public double X, Y;
            public readonly List<(double X, double Y)> Path = new List<(double, double)> { (0, 0) };
            /// <summary>Cuánto se han separado (o juntado) los dedos, y lo que más se ha movido uno.</summary>
            public double Opened, Farthest;
            /// <summary>Dónde se apoyó el primero, cuándo avanzó por última vez y lo más que ha estado parado.</summary>
            public (double X, double Y) Origin;
            public double MovedAt, Rested;
            /// <summary>Se estaba arrastrando algo o escribiendo.</summary>
            public bool Busy;
        }

        private Contact _contact;
        /// <summary>La primera raya de una cruz, y cuándo terminó.</summary>
        private Stroke _line;
        private double _lineEndedAt;

        /// <summary>Lo que solo sabe Windows: si se está escribiendo o hay un botón pulsado.</summary>
        public Func<bool> IsBusy = () => false;

        public List<StepEvent> Feed(List<Finger> fingers, double time)
        {
            List<StepEvent> events = new List<StepEvent>();
            if (_contact == null)
            {
                if (fingers.Count == 0) return events;
                _contact = new Contact { StartedAt = time, MovedAt = time, Origin = (fingers[0].X, fingers[0].Y) };
                Follow(_contact, fingers, time);
                events.Add(new StepEvent(StepEventKind.Began));
                return events;
            }
            Contact now = _contact;
            if (fingers.Count == 0)
            {
                _contact = null;
                if (now.Fingers == 1 && now.Said && Fewest == 1)
                {
                    if (Draw(now, time) is StepEvent drawn) events.Add(drawn);
                    return events;
                }
                _line = null;
                if (now.Fingers < Math.Max(Fewest, Pair) || now.Fingers == Pair && now.Said)
                {
                    if (!now.Said) events.Add(new StepEvent(StepEventKind.Other));
                    return events;
                }
                string move = now.Spoiled || IsBusy() ? null : Understand(now, time - now.StartedAt);
                events.Add(move == null ? new StepEvent(StepEventKind.Unclear) : new StepEvent(StepEventKind.Step, new GestureStep(now.Fingers, move)));
                return events;
            }
            Follow(now, fingers, time);
            if (now.Fingers < Math.Max(Fewest, Pair) && !now.Said && time - now.StartedAt > Landing)
            {
                now.Said = true;
                events.Add(new StepEvent(StepEventKind.Other));
            }
            else if (now.Fingers == Pair && !now.Said && time - now.StartedAt > Quick)
            {
                now.Said = true;
                events.Add(new StepEvent(StepEventKind.Unclear));
            }
            return events;
        }

        /// <summary>Un dedo solo: un dibujo de un trazo, o una de las dos rayas de una cruz. Null si no es nada.</summary>
        private StepEvent? Draw(Contact now, double time)
        {
            Stroke before = _line;
            double lasted = time - now.StartedAt;
            _line = null;
            if (now.Spoiled || now.Busy || Math.Max(now.Rested, time - now.MovedAt) >= Rest || lasted > LongestDrawing || IsBusy()) return null;
            Stroke stroke = new Stroke(now.Path.Select(p => (now.Origin.X + p.X, now.Origin.Y + p.Y)));
            string symbol = null;
            if (lasted <= Line && stroke.IsLine)
            {
                if (before != null && now.StartedAt - _lineEndedAt <= Between) symbol = Stroke.Crossing(before, stroke);
                if (symbol == null) (_line, _lineEndedAt) = (stroke, time);
            }
            else
            {
                if (lasted >= ShortestDrawing) symbol = stroke.Symbol();
                if (symbol == null && stroke.IsScribble) return new StepEvent(StepEventKind.Scribble);
            }
            return symbol == null ? null : new StepEvent(StepEventKind.Step, new GestureStep(1, symbol));
        }

        private void Follow(Contact now, List<Finger> fingers, double time)
        {
            now.Fingers = Math.Max(now.Fingers, fingers.Count);
            if (fingers.Count > Most || fingers.Exists(f => f.Palm)) now.Spoiled = true;
            List<Finger> before = new List<Finger>(), after = new List<Finger>();
            foreach (Finger finger in fingers)
            {
                int known = now.Last.FindIndex(f => f.Id == finger.Id);
                if (known < 0) continue;
                before.Add(now.Last[known]);
                after.Add(finger);
            }
            if (after.Count > 0)
            {
                now.X += after.Average(f => f.X) - before.Average(f => f.X);
                now.Y += after.Average(f => f.Y) - before.Average(f => f.Y);
                if (after.Count > 1) now.Opened += Opening(after) - Opening(before);
            }
            foreach (Finger finger in fingers)
            {
                if (!now.Landed.TryGetValue(finger.Id, out (double X, double Y) start)) now.Landed[finger.Id] = start = (finger.X, finger.Y);
                now.Farthest = Math.Max(now.Farthest, Length(finger.X - start.X, finger.Y - start.Y));
            }
            (double X, double Y) last = now.Path[^1];
            if (Length(now.X - last.X, now.Y - last.Y) >= 1)
            {
                now.Path.Add((now.X, now.Y));
                now.Rested = Math.Max(now.Rested, time - now.MovedAt);
                now.MovedAt = time;
                // El botón puede estar ya suelto cuando se levante el dedo.
                if (Fewest == 1 && now.Fingers == 1 && !now.Busy) now.Busy = IsBusy();
            }
            now.Last = new List<Finger>(fingers);
        }

        private static double Length(double x, double y) => Math.Sqrt(x * x + y * y);

        /// <summary>La distancia media de los dedos a su centro.</summary>
        private static double Opening(List<Finger> fingers)
        {
            double x = fingers.Average(f => f.X), y = fingers.Average(f => f.Y);
            return fingers.Average(f => Length(f.X - x, f.Y - y));
        }

        /// <summary>Null si no está claro.</summary>
        private static string Understand(Contact contact, double time)
        {
            double extent = contact.Path.Max(p => Length(p.X, p.Y)), opened = Math.Abs(contact.Opened);
            if (opened >= Stretch && extent < opened * 1.5) return contact.Opened > 0 ? GestureStep.Spread : GestureStep.Pinch;
            if (extent >= Still) return Shape(contact.Path);
            // Girar la mano mueve los dedos, pero no el conjunto.
            if (contact.Farthest >= Still + 3) return null;
            return time <= TapTime ? GestureStep.Tap : time >= HoldTime ? GestureStep.Hold : null;
        }

        /// <summary>Una vuelta, o los tramos rectos del camino.</summary>
        private static string Shape(List<(double X, double Y)> path)
        {
            List<(double X, double Y)> corners = new List<(double, double)> { path[0] };
            foreach ((double X, double Y) point in path)
                if (Length(point.X - corners[^1].X, point.Y - corners[^1].Y) >= 4) corners.Add(point);
            List<(double X, double Y)> strides = new List<(double, double)>();
            for (int i = 1; i < corners.Count; i++) strides.Add((corners[i].X - corners[i - 1].X, corners[i].Y - corners[i - 1].Y));

            double turned = 0;
            for (int i = 1; i < strides.Count; i++)
            {
                (double X, double Y) a = strides[i - 1], b = strides[i];
                turned += Math.Atan2(a.X * b.Y - a.Y * b.X, a.X * b.X + a.Y * b.Y);
            }
            if (Math.Abs(turned) >= 300 * Math.PI / 180) return turned < 0 ? GestureStep.Clockwise : GestureStep.CounterClockwise;

            // En diagonal no se decide: es la curva de una esquina, o no está claro.
            List<(char Direction, double Length)> runs = new List<(char, double)>();
            foreach ((double x, double y) in strides)
            {
                double wide = Math.Abs(x), tall = Math.Abs(y), length = Math.Max(wide, tall);
                if (length < 1.4 * Math.Min(wide, tall)) continue;
                char direction = wide > tall ? (x > 0 ? 'R' : 'L') : (y > 0 ? 'U' : 'D');
                if (runs.Count > 0 && runs[^1].Direction == direction) runs[^1] = (direction, runs[^1].Length + length);
                else runs.Add((direction, length));
            }
            string directions = "";
            foreach ((char direction, double length) in runs)
                if (length >= 7 && (directions.Length == 0 || directions[^1] != direction)) directions += direction;
            return directions.Length == 0 || directions.Length > 6 ? null : directions;
        }
    }

    /// <summary>Junta los pasos seguidos y dice cuándo forman uno de los gestos grabados.</summary>
    internal sealed class GestureChain
    {
        /// <summary>Segundos que pueden pasar entre un paso y el siguiente.</summary>
        public const double Pause = 0.5;
        public const int None = -1;
        /// <summary>Podría seguir: si no llega otro paso en Pause, hay que llamar a Settle.</summary>
        public const int Wait = -2;

        private readonly List<GestureStep> _steps = new List<GestureStep>();
        private GestureStep[][] _known = Array.Empty<GestureStep[]>();

        public void Use(IEnumerable<GestureStep[]> known)
        {
            _known = known.ToArray();
            _steps.Clear();
        }

        /// <returns>
        /// Cuál de los gestos es, o None o Wait. Son dos cosas, por orden, si el paso no continúa un gesto
        /// que ya estaba completo.
        /// </returns>
        public List<int> Add(GestureStep step)
        {
            List<int> found = new List<int>();
            int ready = Array.FindIndex(_known, k => k.Length == _steps.Count && Starts(k));
            _steps.Add(step);
            if (ready >= 0 && !_known.Any(Starts))
            {
                found.Add(ready);
                _steps.Clear();
                _steps.Add(step);
            }
            // Lo de antes podía no tener que ver: vale el final más largo que encaje con alguno.
            while (_steps.Count > 0 && !_known.Any(Starts)) _steps.RemoveAt(0);
            if (_steps.Count == 0) found.Add(None);
            else found.Add(_known.Any(k => k.Length > _steps.Count && Starts(k)) ? Wait : Settle());
            return found;
        }

        /// <summary>No va a llegar ningún paso más.</summary>
        public int Settle()
        {
            int found = Array.FindIndex(_known, k => k.Length == _steps.Count && Starts(k));
            _steps.Clear();
            return found;
        }

        private bool Starts(GestureStep[] known) => known.Length >= _steps.Count && known.Take(_steps.Count).SequenceEqual(_steps);
    }

    /// <summary>Graba un gesto: hay que hacerlo dos veces igual para darlo por bueno.</summary>
    internal sealed class GestureRecorder
    {
        public enum Stage { First, Again, Done }
        /// <summary>Everyday: se hace a todas horas con dos dedos, y no vale.</summary>
        public enum Outcome { Nothing, Heard, Confirmed, Different, Everyday }

        public const int Longest = 4;
        /// <summary>Con más calma que al usarlo, para no cortar a quien aún lo está pensando.</summary>
        public const double Pause = 0.9;

        public Stage Now { get; private set; }
        public GestureStep[] Steps { get; private set; } = Array.Empty<GestureStep>();
        /// <summary>Lo que se va haciendo en este intento.</summary>
        public List<GestureStep> Attempt { get; } = new List<GestureStep>();

        /// <param name="done">Para cambiar lo que hace uno ya grabado.</param>
        public GestureRecorder(GestureStep[] done = null)
        {
            if (done == null) return;
            Steps = done;
            Now = Stage.Done;
        }

        public void Add(GestureStep step)
        {
            if (Now == Stage.Done) return;
            // Un dibujo de un dedo va siempre solo.
            if (step.Fingers == 1 || Attempt.Exists(s => s.Fingers == 1)) Attempt.Clear();
            if (Attempt.Count < Longest) Attempt.Add(step);
        }

        /// <summary>Ha pasado la pausa: el intento ha terminado.</summary>
        public Outcome Settle()
        {
            if (Attempt.Count == 0 || Now == Stage.Done) return Outcome.Nothing;
            GestureStep[] made = Attempt.ToArray();
            Attempt.Clear();
            if (Now == Stage.First)
            {
                if (StepReader.IsEveryday(made)) return Outcome.Everyday;
                Steps = made;
                Now = Stage.Again;
                return Outcome.Heard;
            }
            bool same = made.SequenceEqual(Steps);
            if (!same) Steps = Array.Empty<GestureStep>();
            Now = same ? Stage.Done : Stage.First;
            return same ? Outcome.Confirmed : Outcome.Different;
        }
    }

    /// <summary>Un gesto grabado y lo que hace, tal como se guarda.</summary>
    internal sealed class CustomGesture
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        /// <summary>«4:tap 3:DR»</summary>
        public string Steps { get; set; }
        /// <summary>Por su nombre: así una función de otra versión no estropea los demás ajustes.</summary>
        public string Action { get; set; }
        /// <summary>La aplicación, el archivo, la dirección, las teclas o los minutos, según la función.</summary>
        public string Detail { get; set; }
        /// <summary>Cómo se llama lo elegido, si Detail no se entiende al leerlo.</summary>
        public string DetailName { get; set; }
        public bool Enabled { get; set; } = true;

        public GestureStep[] Parsed() => GestureStep.Parse(Steps);
        public GestureAction? Function() => Enum.TryParse(Action, out GestureAction action) && Enum.IsDefined(action) ? action : null;
        public bool IsKnown() => Function() != null && Parsed().Length > 0;

        /// <summary>Lo que hace, con lo elegido: «Abrir Word», «Temporizador de 5 min».</summary>
        public string Summary()
        {
            if (!(Function() is GestureAction action)) return "";
            string name = string.IsNullOrEmpty(DetailName) ? Detail : DetailName;
            if (string.IsNullOrEmpty(name)) return GestureActions.Title(action);
            return GestureActions.NeedOf(action) switch
            {
                GestureNeed.App or GestureNeed.Item or GestureNeed.Web => T("Abrir {0}", name),
                GestureNeed.Keys => T("Pulsar {0}", name),
                GestureNeed.Minutes => T("Temporizador de {0} min", name),
                _ => GestureActions.Title(action)
            };
        }

        /// <summary>Cada gesto hace una sola cosa: el nuevo ocupa el sitio del que fuera igual.</summary>
        public static void Save(List<CustomGesture> all, CustomGesture gesture)
        {
            all.RemoveAll(g => g.Id != gesture.Id && g.Steps == gesture.Steps);
            int index = all.FindIndex(g => g.Id == gesture.Id);
            if (index < 0) all.Add(gesture);
            else all[index] = gesture;
        }
    }

    /// <summary>Los gestos que ya usa Windows. Corda no se los puede quitar: ocurrirían las dos cosas.</summary>
    internal static class SystemGestures
    {
        /// <param name="setting">Lo elegido en la configuración de Windows, o null si no se ha tocado.</param>
        public static bool Clash(IEnumerable<GestureStep> steps, Func<string, int?> setting = null)
        {
            setting ??= Read;
            bool On(string name) => setting(name) != 0;    // de fábrica, todos hacen algo
            return steps.Any(step =>
            {
                if (step.Fingers == 1 || step.Fingers > 4) return false;
                // Con dos, cada toque es un clic derecho, y lo demás desplaza o amplía lo de debajo.
                if (step.Fingers == StepReader.Pair) return step.Move == GestureStep.Tap ? On("TwoFingerTapEnabled") : step.Move != GestureStep.Hold;
                string fingers = step.Fingers == 3 ? "ThreeFinger" : "FourFinger";
                if (step.Move == GestureStep.Tap) return On(fingers + "TapEnabled");
                return (step.IsPath || step.Move == GestureStep.Clockwise || step.Move == GestureStep.CounterClockwise) && On(fingers + "SlideEnabled");
            });
        }

        private static int? Read(string name)
        {
            try { return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\PrecisionTouchPad", name, null) as int?; }
            catch { return null; }
        }
    }
}
