using System;
using System.Collections.Generic;

namespace CordaWin
{
    /// <summary>Un dedo sobre el panel táctil. Milímetros desde la esquina inferior izquierda.</summary>
    internal readonly record struct Finger(int Id, double X, double Y, bool Palm = false);

    internal enum EdgeEventKind
    {
        /// <summary>Un dedo se ha apoyado en un borde. Aún puede no ser nada.</summary>
        Armed,
        Began, Moved, Ended, Swiped, DoubleTapped
    }

    /// <param name="Part">Lo recorrido desde el aviso anterior. 1 es el lado entero, de esquina a esquina.</param>
    internal readonly record struct EdgeEvent(EdgeEventKind Kind, Edge Edge = default, double Part = 0, bool Forward = false, TapSpot Spot = default);

    /// <summary>
    /// Reconoce los gestos de los bordes. No sabe nada del panel táctil ni de lo que hace cada gesto.
    /// La regla es no estorbar: ante la duda, el dedo está moviendo el puntero. Un gesto solo cuenta si
    /// empieza en la franja exterior, con un solo dedo, y avanza recto y pegado al borde. En cuanto algo
    /// no cuadra se descarta, y no se vuelve a mirar hasta que se levantan todos los dedos.
    /// </summary>
    internal sealed class EdgeGestures
    {
        /// <summary>Lo que hay que avanzar para que sea un gesto, y cuánto más a lo largo que a lo ancho.</summary>
        private const double Start = 4.0, Straightness = 3.0;
        private const double Swipe = 20.0, SwipeTime = 0.8;
        private const double Patience = 1.0;
        private const double TapTime = 0.22, DoubleTapTime = 0.4;
        private const double Corner = 14.0;
        /// <summary>El panel pierde a veces el dedo un instante sin que se haya levantado.</summary>
        private const double Grace = 0.12;
        private const double PointerRest = 0.25;

        /// <summary>Spent: no era para nosotros; se espera a que se levanten todos los dedos.</summary>
        private enum Phase { Idle, Candidate, Sliding, Spent }

        private readonly double _width, _height;
        private EdgeSettings _settings;
        private Phase _phase;
        private Finger _start;
        private double _startedAt;
        private Edge _edge;
        private Finger _last;
        private double? _lostAt;
        private (TapSpot Spot, double At)? _lastTap;
        private double _lastFrame;
        /// <summary>Cuándo se dejó de mover el puntero.</summary>
        private double _pointerUsedAt = double.NegativeInfinity;

        /// <summary>Lo que solo sabe el sistema: si se está escribiendo, hay un botón pulsado o falta la tecla pedida.</summary>
        public Func<bool> IsBusy = () => false;

        public EdgeGestures(EdgeSettings settings, double width, double height)
        {
            _settings = settings;
            _width = width;
            _height = height;
        }

        public void Use(EdgeSettings settings)
        {
            _settings = settings;
            _phase = Phase.Idle;
            _lastTap = null;
        }

        private double Strip => _settings.Width == EdgeWidth.Narrow ? 3.5 : _settings.Width == EdgeWidth.Wide ? 8 : 5;
        private double Reach => _settings.Area == EdgeArea.Half ? _height * 0.5 : _settings.Area == EdgeArea.ThreeQuarters ? _height * 0.75 : _height;
        private static bool IsSide(Edge edge) => edge == Edge.Left || edge == Edge.Right;

        /// <summary>Lo que hay del dedo al borde, hacia dentro.</summary>
        private double Depth(Finger finger, Edge edge)
        {
            return edge switch
            {
                Edge.Left => finger.X,
                Edge.Right => _width - finger.X,
                Edge.Top => _height - finger.Y,
                _ => finger.Y
            };
        }

        private bool IsIn(Finger finger, Edge edge) => Depth(finger, edge) <= Strip && (!IsSide(edge) || finger.Y <= Reach);

        private TapSpot? SpotOf(Finger finger)
        {
            bool near = finger.X <= Corner, far = finger.X >= _width - Corner;
            if (finger.Y >= _height - Corner) return near ? TapSpot.TopLeft : far ? TapSpot.TopRight : null;
            if (finger.Y <= Corner && (near || far)) return near ? TapSpot.BottomLeft : TapSpot.BottomRight;
            return finger.Y <= Strip ? TapSpot.Bottom : null;
        }

        private bool Matters(Finger finger)
        {
            if (SpotOf(finger) is TapSpot spot && _settings.Action(spot) != EdgeAction.None) return true;
            foreach (Edge edge in Enum.GetValues<Edge>())
                if (_settings.Control(edge) != EdgeControl.None && IsIn(finger, edge)) return true;
            return false;
        }

        // ---------------------------------------------------------------- lectura

        /// <param name="fingers">Los dedos apoyados ahora mismo.</param>
        /// <param name="time">En segundos.</param>
        public List<EdgeEvent> Feed(IReadOnlyList<Finger> fingers, double time)
        {
            List<EdgeEvent> events = new List<EdgeEvent>();
            _lastFrame = time;
            if (!_settings.Enabled)
            {
                _phase = Phase.Idle;
                return events;
            }
            bool alone = fingers.Count == 1 && !fingers[0].Palm;
            switch (_phase)
            {
                case Phase.Idle:
                    if (fingers.Count == 0) break;
                    if (!alone || !Matters(fingers[0]) || time - _pointerUsedAt <= PointerRest)
                    {
                        _phase = Phase.Spent;
                        break;
                    }
                    _phase = Phase.Candidate;
                    _start = fingers[0];
                    _startedAt = time;
                    events.Add(new EdgeEvent(EdgeEventKind.Armed));
                    break;

                case Phase.Candidate:
                    if (fingers.Count == 0)
                    {
                        _phase = Phase.Idle;
                        Tapped(time, events);
                    }
                    else if (!alone || fingers[0].Id != _start.Id) _phase = Phase.Spent;
                    else Follow(fingers[0], time, events);
                    break;

                case Phase.Sliding:
                    if (fingers.Count == 0)
                    {
                        if (_lostAt is double lost && time - lost > Grace) Finish(Phase.Idle, events);
                        else _lostAt ??= time;
                        break;
                    }
                    double step = IsSide(_edge) ? fingers[0].Y - _last.Y : fingers[0].X - _last.X;
                    // Otro dedo, la palma, irse hacia dentro o un salto que un dedo no da: se acabó.
                    if (!alone || Depth(fingers[0], _edge) >= Strip + 9 || Math.Abs(step) >= 25)
                    {
                        Finish(Phase.Spent, events);
                        break;
                    }
                    _last = fingers[0];
                    _lostAt = null;
                    if (step != 0) events.Add(new EdgeEvent(EdgeEventKind.Moved, _edge, step / Length(_edge)));
                    break;

                case Phase.Spent:
                    if (fingers.Count > 0) break;
                    _phase = Phase.Idle;
                    _pointerUsedAt = time;
                    break;
            }
            return events;
        }

        /// <summary>Cierra el gesto si el dedo se ha levantado o el panel ha dejado de contar.</summary>
        public List<EdgeEvent> Expire(double time)
        {
            List<EdgeEvent> events = new List<EdgeEvent>();
            if (_phase != Phase.Sliding) return events;
            if (_lostAt is double lost ? time - lost > Grace : time - _lastFrame > 1.5) Finish(Phase.Idle, events);
            return events;
        }

        private void Finish(Phase next, List<EdgeEvent> events)
        {
            _phase = next;
            _lostAt = null;
            events.Add(new EdgeEvent(EdgeEventKind.Ended, _edge));
        }

        /// <summary>Al dedo le cuesta llegar a la esquina misma: el recorrido completo termina un poco antes.</summary>
        private double Length(Edge edge) => (IsSide(edge) ? Reach : _width) - 10;

        private void Follow(Finger finger, double time, List<EdgeEvent> events)
        {
            double dx = finger.X - _start.X, dy = finger.Y - _start.Y;
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) < Start)
            {
                // Un dedo que descansa en el borde no está esperando para deslizarse.
                if (time - _startedAt > Patience) _phase = Phase.Spent;
                return;
            }
            bool upright = Math.Abs(dy) > Math.Abs(dx);
            double along = upright ? dy : dx, across = upright ? dx : dy;
            Edge? found = null;
            foreach (Edge edge in upright ? new[] { Edge.Left, Edge.Right } : new[] { Edge.Top, Edge.Bottom })
                if (found == null && _settings.Control(edge) != EdgeControl.None && IsIn(_start, edge)) found = edge;
            if (Math.Abs(along) < Straightness * Math.Abs(across) || found == null || Depth(finger, found.Value) > Strip + 1.5 || IsBusy())
            {
                _phase = Phase.Spent;
                return;
            }
            if (_settings.Control(found.Value) != EdgeControl.Tracks)
            {
                _phase = Phase.Sliding;
                _edge = found.Value;
                _last = finger;
                _lostAt = null;
                events.Add(new EdgeEvent(EdgeEventKind.Began, _edge));
                return;
            }
            if (time - _startedAt > SwipeTime)
            {
                _phase = Phase.Spent;
                return;
            }
            if (Math.Abs(along) < Swipe) return;
            _phase = Phase.Spent;
            events.Add(new EdgeEvent(EdgeEventKind.Swiped, found.Value, 0, along > 0));
        }

        private void Tapped(double time, List<EdgeEvent> events)
        {
            if (time - _startedAt > TapTime || !(SpotOf(_start) is TapSpot spot) || _settings.Action(spot) == EdgeAction.None || IsBusy())
            {
                _lastTap = null;
                return;
            }
            if (_lastTap is { } last && last.Spot == spot && _startedAt - last.At <= DoubleTapTime)
            {
                _lastTap = null;
                events.Add(new EdgeEvent(EdgeEventKind.DoubleTapped, Spot: spot));
                return;
            }
            _lastTap = (spot, time);
        }
    }

    /// <summary>
    /// Junta los avisos del panel táctil en fotogramas. Cada aviso trae unos pocos dedos; si hay más,
    /// llegan en varios seguidos y solo el primero dice cuántos son.
    /// </summary>
    internal sealed class FingerFrames
    {
        private readonly List<Finger> _fingers = new List<Finger>();
        private int _missing;

        /// <param name="count">Cuántos dedos anuncia el aviso; 0 si es la continuación del anterior.</param>
        /// <param name="slots">Los que trae, apoyados o recién levantados.</param>
        /// <returns>Los dedos apoyados, o null si faltan avisos.</returns>
        public List<Finger> Add(int count, IReadOnlyList<(Finger Finger, bool Down)> slots)
        {
            if (count > 0)
            {
                _fingers.Clear();
                _missing = count;
            }
            else if (_missing == 0) return new List<Finger>();
            for (int i = 0; i < slots.Count && _missing > 0; i++, _missing--)
                if (slots[i].Down) _fingers.Add(slots[i].Finger);
            return _missing > 0 && slots.Count > 0 ? null : new List<Finger>(_fingers);
        }
    }
}
