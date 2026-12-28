using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace CuerdaWin.Tests
{
    /// <summary>Pruebas sin dependencias: dotnet run --project tests</summary>
    internal static class Program
    {
        private static int _failed;
        private static string _folder;

        [STAThread]
        private static int Main()
        {
            _folder = Path.Combine(Path.GetTempPath(), "CuerdaTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            try
            {
                Run("Un recorte (dos copias y un archivo) cuelga una sola prenda", OneSnipOneGarment);
                Run("Da igual que el archivo llegue antes que el portapapeles", FileFirst);
                Run("Dos capturas que difieren en un píxel son dos prendas", OnePixelApart);
                Run("Una captura descolgada se puede volver a colgar", HangAgain);
                Run("Textos y enlaces", TextsAndLinks);
                Run("Deshacer devuelve cada prenda a su sitio", UndoKeepsOrder);
                Run("La cuerda llena suelta la más antigua, nunca una fijada", LimitSparesPinned);
                Run("Lo fijado y los ajustes sobreviven a un reinicio", PinnedSurvive);
                Run("Arrancar con Windows se activa y se quita", StartsWithWindows);
                Run("La búsqueda ignora mayúsculas y tildes", SearchIgnoresAccents);
                Run("La prenda descolgada cae y desaparece", GarmentFalls);
            }
            finally
            {
                Directory.Delete(_folder, true);
            }
            Console.WriteLine(_failed == 0 ? "Todo bien." : _failed + " pruebas fallidas.");
            return _failed == 0 ? 0 : 1;
        }

        private static void OneSnipOneGarment()
        {
            Setup s = new Setup(_folder);
            BitmapSource snip = Snip(0);
            string file = Path.Combine(_folder, "Captura de pantalla.png");
            File.WriteAllBytes(file, Pictures.EncodePng(snip));

            s.Intake.Picture(GdiPng(snip), null);
            s.Intake.Picture(GdiPng(snip), null);
            s.Intake.Picture(File.ReadAllBytes(file), file);

            Equal(1, s.Line.InOrder("").Count);
            Equal(file, s.Line.Newest.FilePath);
            Equal(false, s.Line.Newest.FileIsCached);
        }

        private static void FileFirst()
        {
            Setup s = new Setup(_folder);
            string file = Path.Combine(_folder, "Antes.png");
            File.WriteAllBytes(file, Pictures.EncodePng(Snip(0)));
            s.Intake.Picture(File.ReadAllBytes(file), file);
            s.Intake.Picture(GdiPng(Snip(0)), null);
            Equal(1, s.Line.InOrder("").Count);
            Equal(file, s.Line.Newest.FilePath);
        }

        private static void OnePixelApart()
        {
            Setup s = new Setup(_folder);
            for (int i = 0; i < 3; i++) s.Intake.Picture(Pictures.EncodePng(Snip(i)), null);
            Equal(3, s.Line.InOrder("").Count);
        }

        private static void HangAgain()
        {
            EchoFilter filter = new EchoFilter();
            DateTime t = new DateTime(2026, 1, 1);
            Equal(false, filter.IsEcho("a", false, false, t));
            Equal(true, filter.IsEcho("a", true, true, t.AddSeconds(0.3)));
            Equal(true, filter.IsEcho("a", false, false, t.AddSeconds(1)));     // recién descolgada: es un eco
            Equal(false, filter.IsEcho("a", false, false, t.AddSeconds(5)));    // copiada otra vez a propósito
        }

        private static void TextsAndLinks()
        {
            Setup s = new Setup(_folder);
            s.Intake.Text("hola");
            s.Intake.Text("hola");
            s.Intake.Text("https://example.com/ruta");
            s.Intake.Text("mira https://example.com");
            Equal(3, s.Line.InOrder("").Count);
            Equal(GarmentKind.Note, s.Line.Newest.Kind);
            Equal(GarmentKind.Link, s.Line.InOrder("")[1].Kind);
            s.Settings.HangNotes = false;
            s.Intake.Text("esto no");
            Equal(3, s.Line.InOrder("").Count);
        }

        private static void UndoKeepsOrder()
        {
            Clothesline line = Filled(5);
            string before = Titles(line);
            List<Garment> all = line.InOrder("");
            line.TakeDown(new[] { all[1] });
            line.TakeDown(new[] { all[0], all[2], all[4] });
            line.Undo();
            line.Undo();
            Equal(before, Titles(line));
            line.TogglePin(all[3]);
            Equal(all[3], line.InOrder("")[0]);
            line.Undo();
            Equal(before, Titles(line));
            Equal(false, line.Undo());
        }

        private static void LimitSparesPinned()
        {
            Clothesline line = Filled(1);
            Garment pinned = line.Newest;
            line.TogglePin(pinned);
            for (int i = 0; i < 20; i++) line.Hang(new Garment { Title = "n" + i });
            Equal(Clothesline.LooseLimit, line.Loose.Count);
            Equal(true, line.Pinned.Contains(pinned));
            Equal("n19", line.Newest.Title);
        }

        private static void PinnedSurvive()
        {
            string folder = Path.Combine(_folder, "datos");
            Storage storage = new Storage(folder);
            storage.SaveSettings(new Settings { HangLinks = false });
            string cached = Path.Combine(storage.CacheFolder, "captura_vieja.png");
            string forgotten = Path.Combine(storage.CacheFolder, "captura_olvidada.png");
            foreach (string f in new[] { cached, forgotten })
            {
                File.WriteAllBytes(f, Pictures.EncodePng(Snip(0)));
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-9));
            }
            storage.SavePinned(new[]
            {
                new Garment { Kind = GarmentKind.Note, Text = "ñandú", Title = "ñandú", Pinned = true },
                new Garment { Kind = GarmentKind.Picture, FilePath = cached, FileIsCached = true, Pinned = true },
                new Garment { Kind = GarmentKind.Picture, FilePath = Path.Combine(folder, "no existe.png"), Pinned = true }
            });

            Storage again = new Storage(folder);
            List<Garment> pinned = again.LoadPinned();
            Equal(false, again.LoadSettings().HangLinks);
            Equal(2, pinned.Count);
            Equal("ñandú", pinned[0].Text);
            Equal(Pictures.Fingerprint(Snip(0)), pinned[1].Fingerprint);
            again.CleanCache(new HashSet<string> { cached });
            Equal(true, File.Exists(cached));
            Equal(false, File.Exists(forgotten));
        }

        private static void StartsWithWindows()
        {
            string file = Path.Combine(_folder, "Cuerda " + Guid.NewGuid().ToString("N") + ".lnk");
            StartupShortcut startup = new StartupShortcut(file, Environment.ProcessPath);
            Equal(false, startup.Enabled);
            startup.Set(true);
            startup.Set(true);
            Equal(true, startup.Enabled);
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            Equal(Environment.ProcessPath.ToLowerInvariant(), ((string)shell.CreateShortcut(file).TargetPath).ToLowerInvariant());
            startup.Set(false);
            startup.Set(false);
            Equal(false, startup.Enabled);
        }

        private static void SearchIgnoresAccents()
        {
            Garment g = new Garment { Text = "Camión azul", RecognizedText = "FACTURA nº 12" };
            Equal(true, g.Matches("camion factura"));
            Equal(false, g.Matches("camion rojo"));
        }

        private static void GarmentFalls()
        {
            Matrix hanging = Matrix.Identity;
            hanging.Skew(6, 0);
            hanging.Rotate(1.5);
            Point start = hanging.Transform(new Point(0, 50));
            Point first = FallMotion.ClothAt(0, hanging, 60).Transform(new Point(0, 50));
            Equal(true, (first - start).Length < 0.001);

            double previous = double.MinValue;
            double opacity = 1;
            for (int i = 0; i <= 40; i++)
            {
                double t = FallMotion.Duration * i / 40;
                double y = FallMotion.ClothAt(t, hanging, 60).Transform(new Point(0, 50)).Y;
                if (y < previous - 0.5) throw new Exception("sube en t=" + t);
                if (FallMotion.ClothOpacity(t) > opacity) throw new Exception("reaparece en t=" + t);
                previous = y;
                opacity = FallMotion.ClothOpacity(t);
            }
            Equal(true, previous > 400);
            Equal(true, opacity < 0.001);
        }

        // ---------------------------------------------------------------- utilidades

        private sealed class Setup
        {
            public readonly Clothesline Line = new Clothesline();
            public readonly Settings Settings = new Settings();
            public readonly Intake Intake;

            public Setup(string folder)
            {
                Intake = new Intake(Line, Settings, Path.Combine(folder, "cache"));
                Intake.Arrived += Line.Hang;
            }
        }

        private static Clothesline Filled(int count)
        {
            Clothesline line = new Clothesline();
            for (int i = 0; i < count; i++) line.Hang(new Garment { Title = "g" + i });
            return line;
        }

        private static string Titles(Clothesline line)
        {
            return string.Join(",", line.InOrder("").ConvertAll(g => g.Title));
        }

        /// <summary>Imagen de prueba; la variante cambia un único píxel.</summary>
        private static BitmapSource Snip(int variant)
        {
            const int w = 320, h = 200;
            byte[] pixels = new byte[w * h * 4];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i % 4 == 3 ? (byte)255 : (byte)(i * 7 / 13);
            pixels[(77 * w + 31) * 4] = (byte)(200 + variant);
            BitmapSource image = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
            image.Freeze();
            return image;
        }

        /// <summary>El mismo dibujo codificado por GDI+, como llega desde el portapapeles.</summary>
        private static byte[] GdiPng(BitmapSource picture)
        {
            using (MemoryStream source = new MemoryStream(Pictures.EncodePng(picture)))
            using (Drawing.Bitmap bitmap = new Drawing.Bitmap(source))
            using (Drawing.Bitmap copy = new Drawing.Bitmap(bitmap))
            using (MemoryStream result = new MemoryStream())
            {
                copy.Save(result, Drawing.Imaging.ImageFormat.Png);
                return result.ToArray();
            }
        }

        private static void Run(string name, Action test)
        {
            try
            {
                test();
                Console.WriteLine("  bien   " + name);
            }
            catch (Exception error)
            {
                _failed++;
                Console.WriteLine("  FALLA  " + name + ": " + error.Message);
            }
        }

        private static void Equal<T>(T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new Exception("se esperaba <" + expected + "> y ha salido <" + actual + ">");
        }
    }
}
