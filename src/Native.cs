using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CordaWin
{
    /// <summary>Lo que hay que pedirle directamente a Windows.</summary>
    internal static class Native
    {
        public const int WmHotkey = 0x0312;
        public const int WmClipboardUpdate = 0x031D;
        public const int WmMouseHWheel = 0x020E;
        public const uint ModAlt = 0x0001;
        public const uint ModControl = 0x0002;
        public const uint ModNoRepeat = 0x4000;

        private const int ExtendedStyle = -20;
        private const int StyleTransparent = 0x00000020;
        private const int StyleToolWindow = 0x00000080;
        private const int StyleNoActivate = 0x08000000;

        [StructLayout(LayoutKind.Sequential)]
        public struct ScreenPoint { public int X; public int Y; }

        /// <summary>
        /// Al cerrarse el proceso, lo que usa Windows para dibujar los PDF falla al soltar la
        /// tarjeta gráfica. Se sale sin pasar por ahí, cuando ya no queda nada nuestro por
        /// hacer: .NET avisa después de esperar a los hilos que mueven o copian archivos.
        /// </summary>
        public static void SkipWindowsCleanup()
        {
            AppDomain.CurrentDomain.ProcessExit += (s, e) => TerminateProcess(GetCurrentProcess(), (uint)Environment.ExitCode);
        }

        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr process, uint code);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll")] public static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out ScreenPoint point);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
        [DllImport("shell32.dll")] private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        /// <summary>Fuera de Alt+Tab. Con clickThrough, además, los clics llegan a lo que haya debajo.</summary>
        public static void MakeOverlay(IntPtr hwnd, bool clickThrough)
        {
            int style = GetWindowLong(hwnd, ExtendedStyle) | StyleToolWindow;
            if (clickThrough) style |= StyleTransparent | StyleNoActivate;
            SetWindowLong(hwnd, ExtendedStyle, style);
        }

        /// <summary>Por encima también de lo que ya esté siempre visible, como un vídeo a pantalla completa. No quita el foco.</summary>
        public static void Raise(IntPtr hwnd)
        {
            const uint noSize = 0x1, noMove = 0x2, noActivate = 0x10;
            SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, noSize | noMove | noActivate);
        }

        /// <summary>Algún botón del ratón está pulsado, en cualquier programa.</summary>
        public static bool IsMouseButtonDown() => GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;

        public static bool IsControlDown() => GetAsyncKeyState(0x11) < 0;

        /// <summary>Hay un juego, un vídeo o una presentación a pantalla completa.</summary>
        public static bool IsFullScreenBusy()
        {
            const int busy = 2, direct3D = 3, presentation = 4;
            return SHQueryUserNotificationState(out int state) == 0 &&
                   (state == busy || state == direct3D || state == presentation);
        }

        /// <summary>La carpeta de capturas de Windows, aunque se haya movido o la gestione OneDrive.</summary>
        public static string ScreenshotsFolder()
        {
            Guid id = new Guid("B7BEDE81-DF94-4682-A7D8-57A52620B86F");
            int result = SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out IntPtr buffer);
            try
            {
                return result == 0 ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally
            {
                Marshal.FreeCoTaskMem(buffer);
            }
        }
    }

    /// <summary>Ventana invisible que recibe los avisos del portapapeles y los atajos globales.</summary>
    internal sealed class SystemMessages : IDisposable
    {
        private readonly HwndSource _window;
        private int _hotkeys;

        public event Action ClipboardChanged;
        public event Action<int> HotkeyPressed;

        public SystemMessages()
        {
            HwndSourceParameters parameters = new HwndSourceParameters("Corda.Mensajes")
            {
                WindowStyle = 0,
                ParentWindow = new IntPtr(-3)   // HWND_MESSAGE
            };
            _window = new HwndSource(parameters);
            _window.AddHook(OnMessage);
            Native.AddClipboardFormatListener(_window.Handle);
        }

        /// <summary>Registra Ctrl + Alt + tecla. Devuelve false si otra aplicación ya lo usa.</summary>
        public bool AddHotkey(int id, char key)
        {
            _hotkeys = Math.Max(_hotkeys, id);
            return Native.RegisterHotKey(_window.Handle, id, Native.ModControl | Native.ModAlt | Native.ModNoRepeat, key);
        }

        private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message == Native.WmClipboardUpdate)
            {
                ClipboardChanged?.Invoke();
                handled = true;
            }
            else if (message == Native.WmHotkey)
            {
                HotkeyPressed?.Invoke(wParam.ToInt32());
                handled = true;
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            for (int id = 1; id <= _hotkeys; id++) Native.UnregisterHotKey(_window.Handle, id);
            Native.RemoveClipboardFormatListener(_window.Handle);
            _window.Dispose();
        }
    }
}
