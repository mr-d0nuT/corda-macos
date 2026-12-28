using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace CuerdaWin
{
    internal enum FileChoice { None, Shortcut, Move, Copy }

    /// <summary>
    /// Pregunta qué hacer con los archivos que se acaban de soltar. Es una ventana y no un
    /// menú: al soltar, el programa activo sigue siendo el de origen, y un menú se quedaría colgado.
    /// </summary>
    internal sealed class HangChoice : Window
    {
        public FileChoice Choice { get; private set; }

        public HangChoice(string what, bool canMove)
        {
            Title = "Cuerda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            Width = 340;
            SizeToContent = SizeToContent.Height;

            Button close = Theme.NewButton("✕", 24, 24, false);
            close.ToolTip = "No colgarlo";
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            DockPanel header = new DockPanel { Margin = new Thickness(4, 0, 0, 10) };
            header.Children.Add(close);
            TextBlock question = Label("¿Cómo cuelgo «" + what + "»?", 13, Theme.Ink, true);
            question.TextWrapping = TextWrapping.Wrap;
            question.MaxHeight = 56;
            header.Children.Add(question);

            StackPanel rows = new StackPanel();
            rows.Children.Add(header);
            rows.Children.Add(Option(FileChoice.Shortcut, "Crear un acceso directo", "El original se queda donde está."));
            if (canMove) rows.Children.Add(Option(FileChoice.Move, "Mover el original a la cuerda", "Al descolgarlo vuelve a su carpeta."));
            rows.Children.Add(Option(FileChoice.Copy, "Colgar una copia", "El original no se toca."));

            Content = new Border
            {
                Child = rows,
                Margin = new Thickness(8),
                Padding = new Thickness(12, 11, 12, 6),
                CornerRadius = new CornerRadius(9),
                Background = Theme.Brush(Theme.Surface),
                BorderBrush = Theme.Brush(Theme.Outline),
                BorderThickness = new Thickness(1)
            };
            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, false);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }

        private Button Option(FileChoice choice, string title, string detail)
        {
            StackPanel text = new StackPanel { Width = 270 };
            text.Children.Add(Label(title, 12.5, Theme.Ink, true));
            text.Children.Add(Label(detail, 11.5, Theme.FaintInk, false));
            Button button = Theme.NewButton("", double.NaN, 50, false);
            button.Content = text;
            button.Margin = new Thickness(0, 0, 0, 6);
            button.Click += (s, e) => { Choice = choice; Close(); };
            return button;
        }

        private static TextBlock Label(string text, double size, Color color, bool strong)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = Theme.Font,
                FontSize = size,
                FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = Theme.Brush(color),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
