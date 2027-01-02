using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace CordaWin
{
    /// <summary>Una prenda siempre a la vista mientras se trabaja en otra cosa.</summary>
    internal sealed class FloatingWindow : Window
    {
        public FloatingWindow(Garment garment)
        {
            Title = "Corda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            MinWidth = 200;
            MinHeight = 120;

            Button close = Theme.NewButton("✕", 24, 24, false);
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);

            DockPanel header = new DockPanel { Margin = new Thickness(2, 0, 0, 8) };
            header.Children.Add(close);
            header.Children.Add(new TextBlock
            {
                Text = garment.Title,
                FontFamily = Theme.Font,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.Brush(Theme.Ink),
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(header, Dock.Top);

            DockPanel body = new DockPanel();
            body.Children.Add(header);
            System.Windows.Media.Imaging.BitmapSource picture = garment.Picture;    // puede tener que leerse del archivo
            if (picture != null)
            {
                Image image = new Image { Source = picture, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                body.Children.Add(image);
                double scale = Math.Min(1.0, Math.Min(620.0 / picture.PixelWidth, 440.0 / picture.PixelHeight));
                Width = Math.Max(MinWidth, picture.PixelWidth * scale + 40);
                Height = Math.Max(MinHeight, picture.PixelHeight * scale + 72);
            }
            else
            {
                body.Children.Add(new TextBox
                {
                    Text = garment.Text,
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = Brushes.Transparent,
                    Foreground = Theme.Brush(Theme.Ink),
                    BorderThickness = new Thickness(0),
                    FontFamily = Theme.Font,
                    FontSize = 13.5
                });
                Width = 340;
                Height = 230;
            }

            Content = new Border
            {
                Child = body,
                Margin = new Thickness(8),
                Padding = new Thickness(12, 9, 12, 12),
                CornerRadius = new CornerRadius(8),
                Background = Theme.Brush(Theme.Surface),
                BorderBrush = Theme.Brush(Theme.Outline),
                BorderThickness = new Thickness(1)
            };
            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, false);
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }
    }
}
