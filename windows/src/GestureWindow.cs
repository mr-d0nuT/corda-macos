using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>Graba un gesto y deja elegir qué hace, o cambia lo que hace uno ya grabado.</summary>
    internal sealed class GestureWindow : Window
    {
        /// <summary>El panel táctil con los dedos y el rastro que dejan; ya grabado, el gesto.</summary>
        internal sealed class PadView : FrameworkElement
        {
            public double PadWidth = 105, PadHeight = 65;
            public List<Finger> Fingers = new List<Finger>();
            /// <summary>Por el orden en que se apoyaron los dedos y el número de cada uno.</summary>
            public readonly Dictionary<(int, int), List<Point>> Trails = new Dictionary<(int, int), List<Point>>();
            public GestureStep[] Steps = Array.Empty<GestureStep>();
            public string Hint = "";

            protected override void OnRender(DrawingContext dc)
            {
                Rect pad = new Rect(1, 1, ActualWidth - 2, ActualHeight - 2);
                double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
                Color blue = Theme.IsLight ? Theme.Accent : Color.FromRgb(120, 164, 226);
                dc.PushClip(new RectangleGeometry(new Rect(RenderSize), 16, 16));
                dc.DrawRoundedRectangle(Theme.Brush(Theme.Field), new Pen(Theme.Brush(Theme.Outline), 1.5), pad, 16, 16);
                if (Steps.Length > 0)
                {
                    DrawSteps(dc, pad, blue, dpi);
                    dc.Pop();
                    return;
                }

                Point Place(Point p) => new Point(pad.X + p.X / PadWidth * pad.Width, pad.Bottom - p.Y / PadHeight * pad.Height);
                Pen trace = new Pen(Theme.Brush(115, blue.R, blue.G, blue.B), 7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                foreach (List<Point> trail in Trails.Values)
                {
                    if (trail.Count < 2) continue;
                    StreamGeometry line = new StreamGeometry();
                    using (StreamGeometryContext path = line.Open())
                    {
                        path.BeginFigure(Place(trail[0]), false, false);
                        path.PolyLineTo(trail.Skip(1).Select(Place).ToList(), true, true);
                    }
                    dc.DrawGeometry(null, trace, line);
                }
                foreach (Finger finger in Fingers)
                {
                    Point center = Place(new Point(finger.X, finger.Y));
                    dc.DrawEllipse(Theme.Brush(60, blue.R, blue.G, blue.B), null, center, 22, 22);
                    dc.DrawEllipse(Theme.Brush(blue), null, center, 13, 13);
                }
                if (Fingers.Count == 0 && Trails.Count == 0)
                {
                    FormattedText hint = GarmentArt.Text(Hint, GarmentArt.Regular, 13, Theme.FaintInk, dpi, pad.Width - 60, 80);
                    dc.DrawText(hint, new Point(pad.X + (pad.Width - hint.Width) / 2, pad.Y + (pad.Height - hint.Height) / 2));
                }
                dc.Pop();
            }

            /// <summary>Un cuadro por paso: los dedos y, debajo, lo que hacen.</summary>
            private void DrawSteps(DrawingContext dc, Rect pad, Color blue, double dpi)
            {
                double cell = pad.Width / Steps.Length, half = pad.Y + pad.Height / 2;
                for (int i = 0; i < Steps.Length; i++)
                {
                    double middle = pad.X + cell * (i + 0.5);
                    for (int finger = 0; finger < Steps[i].Fingers; finger++)
                    {
                        double place = finger - (Steps[i].Fingers - 1) / 2.0;
                        dc.DrawEllipse(Theme.Brush(blue), null, new Point(middle + place * 18, half - 26 + place * place * 3), 7, 7);   // en arco, como los de una mano
                    }
                    string title = Steps[i].Title;
                    FormattedText text = GarmentArt.Text(title, GarmentArt.Strong, title.Length < 4 ? 28 : 15, Theme.Ink, dpi, cell - 8, 60);
                    dc.DrawText(text, new Point(middle - text.Width / 2, half + 30 - text.Height / 2));
                }
            }
        }

        private readonly PadView _pad = new PadView { Height = 250 };
        private readonly TextBlock _heading = Label(16, true), _steps = Label(15, true), _advice = Label(12, false), _chosen = Label(13, false);
        private readonly ComboBox _actions = new ComboBox { Height = 30 }, _apps = new ComboBox { Height = 30, IsTextSearchEnabled = true }, _minutes = new ComboBox { Height = 30, Width = 180, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBox _web = Field(), _keys = Field();
        private readonly CheckBox _windowsKey = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
        private readonly StackPanel _files = new StackPanel { Orientation = Orientation.Horizontal };
        private readonly DockPanel _keysRow = new DockPanel();
        private readonly Button _again, _save;
        private readonly DispatcherTimer _waiting = new DispatcherTimer { Interval = TimeSpan.FromSeconds(GestureRecorder.Pause) };
        /// <summary>Lo que se queda un trazo a la vista: una cruz son dos rayas.</summary>
        private readonly DispatcherTimer _fading = new DispatcherTimer { Interval = TimeSpan.FromSeconds(StepReader.Between + 0.1) };
        private int _landings;

        private readonly CustomGesture _gesture;
        private readonly List<CustomGesture> _known;
        private string _detail, _detailName;
        private string _plainKeys = "", _plainKeysName = "";
        private bool _appsLoaded, _filling;

        /// <summary>Si hay que escuchar los dedos.</summary>
        public event Action<bool> Listening;
        public event Action<CustomGesture> Saved;

        internal GestureRecorder Recorder { get; private set; }
        internal bool CanSave => _save.IsEnabled;

        /// <param name="gesture">El que se va a cambiar, o null para grabar uno nuevo.</param>
        public GestureWindow(CustomGesture gesture, List<CustomGesture> known)
        {
            _gesture = gesture;
            _known = known;
            Recorder = new GestureRecorder(gesture?.Parsed());
            Title = gesture == null ? T("Grabar un gesto") : T("Cambiar un gesto");
            Width = 480;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.Brush(Theme.Surface);
            FontFamily = Theme.Font;

            _again = Theme.NewButton(T("Grabar otra vez"), 130, 32, false);
            _again.Click += (s, e) => RecordAgain();
            Button cancel = Theme.NewButton(T("Cancelar"), 96, 32, false);
            cancel.IsCancel = true;
            cancel.Click += (s, e) => Close();
            cancel.Margin = new Thickness(0, 0, 8, 0);
            _save = Theme.NewButton(T("Guardar"), 96, 32, true);
            _save.Click += (s, e) => Save();

            Fill();
            DockPanel buttons = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 16, 0, 0) };
            DockPanel.SetDock(_save, Dock.Right);
            DockPanel.SetDock(cancel, Dock.Right);
            foreach (Button button in new[] { _save, cancel, _again }) buttons.Children.Add(button);
            StackPanel column = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            _steps.HorizontalAlignment = HorizontalAlignment.Center;
            _steps.Margin = new Thickness(0, 10, 0, 4);
            _steps.MinHeight = 21;
            _heading.Margin = new Thickness(0, 0, 0, 12);
            _advice.TextWrapping = TextWrapping.Wrap;
            _advice.Height = 50;
            Grid detail = new Grid { Height = 32, Margin = new Thickness(0, 10, 0, 0) };
            foreach (UIElement choice in new UIElement[] { _files, _apps, _web, _keysRow, _minutes }) detail.Children.Add(choice);
            foreach (UIElement part in new UIElement[] { _heading, _pad, _steps, _advice, _actions, detail, buttons }) column.Children.Add(part);
            Content = column;

            _waiting.Tick += (s, e) => Settle();
            _fading.Tick += (s, e) =>
            {
                _fading.Stop();
                if (_waiting.IsEnabled) return;
                _pad.Trails.Clear();
                _pad.InvalidateVisual();
            };
            Loaded += (s, e) => Listening?.Invoke(Recorder.Now != GestureRecorder.Stage.Done);
            Closed += (s, e) =>
            {
                _waiting.Stop();
                _fading.Stop();
                Listening?.Invoke(false);
            };
            if (gesture?.Function() is GestureAction action)
            {
                (_detail, _detailName) = (gesture.Detail, gesture.DetailName);
                _filling = true;    // al ponerla no se borra lo que ya estaba elegido
                Select(_actions, action);
                _filling = false;
                PrepareDetail();
            }
            Refresh();
        }

        private static TextBlock Label(double size, bool strong) => new TextBlock
        {
            FontSize = size,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = Theme.Brush(Theme.Ink),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        private static TextBox Field() => new TextBox
        {
            Height = 30,
            Padding = new Thickness(6, 4, 6, 4),
            FontSize = 13,
            Background = Theme.Brush(Theme.Field),
            Foreground = Theme.Brush(Theme.Ink),
            CaretBrush = Theme.Brush(Theme.Ink),
            BorderBrush = Theme.Brush(Theme.Outline)
        };

        private static void Select(ComboBox list, object value) => list.SelectedItem = list.Items.OfType<ComboBoxItem>().FirstOrDefault(i => Equals(i.Tag, value));

        private void Fill()
        {
            _actions.Items.Add(new ComboBoxItem { Content = T("Elige qué hace…") });
            foreach ((string title, GestureAction[] actions) in GestureActions.Groups())
            {
                _actions.Items.Add(new ComboBoxItem { Content = title, IsEnabled = false, FontWeight = FontWeights.SemiBold });
                foreach (GestureAction action in actions) _actions.Items.Add(new ComboBoxItem { Content = GestureActions.Title(action), Tag = action, Padding = new Thickness(18, 3, 6, 3) });
            }
            _actions.SelectedIndex = 0;
            _actions.SelectionChanged += (s, e) => ActionChosen();
            foreach (int count in new[] { 1, 3, 5, 10, 15, 20, 25, 30, 45, 60, 90 }) _minutes.Items.Add(new ComboBoxItem { Content = T("{0} minutos", count), Tag = count.ToString() });
            _minutes.SelectionChanged += (s, e) => Take((_minutes.SelectedItem as ComboBoxItem)?.Tag as string, null);
            _apps.SelectionChanged += (s, e) => Take((_apps.SelectedItem as ComboBoxItem)?.Tag as string, (_apps.SelectedItem as ComboBoxItem)?.Content as string);
            _web.TextChanged += (s, e) => Take(_web.Text, null);

            Button file = Theme.NewButton(T("Elegir archivo…"), 120, 30, false), folder = Theme.NewButton(T("Elegir carpeta…"), 120, 30, false);
            file.Click += (s, e) =>
            {
                Microsoft.Win32.OpenFileDialog dialog = new Microsoft.Win32.OpenFileDialog();
                if (dialog.ShowDialog(this) == true) Take(dialog.FileName, Path.GetFileName(dialog.FileName));
            };
            folder.Click += (s, e) =>
            {
                Microsoft.Win32.OpenFolderDialog dialog = new Microsoft.Win32.OpenFolderDialog();
                if (dialog.ShowDialog(this) == true) Take(dialog.FolderName, dialog.SafeFolderName);
            };
            folder.Margin = new Thickness(8, 0, 10, 0);
            _chosen.MaxWidth = 170;
            foreach (UIElement part in new UIElement[] { file, folder, _chosen }) _files.Children.Add(part);

            _keys.IsReadOnly = true;
            _windowsKey.Content = T("Con la tecla Windows");
            _windowsKey.Foreground = Theme.Brush(Theme.Ink);
            _windowsKey.Click += (s, e) => TakeKeys();
            _keys.PreviewKeyDown += (s, e) => KeysPressed(e);
            DockPanel.SetDock(_windowsKey, Dock.Right);
            _keysRow.Children.Add(_windowsKey);
            _keysRow.Children.Add(_keys);
        }

        private void Take(string detail, string name)
        {
            if (_filling) return;
            (_detail, _detailName) = (detail, name);
            Refresh();
        }

        // ---------------------------------------------------------------- grabar

        public void HandleFingers(List<Finger> fingers, double width, double height)
        {
            if (Recorder.Now == GestureRecorder.Stage.Done) return;
            (_pad.PadWidth, _pad.PadHeight, _pad.Fingers) = (width, height, fingers);
            foreach (Finger finger in fingers)
            {
                if (!_pad.Trails.TryGetValue((_landings, finger.Id), out List<Point> trail)) _pad.Trails[(_landings, finger.Id)] = trail = new List<Point>();
                trail.Add(new Point(finger.X, finger.Y));
            }
            if (fingers.Count == 0 && _pad.Trails.Count > 0 && !_waiting.IsEnabled && !_fading.IsEnabled) _fading.Start();
            _pad.InvalidateVisual();
        }

        public void Handle(StepEvent e)
        {
            if (Recorder.Now == GestureRecorder.Stage.Done) return;
            bool going = _waiting.IsEnabled;
            _waiting.Stop();
            switch (e.Kind)
            {
                case StepEventKind.Began:
                    if (!going && !_fading.IsEnabled) _pad.Trails.Clear();
                    _fading.Stop();
                    _landings++;
                    return;
                case StepEventKind.Step:
                    Recorder.Add(e.Step);
                    Refresh();
                    break;
                case StepEventKind.Unclear:
                    Recorder.Attempt.Clear();
                    Refresh(T("No lo he entendido. Prueba con toques, o con movimientos rectos o en círculo."));
                    break;
                case StepEventKind.Scribble:
                    if (Recorder.Attempt.Count == 0) Refresh(T("Con un dedo solo valen estos dibujos, grandes y de una vez:") + "\n" + Symbols.Signs);
                    break;
            }
            if (Recorder.Attempt.Count > 0) _waiting.Start();
        }

        private void Settle()
        {
            _waiting.Stop();
            _pad.Trails.Clear();
            GestureRecorder.Outcome outcome = Recorder.Settle();
            Refresh(outcome switch
            {
                GestureRecorder.Outcome.Different => T("No ha salido igual las dos veces. Empieza de nuevo."),
                GestureRecorder.Outcome.Everyday => T("Con dos dedos, eso ya lo haces al usar el equipo y saltaría sin querer. Encadena dos pasos o más, y que alguno sea un toque, mantener o un círculo."),
                _ => null
            });
            if (outcome == GestureRecorder.Outcome.Confirmed) Listening?.Invoke(false);
        }

        private void RecordAgain()
        {
            _waiting.Stop();
            Recorder = new GestureRecorder();
            _pad.Trails.Clear();
            Refresh();
            Listening?.Invoke(true);
        }

        // ---------------------------------------------------------------- elegir qué hace

        private GestureAction? Chosen => (_actions.SelectedItem as ComboBoxItem)?.Tag as GestureAction?;
        private GestureNeed Need => Chosen is GestureAction action ? GestureActions.NeedOf(action) : GestureNeed.Nothing;

        internal void Choose(GestureAction action) => Select(_actions, action);

        private void ActionChosen()
        {
            if (_filling) return;
            (_detail, _detailName) = (null, null);
            PrepareDetail();
            Refresh();
            if (Need == GestureNeed.Web) _web.Focus();
            if (Need == GestureNeed.Keys) _keys.Focus();
        }

        private void PrepareDetail()
        {
            _filling = true;
            _web.Text = Need == GestureNeed.Web ? _detail ?? "" : "";
            if (Need == GestureNeed.Minutes) Select(_minutes, _detail ??= "5");
            if (Need == GestureNeed.Keys)
            {
                byte[] keys = GestureRunner.Keys(_detail);
                _windowsKey.IsChecked = keys.Contains(WindowsKey);
                _plainKeys = string.Join(",", keys.Where(k => k != WindowsKey));
                _plainKeysName = (_detailName ?? "").Replace("Win + ", "");
            }
            _filling = false;
            if (Need == GestureNeed.App) LoadApps();
        }

        private async void LoadApps()
        {
            if (!_appsLoaded)
            {
                _appsLoaded = true;
                _filling = true;
                _apps.Items.Add(new ComboBoxItem { Content = T("Buscando aplicaciones…") });
                _apps.SelectedIndex = 0;
                _filling = false;
                List<(string Name, string Id)> found = await GestureRunner.InstalledApps();
                _filling = true;
                _apps.Items.Clear();
                _apps.Items.Add(new ComboBoxItem { Content = T("Elige la aplicación…") });
                foreach ((string name, string id) in found) _apps.Items.Add(new ComboBoxItem { Content = name, Tag = id });
                _filling = false;
                if (Need != GestureNeed.App) return;
            }
            _filling = true;
            Select(_apps, _detail);
            if (_apps.SelectedItem == null) _apps.SelectedIndex = 0;
            _filling = false;
        }

        private const byte WindowsKey = 0x5B;

        /// <summary>La tecla Windows va aparte: al pulsarla de verdad se abriría el menú Inicio.</summary>
        private void KeysPressed(KeyEventArgs e)
        {
            Key key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None) return;    // para seguir con el teclado por la ventana
            e.Handled = true;
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None) return;
            List<string> codes = new List<string>(), names = new List<string>();
            void Add(ModifierKeys modifier, int code, string name)
            {
                if ((Keyboard.Modifiers & modifier) == 0) return;
                codes.Add(code.ToString());
                names.Add(name);
            }
            Add(ModifierKeys.Control, 0x11, "Ctrl");
            Add(ModifierKeys.Alt, 0x12, "Alt");
            Add(ModifierKeys.Shift, 0x10, T("Mayús"));
            codes.Add(KeyInterop.VirtualKeyFromKey(key).ToString());
            names.Add(key >= Key.D0 && key <= Key.D9 ? key.ToString().Substring(1) : key.ToString());
            (_plainKeys, _plainKeysName) = (string.Join(",", codes), string.Join(" + ", names));
            TakeKeys();
        }

        private void TakeKeys()
        {
            if (_plainKeys.Length == 0) Take(null, null);
            else if (_windowsKey.IsChecked == true) Take(WindowsKey + "," + _plainKeys, "Win + " + _plainKeysName);
            else Take(_plainKeys, _plainKeysName);
        }

        /// <summary>El gesto tal como está ahora, o null si aún le falta algo.</summary>
        private CustomGesture Ready()
        {
            if (Recorder.Now != GestureRecorder.Stage.Done || !(Chosen is GestureAction action)) return null;
            string detail = Need == GestureNeed.Nothing ? null : Need == GestureNeed.Web ? GestureActions.WebAddress(_detail) : _detail;
            if (Need != GestureNeed.Nothing && string.IsNullOrEmpty(detail)) return null;
            return new CustomGesture
            {
                Id = _gesture?.Id ?? Guid.NewGuid(),
                Enabled = _gesture?.Enabled ?? true,
                Steps = string.Join(" ", Recorder.Steps),
                Action = action.ToString(),
                Detail = detail,
                DetailName = Need == GestureNeed.Nothing ? null : _detailName
            };
        }

        internal void Save()
        {
            if (!(Ready() is CustomGesture ready)) return;
            Saved?.Invoke(ready);
            Close();
        }

        // ---------------------------------------------------------------- lo que se ve

        private void Refresh(string problem = null)
        {
            bool done = Recorder.Now == GestureRecorder.Stage.Done;
            _heading.Text = done ? T("Gesto grabado. ¿Qué hace?") : Recorder.Now == GestureRecorder.Stage.Again ? T("Repítelo para confirmarlo") : T("Haz el gesto en el panel táctil");
            _pad.Hint = T("Con tres, cuatro o cinco dedos,\nencadenando pasos con dos\no dibujando con uno:") + "  " + Symbols.Signs;
            _pad.Steps = done ? Recorder.Steps : Array.Empty<GestureStep>();
            _pad.InvalidateVisual();
            _steps.Text = GestureStep.TitleOf(Recorder.Attempt.Count > 0 ? Recorder.Attempt : Recorder.Steps);
            _advice.Text = problem ?? Advice(done);
            _advice.Foreground = problem == null ? Theme.Brush(Theme.FaintInk) : Theme.Brush(Theme.IsLight ? Color.FromRgb(176, 92, 20) : Color.FromRgb(240, 170, 96));

            static Visibility Seen(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
            _actions.IsEnabled = done;
            _files.Visibility = Seen(Need == GestureNeed.Item);
            _apps.Visibility = Seen(Need == GestureNeed.App);
            _web.Visibility = Seen(Need == GestureNeed.Web);
            _keysRow.Visibility = Seen(Need == GestureNeed.Keys);
            _minutes.Visibility = Seen(Need == GestureNeed.Minutes);
            _chosen.Text = _detailName ?? "";
            _keys.Text = string.IsNullOrEmpty(_detail) ? T("Haz clic aquí y pulsa las teclas") : _detailName;
            _again.Visibility = Seen(Recorder.Now != GestureRecorder.Stage.First);
            _save.IsEnabled = Ready() != null;
            _save.Opacity = _save.IsEnabled ? 1 : 0.45;
        }

        private string Advice(bool done)
        {
            if (!done) return T("Un toque, mantener y soltar, deslizar, hacer un círculo, juntar o separar los dedos. Puedes encadenar hasta cuatro.");
            string steps = string.Join(" ", Recorder.Steps);
            if (_known.Find(g => g.Steps == steps && g.Id != _gesture?.Id && g.IsKnown()) is CustomGesture other) return T("Ya lo usas para: {0}. Si guardas, lo sustituye.", other.Summary());
            if (Chosen == GestureAction.EmptyBin) return T("Siempre preguntará antes de borrar.");
            if (Recorder.Steps.Any(s => s.Fingers == 1)) return T("Dibújalo grande y de una vez. Mientras dibujas, el puntero también se mueve.");
            if (SystemGestures.Clash(Recorder.Steps.Where(s => s.Fingers == StepReader.Pair)))
                return T("Con dos dedos, Windows hará además lo suyo: cada toque es un clic derecho, y al deslizar se desplaza lo de debajo. Con cinco no pasa.");
            return SystemGestures.Clash(Recorder.Steps)
                ? T("Windows ya usa un gesto así, y ocurrirían las dos cosas. Puedes quitárselo en Configuración › Bluetooth y dispositivos › Panel táctil, o grabar uno con cinco dedos.")
                : "";
        }
    }
}
