using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Media.Devices;
using Forms = System.Windows.Forms;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>Hace lo que pide un gesto grabado, y lo cuenta cuando no se vería.</summary>
    internal sealed class GestureRunner : IDisposable
    {
        // Iconos de Windows
        private const string Warning = "\uE7BA", Mic = "\uE720", MicOff = "\uEC54", Clock = "\uE823", Stopwatch = "\uE916", Bell = "\uEA8F",
            WifiSign = "\uE701", Cup = "\uEC32", Moon = "\uE708", Usb = "\uE88E", Paper = "\uE8C8", Dropper = "\uEF3C", BinSign = "\uE74D", Battery = "\uE83F";

        private readonly DispatcherTimer _countdown = new DispatcherTimer();
        private bool _awake, _emptying;
        private string _minutes;
        private object _voice;

        /// <summary>El aviso y los segundos que se queda.</summary>
        public event Action<LevelNotice, double> Noticed;
        /// <summary>Lo que depende de la cuerda: las tres últimas de la lista.</summary>
        public event Action<GestureAction> LineRequested;

        /// <summary>Se cambia en las pruebas, para no vaciar la de verdad.</summary>
        internal RecycleBin Bin = new RecycleBin();

        public GestureRunner() => _countdown.Tick += (s, e) => TimeIsUp();

        private void Say(string symbol, string text, double seconds = 1.1) => Noticed?.Invoke(new LevelNotice(symbol, text), seconds);
        private void Cannot(string text) => Say(Warning, text, 2);

        public async void Run(CustomGesture gesture)
        {
            try { await Do(gesture.Function(), gesture.Detail ?? "", gesture.DetailName); }
            catch { Cannot(T("Windows no ha dejado hacerlo")); }
        }

        private async Task Do(GestureAction? action, string detail, string name)
        {
            switch (action)
            {
                case GestureAction.ShowDesktop: SystemCommand.ShowDesktop(); break;
                case GestureAction.StartMenu: SystemCommand.StartMenu(); break;
                case GestureAction.MinimizeWindow: if (Front() is IntPtr front) ShowWindow(front, 6); break;
                case GestureAction.MinimizeOthers: SystemCommand.MinimizeOthers(); break;
                // Como la cruz: si hay algo sin guardar, el programa pregunta.
                case GestureAction.CloseWindow: if (Front() is IntPtr window) PostMessage(window, 0x0010, IntPtr.Zero, IntPtr.Zero); break;
                case GestureAction.OpenApp: Process.Start("explorer.exe", "shell:AppsFolder\\" + detail)?.Dispose(); break;
                case GestureAction.OpenItem:
                    if (!File.Exists(detail) && !Directory.Exists(detail)) Cannot(T("Ya no está: {0}", name));
                    else Launch(detail);
                    break;
                case GestureAction.OpenWeb: if (GestureActions.WebAddress(detail) is string address) Launch(address); break;
                case GestureAction.PressKeys: SystemCommand.Press(Keys(detail)); break;
                case GestureAction.ScreenshotTools: SystemCommand.Snip(); break;
                case GestureAction.DarkMode: SwitchDark(); break;
                case GestureAction.QuickSettings: SystemCommand.QuickSettings(); break;
                case GestureAction.KeepAwake: SwitchAwake(); break;
                case GestureAction.Sleep: await Task.Run(() => Forms.Application.SetSuspendState(Forms.PowerState.Suspend, false, false)); break;
                case GestureAction.Wifi: await SwitchWifi(); break;
                case GestureAction.EjectDisks: await EjectDisks(); break;
                case GestureAction.EmptyBin: await EmptyBin(); break;
                case GestureAction.TimeAndBattery: SayTime(); break;
                case GestureAction.Timer: SwitchTimer(detail); break;
                case GestureAction.MuteMic: SwitchMicrophone(); break;
                case GestureAction.NextOutput: await SwitchOutput(); break;
                case GestureAction.SpeakClipboard: Speak(); break;
                case GestureAction.PlainText: Plain(); break;
                case GestureAction.CopyColor: CopyColor(); break;
                case GestureAction.CopyNewest:
                case GestureAction.FloatNewest:
                case GestureAction.NewNote: LineRequested?.Invoke(action.Value); break;
            }
        }

        public void Dispose()
        {
            _countdown.Stop();
            if (_awake) SetThreadExecutionState(Continuous);
        }

        // ---------------------------------------------------------------- abrir

        private static void Launch(string what) => Process.Start(new ProcessStartInfo(what) { UseShellExecute = true })?.Dispose();

        /// <summary>Las teclas guardadas: «17,16,83».</summary>
        internal static byte[] Keys(string saved)
        {
            List<byte> keys = new List<byte>();
            foreach (string key in (saved ?? "").Split(',')) if (byte.TryParse(key, out byte code)) keys.Add(code);
            return keys.ToArray();
        }

        /// <summary>Todo lo que sale en el menú Inicio, también lo de la tienda. Tarda: se busca en otro hilo.</summary>
        public static Task<List<(string Name, string Id)>> InstalledApps()
        {
            TaskCompletionSource<List<(string, string)>> done = new TaskCompletionSource<List<(string, string)>>();
            Thread thread = new Thread(() =>
            {
                List<(string Name, string Id)> apps = new List<(string, string)>();
                try
                {
                    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                    foreach (dynamic item in (IEnumerable)(object)shell.NameSpace("shell:AppsFolder").Items()) apps.Add(((string)item.Name, (string)item.Path));
                }
                catch { }
                done.SetResult(apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList());
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            return done.Task;
        }

        // ---------------------------------------------------------------- el equipo

        /// <summary>La ventana de delante, si es de otro programa y no es el escritorio ni la barra de tareas.</summary>
        private static IntPtr? Front()
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero) return null;
            GetWindowThreadProcessId(window, out uint process);
            StringBuilder kind = new StringBuilder(64);
            GetClassName(window, kind, kind.Capacity);
            bool system = Array.IndexOf(new[] { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }, kind.ToString()) >= 0;
            return system || process == Environment.ProcessId ? null : window;
        }

        private static void SwitchDark()
        {
            const string key = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
            int light = Registry.GetValue(key, "AppsUseLightTheme", 1) is int value && value == 0 ? 1 : 0;
            Registry.SetValue(key, "AppsUseLightTheme", light);
            Registry.SetValue(key, "SystemUsesLightTheme", light);
            SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, IntPtr.Zero, "ImmersiveColorSet", 2, 200, out _);
        }

        private const uint Continuous = 0x80000000, NeedsSystem = 1, NeedsDisplay = 2;

        private void SwitchAwake()
        {
            _awake = !_awake;
            SetThreadExecutionState(_awake ? Continuous | NeedsSystem | NeedsDisplay : Continuous);
            if (_awake) Say(Cup, T("El equipo no se dormirá. Repite el gesto para quitarlo."), 2);
            else Say(Moon, T("El equipo ya puede dormirse"));
        }

        private async Task SwitchWifi()
        {
            await Radio.RequestAccessAsync();
            Radio wifi = (await Radio.GetRadiosAsync()).FirstOrDefault(r => r.Kind == RadioKind.WiFi);
            if (wifi == null)
            {
                Cannot(T("Este equipo no tiene wifi"));
                return;
            }
            bool on = wifi.State != RadioState.On;
            if (await wifi.SetStateAsync(on ? RadioState.On : RadioState.Off) != RadioAccessStatus.Allowed) Cannot(T("Windows no ha dejado hacerlo"));
            else Say(WifiSign, on ? T("Wifi activado") : T("Wifi desactivado"));
        }

        private async Task EjectDisks()
        {
            string[] Disks() => DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Removable && d.IsReady).Select(d => d.Name).ToArray();
            string[] disks = Disks();
            if (disks.Length == 0)
            {
                Say(Usb, T("No hay memorias USB"));
                return;
            }
            Say(Usb, T("Expulsando…"));
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
            foreach (string disk in disks) shell.NameSpace(17).ParseName(disk).InvokeVerb("Eject");
            // Windows lo hace a su ritmo y no avisa.
            for (int i = 0; i < 12 && Disks().Intersect(disks).Any(); i++) await Task.Delay(250);
            string[] stuck = Disks().Intersect(disks).ToArray();
            if (stuck.Length == 0) Say(Usb, T("Ya puedes desconectarlas"), 2);
            else Cannot(T("Se está usando: {0}", string.Join(", ", stuck)));
        }

        private async Task EmptyBin()
        {
            if (_emptying) return;
            _emptying = true;
            try
            {
                long count = await Task.Run(() => Bin.Count());
                if (count == 0) Say(BinSign, T("La papelera ya está vacía"));
                else if (Bin.Confirm(count))
                {
                    Say(BinSign, T("Vaciando la papelera…"));
                    await Task.Run(() => Bin.Empty());
                    Say(BinSign, T("Papelera vacía"), 1.6);
                }
            }
            finally { _emptying = false; }
        }

        private void SayTime()
        {
            string text = DateTime.Now.ToShortTimeString();
            Forms.PowerStatus power = Forms.SystemInformation.PowerStatus;
            bool battery = (power.BatteryChargeStatus & (Forms.BatteryChargeStatus.NoSystemBattery | Forms.BatteryChargeStatus.Unknown)) == 0;
            if (battery) text += "  ·  " + Math.Round(power.BatteryLifePercent * 100) + " %";
            Say(battery ? Battery : Clock, text, 2.5);
        }

        private void SwitchTimer(string minutes)
        {
            if (_countdown.IsEnabled)
            {
                _countdown.Stop();
                Say(Stopwatch, T("Temporizador quitado"));
                return;
            }
            _minutes = int.TryParse(minutes, out int count) && count > 0 ? minutes : "5";
            _countdown.Interval = TimeSpan.FromMinutes(int.Parse(_minutes));
            _countdown.Start();
            Say(Stopwatch, T("{0} minutos", _minutes));
        }

        private async void TimeIsUp()
        {
            _countdown.Stop();
            Say(Bell, T("Han pasado {0} minutos", _minutes), 8);
            for (int i = 0; i < 3; i++)
            {
                SystemSounds.Exclamation.Play();
                await Task.Delay(1600);
            }
        }

        // ---------------------------------------------------------------- sonido

        private void SwitchMicrophone()
        {
            if (!(SystemLevels.MicrophoneMuted is bool muted))
            {
                Cannot(T("No hay un micrófono que se deje silenciar"));
                return;
            }
            SystemLevels.MicrophoneMuted = !muted;
            // Se dice lo que ha quedado, no lo que se ha pedido: aquí equivocarse importa.
            if (SystemLevels.MicrophoneMuted != !muted) Cannot(T("El micrófono no ha cambiado"));
            else if (muted) Say(Mic, T("Micrófono activado"), 2);
            else Say(MicOff, T("Micrófono silenciado"), 2);
        }

        private async Task SwitchOutput()
        {
            DeviceInformationCollection all = await DeviceInformation.FindAllAsync(MediaDevice.GetAudioRenderSelector());
            string now = MediaDevice.GetDefaultAudioRenderId(AudioDeviceRole.Default);
            if (all.Count < 2)
            {
                Say(EdgeControls.Loud, T("No hay otra salida"));
                return;
            }
            DeviceInformation next = all[(all.ToList().FindIndex(d => d.Id == now) + 1) % all.Count];
            SystemLevels.UseOutput(ShortId(next.Id));
            Say(EdgeControls.Loud, next.Name, 1.6);
        }

        /// <summary>De «\\?\SWD#MMDEVAPI#{0.0.0.00000000}.{…}#{…}» se queda con lo de en medio, que es como lo llama el sonido de Windows.</summary>
        internal static string ShortId(string id)
        {
            string[] parts = id.Split('#');
            return parts.Length > 2 ? parts[2] : id;
        }

        private void Speak()
        {
            _voice ??= Activator.CreateInstance(Type.GetTypeFromProgID("SAPI.SpVoice", true));
            dynamic voice = _voice;
            const int inBackground = 1, dropTheRest = 2, speaking = 2;
            if (voice.Status.RunningState == speaking) voice.Speak("", inBackground | dropTheRest);
            else if (ClipboardInbox.ReadableText() is string text) voice.Speak(text, inBackground);
            else Say(Paper, T("No hay ningún texto copiado"));
        }

        // ---------------------------------------------------------------- portapapeles

        private void Plain()
        {
            if (!(ClipboardInbox.ReadableText() is string text))
            {
                Say(Paper, T("No hay ningún texto copiado"));
                return;
            }
            ClipboardInbox.Put(text);
            Say(Paper, T("Sin formato, listo para pegar"));
        }

        private void CopyColor()
        {
            Native.GetCursorPos(out Native.ScreenPoint place);
            IntPtr screen = GetDC(IntPtr.Zero);
            uint color = GetPixel(screen, place.X, place.Y);
            ReleaseDC(IntPtr.Zero, screen);
            if (color == uint.MaxValue) return;
            string text = Hex(color);
            Forms.Clipboard.SetDataObject(text, true, 5, 60);    // sin la marca de Corda, para que además cuelgue
            Say(Dropper, T("{0}  copiado", text), 1.6);
        }

        /// <summary>Windows da los colores al revés: azul, verde y rojo.</summary>
        internal static string Hex(uint color) => $"#{color & 0xFF:X2}{color >> 8 & 0xFF:X2}{color >> 16 & 0xFF:X2}";

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int how);
        [DllImport("user32.dll", EntryPoint = "PostMessageW")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message, IntPtr wParam, string lParam, uint flags, uint milliseconds, out IntPtr result);
        [DllImport("kernel32.dll")] private static extern uint SetThreadExecutionState(uint state);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc, int x, int y);
    }
}
