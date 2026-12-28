using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CuerdaWin
{
    internal record struct GarmentLook(bool Hovered, bool CrossHovered, bool Selected, bool Copied, int Number, bool Lifted);

    /// <summary>
    /// Dibuja las prendas. El origen es el punto de la cuerda del que cuelgan: la tela
    /// se dobla un poco por encima y dos pinzas de madera la sujetan por las esquinas.
    /// </summary>
    internal static class GarmentArt
    {
        private const double MaxPictureWidth = 150.0;
        private const double MaxPictureHeight = 98.0;
        private const double MinPictureWidth = 84.0;
        private const double MinPictureHeight = 50.0;
        private const double Hem = 8.0;
        private const double Fold = 5.0;
        private const double Corner = 3.5;
        private const double PinInset = 17.0;
        private const double Detail = 2.5;

        private static readonly Color Linen = Color.FromRgb(250, 245, 234);
        private static readonly Color LinenThread = Color.FromRgb(200, 184, 152);
        private static readonly Color LinenInk = Color.FromRgb(52, 46, 38);
        private static readonly Color LinenFaint = Color.FromRgb(112, 102, 86);
        private static readonly Color Denim = Color.FromRgb(58, 88, 134);
        private static readonly Color DenimThread = Color.FromRgb(222, 178, 108);
        private static readonly Color DenimInk = Color.FromRgb(244, 246, 250);
        private static readonly Color DenimFaint = Color.FromRgb(190, 204, 226);

        internal static readonly Typeface Regular = Face(FontWeights.Normal);
        internal static readonly Typeface Strong = Face(FontWeights.SemiBold);
        private static readonly Typeface Mono = new Typeface("Cascadia Mono, Consolas");

        private static Typeface Face(FontWeight weight)
        {
            return new Typeface(Theme.Font, FontStyles.Normal, weight, FontStretches.Normal);
        }

        // ---------------------------------------------------------------- medidas

        /// <summary>La tela completa, dobladillo incluido, o todo lo que ocupa un archivo.</summary>
        public static Rect Cloth(Garment garment)
        {
            if (garment.Kind == GarmentKind.File) return FileArt.Bounds;
            double width = MaxPictureWidth;
            double height = MaxPictureHeight;
            BitmapSource picture = garment.Picture;
            if (picture != null)
            {
                double scale = Math.Min(width / picture.PixelWidth, height / picture.PixelHeight);
                width = Math.Max(MinPictureWidth, picture.PixelWidth * scale);
                height = Math.Max(MinPictureHeight, picture.PixelHeight * scale);
            }
            width += Hem * 2;
            return new Rect(-width / 2, -Fold, width, Fold + Hem + height + Hem);
        }

        private static Rect Inside(Rect cloth)
        {
            return new Rect(cloth.X + Hem, Hem, cloth.Width - Hem * 2, cloth.Bottom - Hem * 2);
        }

        /// <summary>Distancia de cada pinza al centro de la prenda. Un archivo vertical lleva una sola, en medio.</summary>
        public static double PinOffset(Garment garment) => garment.Kind == GarmentKind.File ? FileArt.PinOffset(garment) : Cloth(garment).Width / 2 - PinInset;

        public static Point Cross(Garment garment)
        {
            if (garment.Kind == GarmentKind.File) return FileArt.Cross(garment);
            Rect inside = Inside(Cloth(garment));
            return new Point(inside.Right - 11, inside.Top + 21);
        }

        /// <summary>Copia reducida y nítida, para no reescalar la captura entera en cada fotograma.</summary>
        public static BitmapSource Thumbnail(Garment garment)
        {
            BitmapSource picture = garment.Picture;
            Rect inside = Inside(Cloth(garment));
            double width = inside.Width * Detail;
            double height = inside.Height * Detail;
            double scale = Math.Max(width / picture.PixelWidth, height / picture.PixelHeight);
            Size size = new Size(picture.PixelWidth * scale, picture.PixelHeight * scale);

            DrawingVisual visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (DrawingContext dc = visual.RenderOpen())
                dc.DrawImage(picture, new Rect(new Point((width - size.Width) / 2, (height - size.Height) / 2), size));
            RenderTargetBitmap result = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();
            return result;
        }

        // ---------------------------------------------------------------- prendas

        public static void DrawCloth(DrawingContext dc, Garment garment, GarmentLook look, double dpi)
        {
            if (garment.Kind == GarmentKind.File)
            {
                FileArt.Draw(dc, garment, look, dpi);
                return;
            }
            Rect cloth = Cloth(garment);
            Rect inside = Inside(cloth);
            bool denim = garment.Kind == GarmentKind.Link;
            Color fabric = denim ? Denim : Linen;
            Color thread = denim ? DenimThread : LinenThread;

            Geometry shape = ClothShape(cloth);
            DrawShadow(dc, shape, cloth, look.Lifted ? 1.8 : look.Hovered ? 1.35 : 1.0);
            dc.DrawGeometry(Theme.Brush(fabric), new Pen(Theme.Brush(60, 40, 28, 8), 0.7), shape);

            if (garment.Kind == GarmentKind.Picture)
            {
                dc.PushClip(new RectangleGeometry(inside, 2, 2));
                if (garment.Thumbnail != null) dc.DrawImage(garment.Thumbnail, inside);
                dc.Pop();
                dc.DrawRoundedRectangle(null, new Pen(Theme.Brush(46, 40, 28, 8), 0.6), inside, 2, 2);
            }
            else if (garment.Kind == GarmentKind.Note)
            {
                DrawNote(dc, garment, inside, dpi);
            }

            else
            {
                DrawLink(dc, garment, inside, dpi);
            }

            DrawFolds(dc, shape, garment, cloth);

            Rect seam = new Rect(cloth.X + 3.6, 3.6, cloth.Width - 7.2, cloth.Bottom - 7.2);
            dc.DrawRoundedRectangle(null, new Pen(Theme.Brush(thread), 0.9)
            {
                DashStyle = new DashStyle(new double[] { 3.4, 2.4 }, 0),
                DashCap = PenLineCap.Round
            }, seam, 2, 2);

            if (look.Selected)
                dc.DrawGeometry(null, new Pen(Theme.Brush(Theme.Accent), 2.6), shape);
        }

        /// <summary>Lo que no se balancea como tela: la cruz y las etiquetas.</summary>
        public static void DrawExtras(DrawingContext dc, Garment garment, GarmentLook look, double dpi)
        {
            if (look.Hovered) DrawCross(dc, Cross(garment), look.CrossHovered);
            double bottom = Cloth(garment).Bottom;
            if (look.Copied) DrawLabel(dc, Texts.T("✓  Copiado"), new Point(0, bottom + 4), 11, dpi);
            else if (look.Number > 0) DrawLabel(dc, "Ctrl + " + look.Number, new Point(0, bottom + 4), 11, dpi);
        }

        /// <summary>Un rectángulo que cede un poco entre las dos pinzas y por el bajo.</summary>
        private static Geometry ClothShape(Rect r)
        {
            const double dip = 3.0;
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open())
            {
                Size corner = new Size(Corner, Corner);
                double pin = PinInset;
                c.BeginFigure(new Point(r.Left, r.Top + Corner), true, true);
                c.ArcTo(new Point(r.Left + Corner, r.Top), corner, 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(r.Left + pin, r.Top), true, true);
                c.QuadraticBezierTo(new Point(0, r.Top + dip * 2), new Point(r.Right - pin, r.Top), true, true);
                c.LineTo(new Point(r.Right - Corner, r.Top), true, true);
                c.ArcTo(new Point(r.Right, r.Top + Corner), corner, 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(r.Right, r.Bottom - Corner), true, true);
                c.ArcTo(new Point(r.Right - Corner, r.Bottom), corner, 0, false, SweepDirection.Clockwise, true, true);
                c.BezierTo(new Point(r.Width / 6, r.Bottom - dip), new Point(-r.Width / 6, r.Bottom + dip),
                    new Point(r.Left + Corner, r.Bottom), true, true);
                c.ArcTo(new Point(r.Left, r.Bottom - Corner), corner, 0, false, SweepDirection.Clockwise, true, true);
            }
            shape.Freeze();
            return shape;
        }

        /// <summary>Pliegues suaves que nacen en cada pinza.</summary>
        private static void DrawFolds(DrawingContext dc, Geometry shape, Garment garment, Rect cloth)
        {
            dc.PushClip(shape);
            double offset = PinOffset(garment);
            foreach (double x in new[] { -offset, offset })
            {
                double lean = x < 0 ? 9 : -9;
                StreamGeometry fold = new StreamGeometry();
                using (StreamGeometryContext c = fold.Open())
                {
                    c.BeginFigure(new Point(x, cloth.Top), true, true);
                    c.LineTo(new Point(x + lean + 7, cloth.Bottom), true, true);
                    c.LineTo(new Point(x + lean - 7, cloth.Bottom), true, true);
                }
                fold.Freeze();
                LinearGradientBrush shade = new LinearGradientBrush(
                    Color.FromArgb(20, 30, 20, 0), Color.FromArgb(0, 30, 20, 0), 90);
                shade.Freeze();
                dc.DrawGeometry(shade, null, fold);
            }
            LinearGradientBrush top = new LinearGradientBrush(
                Color.FromArgb(34, 30, 20, 0), Color.FromArgb(0, 30, 20, 0), 90);
            top.Freeze();
            dc.DrawRectangle(top, null, new Rect(cloth.X, 0, cloth.Width, 12));
            dc.Pop();
        }

        private static void DrawNote(DrawingContext dc, Garment garment, Rect r, double dpi)
        {
            // Con lo que cabe sobra: medir un texto enorme en cada repintado sería lento.
            string text = garment.Text.Length > 900 ? garment.Text.Substring(0, 900) : garment.Text;
            text = text.Replace("\r\n", "\n").Trim();
            int cut = text.IndexOf('\n');
            string first = cut < 0 ? text : text.Substring(0, cut).Trim();
            bool code = IsCode(text);
            bool titled = !code && cut > 0 && first.Length <= 48;

            double y = r.Top + 9;
            double limit = r.Bottom - 15;
            if (titled)
            {
                FormattedText title = Text(first, Strong, 11.5, LinenInk, dpi, r.Width - 8, 32);
                dc.DrawText(title, new Point(r.X + 4, y));
                y += title.Height + 2;
                text = text.Substring(cut).Trim();
            }
            if (limit - y > 12)
            {
                FormattedText body = Text(text, code ? Mono : Regular, code ? 8.6 : 10,
                    titled ? LinenFaint : LinenInk, dpi, r.Width - 8, limit - y);
                dc.DrawText(body, new Point(r.X + 4, y));
            }
            DrawTime(dc, garment, r, LinenFaint, dpi);
        }

        private static void DrawLink(DrawingContext dc, Garment garment, Rect r, double dpi)
        {
            string site = garment.Title;
            string rest = "";
            if (Uri.TryCreate(garment.Text, UriKind.Absolute, out Uri address))
            {
                site = address.Host.StartsWith("www.") ? address.Host.Substring(4) : address.Host;
                rest = Uri.UnescapeDataString(address.AbsolutePath).Trim('/');
                if (rest.Length > 200) rest = rest.Substring(0, 200);
            }

            // Parche cosido con la inicial del sitio.
            Rect patch = new Rect(r.X + 4, r.Top + 12, 26, 26);
            dc.DrawRoundedRectangle(Theme.Brush(DenimThread), null, patch, 5, 5);
            Rect stitch = patch;
            stitch.Inflate(-2.6, -2.6);
            dc.DrawRoundedRectangle(null, new Pen(Theme.Brush(150, 92, 60, 14), 0.7) { DashStyle = DashStyles.Dash }, stitch, 3, 3);
            FormattedText initial = Text(site.Length > 0 ? site.Substring(0, 1).ToUpperInvariant() : "?",
                Strong, 14, Color.FromRgb(62, 42, 16), dpi, 26, 24);
            dc.DrawText(initial, new Point(patch.X + (26 - initial.WidthIncludingTrailingWhitespace) / 2, patch.Y + (26 - initial.Height) / 2));

            dc.DrawText(Text(site, Strong, 12, DenimInk, dpi, r.Width - 8, 18), new Point(r.X + 4, r.Top + 44));
            if (rest.Length > 0)
                dc.DrawText(Text(rest, Regular, 9.5, DenimFaint, dpi, r.Width - 8, 27), new Point(r.X + 4, r.Top + 60));
            DrawTime(dc, garment, r, DenimFaint, dpi);
        }

        private static void DrawTime(DrawingContext dc, Garment garment, Rect r, Color color, double dpi)
        {
            FormattedText time = Text(garment.HungAt.ToString("t", CultureInfo.CurrentCulture), Regular, 8.2, color, dpi, 60, 12);
            dc.DrawText(time, new Point(r.Right - 4 - time.Width, r.Bottom - 12));
        }

        private static bool IsCode(string text)
        {
            string[] lines = text.Split('\n');
            if (lines.Length < 2) return false;
            int marks = 0;
            foreach (char c in text)
            {
                if ("{}();=<>[]".IndexOf(c) >= 0) marks++;
            }
            return marks > text.Length / 22;
        }

        // ---------------------------------------------------------------- pinzas

        /// <summary>Pinza de madera centrada en la cuerda. Las de lo fijado van pintadas de rojo.</summary>
        public static void DrawPin(DrawingContext dc, bool pinned)
        {
            Color light = pinned ? Color.FromRgb(248, 152, 128) : Color.FromRgb(252, 230, 190);
            Color middle = pinned ? Color.FromRgb(222, 92, 68) : Color.FromRgb(235, 199, 143);
            Color dark = pinned ? Color.FromRgb(168, 56, 38) : Color.FromRgb(192, 144, 86);
            Pen edge = new Pen(Theme.Brush(150, (byte)(dark.R * 0.6), (byte)(dark.G * 0.6), (byte)(dark.B * 0.6)), 0.6) { LineJoin = PenLineJoin.Round };
            Pen grain = new Pen(Theme.Brush(85, dark.R, dark.G, dark.B), 0.45);
            Pen shine = new Pen(Theme.Brush(150, 255, 250, 238), 0.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

            Geometry left = PinLeg(-1), right = PinLeg(1);
            for (int i = 0; i < 3; i++)
            {
                // Sombra sobre la tela, más suave cuanto más lejos.
                dc.PushTransform(new TranslateTransform(0.7 + i * 0.6, 1.0 + i * 0.7));
                dc.DrawGeometry(Theme.Brush(26, 0, 0, 0), null, left);
                dc.DrawGeometry(Theme.Brush(26, 0, 0, 0), null, right);
                dc.Pop();
            }

            foreach (int side in new[] { -1, 1 })
            {
                // La luz llega desde la izquierda: la pala derecha queda algo más oscura.
                LinearGradientBrush wood = new LinearGradientBrush
                {
                    StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.12),
                    GradientStops =
                    {
                        new GradientStop(side < 0 ? light : middle, 0),
                        new GradientStop(middle, side < 0 ? 0.6 : 0.35),
                        new GradientStop(dark, side < 0 ? 1.25 : 1)
                    }
                };
                wood.Freeze();
                Geometry leg = side < 0 ? left : right;
                dc.DrawGeometry(wood, edge, leg);
                dc.DrawLine(grain, new Point(side * 4.7, -14.5), new Point(side * 3.6, -8.5));
                dc.DrawLine(grain, new Point(side * 3.3, -14.8), new Point(side * 2.6, -9));
                dc.DrawLine(grain, new Point(side * 3.1, 4.5), new Point(side * 2.0, 15));
                dc.DrawLine(shine, new Point(side * 6 + (side < 0 ? 0.9 : -3.4), -14.6), new Point(side * 5 + (side < 0 ? 0.9 : -3.2), -8.6));
            }

            // El muelle: una espiral de acero cuyos extremos abrazan las dos palas.
            foreach ((Color color, double width, double shift) in new[]
            {
                (Color.FromRgb(74, 78, 86), 1.9, 0.0), (Color.FromRgb(176, 181, 190), 1.15, 0.0), (Color.FromRgb(240, 243, 247), 0.4, -0.25)
            })
            {
                Pen steel = new Pen(Theme.Brush(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                dc.PushTransform(new TranslateTransform(shift, shift));
                dc.DrawLine(steel, new Point(-5.3, -6.6), new Point(0.4, -7.3));
                dc.DrawLine(steel, new Point(5.3, -2.6), new Point(-0.4, -1.9));
                dc.DrawEllipse(null, steel, new Point(0, -4.6), 2.7, 2.7);
                dc.Pop();
            }
            dc.DrawEllipse(Theme.Brush(Color.FromRgb(58, 50, 42)), null, new Point(0, -4.6), 1.5, 1.5);
        }

        /// <summary>Una pala: mango abierto arriba, muesca para el muelle, hueco para la cuerda y punta fina.</summary>
        private static Geometry PinLeg(int side)
        {
            Point P(double x, double y) => new Point(side * x, y);
            StreamGeometry leg = new StreamGeometry();
            using (StreamGeometryContext c = leg.Open())
            {
                c.BeginFigure(P(2.5, -15.6), true, true);
                c.QuadraticBezierTo(P(2.7, -16.4), P(3.5, -16.4), true, true);
                c.LineTo(P(5.4, -16.1), true, true);
                c.QuadraticBezierTo(P(6.3, -15.9), P(6.2, -15.0), true, true);
                c.LineTo(P(5.3, -7.6), true, true);
                c.QuadraticBezierTo(P(4.4, -4.6), P(5.2, -1.6), true, true);
                c.LineTo(P(4.8, 5.0), true, true);
                c.LineTo(P(3.1, 16.4), true, true);
                c.QuadraticBezierTo(P(2.9, 17.4), P(1.9, 17.4), true, true);
                c.LineTo(P(1.0, 17.4), true, true);
                c.QuadraticBezierTo(P(0.3, 17.4), P(0.3, 16.6), true, true);
                c.LineTo(P(0.3, 3.0), true, true);
                c.QuadraticBezierTo(P(2.4, 1.0), P(0.5, -1.2), true, true);
                c.LineTo(P(0.6, -6.0), true, true);
            }
            leg.Freeze();
            return leg;
        }

        // ---------------------------------------------------------------- piezas comunes

        private static void DrawCross(DrawingContext dc, Point center, bool hot)
        {
            Color fill = hot ? Color.FromRgb(206, 66, 48) : Color.FromRgb(52, 46, 40);
            dc.DrawEllipse(Theme.Brush(60, 0, 0, 0), null, new Point(center.X, center.Y + 1), 10.6, 10.6);
            dc.DrawEllipse(Theme.Brush(fill), new Pen(Theme.Brush(210, 255, 255, 255), 1.1), center, 9.6, 9.6);
            Pen stroke = new Pen(Brushes.White, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(stroke, center + new Vector(-3.1, -3.1), center + new Vector(3.1, 3.1));
            dc.DrawLine(stroke, center + new Vector(3.1, -3.1), center + new Vector(-3.1, 3.1));
        }

        /// <summary>Aviso corto centrado en un punto.</summary>
        public static void DrawLabel(DrawingContext dc, string text, Point center, double size, double dpi)
        {
            FormattedText ft = Text(text, Strong, size, Theme.Ink, dpi, 900, 40);
            Rect box = new Rect(center.X - ft.Width / 2 - 11, center.Y - ft.Height / 2 - 4, ft.Width + 22, ft.Height + 8);
            DrawShadow(dc, new RectangleGeometry(box, 7, 7), box, 0.6);
            dc.DrawRoundedRectangle(Theme.Brush(Theme.Surface), new Pen(Theme.Brush(Theme.Outline), 1), box, 7, 7);
            dc.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
        }

        /// <summary>
        /// Sombra suave hecha de capas. Un DropShadowEffect se recalcularía en cada
        /// fotograma del balanceo; esto solo se dibuja cuando la prenda cambia.
        /// </summary>
        internal static void DrawShadow(DrawingContext dc, Geometry shape, Rect bounds, double strength)
        {
            Brush layer = Theme.Brush((byte)(9 * strength), 0, 0, 0);
            for (double grow = 9; grow > -4; grow -= 1.6)
            {
                Rect r = bounds;
                r.Inflate(grow, grow);
                r.Offset(1.5, 5);
                Geometry ring = Geometry.Combine(new RectangleGeometry(r, 5 + Math.Max(0, grow), 5 + Math.Max(0, grow)),
                    shape, GeometryCombineMode.Exclude, null);
                ring.Freeze();
                dc.DrawGeometry(layer, null, ring);
            }
        }

        internal static FormattedText Text(string text, Typeface face, double size, Color color, double dpi, double width, double height)
        {
            return new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, Theme.Brush(color), dpi)
            {
                MaxTextWidth = width,
                MaxTextHeight = height,
                Trimming = TextTrimming.CharacterEllipsis
            };
        }
    }
}
