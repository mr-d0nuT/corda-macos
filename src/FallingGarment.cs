using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace CuerdaWin
{
    /// <summary>
    /// La prenda descolgada mientras cae. Va en una ventana propia, transparente a los
    /// clics, porque la de la cuerda es una franja estrecha y la cortaría.
    /// </summary>
    internal sealed class FallingGarment : Window
    {
        private const double Around = 250.0;
        private const double Above = 16.0;

        private readonly DrawingVisual _cloth = new DrawingVisual();
        private readonly DrawingVisual _leftPin = new DrawingVisual();
        private readonly DrawingVisual _rightPin = new DrawingVisual();
        private readonly Stopwatch _clock = new Stopwatch();
        private readonly Matrix _hanging;
        private readonly double _pinOffset;

        /// <param name="ropePoint">Punto de la cuerda del que colgaba, en coordenadas de pantalla.</param>
        /// <param name="hanging">Postura que tenía, respecto a ese punto.</param>
        /// <param name="pinned">Falso si aún no la sujetaba ninguna pinza.</param>
        /// <param name="onScreen">Se llama cuando esta copia ya se ve y se puede ocultar la original.</param>
        public static void LetGo(Garment garment, Point ropePoint, Matrix hanging, double dpi, bool pinned, Action onScreen)
        {
            new FallingGarment(garment, ropePoint, hanging, dpi, pinned, onScreen).Show();
        }

        private FallingGarment(Garment garment, Point ropePoint, Matrix hanging, double dpi, bool pinned, Action onScreen)
        {
            _hanging = hanging;
            _pinOffset = GarmentArt.PinOffset(garment);

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Left = ropePoint.X - Around;
            Top = ropePoint.Y - Above;
            Width = Around * 2;
            Height = Above + FallMotion.Depth + 220;

            using (DrawingContext dc = _cloth.RenderOpen()) GarmentArt.DrawCloth(dc, garment, default, dpi);
            using (DrawingContext dc = _leftPin.RenderOpen()) if (pinned) GarmentArt.DrawPin(dc, garment.Pinned);
            using (DrawingContext dc = _rightPin.RenderOpen()) if (pinned && _pinOffset > 0) GarmentArt.DrawPin(dc, garment.Pinned);
            Content = new VisualHost(_cloth, _leftPin, _rightPin)
            {
                RenderTransform = new TranslateTransform(Around, Above),
                IsHitTestVisible = false
            };
            Pose(0);

            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, true);
            ContentRendered += (s, e) =>
            {
                onScreen();
                _clock.Start();
                CompositionTarget.Rendering += OnFrame;
            };
            Closed += (s, e) => CompositionTarget.Rendering -= OnFrame;
        }

        private void OnFrame(object sender, EventArgs e)
        {
            double time = _clock.Elapsed.TotalSeconds;
            if (time >= FallMotion.Duration) Close();
            else Pose(time);
        }

        private void Pose(double time)
        {
            Pose(_cloth, _leftPin, _rightPin, _hanging, _pinOffset, time);
        }

        internal static void Pose(DrawingVisual cloth, DrawingVisual leftPin, DrawingVisual rightPin,
            Matrix hanging, double pinOffset, double time)
        {
            cloth.Transform = new MatrixTransform(FallMotion.ClothAt(time, hanging, pinOffset));
            cloth.Opacity = FallMotion.ClothOpacity(time);
            PosePin(leftPin, hanging, -pinOffset, FallMotion.PinProgress(time, false), -1);
            PosePin(rightPin, hanging, pinOffset, FallMotion.PinProgress(time, true), 1);
        }

        private static void PosePin(DrawingVisual pin, Matrix hanging, double x, double progress, int side)
        {
            Matrix m = Matrix.Identity;
            m.Rotate(side * 26.0 * progress);
            m.Translate(x + side * 5.0 * progress, -9.0 * Math.Sin(progress * Math.PI));
            m.Append(hanging);
            pin.Transform = new MatrixTransform(m);
            pin.Opacity = 1.0 - progress * progress;
        }
    }

    /// <summary>Muestra dibujos sueltos dentro de una ventana.</summary>
    internal sealed class VisualHost : FrameworkElement
    {
        private readonly VisualCollection _children;

        public VisualHost(params Visual[] visuals)
        {
            _children = new VisualCollection(this);
            foreach (Visual visual in visuals) _children.Add(visual);
        }

        protected override int VisualChildrenCount => _children.Count;
        protected override Visual GetVisualChild(int index) => _children[index];
    }
}
