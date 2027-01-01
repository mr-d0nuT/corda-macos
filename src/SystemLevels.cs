using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace CordaWin
{
    /// <summary>El volumen y la luz de la pantalla, de 0 a 1.</summary>
    internal interface ILevels
    {
        /// <summary>Null si no se puede regular.</summary>
        double? Level(EdgeControl control);
        void Set(EdgeControl control, double level);
        /// <summary>Null si no se puede silenciar.</summary>
        bool? Muted { get; set; }
    }

    internal sealed class SystemLevels : ILevels
    {
        private readonly Brightness _brightness = new Brightness();

        public double? Level(EdgeControl control)
        {
            if (control == EdgeControl.Brightness) return _brightness.Read();
            if (control != EdgeControl.Volume) return null;
            return WithVolume(volume => { volume.GetMasterVolumeLevelScalar(out float level); return (double?)level; });
        }

        public void Set(EdgeControl control, double level)
        {
            if (control == EdgeControl.Brightness) _brightness.Write(level);
            else if (control == EdgeControl.Volume)
                WithVolume(volume => { volume.SetMasterVolumeLevelScalar((float)level, Guid.Empty); return (bool?)true; });
        }

        public bool? Muted
        {
            get => WithVolume(volume => { volume.GetMute(out bool muted); return (bool?)muted; });
            set => WithVolume(volume => { volume.SetMute(value == true, Guid.Empty); return (bool?)true; });
        }

        /// <summary>Null si no hay micrófono.</summary>
        public static bool? MicrophoneMuted
        {
            get => WithVolume(volume => { volume.GetMute(out bool muted); return (bool?)muted; }, 1);
            set => WithVolume(volume => { volume.SetMute(value == true, Guid.Empty); return (bool?)true; }, 1);
        }

        /// <summary>Por dónde suena el equipo, también en las llamadas.</summary>
        public static void UseOutput(string id)
        {
            object policy = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9"), true));
            try { for (int role = 0; role < 3; role++) ((IPolicyConfig)policy).SetDefaultEndpoint(id, role); }
            finally { Marshal.ReleaseComObject(policy); }
        }

        /// <summary>Se pregunta cada vez por la salida de sonido: puede haberse conectado unos auriculares.</summary>
        /// <param name="flow">0 para lo que suena y 1 para lo que escucha.</param>
        private static T? WithVolume<T>(Func<IAudioEndpointVolume, T?> use, int flow = 0) where T : struct
        {
            object enumerator = null, device = null, volume = null;
            try
            {
                enumerator = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), true));
                ((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(flow, 1, out IMMDevice output);
                device = output;
                output.Activate(typeof(IAudioEndpointVolume).GUID, 1, IntPtr.Zero, out volume);
                return use((IAudioEndpointVolume)volume);
            }
            catch
            {
                return null;    // sin salida de sonido
            }
            finally
            {
                foreach (object used in new[] { volume, device, enumerator }) if (used != null) Marshal.ReleaseComObject(used);
            }
        }

        // Los métodos van en el orden de Windows; los que no se usan solo guardan el sitio.

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int state, out IntPtr devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            void Activate(in Guid id, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        }

        /// <summary>Windows no publica cómo se cambia de salida; es lo que usa su propio panel de sonido.</summary>
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            void GetMixFormat();
            void GetDeviceFormat();
            void ResetDeviceFormat();
            void SetDeviceFormat();
            void GetProcessingPeriod();
            void SetProcessingPeriod();
            void GetShareMode();
            void SetShareMode();
            void GetPropertyValue();
            void SetPropertyValue();
            void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr notify);
            void UnregisterControlChangeNotify(IntPtr notify);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float level, in Guid context);
            void SetMasterVolumeLevelScalar(float level, in Guid context);
            void GetMasterVolumeLevel(out float level);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel, float level, in Guid context);
            void SetChannelVolumeLevelScalar(uint channel, float level, in Guid context);
            void GetChannelVolumeLevel(uint channel, out float level);
            void GetChannelVolumeLevelScalar(uint channel, out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, in Guid context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        }

        /// <summary>
        /// La luz se regula con el mismo servicio de Windows que usa su deslizador, y solo en la
        /// pantalla del portátil. Es lento: va en su propio hilo, y de los cambios seguidos se hace el último.
        /// </summary>
        internal sealed class Brightness
        {
            private readonly BlockingCollection<Action> _work = new BlockingCollection<Action>();
            private bool _started;
            private int _wanted = -1;

            public double? Read()
            {
                Task<double?> reading = Run(() =>
                {
                    foreach (object screen in Find("WMI", "WmiMonitorBrightness"))
                        return Convert.ToDouble(Call(screen, "CurrentBrightness", BindingFlags.GetProperty)) / 100;
                    return (double?)null;
                });
                return reading.Wait(700) ? reading.Result : null;
            }

            public void Write(double level)
            {
                if (Interlocked.Exchange(ref _wanted, (int)Math.Round(level * 100)) >= 0) return;   // ya hay uno esperando
                Run(() =>
                {
                    int wanted = Interlocked.Exchange(ref _wanted, -1);
                    foreach (object screen in Find("WMI", "WmiMonitorBrightnessMethods"))
                        Call(screen, "WmiSetBrightness", BindingFlags.InvokeMethod, 0, wanted);
                    return true;
                });
            }

            /// <summary>Lo que Windows sabe de su propio equipo (WMI).</summary>
            internal static IEnumerable Find(string group, string name)
            {
                return (IEnumerable)Call(Marshal.BindToMoniker(@"winmgmts:\\.\root\" + group), "InstancesOf", BindingFlags.InvokeMethod, name);
            }

            internal static object Call(object target, string name, BindingFlags how, params object[] values)
            {
                return target.GetType().InvokeMember(name, how, null, target, values);
            }

            private Task<T> Run<T>(Func<T> work)
            {
                if (!_started)
                {
                    _started = true;
                    Thread thread = new Thread(() => { foreach (Action next in _work.GetConsumingEnumerable()) next(); }) { IsBackground = true };
                    thread.SetApartmentState(ApartmentState.STA);
                    thread.Start();
                }
                TaskCompletionSource<T> done = new TaskCompletionSource<T>();
                _work.Add(() =>
                {
                    try { done.SetResult(work()); }
                    catch { done.SetResult(default); }  // un ordenador de sobremesa, por ejemplo
                });
                return done.Task;
            }
        }
    }

    /// <summary>Órdenes que ya sabe hacer Windows.</summary>
    internal static class SystemCommand
    {
        private const byte NextTrack = 0xB0, PreviousTrack = 0xB1, PlayPause = 0xB3, WindowsKey = 0x5B, Tab = 0x09, Shift = 0x10, Home = 0x24;
        private const uint Extended = 1, KeyUp = 2, SysCommand = 0x0112;

        public static void Next() => Press(NextTrack);
        public static void Previous() => Press(PreviousTrack);
        public static void TogglePlayback() => Press(PlayPause);
        public static void TaskView() => Press(WindowsKey, Tab);
        public static void ShowDesktop() => Press(WindowsKey, (byte)'D');
        public static void StartMenu() => Press(WindowsKey);
        public static void MinimizeOthers() => Press(WindowsKey, Home);
        public static void QuickSettings() => Press(WindowsKey, (byte)'A');
        public static void Snip() => Press(WindowsKey, Shift, (byte)'S');
        public static void Lock() => LockWorkStation();
        public static void ScreenSaver() => DefWindowProc(GetDesktopWindow(), SysCommand, new IntPtr(0xF140), IntPtr.Zero);
        public static void SleepScreen() => DefWindowProc(GetDesktopWindow(), SysCommand, new IntPtr(0xF170), new IntPtr(2));

        public static void Press(params byte[] keys)
        {
            foreach (byte key in keys) keybd_event(key, 0, Kind(key), UIntPtr.Zero);
            for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, Kind(keys[i]) | KeyUp, UIntPtr.Zero);
        }

        /// <summary>Las flechas y sus vecinas: sin esto, Windows las toma por las del teclado numérico.</summary>
        private static uint Kind(byte key) => key >= 0x21 && key <= 0x2E || key == WindowsKey ? Extended : 0;

        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] private static extern bool LockWorkStation();
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll", EntryPoint = "DefWindowProcW")] private static extern IntPtr DefWindowProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    }
}
