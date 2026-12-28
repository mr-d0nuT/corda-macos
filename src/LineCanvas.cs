using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CordaWin
{
    /// <summary>
    /// Dibuja la cuerda y mueve las prendas. Cada prenda es un dibujo que solo se repinta
    /// cuando cambia; en cada fotograma se actualiza únicamente su postura.
    /// </summary>
    internal sealed class LineCanvas : FrameworkElement
    {
        private const double GarmentGap = 20.0;
        private const double KnotGap = 26.0;
        private const double SideMargin = 28.0;
        private const double GuestLift = 20.0;
        private const double BraidWidth = 1.7;
        private const double FirstClip = 0.11;      // segundos desde que se suelta hasta que cierra cada pinza
        private const double SecondClip = 0.21;

        /// <summary>Un valor con inercia: muelle amortiguado hacia un objetivo.</summary>
        private struct Spring
        {
            public double Value, Speed;

            public void Pull(double target, double stiffness, double friction, double dt)
            {
                Speed += ((target - Value) * stiffness - Speed * friction) * dt;
                Value += Speed * dt;
            }
        }

        private sealed class Hanger
        {
            public Garment Garment;
            public readonly ContainerVisual Root = new ContainerVisual();
            public readonly DrawingVisual Cloth = new DrawingVisual();
            public readonly ContainerVisual Behind = new ContainerVisual();   // las palas de atrás, bajo la cuerda
            public readonly PinVisual LeftPin = new PinVisual();
            public readonly PinVisual RightPin = new PinVisual();
            public readonly DrawingVisual Extras = new DrawingVisual();
            public Spring X;
            public Spring Sway;                                 // grados de vaivén de la tela
            public Spring Unroll = new Spring { Value = 1.0 };  // 0 enrollada, 1 extendida
            public double Zoom;
            public double Target;
            public bool Placed;
            public bool Fallen;     // ya no cuelga: solo guarda el hueco
            public Spring Lift;                                     // cuánto cuelga por debajo de la cuerda
            public Spring LeftClip = new Spring { Value = 1.0 };    // 0 pinza abierta, 1 cerrada
            public Spring RightClip = new Spring { Value = 1.0 };
            public double Held = 10.0;                              // segundos desde que se soltó
            public (GarmentLook, bool, bool, double, string, object, object)? Painted;

            public Hanger()
            {
                Root.Children.Add(Cloth);
                Root.Children.Add(LeftPin.Front);
                Root.Children.Add(RightPin.Front);
                Behind.Children.Add(LeftPin.Back);
                Behind.Children.Add(RightPin.Back);
                Root.Children.Add(Extras);
                RenderOptions.SetBitmapScalingMode(Cloth, BitmapScalingMode.HighQuality);
            }
        }

        private readonly VisualCollection _layers;
        private readonly DrawingVisual _backdrop = new DrawingVisual();
        private readonly DrawingVisual _rope = new DrawingVisual();
        private readonly DrawingVisual _knot = new DrawingVisual();
        private readonly ContainerVisual _behind = new ContainerVisual();
        private readonly ContainerVisual _garments = new ContainerVisual();
        private readonly DrawingVisual _outOfSight = new DrawingVisual();
        private readonly DrawingVisual _message = new DrawingVisual();
        private readonly List<Hanger> _hangers = new List<Hanger>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private double _lastFrame;
        private Garment _hovered;
        private GarmentPart _hoveredPart;
        private bool _pressedButton;    // el clic anterior fue en la cruz o en la chincheta
        private Garment _pressed;
        private Point _pressedAt;
        private List<Garment> _shown = new List<Garment>();
        private Hanger _carried;        // la que se está llevando a otro sitio de la cuerda
        private double _grip;           // del ratón al centro de la prenda que se lleva
        private Hanger _guest;          // lo que llega de fuera y todavía no está colgado
        private Spring _dip;            // cuánto cede la cuerda con el peso, y dónde
        private double _dipAt;
        private bool _catchesDrops;
        // La cuerda puede ser mucho más larga que la pantalla. Las posiciones de las prendas son
        // siempre las de la pantalla; al desplazarla se mueven todas.
        private double _offset;
        private double _length;
        private double? _glide;         // a dónde se está yendo sola
        private double _pointer;
        private double _backdropWidth;  // 0 si no está pintado
        private Garment _copied;
        private DateTime _copiedUntil;
        private string _messageText = "";
        private DateTime _messageUntil;
        private (double, bool, bool, double, double, double, double, string)? _ropePainted;
        private (int, int, double, bool, double)? _outOfSightPainted;
        private (string, double, bool, double)? _messagePainted;

        public event Action<Garment> CopyRequested;
        public event Action<Garment> OpenRequested;
        public event Action<Garment> TakeDownRequested;
        public event Action<Garment> PinRequested;
        public event Action<Garment> DragRequested;
        public event Action<Garment> MenuRequested;
        /// <summary>La prenda se ha dejado entre estas dos; en los extremos, null.</summary>
        public event Action<Garment, Garment, Garment> PlaceRequested;
        /// <summary>Se ha soltado algo de fuera entre estas dos prendas. Lo atiende SettleGuest o DismissGuest.</summary>
        public event Action<IDataObject, Garment, Garment> DropRequested;
        /// <summary>Cómo se ve lo que se está arrastrando.</summary>
        public Func<IDataObject, Garment> GuestFor;

        public Garment Selected { get; set; }
        public bool ShowNumbers { get; set; }
        public bool HasGaps => _hangers.Exists(h => h.Fallen);
        public bool Carrying => _carried != null;
        internal bool IsHovering => _hovered != null;
        public Garment Guest => _guest?.Garment;
        public double GuestCenter => _guest?.Target ?? ActualWidth / 2;

        /// <summary>Mientras haya un botón pulsado, para poder soltar entre prendas.</summary>
        public bool CatchesDrops
        {
            get => _catchesDrops;
            set
            {
                if (_catchesDrops == value) return;
                _catchesDrops = value;
                PaintBackdrop();
            }
        }

        /// <summary>
        /// Lo transparente de la ventana no recibe nada: ni lo que se arrastra ni los dos dedos, que
        /// moverían el programa de detrás. Cuando hace falta se rellena con un color que no se ve.
        /// Si no, los clics entre las prendas siguen pasando.
        /// </summary>
        private void PaintBackdrop()
        {
            double width = _catchesDrops || IsLong ? ActualWidth : 0;
            if (width == _backdropWidth) return;
            _backdropWidth = width;
            using (DrawingContext dc = _backdrop.RenderOpen())
                if (width > 0) dc.DrawRectangle(Theme.Brush(1, 128, 128, 128), null, new Rect(0, 0, width, ActualHeight));
        }

        public LineCanvas()
        {
            Focusable = true;
            AllowDrop = true;
            FocusVisualStyle = null;
            _layers = new VisualCollection(this) { _backdrop, _behind, _rope, _knot, _garments, _outOfSight, _message };
            DrawKnot();
            SizeChanged += (s, e) => { Arrange(true); Step(0); };
            // Con la cuerda recogida no se anima nada: ni CPU ni batería.
            IsVisibleChanged += (s, e) =>
            {
                CompositionTarget.Rendering -= OnFrame;
                if (!IsVisible) { Leave(); RemoveGuest(); return; }
                _lastFrame = _clock.Elapsed.TotalSeconds;
                CompositionTarget.Rendering += OnFrame;
            };
        }

        protected override int VisualChildrenCount => _layers.Count;
        protected override Visual GetVisualChild(int index) => _layers[index];
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);

        private double Dip(double x) => _dip.Value * Math.Exp(-(x - _dipAt) * (x - _dipAt) / (230.0 * 230.0));
        private double RopeHeight(double x) => new RopeShape(ActualWidth).HeightAt(x) + Dip(x);
        private double RopeSlope(double x) => new RopeShape(ActualWidth).SlopeAt(x) + Math.Atan((Dip(x + 1) - Dip(x - 1)) / 2) * 180 / Math.PI;

        /// <summary>Un tirón: hacia abajo al colgar, hacia arriba al soltarse un peso.</summary>
        private void Knock(double x, double speed)
        {
            _dipAt = x;
            _dip.Speed += speed;
        }
        private double Dpi => VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // ---------------------------------------------------------------- qué cuelga

        /// <summary>Pone las prendas indicadas, de izquierda a derecha, y conserva los huecos abiertos.</summary>
        public void Show(List<Garment> garments)
        {
            _shown = garments;
            if (_carried != null && _carried != _guest && !garments.Contains(_carried.Garment))
            {
                _carried = null;
                ReleaseMouseCapture();
            }
            List<Hanger> next = new List<Hanger>();
            foreach (Garment garment in garments)
            {
                Hanger hanger = _hangers.Find(h => h.Garment == garment);
                if (hanger == null || hanger.Fallen)
                {
                    bool gap = hanger != null;
                    hanger = hanger ?? new Hanger { Garment = garment };
                    hanger.Fallen = false;
                    if (IsVisible) hanger.Unroll = new Spring { Value = 0.08 };
                    if (!gap) hanger.Placed = false;
                }
                next.Add(hanger);
            }

            // Cada hueco, y lo que está por colgar, sigue a la derecha de la misma vecina que tenía.
            for (int i = 0; i < _hangers.Count; i++)
            {
                if (!_hangers[i].Fallen && _hangers[i] != _guest || next.Contains(_hangers[i])) continue;
                int after = -1;
                for (int j = i - 1; j >= 0 && after < 0; j--) after = next.IndexOf(_hangers[j]);
                next.Insert(after + 1, _hangers[i]);
            }

            _hangers.Clear();
            _hangers.AddRange(next);

            if (_hovered != null && !garments.Contains(_hovered)) _hovered = null;
            if (Selected != null && !garments.Contains(Selected)) Selected = null;
            Stack();
            Arrange(false);
            Step(0);
        }

        /// <summary>
        /// Suelta la prenda, que cae y desaparece. Su hueco queda abierto hasta CloseGaps,
        /// para que las demás no se muevan mientras se descuelgan varias seguidas.
        /// </summary>
        public void LetGo(Garment garment)
        {
            Hanger hanger = _hangers.Find(h => h.Garment == garment && !h.Fallen);
            Window window = Window.GetWindow(this);
            // Una que no se ve no cae: lo haría en la pantalla de al lado.
            if (hanger != null && !IsInSight(hanger)) return;
            // Se respeta "Efectos de animación" de Windows desactivado.
            if (hanger == null || window == null || !IsVisible || !SystemParameters.ClientAreaAnimation) return;

            hanger.Fallen = true;
            bool guest = hanger == _guest;
            if (guest) _guest = null;
            double x = hanger.X.Value;
            Point rope = TransformToAncestor(window).Transform(new Point(x, RopeHeight(x) + hanger.Lift.Value));
            rope.Offset(window.Left, window.Top);
            FallingGarment.LetGo(garment, rope, Posture(hanger), Dpi, !guest, () =>
            {
                if (!hanger.Fallen) return;
                hanger.Root.Opacity = hanger.Behind.Opacity = 0;
                if (!guest) return;
                // Nunca llegó a colgar: no hace falta guardarle el sitio.
                _hangers.Remove(hanger);
                Stack();
                Arrange(false);
            });
            if (!guest) Knock(x, -70);
        }

        public void CloseGaps()
        {
            if (_hangers.RemoveAll(h => h.Fallen) == 0) return;
            Stack();
            Arrange(false);
        }

        public void ShowMessage(string text)
        {
            _messageText = text;
            _messageUntil = DateTime.UtcNow.AddSeconds(1.8);
        }

        public void ShowCopied(Garment garment)
        {
            _copied = garment;
            _copiedUntil = DateTime.UtcNow.AddSeconds(1.3);
            Push(garment, 34);
        }

        /// <summary>Una racha al desplegar la cuerda.</summary>
        public void Gust()
        {
            foreach (Hanger hanger in _hangers) hanger.Sway.Speed += 40;
        }

        private void Push(Garment garment, double speed)
        {
            Hanger hanger = _hangers.Find(h => h.Garment == garment);
            if (hanger != null) hanger.Sway.Speed += speed;
        }

        // ---------------------------------------------------------------- desplazar la cuerda

        private double Limit => Math.Max(0, _length - ActualWidth);
        /// <summary>No cabe entera en la pantalla.</summary>
        public bool IsLong => ActualWidth > 0 && Limit > 0.5;
        public double Offset => _offset;

        /// <summary>
        /// Dos dedos sobre el panel táctil: la cuerda va con ellos. Windows añade él mismo la
        /// inercia, así que en los extremos cede solo un poco y vuelve.
        /// </summary>
        /// <param name="distance">Hacia la derecha, positiva.</param>
        public void Pan(double distance)
        {
            if (!IsLong) return;
            _glide = null;
            double wanted = _offset - distance;
            if (wanted < 0 && distance > 0) wanted = Math.Max(Math.Min(_offset, -36), wanted);
            if (wanted > Limit && distance < 0) wanted = Math.Min(Math.Max(_offset, Limit + 36), wanted);
            Shift(wanted - _offset);
        }

        /// <summary>Con la rueda del ratón, que va a saltos: se llega deslizándose.</summary>
        public void Roll(double distance) => _glide = Clamp((_glide ?? _offset) - distance);

        /// <summary>La trae a la vista, con algo de la vecina.</summary>
        public void Reveal(Garment garment, bool slide = true)
        {
            Hanger hanger = _hangers.Find(h => h.Garment == garment && !h.Fallen);
            if (hanger == null) return;
            double half = GarmentArt.Cloth(garment).Width / 2 + SideMargin + 40;
            double place = hanger.Target + _offset;
            double from = _glide ?? _offset;
            double wanted = Clamp(Math.Min(place - half, Math.Max(from, place + half - ActualWidth)));
            if (wanted == from) return;
            if (slide) _glide = wanted;
            else Shift(wanted - _offset);
        }

        /// <summary>Vuelve al principio.</summary>
        public void Rewind(bool slide = true)
        {
            _glide = slide ? 0 : null;
            if (!slide) Shift(-_offset);
        }

        private double Clamp(double offset) => Math.Min(Limit, Math.Max(0, offset));

        private void Shift(double step)
        {
            if (step == 0) return;
            _offset += step;
            _dipAt -= step;
            foreach (Hanger h in _hangers)
            {
                h.Target -= step;
                if (h == _carried) continue;    // esa va con el ratón
                h.X.Value -= step;
                h.Sway.Speed = Math.Max(-150, Math.Min(150, h.Sway.Speed + step * 0.8));   // la tela se queda un poco atrás
            }
        }

        /// <summary>Lo que se mueve sola: vuelve de los extremos, se desliza o sigue a la prenda que se lleva al borde.</summary>
        private void Drift(double dt)
        {
            if (_carried != null && IsLong)
            {
                const double zone = 80;
                double push = _pointer < zone ? (_pointer - zone) / zone : Math.Max(0, (_pointer - (ActualWidth - zone)) / zone);
                double step = Math.Min(Limit - _offset, Math.Max(-_offset, Math.Max(-1, Math.Min(1, push)) * 1100 * dt));
                if (push == 0 || step == 0) return;
                Shift(step);
                Slide(_pointer);
                return;
            }
            double left = Clamp(_glide ?? _offset) - _offset;
            if (Math.Abs(left) < 0.4) _glide = null;
            Shift(Math.Abs(left) < 0.4 ? left : left * Math.Min(1, dt * 11));
        }

        private bool IsInSight(Hanger hanger)
        {
            double half = GarmentArt.Cloth(hanger.Garment).Width / 2 + 30;    // con lo que añade el vaivén
            return hanger.X.Value > -half && hanger.X.Value < ActualWidth + half;
        }

        // ---------------------------------------------------------------- colocación

        /// <summary>Reparte las prendas por su anchura: centradas si caben y, si no, a lo largo de una cuerda más larga.</summary>
        private void Arrange(bool jump)
        {
            if (ActualWidth <= 0) return;
            double[] centers = new double[_hangers.Count];
            double cursor = 0;
            for (int i = 0; i < _hangers.Count; i++)
            {
                double width = GarmentArt.Cloth(_hangers[i].Garment).Width;
                if (i > 0) cursor += IsPinned(i - 1) && !IsPinned(i) ? KnotGap + GarmentGap : GarmentGap;

                centers[i] = cursor + width / 2;
                cursor += width;
            }
            _length = _hangers.Count == 0 ? 0 : cursor + SideMargin * 2;
            if (jump) _offset = Clamp(_offset);
            double left = Math.Max(SideMargin, (ActualWidth - cursor) / 2) - _offset;
            PaintBackdrop();

            for (int i = 0; i < _hangers.Count; i++)
            {
                Hanger hanger = _hangers[i];
                hanger.Target = left + centers[i];
                if (!jump && hanger.Placed) continue;
                hanger.X = new Spring { Value = hanger.Target };
                hanger.Placed = true;
            }
        }

        /// <summary>De qué lado del nudo está. La que se lleva cambia según por dónde pase.</summary>
        private bool IsPinned(int index)
        {
            Hanger hanger = _hangers[index];
            if (hanger != _carried && hanger != _guest) return hanger.Garment.Pinned;
            Neighbours(index - 1, index + 1, out Garment left, out Garment right);
            return Clothesline.PinnedBetween(left, hanger.Garment, right);
        }

        /// <summary>Las prendas colgadas más cercanas, saltando los huecos.</summary>
        private void Neighbours(int before, int after, out Garment left, out Garment right)
        {
            left = right = null;
            for (int i = before; i >= 0 && left == null; i--) if (!_hangers[i].Fallen) left = _hangers[i].Garment;
            for (int i = after; i < _hangers.Count && right == null; i++) if (!_hangers[i].Fallen) right = _hangers[i].Garment;
        }

        /// <summary>La prenda bajo el ratón se pinta encima de las demás.</summary>
        private void Stack()
        {
            _garments.Children.Clear();
            _behind.Children.Clear();
            foreach (Hanger h in _hangers) _behind.Children.Add(h.Behind);
            bool OnTop(Hanger h) => h.Garment == _hovered || h == _guest || h == _carried;
            foreach (Hanger h in _hangers) if (!OnTop(h)) _garments.Children.Add(h.Root);
            foreach (Hanger h in _hangers) if (OnTop(h)) _garments.Children.Add(h.Root);
        }

        // ---------------------------------------------------------------- movimiento

        private void OnFrame(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double elapsed = Math.Min(0.1, now - _lastFrame);
            if (elapsed <= 0) return;
            _lastFrame = now;
            Advance(elapsed, now);
        }

        internal void Advance(double elapsed, double now = 0)
        {
            Drift(elapsed);
            // Pasos cortos: los muelles siguen estables aunque se pierda algún fotograma.
            int steps = (int)Math.Ceiling(elapsed / 0.012);
            for (int i = 0; i < steps; i++) Move(elapsed / steps, now);
            Step(elapsed);
        }

        private void Move(double dt, double now)
        {
            _dip.Pull(0, 210, 7.5, dt);
            foreach (Hanger h in _hangers)
            {
                if (h != _carried) h.X.Pull(h.Target, 110, 17, dt);
                if (h.Fallen) continue;
                // La brisa avanza de izquierda a derecha, como una ola.
                double wind = 1.7 * Math.Sin(now * 0.95 - h.X.Value * 0.0065) + 0.6 * Math.Sin(now * 2.3 - h.X.Value * 0.013);
                h.Sway.Pull(wind, 27, 2.1, dt);
                h.Sway.Value = Math.Max(-20, Math.Min(20, h.Sway.Value));
                h.Unroll.Pull(1.0, 190, 17, dt);
                h.Zoom += ((h.Garment == _hovered ? 1.0 : 0.0) - h.Zoom) * Math.Min(1.0, dt * 13);
                Fasten(h, dt);
            }
        }

        /// <summary>Al soltarla sube hasta la cuerda, y cada pinza que se cierra da un tirón.</summary>
        private void Fasten(Hanger h, double dt)
        {
            bool waiting = h == _guest;
            h.Lift.Pull(waiting ? GuestLift : 0, 300, 24, dt);
            double before = h.Held;
            h.Held = waiting ? 0 : before + dt;
            bool single = GarmentArt.PinOffset(h.Garment) == 0;
            h.LeftClip.Pull(h.Held < FirstClip ? 0 : 1, 1100, 38, dt);
            h.RightClip.Pull(h.Held < SecondClip ? 0 : 1, 1100, 38, dt);
            if (waiting) return;
            if (before < FirstClip && h.Held >= FirstClip)
            {
                Knock(h.X.Value, single ? 150 : 90);
                h.Sway.Speed += single ? 60 : 26;
            }
            if (!single && before < SecondClip && h.Held >= SecondClip)
            {
                Knock(h.X.Value, 90);
                h.Sway.Speed -= 40;
            }
        }

        /// <summary>Postura respecto al punto de la cuerda: extensión, vaivén, tamaño e inclinación.</summary>
        private Matrix Posture(Hanger hanger)
        {
            Matrix m = Matrix.Identity;
            m.Scale(1, Math.Max(0.02, hanger.Unroll.Value));
            // La tela ondea; el papel, menos, y con una sola pinza gira entero a su alrededor.
            bool paper = hanger.Garment.Kind == GarmentKind.File;
            if (paper && GarmentArt.PinOffset(hanger.Garment) == 0) m.Rotate(-0.7 * hanger.Sway.Value);
            else m.Skew(hanger.Sway.Value * (paper ? 0.6 : 1), 0);
            double zoom = 1 + 0.04 * hanger.Zoom;
            m.Scale(zoom, zoom);
            m.Rotate(RopeSlope(hanger.X.Value));
            return m;
        }

        private Matrix Placement(Hanger hanger)
        {
            Matrix m = Posture(hanger);
            m.Translate(hanger.X.Value, RopeHeight(hanger.X.Value));
            return m;
        }

        /// <summary>Lleva el estado actual a los dibujos.</summary>
        private void Step(double dt)
        {
            if (ActualWidth <= 0) return;
            double dpi = Dpi;
            int loose = 0;
            foreach (Hanger h in _hangers)
            {
                if (h.Fallen) continue;
                Garment g = h.Garment;
                int number = g.Pinned || h == _guest ? 0 : ++loose;
                if (!IsInSight(h))
                {
                    if (h.Root.Opacity > 0) h.Root.Opacity = h.Behind.Opacity = 0;
                    continue;
                }
                GarmentLook look = new GarmentLook(
                    g == _hovered, g == _hovered ? _hoveredPart : GarmentPart.Cloth, g == Selected,
                    g == _copied && DateTime.UtcNow < _copiedUntil,
                    ShowNumbers && number <= 9 ? number : 0, h == _guest || h == _carried);

                (GarmentLook, bool, bool, double, string, object, object) state =
                    (look, g.Pinned, Theme.IsLight, dpi, g.Text + Texts.Language, g.Look, g.Thumbnail);
                if (h.Painted != state)
                {
                    h.Painted = state;
                    using (DrawingContext dc = h.Cloth.RenderOpen()) GarmentArt.DrawCloth(dc, g, look, dpi);
                    using (DrawingContext dc = h.Extras.RenderOpen()) GarmentArt.DrawExtras(dc, g, look, dpi);
                    PosePins(h);
                }
                if (h.Held < 2)
                {
                    PosePins(h);
                    h.Cloth.Transform = h.Extras.Transform = new TranslateTransform(0, h.Lift.Value);
                }
                h.Root.Opacity = h.Behind.Opacity = Math.Min(1.0, h.Unroll.Value * 2.5);
                h.Root.Transform = h.Behind.Transform = new MatrixTransform(Placement(h));
            }
            PlaceKnot();
            DrawRope(dpi);
            DrawOutOfSight(dpi);
            DrawMessage(dpi);
        }

        /// <summary>Cuántas esperan a cada lado, para que se sepa que hay más.</summary>
        internal (int Left, int Right) OutOfSight()
        {
            int left = 0, right = 0;
            foreach (Hanger h in _hangers)
            {
                if (h.Fallen || h == _guest) continue;
                if (h.X.Value < 0) left++;
                else if (h.X.Value > ActualWidth) right++;
            }
            return (left, right);
        }

        private void DrawOutOfSight(double dpi)
        {
            (int left, int right) = OutOfSight();
            (int, int, double, bool, double) state = (left, right, ActualWidth, Theme.IsLight, dpi);
            if (_outOfSightPainted == state) return;
            _outOfSightPainted = state;
            using (DrawingContext dc = _outOfSight.RenderOpen())
            {
                if (left > 0) GarmentArt.DrawLabel(dc, "‹  " + left, new Point(34, ActualHeight - 18), 11.5, dpi);
                if (right > 0) GarmentArt.DrawLabel(dc, right + "  ›", new Point(ActualWidth - 34, ActualHeight - 18), 11.5, dpi);
            }
        }

        private static void PosePins(Hanger h)
        {
            double offset = GarmentArt.PinOffset(h.Garment);
            PosePin(h.LeftPin, true, h.Garment.Pinned, -offset, offset == 0 ? 1 : -1, h.LeftClip.Value);
            PosePin(h.RightPin, offset > 0, h.Garment.Pinned, offset, 1, h.RightClip.Value);
        }

        /// <summary>Abierta espera un poco por encima de la cuerda; al cerrarse, baja y muerde por los dos lados.</summary>
        private static void PosePin(PinVisual pin, bool visible, bool pinned, double x, int side, double closed)
        {
            pin.Draw(visible, pinned, 1 - closed);
            Matrix m = Matrix.Identity;
            m.Rotate(side * 7.0 * (1 - closed));
            m.Translate(x, -7.0 * (1 - closed));
            pin.Place(m);
        }

        // ---------------------------------------------------------------- cuerda

        private void DrawRope(double dpi)
        {
            double dip = Math.Round(_dip.Value, 1);
            // El trenzado corre con la cuerda. Se mide en gruesos del trazo, y se repite cada 3,4.
            double braid = Math.Round((_offset / BraidWidth % 3.4 + 3.4) % 3.4, 1);
            (double, bool, bool, double, double, double, double, string) state =
                (ActualWidth, _hangers.Count == 0, Theme.IsLight, dpi, dip, dip == 0 ? 0 : _dipAt, braid, Texts.Language);
            if (_ropePainted == state) return;
            _ropePainted = state;

            StreamGeometry path = new StreamGeometry();
            using (StreamGeometryContext c = path.Open())
            {
                c.BeginFigure(new Point(-6, RopeHeight(-6)), false, false);
                for (int i = 0; i <= 80; i++)
                {
                    double x = (ActualWidth + 6) * i / 80.0;
                    c.LineTo(new Point(x, RopeHeight(x)), true, true);
                }
            }
            path.Freeze();

            using (DrawingContext dc = _rope.RenderOpen())
            {
                dc.PushTransform(new TranslateTransform(0, 2));
                dc.DrawGeometry(null, new Pen(Theme.Brush(34, 0, 0, 0), 5.5), path);
                dc.DrawGeometry(null, new Pen(Theme.Brush(50, 0, 0, 0), 3.6), path);
                dc.Pop();
                dc.DrawGeometry(null, new Pen(Theme.Brush(Color.FromRgb(138, 104, 62)), 3.8), path);
                dc.DrawGeometry(null, new Pen(Theme.Brush(Color.FromRgb(196, 160, 108)), 2.8), path);
                // Los cabos trenzados
                dc.DrawGeometry(null, new Pen(Theme.Brush(Color.FromRgb(232, 206, 160)), BraidWidth)
                {
                    DashStyle = new DashStyle(new double[] { 1.5, 1.9 }, braid),
                    DashCap = PenLineCap.Round
                }, path);

                if (_hangers.Count == 0)
                {
                    GarmentArt.DrawLabel(dc, Texts.T("Aún no hay nada tendido. Haz una captura con Win + Mayús + S, copia algo o arrastra un archivo."),
                        new Point(ActualWidth / 2, RopeHeight(ActualWidth / 2) + 34), 12.5, dpi);
                }
            }
        }

        private void DrawKnot()
        {
            using (DrawingContext dc = _knot.RenderOpen())
            {
                Pen fray = new Pen(Theme.Brush(Color.FromRgb(196, 160, 108)), 1.8) { EndLineCap = PenLineCap.Round };
                dc.DrawLine(fray, new Point(-1, 2), new Point(-5, 14));
                dc.DrawLine(fray, new Point(1, 2), new Point(3.5, 16));
                Pen edge = new Pen(Theme.Brush(Color.FromRgb(138, 104, 62)), 0.9);
                Brush hemp = Theme.Brush(Color.FromRgb(214, 182, 132));
                dc.PushTransform(new RotateTransform(32));
                dc.DrawEllipse(hemp, edge, new Point(0, 0), 6.4, 4.2);
                dc.Pop();
                dc.PushTransform(new RotateTransform(-32));
                dc.DrawEllipse(hemp, edge, new Point(0, 0), 6.4, 4.2);
                dc.Pop();
            }
        }

        /// <summary>El nudo separa lo fijado, a su izquierda, del resto.</summary>
        private void PlaceKnot()
        {
            int next = 0;
            while (next < _hangers.Count && IsPinned(next)) next++;
            bool visible = next > 0 && next < _hangers.Count;
            _knot.Opacity = visible ? 1 : 0;
            if (!visible) return;
            Hanger a = _hangers[next - 1], b = _hangers[next];
            double x = (a.X.Value + GarmentArt.Cloth(a.Garment).Right + b.X.Value + GarmentArt.Cloth(b.Garment).Left) / 2;
            _knot.Transform = new TranslateTransform(x, RopeHeight(x));
        }

        private void DrawMessage(double dpi)
        {
            string text = DateTime.UtcNow < _messageUntil ? _messageText : "";
            (string, double, bool, double) state = (text, ActualWidth, Theme.IsLight, dpi);
            if (_messagePainted == state) return;
            _messagePainted = state;
            using (DrawingContext dc = _message.RenderOpen())
            {
                if (text.Length > 0)
                    GarmentArt.DrawLabel(dc, text, new Point(ActualWidth / 2, ActualHeight - 18), 11.5, dpi);
            }
        }

        // ---------------------------------------------------------------- ratón

        internal Garment GarmentAt(Point p, out GarmentPart part) => Find(p, out part)?.Garment;

        private Hanger Find(Point p, out GarmentPart part)
        {
            part = GarmentPart.Cloth;
            // Del dibujo de encima al de abajo.
            for (int i = _garments.Children.Count - 1; i >= 0; i--)
            {
                Hanger h = _hangers.Find(x => x.Root == _garments.Children[i]);
                if (h == null || h.Fallen || h == _guest || !IsInSight(h)) continue;
                Matrix m = Placement(h);
                if (!m.HasInverse) continue;
                m.Invert();
                Point local = m.Transform(p);
                // Los dos botones asoman por fuera de la prenda.
                if ((local - GarmentArt.PinButton(h.Garment)).Length < GarmentArt.ButtonReach) part = GarmentPart.Pin;
                else if (!h.Garment.Pinned && (local - GarmentArt.Cross(h.Garment)).Length < GarmentArt.ButtonReach) part = GarmentPart.Cross;
                else if (!GarmentArt.Cloth(h.Garment).Contains(local)) continue;
                return h;
            }
            return null;
        }

        private void Leave()
        {
            _pressed = null;
            StopCarrying();
            _hoveredPart = GarmentPart.Cloth;
            if (_hovered == null) return;
            _hovered = null;
            Stack();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this);
            // El ratón solo llega aquí si ya no se arrastra nada de fuera.
            if (_carried != null && !IsMouseCaptured) EndDragOver();
            if (_pressed != null || _carried != null)
            {
                if (e.LeftButton == MouseButtonState.Pressed) CarryTo(p);
                else ReleaseMouseCapture();
                return;
            }
            Hover(p);
        }

        internal void Hover(Point p)
        {
            Hanger hanger = Find(p, out _hoveredPart);
            if (hanger?.Garment != _hovered)
            {
                _hovered = hanger?.Garment;
                if (hanger != null) hanger.Sway.Speed += p.X < hanger.X.Value ? -26 : 26;
                Stack();
            }
            Cursor = hanger != null ? Cursors.Hand : Cursors.Arrow;
        }

        /// <summary>
        /// La rueda del ratón gira a golpes de 120; un panel táctil manda valores sueltos, y con dos
        /// dedos hacia arriba o hacia abajo no se le pide nada a la cuerda.
        /// </summary>
        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            e.Handled = true;
            if (e.Delta % 120 == 0) Roll(e.Delta * 1.2);
        }

        /// <param name="delta">Lo que manda Windows: positivo cuando se quiere ver lo que hay a la derecha.</param>
        public void WheelSideways(int delta)
        {
            if (delta % 120 == 0) Roll(-delta * 1.2);
            else Pan(-delta * 0.9);
            if (_carried == null && _pressed == null && IsMouseOver) Hover(Mouse.GetPosition(this));
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (!IsMouseCaptured) Leave();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) => Press(e.GetPosition(this), e.ClickCount);
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => Release();

        internal void Press(Point p, int clicks)
        {
            _pressed = null;
            _pressedAt = p;
            Hanger hanger = Find(p, out GarmentPart part);
            // Al fijarla se va a otro sitio: el segundo clic seguido caería en la que ocupa el suyo.
            bool stray = clicks > 1 && _pressedButton;
            if (clicks == 1) _pressedButton = part != GarmentPart.Cloth;
            if (hanger == null || stray) return;
            if (part == GarmentPart.Cross) TakeDownRequested?.Invoke(hanger.Garment);
            else if (part == GarmentPart.Pin)
            {
                if (clicks == 1) PinRequested?.Invoke(hanger.Garment);
            }
            else if (clicks == 2) OpenRequested?.Invoke(hanger.Garment);
            else
            {
                _pressed = hanger.Garment;
                // Sin capturarlo, el ratón se perdería al cruzar lo transparente entre dos prendas.
                CaptureMouse();
            }
        }

        internal void Release()
        {
            Garment clicked = _pressed;
            Hanger carried = _carried;
            Garment left = null, right = null;
            if (carried != null)
            {
                int index = _hangers.IndexOf(carried);
                Neighbours(index - 1, index + 1, out left, out right);
            }
            _pressed = null;
            _carried = null;
            ReleaseMouseCapture();
            if (carried != null) PlaceRequested?.Invoke(carried.Garment, left, right);
            else if (clicked != null) CopyRequested?.Invoke(clicked);
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            _pressed = null;
            StopCarrying();
        }

        // ---------------------------------------------------------------- llevar una prenda

        /// <summary>La prenda corre por la cuerda con el ratón y las demás le hacen sitio.</summary>
        internal void CarryTo(Point p)
        {
            if (_carried == null)
            {
                if ((p - _pressedAt).Length <= 12) return;
                _carried = _hangers.Find(h => h.Garment == _pressed && !h.Fallen);
                _pressed = null;
                if (_carried == null) return;
                _grip = _carried.X.Value - _pressedAt.X;
                _hovered = _carried.Garment;
                _hoveredPart = GarmentPart.Cloth;
                Stack();
            }

            // Fuera de la franja deja de ser un cambio de sitio: se arrastra a otra aplicación.
            if (p.Y > ActualHeight || p.Y < -40 || p.X < 0 || p.X > ActualWidth)
            {
                Garment garment = _carried.Garment;
                StopCarrying();
                DragRequested?.Invoke(garment);
                return;
            }

            Slide(p.X);
        }

        private void Slide(double pointer)
        {
            _pointer = pointer;
            double x = pointer + _grip;
            // La tela se queda atrás al correr.
            _carried.Sway.Speed -= Math.Max(-25, Math.Min(25, (x - _carried.X.Value) * 1.5));
            _carried.X = new Spring { Value = x };
            int at = _hangers.FindAll(h => h != _carried && h.Target < x).Count;
            if (at == _hangers.IndexOf(_carried)) return;
            _hangers.Remove(_carried);
            _hangers.Insert(at, _carried);
            Arrange(false);
        }

        /// <summary>Deja la prenda donde estaba.</summary>
        public void StopCarrying()
        {
            if (_carried == null || _carried == _guest) return;
            _carried = null;
            ReleaseMouseCapture();
            Show(_shown);
        }

        // ---------------------------------------------------------------- soltar algo de fuera

        /// <summary>Copiar siempre: si se dijera "mover", el programa de origen borraría el original.</summary>
        private static DragDropEffects EffectOf(DragEventArgs e)
        {
            if (!DroppedData.CanRead(e.Data)) return DragDropEffects.None;
            if ((e.AllowedEffects & DragDropEffects.Copy) != 0) return DragDropEffects.Copy;
            return e.AllowedEffects & DragDropEffects.Link;
        }

        protected override void OnDragEnter(DragEventArgs e) => OnDragOver(e);

        protected override void OnDragOver(DragEventArgs e)
        {
            e.Handled = true;
            e.Effects = EffectOf(e);
            if (e.Effects == DragDropEffects.None) return;
            if (_carried == null && (_guest != null || !Welcome(GuestFor?.Invoke(e.Data), e.GetPosition(this).X)))
            {
                e.Effects = DragDropEffects.None;
                return;
            }
            ShowMessage(Texts.T("Suéltalo para colgarlo"));
            Slide(e.GetPosition(this).X);
        }

        /// <summary>Lo que se arrastra aparece colgando del ratón, con las pinzas abiertas esperando.</summary>
        internal bool Welcome(Garment garment, double x)
        {
            // Mientras se decide qué hacer con lo anterior, no se admite nada más.
            if (garment == null || _guest != null) return false;
            _grip = 0;
            _pointer = x;
            _carried = _hangers.Find(h => h.Garment == garment && !h.Fallen);
            if (_carried == null)
            {
                _guest = _carried = new Hanger
                {
                    Garment = garment, Placed = true, Held = 0,
                    X = new Spring { Value = x },
                    Lift = new Spring { Value = GuestLift + 26 },
                    Unroll = new Spring { Value = 0.6 },
                    LeftClip = new Spring(), RightClip = new Spring()
                };
                _hangers.Insert(_hangers.FindAll(h => h.Target < x).Count, _guest);
                Arrange(false);
            }
            Stack();
            return true;
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            e.Handled = true;
            EndDragOver();
        }

        /// <summary>Lo arrastrado se ha ido sin soltarse.</summary>
        private void EndDragOver()
        {
            if (_carried == null) return;
            bool own = _carried != _guest;
            _carried = null;
            _messageUntil = DateTime.MinValue;
            if (own) Show(_shown);
            else RemoveGuest();
        }

        protected override void OnDrop(DragEventArgs e)
        {
            OnDragOver(e);
            if (e.Effects == DragDropEffects.None || _carried == null) return;
            _messageUntil = DateTime.MinValue;
            int index = _hangers.IndexOf(_carried);
            Neighbours(index - 1, index + 1, out Garment left, out Garment right);
            _carried = null;
            DropRequested?.Invoke(e.Data, left, right);
        }

        /// <summary>Se queda: lo que esperaba pasa a ser esta prenda, y las pinzas se cierran.</summary>
        public void SettleGuest(Garment garment)
        {
            if (_guest == null) return;
            _guest.Garment = garment;
            _guest.Painted = null;
            _guest = null;
        }

        /// <summary>Al final no se cuelga: cae y desaparece, como al pulsar la cruz.</summary>
        public void DismissGuest()
        {
            if (_guest == null) return;
            LetGo(_guest.Garment);
            RemoveGuest();
        }

        private void RemoveGuest()
        {
            if (_guest == null) return;
            if (_carried == _guest) _carried = null;
            _hangers.Remove(_guest);
            _guest = null;
            Stack();
            Arrange(false);
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            Hanger hanger = Find(e.GetPosition(this), out _);
            if (hanger != null) MenuRequested?.Invoke(hanger.Garment);
        }
    }
}
