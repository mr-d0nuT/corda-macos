using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CordaWin
{
    /// <summary>Lee lo que se copia en Windows y escribe lo que se copia desde la cuerda.</summary>
    internal sealed class ClipboardInbox
    {
        private const string OwnMark = "Corda.CopiaPropia";
        private const string HistoryFlag = "CanIncludeInClipboardHistory";
        private static readonly string[] PrivateMarks =
        {
            "ExcludeClipboardContentFromMonitorProcessing",
            "Clipboard Viewer Ignore"
        };
        private const int MaxAttempts = 4;

        private readonly DispatcherTimer _settle;
        private readonly Func<bool> _wantsPictures;
        private uint _lastRead;
        private int _attempts;

        /// <summary>Imagen copiada, en PNG.</summary>
        public event Action<byte[]> PictureCopied;
        public event Action<string> TextCopied;
        public event Action<string[]> FilesCopied;

        public ClipboardInbox(SystemMessages messages, Func<bool> wantsPictures)
        {
            _wantsPictures = wantsPictures;
            _lastRead = Native.GetClipboardSequenceNumber();
            // Muchos programas escriben el portapapeles en varios pasos: se espera a que terminen.
            _settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            _settle.Tick += (s, e) => ReadOnce();
            messages.ClipboardChanged += () =>
            {
                _attempts = 0;
                _settle.Stop();
                _settle.Start();
            };
        }

        private void ReadOnce()
        {
            _settle.Stop();
            uint current = Native.GetClipboardSequenceNumber();
            if (current == _lastRead) return;
            try
            {
                Read();
                _lastRead = current;
            }
            catch (ExternalException) when (++_attempts < MaxAttempts)
            {
                _settle.Start();   // otro programa lo tiene abierto
            }
            catch
            {
                _lastRead = current;
            }
        }

        private void Read()
        {
            Forms.IDataObject data = Forms.Clipboard.GetDataObject();
            if (data == null || data.GetDataPresent(OwnMark) || IsPrivate(data)) return;

            // Excel ofrece las celdas también como imagen; ahí interesa el texto.
            if (_wantsPictures() && Forms.Clipboard.ContainsImage() &&
                !data.GetDataPresent(Forms.DataFormats.CommaSeparatedValue))
            {
                using (Drawing.Image image = Forms.Clipboard.GetImage())
                {
                    if (image != null)
                    {
                        using (MemoryStream png = new MemoryStream())
                        {
                            image.Save(png, Drawing.Imaging.ImageFormat.Png);
                            PictureCopied?.Invoke(png.ToArray());
                        }
                        return;
                    }
                }
            }

            if (data.GetData(Forms.DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                if (!IsCut(data)) FilesCopied?.Invoke(files);
                return;
            }

            string text = Forms.Clipboard.ContainsText() ? Forms.Clipboard.GetText().Trim() : "";
            if (text.Length > 0) TextCopied?.Invoke(text);
        }

        /// <summary>Con Ctrl + X el archivo está a punto de irse a otra carpeta: no hay a qué apuntar.</summary>
        private static bool IsCut(Forms.IDataObject data)
        {
            const int copy = 1, move = 2;
            return data.GetData("Preferred DropEffect") is MemoryStream effect && effect.Length >= 4 &&
                   (BitConverter.ToInt32(effect.ToArray(), 0) & (copy | move)) == move;
        }

        /// <summary>Los gestores de contraseñas marcan así lo que nadie debe conservar.</summary>
        private static bool IsPrivate(Forms.IDataObject data)
        {
            foreach (string mark in PrivateMarks)
            {
                if (data.GetDataPresent(mark)) return true;
            }
            if (!data.GetDataPresent(HistoryFlag)) return false;
            return data.GetData(HistoryFlag) is MemoryStream flag && flag.Length >= 4 &&
                   BitConverter.ToInt32(flag.ToArray(), 0) == 0;
        }

        /// <summary>Lanza una excepción si el portapapeles no se deja escribir.</summary>
        public void Write(Garment garment)
        {
            Forms.DataObject data = new Forms.DataObject();
            if (garment.Kind == GarmentKind.File)
            {
                StringCollection files = new StringCollection();
                files.AddRange(Array.FindAll(garment.Files, FileKeeper.Exists));
                data.SetFileDropList(files);
                Publish(data);
                return;
            }
            if (garment.Kind != GarmentKind.Picture)
            {
                data.SetText(garment.Text);
                Publish(data);
                return;
            }
            using (Drawing.Bitmap bitmap = Pictures.ToDrawingBitmap(garment))
            {
                data.SetImage(bitmap);
                if (garment.HasFile) data.SetFileDropList(new StringCollection { garment.FilePath });
                Publish(data);
            }
        }

        /// <summary>El texto copiado, o null si no hay o si un gestor de contraseñas lo ha marcado como privado.</summary>
        public static string ReadableText()
        {
            try
            {
                Forms.IDataObject data = Forms.Clipboard.GetDataObject();
                if (data == null || IsPrivate(data) || !Forms.Clipboard.ContainsText()) return null;
                string text = Forms.Clipboard.GetText();
                return string.IsNullOrWhiteSpace(text) ? null : text;
            }
            catch (ExternalException)
            {
                return null;    // otro programa lo tiene abierto
            }
        }

        public void WriteText(string text) => Put(text);

        /// <summary>Copia un texto sin que se cuelgue. Lanza una excepción si el portapapeles no se deja escribir.</summary>
        public static void Put(string text)
        {
            Forms.DataObject data = new Forms.DataObject();
            data.SetText(text);
            Publish(data);
        }

        private static void Publish(Forms.DataObject data)
        {
            data.SetData(OwnMark, "1");   // para no volver a colgar lo que sale de la propia cuerda
            Forms.Clipboard.SetDataObject(data, true, 5, 60);
        }
    }
}
