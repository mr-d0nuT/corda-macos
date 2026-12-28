using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace CuerdaWin
{
    internal static class App
    {
        [STAThread]
        public static void Main()
        {
            using (new Mutex(true, "Local\\Cuerda.UnaSolaVez", out bool first))
            {
                if (!first) return;
                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Cuerda");
                using (Start(app, folder)) app.Run();
            }
        }

        /// <summary>Monta la aplicación. Al desechar el resultado se liberan atajos, vigilantes e icono.</summary>
        private static IDisposable Start(Application app, string folder)
        {
            // Lo que se lanza antes de app.Run también debe terminar en el hilo de las ventanas.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            Storage storage = new Storage(folder);
            Settings settings = storage.LoadSettings();
            Clothesline line = new Clothesline();
            Intake intake = new Intake(line, settings, storage.CacheFolder);
            SystemMessages messages = new SystemMessages();
            ClipboardInbox clipboard = new ClipboardInbox(messages, () => settings.HangPictures);
            ScreenshotInbox screenshots = new ScreenshotInbox(ScreenshotInbox.DefaultFolders());
            FileKeeper keeper = new FileKeeper(FileKeeper.DefaultMovedFolder(), storage.CopiesFolder);
            MainWindow window = new MainWindow(line, clipboard, messages, keeper);
            TrayIcon tray = new TrayIcon(settings, StartupShortcut.ForThisUser());

            List<Garment> kept = storage.LoadKept();
            HashSet<string> inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Garment garment in kept)
            {
                inUse.UnionWith(garment.Files);
                if (garment.Kind != GarmentKind.Picture) continue;
                garment.Thumbnail = GarmentArt.Thumbnail(garment);
                inUse.Add(garment.FilePath);
                window.ReadText(garment);
            }
            line.Restore(kept);
            line.Changed += () => storage.SaveKept(line.Kept);
            _ = Task.Run(() =>
            {
                storage.CleanCache(inUse);
                keeper.CleanCopies(inUse);
            });

            intake.Arrived += window.Hang;
            clipboard.PictureCopied += png => intake.Picture(png, null);
            clipboard.TextCopied += intake.Text;
            clipboard.FilesCopied += intake.Files;
            screenshots.ScreenshotSaved += (path, data) => app.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (settings.HangPictures) intake.Picture(data, path);
            }));

            tray.ToggleRequested += window.Toggle;
            tray.SearchRequested += () => window.OpenLine(true, true);
            tray.ClearRequested += () => window.TakeDown(line.Loose);
            tray.SettingsChanged += () => storage.SaveSettings(settings);
            tray.QuitRequested += app.Shutdown;

            List<string> taken = MainWindow.RegisterHotkeys(messages);
            if (taken.Count > 0) tray.Warn("Otra aplicación ya usa " + string.Join(" y ", taken) + ". Puedes abrir la cuerda desde este icono.");

            // Se asoma un momento al arrancar, para que se vea dónde está.
            app.Dispatcher.BeginInvoke(new Action(() => window.OpenLine(false, false, 2.5)), DispatcherPriority.ApplicationIdle);
            return new Resources(messages, screenshots, tray);
        }

        private sealed class Resources : IDisposable
        {
            private readonly IDisposable[] _all;
            public Resources(params IDisposable[] all) => _all = all;
            public void Dispose() { foreach (IDisposable item in _all) item.Dispose(); }
        }
    }
}
