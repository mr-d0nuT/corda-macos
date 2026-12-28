using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using Microsoft.Win32;

namespace CuerdaWin
{
    /// <summary>
    /// Colores de menús, avisos y ventanas, según el modo claro u oscuro de Windows.
    /// Las prendas no cambian: la tela es la misma de día y de noche.
    /// </summary>
    internal static class Theme
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI Variable Text, Segoe UI");
        public static readonly Color Accent = Color.FromRgb(62, 104, 164);

        public static bool IsLight { get; private set; }

        static Theme() => Refresh();

        public static void Refresh()
        {
            try
            {
                IsLight = !(Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1) is int value) || value != 0;
            }
            catch
            {
                IsLight = true;
            }
        }

        public static Color Surface => IsLight ? Color.FromRgb(252, 250, 246) : Color.FromRgb(39, 41, 49);
        public static Color Field => IsLight ? Colors.White : Color.FromRgb(28, 30, 36);
        public static Color Ink => IsLight ? Color.FromRgb(40, 37, 33) : Color.FromRgb(240, 238, 233);
        public static Color FaintInk => IsLight ? Color.FromRgb(110, 104, 95) : Color.FromRgb(166, 165, 168);
        public static Color Outline => IsLight ? Color.FromArgb(38, 40, 30, 10) : Color.FromArgb(50, 255, 255, 255);

        public static SolidColorBrush Brush(Color color)
        {
            SolidColorBrush brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush Brush(byte alpha, byte red, byte green, byte blue)
        {
            return Brush(Color.FromArgb(alpha, red, green, blue));
        }

        private const string Styles = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='Menu' TargetType='ContextMenu'>
    <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Foreground' Value='{INK}'/>
    <Setter Property='HasDropShadow' Value='False'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='ContextMenu'>
        <Border Margin='10' Padding='5' CornerRadius='9' Background='{SURFACE}' BorderBrush='{OUTLINE}' BorderThickness='1'>
          <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='3' Direction='270' Opacity='0.28'/></Border.Effect>
          <StackPanel IsItemsHost='True'/>
        </Border>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='MenuItem' TargetType='MenuItem'>
    <Setter Property='Foreground' Value='{INK}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
        <Border x:Name='Row' CornerRadius='5' Padding='12,6,26,6' Background='Transparent'>
          <ContentPresenter ContentSource='Header'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsHighlighted' Value='True'>
            <Setter TargetName='Row' Property='Background' Value='{ACCENT}'/>
            <Setter Property='Foreground' Value='White'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Separator' TargetType='Separator'>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Separator'><Border Height='1' Margin='10,4' Background='{OUTLINE}'/></ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Tile' TargetType='Button'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='Body' CornerRadius='9' Background='{FIELD}' BorderBrush='{OUTLINE}' BorderThickness='1'>
          <ContentPresenter/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Body' Property='BorderBrush' Value='{ACCENT}'/></Trigger>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='Body' Property='BorderBrush' Value='{ACCENT}'/>
            <Setter TargetName='Body' Property='Background' Value='{TINT}'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
  <Style x:Key='Button' TargetType='Button'>
    <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI'/>
    <Setter Property='FontSize' Value='12.5'/>
    <Setter Property='Foreground' Value='{INK}'/>
    <Setter Property='Background' Value='{OUTLINE}'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='Body' CornerRadius='6' Background='{TemplateBinding Background}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Body' Property='Opacity' Value='0.85'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='Body' Property='BorderBrush' Value='{INK}'/>
            <Setter TargetName='Body' Property='BorderThickness' Value='1'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value></Setter>
  </Style>
</ResourceDictionary>";

        private static ResourceDictionary LoadStyles()
        {
            return (ResourceDictionary)XamlReader.Parse(Styles
                .Replace("{INK}", Hex(Ink)).Replace("{SURFACE}", Hex(Surface))
                .Replace("{OUTLINE}", Hex(Outline)).Replace("{ACCENT}", Hex(Accent))
                .Replace("{FIELD}", Hex(Field)).Replace("{TINT}", Hex(Color.FromArgb(38, Accent.R, Accent.G, Accent.B))));
        }

        private static string Hex(Color color) => color.ToString(CultureInfo.InvariantCulture);

        public static ContextMenu NewMenu()
        {
            ResourceDictionary styles = LoadStyles();
            ContextMenu menu = new ContextMenu { Style = (Style)styles["Menu"] };
            menu.Resources[typeof(MenuItem)] = styles["MenuItem"];
            menu.Resources[MenuItem.SeparatorStyleKey] = styles["Separator"];
            return menu;
        }

        /// <summary>Un botón grande con dibujo, que se marca al pasar por encima.</summary>
        public static Button NewTile(object content, double width)
        {
            return new Button { Content = content, Width = width, Style = (Style)LoadStyles()["Tile"] };
        }

        public static Button NewButton(string text, double width, double height, bool primary)
        {
            Button button = new Button
            {
                Content = text,
                Width = width,
                Height = height,
                Style = (Style)LoadStyles()["Button"]
            };
            if (primary)
            {
                button.Background = Brush(Accent);
                button.Foreground = Brushes.White;
            }
            return button;
        }
    }
}
