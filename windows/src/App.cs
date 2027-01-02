using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using static CordaWin.Texts;

namespace CordaWin
{
    internal static class App
    {
        [STAThread]
        public static void Main()
        {
            // El nombre de antes, para que no convivan dos: la de ahora y una Cuerda sin actualizar.
            using (new Mutex(true, "Local\\Cuerda.UnaSolaVez", out bool first))
            {
                if (!first) return;
                Native.SkipWindowsCleanup();
                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                FormerName former = new FormerName();
                string folder = former.Adopt(Path.Combine(data, "Cuerda"), Path.Combine(data, "Corda"));
                string moved = FileKeeper.DefaultMovedFolder();
                moved = former.Adopt(Path.Combine(Path.GetDirectoryName(moved), "Cuerda"), moved);
                using (Start(app, new Storage(folder, former.Current), moved)) app.Run();
            }
        }

        /// <summary>Monta la aplicación. Al desechar el resultado se liberan atajos, vigilantes e icono.</summary>
        private static IDisposable Start(Application app, Storage storage, string movedFolder)
        {
            // Lo que se lanza antes de app.Run también debe terminar en el hilo de las ventanas.
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(app.Dispatcher));
            Settings settings = storage.LoadSettings();
            storage.TakeInstallerLanguage(settings, Path.Combine(AppContext.BaseDirectory, "idioma.txt"));
            Use(settings.Language);
            Clothesline line = new Clothesline();
            FileKeeper keeper = new FileKeeper(movedFolder, storage.CopiesFolder);
            Intake intake = new Intake(line, settings, storage.CacheFolder, keeper);
            SystemMessages messages = new SystemMessages();
            ClipboardInbox clipboard = new ClipboardInbox(messages, () => settings.HangPictures);
            ScreenshotInbox screenshots = new ScreenshotInbox(ScreenshotInbox.DefaultFolders());
            MainWindow window = new MainWindow(line, clipboard, messages, keeper, storage.CacheFolder);
            StartupShortcut startup = StartupShortcut.ForThisUser();
            TrayIcon tray = new TrayIcon(settings, startup);
            UpdateWatcher updates = new UpdateWatcher(new Updater(storage.UpdatesFolder), settings, startup);

            List<Garment> kept = storage.LoadKept();
            HashSet<string> inUse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Garment garment in kept)
            {
                inUse.UnionWith(garment.Files);
                if (garment.Kind != GarmentKind.Picture) continue;
                inUse.Add(garment.FilePath);
                if (garment.Spare != null) inUse.Add(garment.Spare);
            }
            line.Restore(kept);
            line.Changed += () => storage.SaveKept(line.InOrder(""));
            window.ReadTexts(kept);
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
            tray.UpdateRequested += () => updates.Check(true);
            tray.QuitRequested += app.Shutdown;
            TouchpadEdges edges = new TouchpadEdges();
            edges.LineRequested += window.Toggle;
            edges.LinePulled += window.Pull;
            edges.SearchRequested += () => window.OpenLine(true, true);
            edges.Runner.LineRequested += window.Run;
            edges.Apply(settings.Edges, settings.Gestures);
            tray.EdgesChanged += () => edges.Apply(settings.Edges, settings.Gestures);
            GestureWindow recorder = null;
            tray.GestureRequested += gesture =>
            {
                recorder?.Close();
                Theme.Refresh();
                GestureWindow opened = recorder = new GestureWindow(gesture, settings.Gestures);
                opened.Listening += on => edges.Record(on ? opened : null);
                opened.Saved += made =>
                {
                    CustomGesture.Save(settings.Gestures, made);
                    edges.Apply(settings.Edges, settings.Gestures);
                    storage.SaveSettings(settings);
                };
                opened.Closed += (s, e) => { if (recorder == opened) recorder = null; };
                opened.Show();
                opened.Activate();
            };
            updates.SettingsChanged += () => storage.SaveSettings(settings);
            updates.InstallerStarted += app.Shutdown;

            List<string> taken = MainWindow.RegisterHotkeys(messages);
            if (taken.Count > 0) tray.Warn(T("Otra aplicación ya usa {0}. Puedes abrir la cuerda desde este icono.", string.Join(T(" y "), taken)));

            // Se asoma un momento al arrancar, para que se vea dónde está.
            app.Dispatcher.BeginInvoke(new Action(() => window.OpenLine(false, false, 2.5)), DispatcherPriority.ApplicationIdle);
            return new Resources(messages, screenshots, edges, tray);
        }

        private sealed class Resources : IDisposable
        {
            private readonly IDisposable[] _all;
            public Resources(params IDisposable[] all) => _all = all;
            public void Dispose() { foreach (IDisposable item in _all) item.Dispose(); }
        }
    }
}
