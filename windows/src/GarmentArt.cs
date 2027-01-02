using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CordaWin
{
    /// <summary>Qué hay bajo el ratón.</summary>
    internal enum GarmentPart { Cloth, Cross, Pin }

    internal record struct GarmentLook(bool Hovered, GarmentPart Part, bool Selected, bool Copied, int Number, bool Lifted);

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
        internal const double Detail = 2.0;     // píxeles de la miniatura por punto: nítida hasta con la pantalla al 200 %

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
            if (garment.Kind == GarmentKind.File) return FileArt.Bounds(garment);
            double width = MaxPictureWidth;
            double height = MaxPictureHeight;
            if (garment.PixelWidth > 0)
            {
                double scale = Math.Min(width / garment.PixelWidth, height / garment.PixelHeight);
                width = Math.Max(MinPictureWidth, garment.PixelWidth * scale);
                height = Math.Max(MinPictureHeight, garment.PixelHeight * scale);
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

        /// <summary>Hasta dónde se acierta con un botón. Los dos van tan juntos que con más se pisarían.</summary>
        public const double ButtonReach = 10.5;

        /// <summary>La chincheta va en la esquina de arriba a la derecha, a caballo del borde para no tapar la prenda ni la pinza.</summary>
        public static Point PinButton(Garment garment)
        {
            Rect corner = garment.Kind == GarmentKind.File ? FileArt.Sheet(garment) : Cloth(garment);
            return new Point(corner.Right + 1, corner.Top + 9);
        }

        /// <summary>La cruz, pegada debajo.</summary>
        public static Point Cross(Garment garment)
        {
            Point pin = PinButton(garment);
            return new Point(pin.X, pin.Y + ButtonReach * 2);
        }

        /// <summary>Copia reducida y nítida, para no reescalar la captura entera en cada fotograma.</summary>
        public static BitmapSource Thumbnail(Garment garment)
        {
            BitmapSource picture = garment.Picture;
            Rect inside = Inside(Cloth(garment));
            double width = inside.Width * Detail;
            double height = inside.Height * Detail;
            // Se recorta lo que sobresale, centrado, y lo que queda se reduce directamente.
            double scale = Math.Max(width / picture.PixelWidth, height / picture.PixelHeight);
            int w = Math.Max(1, Math.Min(picture.PixelWidth, (int)Math.Round(width / scale)));
            int h = Math.Max(1, Math.Min(picture.PixelHeight, (int)Math.Round(height / scale)));
            CroppedBitmap visible = new CroppedBitmap(picture, new Int32Rect((picture.PixelWidth - w) / 2, (picture.PixelHeight - h) / 2, w, h));
            return Pictures.Shrink(visible, width, height);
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
                // Un borde blanco fino, como el de una foto
                Rect outer = inside;
                outer.Inflate(1.6, 1.6);
                dc.DrawRoundedRectangle(null, new Pen(Theme.Brush(60, 40, 28, 8), 0.6), outer, 2.4, 2.4);
                dc.DrawRoundedRectangle(null, new Pen(Brushes.White, 1.8), Rect.Inflate(inside, 0.6, 0.6), 2, 2);
            }
            else if (garment.Kind == GarmentKind.Note)
            {
                DrawNote(dc, garment, inside, dpi);
            }

            else
            {
                DrawLink(dc, garment, inside, dpi);
            }

            // Los pliegues no pasan por encima de una imagen, para no ensuciarla.
            DrawFolds(dc, garment.Kind == GarmentKind.Picture
                ? new CombinedGeometry(GeometryCombineMode.Exclude, shape, new RectangleGeometry(Rect.Inflate(inside, 1.6, 1.6)))
                : shape, garment, cloth);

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
            if (look.Hovered && !look.Lifted)
            {
                // Lo fijado no tiene cruz: para descolgarlo, antes se deja de fijar.
                if (!garment.Pinned) DrawCross(dc, Cross(garment), look.Part == GarmentPart.Cross);
                DrawPinButton(dc, PinButton(garment), garment.Pinned, look.Part == GarmentPart.Pin);
            }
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

        // ---------------------------------------------------------------- piezas comunes

        private static void DrawCross(DrawingContext dc, Point center, bool hot)
        {
            DrawButton(dc, center, hot ? Color.FromRgb(206, 66, 48) : IdleButton);
            Pen stroke = new Pen(Brushes.White, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            dc.DrawLine(stroke, center + new Vector(-3.1, -3.1), center + new Vector(3.1, 3.1));
            dc.DrawLine(stroke, center + new Vector(3.1, -3.1), center + new Vector(-3.1, 3.1));
        }

        private static readonly Color IdleButton = Color.FromRgb(52, 46, 40);

        private static void DrawButton(DrawingContext dc, Point center, Color fill)
        {
            dc.DrawEllipse(Theme.Brush(60, 0, 0, 0), null, new Point(center.X, center.Y + 1), 10.6, 10.6);
            dc.DrawEllipse(Theme.Brush(fill), new Pen(Theme.Brush(210, 255, 255, 255), 1.1), center, 9.6, 9.6);
        }

        /// <summary>Una chincheta inclinada: azul si está fijada o si se va a pulsar.</summary>
        private static void DrawPinButton(DrawingContext dc, Point center, bool on, bool hot)
        {
            DrawButton(dc, center, on ? (hot ? Color.FromRgb(96, 146, 220) : Theme.Accent) : hot ? Theme.Accent : IdleButton);
            dc.PushTransform(new TranslateTransform(center.X, center.Y));
            dc.PushTransform(new RotateTransform(36));
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-3.7, -6.4, 7.4, 2.2), 1, 1);
            StreamGeometry neck = new StreamGeometry();
            using (StreamGeometryContext c = neck.Open())
            {
                c.BeginFigure(new Point(-2, -4.4), true, true);
                c.LineTo(new Point(2, -4.4), true, true);
                c.LineTo(new Point(2.5, -0.6), true, true);
                c.LineTo(new Point(-2.5, -0.6), true, true);
            }
            neck.Freeze();
            dc.DrawGeometry(Brushes.White, null, neck);
            dc.DrawRoundedRectangle(Brushes.White, null, new Rect(-4.3, -0.9, 8.6, 2), 1, 1);
            dc.DrawLine(new Pen(Brushes.White, 1.3) { EndLineCap = PenLineCap.Round }, new Point(0, 1), new Point(0, 6.4));
            dc.Pop();
            dc.Pop();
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
