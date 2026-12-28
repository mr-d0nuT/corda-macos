using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CuerdaWin
{
    /// <summary>La franja del borde superior de la pantalla: une la cuerda, el teclado y el ratón.</summary>
    internal sealed class MainWindow : Window
    {
        private const double LineHeight = 196.0;
        private const double SearchHeight = 48.0;
        private const int ToggleKey = 1;
        private const int SearchKey = 2;

        private readonly Clothesline _line;
        private readonly ClipboardInbox _clipboard;
        private readonly LineCanvas _canvas = new LineCanvas { Height = LineHeight };
        private readonly TranslateTransform _slide = new TranslateTransform();
        private readonly DispatcherTimer _pointerTimer;

        private readonly Border _search = new Border();
        private readonly TextBox _searchBox = new TextBox();
        private readonly TextBlock _searchHint = new TextBlock();
        private readonly TextBlock _searchIcon = new TextBlock();

        private Forms.Screen _screen = Forms.Screen.PrimaryScreen;
        private bool _open;
        private bool _searching;
        private bool _menuOpen;
        /// <summary>Abierta con el teclado o la bandeja: espera al ratón en vez de recogerse sola.</summary>
        private bool _waitsForPointer;
        private DateTime _stayUntil;
        private DateTime? _restingSince;
        private DateTime? _awaySince;
        private DateTime _lastDrop;

        public MainWindow(Clothesline line, ClipboardInbox clipboard, SystemMessages messages)
        {
            _line = line;
            _clipboard = clipboard;

            Title = "Cuerda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            // Asomarse no debe quitarle el foco a la ventana en la que se está escribiendo.
            ShowActivated = false;

            BuildSearch();
            StackPanel root = new StackPanel { RenderTransform = _slide };
            root.Children.Add(_canvas);
            root.Children.Add(_search);
            Content = root;

            _line.Changed += Refresh;
            _canvas.CopyRequested += Copy;
            _canvas.OpenRequested += Open;
            _canvas.TakeDownRequested += g => TakeDown(new[] { g });
            _canvas.DragRequested += DragOut;
            _canvas.MenuRequested += ShowMenu;

            messages.HotkeyPressed += id =>
            {
                if (id == SearchKey) OpenLine(true, true);
                else Toggle();
            };

            SourceInitialized += (s, e) => Native.MakeOverlay(new WindowInteropHelper(this).Handle, false);
            PreviewKeyDown += OnKeyDown;
            PreviewKeyUp += (s, e) => _canvas.ShowNumbers = Keyboard.Modifiers == ModifierKeys.Control;
            Deactivated += (s, e) =>
            {
                _canvas.ShowNumbers = false;
                if (_open && !_menuOpen && !PointerOnLine()) CloseLine();
            };

            _pointerTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _pointerTimer.Tick += (s, e) => FollowPointer();
            _pointerTimer.Start();
        }

        /// <summary>Registra los atajos y devuelve los que ya usa otra aplicación.</summary>
        public static List<string> RegisterHotkeys(SystemMessages messages)
        {
            List<string> taken = new List<string>();
            if (!messages.AddHotkey(ToggleKey, 'T')) taken.Add("Ctrl + Alt + T");
            if (!messages.AddHotkey(SearchKey, 'F')) taken.Add("Ctrl + Alt + F");
            return taken;
        }

        // ---------------------------------------------------------------- contenido

        public void Hang(Garment garment)
        {
            _canvas.CloseGaps();
            if (garment.Kind == GarmentKind.Picture) garment.Thumbnail = GarmentArt.Thumbnail(garment);
            if (_line.NextToLeave != null) DropFromCanvas(_line.NextToLeave);
            _line.Hang(garment);
            if (garment.Kind == GarmentKind.Picture) ReadText(garment);
        }

        public async void ReadText(Garment garment)
        {
            string path = garment.FilePath;
            garment.RecognizedText = await Task.Run(() => TextRecognizer.ReadAsync(path));
            if (_searching) Refresh();
        }

        private void Refresh()
        {
            _canvas.Show(_line.InOrder(_searching ? _searchBox.Text : ""));
        }

        private void DropFromCanvas(Garment garment)
        {
            _lastDrop = DateTime.UtcNow;
            if (_open) _canvas.LetGo(garment);
        }

        public void TakeDown(ICollection<Garment> garments)
        {
            foreach (Garment garment in garments) DropFromCanvas(garment);
            if (!_line.TakeDown(garments)) return;
            _canvas.ShowMessage((garments.Count == 1 ? "Descolgado" : garments.Count + " prendas descolgadas") + "  ·  Ctrl + Z lo devuelve");
        }

        private void Copy(Garment garment)
        {
            try
            {
                _clipboard.Write(garment);
                _canvas.ShowCopied(garment);
            }
            catch
            {
                _canvas.ShowMessage("Otro programa está usando el portapapeles. Prueba otra vez.");
            }
        }

        private void CopyRecognizedText(Garment garment)
        {
            try
            {
                _clipboard.WriteText(garment.RecognizedText);
                _canvas.ShowCopied(garment);
            }
            catch
            {
                _canvas.ShowMessage("Otro programa está usando el portapapeles. Prueba otra vez.");
            }
        }

        private void Open(Garment garment)
        {
            if (garment.Kind == GarmentKind.Note)
            {
                NoteEditor editor = new NoteEditor(garment.Text);
                if (editor.ShowDialog() != true || editor.EditedText.Trim().Length == 0) return;
                garment.Text = editor.EditedText.Trim();
                garment.Title = Intake.FirstLine(garment.Text);
                _line.NotifyEdited();
                return;
            }
            string target = garment.Kind == GarmentKind.Link ? garment.Text : garment.FilePath;
            if (garment.Kind == GarmentKind.Picture && !garment.HasFile)
            {
                _canvas.ShowMessage("El archivo ya no está. La imagen aún se puede copiar o guardar.");
                return;
            }
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { _canvas.ShowMessage("No hay ningún programa para abrirlo."); }
        }

        private void Save(Garment garment)
        {
            bool picture = garment.Kind == GarmentKind.Picture;
            string extension = !picture ? ".txt" : garment.HasFile ? Path.GetExtension(garment.FilePath).ToLowerInvariant() : ".png";
            SaveFileDialog dialog = new SaveFileDialog
            {
                FileName = picture ? Path.GetFileNameWithoutExtension(garment.Title) + extension : "nota.txt",
                Filter = (picture ? "Imagen" : "Texto") + " (*" + extension + ")|*" + extension
            };
            try
            {
                if (dialog.ShowDialog() != true) return;
                if (!picture) File.WriteAllText(dialog.FileName, garment.Text);
                else if (garment.HasFile) File.Copy(garment.FilePath, dialog.FileName, true);
                else File.WriteAllBytes(dialog.FileName, Pictures.EncodePng(garment.Picture));
                _canvas.ShowMessage("Guardado");
            }
            catch (Exception error)
            {
                MessageBox.Show("No se ha podido guardar.\n\n" + error.Message, "Cuerda", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DragOut(Garment garment)
        {
            DataObject data = new DataObject();
            if (garment.Kind != GarmentKind.Picture) data.SetData(DataFormats.UnicodeText, garment.Text);
            else if (garment.HasFile) data.SetData(DataFormats.FileDrop, new[] { garment.FilePath });
            else return;
            // Solo copiar: si se permite mover, el Explorador se lleva la captura original.
            try { DragDrop.DoDragDrop(_canvas, data, DragDropEffects.Copy); }
            catch { }
        }

        private void ShowMenu(Garment garment)
        {
            ContextMenu menu = Theme.NewMenu();
            void Add(string text, Action action)
            {
                MenuItem item = new MenuItem { Header = text };
                item.Click += (s, e) => action();
                menu.Items.Add(item);
            }

            Add("Copiar", () => Copy(garment));
            if (garment.RecognizedText.Trim().Length > 0) Add("Copiar el texto de la imagen", () => CopyRecognizedText(garment));
            Add(garment.Kind == GarmentKind.Note ? "Editar" : "Abrir", () => Open(garment));
            Add("Guardar como…", () => Save(garment));
            menu.Items.Add(new Separator());
            Add(garment.Pinned ? "Dejar de fijar" : "Fijar", () => _line.TogglePin(garment));
            Add("Dejar flotando en pantalla", () => { new FloatingWindow(garment).Show(); CloseLine(); });
            menu.Items.Add(new Separator());
            Add("Descolgar", () => TakeDown(new[] { garment }));

            menu.Opened += (s, e) => _menuOpen = true;
            menu.Closed += (s, e) => _menuOpen = false;
            menu.IsOpen = true;
        }

        // ---------------------------------------------------------------- búsqueda

        private void BuildSearch()
        {
            _searchIcon.Text = "\uE721";
            _searchIcon.FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
            _searchIcon.VerticalAlignment = VerticalAlignment.Center;
            _searchIcon.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(_searchIcon, Dock.Left);

            _searchHint.Text = "Busca en notas, enlaces y en el texto de las capturas";
            _searchHint.FontFamily = Theme.Font;
            _searchHint.FontSize = 13;
            _searchHint.Margin = new Thickness(3, 0, 0, 0);
            _searchHint.VerticalAlignment = VerticalAlignment.Center;
            _searchHint.IsHitTestVisible = false;

            _searchBox.Background = Brushes.Transparent;
            _searchBox.BorderThickness = new Thickness(0);
            _searchBox.VerticalContentAlignment = VerticalAlignment.Center;
            _searchBox.FontFamily = Theme.Font;
            _searchBox.FontSize = 13;
            _searchBox.TextChanged += (s, e) =>
            {
                _searchHint.Visibility = _searchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                if (_searching) Refresh();
            };

            Grid field = new Grid();
            field.Children.Add(_searchBox);
            field.Children.Add(_searchHint);
            DockPanel row = new DockPanel();
            row.Children.Add(_searchIcon);
            row.Children.Add(field);

            _search.Child = row;
            _search.Width = 430;
            _search.Height = 36;
            _search.Margin = new Thickness(0, 4, 0, 8);
            _search.Padding = new Thickness(13, 0, 13, 0);
            _search.CornerRadius = new CornerRadius(8);
            _search.BorderThickness = new Thickness(1);
            _search.Visibility = Visibility.Collapsed;
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            Theme.Refresh();
            _search.Background = Theme.Brush(Theme.Surface);
            _search.BorderBrush = Theme.Brush(Theme.Outline);
            _searchBox.Foreground = _searchBox.CaretBrush = Theme.Brush(Theme.Ink);
            _searchHint.Foreground = _searchIcon.Foreground = Theme.Brush(Theme.FaintInk);
        }

        // ---------------------------------------------------------------- abrir y recoger

        public void Toggle()
        {
            if (_open) CloseLine();
            else OpenLine(false, true);
        }

        /// <param name="onPurpose">Pedida con el teclado o la bandeja, no al acercar el ratón.</param>
        /// <param name="seconds">Tiempo que se queda a la vista aunque el ratón esté lejos.</param>
        public void OpenLine(bool search, bool onPurpose, double seconds = 0)
        {
            if (!onPurpose && Native.IsFullScreenBusy()) return;
            Native.GetCursorPos(out Native.ScreenPoint pointer);
            _screen = Forms.Screen.FromPoint(new Drawing.Point(pointer.X, pointer.Y));
            _waitsForPointer = onPurpose;
            _stayUntil = DateTime.UtcNow.AddSeconds(seconds);
            _awaySince = null;
            _searching = search;
            _search.Visibility = search ? Visibility.Visible : Visibility.Collapsed;
            ApplyTheme();

            Vector scale = PixelScale();
            Left = _screen.Bounds.Left / scale.X;
            Top = _screen.Bounds.Top / scale.Y;
            Width = _screen.Bounds.Width / scale.X;
            Height = LineHeight + (search ? SearchHeight : 0);
            Refresh();

            if (!_open)
            {
                _open = true;
                // Se mueve el contenido y no la ventana: con otro monitor encima, una
                // ventana que subiera se vería cruzarlo.
                _slide.BeginAnimation(TranslateTransform.YProperty, null);
                _slide.Y = -Height;
                Show();
                _slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-Height, 0, TimeSpan.FromMilliseconds(320))
                {
                    EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
                });
                _canvas.Gust();
            }

            if (!onPurpose) return;
            Activate();
            if (search)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
            }
            else
            {
                _canvas.Focus();
            }
        }

        public void CloseLine()
        {
            if (!_open) return;
            _open = false;
            DoubleAnimation up = new DoubleAnimation(-Height, TimeSpan.FromMilliseconds(190))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            up.Completed += (s, e) =>
            {
                if (_open) return;
                Hide();
                _searching = false;
                _searchBox.Clear();
                _canvas.Selected = null;
                _canvas.ShowNumbers = false;
                _canvas.CloseGaps();
            };
            _slide.BeginAnimation(TranslateTransform.YProperty, up);
        }

        private Vector PixelScale()
        {
            // EnsureHandle: la escala hace falta antes de mostrar la ventana por primera vez.
            IntPtr handle = new WindowInteropHelper(this).EnsureHandle();
            Matrix m = HwndSource.FromHwnd(handle).CompositionTarget.TransformToDevice;
            return new Vector(m.M11, m.M22);
        }

        private bool PointerOnLine()
        {
            if (!_open || !Native.GetCursorPos(out Native.ScreenPoint p)) return false;
            Drawing.Rectangle area = _screen.Bounds;
            area.Height = (int)((Height + 30) * PixelScale().Y);
            return area.Contains(p.X, p.Y);
        }

        private void FollowPointer()
        {
            DateTime now = DateTime.UtcNow;
            if (!_open)
            {
                Native.GetCursorPos(out Native.ScreenPoint p);
                Drawing.Rectangle screen = Forms.Screen.FromPoint(new Drawing.Point(p.X, p.Y)).Bounds;
                double across = (p.X - screen.Left) / (double)screen.Width;
                bool atTop = p.Y <= screen.Top + 3 && across >= 0.3 && across <= 0.7;
                if (!atTop) _restingSince = null;
                else if (_restingSince == null) _restingSince = now;
                else if ((now - _restingSince.Value).TotalMilliseconds >= 160)
                {
                    _restingSince = null;
                    OpenLine(false, false);
                }
                return;
            }

            if (PointerOnLine())
            {
                _waitsForPointer = false;
                _awaySince = null;
                return;
            }
            // Los huecos se cierran al apartar el ratón, cuando la caída ya ha terminado.
            if (_canvas.HasGaps && (now - _lastDrop).TotalSeconds > FallMotion.Duration) _canvas.CloseGaps();

            if (_searching || _waitsForPointer || _menuOpen || now < _stayUntil) return;
            if (_awaySince == null) _awaySince = now;
            else if ((now - _awaySince.Value).TotalMilliseconds >= 220) CloseLine();
        }

        // ---------------------------------------------------------------- teclado

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (!_open) return;
            bool control = Keyboard.Modifiers == ModifierKeys.Control;
            bool typing = _searchBox.IsKeyboardFocused;
            _canvas.ShowNumbers = control;
            e.Handled = true;

            if (e.Key == Key.Escape)
            {
                CloseLine();
            }
            else if (control && e.Key >= Key.D1 && e.Key <= Key.D9)
            {
                List<Garment> loose = _line.InOrder(_searching ? _searchBox.Text : "").FindAll(g => !g.Pinned);
                int index = e.Key - Key.D1;
                if (index < loose.Count) Copy(loose[index]);
            }
            else if (e.Key == Key.Enter)
            {
                List<Garment> shown = _line.InOrder(_searching ? _searchBox.Text : "");
                Garment target = _canvas.Selected ?? (typing && shown.Count > 0 ? shown[0] : null);
                if (target != null) Copy(target);
            }
            else if (!typing && control && e.Key == Key.Z)
            {
                if (_line.Undo()) _canvas.ShowMessage("Deshecho");
            }
            else if (!typing && (e.Key == Key.Left || e.Key == Key.Right))
            {
                List<Garment> shown = _line.InOrder(_searching ? _searchBox.Text : "");
                if (shown.Count == 0) return;
                int step = e.Key == Key.Right ? 1 : -1;
                int current = _canvas.Selected == null ? (step > 0 ? -1 : shown.Count) : shown.IndexOf(_canvas.Selected);
                _canvas.Selected = shown[(current + step + shown.Count) % shown.Count];
            }
            else if (!typing && (e.Key == Key.Delete || e.Key == Key.Back) && _canvas.Selected != null)
            {
                TakeDown(new[] { _canvas.Selected });
            }
            else
            {
                e.Handled = false;
            }
        }
    }
}
