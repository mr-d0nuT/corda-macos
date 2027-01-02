using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace CordaWin
{
    /// <summary>
    /// Lee los dedos de un panel táctil de precisión y avisa de los gestos de los bordes y de los grabados. Sin nadie
    /// tocándolo no gasta nada: es Windows quien avisa. Los paneles antiguos, que se presentan como un
    /// ratón, no dicen dónde están los dedos, y ahí no se puede.
    /// </summary>
    internal sealed class Touchpad : IDisposable
    {
        private const int WmInput = 0x00FF;
        private const ushort Generic = 0x01, Digitizer = 0x0D;
        private const ushort TouchpadUsage = 0x05, X = 0x30, Y = 0x31;
        private const ushort Tip = 0x42, Confidence = 0x47, ContactId = 0x51, ContactCount = 0x54;
        private const uint Remove = 0x01, EvenInBackground = 0x100;
        private const uint RawInputData = 0x10000003, PreparsedData = 0x20000005, DeviceInfo = 0x2000000B;
        private const uint TypeHid = 2;
        private const int Ok = 0x00110000;
        private const int Input = 0;

        /// <summary>Lo que se sabe de un panel: cómo leer sus avisos y cuánto mide.</summary>
        private sealed class Pad
        {
            public byte[] Preparsed;
            public readonly List<ushort> FingerSlots = new List<ushort>();
            public ushort CountSlot;
            public double MinX, MinY, SpanX, SpanY, Width, Height;
            public EdgeGestures Gestures;
            public StepReader Steps;
            public readonly FingerFrames Frames = new FingerFrames();
        }

        private readonly Dictionary<IntPtr, Pad> _pads = new Dictionary<IntPtr, Pad>();
        private readonly Action<EdgeEvent> _onEvent;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private HwndSource _window;
        private EdgeSettings _settings = new EdgeSettings();
        private bool _wantsSteps, _wantsFingers;
        private int _fewest = 3;
        private double _typedAt = double.NegativeInfinity;

        /// <summary>Para los gestos grabados.</summary>
        public event Action<StepEvent> StepRead;
        /// <summary>Dónde está cada dedo, para enseñarlo mientras se graba, y lo que mide el panel.</summary>
        public event Action<List<Finger>, double, double> FingersMoved;

        public Touchpad(Action<EdgeEvent> onEvent) => _onEvent = onEvent;

        public static bool IsPresent
        {
            get
            {
                try
                {
                    uint count = 0, size = (uint)Marshal.SizeOf<Device>();
                    GetRawInputDeviceList(null, ref count, size);
                    if (count == 0) return false;
                    Device[] devices = new Device[count];
                    uint found = GetRawInputDeviceList(devices, ref count, size);
                    if (found == uint.MaxValue) return false;
                    for (int i = 0; i < found; i++)
                        if (devices[i].Type == TypeHid && IsTouchpad(devices[i].Handle)) return true;
                }
                catch { }
                return false;
            }
        }

        private static bool IsTouchpad(IntPtr device)
        {
            byte[] info = new byte[32];
            BitConverter.GetBytes(info.Length).CopyTo(info, 0);
            uint size = (uint)info.Length;
            uint read = GetRawInputDeviceInfo(device, DeviceInfo, info, ref size);
            return read != uint.MaxValue && read > 0 && BitConverter.ToUInt16(info, 20) == Digitizer && BitConverter.ToUInt16(info, 22) == TouchpadUsage;
        }

        // ---------------------------------------------------------------- encender y apagar

        /// <param name="steps">Hay gestos grabados que reconocer.</param>
        /// <param name="fewest">Los dedos a partir de los que hay que mirar.</param>
        /// <param name="fingers">Se está grabando uno.</param>
        public void Apply(EdgeSettings settings, bool steps, int fewest, bool fingers)
        {
            (_settings, _wantsSteps, _wantsFingers) = (settings, steps || fingers, fingers);
            _fewest = fingers ? 1 : fewest;
            foreach (Pad pad in _pads.Values)
            {
                if (pad == null) continue;
                pad.Gestures.Use(settings);
                pad.Steps.Fewest = _fewest;
            }
            bool needed = settings.Enabled || steps || fingers;
            if (needed && _window == null) Listen();
            else if (!needed) Dispose();
        }

        private void Listen()
        {
            _window = new HwndSource(new HwndSourceParameters("Corda.PanelTactil") { WindowStyle = 0, ParentWindow = new IntPtr(-3) });
            _window.AddHook(OnMessage);
            Register(EvenInBackground, _window.Handle);
        }

        private static void Register(uint flags, IntPtr window)
        {
            Registration[] wanted = { new Registration { Page = Digitizer, Usage = TouchpadUsage, Flags = flags, Window = window } };
            RegisterRawInputDevices(wanted, 1, (uint)Marshal.SizeOf<Registration>());
        }

        public void Dispose()
        {
            if (_window == null) return;
            Register(Remove, IntPtr.Zero);
            _window.Dispose();
            _window = null;
            _pads.Clear();
        }

        // ---------------------------------------------------------------- lectura

        private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // Sin marcarlo como atendido: Windows aún tiene que recoger lo suyo.
            if (message == WmInput)
            {
                try { Read(lParam); }
                catch { }   // un aviso que no se entiende se pasa por alto
            }
            return IntPtr.Zero;
        }

        private void Read(IntPtr input)
        {
            uint header = (uint)(8 + 2 * IntPtr.Size), size = 0;
            GetRawInputData(input, RawInputData, null, ref size, header);
            if (size <= header + 8) return;
            byte[] data = new byte[size];
            if (GetRawInputData(input, RawInputData, data, ref size, header) == uint.MaxValue || BitConverter.ToUInt32(data, 0) != TypeHid) return;
            IntPtr device = IntPtr.Size == 8 ? new IntPtr(BitConverter.ToInt64(data, 8)) : new IntPtr(BitConverter.ToInt32(data, 8));
            if (!_pads.TryGetValue(device, out Pad pad)) _pads[device] = pad = Open(device);
            if (pad == null) return;

            WatchKeys();
            int length = BitConverter.ToInt32(data, (int)header), reports = BitConverter.ToInt32(data, (int)header + 4);
            for (int i = 0; i < reports; i++)
            {
                byte[] report = new byte[length];
                Array.Copy(data, (int)header + 8 + i * length, report, 0, length);
                List<Finger> fingers = Fingers(pad, report);
                if (fingers == null) continue;
                foreach (EdgeEvent e in pad.Gestures.Feed(fingers, _clock.Elapsed.TotalSeconds)) _onEvent(e);
                if (_wantsSteps) foreach (StepEvent e in pad.Steps.Feed(fingers, _clock.Elapsed.TotalSeconds)) StepRead?.Invoke(e);
                if (_wantsFingers) FingersMoved?.Invoke(fingers, pad.Width, pad.Height);
            }
        }

        private static List<Finger> Fingers(Pad pad, byte[] report)
        {
            List<(Finger, bool)> slots = new List<(Finger, bool)>();
            foreach (ushort slot in pad.FingerSlots)
            {
                if (!Value(pad, report, Generic, slot, X, out uint x) || !Value(pad, report, Generic, slot, Y, out uint y)) continue;
                Value(pad, report, Digitizer, slot, ContactId, out uint id);
                (bool down, bool sure) = Pressed(pad, report, slot);
                // Windows cuenta hacia abajo desde arriba.
                slots.Add((new Finger((int)id, (x - pad.MinX) / pad.SpanX * pad.Width, pad.Height - (y - pad.MinY) / pad.SpanY * pad.Height, !sure), down));
            }
            if (!Value(pad, report, Digitizer, pad.CountSlot, ContactCount, out uint count)) return null;
            return pad.Frames.Add((int)count, slots);
        }

        private static bool Value(Pad pad, byte[] report, ushort page, ushort slot, ushort usage, out uint value)
        {
            return HidP_GetUsageValue(Input, page, slot, usage, out value, pad.Preparsed, report, (uint)report.Length) == Ok;
        }

        /// <summary>Si el dedo está apoyado, y si el panel cree que es un dedo y no la palma.</summary>
        private static (bool Down, bool Sure) Pressed(Pad pad, byte[] report, ushort slot)
        {
            ushort[] usages = new ushort[16];
            uint count = (uint)usages.Length;
            if (HidP_GetUsages(Input, Digitizer, slot, usages, ref count, pad.Preparsed, report, (uint)report.Length) != Ok) return (false, true);
            int all = (int)Math.Min(count, (uint)usages.Length);
            return (Array.IndexOf(usages, Tip, 0, all) >= 0, Array.IndexOf(usages, Confidence, 0, all) >= 0);
        }

        /// <summary>Null si no es un panel táctil que se entienda.</summary>
        private Pad Open(IntPtr device)
        {
            if (!IsTouchpad(device)) return null;
            uint size = 0;
            GetRawInputDeviceInfo(device, PreparsedData, null, ref size);
            if (size == 0) return null;
            Pad pad = new Pad { Preparsed = new byte[size] };
            if (GetRawInputDeviceInfo(device, PreparsedData, pad.Preparsed, ref size) == uint.MaxValue) return null;

            byte[] about = new byte[64];
            if (HidP_GetCaps(pad.Preparsed, about) != Ok) return null;
            ushort count = BitConverter.ToUInt16(about, 48);
            if (count == 0) return null;
            ValueCaps[] values = new ValueCaps[count];
            if (HidP_GetValueCaps(Input, values, ref count, pad.Preparsed) != Ok) return null;
            foreach (ValueCaps v in values)
            {
                if (v.UsagePage == Digitizer && v.Usage == ContactCount) pad.CountSlot = v.LinkCollection;
                if (v.UsagePage != Generic || v.LogicalMax <= v.LogicalMin) continue;
                double span = v.LogicalMax - v.LogicalMin;
                double length = Millimetres(v);
                if (v.Usage == X)
                {
                    pad.FingerSlots.Add(v.LinkCollection);
                    (pad.MinX, pad.SpanX, pad.Width) = (v.LogicalMin, span, length > 0 ? length : 105);
                }
                else if (v.Usage == Y) (pad.MinY, pad.SpanY, pad.Height) = (v.LogicalMin, span, length > 0 ? length : 65);
            }
            if (pad.FingerSlots.Count == 0 || pad.SpanY == 0) return null;
            pad.Gestures = new EdgeGestures(_settings, pad.Width, pad.Height) { IsBusy = () => IsBusy() || _settings.NeedsKey && GetAsyncKeyState(Shift) >= 0 };
            pad.Steps = new StepReader { IsBusy = IsBusy, Fewest = _fewest };
            return pad;
        }

        /// <summary>Cuánto mide, si el panel lo dice y es creíble; si no, 0.</summary>
        private static double Millimetres(ValueCaps v)
        {
            double unit = v.Units == 0x11 ? 10 : v.Units == 0x13 ? 25.4 : 0;    // centímetros o pulgadas
            int power = (int)(v.UnitsExponent & 0xF);
            if (power > 7) power -= 16;
            double length = (v.PhysicalMax - (double)v.PhysicalMin) * unit * Math.Pow(10, power);
            return length >= 25 && length <= 300 ? length : 0;
        }

        /// <summary>Mientras se desliza hay que llamarlo de vez en cuando, por si el panel deja de contar.</summary>
        public void Expire()
        {
            foreach (Pad pad in new List<Pad>(_pads.Values))
                if (pad != null) foreach (EdgeEvent e in pad.Gestures.Expire(_clock.Elapsed.TotalSeconds)) _onEvent(e);
        }

        // ---------------------------------------------------------------- lo demás que se está haciendo

        /// <summary>Solo mira si hay alguna tecla pulsada, y solo mientras se toca el panel. No importa cuál.</summary>
        private void WatchKeys()
        {
            for (int key = 0x08; key <= 0xFE; key++)
            {
                bool modifier = key >= 0x10 && key <= 0x12 || key >= 0xA0 && key <= 0xA5;
                if (modifier || GetAsyncKeyState(key) >= 0) continue;
                _typedAt = _clock.Elapsed.TotalSeconds;
                return;
            }
        }

        private const int Shift = 0x10;

        private bool IsBusy() => _clock.Elapsed.TotalSeconds - _typedAt < 0.4 || Native.IsMouseButtonDown();

        // ---------------------------------------------------------------- Windows

        [StructLayout(LayoutKind.Sequential)]
        private struct Device { public IntPtr Handle; public uint Type; }

        [StructLayout(LayoutKind.Sequential)]
        private struct Registration { public ushort Page, Usage; public uint Flags; public IntPtr Window; }

        /// <summary>HIDP_VALUE_CAPS, solo con lo que se usa.</summary>
        [StructLayout(LayoutKind.Explicit, Size = 72)]
        internal struct ValueCaps
        {
            [FieldOffset(0)] public ushort UsagePage;
            [FieldOffset(6)] public ushort LinkCollection;
            [FieldOffset(32)] public uint UnitsExponent;
            [FieldOffset(36)] public uint Units;
            [FieldOffset(40)] public int LogicalMin;
            [FieldOffset(44)] public int LogicalMax;
            [FieldOffset(48)] public int PhysicalMin;
            [FieldOffset(52)] public int PhysicalMax;
            [FieldOffset(56)] public ushort Usage;
        }

        [DllImport("user32.dll")] private static extern uint GetRawInputDeviceList([Out] Device[] devices, ref uint count, uint size);
        [DllImport("user32.dll", EntryPoint = "GetRawInputDeviceInfoW")] private static extern uint GetRawInputDeviceInfo(IntPtr device, uint what, [Out] byte[] data, ref uint size);
        [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint size);
        [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr input, uint what, [Out] byte[] data, ref uint size, uint header);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("hid.dll")] private static extern int HidP_GetCaps(byte[] preparsed, [Out] byte[] caps);
        [DllImport("hid.dll")] private static extern int HidP_GetValueCaps(int type, [Out] ValueCaps[] caps, ref ushort count, byte[] preparsed);
        [DllImport("hid.dll")] private static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, byte[] preparsed, byte[] report, uint length);
        [DllImport("hid.dll")] private static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint count, byte[] preparsed, byte[] report, uint length);
    }
}
