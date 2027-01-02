using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CordaWin
{
    /// <summary>
    /// El aviso de nivel, abajo y en el centro: una cuerda corta con una pinza que se corre al subir y
    /// bajar. No recibe clics ni quita el foco a nadie.
    /// </summary>
    internal sealed class LevelPanel
    {
        private const double PanelWidth = 292, PanelHeight = 72, Around = 16;
        private const double RopeStart = 66, RopeEnd = 212;
        private static readonly Typeface Icons = new Typeface("Segoe Fluent Icons, Segoe MDL2 Assets");

        private readonly DrawingVisual _plate = new DrawingVisual();
        private readonly PinVisual _pin = new PinVisual();
        private readonly DispatcherTimer _hiding = new DispatcherTimer();
        private Window _window;

        public LevelPanel() => _hiding.Tick += (s, e) => Hide();

        public void Show(LevelNotice notice, double seconds = 1.1)
        {
            if (_window == null) Create();
            if (!_hiding.IsEnabled)
            {
                Theme.Refresh();
                Place();
            }
            Draw(_plate, _pin, notice, VisualTreeHelper.GetDpi(_window).PixelsPerDip);
            _window.BeginAnimation(UIElement.OpacityProperty, null);
            _window.Opacity = 1;
            _window.Show();
            _hiding.Stop();
            _hiding.Interval = TimeSpan.FromSeconds(seconds);
            _hiding.Start();
        }

        private void Create()
        {
            _window = new Window
            {
                Title = "Corda",
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ResizeMode = ResizeMode.NoResize,
                Topmost = true,
                ShowInTaskbar = false,
                ShowActivated = false,
                Width = PanelWidth + Around * 2,
                Height = PanelHeight + Around * 2,
                Content = new VisualHost(_plate, _pin.Back, _pin.Front) { RenderTransform = new TranslateTransform(Around, Around), IsHitTestVisible = false }
            };
            _window.SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(_window).Handle, true);
        }

        private void Place()
        {
            Native.GetCursorPos(out Native.ScreenPoint pointer);
            Drawing.Rectangle area = Forms.Screen.FromPoint(new Drawing.Point(pointer.X, pointer.Y)).WorkingArea;
            Matrix scale = HwndSource.FromHwnd(new WindowInteropHelper(_window).EnsureHandle()).CompositionTarget.TransformToDevice;
            _window.Left = (area.Left + area.Width / 2.0) / scale.M11 - _window.Width / 2;
            _window.Top = area.Bottom / scale.M22 - 90 - PanelHeight - Around;
        }

        private void Hide()
        {
            _hiding.Stop();
            DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(250));
            fade.Completed += (s, e) => { if (!_hiding.IsEnabled) _window.Hide(); };
            _window.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        internal static void Draw(DrawingVisual plate, PinVisual pin, LevelNotice notice, double dpi)
        {
            double middle = PanelHeight / 2;
            using (DrawingContext dc = plate.RenderOpen())
            {
                Rect area = new Rect(1, 1, PanelWidth - 2, PanelHeight - 2);
                GarmentArt.DrawShadow(dc, new RectangleGeometry(area, 20, 20), area, 0.8);
                dc.DrawRoundedRectangle(Theme.Brush(Theme.Surface), new Pen(Theme.Brush(Theme.Outline), 1), area, 20, 20);
                FormattedText symbol = GarmentArt.Text(notice.Symbol, Icons, 21, Theme.Ink, dpi, 40, 40);
                dc.DrawText(symbol, new Point(34 - symbol.Width / 2, middle - symbol.Height / 2));

                if (notice.Level is double level)
                {
                    // La pinza pesa: la cuerda baja un poco donde está.
                    Point place = new Point(RopeStart + (RopeEnd - RopeStart) * level, middle + 5 * Math.Sin(Math.PI * level));
                    Pen Line(Color color, double width) => new Pen(Theme.Brush(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                    Pen rest = Line(Theme.IsLight ? Color.FromRgb(196, 184, 162) : Color.FromRgb(120, 116, 108), 3);
                    dc.DrawLine(rest, new Point(RopeStart, middle), place);
                    dc.DrawLine(rest, place, new Point(RopeEnd, middle));
                    if (level > 0) dc.DrawLine(Line(Theme.IsLight ? Theme.Accent : Color.FromRgb(120, 164, 226), 3.5), new Point(RopeStart, middle), place);
                    Matrix posture = Matrix.Identity;
                    posture.Scale(0.9, 0.9);
                    posture.Translate(place.X, place.Y);
                    pin.Place(posture);
                    FormattedText text = GarmentArt.Text(notice.Text, GarmentArt.Strong, 14, Theme.Ink, dpi, 66, 22);
                    dc.DrawText(text, new Point(PanelWidth - 14 - text.Width, middle - text.Height / 2));
                }
                else
                {
                    FormattedText text = GarmentArt.Text(notice.Text, GarmentArt.Regular, 13, Theme.Ink, dpi, 212, 38);
                    dc.DrawText(text, new Point(62, middle - text.Height / 2));
                }
            }
            pin.Draw(notice.Level != null, false, 0);
        }
    }
}
