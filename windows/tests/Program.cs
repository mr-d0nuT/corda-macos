using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;
using Drawing = System.Drawing;

namespace CordaWin.Tests
{
    /// <summary>Pruebas sin dependencias: dotnet run --project tests</summary>
    internal static class Program
    {
        private static int _failed;
        private static string _folder;

        [STAThread]
        private static int Main()
        {
            Native.SkipWindowsCleanup();
            if (Environment.GetEnvironmentVariable("CORDA_SALIDA") is string left)
            {
                // Lo que lanza LeavesAfterFiles: sale con un archivo a medio mover.
                new Thread(() => { Thread.Sleep(700); File.WriteAllText(left, "entero"); }).Start();
                return 7;
            }
            Texts.Use("es");
            string[] arguments = Environment.GetCommandLineArgs();
            if (arguments.Length == 3 && arguments[1] == "imagenes")
            {
                DocumentationArt.Write(arguments[2]);
                return 0;
            }
            _folder = Path.Combine(Path.GetTempPath(), "CordaTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            try
            {
                Run("Un recorte (dos copias y un archivo) cuelga una sola prenda", OneSnipOneGarment);
                Run("Da igual que el archivo llegue antes que el portapapeles", FileFirst);
                Run("Dos capturas que difieren en un píxel son dos prendas", OnePixelApart);
                Run("Una captura descolgada se puede volver a colgar", HangAgain);
                Run("Textos y enlaces", TextsAndLinks);
                Run("Deshacer devuelve cada prenda a su sitio", UndoKeepsOrder);
                Run("Nada se cae solo, por mucho que se cuelgue", NothingFallsByItself);
                Run("Todo lo colgado y los ajustes sobreviven a un reinicio", EverythingSurvives);
                Run("Si se borra una captura de su carpeta, sigue colgada", SpareCopy);
                Run("Las capturas pueden guardarse solo en la cuerda", ScreenshotsOnlyHere);
                Run("Las imágenes antiguas se aligeran y se vuelven a leer", LightPictures);
                Run("La chincheta fija y quita la cruz", PinButton);
                Run("Una cuerda más larga que la pantalla se desplaza", LongLine);
                Run("Los extremos de la cuerda ceden y vuelven", LongLineEnds);
                Run("Llevar una prenda al borde desplaza la cuerda", CarryBeyondTheScreen);
                Run("Los bordes del panel táctil, de esquina a esquina", EdgesSlide);
                Run("Usar el panel con normalidad no acciona los bordes", EdgesIgnoreTheRest);
                Run("Un parpadeo del panel no corta el gesto, y si calla se suelta", EdgesSurviveGaps);
                Run("Cambiar de canción y doble toque en una esquina", EdgeSwipesAndTaps);
                Run("Los avisos del panel se juntan en fotogramas", FramesFromReports);
                Run("Los bordes suben y bajan sin pasarse y sueltan el puntero", EdgesControlLevels);
                Run("Silencio, y lo que no se puede regular se dice", EdgesMute);
                Run("Tirar de la cuerda hacia abajo la baja y hacia arriba la recoge", EdgesPullTheLine);
                Run("Bajada con el panel, la cuerda se queda, también a pantalla completa", PulledLineStays);
                Run("El menú de los bordes funciona entero en los tres idiomas", EdgeMenuWorks);
                Run("El aviso de nivel se dibuja", LevelIsDrawn);
                Run("Cada gesto de tres dedos o más se entiende", StepsAreUnderstood);
                Run("Usar el panel táctil con normalidad no es un gesto", NormalUseIsNoGesture);
                Run("Con dos dedos, solo rápido, encadenado y si hace falta", PairsNeedCare);
                Run("Con un dedo se dibujan siete símbolos", SymbolsAreDrawn);
                Run("Mover el puntero no dibuja nada", PointerDrawsNothing);
                Run("Un dibujo va de una vez, solo y sin arrastrar nada", DrawingsNeedCare);
                Run("Vaciar la papelera pregunta siempre", BinAsksFirst);
                Run("Los gestos se encadenan, se graban dos veces y se guardan", GesturesChainAndSurvive);
                Run("Avisa si Windows ya usa ese gesto", WarnsAboutWindowsGestures);
                Run("Hay más de veinte funciones y todas se pueden elegir", ActionsAreComplete);
                Run("La ventana graba un gesto y lo guarda", GestureWindowRecords);
                Run("El menú de los gestos apaga, cambia y borra", GestureMenuWorks);
                Run("Las funciones hacen lo suyo", ActionsRun);
                Run("Arrancar con Windows se activa y se quita", StartsWithWindows);
                Run("Una prenda se cambia de sitio, y al cruzar el nudo se fija", PlaceMovesGarment);
                Run("Al arrastrar una prenda las demás le hacen sitio", CarryAlongTheLine);
                Run("Mover un archivo a la cuerda y devolverlo a su carpeta", MoveAndReturn);
                Run("Mover nunca sustituye otro archivo ni pierde ninguno", MoveNeverOverwrites);
                Run("Copiar un archivo o una carpeta deja intacto el original", CopyKeepsOriginal);
                Run("Los archivos movidos y copiados sobreviven a un reinicio", FilesSurvive);
                Run("Al pasar de Cuerda a Corda se conserva lo guardado", FormerNameKeepsEverything);
                Run("Los adjuntos arrastrados desde otra aplicación se guardan", VirtualFiles);
                Run("Los archivos copiados con Ctrl + C cuelgan una vez", CopiedFiles);
                Run("Cada archivo enseña su primera página, su foto o su icono", FilePreviews);
                Run("Lo arrastrado se ve en la cuerda y se cuelga o cae", GuestOnTheLine);
                Run("Todos los textos están en catalán y en inglés", TranslationsAreComplete);
                Run("El idioma del instalador cuenta solo la primera vez", InstallerLanguage);
                Run("Solo se ofrecen versiones más nuevas y comprobables", FindsUpdates);
                Run("Una descarga que no es la publicada se rechaza", DownloadIsVerified);
                Run("La búsqueda ignora mayúsculas y tildes", SearchIgnoresAccents);
                Run("La prenda descolgada cae y desaparece", GarmentFalls);
                Run("Al salir se espera a los archivos que se están moviendo", LeavesAfterFiles);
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

        private static void NothingFallsByItself()
        {
            Clothesline line = Filled(1);
            Garment first = line.Newest;
            for (int i = 0; i < 200; i++) line.Hang(new Garment { Title = "n" + i });
            Equal(201, line.InOrder("").Count);
            Equal(first, line.InOrder("")[200]);
            line.TogglePin(first);
            line.TakeDown(line.Loose);                                      // vaciar la cuerda desde el menú
            Equal("g0", Titles(line));
            line.Undo();
            Equal(201, line.InOrder("").Count);
        }

        private static void EverythingSurvives()
        {
            string folder = Path.Combine(_folder, "datos");
            Storage storage = new Storage(folder);
            Settings settings = new Settings { HangLinks = false, ScreenshotsOnlyHere = true };
            settings.Edges.Enabled = true;
            settings.Edges.TopLeft = EdgeAction.Mute;
            storage.SaveSettings(settings);
            string cached = Path.Combine(storage.CacheFolder, "captura_vieja.png");
            string forgotten = Path.Combine(storage.CacheFolder, "captura_olvidada.jpg");
            foreach (string f in new[] { cached, forgotten })
            {
                File.WriteAllBytes(f, Pictures.EncodePng(Snip(0)));
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddDays(-9));
            }
            Clothesline line = new Clothesline();
            line.Hang(new Garment { Kind = GarmentKind.Note, Text = "suelta", Title = "suelta", HungAt = new DateTime(2026, 1, 3) });
            line.Hang(new Garment { Kind = GarmentKind.Note, Text = "ñandú", Title = "ñandú", Pinned = true, HungAt = new DateTime(2026, 1, 1) });
            List<Garment> all = line.InOrder("");
            all.Add(new Garment { Kind = GarmentKind.Picture, FilePath = cached, FileIsCached = true, RecognizedText = "leído", HungAt = new DateTime(2026, 1, 2) });
            all.Add(new Garment { Kind = GarmentKind.Picture, FilePath = Path.Combine(folder, "no existe.png") });
            storage.SaveKept(all);

            Storage again = new Storage(folder);
            List<Garment> kept = again.LoadKept();
            Equal(false, again.LoadSettings().HangLinks);
            Equal(true, again.LoadSettings().ScreenshotsOnlyHere);
            Equal(EdgeAction.Mute, again.LoadSettings().Edges.TopLeft);
            Equal("ñandú,suelta,", string.Join(",", kept.ConvertAll(g => g.Title)));
            Equal(true, kept[0].Pinned && !kept[1].Pinned);
            Equal(Pictures.Fingerprint(Snip(0)), kept[2].Fingerprint);
            Equal("leído", kept[2].RecognizedText);
            Equal(true, kept[2].Thumbnail != null);
            Clothesline restored = new Clothesline();
            restored.Restore(kept);
            Equal("suelta", restored.Newest.Title);                         // la última en llegar, no la primera de la lista
            again.CleanCache(new HashSet<string> { cached });
            Equal(true, File.Exists(cached));
            Equal(false, File.Exists(forgotten));

            // Lo que falte en los ajustes, porque los guardó una versión anterior, queda como de fábrica.
            File.WriteAllText(Path.Combine(folder, "ajustes.json"), "{\"HangNotes\":false,\"Edges\":null}");
            Settings old = again.LoadSettings();
            Equal(true, !old.HangNotes && old.HangFiles && !old.ScreenshotsOnlyHere && !old.Edges.Enabled);
            Equal(EdgeControl.Volume, old.Edges.Right);
        }

        private static string NewScreenshot(int variant)
        {
            string folder = Path.Combine(_folder, "Capturas " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "Captura de pantalla.png");
            File.WriteAllBytes(file, Pictures.EncodePng(Snip(variant)));
            return file;
        }

        private static void SpareCopy()
        {
            Setup s = new Setup(_folder);
            string file = NewScreenshot(0);
            s.Intake.Picture(File.ReadAllBytes(file), file);
            Garment garment = s.Line.Newest;
            Equal(file, garment.FilePath);
            File.Delete(file);
            Equal(true, garment.HasFile && garment.FilePath != file);

            Storage storage = new Storage(Path.Combine(s.Folder, "datos"));
            storage.SaveKept(s.Line.InOrder(""));
            Equal(garment.Fingerprint, storage.LoadKept()[0].Fingerprint);
        }

        private static void ScreenshotsOnlyHere()
        {
            Setup s = new Setup(_folder);
            s.Settings.ScreenshotsOnlyHere = true;
            string file = NewScreenshot(0);
            s.Intake.Picture(GdiPng(Snip(0)), null);                        // Recortes avisa antes por el portapapeles
            s.Intake.Picture(File.ReadAllBytes(file), file);
            Garment garment = s.Line.Newest;
            Equal(1, s.Line.InOrder("").Count);
            Equal(false, File.Exists(file));
            Equal(true, garment.OnlyHere && garment.HasFile && !garment.FileIsCached);
            Equal("Captura de pantalla.png", Path.GetFileName(garment.FilePath));

            // Lo que baja de OneDrive o se copia a esa carpeta conserva su fecha, y no se toca.
            string old = NewScreenshot(1);
            File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-3));
            s.Intake.Picture(File.ReadAllBytes(old), old);
            Equal(true, File.Exists(old));
            Equal(false, s.Line.Newest.OnlyHere);

            // Con el archivo abierto por otro programa se queda en su sitio, y también cuelga.
            string busy = NewScreenshot(2);
            byte[] data = File.ReadAllBytes(busy);
            using (new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.Read)) s.Intake.Picture(data, busy);
            Equal(true, File.Exists(busy));
            Equal(busy, s.Line.Newest.FilePath);

            Equal(true, FileKeeper.ThrowAway(s.Line.Newest, s.Folder));     // no es solo de la cuerda: no se toca
            Equal(true, File.Exists(busy));
            if (Environment.GetEnvironmentVariable("CI") == null) return;   // para no llenar la papelera de nadie
            string kept = garment.FilePath;
            Equal(true, FileKeeper.ThrowAway(garment, Path.Combine(s.Folder, "cache")));
            Equal(false, File.Exists(kept));
            Equal(true, garment.HasFile);                                   // y se puede deshacer
            Equal(garment.Fingerprint, Pictures.Fingerprint(Pictures.Decode(File.ReadAllBytes(garment.FilePath))));
        }

        private static void LightPictures()
        {
            Setup s = new Setup(_folder);
            s.Intake.Arrived += g => g.Thumbnail ??= GarmentArt.Thumbnail(g);
            for (int i = 0; i < 16; i++) s.Intake.Picture(Pictures.EncodePng(Snip(i)), null);
            List<Garment> all = s.Line.InOrder("");
            Equal(16, all.Count);
            // La miniatura se hace al colgar: la última aún no la tenía cuando se aligeraron las demás.
            Equal(true, all.Count(g => g.IsWhole) <= Clothesline.WholePictures + 1);
            Garment oldest = all[15];
            Equal(false, oldest.IsWhole);
            Equal(320, oldest.PixelWidth);
            Equal(oldest.Fingerprint, Pictures.Fingerprint(oldest.Picture));
        }

        private static void StartsWithWindows()
        {
            string file = Path.Combine(_folder, "Corda " + Guid.NewGuid().ToString("N") + ".lnk");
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

        private static void PlaceMovesGarment()
        {
            Clothesline line = Filled(5);                                   // g4,g3,g2,g1,g0
            List<Garment> g = line.InOrder("");
            Equal(true, line.Place(g[0], g[2], g[3]));
            Equal("g3,g2,g4,g1,g0", Titles(line));
            Equal("g4", line.Newest.Title);                                 // sigue siendo la última en llegar
            Equal(false, line.Place(g[0], g[2], g[3]));                     // ya estaba ahí
            Equal(true, line.Place(g[1], g[4], null));
            Equal("g2,g4,g1,g0,g3", Titles(line));
            line.Undo();
            line.Undo();
            Equal("g4,g3,g2,g1,g0", Titles(line));

            line.TogglePin(g[4]);                                           // g0 | g4,g3,g2,g1
            line.TogglePin(g[3]);                                           // g1,g0 | g4,g3,g2
            Equal("g1,g0,g4,g3,g2", Titles(line));
            line.Place(g[2], g[3], g[4]);
            Equal("g1,g2,g0,g4,g3", Titles(line));
            Equal(true, g[2].Pinned);
            line.Place(g[2], g[0], g[1]);
            Equal(false, g[2].Pinned);
            Equal("g1,g0,g4,g2,g3", Titles(line));
            line.Undo();
            line.Undo();
            Equal(false, g[2].Pinned);
            Equal("g1,g0,g4,g3,g2", Titles(line));

            Garment between = new Garment { Title = "entre dos" };
            line.Hang(between, g[3], g[2]);
            Equal(g[2], line.InOrder("")[line.InOrder("").IndexOf(between) + 1]);
        }

        private static void CarryAlongTheLine()
        {
            Clothesline line = Filled(5);
            LineCanvas canvas = new LineCanvas { Width = 1500, Height = 196 };
            canvas.Measure(new Size(1500, 196));
            canvas.Arrange(new Rect(0, 0, 1500, 196));
            canvas.UpdateLayout();
            canvas.Show(line.InOrder(""));
            int copies = 0, out_ = 0;
            canvas.CopyRequested += g => copies++;
            canvas.DragRequested += g => out_++;
            canvas.PlaceRequested += (g, left, right) =>
            {
                line.Place(g, left, right);
                canvas.Show(line.InOrder(""));
            };
            // Cinco prendas de 166 con 20 de separación, centradas en 750.
            Point At(int place) => new Point(750 + (place - 2) * 186, 70);

            canvas.Press(At(0), 1);
            canvas.CarryTo(At(0) + new Vector(4, 0));                       // un clic que tiembla sigue siendo un clic
            canvas.Release();
            Equal(1, copies);
            Equal("g4,g3,g2,g1,g0", Titles(line));

            canvas.Press(At(0), 1);
            for (int x = 0; x <= 400; x += 10) canvas.CarryTo(At(0) + new Vector(x, 0));
            Equal(true, canvas.Carrying);
            canvas.Release();
            Equal("g3,g2,g4,g1,g0", Titles(line));
            Equal(1, copies);

            canvas.Press(At(1), 1);
            canvas.CarryTo(At(1) + new Vector(300, 20));
            canvas.CarryTo(At(1) + new Vector(300, 200));                   // sale por abajo: va a otra aplicación
            Equal(1, out_);
            Equal(false, canvas.Carrying);
            Equal("g3,g2,g4,g1,g0", Titles(line));
        }

        // ---------------------------------------------------------------- la cuerda larga

        private static LineCanvas Canvas(Clothesline line, double width = 1200)
        {
            LineCanvas canvas = new LineCanvas { Width = width, Height = 216 };
            canvas.Measure(new Size(width, 216));
            canvas.Arrange(new Rect(0, 0, width, 216));
            canvas.UpdateLayout();
            canvas.Show(line.InOrder(""));
            return canvas;
        }

        private static void Wait(LineCanvas canvas, double seconds = 1.5)
        {
            for (double t = 0; t < seconds; t += 0.012) canvas.Advance(0.012);
        }

        /// <summary>Las que se ven, de izquierda a derecha.</summary>
        private static List<string> Seen(LineCanvas canvas)
        {
            List<string> seen = new List<string>();
            for (double x = 0; x < canvas.ActualWidth; x += 2)
                if (canvas.GarmentAt(new Point(x, 90), out _) is Garment g && !seen.Contains(g.Title)) seen.Add(g.Title);
            return seen;
        }

        private static void PinButton()
        {
            Clothesline line = Filled(3);
            LineCanvas canvas = Canvas(line);
            Garment middle = line.InOrder("")[1];
            int down = 0, opened = 0;
            canvas.TakeDownRequested += g => down++;
            canvas.OpenRequested += g => opened++;
            canvas.PinRequested += g =>
            {
                line.TogglePin(g);
                canvas.Show(line.InOrder(""));
            };
            // Dónde está cada botón de la de en medio, que cuelga en el centro.
            Point Find(GarmentPart wanted)
            {
                for (double y = 10; y < 150; y++)
                    for (double x = 480; x < 720; x++)
                        if (canvas.GarmentAt(new Point(x, y), out GarmentPart part) == middle && part == wanted) return new Point(x + 4, y + 8);
                return default;
            }
            Point pin = Find(GarmentPart.Pin), cross = Find(GarmentPart.Cross);
            Equal(true, pin.X > 600 && Math.Abs(pin.X - cross.X) < 4 && cross.Y - pin.Y > 20);
            canvas.Press(pin, 1);
            canvas.Release();
            Equal(true, middle.Pinned);
            Equal("g1,g2,g0", Titles(line));
            canvas.Press(pin, 2);                                           // el segundo clic seguido cae en otra: no la abre
            canvas.Release();
            Equal(0, opened);
            Wait(canvas);

            // Fijada no tiene cruz: en ese sitio, un clic la copia.
            bool any = false;
            for (double y = 10; y < 150; y += 3)
                for (double x = 0; x < 1200; x += 3)
                    any |= canvas.GarmentAt(new Point(x, y), out GarmentPart part) == middle && part == GarmentPart.Cross;
            Equal(false, any);
            Equal(0, down);
        }

        private static void LongLine()
        {
            Clothesline line = Filled(40);                                  // g39 … g0
            LineCanvas canvas = Canvas(line);
            Equal(true, canvas.IsLong);
            Equal("g39", Seen(canvas)[0]);
            HashSet<string> reached = new HashSet<string>(Seen(canvas));
            for (int i = 0; i < 80; i++)
            {
                canvas.Pan(-120);
                Wait(canvas, 0.1);
                reached.UnionWith(Seen(canvas));
            }
            Equal(40, reached.Count);
            Wait(canvas);
            Equal("g0", Seen(canvas).Last());
            Equal(0, canvas.OutOfSight().Right);
            Equal(true, canvas.OutOfSight().Left > 30);

            canvas.Rewind();
            Wait(canvas, 3);
            Equal("g39", Seen(canvas)[0]);
            double before = canvas.Offset;
            canvas.Pan(-300);
            Equal(true, Math.Abs(canvas.Offset - before - 300) < 0.01);     // va con los dedos
            Wait(canvas);
            Equal(true, Math.Abs(canvas.Offset - before - 300) < 0.01);     // y se queda donde se deja

            Garment far = line.InOrder("")[30];
            canvas.Reveal(far);
            Wait(canvas, 3);
            Equal(true, Seen(canvas).Contains(far.Title));
            canvas.LetGo(line.InOrder("")[0]);                              // una que no se ve no cae
            Equal(false, canvas.HasGaps);

            // Si caben todas no se mueve.
            LineCanvas few = Canvas(Filled(3));
            Equal(false, few.IsLong);
            few.Pan(-200);
            Equal(0.0, few.Offset);
        }

        private static void LongLineEnds()
        {
            Clothesline line = Filled(40);
            LineCanvas canvas = Canvas(line);
            for (int i = 0; i < 20; i++) canvas.Pan(60);
            Equal(true, canvas.Offset < -10 && canvas.Offset > -40);
            Wait(canvas);
            Equal(true, Math.Abs(canvas.Offset) < 0.5);

            canvas.Reveal(line.InOrder("")[39], false);
            line.TakeDown(line.InOrder("").Skip(2).ToList());
            canvas.Show(line.InOrder(""));
            Wait(canvas, 3);
            Equal("g39,g38", string.Join(",", Seen(canvas)));               // al quedar pocas no se ve vacía
        }

        private static void CarryBeyondTheScreen()
        {
            Clothesline line = Filled(40);
            LineCanvas canvas = Canvas(line);
            Garment left = null, right = null;
            canvas.PlaceRequested += (g, l, r) => (left, right) = (l, r);
            canvas.Press(new Point(120, 90), 1);
            canvas.CarryTo(new Point(400, 90));
            canvas.CarryTo(new Point(1190, 90));
            Wait(canvas, 2);
            Equal(true, canvas.Offset > 1000);
            canvas.Release();
            Equal(true, left != null && right != null && line.InOrder("").IndexOf(right) > 8);
        }

        // ---------------------------------------------------------------- los bordes del panel táctil

        /// <summary>Un panel de mentira de 122 × 74 mm, y el dedo que lo recorre.</summary>
        private sealed class Hand
        {
            public readonly EdgeSettings Settings = new EdgeSettings { Enabled = true };
            public readonly EdgeGestures Gestures;
            public double Now = 10;
            private int _finger;

            public Hand() => Gestures = new EdgeGestures(Settings, 122, 74);

            public List<EdgeEvent> Feed(params Finger[] fingers) => Gestures.Feed(fingers, Now);

            public List<EdgeEvent> Stroke(double x0, double y0, double x1, double y1, double time = 0.3, bool palm = false, bool second = false, bool lift = true)
            {
                _finger++;
                List<EdgeEvent> events = new List<EdgeEvent>();
                int steps = Math.Max(2, (int)(time * 100));
                for (int i = 0; i <= steps; i++)
                {
                    double part = (double)i / steps;
                    Now += 0.01;
                    Finger finger = new Finger(_finger, x0 + (x1 - x0) * part, y0 + (y1 - y0) * part, palm);
                    events.AddRange(second && i > steps / 2 ? Feed(finger, new Finger(900, 60, 30)) : Feed(finger));
                }
                if (lift) events.AddRange(Lift());
                events.RemoveAll(e => e.Kind == EdgeEventKind.Armed);
                return events;
            }

            public List<EdgeEvent> Lift()
            {
                Now += 0.01;
                List<EdgeEvent> events = Feed();
                Now += 0.2;
                events.AddRange(Gestures.Expire(Now));
                Now += 0.3;
                return events;
            }

            public List<EdgeEvent> Tap(double x, double y, double after = 0.1)
            {
                Now += after;
                Feed(new Finger(++_finger, x, y));
                Now += 0.06;
                return Feed();
            }
        }

        private static double Travelled(List<EdgeEvent> events) => events.Where(e => e.Kind == EdgeEventKind.Moved).Sum(e => e.Part);

        private static void EdgesSlide()
        {
            Hand hand = new Hand();
            hand.Settings.Top = hand.Settings.Bottom = EdgeControl.Volume;
            foreach ((Edge edge, double x0, double y0, double x1, double y1) in new[]
            {
                (Edge.Right, 120.0, 3.0, 120.0, 71.0), (Edge.Left, 2.0, 3.0, 2.0, 71.0), (Edge.Top, 3.0, 72.0, 119.0, 72.0), (Edge.Bottom, 3.0, 2.0, 119.0, 2.0)
            })
            {
                List<EdgeEvent> events = hand.Stroke(x0, y0, x1, y1, 0.6);
                Equal(new EdgeEvent(EdgeEventKind.Began, edge), events[0]);
                Equal(new EdgeEvent(EdgeEventKind.Ended, edge), events.Last());
                Equal(true, Math.Abs(Travelled(events) - 1) < 0.08);        // el lado entero es de 0 a 100
                Equal(true, Math.Abs(Travelled(hand.Stroke(x1, y1, x0, y0, 0.6)) + 1) < 0.08);
            }
        }

        private static void EdgesIgnoreTheRest()
        {
            Hand hand = new Hand();
            Equal(0, hand.Stroke(60, 10, 60, 60).Count);                    // por el centro
            Equal(0, hand.Stroke(90, 20, 121, 20).Count);                   // llega al borde desde dentro
            Equal(0, hand.Stroke(121, 20, 80, 25).Count);                   // sale del borde hacia dentro
            Equal(0, hand.Stroke(120, 10, 95, 60).Count);                   // en diagonal
            Equal(0, hand.Stroke(112, 10, 112, 60).Count);                  // cerca del borde, pero no en él
            Equal(0, hand.Stroke(120, 10, 120, 60, palm: true).Count);
            List<EdgeEvent> cut = hand.Stroke(120, 5, 120, 65, second: true);
            Equal(EdgeEventKind.Ended, cut.Last().Kind);                    // otro dedo a medias lo termina
            Equal(true, Travelled(cut) < 0.6);

            hand.Now += 0.01;
            hand.Feed(new Finger(50, 60, 30));                              // recién movido el puntero
            hand.Now += 0.01;
            hand.Feed();
            hand.Now += 0.08;
            Equal(0, hand.Stroke(120, 10, 120, 50).Count);
            Equal(true, hand.Stroke(120, 10, 120, 50).Count > 0);           // un momento después, sí
            Equal(true, hand.Stroke(120, 10, 120, 50).Count > 0);           // y repetirlo no obliga a esperar

            hand.Gestures.IsBusy = () => true;                              // escribiendo
            Equal(0, hand.Stroke(120, 10, 120, 60).Count);
            hand.Gestures.IsBusy = () => false;
            for (int i = 0; i < 120; i++) { hand.Now += 0.01; hand.Feed(new Finger(60, 120, 30)); }
            for (int i = 0; i < 30; i++) { hand.Now += 0.01; Equal(0, hand.Feed(new Finger(60, 120, 30 + i)).Count); }  // descansaba
            hand.Lift();

            hand.Settings.Right = EdgeControl.None;
            hand.Settings.Area = EdgeArea.Half;
            hand.Settings.Width = EdgeWidth.Narrow;
            Equal(0, hand.Stroke(120, 10, 120, 60).Count);
            Equal(0, hand.Stroke(2, 50, 2, 70).Count);
            Equal(0, hand.Stroke(4.5, 5, 4.5, 30).Count);
            Equal(true, hand.Stroke(2, 5, 2, 30).Count > 0);
            hand.Settings.Enabled = false;
            Equal(0, hand.Stroke(2, 5, 2, 30).Count);
        }

        private static void EdgesSurviveGaps()
        {
            Hand hand = new Hand();
            hand.Stroke(120, 10, 120, 40, lift: false);
            hand.Now += 0.01;
            Equal(0, hand.Feed().Count);
            hand.Now += 0.05;
            Equal(true, Math.Abs(Travelled(hand.Feed(new Finger(777, 120, 42))) - 2.0 / 64) < 0.001);   // sigue aunque vuelva con otro número
            Equal(EdgeEventKind.Ended, hand.Lift().Single().Kind);

            hand.Stroke(120, 10, 120, 40, lift: false);
            Equal(0, hand.Gestures.Expire(hand.Now + 0.5).Count);           // quieto, pero apoyado
            Equal(EdgeEventKind.Ended, hand.Gestures.Expire(hand.Now + 2).Single().Kind);
        }

        private static void EdgeSwipesAndTaps()
        {
            Hand hand = new Hand();
            Equal(new EdgeEvent(EdgeEventKind.Swiped, Edge.Bottom, 0, true), hand.Stroke(30, 2, 80, 2).Single());
            Equal(new EdgeEvent(EdgeEventKind.Swiped, Edge.Bottom, 0, false), hand.Stroke(80, 2, 30, 2).Single());
            Equal(0, hand.Stroke(30, 2, 44, 2).Count);                      // corto
            Equal(0, hand.Stroke(30, 2, 52, 2, 1.6).Count);                 // lento

            hand.Settings.TopRight = EdgeAction.Mute;
            Equal(0, hand.Tap(118, 70).Count);
            Equal(new EdgeEvent(EdgeEventKind.DoubleTapped, Spot: TapSpot.TopRight), hand.Tap(117, 69).Single());
            Equal(0, hand.Tap(118, 70, 1).Count);                           // el tercero empieza de nuevo
            Equal(0, hand.Tap(118, 70, 0.8).Count);                         // demasiado separados
            Equal(0, hand.Tap(4, 70, 1).Count + hand.Tap(4, 70).Count);     // esquina sin función
            Equal(0, hand.Tap(60, 40, 1).Count + hand.Tap(60, 40).Count);   // en el centro es un clic normal
        }

        private static void FramesFromReports()
        {
            FingerFrames frames = new FingerFrames();
            (Finger, bool) At(int id, bool down = true) => (new Finger(id, id, id), down);
            string Ids(List<Finger> fingers) => fingers == null ? "faltan" : string.Join(",", fingers.Select(f => f.Id));
            Equal("1", Ids(frames.Add(1, new[] { At(1), At(9), At(9) })));  // los huecos que sobran no cuentan
            Equal("", Ids(frames.Add(1, new[] { At(1, false) })));          // se levanta
            Equal("faltan", Ids(frames.Add(3, new[] { At(1), At(2) })));    // tres dedos en dos avisos
            Equal("1,2,3", Ids(frames.Add(0, new[] { At(3), At(9) })));
            Equal("4", Ids(frames.Add(1, new[] { At(4) })));
            Equal(72, Marshal.SizeOf<Touchpad.ValueCaps>());
            Touchpad.IsPresent.ToString();                                  // sin panel táctil tampoco falla
        }

        private sealed class FakeLevels : ILevels
        {
            public double Volume = 0.5, Light = 0.5;
            public bool HasLight = true;
            public bool? Muted { get; set; } = false;
            public double? Level(EdgeControl control) => control == EdgeControl.Volume ? Volume : HasLight ? Light : null;
            public void Set(EdgeControl control, double level) { if (control == EdgeControl.Volume) Volume = level; else Light = level; }
        }

        private sealed class FakePointer : PointerHold
        {
            public bool Held;
            public override void Remember() { }
            public override void Hold() => Held = true;
            public override void Release() => Held = false;
        }

        private static void EdgesControlLevels()
        {
            FakeLevels levels = new FakeLevels();
            FakePointer pointer = new FakePointer();
            EdgeControls controls = new EdgeControls(levels, pointer);
            EdgeSettings settings = new EdgeSettings { Enabled = true };
            controls.Apply(settings);
            void Do(EdgeEventKind kind, double part = 0) => controls.Handle(new EdgeEvent(kind, Edge.Right, part));
            Do(EdgeEventKind.Began);
            Equal(true, pointer.Held);
            for (int i = 0; i < 25; i++) Do(EdgeEventKind.Moved, 0.01);
            Equal(0.75, Math.Round(levels.Volume, 6));
            Do(EdgeEventKind.Moved, 3);
            Equal(1.0, levels.Volume);
            Do(EdgeEventKind.Moved, -0.1);
            Equal(0.9, Math.Round(levels.Volume, 6));                       // al volver responde enseguida
            controls.WantsFine = () => true;
            Do(EdgeEventKind.Moved, -0.4);
            Equal(0.8, Math.Round(levels.Volume, 6));
            Do(EdgeEventKind.Ended);
            Equal(false, pointer.Held);
            Do(EdgeEventKind.Moved, -0.5);
            Equal(0.8, Math.Round(levels.Volume, 6));                       // terminado, ya no cambia
            Equal(0.5, levels.Light);

            Do(EdgeEventKind.Began);
            settings.Enabled = false;
            controls.Apply(settings);
            Equal(false, pointer.Held);                                     // también al apagarlo a medias
            settings.Enabled = true;
            settings.HoldsPointer = false;
            Do(EdgeEventKind.Began);
            Equal(false, pointer.Held);
        }

        private static void EdgesMute()
        {
            FakeLevels levels = new FakeLevels { HasLight = false };
            EdgeControls controls = new EdgeControls(levels, new FakePointer());
            List<LevelNotice> notices = new List<LevelNotice>();
            List<EdgeAction> actions = new List<EdgeAction>();
            controls.Noticed += notices.Add;
            controls.ActionRequested += actions.Add;
            controls.Apply(new EdgeSettings { Enabled = true, TopRight = EdgeAction.Mute, BottomLeft = EdgeAction.ShowLine });
            controls.Handle(new EdgeEvent(EdgeEventKind.DoubleTapped, Spot: TapSpot.TopRight));
            Equal(true, levels.Muted.Value);
            Equal("Silencio", notices.Last().Text);
            controls.Handle(new EdgeEvent(EdgeEventKind.Began, Edge.Right));
            controls.Handle(new EdgeEvent(EdgeEventKind.Moved, Edge.Right, -0.1));
            Equal(true, levels.Muted.Value);                                // bajar no lo quita
            controls.Handle(new EdgeEvent(EdgeEventKind.Moved, Edge.Right, 0.1));
            Equal(false, levels.Muted.Value);                               // subir, sí
            controls.Handle(new EdgeEvent(EdgeEventKind.Ended, Edge.Right));

            notices.Clear();
            controls.Handle(new EdgeEvent(EdgeEventKind.Began, Edge.Left)); // un ordenador sin luz regulable
            controls.Handle(new EdgeEvent(EdgeEventKind.Moved, Edge.Left, 0.3));
            Equal(1, notices.Count);
            Equal(null, notices[0].Level);
            controls.Handle(new EdgeEvent(EdgeEventKind.DoubleTapped, Spot: TapSpot.BottomLeft));
            controls.Handle(new EdgeEvent(EdgeEventKind.DoubleTapped, Spot: TapSpot.BottomRight));
            Equal(EdgeAction.ShowLine, actions.Single());

            // La luz se regula preguntando a Windows por este camino; aquí se prueba con algo que hay en todos los equipos.
            int systems = 0;
            foreach (object system in SystemLevels.Brightness.Find("cimv2", "Win32_OperatingSystem"))
            {
                Equal(true, SystemLevels.Brightness.Call(system, "Caption", System.Reflection.BindingFlags.GetProperty).ToString().Contains("Windows"));
                systems++;
            }
            Equal(1, systems);

            // Los de verdad: aquí puede no haber ni sonido ni pantalla que regular, pero no deben fallar.
            SystemLevels real = new SystemLevels();
            foreach (EdgeControl control in new[] { EdgeControl.Volume, EdgeControl.Brightness })
                Equal(true, real.Level(control) is null or (>= 0 and <= 1));
            Console.WriteLine("         volumen aquí: " + (real.Level(EdgeControl.Volume)?.ToString("0.00") ?? "no hay") + ", luz: " + (real.Level(EdgeControl.Brightness)?.ToString("0.00") ?? "no hay"));
        }

        private static void EdgesPullTheLine()
        {
            FakePointer pointer = new FakePointer();
            FakeLevels levels = new FakeLevels();
            EdgeControls controls = new EdgeControls(levels, pointer);
            List<bool> pulls = new List<bool>();
            int notices = 0;
            controls.LinePulled += pulls.Add;
            controls.Noticed += _ => notices++;
            controls.Apply(new EdgeSettings { Enabled = true, Left = EdgeControl.Line });
            void Slide(double total) { for (int i = 0; i < 20; i++) controls.Handle(new EdgeEvent(EdgeEventKind.Moved, Edge.Left, total / 20)); }

            controls.Handle(new EdgeEvent(EdgeEventKind.Began, Edge.Left));
            Equal(true, pointer.Held);
            Slide(-0.1);
            Equal(0, pulls.Count);                                          // un tirón corto no basta
            Slide(-0.1);
            Slide(-0.6);
            Equal(true, pulls.Single());                                    // una sola vez, por mucho que se siga
            for (int i = 0; i < 20; i++) { Slide(0.05); Slide(-0.05); }
            Equal(1, pulls.Count);                                          // un dedo que tiembla no la recoge
            Slide(0.2);
            Equal("True False", string.Join(" ", pulls));                   // sin levantarlo se puede cambiar de idea
            controls.Handle(new EdgeEvent(EdgeEventKind.Ended, Edge.Left));
            Equal(false, pointer.Held);
            Slide(-0.5);
            Equal(2, pulls.Count);                                          // terminado, ya no cuenta
            Equal(0, notices);
            Equal(true, levels.Volume == 0.5 && levels.Light == 0.5);

            // Del dedo a la cuerda, en las tres zonas.
            foreach (EdgeArea area in Enum.GetValues<EdgeArea>())
            {
                Hand hand = new Hand();
                hand.Settings.Right = EdgeControl.Line;
                hand.Settings.Area = area;
                controls.Apply(hand.Settings);
                pulls.Clear();
                hand.Stroke(120, 33, 120, 10).ForEach(controls.Handle);
                Equal("True", string.Join(" ", pulls));
                hand.Now += 1;
                hand.Stroke(120, 10, 120, 33).ForEach(controls.Handle);
                Equal("True False", string.Join(" ", pulls));
                hand.Now += 1;
                hand.Stroke(60, 33, 60, 5).ForEach(controls.Handle);        // por el centro no es para la cuerda
                Equal(2, pulls.Count);
                Equal(false, pointer.Held);
            }
        }

        /// <summary>Deja trabajar a las ventanas un rato.</summary>
        private static void Wait(double seconds)
        {
            System.Windows.Threading.DispatcherFrame frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
            timer.Tick += (s, e) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            System.Windows.Threading.Dispatcher.PushFrame(frame);
        }

        private static void PulledLineStays()
        {
            using SystemMessages messages = new SystemMessages();
            Clothesline line = new Clothesline();
            line.Hang(new Garment { Kind = GarmentKind.Note, Title = "nota", Text = "nota" }, null, null);
            FileKeeper keeper = new FileKeeper(Path.Combine(_folder, "tirar-movidos"), Path.Combine(_folder, "tirar-copias"));
            MainWindow window = new MainWindow(line, new ClipboardInbox(messages, () => false), messages, keeper, _folder) { IsCovered = () => true };
            window.OpenLine(false, false);
            Equal(false, window.IsLineOpen);                                // a pantalla completa no baja al acercar el puntero
            window.Pull(true);
            Wait(1.2);
            Equal(true, window.IsLineOpen && window.IsVisible);             // con el gesto sí, y se queda
            Equal(false, window.IsActive);                                  // sin quitarle el teclado a nadie
            window.Pull(true);
            Equal(true, window.IsLineOpen);
            window.Pull(false);
            Wait(0.8);
            Equal(false, window.IsLineOpen || window.IsVisible);
            window.Close();
        }

        /// <summary>Una mano sobre un panel de 120 × 75 mm, a cien fotogramas por segundo.</summary>
        private sealed class WholeHand
        {
            private static readonly (double X, double Y)[] Offsets = { (0, 0), (16, 5), (32, 3), (47, -6), (-14, -12) };
            public readonly StepReader Reader = new StepReader();
            private readonly List<StepEvent> _events = new List<StepEvent>();
            private double _now = 10;

            /// <param name="spread">Cuánto se separan al final, de 1 en adelante, o se juntan, de 1 hacia abajo.</param>
            /// <returns>Lo entendido: el gesto, «otra cosa» o «?».</returns>
            public string Move(int fingers, double time, double spread, bool palm, params (double X, double Y)[] route)
            {
                int frames = Math.Max(3, (int)(time * 100));
                for (int frame = 0; frame <= frames; frame++)
                {
                    double part = (double)frame / frames * (route.Length - 1), scale = 1 + (spread - 1) * frame / frames;
                    int leg = Math.Min((int)part, Math.Max(0, route.Length - 2)), next = Math.Min(leg + 1, route.Length - 1);
                    double x = route[leg].X + (route[next].X - route[leg].X) * (part - leg), y = route[leg].Y + (route[next].Y - route[leg].Y) * (part - leg);
                    // No se apoyan ni se levantan todos a la vez, y tiemblan un poco.
                    int down = Math.Min(fingers, Math.Min(1 + frame, 1 + frames - frame));
                    List<Finger> hand = new List<Finger>();
                    for (int i = 0; i < down; i++)
                        hand.Add(new Finger(i, x + 16 + (Offsets[i].X - 16) * scale + 0.15 * Math.Sin(_now * 90 + i), y + Offsets[i].Y * scale, palm && i == 0));
                    Feed(hand);
                }
                Feed(new List<Finger>());
                return Said();
            }

            public string Move(int fingers, double time, params (double X, double Y)[] route) => Move(fingers, time, 1, false, route);

            public void Feed(List<Finger> fingers)
            {
                _now += 0.01;
                _events.AddRange(Reader.Feed(fingers, _now));
            }

            public string Said()
            {
                string said = string.Join(" ", _events.Where(e => e.Kind != StepEventKind.Began)
                    .Select(e => e.Kind == StepEventKind.Step ? e.Step.ToString() : e.Kind == StepEventKind.Other ? "otra cosa" : e.Kind == StepEventKind.Scribble ? "garabato" : "?"));
                _events.Clear();
                return said;
            }

            public static (double, double)[] Circle(int sign) => Enumerable.Range(0, 25)
                .Select(i => (45 + 14 * Math.Cos(sign * i / 24.0 * 2 * Math.PI), 40 + 14 * Math.Sin(sign * i / 24.0 * 2 * Math.PI))).ToArray();
        }

        private static void StepsAreUnderstood()
        {
            WholeHand hand = new WholeHand();
            for (int fingers = 3; fingers <= 5; fingers++)
            {
                Equal(fingers + ":tap", hand.Move(fingers, 0.12, (40, 40)));
                Equal(fingers + ":hold", hand.Move(fingers, 0.9, (40, 40)));
                Equal(fingers + ":D", hand.Move(fingers, 0.3, (40, 60), (40, 25)));
                Equal(fingers + ":R", hand.Move(fingers, 0.3, (30, 40), (62, 44)));    // un poco torcido también vale
                Equal(fingers + ":DR", hand.Move(fingers, 0.6, (40, 62), (40, 30), (70, 30)));
                Equal(fingers + ":UD", hand.Move(fingers, 0.6, (40, 30), (40, 60), (40, 30)));
                Equal(fingers + ":ccw", hand.Move(fingers, 0.8, WholeHand.Circle(1)));
                Equal(fingers + ":cw", hand.Move(fingers, 0.8, WholeHand.Circle(-1)));
                Equal(fingers + ":spread", hand.Move(fingers, 0.5, 2.2, false, (40, 40)));
                Equal(fingers + ":pinch", hand.Move(fingers, 0.5, 0.3, false, (40, 40)));
            }
        }

        private static void NormalUseIsNoGesture()
        {
            WholeHand hand = new WholeHand();
            Equal("otra cosa", hand.Move(1, 0.12, (40, 40)));
            Equal("otra cosa", hand.Move(1, 0.5, (20, 20), (80, 60)));
            Equal("otra cosa", hand.Move(2, 0.4, (40, 60), (40, 20)));
            Equal("otra cosa", hand.Move(2, 1, WholeHand.Circle(1)));
            Equal("?", hand.Move(4, 0.12, 1, true, (40, 40)));              // con la palma apoyada
            Equal("?", hand.Move(3, 0.47, (40, 40)));                        // ni toque ni mantener
            Equal("?", hand.Move(3, 0.3, (20, 20), (50, 50)));               // en diagonal no está claro
            hand.Reader.IsBusy = () => true;
            Equal("?", hand.Move(4, 0.12, (40, 40)));                        // escribiendo o con un botón pulsado
            // Se dice enseguida, para no dejar esperando a un gesto ya hecho, y una sola vez.
            for (int i = 0; i < 14; i++) hand.Feed(new List<Finger> { new Finger(1, 40, 40) });
            Equal("otra cosa", hand.Said());
            for (int i = 0; i < 50; i++) hand.Feed(new List<Finger> { new Finger(1, 40, 40) });
            hand.Feed(new List<Finger>());
            Equal("", hand.Said());
        }

        private static void PairsNeedCare()
        {
            WholeHand hand = new WholeHand();
            hand.Reader.Fewest = 2;
            Equal("otra cosa", hand.Move(1, 0.12, (40, 40)));               // con uno, nunca
            Equal("otra cosa", hand.Move(1, 0.5, (20, 20), (80, 60)));
            Equal("2:tap", hand.Move(2, 0.12, (40, 40)));
            Equal("2:D", hand.Move(2, 0.3, (40, 60), (40, 25)));
            Equal("2:hold", hand.Move(2, 0.9, (40, 40)));
            Equal("2:ccw", hand.Move(2, 0.8, WholeHand.Circle(1)));
            Equal("2:DR", hand.Move(2, 0.6, (40, 62), (40, 30), (70, 30)));
            Equal("?", hand.Move(2, 2.5, (40, 60), (40, 20), (40, 60)));    // un desplazamiento largo no es un gesto
            // El puntero ya se estaba moviendo cuando se apoya el segundo.
            for (int i = 0; i < 20; i++) hand.Feed(new List<Finger> { new Finger(1, 40 + i, 40) });
            for (int i = 0; i < 20; i++) hand.Feed(new List<Finger> { new Finger(1, 60, 40 - i), new Finger(2, 75, 44 - i) });
            hand.Feed(new List<Finger>());
            Equal("otra cosa", hand.Said());
            Equal("4:tap", hand.Move(4, 0.12, (40, 40)));

            foreach (string everyday in new[] { "2:tap", "2:cw", "2:D", "2:D 2:D", "2:U 2:D 2:U", "2:pinch 2:spread", "2:DR 2:L" })
            {
                GestureRecorder recorder = new GestureRecorder();
                foreach (GestureStep step in GestureStep.Parse(everyday)) recorder.Add(step);
                Equal(GestureRecorder.Outcome.Everyday, recorder.Settle());
                Equal(GestureRecorder.Stage.First, recorder.Now);
                Equal(0, recorder.Steps.Length);
            }
            foreach (string good in new[] { "2:tap 2:tap", "2:tap 2:D", "2:hold 2:R", "2:cw 2:cw", "3:tap 2:D", "3:tap", "4:D" }) Equal(false, StepReader.IsEveryday(GestureStep.Parse(good)));
        }

        private static void SymbolsAreDrawn()
        {
            foreach (string symbol in Symbols.All)
            {
                DrawingFinger finger = new DrawingFinger(40);
                int good = 0;
                for (int i = 0; i < 60; i++)
                {
                    finger.Draw(symbol);
                    string said = finger.Said();
                    if (said == symbol) good++;
                    else Equal("", said);    // nunca se toma uno por otro
                }
                if (good < 56) throw new Exception(symbol + ": " + good + " de 60");
            }
            Equal(7, Symbols.All.Select(Symbols.Sign).Distinct().Count());
        }

        private static void PointerDrawsNothing()
        {
            foreach (DrawingFinger.Habit habit in Enum.GetValues<DrawingFinger.Habit>())
            {
                DrawingFinger finger = new DrawingFinger(90);
                int loose = 0;
                for (int i = 0; i < 300; i++)
                {
                    finger.Live(habit);
                    if (finger.Said().Length > 0) loose++;
                }
                if (loose > 2) throw new Exception(habit + ": " + loose + " de 300");
            }
        }

        private static void DrawingsNeedCare()
        {
            (double, double)[] square = { (40, 20), (80, 20), (80, 60), (40, 60), (40, 20) };
            string Read(IEnumerable<(double, double)> path, double time, int fewest = 1, Func<bool> busy = null)
            {
                DrawingFinger finger = new DrawingFinger(1);
                finger.Reader.Fewest = fewest;
                if (busy != null) finger.Reader.IsBusy = busy;
                finger.Follow(path.ToList(), time);
                return finger.Said();
            }
            Equal("square", Read(square, 1));
            Equal("", Read(square, 3.5));                                                   // demasiado despacio
            Equal("", Read(square.Select(p => (p.Item1 / 4, p.Item2 / 4)), 1));             // demasiado pequeño
            Equal("", Read(square.Take(4), 1));                                             // sin cerrar
            Equal("", Read(square, 1, 2));                                                  // si no hay ninguno grabado, no se mira
            int calls = 0;
            Equal("", Read(square, 1, 1, () => ++calls == 20));                             // con el botón pulsado a medias se está arrastrando

            // La segunda raya de una cruz ha de llegar enseguida, y cruzarse por el medio.
            string Cross(double wait, (double, double) from, (double, double) to)
            {
                DrawingFinger finger = new DrawingFinger(2);
                finger.Follow(new[] { (40.0, 40.0), (80.0, 40.0) }, 0.25);
                finger.Rest(wait);
                finger.Follow(new[] { from, to }, 0.25);
                return finger.Said();
            }
            Equal("cross", Cross(0.2, (60, 60), (60, 20)));
            Equal("", Cross(0.8, (60, 60), (60, 20)));
            Equal("", Cross(0.2, (80, 60), (80, 20)));                                      // una esquina no es una cruz
            Equal("", Cross(0.2, (40, 42), (80, 42)));                                      // dos pasadas del puntero

            // Mover el puntero no hace esperar a un gesto ya hecho, y un garabato se dice para poder explicarlo.
            WholeHand hand = new WholeHand();
            hand.Reader.Fewest = 1;
            for (int i = 0; i < 14; i++) hand.Feed(new List<Finger> { new Finger(1, 40 + i, 40) });
            Equal("otra cosa", hand.Said());
            for (int i = 0; i < 120; i++) hand.Feed(new List<Finger> { new Finger(1, 50 + 15 * Math.Cos(i / 30.0 * Math.PI), 40 + 15 * Math.Sin(i / 30.0 * Math.PI)) });
            hand.Feed(new List<Finger>());
            Equal("garabato", hand.Said());

            GestureStep[] Steps(string codes) => GestureStep.Parse(codes);
            Equal(7, Steps("1:infinity 1:cross 1:x 1:triangle 1:square 1:star 1:heart").Length);
            foreach (string bad in new[] { "1:tap", "1:D", "2:star", "0:tap" }) Equal(0, Steps(bad).Length);
            Equal("1 dedo: ∞", GestureStep.TitleOf(Steps("1:infinity")));
            Equal(false, StepReader.IsEveryday(Steps("1:star")));
            Equal(false, SystemGestures.Clash(Steps("1:star"), name => 1));
            Equal("3 3 2 1", string.Join(" ", new[] { "", "5:tap 5:tap", "3:tap 2:D", "1:x" }.Select(g => StepReader.FewestFor(new[] { Steps("5:tap"), Steps(g) }))));
            GestureRecorder recorder = new GestureRecorder();
            foreach (GestureStep step in Steps("4:tap 1:star")) recorder.Add(step);
            Equal("1:star", string.Join(" ", recorder.Attempt));
            recorder.Add(Steps("3:tap")[0]);
            Equal("3:tap", string.Join(" ", recorder.Attempt));
        }

        private sealed class FakeBin : RecycleBin
        {
            public long Items = 3;
            public int Asked, Emptied;
            public bool Answer, Broken;
            public override long Count() => Broken ? throw new InvalidOperationException() : Items;
            public override void Empty() => Emptied++;
            public override bool Confirm(long count)
            {
                Asked++;
                return Answer;
            }
        }

        /// <summary>Lo que se borra de la papelera no vuelve: sin un sí, no se toca.</summary>
        private static void BinAsksFirst()
        {
            SynchronizationContext before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            FakeBin bin = new FakeBin();
            List<string> notices = new List<string>();
            using (GestureRunner runner = new GestureRunner { Bin = bin })
            {
                runner.Noticed += (notice, seconds) => notices.Add(notice.Text);
                string Go()
                {
                    notices.Clear();
                    for (int i = 0; i < 2; i++) runner.Run(new CustomGesture { Steps = "1:x", Action = "EmptyBin" });    // repetido enseguida, no pregunta dos veces
                    Wait(0.4);
                    return bin.Asked + " " + bin.Emptied + " " + string.Join("|", notices);
                }
                Equal("1 0 ", Go());                                    // ha dicho que no
                bin.Answer = true;
                Equal("2 1 Vaciando la papelera…|Papelera vacía", Go());
                bin.Items = 0;
                Equal("2 1 La papelera ya está vacía", Go());           // no hay nada que preguntar
                bin.Broken = true;
                Equal("2 1 Windows no ha dejado hacerlo", Go());
            }
            SynchronizationContext.SetSynchronizationContext(before);

            // Con la de verdad, solo en la máquina de GitHub.
            if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true") return;
            string file = Path.Combine(Path.GetTempPath(), "corda-" + Guid.NewGuid() + ".txt");
            File.WriteAllText(file, "prueba");
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(file, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            RecycleBin real = new RecycleBin();
            Equal(true, real.Count() > 0);
            real.Empty();
            Equal(0L, real.Count());
        }

        private static void GesturesChainAndSurvive()
        {
            GestureStep tap = GestureStep.Parse("4:tap")[0], down = GestureStep.Parse("3:D")[0], hold = GestureStep.Parse("5:hold")[0];
            string Codes(params int[] codes) => string.Join(" ", codes);
            GestureChain chain = new GestureChain();
            chain.Use(new[] { "4:tap", "4:tap 4:tap", "4:tap 3:D", "5:hold 3:D" }.Select(GestureStep.Parse));
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));       // podría ser el doble
            Equal(0, chain.Settle());
            Equal(GestureChain.None, chain.Settle());
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));
            Equal(Codes(1), Codes(chain.Add(tap).ToArray()));                       // nada más largo: no hay que esperar
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));
            Equal(Codes(2), Codes(chain.Add(down).ToArray()));
            Equal(Codes(GestureChain.None), Codes(chain.Add(down).ToArray()));
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(hold).ToArray()));
            Equal(GestureChain.None, chain.Settle());       // a medias no es nada
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(hold).ToArray()));
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));       // lo de antes no encajaba, pero esto empieza otro
            Equal(Codes(2), Codes(chain.Add(down).ToArray()));

            // Uno ya completo no se pierde porque detrás venga otra cosa.
            chain.Use(new[] { "4:tap", "4:tap 4:tap", "3:D" }.Select(GestureStep.Parse));
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));
            Equal(Codes(0, GestureChain.None), Codes(chain.Add(hold).ToArray()));
            Equal(Codes(GestureChain.Wait), Codes(chain.Add(tap).ToArray()));
            Equal(Codes(0, 2), Codes(chain.Add(down).ToArray()));

            GestureRecorder recorder = new GestureRecorder();
            Equal(GestureRecorder.Outcome.Nothing, recorder.Settle());
            recorder.Add(tap);
            recorder.Add(down);
            Equal(GestureRecorder.Outcome.Heard, recorder.Settle());
            recorder.Add(tap);
            Equal(GestureRecorder.Outcome.Different, recorder.Settle());
            Equal(GestureRecorder.Stage.First, recorder.Now);
            for (int i = 0; i < 2; i++) { recorder.Add(tap); recorder.Add(down); recorder.Settle(); }
            Equal(GestureRecorder.Stage.Done, recorder.Now);
            Equal("4:tap 3:D", string.Join(" ", recorder.Steps));

            foreach (string bad in new[] { null, "", "1:tap", "6:tap", "3:", "3:DX", "3", "4:tap 9:D" }) Equal(0, GestureStep.Parse(bad).Length);

            Storage storage = new Storage(Path.Combine(_folder, "gestos"));
            Settings settings = storage.LoadSettings();
            CustomGesture.Save(settings.Gestures, new CustomGesture { Steps = "4:tap 4:tap", Action = "ShowDesktop" });
            CustomGesture.Save(settings.Gestures, new CustomGesture { Steps = "5:DR", Action = "OpenWeb", Detail = "https://example.com/", Enabled = false });
            CustomGesture.Save(settings.Gestures, new CustomGesture { Steps = "5:tap", Action = "Volar" });
            storage.SaveSettings(settings);
            List<CustomGesture> back = storage.LoadSettings().Gestures;
            Equal(3, back.Count);
            Equal("True,True,False", string.Join(",", back.Select(g => g.IsKnown())));   // lo de otra versión no estropea el resto
            Equal("Abrir https://example.com/", back[1].Summary());
            Equal(false, back[1].Enabled);
            // El mismo gesto no puede hacer dos cosas.
            CustomGesture.Save(back, new CustomGesture { Steps = "4:tap 4:tap", Action = "Wifi" });
            Equal("OpenWeb,Volar,Wifi", string.Join(",", back.Select(g => g.Action)));
        }

        private static void WarnsAboutWindowsGestures()
        {
            bool Clash(string steps, int? setting) => SystemGestures.Clash(GestureStep.Parse(steps), _ => setting);
            Equal(true, Clash("3:tap", null));
            Equal(true, Clash("5:tap 4:D", 1));
            Equal(false, Clash("3:tap 4:D", 0));
            Equal(false, Clash("5:tap 5:DR 5:cw", null));
            Equal(false, Clash("3:hold", null));
            Equal(true, Clash("2:tap 2:tap", null));        // el clic derecho
            Equal(true, Clash("2:hold 2:D", 0));            // desplaza
            Equal(false, Clash("2:tap 2:hold", 0));
        }

        private static void ActionsAreComplete()
        {
            List<GestureAction> listed = GestureActions.Groups().SelectMany(g => g.Actions).ToList();
            Equal(Enum.GetValues<GestureAction>().Length, listed.Distinct().Count());
            Equal(listed.Count, listed.Distinct().Count());
            Equal(true, listed.Count > 20);
            Equal(listed.Count, listed.Select(GestureActions.Title).Distinct().Count());
            Equal("https://example.com/a", GestureActions.WebAddress(" example.com/a "));
            Equal("http://localhost:8080/", GestureActions.WebAddress("http://localhost:8080"));
            foreach (string bad in new[] { null, "", "hola", "file:///c:/a.exe", "javascript:alert(1)", "dos palabras.com" }) Equal(null, GestureActions.WebAddress(bad));
            Equal("#FF8000", GestureRunner.Hex(0x000080FF));
            Equal("17,16,83", string.Join(",", GestureRunner.Keys("17,16,83")));
            Equal("{0.0.0}.{abc}", GestureRunner.ShortId(@"\\?\SWD#MMDEVAPI#{0.0.0}.{abc}#{e6327cad}"));
        }

        private static void GestureWindowRecords()
        {
            // Como en la aplicación: lo que se espera termina en el hilo de las ventanas.
            SynchronizationContext before = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
            List<bool> listening = new List<bool>();
            CustomGesture saved = null;
            GestureWindow window = new GestureWindow(null, new List<CustomGesture>());
            window.Listening += listening.Add;
            window.Saved += g => saved = g;
            window.Show();
            void DoIt()
            {
                for (int i = 0; i < 2; i++)
                {
                    window.Handle(new StepEvent(StepEventKind.Began));
                    window.HandleFingers(new List<Finger> { new Finger(1, 40, 40), new Finger(2, 60, 42), new Finger(3, 80, 40) }, 120, 75);
                    window.HandleFingers(new List<Finger> { new Finger(1, 45, 30), new Finger(2, 65, 32), new Finger(3, 85, 30) }, 120, 75);
                    window.Handle(new StepEvent(StepEventKind.Step, new GestureStep(5, GestureStep.Tap)));
                }
                Wait(GestureRecorder.Pause + 0.4);
            }
            DoIt();
            Equal(GestureRecorder.Stage.Again, window.Recorder.Now);
            DoIt();
            Equal(GestureRecorder.Stage.Done, window.Recorder.Now);
            Equal("True,False", string.Join(",", listening));    // grabado, deja de escuchar
            Equal(false, window.CanSave);                          // falta elegir qué hace
            window.Choose(GestureAction.OpenWeb);
            Equal(false, window.CanSave);                          // falta la dirección
            window.Choose(GestureAction.PressKeys);
            Equal(false, window.CanSave);
            window.Choose(GestureAction.OpenApp);
            Wait(0.3);
            Equal(false, window.CanSave);
            window.Choose(GestureAction.Timer);
            Equal(true, window.CanSave);
            window.Save();
            Equal("5:tap 5:tap", saved.Steps);
            Equal("Timer", saved.Action);
            Equal("5", saved.Detail);
            Equal(false, window.IsVisible);

            // Al volver a abrirlo está todo como se dejó.
            window = new GestureWindow(new CustomGesture { Id = saved.Id, Steps = "5:tap", Action = "PressKeys", Detail = "91,16,83", DetailName = "Win + Mayús + S" }, new List<CustomGesture> { saved });
            window.Saved += g => saved = g;
            window.Show();
            Wait(0.1);
            Equal(true, window.CanSave);
            window.Save();
            Equal("91,16,83 Win + Mayús + S", saved.Detail + " " + saved.DetailName);
            SynchronizationContext.SetSynchronizationContext(before);
        }

        private static void GestureMenuWorks()
        {
            List<CustomGesture> gestures = new List<CustomGesture>
            {
                new CustomGesture { Steps = "5:tap", Action = "Wifi" }, new CustomGesture { Steps = "5:D", Action = "Volar" }, new CustomGesture { Steps = "4:tap", Action = "DarkMode" }
            };
            int changes = 0;
            List<CustomGesture> edited = new List<CustomGesture>();
            GestureMenu menu = new GestureMenu(gestures, () => changes++, edited.Add);
            using (System.Windows.Forms.ToolStripMenuItem holder = new System.Windows.Forms.ToolStripMenuItem())
            {
                List<System.Windows.Forms.ToolStripMenuItem> Items(System.Windows.Forms.ToolStripMenuItem of) => of.DropDownItems.OfType<System.Windows.Forms.ToolStripMenuItem>().ToList();
                menu.Fill(holder, false);
                Equal(3, Items(holder).Count);                     // grabar y los dos que se entienden
                Items(holder)[0].PerformClick();
                Items(Items(holder)[1])[1].PerformClick();
                Equal(true, edited.Count == 2 && edited[0] == null && edited[1] == gestures[0]);
                Items(Items(holder)[1])[0].PerformClick();
                Equal(false, gestures[0].Enabled);
                Items(Items(holder)[1])[2].PerformClick();
                Equal("Volar,DarkMode", string.Join(",", gestures.Select(g => g.Action)));
                Equal(2, changes);
                gestures.Clear();
                menu.Fill(holder, false);
                Equal(false, holder.Enabled);
            }
        }

        /// <summary>Las que se pueden probar sin dejar el equipo de otra manera.</summary>
        private static void ActionsRun()
        {
            List<string> notices = new List<string>();
            List<GestureAction> forLine = new List<GestureAction>();
            using (GestureRunner runner = new GestureRunner())
            {
                runner.Noticed += (notice, seconds) => notices.Add(notice.Text);
                runner.LineRequested += forLine.Add;
                string Do(GestureAction action, string detail = null, string name = null)
                {
                    notices.Clear();
                    runner.Run(new CustomGesture { Steps = "5:tap", Action = action.ToString(), Detail = detail, DetailName = name });
                    return string.Join("|", notices);
                }
                Equal(true, Do(GestureAction.TimeAndBattery).Length > 3);
                Equal("El equipo no se dormirá. Repite el gesto para quitarlo.", Do(GestureAction.KeepAwake));
                Equal("El equipo ya puede dormirse", Do(GestureAction.KeepAwake));
                Equal("10 minutos", Do(GestureAction.Timer, "10"));
                Equal("Temporizador quitado", Do(GestureAction.Timer, "10"));
                Equal("Ya no está: informe.pdf", Do(GestureAction.OpenItem, @"Z:\no\informe.pdf", "informe.pdf"));
                Equal(1, notices.Count);
                Do(GestureAction.NewNote);
                Equal(GestureAction.NewNote, forLine.Single());

                System.Windows.Forms.DataObject rich = new System.Windows.Forms.DataObject();
                rich.SetData(System.Windows.Forms.DataFormats.Rtf, @"{\rtf1 \b hola}");
                rich.SetText("hola");
                System.Windows.Forms.Clipboard.SetDataObject(rich, true, 5, 60);
                Equal("Sin formato, listo para pegar", Do(GestureAction.PlainText));
                Equal(false, System.Windows.Forms.Clipboard.ContainsText(System.Windows.Forms.TextDataFormat.Rtf));
                Equal("hola", System.Windows.Forms.Clipboard.GetText());
                Equal(true, Regex.IsMatch(Do(GestureAction.CopyColor), "^#[0-9A-F]{6}  copiado$"));

                object Light() => Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) ?? 1;
                object before = Light();
                Do(GestureAction.DarkMode);
                Equal(false, before.Equals(Light()));
                Do(GestureAction.DarkMode);
                Equal(before, Light());
            }
            Task<List<(string Name, string Id)>> apps = GestureRunner.InstalledApps();
            Equal(true, apps.Wait(30000));
            Equal(true, apps.Result.Count > 5 && apps.Result.All(a => a.Name.Length > 0 && a.Id.Length > 0));
        }

        private static void EdgeMenuWorks()
        {
            try
            {
                foreach (string language in new[] { "es", "ca", "en" })
                {
                    Texts.Use(language);
                    EdgeSettings settings = new EdgeSettings();
                    int changes = 0;
                    EdgeMenu menu = new EdgeMenu(settings, () => changes++);
                    using (System.Windows.Forms.ToolStripMenuItem holder = new System.Windows.Forms.ToolStripMenuItem())
                    {
                        menu.Fill(holder, false);
                        Equal(false, holder.Enabled);
                        menu.Fill(holder, true);
                        Equal(true, holder.Enabled);
                        int pressed = 0;
                        void Press(System.Windows.Forms.ToolStripItemCollection items)
                        {
                            foreach (System.Windows.Forms.ToolStripMenuItem item in items.OfType<System.Windows.Forms.ToolStripMenuItem>().ToList())
                            {
                                Equal(true, item.Text.Length > 0);
                                if (item.HasDropDownItems) { Press(item.DropDownItems); continue; }
                                item.PerformClick();
                                pressed++;
                            }
                        }
                        Press(holder.DropDownItems);
                        Equal(pressed, changes);
                        Equal(true, pressed > 60);
                    }
                    // En cada lista queda elegida la última, y elegir algo los ha encendido.
                    Equal(true, settings.Enabled && settings.Fine && settings.NeedsKey && !settings.HoldsPointer);
                    Equal(EdgeControl.Line, settings.Right);
                    Equal(EdgeControl.Tracks, settings.Top);                // la cuerda solo se ofrece en los lados
                    Equal(EdgeAction.Lock, settings.BottomTap);
                    Equal(EdgeArea.Half, settings.Area);
                }
            }
            finally
            {
                Texts.Use("es");
            }
        }

        private static void LevelIsDrawn()
        {
            foreach (LevelNotice notice in new[] { new LevelNotice(EdgeControls.Loud, "62 %", 0.62), new LevelNotice(EdgeControls.Silent, "Silencio", 0), new LevelNotice(EdgeControls.Dim, "Esta pantalla no se deja regular") })
            {
                DrawingVisual plate = new DrawingVisual();
                PinVisual pin = new PinVisual();
                LevelPanel.Draw(plate, pin, notice, 1);
                Equal(true, plate.ContentBounds.Width > 280 && plate.ContentBounds.Width < 330);
                Equal(notice.Level != null, !pin.Front.ContentBounds.IsEmpty);
            }
        }

        // ---------------------------------------------------------------- archivos

        private static (FileKeeper keeper, string home, string moved, string copies) Files()
        {
            string root = Path.Combine(_folder, Guid.NewGuid().ToString("N"));
            string home = Path.Combine(root, "casa"), moved = Path.Combine(root, "Corda"), copies = Path.Combine(root, "copias");
            Directory.CreateDirectory(home);
            return (new FileKeeper(moved, copies), home, moved, copies);
        }

        private static string NewFile(string folder, string name, string text)
        {
            string path = Path.Combine(folder, name);
            File.WriteAllText(path, text);
            return path;
        }

        private static Garment Moved(FileKeeper keeper, params string[] paths)
        {
            Garment garment = Garment.ForFiles(paths);
            garment.Files = keeper.Move(paths).ToArray();
            garment.MovedFrom = paths;
            return garment;
        }

        private static void FormerNameKeepsEverything()
        {
            string root = Path.Combine(_folder, "nombre");
            string oldData = Path.Combine(root, "datos", "Cuerda"), data = Path.Combine(root, "datos", "Corda");
            string oldMoved = Path.Combine(root, "documentos", "Cuerda"), moved = Path.Combine(root, "documentos", "Corda");
            string home = Path.Combine(root, "casa");
            Directory.CreateDirectory(home);
            Storage before = new Storage(oldData);
            FileKeeper keeper = new FileKeeper(oldMoved, before.CopiesFolder);
            string original = NewFile(home, "original.txt", "uno"), copied = NewFile(home, "copiado.txt", "dos"), linked = NewFile(home, "enlazado.txt", "tres");
            Garment mine = Moved(keeper, original);
            Garment copy = Garment.ForFiles(new[] { copied });
            copy.Files = keeper.Copy(new[] { copied }).ToArray();
            copy.FilesAreCopies = true;
            Garment link = Garment.ForFiles(new[] { linked });
            before.SaveKept(new[] { mine, copy, link });
            before.SaveSettings(new Settings { HangPictures = false });

            for (int start = 0; start < 2; start++)   // la segunda vez ya no hay nada que mudar
            {
                FormerName former = new FormerName();
                Equal(data, former.Adopt(oldData, data));
                Equal(moved, former.Adopt(oldMoved, moved));
                Storage now = new Storage(data, former.Current);
                List<Garment> kept = now.LoadKept();
                Equal(3, kept.Count);
                Equal(Path.Combine(moved, "original.txt"), kept[0].Files[0]);
                Equal("uno", File.ReadAllText(kept[0].Files[0]));
                Equal(true, kept[1].Files[0].StartsWith(now.CopiesFolder));
                Equal("dos", File.ReadAllText(kept[1].Files[0]));
                Equal(linked, kept[2].Files[0]);
                Equal(false, now.LoadSettings().HangPictures);
                Equal(false, Directory.Exists(oldData) || Directory.Exists(oldMoved));
                if (start == 0) continue;
                Equal(true, new FileKeeper(moved, now.CopiesFolder).Return(kept[0]));
                Equal("uno", File.ReadAllText(original));
            }

            // Si ya hay una carpeta con el nombre nuevo, no se mezclan: lo de antes sigue donde estaba.
            Directory.CreateDirectory(oldMoved);
            string stays = NewFile(oldMoved, "sigue.txt", "cuatro");
            FormerName twice = new FormerName();
            Equal(moved, twice.Adopt(oldMoved, moved));
            Equal(stays, twice.Current(stays));
        }

        private static void MoveAndReturn()
        {
            (FileKeeper keeper, string home, string moved, _) = Files();
            string file = NewFile(home, "Informe año.txt", "uno");
            string folder = Path.Combine(home, "Fotos");
            Directory.CreateDirectory(Path.Combine(folder, "dentro"));
            NewFile(Path.Combine(folder, "dentro"), "a.txt", "dos");

            Garment garment = Moved(keeper, file, folder);
            Equal("Informe año.txt y 1 más", garment.Title);
            Equal(false, File.Exists(file) || Directory.Exists(folder));
            Equal("uno", File.ReadAllText(Path.Combine(moved, "Informe año.txt")));
            Equal("dos", File.ReadAllText(Path.Combine(moved, "Fotos", "dentro", "a.txt")));
            Equal(true, garment.HasFile);

            Equal(true, keeper.Return(garment));
            Equal("uno", File.ReadAllText(file));
            Equal("dos", File.ReadAllText(Path.Combine(folder, "dentro", "a.txt")));
            Equal(0, Directory.GetFileSystemEntries(moved).Length);
            Equal(true, keeper.Return(garment));                            // devolver dos veces no hace nada
            Equal(file, garment.Files[0]);

            keeper.Retake(garment);
            Equal(false, File.Exists(file));
            Equal("uno", File.ReadAllText(garment.Files[0]));
            Equal(true, keeper.Return(garment));
            Equal("uno", File.ReadAllText(file));
        }

        private static void MoveNeverOverwrites()
        {
            (FileKeeper keeper, string home, string moved, string copies) = Files();
            Directory.CreateDirectory(moved);
            NewFile(moved, "a.txt", "de antes");
            string file = NewFile(home, "a.txt", "mío");
            Garment garment = Moved(keeper, file);
            Equal("de antes", File.ReadAllText(Path.Combine(moved, "a.txt")));
            Equal("mío", File.ReadAllText(Path.Combine(moved, "a (2).txt")));

            NewFile(home, "a.txt", "otro que ha ocupado su sitio");
            Equal(true, keeper.Return(garment));
            Equal("otro que ha ocupado su sitio", File.ReadAllText(file));
            Equal("mío", File.ReadAllText(Path.Combine(home, "a (2).txt")));

            // Si el segundo falla, el primero vuelve a su sitio.
            string good = NewFile(home, "bueno.txt", "bueno");
            string busy = NewFile(home, "ocupado.txt", "ocupado");
            using (new FileStream(busy, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                bool failed = false;
                try { keeper.Move(new[] { good, Path.Combine(home, "no existe.txt") }); }
                catch { failed = true; }
                Equal(true, failed);
                Equal("bueno", File.ReadAllText(good));
            }
            Equal("ocupado", File.ReadAllText(busy));

            // Sin carpeta a la que volver, el original se queda a salvo en la de Corda.
            string gone = Path.Combine(home, "se va");
            Directory.CreateDirectory(gone);
            Garment orphan = Moved(keeper, NewFile(gone, "b.txt", "huérfano"));
            Directory.Delete(gone);
            Equal(false, keeper.Return(orphan));
            Equal("huérfano", File.ReadAllText(orphan.Files[0]));

            Equal(false, keeper.CanMoveOrCopy(@"C:\"));
            Equal(false, keeper.CanMoveOrCopy(Path.GetDirectoryName(moved)));
            Equal(false, keeper.CanMoveOrCopy(copies));
            Equal(false, keeper.CanMove(orphan.Files[0]));
            Equal(true, keeper.CanMove(file));
        }

        private static void CopyKeepsOriginal()
        {
            (FileKeeper keeper, string home, _, string copies) = Files();
            string file = NewFile(home, "a.txt", "uno");
            string folder = Path.Combine(home, "carpeta");
            Directory.CreateDirectory(folder);
            NewFile(folder, "b.txt", "dos");
            List<string> made = keeper.Copy(new[] { file, folder });
            Equal("a.txt", Path.GetFileName(made[0]));
            Equal("uno", File.ReadAllText(made[0]));
            Equal("dos", File.ReadAllText(Path.Combine(made[1], "b.txt")));
            Equal("uno", File.ReadAllText(file));
            Equal("dos", File.ReadAllText(Path.Combine(folder, "b.txt")));

            // Lo antiguo que ya no cuelga va a la papelera. Solo en GitHub, para no llenar la de nadie.
            string forgotten = keeper.Copy(new[] { file })[0];
            string recent = keeper.Copy(new[] { file })[0];
            Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(made[0]), DateTime.UtcNow.AddDays(-9));
            bool everything = Environment.GetEnvironmentVariable("CI") != null;
            if (everything) Directory.SetLastWriteTimeUtc(Path.GetDirectoryName(forgotten), DateTime.UtcNow.AddDays(-9));
            keeper.CleanCopies(made);
            Equal(true, File.Exists(made[0]) && File.Exists(recent));
            Equal(!everything, File.Exists(forgotten));
        }

        private static void FilesSurvive()
        {
            string folder = Path.Combine(_folder, "datos con archivos");
            Storage storage = new Storage(folder);
            Clothesline line = new Clothesline();
            Garment moved = Garment.ForFiles(new[] { @"D:\sin conectar\a.txt" });
            moved.MovedFrom = new[] { @"C:\casa\a.txt" };
            Garment copy = Garment.ForFiles(new[] { @"C:\copias\b.txt" });
            copy.FilesAreCopies = true;
            foreach (Garment g in new[] { Garment.ForFiles(new[] { @"C:\solo enlace.txt" }), copy, moved }) line.Hang(g);
            storage.SaveKept(line.InOrder(""));
            List<Garment> kept = new Storage(folder).LoadKept();
            Equal("a.txt,b.txt,solo enlace.txt", string.Join(",", kept.ConvertAll(g => g.Title)));
            Equal(@"C:\casa\a.txt", kept[0].MovedFrom[0]);
            Equal(false, kept[0].Pinned || kept[0].FilesAreCopies);
            Equal(true, kept[1].FilesAreCopies && kept[1].MovedFrom == null);

            // Lo que guardó la versión 2.0, que solo recordaba lo fijado.
            File.WriteAllText(Path.Combine(folder, "fijadas.json"), "[{\"Kind\":1,\"Title\":\"t\",\"Text\":\"vieja\"}]");
            Equal(true, storage.LoadKept()[0].Pinned);
        }

        private static void VirtualFiles()
        {
            (FileKeeper keeper, _, _, string copies) = Files();
            byte[] big = new byte[200000];
            new Random(1).NextBytes(big);
            FakeSource source = new FakeSource(
                (@"..\..\malo:nombre?.txt", Encoding.UTF8.GetBytes("en memoria"), false),
                ("adjunto.bin", big, true),
                ("adjunto.bin", new byte[0], true));
            DroppedData dropped = DroppedData.Read(new DataObject((object)source), keeper);
            Equal(3, dropped.Files.Count);
            Equal(true, dropped.AlreadyCopied);
            Equal("nombre_.txt", Path.GetFileName(dropped.Files[0]));
            Equal(true, dropped.Files.TrueForAll(f => f.StartsWith(copies)));
            Equal("en memoria", File.ReadAllText(dropped.Files[0]));
            Equal(true, File.ReadAllBytes(dropped.Files[1]).SequenceEqual(big));
            Equal(0L, new FileInfo(dropped.Files[2]).Length);

            DataObject text = new DataObject();
            text.SetData(DataFormats.UnicodeText, " https://example.com ");
            dropped = DroppedData.Read(text, keeper);
            Equal(0, dropped.Files.Count);
            Equal(GarmentKind.Link, Intake.ForText(dropped.Text).Kind);

            Garment preview = DroppedData.Preview(new DataObject((object)source));
            Equal(GarmentKind.File, preview.Kind);
            Equal(3, preview.Files.Length);
            Equal(true, preview.Undecided);
            Equal(GarmentKind.Link, DroppedData.Preview(text).Kind);

            Equal("archivo", DroppedData.SafeName("..\\"));
            Equal(120, DroppedData.SafeName(new string('a', 300) + ".pdf").Length);
        }

        private static void CopiedFiles()
        {
            Setup s = new Setup(_folder);
            s.Intake.Files(new[] { @"C:\a.txt" });
            s.Intake.Files(new[] { @"C:\a.txt" });
            Equal(1, s.Line.InOrder("").Count);
            s.Intake.Text("a.txt");
            s.Intake.Files(new[] { @"C:\a.txt", @"C:\b.txt" });
            Equal(3, s.Line.InOrder("").Count);
            Equal(true, s.Line.Newest.Matches("b.txt"));
            s.Settings.HangFiles = false;
            s.Intake.Files(new[] { @"C:\c.txt" });
            Equal(3, s.Line.InOrder("").Count);
        }

        private static void FilePreviews()
        {
            string home = Path.Combine(_folder, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            FileLook Look(string path) => FileLook.ReadAsync(new[] { path }).Result;

            FileLook text = Look(NewFile(home, "notas.txt", "Lista de la compra\r\nPan"));
            Equal(FileShape.Page, text.Shape);
            Equal("Lista de la compra\nPan", text.PageText);
            string old = Path.Combine(home, "antiguo.txt");
            File.WriteAllBytes(old, Encoding.Latin1.GetBytes("Año y camión"));
            Equal("Año y camión", Look(old).PageText);

            string word = Path.Combine(home, "carta.docx");
            using (ZipArchive zip = ZipFile.Open(word, ZipArchiveMode.Create))
            using (StreamWriter writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open()))
                writer.Write("<w:document><w:body><w:p><w:r><w:t>Hola &amp; adiós</w:t></w:r></w:p><w:p><w:r><w:t>Fin</w:t></w:r></w:p></w:body></w:document>");
            Equal("Hola & adiós\nFin", Look(word).PageText);

            string pdf = Path.Combine(home, "hoja.pdf");
            File.WriteAllText(pdf, SmallPdf(), Encoding.Latin1);
            FileLook page = Look(pdf);
            Equal(FileShape.Page, page.Shape);
            Equal(true, page.Picture != null && page.Picture.PixelHeight > page.Picture.PixelWidth);

            // Un documento dañado se queda con su icono.
            Equal(FileShape.Sheet, Look(NewFile(home, "roto.pdf", "esto no es un pdf")).Shape);
            Equal(FileShape.Sheet, Look(NewFile(home, "roto.docx", "ni esto un word")).Shape);
            Equal(FileShape.Folder, Look(home).Shape);
            Equal(true, Look(Path.Combine(home, "no existe.txt")).Missing);

            // Lo vertical cuelga de una pinza, lo apaisado de dos, y todo cabe en su sitio.
            Garment garment = Garment.ForFiles(new[] { pdf });
            garment.Look = page;
            Equal(0.0, GarmentArt.PinOffset(garment));
            Equal(true, GarmentArt.Cloth(garment).Contains(FileArt.Sheet(garment)));
            string wide = Path.Combine(home, "foto.png");
            File.WriteAllBytes(wide, Pictures.EncodePng(Snip(0)));
            Garment photo = Garment.ForFiles(new[] { wide });
            photo.Look = Look(wide);
            Equal(FileShape.Photo, photo.Look.Shape);
            Equal(true, GarmentArt.PinOffset(photo) > 20);
            // La miniatura sale del original, y una foto que la cámara guardó girada se ve derecha.
            Equal(268, photo.Look.Picture.PixelWidth);
            string turned = Path.Combine(home, "girada.jpg");
            BitmapMetadata camera = new BitmapMetadata("jpg");
            camera.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
            JpegBitmapEncoder jpeg = new JpegBitmapEncoder();
            jpeg.Frames.Add(BitmapFrame.Create(Snip(0), null, camera, null));
            using (FileStream file = File.Create(turned)) jpeg.Save(file);
            FileLook upright = Look(turned);
            Equal(true, upright.Picture.PixelHeight > upright.Picture.PixelWidth);
            Equal(true, GarmentArt.Cloth(photo).Contains(FileArt.Sheet(photo)));
        }

        private static string SmallPdf()
        {
            string[] objects =
            {
                "<</Type/Catalog/Pages 2 0 R>>",
                "<</Type/Pages/Kids[3 0 R]/Count 1>>",
                "<</Type/Page/Parent 2 0 R/MediaBox[0 0 210 297]/Contents 4 0 R>>",
                "<</Length 21>>stream\n0 0 1 rg 9 9 99 99 re f\nendstream"
            };
            StringBuilder pdf = new StringBuilder("%PDF-1.4\n");
            string table = "0000000000 65535 f \n";
            for (int i = 0; i < objects.Length; i++)
            {
                table += pdf.Length.ToString("0000000000") + " 00000 n \n";
                pdf.Append(i + 1).Append(" 0 obj").Append(objects[i].Replace("21", "23")).Append("endobj\n");
            }
            int start = pdf.Length;
            return pdf + "xref\n0 5\n" + table + "trailer<</Size 5/Root 1 0 R>>\nstartxref\n" + start + "\n%%EOF";
        }

        private static void GuestOnTheLine()
        {
            Clothesline line = Filled(3);
            LineCanvas canvas = new LineCanvas { Width = 1500, Height = 216 };
            canvas.Measure(new Size(1500, 216));
            canvas.Arrange(new Rect(0, 0, 1500, 216));
            canvas.UpdateLayout();
            canvas.Show(line.InOrder(""));

            Garment preview = Garment.ForFiles(new[] { @"C:\a.txt" });
            Equal(true, canvas.Welcome(preview, 760));
            Equal(preview, canvas.Guest);
            Equal(false, canvas.Welcome(Garment.ForFiles(new[] { @"C:\b.txt" }), 200));    // de uno en uno
            canvas.Show(line.InOrder(""));                                                  // llega otra prenda mientras tanto
            Equal(preview, canvas.Guest);

            Garment real = Garment.ForFiles(new[] { @"C:\a.txt" });
            canvas.SettleGuest(real);
            line.Hang(real, line.InOrder("")[0], line.InOrder("")[1]);
            canvas.Show(line.InOrder(""));
            Equal(null, canvas.Guest);
            Equal("g2,a.txt,g1,g0", Titles(line));

            Equal(true, canvas.Welcome(preview, 100));
            canvas.DismissGuest();
            Equal(null, canvas.Guest);
            Equal(false, canvas.Carrying);
            Equal(true, canvas.Welcome(preview, 100));                                      // y se puede volver a arrastrar
        }

        private static void TranslationsAreComplete()
        {
            string code = "";
            foreach (string file in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "src"), "*.cs")) code += File.ReadAllText(file);
            HashSet<string> used = new HashSet<string>();
            foreach (Match m in Regex.Matches(code, "\\b(?:T|Item|Option)\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) used.Add(m.Groups[1].Value.Replace("\\n", "\n").Replace("\\\\", "\\"));
            Equal(true, used.Count > 60);
            foreach (Dictionary<string, string> language in new[] { Texts.InCatalan, Texts.InEnglish })
            {
                Equal("", string.Join(" | ", used.Where(t => !language.ContainsKey(t))));
                Equal("", string.Join(" | ", language.Keys.Where(t => !used.Contains(t))));
                foreach (KeyValuePair<string, string> pair in language)
                    foreach (string hole in new[] { "{0}", "{1}" }) Equal(pair.Key.Contains(hole), pair.Value.Contains(hole));
            }
            try
            {
                Texts.Use("ca");
                Equal("a.txt i 1 més", Garment.ForFiles(new[] { @"C:\a.txt", @"C:\b.txt" }).Title);
                Texts.Use("en");
                Equal("a.txt and 1 more", Garment.ForFiles(new[] { @"C:\a.txt", @"C:\b.txt" }).Title);
                Texts.Use("fr");
                Equal("Copy", Texts.T("Copiar"));
            }
            finally
            {
                Texts.Use("es");
            }
        }

        private static string ThisFile([CallerFilePath] string path = "") => path;

        private static void InstallerLanguage()
        {
            Storage storage = new Storage(Path.Combine(_folder, "idioma"));
            string note = Path.Combine(_folder, "idioma.txt");
            Settings settings = storage.LoadSettings();
            Equal(null, settings.Language);
            File.WriteAllText(note, "catalan");
            storage.TakeInstallerLanguage(settings, note);
            Equal("ca", storage.LoadSettings().Language);
            Equal(false, File.Exists(note));
            File.WriteAllText(note, "spanish");
            storage.TakeInstallerLanguage(settings, note);
            Equal("ca", settings.Language);
        }

        private static void LeavesAfterFiles()
        {
            string file = Path.Combine(_folder, "salida.txt");
            ProcessStartInfo again = new ProcessStartInfo(Environment.ProcessPath) { UseShellExecute = false };
            if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") again.ArgumentList.Add(typeof(Program).Assembly.Location);
            again.Environment["CORDA_SALIDA"] = file;
            using (Process process = Process.Start(again))
            {
                Equal(true, process.WaitForExit(20000));
                Equal(7, process.ExitCode);
            }
            Equal("entero", File.ReadAllText(file));
        }

        // ---------------------------------------------------------------- actualizaciones

        /// <summary>Contesta como GitHub, sin salir del equipo.</summary>
        private sealed class FakeGitHub : HttpMessageHandler
        {
            public string Answer;
            public byte[] File;

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            {
                HttpContent content = request.RequestUri.Host == "api.github.com" ? new StringContent(Answer) : new ByteArrayContent(File);
                return Task.FromResult(new HttpResponseMessage { Content = content });
            }
        }

        private const string Published = "https://github.com/mr-d0nuT/corda/releases/download/v9.0.0/CordaSetup.exe";

        private static string Answer(string tag, byte[] file, string address = Published, bool digest = true)
        {
            string hash = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
            return "{\"tag_name\":\"" + tag + "\",\"assets\":[{\"name\":\"otro.zip\",\"browser_download_url\":\"x\"},{\"name\":\"CordaSetup.exe\",\"size\":"
                + file.Length + ",\"digest\":" + (digest ? "\"sha256:" + hash + "\"" : "null") + ",\"browser_download_url\":\"" + address + "\"}]}";
        }

        private static void FindsUpdates()
        {
            byte[] file = { 1, 2, 3 };
            FakeGitHub network = new FakeGitHub();
            Updater updater = new Updater(Path.Combine(_folder, "act"), new Version(2, 2, 0, 0), network);
            Release Find(string answer) { network.Answer = answer; return Task.Run(updater.FindAsync).Result; }

            Equal(new Version(2, 10, 0), Find(Answer("v2.10.0", file)).Version);
            Equal(null, Find(Answer("v2.2.0", file)));
            Equal(null, Find(Answer("v2.1.9", file)));
            Equal(null, Find(Answer("nocturna", file)));
            Equal(null, Find(Answer("v9.0.0", file, digest: false)));
            Equal(new Version(9, 0, 0), Find(Answer("v9.0.0", file)).Version);
            Equal(null, Find(Answer("v9.0.0", file, Published.Replace("/corda/", "/cuerda-windows/"))));
            Equal(null, Find(Answer("v9.0.0", file, "https://github.com/otra-persona/corda/releases/download/v9.0.0/CordaSetup.exe")));
            Equal(null, Find("{\"tag_name\":\"v9.0.0\",\"assets\":[]}"));
            Equal(true, Updater.Command("x.exe", true).ArgumentList.Contains("/MERGETASKS=startup"));
            Equal(true, Updater.Command("x.exe", false).ArgumentList.Contains("/MERGETASKS=!startup"));
        }

        private static void DownloadIsVerified()
        {
            string folder = Path.Combine(_folder, "descargas");
            byte[] file = new byte[300000];
            new Random(2).NextBytes(file);
            FakeGitHub network = new FakeGitHub { File = file };
            Updater updater = new Updater(folder, new Version(2, 2, 0), network);
            Release release = Updater.Read(Answer("v9.0.0", file));
            string Download() => Task.Run(() => updater.DownloadAsync(release, null, CancellationToken.None)).Result;

            Equal(true, File.ReadAllBytes(Download()).SequenceEqual(file));
            updater.Clean();
            Equal(0, Directory.GetFiles(folder).Length);

            byte[] tampered = (byte[])file.Clone();
            tampered[150000] ^= 1;
            foreach (byte[] wrong in new[] { tampered, file.Take(1000).ToArray(), file.Concat(file).ToArray() })
            {
                network.File = wrong;
                bool rejected = false;
                try { Download(); }
                catch { rejected = true; }
                Equal(true, rejected);
                Equal(0, Directory.GetFiles(folder).Length);
            }
        }

        /// <summary>Un programa que ofrece archivos sin tenerlos en el disco, como el correo.</summary>
        private sealed class FakeSource : ComDataObject
        {
            private readonly (string Name, byte[] Data, bool Stream)[] _files;
            private static readonly short Descriptor = unchecked((short)DataFormats.GetDataFormat("FileGroupDescriptorW").Id);
            private static readonly short Contents = unchecked((short)DataFormats.GetDataFormat("FileContents").Id);

            public FakeSource(params (string, byte[], bool)[] files) => _files = files;

            public void GetData(ref FORMATETC format, out STGMEDIUM medium)
            {
                medium = default;
                if (format.cfFormat == Descriptor)
                {
                    byte[] bytes = new byte[4 + _files.Length * 592];
                    BitConverter.GetBytes(_files.Length).CopyTo(bytes, 0);
                    for (int i = 0; i < _files.Length; i++)
                    {
                        BitConverter.GetBytes(0x40).CopyTo(bytes, 4 + i * 592);
                        BitConverter.GetBytes(_files[i].Data.Length).CopyTo(bytes, 4 + i * 592 + 68);
                        Encoding.Unicode.GetBytes(_files[i].Name).CopyTo(bytes, 4 + i * 592 + 72);
                    }
                    medium.tymed = TYMED.TYMED_HGLOBAL;
                    medium.unionmember = Global(bytes);
                    return;
                }
                (_, byte[] data, bool stream) = _files[format.lindex];
                medium.tymed = stream ? TYMED.TYMED_ISTREAM : TYMED.TYMED_HGLOBAL;
                medium.unionmember = Global(data);
                if (!stream) return;
                CreateStreamOnHGlobal(medium.unionmember, true, out IStream result);
                result.SetSize(data.Length);
                result.Seek(0, 2, IntPtr.Zero);
                medium.unionmember = Marshal.GetComInterfaceForObject(result, typeof(IStream));
            }

            private static IntPtr Global(byte[] bytes)
            {
                IntPtr handle = GlobalAlloc(0x2, (UIntPtr)(uint)Math.Max(1, bytes.Length));
                Marshal.Copy(bytes, 0, GlobalLock(handle), bytes.Length);
                GlobalUnlock(handle);
                return handle;
            }

            public int QueryGetData(ref FORMATETC format) => format.cfFormat == Descriptor || format.cfFormat == Contents ? 0 : 1;
            public void GetDataHere(ref FORMATETC format, ref STGMEDIUM medium) => throw new NotImplementedException();
            public int GetCanonicalFormatEtc(ref FORMATETC formatIn, out FORMATETC formatOut) { formatOut = default; return 1; }
            public void SetData(ref FORMATETC formatIn, ref STGMEDIUM medium, bool release) => throw new NotImplementedException();
            public IEnumFORMATETC EnumFormatEtc(DATADIR direction) => throw new NotImplementedException();
            public int DAdvise(ref FORMATETC format, ADVF advf, IAdviseSink sink, out int connection) { connection = 0; return 1; }
            public void DUnadvise(int connection) { }
            public int EnumDAdvise(out IEnumSTATDATA result) { result = null; return 1; }

            [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
            [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
            [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
            [DllImport("ole32.dll", PreserveSig = false)] private static extern void CreateStreamOnHGlobal(IntPtr handle, bool release, out IStream stream);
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
            public readonly FileKeeper Keeper;
            public readonly string Folder;

            public Setup(string folder)
            {
                Folder = Path.Combine(folder, Guid.NewGuid().ToString("N"));
                Keeper = new FileKeeper(Path.Combine(Folder, "Corda"), Path.Combine(Folder, "copias"));
                Intake = new Intake(Line, Settings, Path.Combine(Folder, "cache"), Keeper);
                Intake.Arrived += g => Line.Hang(g);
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
