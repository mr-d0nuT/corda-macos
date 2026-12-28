using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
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
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;
using WinRtImaging = Windows.Graphics.Imaging;
using WinRtOcr = Windows.Media.Ocr;

namespace CuerdaWin
{
    // =========================================================================
    // 1. Interoperabilidad Win32 (Atajos, Portapapeles Privado, Pantalla Completa)
    // =========================================================================
    internal static class NativeWin32
    {
        public const int WM_HOTKEY = 0x0312;
        public const int WM_CLIPBOARDUPDATE = 0x031D;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint VK_T = 0x54;
        public const uint VK_F = 0x46;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AddClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterClipboardFormat(string lpszFormat);

        [DllImport("user32.dll")]
        public static extern bool IsClipboardFormatAvailable(uint format);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        public static extern uint GetClipboardSequenceNumber();

        [DllImport("shell32.dll")]
        public static extern int SHQueryUserNotificationState(out int pquns);

        public const string SelfCopyFormatName = "Cuerda.SelfCopy";

        private static readonly List<uint> PrivateFormats = new List<uint>();

        public static void InitPrivacyFormats()
        {
            string[] names = new string[]
            {
                "ExcludeClipboardContentFromMonitorProcessing",
                "Clipboard Viewer Ignore",
                SelfCopyFormatName
            };
            for (int i = 0; i < names.Length; i++)
            {
                uint id = RegisterClipboardFormat(names[i]);
                if (id != 0) PrivateFormats.Add(id);
            }
        }

        public static bool IsClipboardPrivate()
        {
            try
            {
                for (int i = 0; i < PrivateFormats.Count; i++)
                {
                    if (IsClipboardFormatAvailable(PrivateFormats[i]))
                        return true;
                }
            }
            catch { }
            return false;
        }

        public static bool IsFullscreenActive()
        {
            try
            {
                int state;
                int hr = SHQueryUserNotificationState(out state);
                if (hr == 0 && (state == 2 || state == 3 || state == 4))
                    return true;
            }
            catch { }
            return false;
        }
    }

    // =========================================================================
    // 2. Motor OCR 100 % Offline Nativo de Windows (Windows.Media.Ocr)
    // =========================================================================
    internal static class LocalOcrService
    {
        private static WinRtOcr.OcrEngine _engine;
        private static bool _initialized = false;
        private static readonly object _lock = new object();

        private static WinRtOcr.OcrEngine GetEngine()
        {
            lock (_lock)
            {
                if (!_initialized)
                {
                    _initialized = true;
                    try
                    {
                        _engine = WinRtOcr.OcrEngine.TryCreateFromUserProfileLanguages();
                        if (_engine == null && WinRtOcr.OcrEngine.AvailableRecognizerLanguages.Count > 0)
                        {
                            _engine = WinRtOcr.OcrEngine.TryCreateFromLanguage(
                                WinRtOcr.OcrEngine.AvailableRecognizerLanguages[0]);
                        }
                    }
                    catch
                    {
                        _engine = null;
                    }
                }
                return _engine;
            }
        }

        public static async Task<string> ExtractTextAsync(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
                return "";

            WinRtOcr.OcrEngine engine = GetEngine();
            if (engine == null)
                return "";

            try
            {
                using (FileStream fs = new FileStream(imagePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    Windows.Storage.Streams.IRandomAccessStream ras = fs.AsRandomAccessStream();
                    WinRtImaging.BitmapDecoder decoder = await WinRtImaging.BitmapDecoder.CreateAsync(ras);
                    using (WinRtImaging.SoftwareBitmap bmp = await decoder.GetSoftwareBitmapAsync(
                        WinRtImaging.BitmapPixelFormat.Bgra8,
                        WinRtImaging.BitmapAlphaMode.Premultiplied))
                    {
                        if (bmp.PixelWidth > WinRtOcr.OcrEngine.MaxImageDimension ||
                            bmp.PixelHeight > WinRtOcr.OcrEngine.MaxImageDimension)
                        {
                            return "";
                        }

                        WinRtOcr.OcrResult result = await engine.RecognizeAsync(bmp);
                        return result?.Text ?? "";
                    }
                }
            }
            catch
            {
                return "";
            }
        }
    }

    // =========================================================================
    // 3. Modelo de Datos de cada Elemento Colgado
    // =========================================================================
    internal enum ItemKind
    {
        Image,
        Note,
        Link
    }

    internal class LineItem
    {
        public string Id;
        public ItemKind Kind;
        public string Title;
        public string Text;
        public string OcrText;
        public string ImagePath;
        public string Fingerprint;
        public bool IsTempCacheFile;
        public BitmapSource Image;
        public bool Pinned;
        public double Angle;
        public double AngularVel;
        public double BreezePhase;

        private static readonly Random Rng = new Random();

        public LineItem()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 10);
            Title = "";
            Text = "";
            OcrText = "";
            Fingerprint = "";
            IsTempCacheFile = false;
            BreezePhase = Rng.NextDouble() * Math.PI * 2.0;
        }

        public bool Matches(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string q = query.Trim().ToLowerInvariant();
            string name = string.IsNullOrEmpty(ImagePath) ? "" : Path.GetFileName(ImagePath);
            string all = ((Title ?? "") + " " + (Text ?? "") + " " + (OcrText ?? "") + " " + name).ToLowerInvariant();
            return all.Contains(q);
        }
    }

    internal class UndoEntry
    {
        public string Action;
        public LineItem Item;
        public int Index;
    }

    internal class CardHitBox
    {
        public LineItem Item;
        public Rect CardRect;
        public Rect CloseRect;
    }

    // =========================================================================
    // 4. Ventana Flotante "Hold" (Mantener siempre encima mientras trabajas)
    // =========================================================================
    internal class HeldWindow : Window
    {
        public HeldWindow(LineItem item)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            MinWidth = 240;
            MinHeight = 160;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;

            Border outer = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(244, 24, 27, 36)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(65, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(8),
                Padding = new Thickness(10, 8, 10, 10)
            };

            DockPanel dock = new DockPanel();

            Grid header = new Grid
            {
                Margin = new Thickness(0, 0, 0, 8),
                Background = Brushes.Transparent
            };
            header.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };

            TextBlock title = new TextBlock
            {
                Text = string.IsNullOrEmpty(item.Title) ? "Elemento flotante" : item.Title,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(2, 0, 28, 0)
            };
            header.Children.Add(title);

            Button closeBtn = new Button
            {
                Content = "✕",
                Width = 22,
                Height = 22,
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            closeBtn.Click += (s, e) => Close();
            header.Children.Add(closeBtn);

            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            if (item.Kind == ItemKind.Image && item.Image != null)
            {
                Image img = new Image
                {
                    Source = item.Image,
                    Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                img.MouseLeftButtonDown += (s, e) => { try { DragMove(); } catch { } };
                dock.Children.Add(img);
                Width = Math.Min(540, Math.Max(280, item.Image.PixelWidth * 0.6 + 40));
                Height = Math.Min(420, Math.Max(200, item.Image.PixelHeight * 0.6 + 64));
            }
            else
            {
                TextBox box = new TextBox
                {
                    Text = item.Text ?? "",
                    IsReadOnly = true,
                    TextWrapping = TextWrapping.Wrap,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                    Background = Brushes.Transparent,
                    Foreground = new SolidColorBrush(Color.FromRgb(248, 250, 252)),
                    BorderThickness = new Thickness(0),
                    FontFamily = new FontFamily("Segoe UI"),
                    FontSize = 13
                };
                dock.Children.Add(box);
                Width = 340;
                Height = 230;
            }

            outer.Child = dock;
            Content = outer;
        }
    }

    // =========================================================================
    // 5. Editor Rápido de Notas (Doble clic en nota)
    // =========================================================================
    internal class NoteEditorWindow : Window
    {
        private readonly TextBox _editor;
        public string EditedText => _editor.Text;

        public NoteEditorWindow(string initialText)
        {
            Title = "Editar nota";
            Width = 460;
            Height = 320;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(24, 27, 36));

            DockPanel root = new DockPanel { Margin = new Thickness(12) };

            StackPanel buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 10, 0, 0)
            };

            Button cancelBtn = new Button
            {
                Content = "Cancelar",
                Width = 90,
                Height = 30,
                Margin = new Thickness(0, 0, 8, 0)
            };
            cancelBtn.Click += (s, e) => { DialogResult = false; Close(); };

            Button saveBtn = new Button
            {
                Content = "Guardar",
                Width = 90,
                Height = 30,
                IsDefault = true
            };
            saveBtn.Click += (s, e) => { DialogResult = true; Close(); };

            buttons.Children.Add(cancelBtn);
            buttons.Children.Add(saveBtn);
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);

            _editor = new TextBox
            {
                Text = initialText ?? "",
                AcceptsReturn = true,
                AcceptsTab = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Background = new SolidColorBrush(Color.FromRgb(34, 38, 50)),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 72, 94)),
                Padding = new Thickness(8),
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13
            };
            root.Children.Add(_editor);
            Content = root;
        }
    }

    // =========================================================================
    // 6. Lienzo Principal de la Cuerda con Física de Péndulo a 60 FPS
    // =========================================================================
    internal class ClotheslineCanvas : FrameworkElement
    {
        private const double CardW = 148.0;
        private const double CardH = 108.0;
        private const double CardGap = 18.0;
        private const double KnotGap = 38.0;
        private const double RopeYBase = 24.0;

        public List<LineItem> FilteredItems = new List<LineItem>();
        public int SelectedIndex = -1;
        public bool ShowQuickNumbers = false;
        public bool IsContextMenuOpen = false;

        private string _hoveredId = null;
        private readonly List<CardHitBox> _hitBoxes = new List<CardHitBox>();
        private Point? _pressPos = null;
        private LineItem _pressedItem = null;
        private string _toastText = "";
        private DateTime _toastUntil = DateTime.MinValue;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private double _lastFrameSec = 0.0;

        public event Action<LineItem> ItemCopied;
        public event Action<LineItem> ItemCopiedOcrText;
        public event Action<LineItem> ItemDeleted;
        public event Action<LineItem> ItemTogglePin;
        public event Action<LineItem> ItemHold;
        public event Action<LineItem> ItemOpened;
        public event Action<LineItem> ItemSaved;

        private static readonly Typeface FontBold = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private static readonly Typeface FontSemi = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        private static readonly Typeface FontNorm = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface FontCode = new Typeface(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        public ClotheslineCanvas()
        {
            Focusable = true;
            CompositionTarget.Rendering += OnRenderTick;
        }

        public void SetItems(List<LineItem> allItems, string query)
        {
            List<LineItem> pinned = new List<LineItem>();
            List<LineItem> unpinned = new List<LineItem>();
            for (int i = 0; i < allItems.Count; i++)
            {
                LineItem it = allItems[i];
                if (!it.Matches(query)) continue;
                if (it.Pinned) pinned.Add(it);
                else unpinned.Add(it);
            }
            FilteredItems = new List<LineItem>();
            FilteredItems.AddRange(pinned);
            FilteredItems.AddRange(unpinned);
            if (SelectedIndex >= FilteredItems.Count)
                SelectedIndex = FilteredItems.Count - 1;
            InvalidateVisual();
        }

        public void FlashToast(string msg)
        {
            _toastText = msg;
            _toastUntil = DateTime.UtcNow.AddMilliseconds(1500);
            InvalidateVisual();
        }

        public void GiveWelcomeSwing()
        {
            for (int i = 0; i < FilteredItems.Count; i++)
            {
                FilteredItems[i].AngularVel += (i % 2 == 0) ? 20.0 : -20.0;
            }
        }

        private double RopeYAt(double x)
        {
            double w = Math.Max(1.0, ActualWidth);
            double norm = (x / w) * 2.0 - 1.0;
            double sag = 12.0 * (1.0 - norm * norm);
            return RopeYBase + sag;
        }

        private void OnRenderTick(object sender, EventArgs e)
        {
            double now = _clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, Math.Max(0.001, now - _lastFrameSec));
            _lastFrameSec = now;

            if (!IsVisible) return;

            for (int i = 0; i < FilteredItems.Count; i++)
            {
                LineItem item = FilteredItems[i];
                double breeze = Math.Sin(now * 1.15 + item.BreezePhase) * 0.9;
                double acc = -26.0 * (item.Angle - breeze) - 4.6 * item.AngularVel;
                item.AngularVel += acc * dt;
                item.Angle += item.AngularVel * dt;
                if (item.Angle > 24.0) item.Angle = 24.0;
                if (item.Angle < -24.0) item.Angle = -24.0;
            }
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w <= 0 || h <= 0) return;

            LinearGradientBrush bg = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1)
            };
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(215, 14, 16, 22), 0.0));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(135, 14, 16, 22), 0.78));
            bg.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 16, 22), 1.0));
            dc.DrawRectangle(bg, null, new Rect(0, 0, w, h));

            StreamGeometry ropeGeo = new StreamGeometry();
            using (StreamGeometryContext ctx = ropeGeo.Open())
            {
                int steps = 48;
                for (int i = 0; i <= steps; i++)
                {
                    double rx = (w * i) / steps;
                    double ry = RopeYAt(rx);
                    if (i == 0) ctx.BeginFigure(new Point(rx, ry), false, false);
                    else ctx.LineTo(new Point(rx, ry), true, true);
                }
            }
            ropeGeo.Freeze();

            dc.PushTransform(new TranslateTransform(0, 2));
            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)), 4.0), ropeGeo);
            dc.Pop();

            dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(238, 214, 196, 168)), 2.8), ropeGeo);

            List<LineItem> pinned = new List<LineItem>();
            List<LineItem> unpinned = new List<LineItem>();
            for (int i = 0; i < FilteredItems.Count; i++)
            {
                if (FilteredItems[i].Pinned) pinned.Add(FilteredItems[i]);
                else unpinned.Add(FilteredItems[i]);
            }

            _hitBoxes.Clear();

            if (FilteredItems.Count == 0)
            {
                FormattedText emptyFt = MakeText(
                    "La cuerda está vacía  ·  Haz una captura (Win+Shift+S) o copia texto, enlaces o imágenes",
                    FontNorm, 13, Color.FromArgb(205, 226, 232, 240));
                dc.DrawText(emptyFt, new Point((w - emptyFt.Width) / 2.0, 74));
            }
            else
            {
                bool hasKnot = pinned.Count > 0 && unpinned.Count > 0;
                double totalW = FilteredItems.Count * CardW + Math.Max(0, FilteredItems.Count - 1) * CardGap;
                if (hasKnot) totalW += KnotGap;

                double cursorX = Math.Max(24.0, (w - totalW) / 2.0);
                int globalIdx = 0;

                for (int i = 0; i < pinned.Count; i++)
                {
                    double cx = cursorX + CardW / 2.0;
                    DrawCard(dc, pinned[i], new Point(cx, RopeYAt(cx)), globalIdx == SelectedIndex, 0);
                    cursorX += CardW + CardGap;
                    globalIdx++;
                }

                if (hasKnot)
                {
                    double kx = cursorX - CardGap / 2.0 + KnotGap / 2.0;
                    double ky = RopeYAt(kx);
                    dc.DrawEllipse(
                        new SolidColorBrush(Color.FromRgb(206, 185, 152)),
                        new Pen(new SolidColorBrush(Color.FromRgb(120, 98, 72)), 1.5),
                        new Point(kx, ky), 6.5, 5.0);
                    cursorX += KnotGap;
                }

                for (int i = 0; i < unpinned.Count; i++)
                {
                    double cx = cursorX + CardW / 2.0;
                    int qnum = (i < 9) ? (i + 1) : 0;
                    DrawCard(dc, unpinned[i], new Point(cx, RopeYAt(cx)), globalIdx == SelectedIndex, qnum);
                    cursorX += CardW + CardGap;
                    globalIdx++;
                }
            }

            if (!string.IsNullOrEmpty(_toastText) && DateTime.UtcNow < _toastUntil)
            {
                double pillW = 240;
                double pillH = 28;
                Rect pill = new Rect((w - pillW) / 2.0, h - 34, pillW, pillH);
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(238, 20, 24, 34)),
                    new Pen(new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)), 1.0),
                    pill, 14, 14);
                FormattedText tft = MakeText(_toastText, FontSemi, 11.5, Color.FromRgb(248, 250, 252));
                dc.DrawText(tft, new Point(pill.X + (pill.Width - tft.Width) / 2.0, pill.Y + (pill.Height - tft.Height) / 2.0));
            }
        }

        private void DrawCard(DrawingContext dc, LineItem item, Point anchor, bool isSelected, int quickNum)
        {
            bool isHovered = (item.Id == _hoveredId);
            double cardTop = 12.0;
            Rect cardLocal = new Rect(-CardW / 2.0, cardTop, CardW, CardH);

            dc.PushTransform(new TranslateTransform(anchor.X, anchor.Y));
            dc.PushTransform(new RotateTransform(item.Angle));

            Rect shadowRect = new Rect(cardLocal.X - 2, cardLocal.Y + 4, cardLocal.Width + 4, cardLocal.Height + 3);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(isHovered ? (byte)135 : (byte)95, 0, 0, 0)), null, shadowRect, 12, 12);

            Color borderCol = isSelected
                ? Color.FromArgb(245, 96, 165, 250)
                : (isHovered ? Color.FromArgb(165, 255, 255, 255) : Color.FromArgb(72, 255, 255, 255));
            Color fillCol = (item.Kind == ItemKind.Note)
                ? Color.FromArgb(245, 252, 249, 238)
                : ((item.Kind == ItemKind.Link) ? Color.FromArgb(242, 26, 32, 46) : Color.FromArgb(236, 30, 34, 44));

            dc.DrawRoundedRectangle(
                new SolidColorBrush(fillCol),
                new Pen(new SolidColorBrush(borderCol), (isSelected || isHovered) ? 2.0 : 1.2),
                cardLocal, 11, 11);

            Rect inner = new Rect(cardLocal.X + 6, cardLocal.Y + 6, cardLocal.Width - 12, cardLocal.Height - 12);

            if (item.Kind == ItemKind.Image && item.Image != null)
            {
                dc.PushClip(new RectangleGeometry(inner, 7, 7));
                double imgW = item.Image.PixelWidth;
                double imgH = item.Image.PixelHeight;
                if (imgW > 0 && imgH > 0)
                {
                    double scale = Math.Max(inner.Width / imgW, inner.Height / imgH);
                    double drawW = imgW * scale;
                    double drawH = imgH * scale;
                    Rect dest = new Rect(inner.X + (inner.Width - drawW) / 2.0, inner.Y + (inner.Height - drawH) / 2.0, drawW, drawH);
                    dc.DrawImage(item.Image, dest);
                }
                dc.Pop();
            }
            else if (item.Kind == ItemKind.Note)
            {
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(Color.FromArgb(215, 245, 197, 66)),
                    null,
                    new Rect(inner.X, inner.Y, inner.Width, 5), 2.5, 2.5);

                string raw = item.Text ?? "";
                string[] lines = raw.Replace("\r\n", "\n").Split('\n');
                string head = "Nota";
                List<string> rest = new List<string>();
                for (int i = 0; i < lines.Length; i++)
                {
                    string ln = lines[i].Trim();
                    if (ln.Length == 0) continue;
                    if (head == "Nota") head = ln;
                    else rest.Add(ln);
                }

                FormattedText headFt = MakeText(head, FontBold, 11, Color.FromRgb(28, 30, 38));
                headFt.MaxTextWidth = inner.Width - 4;
                headFt.MaxLineCount = 1;
                headFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(headFt, new Point(inner.X + 2, inner.Y + 9));

                bool isCode = raw.Contains("{") || raw.Contains("=>") || raw.Contains("def ") || raw.Contains("class ");
                string bodyText = rest.Count > 0 ? string.Join("\n", rest.ToArray()) : raw;
                FormattedText bodyFt = MakeText(bodyText, isCode ? FontCode : FontNorm, 9.8, Color.FromRgb(71, 85, 105));
                bodyFt.MaxTextWidth = inner.Width - 4;
                bodyFt.MaxTextHeight = Math.Max(14, inner.Height - 28);
                bodyFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(bodyFt, new Point(inner.X + 2, inner.Y + 26));
            }
            else if (item.Kind == ItemKind.Link)
            {
                string host = "Enlace";
                string path = "/";
                try
                {
                    Uri u = new Uri((item.Text ?? "").Trim());
                    host = u.Host;
                    path = string.IsNullOrEmpty(u.PathAndQuery) ? "/" : u.PathAndQuery;
                }
                catch { }

                Rect badge = new Rect(inner.X + 2, inner.Y + 4, inner.Width - 4, 24);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(60, 59, 130, 246)), null, badge, 6, 6);

                FormattedText hostFt = MakeText(host, FontBold, 11, Color.FromRgb(147, 197, 253));
                hostFt.MaxTextWidth = badge.Width - 12;
                hostFt.MaxLineCount = 1;
                hostFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(hostFt, new Point(badge.X + 6, badge.Y + 4));

                FormattedText pathFt = MakeText(path, FontNorm, 10, Color.FromRgb(203, 213, 225));
                pathFt.MaxTextWidth = inner.Width - 8;
                pathFt.MaxTextHeight = inner.Height - 36;
                pathFt.Trimming = TextTrimming.CharacterEllipsis;
                dc.DrawText(pathFt, new Point(inner.X + 4, inner.Y + 34));
            }

            Rect pinRect = new Rect(-6.5, -10.0, 13.0, 27.0);
            LinearGradientBrush pinGrad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0.5),
                EndPoint = new Point(1, 0.5)
            };
            if (item.Pinned)
            {
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(90, 96, 108), 0.0));
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(142, 150, 166), 0.5));
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(72, 78, 90), 1.0));
            }
            else
            {
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(186, 142, 92), 0.0));
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(232, 194, 144), 0.5));
                pinGrad.GradientStops.Add(new GradientStop(Color.FromRgb(168, 124, 76), 1.0));
            }
            dc.DrawRoundedRectangle(pinGrad, new Pen(new SolidColorBrush(Color.FromArgb(115, 0, 0, 0)), 1.0), pinRect, 3, 3);
            dc.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(215, 220, 224, 232)), 1.6), new Point(-5.5, 2.0), new Point(5.5, 2.0));

            if (quickNum > 0 && (ShowQuickNumbers || isHovered))
            {
                Rect nRect = new Rect(cardLocal.Left + 6, cardLocal.Bottom - 22, 18, 18);
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(220, 15, 23, 42)), null, nRect, 5, 5);
                FormattedText nft = MakeText(quickNum.ToString(), FontBold, 10, Colors.White);
                dc.DrawText(nft, new Point(nRect.X + (nRect.Width - nft.Width) / 2.0, nRect.Y + (nRect.Height - nft.Height) / 2.0));
            }

            if (isHovered)
            {
                Point cCenter = new Point(cardLocal.Right - 12, cardLocal.Top + 12);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(230, 239, 68, 68)), null, cCenter, 8, 8);
                Pen xPen = new Pen(Brushes.White, 1.5);
                dc.DrawLine(xPen, new Point(cCenter.X - 3.5, cCenter.Y - 3.5), new Point(cCenter.X + 3.5, cCenter.Y + 3.5));
                dc.DrawLine(xPen, new Point(cCenter.X + 3.5, cCenter.Y - 3.5), new Point(cCenter.X - 3.5, cCenter.Y + 3.5));
            }

            dc.Pop();
            dc.Pop();

            Rect worldCard = new Rect(anchor.X - CardW / 2.0, anchor.Y + cardTop, CardW, CardH);
            Rect worldClose = new Rect(worldCard.Right - 22, worldCard.Top + 2, 20, 20);
            _hitBoxes.Add(new CardHitBox { Item = item, CardRect = worldCard, CloseRect = worldClose });
        }

        private FormattedText MakeText(string text, Typeface tf, double size, Color col)
        {
            double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            return new FormattedText(
                text ?? "",
                CultureInfo.CurrentUICulture,
                FlowDirection.LeftToRight,
                tf,
                size,
                new SolidColorBrush(col),
                dpi);
        }

        private CardHitBox HitTestCard(Point p)
        {
            for (int i = _hitBoxes.Count - 1; i >= 0; i--)
            {
                if (_hitBoxes[i].CardRect.Contains(p))
                    return _hitBoxes[i];
            }
            return null;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Point p = e.GetPosition(this);
            CardHitBox hb = HitTestCard(p);
            string newHover = hb?.Item.Id;

            if (newHover != _hoveredId && hb != null)
            {
                hb.Item.AngularVel += (p.X > ActualWidth / 2.0) ? 28.0 : -28.0;
            }
            _hoveredId = newHover;
            Cursor = (hb != null) ? Cursors.Hand : Cursors.Arrow;

            if (_pressedItem != null && _pressPos.HasValue && e.LeftButton == MouseButtonState.Pressed)
            {
                Vector diff = p - _pressPos.Value;
                if (diff.Length > 14.0)
                {
                    LineItem dragged = _pressedItem;
                    _pressedItem = null;
                    _pressPos = null;
                    StartNativeDrag(dragged);
                }
            }
            base.OnMouseMove(e);
        }

        private void StartNativeDrag(LineItem item)
        {
            try
            {
                DataObject data = new DataObject();
                if (item.Kind == ItemKind.Image && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
                {
                    data.SetData(DataFormats.FileDrop, new string[] { item.ImagePath });
                }
                else
                {
                    data.SetData(DataFormats.UnicodeText, item.Text ?? "");
                }
                DragDrop.DoDragDrop(this, data, DragDropEffects.Copy | DragDropEffects.Move);
            }
            catch { }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Point p = e.GetPosition(this);
            CardHitBox hb = HitTestCard(p);
            if (hb == null) return;

            if (hb.CloseRect.Contains(p))
            {
                ItemDeleted?.Invoke(hb.Item);
                return;
            }

            if (e.ClickCount == 2)
            {
                _pressedItem = null;
                _pressPos = null;
                ItemOpened?.Invoke(hb.Item);
                return;
            }

            _pressPos = p;
            _pressedItem = hb.Item;
            base.OnMouseLeftButtonDown(e);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_pressedItem != null)
            {
                LineItem clicked = _pressedItem;
                _pressedItem = null;
                _pressPos = null;
                clicked.AngularVel += 34.0;
                ItemCopied?.Invoke(clicked);
            }
            base.OnMouseLeftButtonUp(e);
        }

        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
        {
            Point p = e.GetPosition(this);
            CardHitBox hb = HitTestCard(p);
            if (hb == null) return;

            LineItem target = hb.Item;
            ContextMenu menu = new ContextMenu();
            menu.Opened += (s, ev) => IsContextMenuOpen = true;
            menu.Closed += (s, ev) => IsContextMenuOpen = false;

            menu.Items.Add(MakeMenuItem("Copiar", () => ItemCopied?.Invoke(target)));
            if (target.Kind == ItemKind.Image && !string.IsNullOrWhiteSpace(target.OcrText))
            {
                menu.Items.Add(MakeMenuItem("Copiar texto detectado (OCR)", () => ItemCopiedOcrText?.Invoke(target)));
            }
            menu.Items.Add(MakeMenuItem(target.Pinned ? "Desfijar" : "Fijar a la izquierda del nudo", () => ItemTogglePin?.Invoke(target)));
            menu.Items.Add(MakeMenuItem("Mantener flotando en pantalla (Hold)", () => ItemHold?.Invoke(target)));
            menu.Items.Add(MakeMenuItem("Abrir / Editar", () => ItemOpened?.Invoke(target)));
            menu.Items.Add(MakeMenuItem("Guardar como...", () => ItemSaved?.Invoke(target)));
            menu.Items.Add(new Separator());
            menu.Items.Add(MakeMenuItem("Quitar de la cuerda", () => ItemDeleted?.Invoke(target)));

            menu.IsOpen = true;
            base.OnMouseRightButtonUp(e);
        }

        private static MenuItem MakeMenuItem(string header, Action onClick)
        {
            MenuItem mi = new MenuItem { Header = header };
            mi.Click += (s, e) => onClick();
            return mi;
        }
    }

    // =========================================================================
    // 7. Ventana Principal Desplegable, Portapapeles, Capturas, OCR y Bandeja
    // =========================================================================
    internal class MainClotheslineWindow : Window
    {
        private const int HotkeyToggle = 9001;
        private const int HotkeySearch = 9002;
        private const double BarHeight = 186.0;
        private const double SearchExtraHeight = 46.0;
        private const int MaxUnpinned = 12;

        private static readonly Regex UrlRegex = new Regex(@"^https?://[^\s/$.?#].[^\s]*$", RegexOptions.IgnoreCase);

        private readonly ClotheslineCanvas _canvas;
        private readonly Border _searchContainer;
        private readonly TextBox _searchBox;
        private readonly List<LineItem> _items = new List<LineItem>();
        private readonly Stack<UndoEntry> _undoStack = new Stack<UndoEntry>();
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly string _cacheDir;

        private WinForms.NotifyIcon _tray;
        private HwndSource _hwndSource;
        private DispatcherTimer _edgeTimer;
        private DispatcherTimer _clipboardDebounceTimer;

        private bool _isRevealed = false;
        private bool _searchVisible = false;
        private bool _hangImages = true;
        private bool _hangText = true;
        private bool _hangLinks = true;
        private bool _isQuitting = false;
        private uint _lastClipboardSeq = 0;
        private int _clipboardRetryCount = 0;
        private DateTime _suppressClipboardUntil = DateTime.MinValue;
        private DateTime? _topHoverSince = null;
        private WinForms.Screen _activeScreen = WinForms.Screen.PrimaryScreen;
        private readonly Dictionary<string, DateTime> _recentImageFingerprints = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> _recentWatchedFiles = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public MainClotheslineWindow()
        {
            Title = "Cuerda";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;

            _cacheDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Cuerda", "Cache");
            Directory.CreateDirectory(_cacheDir);

            StackPanel root = new StackPanel { Orientation = Orientation.Vertical };

            _canvas = new ClotheslineCanvas { Height = BarHeight };
            _canvas.ItemCopied += CopyItem;
            _canvas.ItemCopiedOcrText += CopyItemOcrText;
            _canvas.ItemDeleted += DeleteItem;
            _canvas.ItemTogglePin += TogglePin;
            _canvas.ItemHold += HoldItem;
            _canvas.ItemOpened += OpenItem;
            _canvas.ItemSaved += SaveItemAs;
            root.Children.Add(_canvas);

            _searchContainer = new Border
            {
                Height = SearchExtraHeight,
                Visibility = Visibility.Collapsed,
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(0, 4, 0, 6)
            };

            Border searchPill = new Border
            {
                Width = 460,
                Height = 34,
                CornerRadius = new CornerRadius(17),
                Background = new SolidColorBrush(Color.FromArgb(242, 20, 24, 34)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 96, 165, 250)),
                BorderThickness = new Thickness(1.2),
                Padding = new Thickness(14, 0, 14, 0)
            };

            _searchBox = new TextBox
            {
                Background = Brushes.Transparent,
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderThickness = new Thickness(0),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontFamily = new FontFamily("Segoe UI"),
                FontSize = 13,
                ToolTip = "Busca palabras dentro de tus capturas (OCR), notas y enlaces. Pulsa Enter para copiar."
            };
            _searchBox.TextChanged += (s, e) => RefreshCanvas();
            _searchBox.KeyDown += OnSearchBoxKeyDown;
            searchPill.Child = _searchBox;
            _searchContainer.Child = searchPill;
            root.Children.Add(_searchContainer);

            Content = root;

            SourceInitialized += OnSourceInitialized;
            KeyDown += OnWindowKeyDown;
            KeyUp += OnWindowKeyUp;
            Closing += OnWindowClosing;

            SetupTray();
            SetupClipboardTimer();
            SetupScreenshotWatchers();
            SetupEdgeTimer();
        }

        private void SetupClipboardTimer()
        {
            _clipboardDebounceTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(160)
            };
            _clipboardDebounceTimer.Tick += OnClipboardDebounceTick;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            int exStyle = NativeWin32.GetWindowLong(hwnd, NativeWin32.GWL_EXSTYLE);
            NativeWin32.SetWindowLong(hwnd, NativeWin32.GWL_EXSTYLE, exStyle | NativeWin32.WS_EX_TOOLWINDOW);

            _hwndSource = HwndSource.FromHwnd(hwnd);
            _hwndSource?.AddHook(WndProc);

            NativeWin32.InitPrivacyFormats();
            _lastClipboardSeq = NativeWin32.GetClipboardSequenceNumber();
            NativeWin32.AddClipboardFormatListener(hwnd);
            NativeWin32.RegisterHotKey(hwnd, HotkeyToggle, NativeWin32.MOD_CONTROL | NativeWin32.MOD_ALT | NativeWin32.MOD_NOREPEAT, NativeWin32.VK_T);
            NativeWin32.RegisterHotKey(hwnd, HotkeySearch, NativeWin32.MOD_CONTROL | NativeWin32.MOD_ALT | NativeWin32.MOD_NOREPEAT, NativeWin32.VK_F);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == NativeWin32.WM_HOTKEY)
            {
                int id = wParam.ToInt32();
                if (id == HotkeyToggle)
                {
                    ToggleReveal();
                    handled = true;
                }
                else if (id == HotkeySearch)
                {
                    RevealLine(true);
                    handled = true;
                }
            }
            else if (msg == NativeWin32.WM_CLIPBOARDUPDATE)
            {
                ScheduleClipboardCheck();
            }
            return IntPtr.Zero;
        }

        private void SetupTray()
        {
            _tray = new WinForms.NotifyIcon
            {
                Text = "Cuerda — Capturas y portapapeles arriba de la pantalla",
                Icon = BuildTrayIcon(),
                Visible = true
            };
            _tray.MouseClick += (s, e) =>
            {
                if (e.Button == WinForms.MouseButtons.Left) ToggleReveal();
            };

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Mostrar / Ocultar cuerda (Ctrl+Alt+T)", null, (s, e) => ToggleReveal());
            menu.Items.Add("Buscar en la cuerda / OCR (Ctrl+Alt+F)", null, (s, e) => RevealLine(true));
            menu.Items.Add(new WinForms.ToolStripSeparator());

            WinForms.ToolStripMenuItem subHang = new WinForms.ToolStripMenuItem("Colgar lo que copias");
            WinForms.ToolStripMenuItem miImg = new WinForms.ToolStripMenuItem("Imágenes") { CheckOnClick = true, Checked = _hangImages };
            miImg.Click += (s, e) => { _hangImages = miImg.Checked; _tray.Icon = BuildTrayIcon(); };

            WinForms.ToolStripMenuItem miTxt = new WinForms.ToolStripMenuItem("Texto (como Nota)") { CheckOnClick = true, Checked = _hangText };
            miTxt.Click += (s, e) => { _hangText = miTxt.Checked; _tray.Icon = BuildTrayIcon(); };

            WinForms.ToolStripMenuItem miLnk = new WinForms.ToolStripMenuItem("Enlaces web") { CheckOnClick = true, Checked = _hangLinks };
            miLnk.Click += (s, e) => { _hangLinks = miLnk.Checked; _tray.Icon = BuildTrayIcon(); };

            subHang.DropDownItems.Add(miImg);
            subHang.DropDownItems.Add(miTxt);
            subHang.DropDownItems.Add(miLnk);
            menu.Items.Add(subHang);

            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Limpiar elementos no fijados", null, (s, e) =>
            {
                _items.RemoveAll(i => !i.Pinned);
                RefreshCanvas();
            });
            menu.Items.Add("Salir", null, (s, e) => QuitApplication());

            _tray.ContextMenuStrip = menu;
        }

        private Drawing.Icon BuildTrayIcon()
        {
            using (Drawing.Bitmap bmp = new Drawing.Bitmap(32, 32))
            using (Drawing.Graphics g = Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Drawing.Color.Transparent);
                using (Drawing.Pen p = new Drawing.Pen(Drawing.Color.FromArgb(240, 224, 204, 174), 2.5f))
                {
                    g.DrawLine(p, 3, 9, 29, 9);
                }
                bool active = _hangImages || _hangText || _hangLinks;
                using (Drawing.Brush b = new Drawing.SolidBrush(active ? Drawing.Color.FromArgb(96, 165, 250) : Drawing.Color.Gray))
                {
                    g.FillRectangle(b, 8, 11, 16, 15);
                }
                using (Drawing.Brush pin = new Drawing.SolidBrush(Drawing.Color.FromArgb(220, 174, 114)))
                {
                    g.FillRectangle(pin, 13, 5, 6, 8);
                }
                return Drawing.Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void ScheduleClipboardCheck()
        {
            if (DateTime.UtcNow < _suppressClipboardUntil || NativeWin32.IsClipboardPrivate())
            {
                _lastClipboardSeq = NativeWin32.GetClipboardSequenceNumber();
                _clipboardDebounceTimer?.Stop();
                return;
            }
            _clipboardRetryCount = 0;
            if (_clipboardDebounceTimer != null)
            {
                _clipboardDebounceTimer.Stop();
                _clipboardDebounceTimer.Start();
            }
        }

        private void OnClipboardDebounceTick(object sender, EventArgs e)
        {
            _clipboardDebounceTimer.Stop();

            uint seq = NativeWin32.GetClipboardSequenceNumber();
            if (seq == _lastClipboardSeq) return;

            if (DateTime.UtcNow < _suppressClipboardUntil || NativeWin32.IsClipboardPrivate())
            {
                _lastClipboardSeq = seq;
                return;
            }

            if (OnClipboardUpdated())
            {
                _lastClipboardSeq = seq;
                _clipboardRetryCount = 0;
            }
            else if (_clipboardRetryCount < 3)
            {
                _clipboardRetryCount++;
                _clipboardDebounceTimer.Start();
            }
            else
            {
                _lastClipboardSeq = seq;
                _clipboardRetryCount = 0;
            }
        }

        private static string ComputeImageFingerprint(BitmapSource bmp)
        {
            if (bmp == null || bmp.PixelWidth <= 0 || bmp.PixelHeight <= 0)
                return "";

            try
            {
                int w = bmp.PixelWidth;
                int h = bmp.PixelHeight;
                BitmapSource src = (bmp.Format == PixelFormats.Bgr32)
                    ? bmp
                    : new FormatConvertedBitmap(bmp, PixelFormats.Bgr32, null, 0);

                int stride = w * 4;
                byte[] rowBuf = new byte[stride];
                int sampleRows = Math.Min(h, 48);

                using (SHA256 sha = SHA256.Create())
                {
                    byte[] dims = new byte[8];
                    BitConverter.GetBytes(w).CopyTo(dims, 0);
                    BitConverter.GetBytes(h).CopyTo(dims, 4);
                    sha.TransformBlock(dims, 0, 8, null, 0);

                    for (int r = 0; r < sampleRows; r++)
                    {
                        int y = (sampleRows == 1) ? 0 : (int)((long)r * (h - 1) / (sampleRows - 1));
                        src.CopyPixels(new Int32Rect(0, y, w, 1), rowBuf, stride, 0);
                        for (int x = 3; x < stride; x += 4)
                        {
                            rowBuf[x] = 0;
                        }
                        sha.TransformBlock(rowBuf, 0, stride, null, 0);
                    }

                    sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
                    return w.ToString() + "x" + h.ToString() + ":" + BitConverter.ToString(sha.Hash).Replace("-", "");
                }
            }
            catch
            {
                return "";
            }
        }

        private bool ShouldSkipDuplicateImage(string fingerprint, string permanentFilePath, bool isPermanentScreenshotFile)
        {
            if (string.IsNullOrEmpty(fingerprint))
                return false;

            DateTime now = DateTime.UtcNow;

            List<string> expired = null;
            foreach (KeyValuePair<string, DateTime> kv in _recentImageFingerprints)
            {
                if ((now - kv.Value).TotalSeconds > 30.0)
                {
                    if (expired == null) expired = new List<string>();
                    expired.Add(kv.Key);
                }
            }
            if (expired != null)
            {
                for (int i = 0; i < expired.Count; i++)
                    _recentImageFingerprints.Remove(expired[i]);
            }

            bool recentlySeen = _recentImageFingerprints.TryGetValue(fingerprint, out DateTime seenAt) &&
                                (now - seenAt).TotalSeconds < 12.0;
            bool sameAsLatestOnLine = _items.Count > 0 &&
                                      _items[0].Kind == ItemKind.Image &&
                                      _items[0].Fingerprint == fingerprint;

            if (recentlySeen || sameAsLatestOnLine)
            {
                _recentImageFingerprints[fingerprint] = now;
                if (isPermanentScreenshotFile &&
                    !string.IsNullOrEmpty(permanentFilePath) &&
                    _items.Count > 0 &&
                    _items[0].Kind == ItemKind.Image &&
                    _items[0].Fingerprint == fingerprint &&
                    _items[0].IsTempCacheFile)
                {
                    _items[0].ImagePath = permanentFilePath;
                    _items[0].Title = Path.GetFileName(permanentFilePath);
                    _items[0].IsTempCacheFile = false;
                }
                return true;
            }

            _recentImageFingerprints[fingerprint] = now;
            return false;
        }

        private bool OnClipboardUpdated()
        {
            if (DateTime.UtcNow < _suppressClipboardUntil) return true;
            if (NativeWin32.IsClipboardPrivate()) return true;

            try
            {
                if (_hangImages &&
                    WinForms.Clipboard.ContainsImage() &&
                    !WinForms.Clipboard.ContainsData(WinForms.DataFormats.CommaSeparatedValue))
                {
                    using (Drawing.Image img = WinForms.Clipboard.GetImage())
                    {
                        if (img != null)
                        {
                            byte[] pngBytes;
                            using (MemoryStream ms = new MemoryStream())
                            {
                                img.Save(ms, Drawing.Imaging.ImageFormat.Png);
                                pngBytes = ms.ToArray();
                            }

                            BitmapSource bmp = LoadFrozenBitmapFromBytes(pngBytes);
                            if (bmp != null)
                            {
                                string fp = ComputeImageFingerprint(bmp);
                                if (ShouldSkipDuplicateImage(fp, null, false))
                                    return true;

                                string outPath = Path.Combine(_cacheDir, $"captura_{DateTime.Now.Ticks}.png");
                                File.WriteAllBytes(outPath, pngBytes);
                                AddItem(new LineItem
                                {
                                    Kind = ItemKind.Image,
                                    Title = Path.GetFileName(outPath),
                                    ImagePath = outPath,
                                    Fingerprint = fp,
                                    IsTempCacheFile = true,
                                    Image = bmp,
                                    AngularVel = 42.0
                                });
                                return true;
                            }
                        }
                    }
                }

                if (WinForms.Clipboard.ContainsText())
                {
                    string raw = (WinForms.Clipboard.GetText() ?? "").Trim();
                    if (raw.Length == 0) return true;
                    if (_items.Count > 0 && _items[0].Text == raw) return true;

                    if (UrlRegex.IsMatch(raw))
                    {
                        if (_hangLinks)
                        {
                            string host = "Enlace";
                            try { host = new Uri(raw).Host; } catch { }
                            AddItem(new LineItem
                            {
                                Kind = ItemKind.Link,
                                Title = host,
                                Text = raw,
                                AngularVel = -35.0
                            });
                        }
                    }
                    else if (_hangText)
                    {
                        string first = raw.Replace("\r\n", "\n").Split('\n')[0];
                        if (first.Length > 42) first = first.Substring(0, 42);
                        AddItem(new LineItem
                        {
                            Kind = ItemKind.Note,
                            Title = first,
                            Text = raw,
                            AngularVel = 35.0
                        });
                    }
                }
                return true;
            }
            catch (ExternalException)
            {
                return false;
            }
            catch
            {
                return true;
            }
        }

        private void SetupScreenshotWatchers()
        {
            string pics = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            string oneDrive = Environment.GetEnvironmentVariable("OneDrive") ?? "";
            List<string> dirs = new List<string>
            {
                Path.Combine(pics, "Screenshots"),
                Path.Combine(pics, "Capturas de pantalla")
            };
            if (!string.IsNullOrEmpty(oneDrive))
            {
                dirs.Add(Path.Combine(oneDrive, "Pictures", "Screenshots"));
                dirs.Add(Path.Combine(oneDrive, "Imágenes", "Capturas de pantalla"));
            }

            HashSet<string> added = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string rawDir in dirs)
            {
                if (string.IsNullOrWhiteSpace(rawDir) || !Directory.Exists(rawDir)) continue;
                string d;
                try
                {
                    d = Path.GetFullPath(rawDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                }
                catch { continue; }

                if (!added.Add(d)) continue;
                try
                {
                    FileSystemWatcher fsw = new FileSystemWatcher(d)
                    {
                        IncludeSubdirectories = false,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime
                    };
                    fsw.Created += OnScreenshotCreated;
                    fsw.EnableRaisingEvents = true;
                    _watchers.Add(fsw);
                }
                catch { }
            }
        }

        private void OnScreenshotCreated(object sender, FileSystemEventArgs e)
        {
            string ext = (Path.GetExtension(e.FullPath) ?? "").ToLowerInvariant();
            if (ext != ".png" && ext != ".jpg" && ext != ".jpeg" && ext != ".bmp") return;

            string filePath = e.FullPath;
            string fileNameKey = Path.GetFileName(filePath) ?? filePath;

            lock (_recentWatchedFiles)
            {
                DateTime now = DateTime.UtcNow;
                if (_recentWatchedFiles.TryGetValue(fileNameKey, out DateTime prev) &&
                    (now - prev).TotalSeconds < 10.0)
                {
                    return;
                }
                _recentWatchedFiles[fileNameKey] = now;
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                byte[] bytes = ReadCompleteFileWithRetry(filePath);
                if (bytes == null || bytes.Length == 0) return;

                BitmapSource bmp = LoadFrozenBitmapFromBytes(bytes);
                if (bmp == null) return;
                string fp = ComputeImageFingerprint(bmp);

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (ShouldSkipDuplicateImage(fp, filePath, true))
                        return;

                    AddItem(new LineItem
                    {
                        Kind = ItemKind.Image,
                        Title = Path.GetFileName(filePath),
                        ImagePath = filePath,
                        Fingerprint = fp,
                        IsTempCacheFile = false,
                        Image = bmp,
                        AngularVel = 46.0
                    });
                }));
            });
        }

        private static byte[] ReadCompleteFileWithRetry(string path)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Thread.Sleep(attempt == 0 ? 220 : 160);
                try
                {
                    if (!File.Exists(path)) continue;
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                    {
                        if (fs.Length <= 0) continue;
                        using (MemoryStream ms = new MemoryStream())
                        {
                            fs.CopyTo(ms);
                            return ms.ToArray();
                        }
                    }
                }
                catch
                {
                    // El archivo aún se está terminando de escribir en disco.
                }
            }
            return null;
        }

        private static BitmapSource LoadFrozenBitmapFromBytes(byte[] bytes)
        {
            try
            {
                if (bytes == null || bytes.Length == 0) return null;
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    return bi;
                }
            }
            catch { return null; }
        }

        private static BitmapSource LoadFrozenBitmap(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (MemoryStream ms = new MemoryStream())
                {
                    fs.CopyTo(ms);
                    return LoadFrozenBitmapFromBytes(ms.ToArray());
                }
            }
            catch { return null; }
        }

        private void AddItem(LineItem item)
        {
            _items.Insert(0, item);
            int unpinnedCount = 0;
            int lastUnpinnedIdx = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (!_items[i].Pinned)
                {
                    unpinnedCount++;
                    lastUnpinnedIdx = i;
                }
            }
            if (unpinnedCount > MaxUnpinned && lastUnpinnedIdx >= 0)
            {
                _items.RemoveAt(lastUnpinnedIdx);
            }
            RefreshCanvas();

            if (item.Kind == ItemKind.Image && !string.IsNullOrEmpty(item.ImagePath))
            {
                _ = IndexItemOcrAsync(item);
            }
        }

        private async Task IndexItemOcrAsync(LineItem item)
        {
            string pathSnapshot = item.ImagePath;
            string detected = await Task.Run(() => LocalOcrService.ExtractTextAsync(pathSnapshot));
            if (!string.IsNullOrWhiteSpace(detected))
            {
                item.OcrText = detected;
                if (_searchVisible)
                {
                    await Dispatcher.BeginInvoke(new Action(RefreshCanvas));
                }
            }
        }

        private void RefreshCanvas()
        {
            _canvas.SetItems(_items, _searchVisible ? _searchBox.Text : "");
        }

        private void CopyItem(LineItem item)
        {
            _suppressClipboardUntil = DateTime.UtcNow.AddMilliseconds(1500);
            try
            {
                WinForms.DataObject data = new WinForms.DataObject();
                data.SetData(NativeWin32.SelfCopyFormatName, true);
                if (item.Kind == ItemKind.Image && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
                {
                    using (Drawing.Image img = Drawing.Image.FromFile(item.ImagePath))
                    {
                        data.SetImage(new Drawing.Bitmap(img));
                    }
                    StringCollection sc = new StringCollection { item.ImagePath };
                    data.SetFileDropList(sc);
                }
                else
                {
                    data.SetText(item.Text ?? "");
                }
                WinForms.Clipboard.SetDataObject(data, true);
                _lastClipboardSeq = NativeWin32.GetClipboardSequenceNumber();
                _canvas.FlashToast("✓ Copiado al portapapeles");
            }
            catch { }
        }

        private void CopyItemOcrText(LineItem item)
        {
            if (string.IsNullOrWhiteSpace(item.OcrText)) return;
            _suppressClipboardUntil = DateTime.UtcNow.AddMilliseconds(1500);
            try
            {
                WinForms.DataObject data = new WinForms.DataObject();
                data.SetData(NativeWin32.SelfCopyFormatName, true);
                data.SetText(item.OcrText);
                WinForms.Clipboard.SetDataObject(data, true);
                _lastClipboardSeq = NativeWin32.GetClipboardSequenceNumber();
                _canvas.FlashToast("✓ Texto OCR copiado");
            }
            catch { }
        }

        private void DeleteItem(LineItem item)
        {
            int idx = _items.IndexOf(item);
            if (idx < 0) return;
            _items.RemoveAt(idx);
            _undoStack.Push(new UndoEntry { Action = "delete", Item = item, Index = idx });
            RefreshCanvas();
            _canvas.FlashToast("Quitado (Ctrl+Z deshacer)");
        }

        private void TogglePin(LineItem item)
        {
            item.Pinned = !item.Pinned;
            item.AngularVel += 36.0;
            _undoStack.Push(new UndoEntry { Action = "pin", Item = item });
            RefreshCanvas();
            _canvas.FlashToast(item.Pinned ? "Fijado a la izquierda" : "Desfijado");
        }

        private void UndoLast()
        {
            if (_undoStack.Count == 0) return;
            UndoEntry ue = _undoStack.Pop();
            if (ue.Action == "delete")
            {
                _items.Insert(Math.Min(ue.Index, _items.Count), ue.Item);
            }
            else if (ue.Action == "pin")
            {
                ue.Item.Pinned = !ue.Item.Pinned;
            }
            RefreshCanvas();
            _canvas.FlashToast("↩ Acción deshecha");
        }

        private void HoldItem(LineItem item)
        {
            HeldWindow hw = new HeldWindow(item);
            hw.Show();
            HideLine();
        }

        private void OpenItem(LineItem item)
        {
            try
            {
                if (item.Kind == ItemKind.Link)
                {
                    Process.Start(new ProcessStartInfo(item.Text.Trim()) { UseShellExecute = true });
                }
                else if (item.Kind == ItemKind.Image && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
                {
                    Process.Start(new ProcessStartInfo(item.ImagePath) { UseShellExecute = true });
                }
                else if (item.Kind == ItemKind.Note)
                {
                    NoteEditorWindow dlg = new NoteEditorWindow(item.Text);
                    if (dlg.ShowDialog() == true)
                    {
                        string updated = (dlg.EditedText ?? "").Trim();
                        if (updated.Length > 0)
                        {
                            item.Text = updated;
                            item.Title = updated.Replace("\r\n", "\n").Split('\n')[0];
                            RefreshCanvas();
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveItemAs(LineItem item)
        {
            SaveFileDialog sfd = new SaveFileDialog();
            if (item.Kind == ItemKind.Image && !string.IsNullOrEmpty(item.ImagePath) && File.Exists(item.ImagePath))
            {
                sfd.Filter = "Imagen PNG (*.png)|*.png";
                sfd.FileName = string.IsNullOrEmpty(item.Title) ? "captura.png" : item.Title;
                if (sfd.ShowDialog() == true)
                {
                    File.Copy(item.ImagePath, sfd.FileName, true);
                    _canvas.FlashToast("✓ Guardado");
                }
            }
            else
            {
                sfd.Filter = "Texto (*.txt)|*.txt|Markdown (*.md)|*.md";
                sfd.FileName = "nota.txt";
                if (sfd.ShowDialog() == true)
                {
                    File.WriteAllText(sfd.FileName, item.Text ?? "");
                    _canvas.FlashToast("✓ Guardado");
                }
            }
        }

        private void GetDpiScale(out double scaleX, out double scaleY)
        {
            scaleX = 1.0;
            scaleY = 1.0;
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src?.CompositionTarget != null)
            {
                Matrix m = src.CompositionTarget.TransformToDevice;
                scaleX = m.M11;
                scaleY = m.M22;
            }
        }

        public void RevealLine(bool withSearch)
        {
            if (NativeWin32.IsFullscreenActive() && !withSearch) return;

            NativeWin32.GetCursorPos(out NativeWin32.POINT pt);
            _activeScreen = WinForms.Screen.FromPoint(new Drawing.Point(pt.X, pt.Y));

            GetDpiScale(out double sx, out double sy);

            _searchVisible = withSearch;
            _searchContainer.Visibility = withSearch ? Visibility.Visible : Visibility.Collapsed;
            double totalH = BarHeight + (withSearch ? SearchExtraHeight : 0.0);

            Left = _activeScreen.Bounds.Left / sx;
            Width = _activeScreen.Bounds.Width / sx;
            Height = totalH;
            double targetTop = _activeScreen.Bounds.Top / sy;

            RefreshCanvas();

            if (!_isRevealed)
            {
                _isRevealed = true;
                Top = targetTop - totalH;
                Show();

                DoubleAnimation anim = new DoubleAnimation(targetTop - totalH, targetTop, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                BeginAnimation(TopProperty, anim);
                _canvas.GiveWelcomeSwing();
            }
            else
            {
                BeginAnimation(TopProperty, null);
                Top = targetTop;
            }

            if (withSearch)
            {
                Activate();
                _searchBox.Focus();
                _searchBox.SelectAll();
            }
        }

        public void HideLine()
        {
            if (!_isRevealed) return;
            _isRevealed = false;
            _searchVisible = false;
            _searchBox.Text = "";
            _searchContainer.Visibility = Visibility.Collapsed;

            GetDpiScale(out _, out double sy);
            double hiddenTop = (_activeScreen.Bounds.Top / sy) - Height - 10.0;

            DoubleAnimation anim = new DoubleAnimation(Top, hiddenTop, TimeSpan.FromMilliseconds(180))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
            };
            anim.Completed += (s, e) => { if (!_isRevealed) Hide(); };
            BeginAnimation(TopProperty, anim);
        }

        private void ToggleReveal()
        {
            if (_isRevealed) HideLine();
            else
            {
                RevealLine(false);
                Activate();
            }
        }

        private void SetupEdgeTimer()
        {
            _edgeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(55) };
            _edgeTimer.Tick += OnEdgeTimerTick;
            _edgeTimer.Start();
        }

        private void OnEdgeTimerTick(object sender, EventArgs e)
        {
            if (!NativeWin32.GetCursorPos(out NativeWin32.POINT pt)) return;

            WinForms.Screen scr = WinForms.Screen.FromPoint(new Drawing.Point(pt.X, pt.Y));
            Drawing.Rectangle b = scr.Bounds;

            if (!_isRevealed)
            {
                double zoneLeft = b.Left + b.Width * 0.30;
                double zoneRight = b.Left + b.Width * 0.70;
                bool inTop = (pt.X >= zoneLeft && pt.X <= zoneRight && pt.Y <= b.Top + 3);

                if (inTop)
                {
                    if (!_topHoverSince.HasValue)
                        _topHoverSince = DateTime.UtcNow;
                    else if ((DateTime.UtcNow - _topHoverSince.Value).TotalMilliseconds >= 160)
                    {
                        _topHoverSince = null;
                        RevealLine(false);
                    }
                }
                else
                {
                    _topHoverSince = null;
                }
            }
            else if (!_searchVisible && !_canvas.IsContextMenuOpen)
            {
                GetDpiScale(out _, out double sy);
                double limitY = _activeScreen.Bounds.Top + (Height + 40.0) * sy;
                if (pt.Y > limitY)
                {
                    HideLine();
                }
            }
        }

        private void OnSearchBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && _canvas.FilteredItems.Count > 0)
            {
                CopyItem(_canvas.FilteredItems[0]);
                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                HideLine();
                e.Handled = true;
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
            if (ctrl)
            {
                _canvas.ShowQuickNumbers = true;
                _canvas.InvalidateVisual();
            }

            if (e.Key == Key.Escape) { HideLine(); return; }
            if (ctrl && e.Key == Key.Z && !_searchBox.IsFocused) { UndoLast(); return; }

            if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D9)
            {
                int idx = (int)(e.Key - Key.D1);
                List<LineItem> unpinned = _canvas.FilteredItems.FindAll(i => !i.Pinned);
                if (idx >= 0 && idx < unpinned.Count) CopyItem(unpinned[idx]);
                return;
            }

            if (_searchBox.IsFocused) return;

            if (e.Key == Key.Right && _canvas.FilteredItems.Count > 0)
            {
                _canvas.SelectedIndex = (_canvas.SelectedIndex + 1) % _canvas.FilteredItems.Count;
                _canvas.InvalidateVisual();
            }
            else if (e.Key == Key.Left && _canvas.FilteredItems.Count > 0)
            {
                _canvas.SelectedIndex = (_canvas.SelectedIndex <= 0) ? (_canvas.FilteredItems.Count - 1) : (_canvas.SelectedIndex - 1);
                _canvas.InvalidateVisual();
            }
            else if (e.Key == Key.Enter && _canvas.SelectedIndex >= 0 && _canvas.SelectedIndex < _canvas.FilteredItems.Count)
            {
                CopyItem(_canvas.FilteredItems[_canvas.SelectedIndex]);
            }
            else if ((e.Key == Key.Delete || e.Key == Key.Back) && _canvas.SelectedIndex >= 0 && _canvas.SelectedIndex < _canvas.FilteredItems.Count)
            {
                DeleteItem(_canvas.FilteredItems[_canvas.SelectedIndex]);
            }
        }

        private void OnWindowKeyUp(object sender, KeyEventArgs e)
        {
            if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control)
            {
                _canvas.ShowQuickNumbers = false;
                _canvas.InvalidateVisual();
            }
        }

        private void QuitApplication()
        {
            if (_isQuitting) return;
            _isQuitting = true;

            try { _clipboardDebounceTimer?.Stop(); } catch { }
            try { _edgeTimer?.Stop(); } catch { }

            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                NativeWin32.UnregisterHotKey(hwnd, HotkeyToggle);
                NativeWin32.UnregisterHotKey(hwnd, HotkeySearch);
                NativeWin32.RemoveClipboardFormatListener(hwnd);
            }
            catch { }

            foreach (FileSystemWatcher fsw in _watchers)
            {
                try { fsw.Dispose(); } catch { }
            }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            Application.Current.Shutdown();
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            QuitApplication();
        }
    }

    // =========================================================================
    // 8. Punto de Entrada
    // =========================================================================
    internal static class Program
    {
        [STAThread]
        public static void Main()
        {
            using (Mutex mutex = new Mutex(true, "Local\\CuerdaWin_SingleInstance_Mutex", out bool createdNew))
            {
                if (!createdNew) return;
                Application app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                MainClotheslineWindow win = new MainClotheslineWindow();
                win.Show();
                win.Hide();
                win.Dispatcher.BeginInvoke(new Action(() => win.RevealLine(false)), DispatcherPriority.ApplicationIdle);
                app.Run();
            }
        }
    }
}
