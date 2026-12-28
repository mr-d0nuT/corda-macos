using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using static CuerdaWin.Texts;

namespace CuerdaWin
{
    /// <summary>
    /// Los archivos no son tela: cuelgan con una o dos pinzas, como una hoja, una foto o una
    /// carpeta de cartón, con su nombre en una etiqueta debajo.
    /// </summary>
    internal static class FileArt
    {
        private const double Width = 108.0;
        private const double Top = -6.0;
        private const double PaperHeight = 92.0;
        private const double TagTop = Top + PaperHeight + 4;
        private const double TagHeight = 30.0;
        private const double Corner = 14.0;
        private const double PhotoBorder = 2.2;

        private static readonly Color Paper = Color.FromRgb(255, 254, 251);
        private static readonly Color PaperInk = Color.FromRgb(58, 56, 52);
        private static readonly Color Card = Color.FromRgb(236, 200, 128);
        private static readonly Color CardDark = Color.FromRgb(214, 172, 94);

        /// <summary>Todo lo que ocupa, etiqueta incluida.</summary>
        public static Rect Bounds(Garment garment)
        {
            double width = Math.Max(Width, Sheet(garment).Width);
            return new Rect(-width / 2, Top, width, TagTop + TagHeight - Top);
        }

        /// <summary>La hoja, sin la etiqueta: adopta las proporciones de lo que enseña.</summary>
        public static Rect Sheet(Garment garment)
        {
            FileLook look = garment.Look;
            Size size = new Size(70, PaperHeight);
            if (look.Shape == FileShape.Folder) size = new Size(96, 74);
            else if (look.Picture != null && look.Shape != FileShape.Sheet)
            {
                // Las fotos, algo más grandes: es lo que se quiere reconocer de un vistazo.
                bool photo = look.Shape == FileShape.Photo;
                double border = photo ? PhotoBorder * 2 : 0;
                double scale = Math.Min(((photo ? FileLook.PhotoWidth : 100) - border) / look.Picture.PixelWidth, (PaperHeight - border) / look.Picture.PixelHeight);
                size = new Size(Math.Max(34, look.Picture.PixelWidth * scale) + border, Math.Max(34, look.Picture.PixelHeight * scale) + border);
            }
            return new Rect(-size.Width / 2, Top, size.Width, size.Height);
        }

        /// <summary>Lo apaisado cuelga de dos pinzas, una a cada lado; lo vertical, de una en medio (0).</summary>
        public static double PinOffset(Garment garment)
        {
            Rect sheet = Sheet(garment);
            // En una hoja, por dentro de la esquina doblada.
            double inset = garment.Look.Shape == FileShape.Page ? Corner + 9 : 14;
            return sheet.Width > sheet.Height ? sheet.Width / 2 - inset : 0;
        }

        /// <summary>La cruz, en la esquina, sin tapar la pinza.</summary>
        public static Point Cross(Garment garment)
        {
            Rect sheet = Sheet(garment);
            return new Point(sheet.Right - 5, sheet.Width > sheet.Height ? 25 : 8);
        }

        public static void Draw(DrawingContext dc, Garment garment, GarmentLook look, double dpi)
        {
            Rect sheet = Sheet(garment);
            DrawSheet(dc, garment, sheet, dpi, look.Lifted ? 1.8 : look.Hovered ? 1.35 : 1.0, look.Selected);
            Point badge = new Point(sheet.Left + 3, sheet.Bottom - 7);
            if (garment.Look.Missing) DrawBadge(dc, badge, FileChoice.None);
            else if (garment.FilesAreCopies) DrawBadge(dc, badge, FileChoice.Copy);
            else if (garment.MovedFrom == null && !garment.Undecided) DrawBadge(dc, badge, FileChoice.Shortcut);
            DrawTag(dc, garment, sheet.Bottom + 4, look, dpi);
        }

        /// <summary>La misma hoja, a escala, dentro de un cuadro. Para la pregunta al soltar.</summary>
        public static void DrawSmall(DrawingContext dc, Garment garment, Rect box, double dpi)
        {
            Rect sheet = Sheet(garment);
            double scale = Math.Min(box.Width / sheet.Width, box.Height / sheet.Height);
            dc.PushTransform(new MatrixTransform(scale, 0, 0, scale,
                box.X + box.Width / 2, box.Y + box.Height / 2 - (sheet.Y + sheet.Height / 2) * scale));
            DrawSheet(dc, garment, sheet, dpi, 0.8, false);
            dc.Pop();
        }

        private static void DrawSheet(DrawingContext dc, Garment garment, Rect r, double dpi, double shadow, bool selected)
        {
            FileLook look = garment.Look;
            Geometry shape = look.Shape == FileShape.Folder ? FolderShape(r)
                : look.Shape == FileShape.Photo ? new RectangleGeometry(r, 2, 2) : PageShape(r);
            if (garment.Files.Length > 1)
            {
                // Varios archivos: asoman otras hojas por detrás.
                foreach (double angle in new[] { 7.0, -5.0 })
                {
                    dc.PushTransform(new RotateTransform(angle, 0, 0));
                    GarmentArt.DrawShadow(dc, new RectangleGeometry(r), r, 0.5);
                    dc.DrawRoundedRectangle(Theme.Brush(Color.FromRgb(240, 237, 229)), Edge(), r, 2, 2);
                    dc.Pop();
                }
            }
            GarmentArt.DrawShadow(dc, shape, r, shadow);

            if (look.Shape == FileShape.Folder) DrawFolder(dc, shape, r);
            else
            {
                dc.DrawGeometry(Theme.Brush(Paper), Edge(), shape);
                if (look.Shape == FileShape.Photo) DrawPhoto(dc, garment, r);
                else if (look.Shape == FileShape.Page) DrawPage(dc, look, shape, r, dpi);
                else DrawIcon(dc, garment, r, dpi);
                if (look.Shape != FileShape.Photo) DrawFoldedCorner(dc, r);
            }
            if (look.Missing) dc.DrawGeometry(Theme.Brush(120, 235, 232, 226), null, shape);
            if (selected) dc.DrawGeometry(null, new Pen(Theme.Brush(Theme.Accent), 2.6), shape);
        }

        private static Pen Edge() => new Pen(Theme.Brush(70, 50, 40, 20), 0.7);

        // ---------------------------------------------------------------- formas

        private static Geometry PageShape(Rect r)
        {
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open())
            {
                c.BeginFigure(r.TopLeft, true, true);
                c.LineTo(new Point(r.Right - Corner, r.Top), true, true);
                c.LineTo(new Point(r.Right, r.Top + Corner), true, true);
                c.LineTo(r.BottomRight, true, true);
                c.LineTo(r.BottomLeft, true, true);
            }
            shape.Freeze();
            return shape;
        }

        private static void DrawFoldedCorner(DrawingContext dc, Rect r)
        {
            StreamGeometry fold = new StreamGeometry();
            using (StreamGeometryContext c = fold.Open())
            {
                c.BeginFigure(new Point(r.Right - Corner, r.Top), true, true);
                c.LineTo(new Point(r.Right - Corner + 1, r.Top + Corner - 1), true, true);
                c.LineTo(new Point(r.Right, r.Top + Corner), true, true);
            }
            fold.Freeze();
            LinearGradientBrush shade = new LinearGradientBrush(Color.FromRgb(214, 209, 198), Color.FromRgb(246, 243, 236), 45);
            shade.Freeze();
            dc.DrawGeometry(shade, new Pen(Theme.Brush(80, 50, 40, 20), 0.6) { LineJoin = PenLineJoin.Round }, fold);
        }

        private static Geometry FolderShape(Rect r)
        {
            StreamGeometry shape = new StreamGeometry();
            using (StreamGeometryContext c = shape.Open())
            {
                const double tab = 9;
                c.BeginFigure(new Point(r.Left + 3, r.Top), true, true);
                c.LineTo(new Point(r.Left + r.Width * 0.36, r.Top), true, true);
                c.LineTo(new Point(r.Left + r.Width * 0.36 + tab, r.Top + tab), true, true);
                c.LineTo(new Point(r.Right - 3, r.Top + tab), true, true);
                c.ArcTo(new Point(r.Right, r.Top + tab + 3), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(r.Right, r.Bottom - 4), true, true);
                c.ArcTo(new Point(r.Right - 4, r.Bottom), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(r.Left + 4, r.Bottom), true, true);
                c.ArcTo(new Point(r.Left, r.Bottom - 4), new Size(4, 4), 0, false, SweepDirection.Clockwise, true, true);
                c.LineTo(new Point(r.Left, r.Top + 3), true, true);
                c.ArcTo(new Point(r.Left + 3, r.Top), new Size(3, 3), 0, false, SweepDirection.Clockwise, true, true);
            }
            shape.Freeze();
            return shape;
        }

        private static void DrawFolder(DrawingContext dc, Geometry back, Rect r)
        {
            dc.DrawGeometry(Theme.Brush(CardDark), Edge(), back);
            // Una hoja que asoma y la tapa de delante
            dc.DrawRectangle(Theme.Brush(Paper), Edge(), new Rect(r.Left + 7, r.Top + 13, r.Width - 14, 30));
            Rect front = new Rect(r.Left, r.Top + 21, r.Width, r.Height - 21);
            LinearGradientBrush card = new LinearGradientBrush(Color.FromRgb(244, 213, 148), Card, 90);
            card.Freeze();
            dc.DrawRoundedRectangle(card, Edge(), front, 4, 4);
            dc.DrawLine(new Pen(Theme.Brush(130, 255, 255, 255), 1), new Point(front.Left + 4, front.Top + 1.2), new Point(front.Right - 4, front.Top + 1.2));
        }

        // ---------------------------------------------------------------- contenido

        private static void DrawPhoto(DrawingContext dc, Garment garment, Rect r)
        {
            Rect inside = r;
            inside.Inflate(-PhotoBorder, -PhotoBorder);
            dc.DrawImage(garment.Look.Picture, inside);
            if (!FileLook.IsVideo(garment.Files[0])) return;
            Point c = new Point(inside.X + inside.Width / 2, inside.Y + inside.Height / 2 + 4);
            dc.DrawEllipse(Theme.Brush(170, 0, 0, 0), new Pen(Theme.Brush(220, 255, 255, 255), 1.4), c, 13, 13);
            StreamGeometry play = new StreamGeometry();
            using (StreamGeometryContext g = play.Open())
            {
                g.BeginFigure(c + new Vector(-3.8, -6), true, true);
                g.LineTo(c + new Vector(6.4, 0), true, true);
                g.LineTo(c + new Vector(-3.8, 6), true, true);
            }
            play.Freeze();
            dc.DrawGeometry(Brushes.White, null, play);
        }

        private static void DrawPage(DrawingContext dc, FileLook look, Geometry shape, Rect r, double dpi)
        {
            dc.PushClip(shape);
            if (look.Picture != null) dc.DrawImage(look.Picture, r);
            else
            {
                FormattedText text = GarmentArt.Text(look.PageText, GarmentArt.Regular, 4.6, PaperInk, dpi, r.Width - 14, r.Height - 24);
                dc.DrawText(text, new Point(r.X + 7, r.Y + 19));
            }
            dc.Pop();
        }

        private static void DrawIcon(DrawingContext dc, Garment garment, Rect r, double dpi)
        {
            string type = Path.GetExtension(garment.Files[0]).TrimStart('.').ToUpperInvariant();
            bool typed = !garment.Look.Missing && garment.Files.Length == 1 && type.Length > 0 && type.Length <= 6;
            Rect icon = new Rect(r.X + (r.Width - 36) / 2, r.Y + 20, 36, 36);
            if (garment.Look.Picture != null) dc.DrawImage(garment.Look.Picture, icon);
            else
            {
                // Sin icono: unas líneas de texto, para que se entienda que es un documento.
                for (int i = 0; i < 4; i++)
                    dc.DrawRoundedRectangle(Theme.Brush(60, 60, 50, 30), null, new Rect(r.X + 12, r.Y + 26 + i * 8, (r.Width - 24) * (i == 3 ? 0.6 : 1), 3), 1.5, 1.5);
            }
            if (typed)
            {
                FormattedText label = GarmentArt.Text(type, GarmentArt.Strong, 8.5, Colors.White, dpi, 60, 14);
                Rect chip = new Rect(r.X + (r.Width - label.Width) / 2 - 5, r.Y + 60, label.Width + 10, 13);
                dc.DrawRoundedRectangle(Theme.Brush(TypeColor(type)), null, chip, 3, 3);
                dc.DrawText(label, new Point(chip.X + 5, chip.Y + (13 - label.Height) / 2));
            }
            FormattedText detail = GarmentArt.Text(garment.Look.Detail, GarmentArt.Regular, 7.8, Color.FromRgb(112, 106, 96), dpi, r.Width - 6, 22);
            detail.TextAlignment = TextAlignment.Center;
            dc.DrawText(detail, new Point(r.X + 3, r.Y + (typed ? 76 : 62)));
        }

        private static Color TypeColor(string type)
        {
            bool Is(params string[] types) => types.Contains(type);
            if (Is("PDF")) return Color.FromRgb(196, 60, 48);
            if (Is("DOC", "DOCX", "ODT", "RTF", "PAGES")) return Color.FromRgb(48, 92, 166);
            if (Is("XLS", "XLSX", "ODS", "CSV")) return Color.FromRgb(42, 122, 76);
            if (Is("PPT", "PPTX", "ODP", "KEY")) return Color.FromRgb(200, 92, 44);
            if (Is("ZIP", "RAR", "7Z", "TAR", "GZ")) return Color.FromRgb(150, 112, 40);
            if (Is("MP3", "WAV", "FLAC", "M4A", "OGG", "MP4", "MOV", "MKV", "AVI")) return Color.FromRgb(126, 74, 150);
            return Color.FromRgb(92, 100, 112);
        }

        // ---------------------------------------------------------------- etiqueta y marcas

        private static void DrawTag(DrawingContext dc, Garment garment, double top, GarmentLook look, double dpi)
        {
            // Un nombre sin espacios también puede partirse, detrás de estos signos.
            string name = garment.Title.Replace("_", "_\u200B").Replace("-", "-\u200B").Replace(".", ".\u200B");
            FormattedText text = GarmentArt.Text(name, GarmentArt.Strong, 9.6, Color.FromRgb(52, 46, 38), dpi, Width - 14, 26.5);
            text.TextAlignment = TextAlignment.Center;
            double width = Math.Min(Width, text.Width + 14);
            Rect tag = new Rect(-width / 2, top, width, text.Height + 5);
            GarmentArt.DrawShadow(dc, new RectangleGeometry(tag, 4, 4), tag, look.Lifted ? 0.8 : 0.45);
            dc.DrawRoundedRectangle(Theme.Brush(Color.FromRgb(250, 245, 234)), Edge(), tag, 4, 4);
            dc.DrawText(text, new Point(-(Width - 14) / 2, top + 2.5));
        }

        /// <summary>Acceso directo, copia o, con None, que el archivo falta.</summary>
        public static void DrawBadge(DrawingContext dc, Point p, FileChoice kind)
        {
            Color color = kind == FileChoice.Shortcut ? Theme.Accent : kind == FileChoice.Copy ? Color.FromRgb(84, 130, 72) : Color.FromRgb(190, 62, 46);
            Pen white = new Pen(Brushes.White, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            dc.DrawEllipse(Theme.Brush(50, 0, 0, 0), null, p + new Vector(0, 1), 10, 10);
            dc.DrawEllipse(Theme.Brush(color), new Pen(Brushes.White, 1.6), p, 9, 9);
            if (kind == FileChoice.Shortcut)
            {
                dc.DrawLine(white, p + new Vector(-3.4, 3.4), p + new Vector(3.1, -3.1));
                dc.DrawLine(white, p + new Vector(-1.6, -3.4), p + new Vector(3.4, -3.4));
                dc.DrawLine(white, p + new Vector(3.4, -3.4), p + new Vector(3.4, 1.6));
            }
            else if (kind == FileChoice.Copy)
            {
                Pen thin = new Pen(Brushes.White, 1.3) { LineJoin = PenLineJoin.Round };
                dc.DrawRoundedRectangle(null, thin, new Rect(p.X - 4.4, p.Y - 4.6, 6, 7), 1, 1);
                dc.DrawRoundedRectangle(Theme.Brush(color), thin, new Rect(p.X - 1.6, p.Y - 2.2, 6, 7), 1, 1);
            }
            else
            {
                dc.DrawLine(white, p + new Vector(0, -4.4), p + new Vector(0, 0.8));
                dc.DrawEllipse(Brushes.White, null, p + new Vector(0, 4.2), 1.2, 1.2);
            }
        }
    }
}
