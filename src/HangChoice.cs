using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using static CuerdaWin.Texts;

namespace CuerdaWin
{
    internal enum FileChoice { None, Shortcut, Move, Copy }

    /// <summary>
    /// Pregunta qué hacer con los archivos que se acaban de soltar, en una tarjeta que señala
    /// a la prenda. Es una ventana y no un menú: al soltar, el programa activo sigue siendo el
    /// de origen, y un menú se quedaría colgado.
    /// </summary>
    internal sealed class HangChoice : Window
    {
        private const double TileWidth = 150.0;
        private const double ArtHeight = 74.0;
        private const double Gap = 8.0;
        private const double Around = 16.0;     // sitio para la sombra
        private const double Inset = 12.0;
        private const double Arrow = 9.0;

        private readonly Polygon _arrow = new Polygon();
        private readonly Polyline _arrowEdge = new Polyline();

        public FileChoice Choice { get; private set; }

        public HangChoice(Garment garment, bool canMove)
        {
            Title = "Cuerda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            SizeToContent = SizeToContent.Height;

            List<Button> tiles = new List<Button>
            {
                Tile(FileChoice.Shortcut, garment, T("Acceso directo"), T("El original se queda en su sitio"))
            };
            if (canMove) tiles.Add(Tile(FileChoice.Move, garment, T("Mover el original"), T("Al descolgarlo vuelve a su carpeta")));
            tiles.Add(Tile(FileChoice.Copy, garment, T("Una copia"), T("El original no se toca")));
            Width = tiles.Count * (TileWidth + Gap) - Gap + (Inset + Around + 1) * 2;

            Button close = Theme.NewButton("✕", 24, 24, false);
            close.Tag = FileChoice.None;
            close.ToolTip = T("No colgarlo");
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            DockPanel header = new DockPanel { Margin = new Thickness(3, 0, 0, 10) };
            header.Children.Add(close);
            header.Children.Add(Label(T("¿Cómo lo cuelgo?"), 14, Theme.Ink, true));

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (Button tile in tiles)
            {
                if (row.Children.Count > 0) tile.Margin = new Thickness(Gap, 0, 0, 0);
                row.Children.Add(tile);
            }
            StackPanel body = new StackPanel();
            body.Children.Add(header);
            body.Children.Add(row);

            Border card = new Border
            {
                Child = body,
                Margin = new Thickness(Around, Arrow, Around, Around + 4),
                Padding = new Thickness(Inset),
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush(Theme.Surface),
                BorderBrush = Theme.Brush(Theme.Outline),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.3 }
            };
            _arrow.Fill = card.Background;
            _arrowEdge.Stroke = card.BorderBrush;
            PointAt(Width / 2);
            Grid root = new Grid { RenderTransform = new TranslateTransform() };
            root.Children.Add(card);
            root.Children.Add(_arrow);
            root.Children.Add(_arrowEdge);
            Content = root;

            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, false);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
            Loaded += (s, e) =>
            {
                tiles[0].Focus();
                if (!SystemParameters.ClientAreaAnimation) return;
                Duration time = TimeSpan.FromMilliseconds(190);
                QuadraticEase ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
                root.RenderTransform.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-10, 0, time) { EasingFunction = ease });
            };
        }

        /// <summary>Lleva la punta de la tarjeta a esa distancia de su borde izquierdo.</summary>
        public void PointAt(double x)
        {
            x = Math.Max(Around + 24, Math.Min(Width - Around - 24, x));
            Point left = new Point(x - Arrow, Arrow + 1), tip = new Point(x, 1), right = new Point(x + Arrow, Arrow + 1);
            _arrow.Points = new PointCollection { left, tip, right };
            _arrowEdge.Points = _arrow.Points;
        }

        private Button Tile(FileChoice choice, Garment garment, string title, string detail)
        {
            DrawingVisual art = new DrawingVisual();
            using (DrawingContext dc = art.RenderOpen())
                DrawArt(dc, choice, garment, new Rect(0, 0, TileWidth - 2, ArtHeight), VisualTreeHelper.GetDpi(this).PixelsPerDip);
            RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);

            TextBlock description = Label(detail, 11, Theme.FaintInk, false);
            description.TextWrapping = TextWrapping.Wrap;
            description.TextAlignment = TextAlignment.Center;
            description.Height = 32;
            TextBlock name = Label(title, 12.5, Theme.Ink, true);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            name.Margin = new Thickness(0, 4, 0, 2);

            StackPanel content = new StackPanel { Width = TileWidth - 2 };
            content.Children.Add(new VisualHost(art) { Height = ArtHeight, IsHitTestVisible = false });
            content.Children.Add(name);
            content.Children.Add(description);
            description.Margin = new Thickness(8, 0, 8, 7);

            Button tile = Theme.NewTile(content, TileWidth);
            tile.Tag = choice;
            tile.Click += (s, e) => { Choice = choice; Close(); };
            return tile;
        }

        /// <summary>Lo que pasará con el archivo, contado con su propio icono.</summary>
        private static void DrawArt(DrawingContext dc, FileChoice choice, Garment garment, Rect r, double dpi)
        {
            Point center = new Point(r.X + r.Width / 2, r.Y + r.Height / 2 + 3);
            Rect Box(double x, double size) => new Rect(center.X + x - size / 2, center.Y - size / 2, size, size);
            Brush accent = Theme.Brush(Theme.Accent);

            if (choice == FileChoice.Shortcut)
            {
                FileArt.DrawSmall(dc, garment, Box(0, 50), dpi);
                FileArt.DrawBadge(dc, center + new Vector(-22, 16), FileChoice.Shortcut);
            }
            else if (choice == FileChoice.Move)
            {
                Rect empty = Box(-42, 38);
                empty.Inflate(-4, 0);
                Pen dashes = new Pen(Theme.Brush(Theme.FaintInk), 1.2) { DashStyle = new DashStyle(new double[] { 2.6, 2.2 }, 0) };
                dc.DrawRoundedRectangle(null, dashes, empty, 4, 4);
                Pen line = new Pen(accent, 2.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                dc.DrawGeometry(null, line, Geometry.Parse(FormattableString.Invariant(
                    $"M{center.X - 18},{center.Y} L{center.X - 1},{center.Y} M{center.X - 7},{center.Y - 6} L{center.X - 1},{center.Y} L{center.X - 7},{center.Y + 6}")));
                MatrixTransform pin = new MatrixTransform(0.72, 0, 0, 0.72, center.X + 34, center.Y - 23);
                dc.PushTransform(pin);
                ClothesPin.DrawBack(dc, false, 0);
                dc.Pop();
                FileArt.DrawSmall(dc, garment, Box(34, 48), dpi);
                dc.PushTransform(pin);
                ClothesPin.DrawFront(dc, false, 0);
                dc.Pop();
            }
            else
            {
                dc.PushOpacity(0.5);
                FileArt.DrawSmall(dc, garment, Box(-13, 46), dpi);
                dc.Pop();
                FileArt.DrawSmall(dc, garment, Box(9, 50), dpi);
                FileArt.DrawBadge(dc, center + new Vector(-16, 16), FileChoice.Copy);
            }
        }

        private static TextBlock Label(string text, double size, Color color, bool strong)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = Theme.Font,
                FontSize = size,
                FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = Theme.Brush(color),
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
