using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static CuerdaWin.Texts;

namespace CuerdaWin
{
    /// <summary>Edición rápida de una nota. Ctrl + Enter guarda y Esc cancela.</summary>
    internal sealed class NoteEditor : Window
    {
        private readonly TextBox _text;

        public string EditedText => _text.Text;

        public NoteEditor(string text)
        {
            Title = T("Editar nota");
            Width = 480;
            Height = 340;
            MinWidth = 300;
            MinHeight = 200;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.Brush(Theme.Surface);

            Button cancel = Theme.NewButton(T("Cancelar"), 96, 32, false);
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            Button save = Theme.NewButton(T("Guardar"), 96, 32, true);
            save.Click += (s, e) => DialogResult = true;

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            buttons.Children.Add(cancel);
            buttons.Children.Add(save);
            DockPanel.SetDock(buttons, Dock.Bottom);

            _text = new TextBox
            {
                Text = text,
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(8),
                FontFamily = Theme.Font,
                FontSize = 13.5,
                Background = Theme.Brush(Theme.Field),
                Foreground = Theme.Brush(Theme.Ink),
                CaretBrush = Theme.Brush(Theme.Ink),
                BorderBrush = Theme.Brush(Theme.Outline)
            };

            DockPanel root = new DockPanel { Margin = new Thickness(14) };
            root.Children.Add(buttons);
            root.Children.Add(_text);
            Content = root;

            Loaded += (s, e) => { _text.Focus(); _text.CaretIndex = _text.Text.Length; };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.Control) return;
                e.Handled = true;
                DialogResult = true;
            };
        }
    }
}
