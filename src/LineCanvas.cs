using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CuerdaWin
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
        private const double SlotWidth = 166.0;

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
            public readonly DrawingVisual LeftPin = new DrawingVisual();
            public readonly DrawingVisual RightPin = new DrawingVisual();
            public readonly DrawingVisual Extras = new DrawingVisual();
            public Spring X;
            public Spring Sway;                                 // grados de vaivén de la tela
            public Spring Unroll = new Spring { Value = 1.0 };  // 0 enrollada, 1 extendida
            public double Zoom;
            public double Target;
            public bool Placed;
            public bool Fallen;     // ya no cuelga: solo guarda el hueco
            public (GarmentLook, bool, bool, double, string, string, object)? Painted;

            public Hanger()
            {
                Root.Children.Add(Cloth);
                Root.Children.Add(LeftPin);
                Root.Children.Add(RightPin);
                Root.Children.Add(Extras);
                RenderOptions.SetBitmapScalingMode(Root, BitmapScalingMode.HighQuality);
            }
        }

        private readonly VisualCollection _layers;
        private readonly DrawingVisual _backdrop = new DrawingVisual();
        private readonly DrawingVisual _rope = new DrawingVisual();
        private readonly DrawingVisual _knot = new DrawingVisual();
        private readonly ContainerVisual _garments = new ContainerVisual();
        private readonly DrawingVisual _message = new DrawingVisual();
        private readonly List<Hanger> _hangers = new List<Hanger>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        private double _lastFrame;
        private Garment _hovered;
        private bool _crossHovered;
        private Garment _pressed;
        private Point _pressedAt;
        private List<Garment> _shown = new List<Garment>();
        private Hanger _carried;        // la que se está llevando a otro sitio de la cuerda
        private double _grip;           // del ratón al centro de la prenda que se lleva
        private int _slot = -1;         // hueco abierto para lo que se va a soltar, o -1
        private bool _catchesDrops;
        private Garment _copied;
        private DateTime _copiedUntil;
        private string _messageText = "";
        private DateTime _messageUntil;
        private (double, bool, bool, double)? _ropePainted;
        private (string, double, bool, double)? _messagePainted;

        public event Action<Garment> CopyRequested;
        public event Action<Garment> OpenRequested;
        public event Action<Garment> TakeDownRequested;
        public event Action<Garment> DragRequested;
        public event Action<Garment> MenuRequested;
        /// <summary>La prenda se ha dejado entre estas dos; en los extremos, null.</summary>
        public event Action<Garment, Garment, Garment> PlaceRequested;
        /// <summary>Se ha soltado algo de fuera entre estas dos prendas, a esta altura de la cuerda.</summary>
        public event Action<IDataObject, Garment, Garment, double> DropRequested;

        public Garment Selected { get; set; }
        public bool ShowNumbers { get; set; }
        public bool HasGaps => _hangers.Exists(h => h.Fallen);
        public bool Carrying => _carried != null;

        /// <summary>
        /// Lo transparente de la ventana no recibe nada de lo que se arrastra. Mientras haya
        /// un botón pulsado se rellena con un color que no se ve, para poder soltar entre prendas.
        /// </summary>
        public bool CatchesDrops
        {
            get => _catchesDrops;
            set
            {
                if (_catchesDrops == value) return;
                _catchesDrops = value;
                using (DrawingContext dc = _backdrop.RenderOpen())
                    if (value) dc.DrawRectangle(Theme.Brush(1, 128, 128, 128), null, new Rect(0, 0, ActualWidth, ActualHeight));
            }
        }

        public LineCanvas()
        {
            Focusable = true;
            AllowDrop = true;
            FocusVisualStyle = null;
            _layers = new VisualCollection(this) { _backdrop, _rope, _knot, _garments, _message };
            DrawKnot();
            SizeChanged += (s, e) => { Arrange(true); Step(0); };
            // Con la cuerda recogida no se anima nada: ni CPU ni batería.
            IsVisibleChanged += (s, e) =>
            {
                CompositionTarget.Rendering -= OnFrame;
                if (!IsVisible) { Leave(); return; }
                _lastFrame = _clock.Elapsed.TotalSeconds;
                CompositionTarget.Rendering += OnFrame;
            };
        }

        protected override int VisualChildrenCount => _layers.Count;
        protected override Visual GetVisualChild(int index) => _layers[index];
        protected override HitTestResult HitTestCore(PointHitTestParameters p) => new PointHitTestResult(this, p.HitPoint);

        private RopeShape Rope => new RopeShape(ActualWidth);
        private double Dpi => VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // ---------------------------------------------------------------- qué cuelga

        /// <summary>Pone las prendas indicadas, de izquierda a derecha, y conserva los huecos abiertos.</summary>
        public void Show(List<Garment> garments)
        {
            _shown = garments;
            if (_carried != null && !garments.Contains(_carried.Garment))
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

            // Cada hueco sigue a la derecha de la misma vecina que tenía.
            for (int i = 0; i < _hangers.Count; i++)
            {
                if (!_hangers[i].Fallen || next.Contains(_hangers[i])) continue;
                int after = -1;
                for (int j = i - 1; j >= 0 && after < 0; j--) after = next.IndexOf(_hangers[j]);
                next.Insert(after + 1, _hangers[i]);
            }

            _hangers.Clear();
            _hangers.AddRange(next);
            _slot = Math.Min(_slot, _hangers.Count);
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
            // Se respeta "Efectos de animación" de Windows desactivado.
            if (hanger == null || window == null || !IsVisible || !SystemParameters.ClientAreaAnimation) return;

            hanger.Fallen = true;
            Point rope = TransformToAncestor(window).Transform(new Point(hanger.X.Value, Rope.HeightAt(hanger.X.Value)));
            rope.Offset(window.Left, window.Top);
            FallingGarment.LetGo(garment, rope, Posture(hanger), Dpi, () =>
            {
                if (hanger.Fallen) hanger.Root.Opacity = 0;
            });
            hanger.Cloth.Opacity = 1;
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

        // ---------------------------------------------------------------- colocación

        /// <summary>Reparte las prendas por su anchura. Si no caben, se solapan sin salirse.</summary>
        private void Arrange(bool jump)
        {
            if (_hangers.Count == 0 || ActualWidth <= 0) return;
            double[] centers = new double[_hangers.Count];
            double cursor = 0;
            for (int i = 0; i < _hangers.Count; i++)
            {
                double width = GarmentArt.Cloth(_hangers[i].Garment).Width;
                if (i > 0) cursor += IsPinned(i - 1) && !IsPinned(i) ? KnotGap + GarmentGap : GarmentGap;
                if (i == _slot) cursor += SlotWidth + GarmentGap;
                centers[i] = cursor + width / 2;
                cursor += width;
            }
            if (_slot == _hangers.Count) cursor += GarmentGap + SlotWidth;

            double first = centers[0];
            double span = centers[centers.Length - 1] - first;
            double edges = cursor - span;
            double room = Math.Max(0, ActualWidth - SideMargin * 2 - edges);
            double squeeze = span > room ? room / span : 1.0;
            double left = (ActualWidth - (span * squeeze + edges)) / 2 + first;

            for (int i = 0; i < _hangers.Count; i++)
            {
                Hanger hanger = _hangers[i];
                hanger.Target = left + (centers[i] - first) * squeeze;
                if (!jump && hanger.Placed) continue;
                hanger.X = new Spring { Value = hanger.Target };
                hanger.Placed = true;
            }
        }

        /// <summary>De qué lado del nudo está. La que se lleva cambia según por dónde pase.</summary>
        private bool IsPinned(int index)
        {
            Hanger hanger = _hangers[index];
            if (hanger != _carried) return hanger.Garment.Pinned;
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
            foreach (Hanger h in _hangers) if (h.Garment != _hovered) _garments.Children.Add(h.Root);
            foreach (Hanger h in _hangers) if (h.Garment == _hovered) _garments.Children.Add(h.Root);
        }

        // ---------------------------------------------------------------- movimiento

        private void OnFrame(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double elapsed = Math.Min(0.1, now - _lastFrame);
            if (elapsed <= 0) return;
            _lastFrame = now;
            // Pasos cortos: los muelles siguen estables aunque se pierda algún fotograma.
            int steps = (int)Math.Ceiling(elapsed / 0.012);
            for (int i = 0; i < steps; i++) Move(elapsed / steps, now);
            Step(elapsed);
        }

        private void Move(double dt, double now)
        {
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
            }
        }

        /// <summary>Postura respecto al punto de la cuerda: extensión, vaivén, tamaño e inclinación.</summary>
        private Matrix Posture(Hanger hanger)
        {
            Matrix m = Matrix.Identity;
            m.Scale(1, Math.Max(0.02, hanger.Unroll.Value));
            m.Skew(hanger.Sway.Value, 0);
            double zoom = 1 + 0.04 * hanger.Zoom;
            m.Scale(zoom, zoom);
            m.Rotate(Rope.SlopeAt(hanger.X.Value));
            return m;
        }

        private Matrix Placement(Hanger hanger)
        {
            Matrix m = Posture(hanger);
            m.Translate(hanger.X.Value, Rope.HeightAt(hanger.X.Value));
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
                int number = g.Pinned ? 0 : ++loose;
                GarmentLook look = new GarmentLook(
                    g == _hovered, g == _hovered && _crossHovered, g == Selected,
                    g == _copied && DateTime.UtcNow < _copiedUntil,
                    ShowNumbers && number <= 9 ? number : 0);

                (GarmentLook, bool, bool, double, string, string, object) state =
                    (look, g.Pinned, Theme.IsLight, dpi, g.Text, g.Detail, g.Thumbnail);
                if (h.Painted != state)
                {
                    h.Painted = state;
                    using (DrawingContext dc = h.Cloth.RenderOpen()) GarmentArt.DrawCloth(dc, g, look, dpi);
                    using (DrawingContext dc = h.Extras.RenderOpen()) GarmentArt.DrawExtras(dc, g, look, dpi);
                    using (DrawingContext dc = h.LeftPin.RenderOpen()) GarmentArt.DrawPin(dc, g.Pinned);
                    using (DrawingContext dc = h.RightPin.RenderOpen()) GarmentArt.DrawPin(dc, g.Pinned);
                    double offset = GarmentArt.PinOffset(g);
                    h.LeftPin.Transform = new TranslateTransform(-offset, 0);
                    h.RightPin.Transform = new TranslateTransform(offset, 0);
                }
                h.Root.Opacity = Math.Min(1.0, h.Unroll.Value * 2.5);
                h.Root.Transform = new MatrixTransform(Placement(h));
            }
            PlaceKnot();
            DrawRope(dpi);
            DrawMessage(dpi);
        }

        // ---------------------------------------------------------------- cuerda

        private void DrawRope(double dpi)
        {
            (double, bool, bool, double) state = (ActualWidth, _hangers.Count == 0, Theme.IsLight, dpi);
            if (_ropePainted == state) return;
            _ropePainted = state;

            RopeShape rope = Rope;
            StreamGeometry path = new StreamGeometry();
            using (StreamGeometryContext c = path.Open())
            {
                c.BeginFigure(new Point(-6, rope.HeightAt(-6)), false, false);
                for (int i = 0; i <= 80; i++)
                {
                    double x = (ActualWidth + 6) * i / 80.0;
                    c.LineTo(new Point(x, rope.HeightAt(x)), true, true);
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
                dc.DrawGeometry(null, new Pen(Theme.Brush(Color.FromRgb(232, 206, 160)), 1.7)
                {
                    DashStyle = new DashStyle(new double[] { 1.5, 1.9 }, 0),
                    DashCap = PenLineCap.Round
                }, path);

                if (_hangers.Count == 0)
                {
                    GarmentArt.DrawLabel(dc, "Aún no hay nada tendido. Haz una captura con Win + Mayús + S, copia algo o arrastra un archivo.",
                        new Point(ActualWidth / 2, rope.HeightAt(ActualWidth / 2) + 34), 12.5, dpi);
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
            _knot.Transform = new TranslateTransform(x, Rope.HeightAt(x));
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

        private Hanger Find(Point p, out bool cross)
        {
            cross = false;
            // Del dibujo de encima al de abajo.
            for (int i = _garments.Children.Count - 1; i >= 0; i--)
            {
                Hanger h = _hangers.Find(x => x.Root == _garments.Children[i]);
                if (h == null || h.Fallen) continue;
                Matrix m = Placement(h);
                if (!m.HasInverse) continue;
                m.Invert();
                Point local = m.Transform(p);
                if (!GarmentArt.Cloth(h.Garment).Contains(local)) continue;
                cross = (local - GarmentArt.Cross(h.Garment)).Length <= 12;
                return h;
            }
            return null;
        }

        private void Leave()
        {
            _pressed = null;
            StopCarrying();
            _crossHovered = false;
            if (_hovered == null) return;
            _hovered = null;
            Stack();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this);
            if (_pressed != null || _carried != null)
            {
                if (e.LeftButton == MouseButtonState.Pressed) CarryTo(p);
                else ReleaseMouseCapture();
                return;
            }
            Hanger hanger = Find(p, out _crossHovered);
            if (hanger?.Garment != _hovered)
            {
                _hovered = hanger?.Garment;
                if (hanger != null) hanger.Sway.Speed += p.X < hanger.X.Value ? -26 : 26;
                Stack();
            }
            Cursor = hanger != null ? Cursors.Hand : Cursors.Arrow;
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
            Hanger hanger = Find(p, out bool cross);
            if (hanger == null) return;
            if (cross) TakeDownRequested?.Invoke(hanger.Garment);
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
                _crossHovered = false;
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

            double x = p.X + _grip;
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
            if (_carried == null) return;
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
            ShowMessage("Suéltalo para colgarlo aquí");
            OpenSlot(e.GetPosition(this).X);
        }

        protected override void OnDragLeave(DragEventArgs e)
        {
            e.Handled = true;
            CloseSlot();
        }

        protected override void OnDrop(DragEventArgs e)
        {
            e.Handled = true;
            e.Effects = EffectOf(e);
            if (e.Effects == DragDropEffects.None) return;
            double x = e.GetPosition(this).X;
            OpenSlot(x);
            _messageUntil = DateTime.MinValue;
            Neighbours(_slot - 1, _slot, out Garment left, out Garment right);
            // El hueco sigue abierto hasta que se decida: lo cierra quien atiende el aviso.
            DropRequested?.Invoke(e.Data, left, right, x);
        }

        private void OpenSlot(double x)
        {
            int at = _hangers.FindAll(h => h.Target < x).Count;
            if (at == _slot) return;
            _slot = at;
            Arrange(false);
        }

        public void CloseSlot()
        {
            if (_slot < 0) return;
            _slot = -1;
            Arrange(false);
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            Hanger hanger = Find(e.GetPosition(this), out _);
            if (hanger != null) MenuRequested?.Invoke(hanger.Garment);
        }
    }
}
