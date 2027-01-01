using System;
using System.Collections.Generic;
using System.Windows.Forms;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>El submenú «Gestos propios». Se vuelve a montar cada vez que se abre.</summary>
    internal sealed class GestureMenu
    {
        private readonly List<CustomGesture> _gestures;
        private readonly Action _changed;
        private readonly Action<CustomGesture> _edit;

        /// <param name="edit">Recibe null para grabar uno nuevo.</param>
        public GestureMenu(List<CustomGesture> gestures, Action changed, Action<CustomGesture> edit)
        {
            _gestures = gestures;
            _changed = changed;
            _edit = edit;
        }

        public void Fill(ToolStripMenuItem holder, bool present)
        {
            holder.DropDownItems.Clear();
            holder.Enabled = present || _gestures.Count > 0;
            holder.Text = holder.Enabled ? T("Gestos propios") : T("Gestos propios: no hay un panel táctil compatible");
            if (!holder.Enabled) return;

            Add(holder.DropDownItems, T("Grabar un gesto…"), () => _edit(null));
            bool first = true;
            foreach (CustomGesture gesture in _gestures)
            {
                if (!gesture.IsKnown()) continue;    // de otra versión: se conserva, pero aquí no se entiende
                if (first) holder.DropDownItems.Add(new ToolStripSeparator());
                first = false;
                ToolStripMenuItem one = new ToolStripMenuItem((GestureStep.TitleOf(gesture.Parsed()) + "  —  " + gesture.Summary()).Replace("&", "&&")) { Checked = gesture.Enabled };
                Add(one.DropDownItems, T("Activado"), () =>
                {
                    gesture.Enabled = !gesture.Enabled;
                    _changed();
                }).Checked = gesture.Enabled;
                Add(one.DropDownItems, T("Cambiar…"), () => _edit(gesture));
                one.DropDownItems.Add(new ToolStripSeparator());
                Add(one.DropDownItems, T("Borrar"), () =>
                {
                    _gestures.Remove(gesture);
                    _changed();
                });
                holder.DropDownItems.Add(one);
            }
        }

        private static ToolStripMenuItem Add(ToolStripItemCollection menu, string text, Action action)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += (s, e) => action();
            menu.Add(item);
            return item;
        }
    }
}
