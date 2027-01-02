using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>El icono junto al reloj y su menú.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon _icon;
        private readonly Settings _settings;
        /// <summary>Cada opción con su texto en castellano y su atajo, para poder cambiar de idioma.</summary>
        private readonly List<(ToolStripItem Item, string Text, string Shortcut)> _labels = new List<(ToolStripItem, string, string)>();

        public event Action ToggleRequested;
        public event Action SearchRequested;
        public event Action ClearRequested;
        public event Action UpdateRequested;
        public event Action QuitRequested;
        public event Action SettingsChanged;
        public event Action EdgesChanged;
        /// <summary>Grabar un gesto, con null, o cambiar uno.</summary>
        public event Action<CustomGesture> GestureRequested;

        public TrayIcon(Settings settings, StartupShortcut startup)
        {
            _settings = settings;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add(Item("Mostrar u ocultar la cuerda", () => ToggleRequested?.Invoke(), "Ctrl+Alt+T"));
            menu.Items.Add(Item("Buscar", () => SearchRequested?.Invoke(), "Ctrl+Alt+F"));
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem pictures = Option("Colgar imágenes y capturas", settings.HangPictures, on => settings.HangPictures = on);
            menu.Items.Add(pictures);
            menu.Items.Add(Option("Guardar las capturas solo en la cuerda", settings.ScreenshotsOnlyHere, on =>
            {
                settings.ScreenshotsOnlyHere = on;
                if (on) pictures.Checked = true;    // sin colgarlas no habría dónde guardarlas
            }));
            menu.Items.Add(Option("Colgar textos", settings.HangNotes, on => settings.HangNotes = on));
            menu.Items.Add(Option("Colgar enlaces", settings.HangLinks, on => settings.HangLinks = on));
            menu.Items.Add(Option("Colgar archivos copiados", settings.HangFiles, on => settings.HangFiles = on));
            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem withWindows = null;
            withWindows = Item("Arrancar con Windows", () =>
            {
                try { startup.Set(!withWindows.Checked); }
                catch { Warn(T("Windows no ha dejado cambiar el arranque.")); }
            });
            // Se mira cada vez: también se cambia desde el instalador o el Administrador de tareas.
            menu.Opening += (s, e) => withWindows.Checked = startup.Enabled;
            menu.Items.Add(withWindows);
            ToolStripMenuItem edges = new ToolStripMenuItem();
            void Changed()
            {
                EdgesChanged?.Invoke();
                SettingsChanged?.Invoke();
            }
            EdgeMenu edgeMenu = new EdgeMenu(settings.Edges, Changed);
            edgeMenu.Fill(edges, true);
            menu.Opening += (s, e) => edgeMenu.Fill(edges, Touchpad.IsPresent);
            menu.Items.Add(edges);
            ToolStripMenuItem gestures = new ToolStripMenuItem();
            GestureMenu gestureMenu = new GestureMenu(settings.Gestures, Changed, gesture => GestureRequested?.Invoke(gesture));
            gestureMenu.Fill(gestures, true);
            menu.Opening += (s, e) => gestureMenu.Fill(gestures, Touchpad.IsPresent);
            menu.Items.Add(gestures);
            menu.Items.Add(LanguageMenu());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("Buscar actualizaciones", () => UpdateRequested?.Invoke()));
            menu.Items.Add(Option("Avisar de las versiones nuevas", settings.CheckUpdates, on => settings.CheckUpdates = on));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item("Descolgar todo lo que no esté fijado", () => ClearRequested?.Invoke()));
            menu.Items.Add(Item("Salir", () => QuitRequested?.Invoke()));

            _icon = new NotifyIcon { Text = "Corda", ContextMenuStrip = menu, Visible = true };
            _icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ToggleRequested?.Invoke(); };
            Translate();
            Redraw();
        }

        public void Warn(string text) => _icon.ShowBalloonTip(5000, "Corda", text, ToolTipIcon.Info);

        private ToolStripMenuItem Item(string text, Action action, string shortcut = "")
        {
            ToolStripMenuItem item = new ToolStripMenuItem();
            if (action != null) item.Click += (s, e) => action();
            _labels.Add((item, text, shortcut));
            return item;
        }

        private ToolStripMenuItem Option(string text, bool value, Action<bool> apply)
        {
            ToolStripMenuItem item = Item(text, null);
            item.CheckOnClick = true;
            item.Checked = value;
            item.CheckedChanged += (s, e) =>
            {
                apply(item.Checked);
                Redraw();
                SettingsChanged?.Invoke();
            };
            return item;
        }

        private ToolStripMenuItem LanguageMenu()
        {
            ToolStripMenuItem menu = Item("Idioma", null);
            List<(ToolStripMenuItem Item, string Language)> choices = new List<(ToolStripMenuItem, string)>
            {
                (Item("El de Windows", null), null),
                (new ToolStripMenuItem("Castellano"), Spanish),
                (new ToolStripMenuItem("Català"), Catalan),
                (new ToolStripMenuItem("English"), English)
            };
            foreach ((ToolStripMenuItem item, string language) in choices)
            {
                item.Click += (s, e) =>
                {
                    _settings.Language = language;
                    Use(language);
                    Translate();
                    SettingsChanged?.Invoke();
                };
                menu.DropDownItems.Add(item);
            }
            menu.DropDownOpening += (s, e) => choices.ForEach(c => c.Item.Checked = c.Language == _settings.Language);
            return menu;
        }

        private void Translate()
        {
            foreach ((ToolStripItem item, string text, string shortcut) in _labels)
                item.Text = T(text) + (shortcut.Length > 0 ? "\t" + shortcut : "");
        }

        /// <summary>Una camiseta tendida; en gris si no se cuelga nada.</summary>
        private void Redraw()
        {
            bool active = _settings.HangPictures || _settings.HangNotes || _settings.HangLinks || _settings.HangFiles;
            Icon previous = _icon.Icon;
            using (Bitmap bitmap = new Bitmap(32, 32))
            {
                using (Graphics g = Graphics.FromImage(bitmap))
                using (Pen rope = new Pen(Color.FromArgb(214, 176, 120), 2.6f))
                using (Brush cloth = new SolidBrush(active ? Color.FromArgb(92, 142, 212) : Color.Gray))
                using (Brush pin = new SolidBrush(Color.FromArgb(240, 206, 150)))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.DrawLine(rope, 0, 8, 32, 8);
                    g.FillPolygon(cloth, new[]
                    {
                        new Point(8, 8), new Point(13, 8), new Point(16, 11), new Point(19, 8), new Point(24, 8),
                        new Point(30, 14), new Point(26, 18), new Point(23, 16), new Point(23, 29), new Point(9, 29),
                        new Point(9, 16), new Point(6, 18), new Point(2, 14)
                    });
                    g.FillRectangle(pin, 8, 3, 4, 9);
                    g.FillRectangle(pin, 20, 3, 4, 9);
                }
                // FromHandle no libera el icono de Windows: se clona y se destruye el original.
                IntPtr handle = bitmap.GetHicon();
                using (Icon shared = Icon.FromHandle(handle)) _icon.Icon = (Icon)shared.Clone();
                Native.DestroyIcon(handle);
            }
            previous?.Dispose();
        }

        public void Dispose()
        {
            _icon.Visible = false;
            _icon.ContextMenuStrip.Dispose();
            _icon.Dispose();
        }
    }
}
