using System;
using System.Windows.Forms;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>El submenú «Bordes del panel táctil». Se vuelve a montar cada vez que se abre, con lo elegido y en el idioma de ahora.</summary>
    internal sealed class EdgeMenu
    {
        private readonly EdgeSettings _settings;
        private readonly Action _changed;

        public EdgeMenu(EdgeSettings settings, Action changed)
        {
            _settings = settings;
            _changed = changed;
        }

        public void Fill(ToolStripMenuItem holder, bool present)
        {
            holder.DropDownItems.Clear();
            holder.Enabled = present || _settings.Enabled;
            holder.Text = holder.Enabled ? T("Bordes del panel táctil") : T("Bordes del panel táctil: no hay uno compatible");
            if (!holder.Enabled) return;

            ToolStripItemCollection menu = holder.DropDownItems;
            Toggle(menu, T("Activar"), _settings.Enabled, on => _settings.Enabled = on);
            menu.Add(new ToolStripSeparator());
            Choice(menu, T("Borde izquierdo"), _settings.Left, NameOf, v => _settings.Left = v);
            Choice(menu, T("Borde derecho"), _settings.Right, NameOf, v => _settings.Right = v);
            Choice(menu, T("Borde de arriba"), _settings.Top, NameOf, v => _settings.Top = v, EdgeControl.Line);
            Choice(menu, T("Borde de abajo"), _settings.Bottom, NameOf, v => _settings.Bottom = v, EdgeControl.Line);
            ToolStripMenuItem taps = new ToolStripMenuItem(T("Doble toque"));
            Choice(taps.DropDownItems, T("Esquina de arriba a la izquierda"), _settings.TopLeft, NameOf, v => _settings.TopLeft = v);
            Choice(taps.DropDownItems, T("Esquina de arriba a la derecha"), _settings.TopRight, NameOf, v => _settings.TopRight = v);
            Choice(taps.DropDownItems, T("Esquina de abajo a la izquierda"), _settings.BottomLeft, NameOf, v => _settings.BottomLeft = v);
            Choice(taps.DropDownItems, T("Esquina de abajo a la derecha"), _settings.BottomRight, NameOf, v => _settings.BottomRight = v);
            Choice(taps.DropDownItems, T("Borde de abajo"), _settings.BottomTap, NameOf, v => _settings.BottomTap = v);
            menu.Add(taps);
            menu.Add(new ToolStripSeparator());
            Choice(menu, T("Anchura del borde"), _settings.Width, NameOf, v => _settings.Width = v);
            Choice(menu, T("Zona de los lados"), _settings.Area, NameOf, v => _settings.Area = v);
            Toggle(menu, T("Ajuste fino siempre (si no, con Ctrl)"), _settings.Fine, on => _settings.Fine = on);
            Toggle(menu, T("Solo con Mayús pulsada"), _settings.NeedsKey, on => _settings.NeedsKey = on);
            Toggle(menu, T("Dejar quieto el puntero"), _settings.HoldsPointer, on => _settings.HoldsPointer = on);
        }

        private void Toggle(ToolStripItemCollection menu, string text, bool value, Action<bool> set)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text) { Checked = value };
            item.Click += (s, e) =>
            {
                item.Checked = !item.Checked;
                set(item.Checked);
                _changed();
            };
            menu.Add(item);
        }

        /// <param name="except">La que ahí no tiene sentido.</param>
        private void Choice<TValue>(ToolStripItemCollection menu, string text, TValue current, Func<TValue, string> name, Action<TValue> set, TValue? except = null) where TValue : struct, Enum
        {
            ToolStripMenuItem holder = new ToolStripMenuItem(text);
            foreach (TValue value in Enum.GetValues<TValue>())
            {
                if (value.Equals(except)) continue;
                ToolStripMenuItem item = new ToolStripMenuItem(name(value)) { Checked = value.Equals(current) };
                item.Click += (s, e) =>
                {
                    set(value);
                    _settings.Enabled = true;   // quien elige qué hace un borde quiere usarlo: apagado parecería que no funciona
                    _changed();
                };
                holder.DropDownItems.Add(item);
            }
            menu.Add(holder);
        }

        private static string NameOf(EdgeControl control)
        {
            return control switch
            {
                EdgeControl.Volume => T("Volumen"),
                EdgeControl.Brightness => T("Luz de la pantalla"),
                EdgeControl.Tracks => T("Cambiar de canción"),
                EdgeControl.Line => T("Bajar y subir la cuerda"),
                _ => T("Nada")
            };
        }

        private static string NameOf(EdgeAction action)
        {
            return action switch
            {
                EdgeAction.Mute => T("Silenciar"),
                EdgeAction.PlayPause => T("Reproducir o pausar"),
                EdgeAction.NextTrack => T("Canción siguiente"),
                EdgeAction.PreviousTrack => T("Canción anterior"),
                EdgeAction.ShowLine => T("Mostrar u ocultar la cuerda"),
                EdgeAction.SearchLine => T("Buscar en la cuerda"),
                EdgeAction.TaskView => T("Vista de tareas"),
                EdgeAction.ScreenSaver => T("Salvapantallas"),
                EdgeAction.SleepScreen => T("Apagar la pantalla"),
                EdgeAction.Lock => T("Bloquear el equipo"),
                _ => T("Nada")
            };
        }

        private static string NameOf(EdgeWidth width)
        {
            return width == EdgeWidth.Narrow ? T("Estrecha") : width == EdgeWidth.Wide ? T("Ancha") : T("Normal");
        }

        private static string NameOf(EdgeArea area)
        {
            return area == EdgeArea.Half ? T("La mitad de abajo") : area == EdgeArea.ThreeQuarters ? T("Tres cuartos, desde abajo") : T("De esquina a esquina");
        }
    }
}
