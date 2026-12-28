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
                Run("La cuerda llena suelta la más antigua, nunca una fijada", LimitSparesPinned);
                Run("Lo fijado y los ajustes sobreviven a un reinicio", PinnedSurvive);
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
                Run("Todos los textos están en catalán", CatalanIsComplete);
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
            storage.SaveKept(new[]
            {
                new Garment { Kind = GarmentKind.Note, Text = "ñandú", Title = "ñandú", Pinned = true },
                new Garment { Kind = GarmentKind.Picture, FilePath = cached, FileIsCached = true, Pinned = true },
                new Garment { Kind = GarmentKind.Picture, FilePath = Path.Combine(folder, "no existe.png"), Pinned = true }
            });

            Storage again = new Storage(folder);
            List<Garment> pinned = again.LoadKept();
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

            // Al llenarse cae la más antigua, no la que esté más a la derecha.
            Clothesline full = Filled(Clothesline.LooseLimit);
            List<Garment> f = full.InOrder("");
            Garment oldest = f[f.Count - 1];
            full.Place(oldest, null, f[0]);
            full.Hang(new Garment { Title = "nueva" });
            Equal(false, full.InOrder("").Contains(oldest));
            Garment moved = new Garment { Title = "movida", MovedFrom = new[] { "x" } };
            full.Hang(moved, f[2], f[3]);
            Equal(f[3], full.InOrder("")[full.InOrder("").IndexOf(moved) + 1]);
            for (int i = 0; i < 20; i++) full.Hang(new Garment());
            Equal(true, full.InOrder("").Contains(moved));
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
            storage.SaveKept(line.Kept);
            List<Garment> kept = new Storage(folder).LoadKept();
            Equal("a.txt,b.txt", string.Join(",", kept.ConvertAll(g => g.Title)));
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
            Equal(false, s.Line.Newest.Stays);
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

        private static void CatalanIsComplete()
        {
            string code = "";
            foreach (string file in Directory.GetFiles(Path.Combine(Path.GetDirectoryName(ThisFile()), "..", "src"), "*.cs")) code += File.ReadAllText(file);
            HashSet<string> used = new HashSet<string>();
            foreach (Match m in Regex.Matches(code, "\\b(?:T|Item|Option)\\(\"((?:[^\"\\\\]|\\\\.)*)\"")) used.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
            Equal(true, used.Count > 60);
            Equal("", string.Join(" | ", used.Where(t => !Texts.InCatalan.ContainsKey(t))));
            Equal("", string.Join(" | ", Texts.InCatalan.Keys.Where(t => !used.Contains(t))));
            foreach (KeyValuePair<string, string> pair in Texts.InCatalan)
                foreach (string hole in new[] { "{0}", "{1}" }) Equal(pair.Key.Contains(hole), pair.Value.Contains(hole));
            try
            {
                Texts.Use("ca");
                Equal("a.txt i 1 més", Garment.ForFiles(new[] { @"C:\a.txt", @"C:\b.txt" }).Title);
                Texts.Use("fr");
                Equal("Copiar", Texts.T("Copiar"));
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

        private const string Published = "https://github.com/mr-d0nuT/corda-windows/releases/download/v9.0.0/CordaSetup.exe";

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
            Equal(new Version(9, 0, 0), Find(Answer("v9.0.0", file, Published.Replace("corda-windows", "cuerda-windows"))).Version);
            Equal(null, Find(Answer("v9.0.0", file, "https://github.com/otra-persona/corda-windows/releases/download/v9.0.0/CordaSetup.exe")));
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

            public Setup(string folder)
            {
                Intake = new Intake(Line, Settings, Path.Combine(folder, "cache"));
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
