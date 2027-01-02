using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>Lo que se enseña un momento mientras se regula algo. Sin nivel solo sale el texto.</summary>
    internal readonly record struct LevelNotice(string Symbol, string Text, double? Level = null);

    /// <summary>Convierte los gestos de los bordes en cambios. Lo que toca de Windows entra por fuera, y así se prueba.</summary>
    internal sealed class EdgeControls
    {
        /// <summary>En ajuste fino, cuatro veces más despacio.</summary>
        private const double FineStep = 0.25;
        /// <summary>La parte del lado que hay que recorrer para bajar o recoger la cuerda.</summary>
        private const double PullLength = 0.15;

        // Iconos de Windows
        internal const string Silent = "\uE74F", Quiet = "\uE993", Loud = "\uE767", Dim = "\uEC8A", Bright = "\uE706";
        private const string Forward = "\uE893", Back = "\uE892", Play = "\uE768";

        private readonly ILevels _levels;
        private readonly PointerHold _pointer;
        private EdgeSettings _settings = new EdgeSettings();
        private EdgeControl _active;
        private double _value;
        /// <summary>Dónde va el dedo que tira de la cuerda, y lo más arriba y lo más abajo que ha estado.</summary>
        private double _place, _top, _bottom;
        /// <summary>Lo último que ha hecho ese dedo: bajarla o recogerla.</summary>
        private bool? _down;

        public event Action<EdgeAction> ActionRequested;
        /// <summary>Verdadero para la siguiente.</summary>
        public event Action<bool> TrackRequested;
        /// <summary>Verdadero para bajar la cuerda.</summary>
        public event Action<bool> LinePulled;
        public event Action<LevelNotice> Noticed;
        /// <summary>Verdadero mientras dura el gesto.</summary>
        public event Action<bool> Sliding;
        public Func<bool> WantsFine = () => false;

        public EdgeControls(ILevels levels, PointerHold pointer)
        {
            _levels = levels;
            _pointer = pointer;
        }

        public void Apply(EdgeSettings settings)
        {
            _settings = settings;
            if (!settings.Enabled) Release();
        }

        public void Handle(EdgeEvent e)
        {
            switch (e.Kind)
            {
                case EdgeEventKind.Armed: _pointer.Remember(); break;
                case EdgeEventKind.Began: Begin(_settings.Control(e.Edge)); break;
                case EdgeEventKind.Moved: Move(e.Part); break;
                case EdgeEventKind.Ended: Release(); break;
                case EdgeEventKind.Swiped:
                    TrackRequested?.Invoke(e.Forward);
                    Noticed?.Invoke(e.Forward ? new LevelNotice(Forward, T("Siguiente")) : new LevelNotice(Back, T("Anterior")));
                    break;
                case EdgeEventKind.DoubleTapped: Act(_settings.Action(e.Spot)); break;
            }
        }

        private void Begin(EdgeControl control)
        {
            if (control == EdgeControl.Line)
            {
                _place = _top = _bottom = 0;
                _down = null;
                Grab(control);
                return;
            }
            if (!(_levels.Level(control) is double level))
            {
                Noticed?.Invoke(control == EdgeControl.Brightness
                    ? new LevelNotice(Dim, T("Esta pantalla no se deja regular"))
                    : new LevelNotice(Silent, T("Esta salida no deja cambiar el volumen")));
                return;
            }
            _value = level;
            Grab(control);
            Notice(control, level);
        }

        private void Grab(EdgeControl control)
        {
            _active = control;
            Sliding?.Invoke(true);
            if (_settings.HoldsPointer) _pointer.Hold();
        }

        /// <summary>Sin levantar el dedo se puede cambiar de idea: se cuenta desde donde ha dado la vuelta.</summary>
        private void Tug(double part)
        {
            _place += part;
            _top = Math.Max(_top, _place);
            _bottom = Math.Min(_bottom, _place);
            bool down = _top - _place >= PullLength, up = _place - _bottom >= PullLength;
            if (!down && !up) return;
            _top = _bottom = _place;
            if (_down == down) return;
            _down = down;
            LinePulled?.Invoke(down);
        }

        private void Move(double part)
        {
            if (_active == EdgeControl.None) return;
            if (_settings.HoldsPointer) _pointer.Hold();
            if (_active == EdgeControl.Line)
            {
                Tug(part);
                return;
            }
            double value = Math.Min(1, Math.Max(0, _value + part * (_settings.Fine || WantsFine() ? FineStep : 1)));
            if (value == _value) return;
            bool up = value > _value;
            _value = value;
            _levels.Set(_active, value);
            if (_active == EdgeControl.Volume && up && _levels.Muted == true) _levels.Muted = false;
            Notice(_active, value);
        }

        private void Release()
        {
            if (_active == EdgeControl.None) return;
            _active = EdgeControl.None;
            _pointer.Release();
            Sliding?.Invoke(false);
        }

        private void Act(EdgeAction action)
        {
            switch (action)
            {
                case EdgeAction.None: return;
                case EdgeAction.Mute:
                    if (!(_levels.Muted is bool muted))
                    {
                        Noticed?.Invoke(new LevelNotice(Silent, T("Esta salida no deja cambiar el volumen")));
                        return;
                    }
                    _levels.Muted = !muted;
                    Notice(EdgeControl.Volume, _levels.Level(EdgeControl.Volume) ?? 0);
                    return;
                case EdgeAction.PlayPause: Noticed?.Invoke(new LevelNotice(Play, T("Reproducir o pausar"))); break;
                case EdgeAction.NextTrack: Noticed?.Invoke(new LevelNotice(Forward, T("Siguiente"))); break;
                case EdgeAction.PreviousTrack: Noticed?.Invoke(new LevelNotice(Back, T("Anterior"))); break;
            }
            ActionRequested?.Invoke(action);
        }

        private void Notice(EdgeControl control, double level)
        {
            string percent = Math.Round(level * 100) + " %";
            if (control == EdgeControl.Brightness)
            {
                Noticed?.Invoke(new LevelNotice(level < 0.5 ? Dim : Bright, percent, level));
                return;
            }
            bool muted = _levels.Muted == true;
            Noticed?.Invoke(new LevelNotice(muted || level == 0 ? Silent : level < 0.5 ? Quiet : Loud, muted ? T("Silencio") : percent, level));
        }
    }

    /// <summary>Deja el puntero donde estaba mientras el dedo recorre un borde.</summary>
    internal class PointerHold
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Area { public int Left, Top, Right, Bottom; }

        private Native.ScreenPoint _place;
        private Area _before;
        private bool _holding;

        /// <summary>Al apoyar el dedo, porque hasta saber si es un gesto el puntero ya se ha movido un poco.</summary>
        public virtual void Remember() => Native.GetCursorPos(out _place);

        public virtual void Hold()
        {
            if (!_holding) GetClipCursor(out _before);
            _holding = true;
            // Se repite en cada paso: Windows lo suelta al cambiar de ventana.
            Area here = new Area { Left = _place.X, Top = _place.Y, Right = _place.X + 1, Bottom = _place.Y + 1 };
            ClipCursor(ref here);
        }

        public virtual void Release()
        {
            if (!_holding) return;
            _holding = false;
            ClipCursor(ref _before);
        }

        [DllImport("user32.dll")] private static extern bool ClipCursor(ref Area area);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out Area area);
    }

    /// <summary>Une el panel táctil, lo que hacen sus bordes y los gestos grabados, y el aviso en pantalla.</summary>
    internal sealed class TouchpadEdges : IDisposable
    {
        private readonly EdgeControls _controls;
        private readonly Touchpad _touchpad;
        private readonly LevelPanel _panel = new LevelPanel();
        private readonly DispatcherTimer _watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };

        private readonly GestureChain _chain = new GestureChain();
        private readonly DispatcherTimer _waiting = new DispatcherTimer { Interval = TimeSpan.FromSeconds(GestureChain.Pause) };
        private EdgeSettings _settings = new EdgeSettings();
        private CustomGesture[] _gestures = Array.Empty<CustomGesture>();
        private GestureWindow _recording;

        public GestureRunner Runner { get; } = new GestureRunner();

        public event Action LineRequested;
        public event Action SearchRequested;
        public event Action<bool> LinePulled;

        public TouchpadEdges()
        {
            _controls = new EdgeControls(new SystemLevels(), new PointerHold()) { WantsFine = () => Native.IsControlDown() };
            _touchpad = new Touchpad(e => { if (_recording == null) _controls.Handle(e); });
            _controls.Noticed += notice => _panel.Show(notice);
            Runner.Noticed += _panel.Show;
            _touchpad.StepRead += e =>
            {
                if (_recording != null) _recording.Handle(e);
                else Follow(e);
            };
            _touchpad.FingersMoved += (fingers, width, height) => _recording?.HandleFingers(fingers, width, height);
            _waiting.Tick += (s, e) =>
            {
                _waiting.Stop();
                Finish(_chain.Settle());
            };
            _controls.TrackRequested += next => { if (next) SystemCommand.Next(); else SystemCommand.Previous(); };
            _controls.ActionRequested += Run;
            _controls.LinePulled += down => LinePulled?.Invoke(down);
            // Mientras se desliza se comprueba que el dedo sigue ahí; si no, el puntero se quedaría quieto.
            _watch.Tick += (s, e) => _touchpad.Expire();
            _controls.Sliding += on => _watch.IsEnabled = on;
        }

        public void Apply(EdgeSettings settings, IEnumerable<CustomGesture> gestures)
        {
            _settings = settings;
            _gestures = gestures.Where(g => g.Enabled && g.IsKnown()).ToArray();
            _chain.Use(_gestures.Select(g => g.Parsed()));
            _controls.Apply(settings);
            Listen();
        }

        private void Listen() => _touchpad.Apply(_settings, _gestures.Length > 0, StepReader.FewestFor(_gestures.Select(g => g.Parsed())), _recording != null);

        /// <summary>Mientras se graba un gesto, lo que pasa en el panel va a esa ventana y no hace nada más. Null al terminar.</summary>
        public void Record(GestureWindow window)
        {
            _recording = window;
            Listen();
        }

        public void Dispose()
        {
            _recording = null;
            Apply(new EdgeSettings(), Array.Empty<CustomGesture>());
            Runner.Dispose();
        }

        // ---------------------------------------------------------------- gestos grabados

        private void Follow(StepEvent e)
        {
            _waiting.Stop();
            // Al apoyar los dedos quizá siga la cadena: se sabrá al levantarlos, o enseguida si no es nada.
            if (e.Kind == StepEventKind.Step) _chain.Add(e.Step).ForEach(Finish);
            else if (e.Kind != StepEventKind.Began) Finish(_chain.Settle());
        }

        private void Finish(int found)
        {
            if (found == GestureChain.Wait) _waiting.Start();
            else if (found != GestureChain.None) Runner.Run(_gestures[found]);
        }

        // ---------------------------------------------------------------- bordes

        private void Run(EdgeAction action)
        {
            switch (action)
            {
                case EdgeAction.PlayPause: SystemCommand.TogglePlayback(); break;
                case EdgeAction.NextTrack: SystemCommand.Next(); break;
                case EdgeAction.PreviousTrack: SystemCommand.Previous(); break;
                case EdgeAction.ShowLine: LineRequested?.Invoke(); break;
                case EdgeAction.SearchLine: SearchRequested?.Invoke(); break;
                case EdgeAction.TaskView: SystemCommand.TaskView(); break;
                case EdgeAction.ScreenSaver: SystemCommand.ScreenSaver(); break;
                case EdgeAction.SleepScreen: SystemCommand.SleepScreen(); break;
                case EdgeAction.Lock: SystemCommand.Lock(); break;
            }
        }
    }
}
