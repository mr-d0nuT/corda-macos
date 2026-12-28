using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using static CuerdaWin.Texts;

namespace CuerdaWin
{
    /// <summary>Mira una vez al día si hay versión nueva y se ocupa de avisar.</summary>
    internal sealed class UpdateWatcher
    {
        private static readonly TimeSpan Every = TimeSpan.FromHours(24);

        private readonly Updater _updater;
        private readonly Settings _settings;
        private readonly StartupShortcut _startup;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(40) };
        private UpdateNotice _notice;
        private bool _busy;

        /// <summary>El instalador ya está en marcha: hay que cerrar para dejarle sitio.</summary>
        public event Action InstallerStarted;
        public event Action SettingsChanged;

        public UpdateWatcher(Updater updater, Settings settings, StartupShortcut startup)
        {
            _updater = updater;
            _settings = settings;
            _startup = startup;
            _updater.Clean();
            _timer.Tick += (s, e) =>
            {
                _timer.Interval = TimeSpan.FromMinutes(20);
                bool due = (DateTime.UtcNow - _settings.LastUpdateCheck).Duration() >= Every;
                if (_settings.CheckUpdates && due && !Native.IsFullScreenBusy()) Check(false);
            };
            _timer.Start();
        }

        /// <param name="asked">Pedido desde el menú: se contesta también cuando no hay nada nuevo.</param>
        public async void Check(bool asked)
        {
            if (_busy) return;
            if (_notice != null)
            {
                _notice.Activate();
                return;
            }
            _busy = true;
            try
            {
                Release release = await _updater.FindAsync();
                _settings.LastUpdateCheck = DateTime.UtcNow;
                SettingsChanged?.Invoke();
                if (release != null) Show(new UpdateNotice(_updater, release, _startup));
                else if (asked) Show(new UpdateNotice(T("Ya tienes la última versión"), T("Cuerda {0}", _updater.Current)));
            }
            catch
            {
                // Sin conexión: por su cuenta, se vuelve a intentar más tarde sin molestar.
                if (asked) Show(new UpdateNotice(T("No se ha podido comprobar"), T("Revisa la conexión y vuelve a intentarlo.")));
            }
            finally
            {
                _busy = false;
            }
        }

        private void Show(UpdateNotice notice)
        {
            _notice = notice;
            notice.InstallerStarted += () => InstallerStarted?.Invoke();
            notice.Closed += (s, e) => _notice = null;
            notice.Show();
        }
    }

    /// <summary>Tarjeta junto al reloj. No quita el foco a lo que se esté haciendo.</summary>
    internal sealed class UpdateNotice : Window
    {
        private readonly StackPanel _body = new StackPanel();
        private readonly TextBlock _title;
        private readonly TextBlock _detail;
        private readonly CancellationTokenSource _cancel = new CancellationTokenSource();

        public event Action InstallerStarted;

        public UpdateNotice(string title, string detail)
        {
            Title = "Cuerda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            Width = 372;
            SizeToContent = SizeToContent.Height;

            Button close = Theme.NewButton("✕", 24, 24, false);
            close.Click += (s, e) => Close();
            DockPanel.SetDock(close, Dock.Right);
            _title = Label(title, 14, Theme.Ink, FontWeights.SemiBold);
            _detail = Label(detail, 12.5, Theme.FaintInk, FontWeights.Normal);
            _detail.Margin = new Thickness(0, 5, 0, 0);
            DockPanel header = new DockPanel();
            header.Children.Add(close);
            header.Children.Add(_title);
            _body.Children.Add(header);
            _body.Children.Add(_detail);

            Content = new Border
            {
                Child = _body,
                Margin = new Thickness(16),
                Padding = new Thickness(16, 13, 13, 15),
                CornerRadius = new CornerRadius(12),
                Background = Theme.Brush(Theme.Surface),
                BorderBrush = Theme.Brush(Theme.Outline),
                BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 4, Direction = 270, Opacity = 0.3 }
            };
            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, false);
            SizeChanged += (s, e) =>
            {
                Left = SystemParameters.WorkArea.Right - ActualWidth;
                Top = SystemParameters.WorkArea.Bottom - ActualHeight;
            };
            Closed += (s, e) => _cancel.Cancel();
        }

        public UpdateNotice(Updater updater, Release release, StartupShortcut startup)
            : this(T("Hay una versión nueva de Cuerda"), T("Tienes la {0} y ya está la {1}.", updater.Current, release.Version))
        {
            Button later = Theme.NewButton(T("Más tarde"), 104, 32, false);
            later.Click += (s, e) => Close();
            Button now = Theme.NewButton(T("Actualizar"), 118, 32, true);
            now.Margin = new Thickness(8, 0, 0, 0);
            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 13, 0, 0)
            };
            buttons.Children.Add(later);
            buttons.Children.Add(now);
            _body.Children.Add(buttons);
            now.Click += (s, e) =>
            {
                _body.Children.Remove(buttons);
                Install(updater, release, startup, buttons);
            };
        }

        private async void Install(Updater updater, Release release, StartupShortcut startup, UIElement buttons)
        {
            Border filled = new Border { Background = Theme.Brush(Theme.Accent), CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left };
            Border bar = new Border
            {
                Child = filled, Height = 6, CornerRadius = new CornerRadius(3),
                Background = Theme.Brush(Theme.Outline), Margin = new Thickness(0, 13, 3, 3)
            };
            _title.Text = T("Descargando Cuerda {0}", release.Version);
            _detail.Text = T("Se instalará sola y volverá a abrirse. Lo fijado se conserva.");
            _body.Children.Add(bar);
            Progress<double> progress = new Progress<double>(part => filled.Width = bar.ActualWidth * Math.Min(1, part));
            try
            {
                string installer = await updater.DownloadAsync(release, progress, _cancel.Token);
                _title.Text = T("Instalando Cuerda {0}", release.Version);
                Process.Start(Updater.Command(installer, startup.Enabled));
                InstallerStarted?.Invoke();
            }
            catch (OperationCanceledException)
            {
            }
            catch
            {
                _title.Text = T("No se ha podido actualizar");
                _detail.Text = T("Tu versión sigue funcionando. Puedes volver a intentarlo.");
                _body.Children.Remove(bar);
                _body.Children.Add(buttons);
            }
        }

        private static TextBlock Label(string text, double size, Color color, FontWeight weight)
        {
            return new TextBlock
            {
                Text = text,
                FontFamily = Theme.Font,
                FontSize = size,
                FontWeight = weight,
                Foreground = Theme.Brush(color),
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center
            };
        }
    }
}
