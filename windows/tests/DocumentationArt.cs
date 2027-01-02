using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CordaWin.Tests
{
    /// <summary>Dibuja las imágenes del README con el mismo código de la app: dotnet run --project tests -- imagenes CARPETA</summary>
    internal static class DocumentationArt
    {
        private const double Scale = 1.25;

        public static void Write(string folder)
        {
            Directory.CreateDirectory(folder);
            WriteLine(Path.Combine(folder, "cuerda.png"));
            WriteLevels(Path.Combine(folder, "nivel.png"));
        }

        private static void WriteLine(string file)
        {
            string letter = Path.Combine(Path.GetTempPath(), "Contrato.txt");
            File.WriteAllText(letter, "CONTRATO DE ALQUILER\n\n" + string.Join("\n", Enumerable.Repeat("La parte arrendadora cede el uso de la vivienda\na la parte arrendataria durante un año,\ncon las condiciones que siguen.\n", 6)));
            Garment paper = Garment.ForFiles(new[] { letter });
            paper.Look = Task.Run(() => FileLook.ReadAsync(paper.Files)).Result;
            Garment[] garments =
            {
                Note("Wifi de la oficina\nRed: Planta 2\nPedir la clave en recepción"),
                Shot(763, 257, Color.FromRgb(70, 130, 180), Color.FromRgb(147, 112, 219), "Factura"),
                Intake.ForText("https://example.com/recetas/pan-de-pueblo"),
                Shot(683, 335, Color.FromRgb(240, 128, 80), Color.FromRgb(250, 205, 70), "Captura"),
                Note("Un párrafo largo sin título, como casi todo lo que se copia de una página web o de un correo electrónico cualquiera."),
                Shot(400, 620, Color.FromRgb(46, 139, 87), Color.FromRgb(152, 251, 152), "Móvil"),
                paper
            };
            garments[0].Pinned = true;

            LineCanvas canvas = new LineCanvas { Width = 1536, Height = 216 };
            canvas.Measure(new Size(1536, 216));
            canvas.Arrange(new Rect(0, 0, 1536, 216));
            canvas.UpdateLayout();
            canvas.Show(garments.ToList());
            canvas.Selected = garments[1];
            void Wait(int frames) { for (int i = 0; i < frames; i++) canvas.Advance(0.012); }
            Wait(150);
            // Se busca la cruz de la cuarta prenda recorriendo la cuerda, como haría el ratón.
            for (double x = 0; x < 1536 && !canvas.IsHovering; x += 4)
                for (double y = 20; y < 90 && !canvas.IsHovering; y += 4)
                    if (canvas.GarmentAt(new Point(x, y), out GarmentPart part) == garments[3] && part == GarmentPart.Cross) canvas.Hover(new Point(x, y));
            canvas.ShowCopied(garments[4]);
            Wait(20);
            Save(file, 1536, 196, canvas);
        }

        private static void WriteLevels(string file)
        {
            LevelNotice[] notices =
            {
                new LevelNotice(EdgeControls.Loud, "62 %", 0.62), new LevelNotice(EdgeControls.Dim, "24 %", 0.24),
                new LevelNotice(EdgeControls.Silent, "Silencio", 0.4), new LevelNotice(EdgeControls.Dim, "Esta pantalla no se deja regular")
            };
            ContainerVisual all = new ContainerVisual();
            for (int i = 0; i < notices.Length; i++)
            {
                DrawingVisual plate = new DrawingVisual();
                PinVisual pin = new PinVisual();
                LevelPanel.Draw(plate, pin, notices[i], Scale);
                ContainerVisual one = new ContainerVisual { Offset = new Vector(20 + i % 2 * 320, 20 + i / 2 * 100) };
                foreach (Visual visual in new Visual[] { plate, pin.Back, pin.Front }) one.Children.Add(visual);
                all.Children.Add(one);
            }
            Save(file, 652, 212, all);
        }

        private static void Save(string file, int width, int height, Visual visual)
        {
            RenderTargetBitmap image = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            DrawingVisual sky = new DrawingVisual();
            using (DrawingContext dc = sky.RenderOpen()) dc.DrawRectangle(Theme.Brush(Color.FromRgb(214, 224, 232)), null, new Rect(0, 0, width, height));
            image.Render(sky);
            image.Render(visual);
            File.WriteAllBytes(file, Pictures.EncodePng(image));
        }

        private static Garment Note(string text) => new Garment { Kind = GarmentKind.Note, Text = text, Title = Intake.FirstLine(text) };

        private static Garment Shot(int width, int height, Color from, Color to, string title)
        {
            DrawingVisual drawing = new DrawingVisual();
            using (DrawingContext dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(new LinearGradientBrush(from, to, 45), null, new Rect(0, 0, width, height));
                dc.DrawRectangle(Theme.Brush(210, 255, 255, 255), null, new Rect(width * 0.08, height * 0.2, width * 0.5, height * 0.14));
                for (int row = 0; row < 4; row++)
                    dc.DrawRectangle(Theme.Brush(120, 255, 255, 255), null, new Rect(width * 0.08, height * (0.42 + row * 0.12), width * (0.8 - row * 0.13), height * 0.05));
                dc.DrawText(GarmentArt.Text(title, GarmentArt.Regular, height * 0.09, Colors.Black, 1, width, height * 0.2), new Point(width * 0.1, height * 0.21));
            }
            RenderTargetBitmap picture = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            picture.Render(drawing);
            picture.Freeze();
            Garment garment = new Garment { Kind = GarmentKind.Picture, Title = title, Picture = picture };
            garment.Thumbnail = GarmentArt.Thumbnail(garment);
            return garment;
        }
    }
}
