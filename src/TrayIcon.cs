using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CuerdaWin
{
    /// <summary>El icono junto al reloj y su menú.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly NotifyIcon _icon;
        private readonly Settings _settings;

        public event Action ToggleRequested;
        public event Action SearchRequested;
        public event Action ClearRequested;
        public event Action QuitRequested;
        public event Action SettingsChanged;

        public TrayIcon(Settings settings, StartupShortcut startup)
        {
            _settings = settings;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Mostrar u ocultar la cuerda\tCtrl+Alt+T", null, (s, e) => ToggleRequested?.Invoke());
            menu.Items.Add("Buscar\tCtrl+Alt+F", null, (s, e) => SearchRequested?.Invoke());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Option("Colgar imágenes y capturas", settings.HangPictures, on => settings.HangPictures = on));
            menu.Items.Add(Option("Colgar textos", settings.HangNotes, on => settings.HangNotes = on));
            menu.Items.Add(Option("Colgar enlaces", settings.HangLinks, on => settings.HangLinks = on));
            menu.Items.Add(Option("Colgar archivos copiados", settings.HangFiles, on => settings.HangFiles = on));
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem withWindows = new ToolStripMenuItem("Arrancar con Windows");
            withWindows.Click += (s, e) =>
            {
                try { startup.Set(!withWindows.Checked); }
                catch { Warn("Windows no ha dejado cambiar el arranque."); }
            };
            // Se mira cada vez: también se cambia desde el instalador o el Administrador de tareas.
            menu.Opening += (s, e) => withWindows.Checked = startup.Enabled;
            menu.Items.Add(withWindows);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Descolgar todo lo que no esté fijado", null, (s, e) => ClearRequested?.Invoke());
            menu.Items.Add("Salir", null, (s, e) => QuitRequested?.Invoke());

            _icon = new NotifyIcon { Text = "Cuerda", ContextMenuStrip = menu, Visible = true };
            _icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ToggleRequested?.Invoke(); };
            Redraw();
        }

        public void Warn(string text) => _icon.ShowBalloonTip(5000, "Cuerda", text, ToolTipIcon.Info);

        private ToolStripMenuItem Option(string text, bool value, Action<bool> apply)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text) { CheckOnClick = true, Checked = value };
            item.CheckedChanged += (s, e) =>
            {
                apply(item.Checked);
                Redraw();
                SettingsChanged?.Invoke();
            };
            return item;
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
