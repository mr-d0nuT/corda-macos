using System;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>Lo que puede hacer un gesto grabado. Se guardan por su nombre.</summary>
    internal enum GestureAction
    {
        ShowDesktop, StartMenu, MinimizeWindow, MinimizeOthers, CloseWindow,
        OpenApp, OpenItem, OpenWeb, PressKeys,
        ScreenshotTools, DarkMode, QuickSettings, KeepAwake, Sleep, Wifi, EjectDisks, EmptyBin, TimeAndBattery, Timer,
        MuteMic, NextOutput, SpeakClipboard,
        PlainText, CopyColor, CopyNewest, FloatNewest, NewNote
    }

    /// <summary>Lo que hay que elegir o escribir al configurarla.</summary>
    internal enum GestureNeed { Nothing, App, Item, Web, Keys, Minutes }

    internal static class GestureActions
    {
        /// <summary>En el orden del menú.</summary>
        public static (string Title, GestureAction[] Actions)[] Groups()
        {
            return new[]
            {
                (T("Ventanas"), new[] { GestureAction.ShowDesktop, GestureAction.StartMenu, GestureAction.MinimizeWindow, GestureAction.MinimizeOthers, GestureAction.CloseWindow }),
                (T("Abrir y teclear"), new[] { GestureAction.OpenApp, GestureAction.OpenItem, GestureAction.OpenWeb, GestureAction.PressKeys }),
                (T("El equipo"), new[] { GestureAction.ScreenshotTools, GestureAction.DarkMode, GestureAction.QuickSettings, GestureAction.KeepAwake, GestureAction.Sleep, GestureAction.Wifi, GestureAction.EjectDisks, GestureAction.EmptyBin, GestureAction.TimeAndBattery, GestureAction.Timer }),
                (T("Sonido"), new[] { GestureAction.MuteMic, GestureAction.NextOutput, GestureAction.SpeakClipboard }),
                (T("Portapapeles y cuerda"), new[] { GestureAction.PlainText, GestureAction.CopyColor, GestureAction.CopyNewest, GestureAction.FloatNewest, GestureAction.NewNote })
            };
        }

        public static GestureNeed NeedOf(GestureAction action) => action switch
        {
            GestureAction.OpenApp => GestureNeed.App,
            GestureAction.OpenItem => GestureNeed.Item,
            GestureAction.OpenWeb => GestureNeed.Web,
            GestureAction.PressKeys => GestureNeed.Keys,
            GestureAction.Timer => GestureNeed.Minutes,
            _ => GestureNeed.Nothing
        };

        public static string Title(GestureAction action) => action switch
        {
            GestureAction.ShowDesktop => T("Minimizar todo y ver el escritorio"),
            GestureAction.StartMenu => T("Abrir el menú Inicio"),
            GestureAction.MinimizeWindow => T("Minimizar la ventana"),
            GestureAction.MinimizeOthers => T("Minimizar las demás ventanas"),
            GestureAction.CloseWindow => T("Cerrar la ventana"),
            GestureAction.OpenApp => T("Abrir una aplicación…"),
            GestureAction.OpenItem => T("Abrir un archivo o una carpeta…"),
            GestureAction.OpenWeb => T("Abrir una página web…"),
            GestureAction.PressKeys => T("Pulsar un atajo de teclado…"),
            GestureAction.ScreenshotTools => T("Recortar la pantalla"),
            GestureAction.DarkMode => T("Cambiar entre claro y oscuro"),
            GestureAction.QuickSettings => T("Abrir los ajustes rápidos"),
            GestureAction.KeepAwake => T("Mantener el equipo despierto"),
            GestureAction.Sleep => T("Suspender el equipo"),
            GestureAction.Wifi => T("Activar o quitar el wifi"),
            GestureAction.EjectDisks => T("Expulsar las memorias USB"),
            GestureAction.EmptyBin => T("Vaciar la papelera de reciclaje"),
            GestureAction.TimeAndBattery => T("Ver la hora y la batería"),
            GestureAction.Timer => T("Poner un temporizador…"),
            GestureAction.MuteMic => T("Silenciar el micrófono"),
            GestureAction.NextOutput => T("Cambiar de altavoz o auriculares"),
            GestureAction.SpeakClipboard => T("Leer en voz alta lo copiado"),
            GestureAction.PlainText => T("Quitar el formato a lo copiado"),
            GestureAction.CopyColor => T("Copiar el color que hay bajo el puntero"),
            GestureAction.CopyNewest => T("Copiar lo último colgado"),
            GestureAction.FloatNewest => T("Dejar flotando lo último colgado"),
            _ => T("Escribir una nota y colgarla")
        };

        /// <summary>Lo escrito, listo para usar. Solo páginas: nada de otras clases de dirección. Null si no lo es.</summary>
        public static string WebAddress(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || text.IndexOf(' ') >= 0) return null;
            if (!text.Contains("://")) text = "https://" + text;
            if (!Uri.TryCreate(text, UriKind.Absolute, out Uri address) || address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps) return null;
            return address.Host == "localhost" || address.Host.Contains('.') ? address.AbsoluteUri : null;
        }
    }
}
