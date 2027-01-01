using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>La franja del borde superior de la pantalla: une la cuerda, el teclado y el ratón.</summary>
    internal sealed class MainWindow : Window
    {
        private const double LineHeight = 216.0;
        private const double SearchHeight = 48.0;
        private const int ToggleKey = 1;
        private const int SearchKey = 2;

        private readonly Clothesline _line;
        private readonly ClipboardInbox _clipboard;
        private readonly FileKeeper _keeper;
        private readonly string _cacheFolder;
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
        private bool _asking;
        /// <summary>La prenda que se está arrastrando fuera, por si vuelve a la cuerda.</summary>
        private Garment _draggedOut;
        private Task _fileWork = Task.CompletedTask;
        /// <summary>Abierta con el teclado o la bandeja: espera al ratón en vez de recogerse sola.</summary>
        private bool _waitsForPointer;
        /// <summary>Bajada con el panel táctil: se queda hasta que se recoja a propósito.</summary>
        private bool _holds;
        private DateTime _stayUntil;
        private DateTime? _restingSince;
        private DateTime? _awaySince;
        private DateTime _lastDrop;

        public MainWindow(Clothesline line, ClipboardInbox clipboard, SystemMessages messages, FileKeeper keeper, string cacheFolder)
        {
            _cacheFolder = cacheFolder;
            _line = line;
            _keeper = keeper;
            _clipboard = clipboard;

            Title = "Corda";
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
            _canvas.PinRequested += TogglePin;
            _canvas.DragRequested += DragOut;
            _canvas.MenuRequested += ShowMenu;
            _canvas.PlaceRequested += Place;
            _canvas.DropRequested += OnDropped;
            _canvas.GuestFor = data => _draggedOut ?? Preview(data);

            messages.HotkeyPressed += id =>
            {
                if (id == SearchKey) OpenLine(true, true);
                else Toggle();
            };

            SourceInitialized += (s, e) =>
            {
                IntPtr handle = new WindowInteropHelper(this).Handle;
                Native.MakeOverlay(handle, false);
                HwndSource.FromHwnd(handle).AddHook(OnMessage);
            };
            PreviewKeyDown += OnKeyDown;
            PreviewKeyUp += (s, e) => _canvas.ShowNumbers = Keyboard.Modifiers == ModifierKeys.Control;
            Deactivated += (s, e) =>
            {
                _canvas.ShowNumbers = false;
                if (_open && !_holds && !_menuOpen && !PointerOnLine()) CloseLine();
            };

            _pointerTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _pointerTimer.Tick += (s, e) => FollowPointer();
            _pointerTimer.Start();
        }

        /// <summary>WPF no avisa del desplazamiento a lo ancho.</summary>
        private IntPtr OnMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != Native.WmMouseHWheel) return IntPtr.Zero;
            _canvas.WheelSideways((short)(wParam.ToInt64() >> 16));
            handled = true;
            return IntPtr.Zero;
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

        public void Hang(Garment garment) => Hang(garment, null, null);

        private void Hang(Garment garment, Garment left, Garment right)
        {
            _canvas.CloseGaps();
            garment.Pinned = Clothesline.PinnedBetween(left, garment, right);
            if (garment.Kind == GarmentKind.Picture) garment.Thumbnail = GarmentArt.Thumbnail(garment);
            _line.Hang(garment, left, right);
            if (_open) _canvas.Reveal(garment);
            if (garment.Kind == GarmentKind.Picture) ReadTexts(new[] { garment });
            if (garment.Kind == GarmentKind.File) LoadLook(garment);
        }

        private void Place(Garment garment, Garment left, Garment right)
        {
            bool pinned = garment.Pinned;
            if (!_line.Place(garment, left, right)) Refresh();   // vuelve a su sitio
            else if (pinned != garment.Pinned) SayPinned(garment);
        }

        private void TogglePin(Garment garment)
        {
            _line.TogglePin(garment);
            SayPinned(garment);
        }

        private void SayPinned(Garment garment)
        {
            _canvas.ShowMessage(garment.Pinned ? T("Fijada: no se descuelga al vaciar la cuerda") : T("Ya no está fijada"));
        }

        private static readonly SemaphoreSlim Readers = new SemaphoreSlim(6);

        /// <summary>Vista previa y tamaño de los archivos, que pueden haber cambiado desde la última vez.</summary>
        private static async void LoadLook(Garment garment)
        {
            string[] files = garment.Files;
            await Readers.WaitAsync();   // con cientos colgados no se leen todos a la vez
            try
            {
                FileLook look = await FileLook.ReadAsync(files);
                if (garment.Files == files) garment.Look = look;
            }
            finally { Readers.Release(); }
        }

        private static Garment Preview(IDataObject data)
        {
            try
            {
                Garment garment = DroppedData.Preview(data);
                if (garment.Kind == GarmentKind.File && Path.IsPathRooted(garment.Files[0])) LoadLook(garment);
                return garment;
            }
            catch
            {
                // Hay programas que no dicen qué es hasta que se suelta.
                return new Garment { Kind = GarmentKind.File, Title = T("Archivo"), Files = new[] { "" }, Undecided = true };
            }
        }

        // ---------------------------------------------------------------- archivos

        /// <summary>
        /// Mover o copiar puede tardar: va en su propio hilo y en orden. No es de fondo, así
        /// que cerrar Corda a medias no lo interrumpe.
        /// </summary>
        private Task<T> OnFiles<T>(Func<T> work)
        {
            TaskCompletionSource<T> result = new TaskCompletionSource<T>();
            Task previous = _fileWork;
            Thread thread = new Thread(() =>
            {
                try { previous.Wait(); }
                catch { }
                try { result.SetResult(work()); }
                catch (Exception error) { result.SetException(error); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            _fileWork = result.Task;
            return result.Task;
        }

        private void OnDropped(IDataObject data, Garment left, Garment right)
        {
            Garment own = _draggedOut;
            DroppedData dropped = null;
            try
            {
                if (own == null) dropped = DroppedData.Read(data, _keeper);
            }
            catch
            {
                _canvas.DismissGuest();
                _canvas.ShowMessage(T("No se ha podido leer lo que has soltado."));
                return;
            }
            // Después, para que el programa de origen no espere a que se responda a la pregunta.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (own == null)
                {
                    HangDropped(dropped, left, right);
                    return;
                }
                Place(own, left, right);
            }));
        }

        private async void HangDropped(DroppedData dropped, Garment left, Garment right)
        {
            string[] paths = dropped.Files.ToArray();
            if (paths.Length == 0)
            {
                if (dropped.Text.Length > 0) Settle(Intake.ForText(dropped.Text), left, right);
                else _canvas.DismissGuest();
                return;
            }

            Garment garment = Garment.ForFiles(paths);
            if (_canvas.Guest != null) garment.Look = _canvas.Guest.Look;
            FileChoice choice = dropped.AlreadyCopied ? FileChoice.Copy
                : paths.All(_keeper.CanMoveOrCopy) ? Ask(garment)
                : FileChoice.Shortcut;
            _stayUntil = DateTime.UtcNow.AddSeconds(2.5);
            if (choice == FileChoice.None)
            {
                _canvas.DismissGuest();
                return;
            }
            try
            {
                if (choice == FileChoice.Move)
                {
                    garment.Files = (await OnFiles(() => _keeper.Move(paths))).ToArray();
                    garment.MovedFrom = paths;
                }
                else if (choice == FileChoice.Copy)
                {
                    if (!dropped.AlreadyCopied) garment.Files = (await OnFiles(() => _keeper.Copy(paths))).ToArray();
                    garment.FilesAreCopies = true;
                }
            }
            catch (OperationCanceledException)
            {
                _canvas.DismissGuest();
                return;
            }
            catch
            {
                _canvas.DismissGuest();
                Tell(choice == FileChoice.Move ? T("No se ha podido mover. No se ha borrado nada.") : T("No se ha podido copiar."));
                return;
            }
            _stayUntil = DateTime.UtcNow.AddSeconds(2.5);
            Settle(garment, left, right);
        }

        /// <summary>Lo que se había soltado queda colgado.</summary>
        private void Settle(Garment garment, Garment left, Garment right)
        {
            _canvas.SettleGuest(garment);
            Hang(garment, left, right);
        }

        private FileChoice Ask(Garment garment)
        {
            HangChoice question = new HangChoice(garment, garment.Files.All(_keeper.CanMove)) { Owner = this };
            double x = _canvas.GuestCenter;
            double offset = Math.Max(0, Math.Min(Width - question.Width, x - question.Width / 2));
            question.PointAt(x - offset);
            question.Left = Left + offset;
            question.Top = Top + LineHeight - 22;
            _menuOpen = _asking = true;
            try { question.ShowDialog(); }
            finally { _menuOpen = _asking = false; }
            return question.Choice;
        }

        private void Tell(string text)
        {
            if (!_open) OpenLine(false, false, 2.5);
            _canvas.ShowMessage(text);
        }

        /// <summary>Los originales que se movieron a la cuerda vuelven a su carpeta.</summary>
        private async void ReturnFiles(List<Garment> garments)
        {
            // Con ToList se devuelven todos, aunque falle alguno.
            bool all = await OnFiles(() => garments.Select(_keeper.Return).ToList().TrueForAll(ok => ok));
            if (all) _canvas.ShowMessage(T("Descolgado, y el original en su carpeta  ·  Ctrl + Z lo devuelve"));
            else Tell(T("El original no ha podido volver a su carpeta. Está en Documentos\\Corda."));
        }

        private async void Undo()
        {
            List<Garment> before = _line.InOrder("");
            if (!_line.Undo()) return;
            _canvas.ShowMessage(T("Deshecho"));
            List<Garment> returned = _line.InOrder("").FindAll(g => g.MovedFrom != null && !before.Contains(g));
            bool binned = _line.InOrder("").Exists(g => g.OnlyHere && !before.Contains(g));
            if (returned.Count == 0 && !binned) return;
            // Se espera también a las capturas que aún estuvieran yendo a la papelera.
            await OnFiles(() => { returned.ForEach(_keeper.Retake); return true; });
            returned.ForEach(LoadLook);
            _line.NotifyEdited();   // para guardar dónde están ahora
        }

        /// <summary>Lee el texto de las imágenes de las que aún no se sabe, de una en una.</summary>
        public async void ReadTexts(ICollection<Garment> garments)
        {
            foreach (Garment garment in garments.Where(g => g.Kind == GarmentKind.Picture && g.RecognizedText == null).ToList())
            {
                string path = garment.FilePath;
                garment.RecognizedText = await Task.Run(() => TextRecognizer.ReadAsync(path));
                _line.NotifyEdited();   // se guarda, para no volver a leerlo al reiniciar
            }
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
            _canvas.ShowMessage(garments.Count == 1
                ? T("Descolgado  ·  Ctrl + Z lo devuelve")
                : T("{0} prendas descolgadas  ·  Ctrl + Z lo devuelve", garments.Count));
            List<Garment> moved = garments.Where(g => g.MovedFrom != null).ToList();
            if (moved.Count > 0) ReturnFiles(moved);
            List<Garment> screenshots = garments.Where(g => g.OnlyHere).ToList();
            if (screenshots.Count > 0) _ = OnFiles(() => screenshots.Select(g => FileKeeper.ThrowAway(g, _cacheFolder)).ToList());
        }

        private bool IsMissing(Garment garment)
        {
            if (garment.Kind != GarmentKind.File || garment.HasFile) return false;
            _canvas.ShowMessage(T("El archivo ya no está en su sitio."));
            return true;
        }

        private void ShowInFolder(Garment garment)
        {
            if (IsMissing(garment)) return;
            string path = Array.Find(garment.Files, FileKeeper.Exists);
            try { Process.Start("explorer.exe", "/select,\"" + path + "\""); }
            catch { _canvas.ShowMessage(T("No se ha podido abrir la carpeta.")); }
        }

        private void Copy(Garment garment)
        {
            if (IsMissing(garment)) return;
            try
            {
                _clipboard.Write(garment);
                _canvas.ShowCopied(garment);
            }
            catch
            {
                _canvas.ShowMessage(T("Otro programa está usando el portapapeles. Prueba otra vez."));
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
                _canvas.ShowMessage(T("Otro programa está usando el portapapeles. Prueba otra vez."));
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
            if (garment.Kind == GarmentKind.File && garment.Files.Length > 1)
            {
                ShowInFolder(garment);
                return;
            }
            if (IsMissing(garment)) return;
            string target = garment.Kind == GarmentKind.Link ? garment.Text : garment.Kind == GarmentKind.File ? garment.Files[0] : garment.FilePath;
            if (garment.Kind == GarmentKind.Picture && !garment.HasFile)
            {
                _canvas.ShowMessage(T("El archivo ya no está. La imagen aún se puede copiar o guardar."));
                return;
            }
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch { _canvas.ShowMessage(T("No hay ningún programa para abrirlo.")); }
        }

        private void Save(Garment garment)
        {
            bool picture = garment.Kind == GarmentKind.Picture;
            string extension = !picture ? ".txt" : garment.HasFile ? Path.GetExtension(garment.FilePath).ToLowerInvariant() : ".png";
            SaveFileDialog dialog = new SaveFileDialog
            {
                FileName = picture ? Path.GetFileNameWithoutExtension(garment.Title) + extension : "nota.txt",
                Filter = (picture ? T("Imagen") : T("Texto")) + " (*" + extension + ")|*" + extension
            };
            try
            {
                if (dialog.ShowDialog() != true) return;
                if (!picture) File.WriteAllText(dialog.FileName, garment.Text);
                else if (garment.HasFile) File.Copy(garment.FilePath, dialog.FileName, true);
                else File.WriteAllBytes(dialog.FileName, Pictures.EncodePng(garment.Picture));
                _canvas.ShowMessage(T("Guardado"));
            }
            catch (Exception error)
            {
                MessageBox.Show(T("No se ha podido guardar.") + "\n\n" + error.Message, "Corda", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DragOut(Garment garment)
        {
            DataObject data = new DataObject();
            if (IsMissing(garment)) return;
            if (garment.Kind == GarmentKind.File) data.SetData(DataFormats.FileDrop, Array.FindAll(garment.Files, FileKeeper.Exists));
            else if (garment.Kind != GarmentKind.Picture) data.SetData(DataFormats.UnicodeText, garment.Text);
            else if (garment.HasFile) data.SetData(DataFormats.FileDrop, new[] { garment.FilePath });
            else return;
            // Solo copiar: si se permite mover, el Explorador se lleva la captura original.
            _draggedOut = garment;
            try { DragDrop.DoDragDrop(_canvas, data, DragDropEffects.Copy); }
            catch { }
            finally { _draggedOut = null; }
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

            Add(T("Copiar"), () => Copy(garment));
            if (!string.IsNullOrWhiteSpace(garment.RecognizedText)) Add(T("Copiar el texto de la imagen"), () => CopyRecognizedText(garment));
            Add(garment.Kind == GarmentKind.Note ? T("Editar") : T("Abrir"), () => Open(garment));
            if (garment.Kind == GarmentKind.File) Add(T("Mostrar en su carpeta"), () => ShowInFolder(garment));
            else Add(T("Guardar como…"), () => Save(garment));
            menu.Items.Add(new Separator());
            Add(garment.Pinned ? T("Dejar de fijar") : T("Fijar"), () => TogglePin(garment));
            if (garment.Kind != GarmentKind.File) Add(T("Dejar flotando en pantalla"), () => { new FloatingWindow(garment).Show(); CloseLine(); });
            menu.Items.Add(new Separator());
            Add(garment.MovedFrom == null ? T("Descolgar") : T("Descolgar y devolver a su carpeta"), () => TakeDown(new[] { garment }));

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
                if (!_searching) return;
                Refresh();
                _canvas.Rewind();   // los resultados se miran desde el principio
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
            _search.Margin = new Thickness(0, -16, 0, 28);
            _search.Padding = new Thickness(13, 0, 13, 0);
            _search.CornerRadius = new CornerRadius(8);
            _search.BorderThickness = new Thickness(1);
            _search.Visibility = Visibility.Collapsed;
            ApplyTheme();
        }

        private void ApplyTheme()
        {
            Theme.Refresh();
            _searchHint.Text = T("Busca en notas, enlaces y en el texto de las capturas");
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

        /// <summary>
        /// Desde un lado del panel táctil. Baja también sobre una aplicación a pantalla completa, y no le
        /// quita el teclado a la ventana en la que se está escribiendo.
        /// </summary>
        public void Pull(bool down)
        {
            if (!down)
            {
                CloseLine();
                return;
            }
            _holds = true;
            Native.GetCursorPos(out Native.ScreenPoint pointer);
            if (!_open || !_screen.Bounds.Contains(pointer.X, pointer.Y)) OpenLine(false, false);
            Native.Raise(new WindowInteropHelper(this).Handle);
        }

        /// <summary>Lo que un gesto grabado hace con la cuerda.</summary>
        public void Run(GestureAction action)
        {
            if (action == GestureAction.NewNote)
            {
                NoteEditor editor = new NoteEditor("");
                if (editor.ShowDialog() != true || editor.EditedText.Trim().Length == 0) return;
                string text = editor.EditedText.Trim();
                Hang(new Garment { Kind = GarmentKind.Note, Title = Intake.FirstLine(text), Text = text });
                OpenLine(false, false, 2.5);
                return;
            }
            Garment newest = _line.Newest;
            if (action == GestureAction.FloatNewest && newest != null && newest.Kind != GarmentKind.File)
            {
                new FloatingWindow(newest).Show();
                return;
            }
            OpenLine(false, false, 2);    // que se vea de qué se trata
            if (newest == null) _canvas.ShowMessage(T("No hay nada colgado"));
            else if (action == GestureAction.CopyNewest) Copy(newest);
            else _canvas.ShowMessage(T("Los archivos no pueden flotar"));
        }

        /// <summary>Se puede cambiar en las pruebas para no poner nada a pantalla completa.</summary>
        internal Func<bool> IsCovered = Native.IsFullScreenBusy;

        internal bool IsLineOpen => _open;

        /// <param name="onPurpose">Pedida con el teclado o la bandeja, no al acercar el ratón.</param>
        /// <param name="seconds">Tiempo que se queda a la vista aunque el ratón esté lejos.</param>
        public void OpenLine(bool search, bool onPurpose, double seconds = 0)
        {
            if (!onPurpose && !_holds && IsCovered()) return;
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
            foreach (Garment garment in _line.InOrder("")) if (garment.Kind == GarmentKind.File) LoadLook(garment);

            if (!_open)
            {
                _open = true;
                // Se mueve el contenido y no la ventana: con otro monitor encima, una
                // ventana que subiera se vería cruzarlo.
                _slide.BeginAnimation(TranslateTransform.YProperty, null);
                _slide.Y = -Height;
                Show();
                // Al abrirla se ve lo último que ha llegado, aunque haya mucho fijado delante.
                UpdateLayout();
                _canvas.Rewind(false);
                if (_line.Loose.Count > 0) _canvas.Reveal(_line.Loose[0], false);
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
            if (!_open || _asking) return;
            _open = _holds = false;
            // Con el puntero aún arriba volvería a bajar enseguida: antes tiene que apartarse.
            _restingSince = DateTime.MaxValue;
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
            area.Height = (int)((Height + 10) * PixelScale().Y);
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

            _canvas.CatchesDrops = Native.IsMouseButtonDown() && PointerOnLine();
            if (_canvas.Carrying) return;
            if (PointerOnLine())
            {
                _waitsForPointer = false;
                _awaySince = null;
                return;
            }
            // Los huecos se cierran al apartar el ratón, cuando la caída ya ha terminado.
            if (_canvas.HasGaps && (now - _lastDrop).TotalSeconds > FallMotion.Duration) _canvas.CloseGaps();

            if (_searching || _holds || _waitsForPointer || _menuOpen || now < _stayUntil) return;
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
                if (_canvas.Carrying) _canvas.StopCarrying();
                else CloseLine();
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
                Undo();
            }
            else if (!typing && (e.Key == Key.Left || e.Key == Key.Right))
            {
                List<Garment> shown = _line.InOrder(_searching ? _searchBox.Text : "");
                if (shown.Count == 0) return;
                int step = e.Key == Key.Right ? 1 : -1;
                int current = _canvas.Selected == null ? (step > 0 ? -1 : shown.Count) : shown.IndexOf(_canvas.Selected);
                _canvas.Selected = shown[(current + step + shown.Count) % shown.Count];
                _canvas.Reveal(_canvas.Selected);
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
