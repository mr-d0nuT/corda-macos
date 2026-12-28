using System;
using System.Windows.Media;

namespace CuerdaWin
{
    /// <summary>Una pinza en pantalla: sus dos palas, que se mueven a la vez pero van en capas distintas.</summary>
    internal sealed class PinVisual
    {
        public readonly DrawingVisual Back = new DrawingVisual();
        public readonly DrawingVisual Front = new DrawingVisual();
        private (bool Visible, bool Pinned, double Open)? _painted;

        /// <param name="open">0 cerrada, 1 abierta. Solo se vuelve a dibujar si ha cambiado.</param>
        public void Draw(bool visible, bool pinned, double open)
        {
            (bool, bool, double) state = (visible, pinned, Math.Round(Math.Max(0, Math.Min(1, open)), 2));
            if (_painted == state) return;
            _painted = state;
            using (DrawingContext dc = Back.RenderOpen()) if (visible) ClothesPin.DrawBack(dc, pinned, state.Item3);
            using (DrawingContext dc = Front.RenderOpen()) if (visible) ClothesPin.DrawFront(dc, pinned, state.Item3);
        }

        public void Place(Matrix place, double opacity = 1.0)
        {
            Back.Transform = Front.Transform = new MatrixTransform(place);
            Back.Opacity = Front.Opacity = opacity;
        }
    }
}
