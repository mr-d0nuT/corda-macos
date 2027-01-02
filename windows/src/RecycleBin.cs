using System;
using System.Runtime.InteropServices;
using static CordaWin.Texts;

namespace CordaWin
{
    /// <summary>La papelera de reciclaje de todas las unidades. Puede tardar: nunca desde el hilo de las ventanas.</summary>
    internal class RecycleBin
    {
        /// <summary>Cuántos elementos tiene.</summary>
        public virtual long Count()
        {
            Info info = new Info { Size = (uint)Marshal.SizeOf<Info>() };
            Marshal.ThrowExceptionForHR(SHQueryRecycleBin(null, ref info));
            return info.Items;
        }

        /// <summary>Sin preguntar: antes hay que llamar a Confirm.</summary>
        public virtual void Empty() => Marshal.ThrowExceptionForHR(SHEmptyRecycleBin(IntPtr.Zero, null, NoConfirmation));

        /// <summary>Lo borrado así no se recupera: se pregunta siempre. Si se pulsa Intro sin mirar, no borra nada.</summary>
        public virtual bool Confirm(long count)
        {
            string what = count == 1 ? T("Se borrará 1 elemento para siempre. No se puede deshacer.") : T("Se borrarán {0} elementos para siempre. No se puede deshacer.", count);
            return MessageBox(IntPtr.Zero, T("¿Vaciar la papelera de reciclaje?") + "\n\n" + what, "Corda", YesNo | Warning | SecondIsDefault | ToFront | Topmost) == Yes;
        }

        private const uint NoConfirmation = 1, YesNo = 0x4, Warning = 0x30, SecondIsDefault = 0x100, ToFront = 0x10000, Topmost = 0x40000;
        private const int Yes = 6;

        [StructLayout(LayoutKind.Sequential)]
        private struct Info { public uint Size; public long Bytes, Items; }

        [DllImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", CharSet = CharSet.Unicode)] private static extern int SHQueryRecycleBin(string root, ref Info info);
        [DllImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", CharSet = CharSet.Unicode)] private static extern int SHEmptyRecycleBin(IntPtr window, string root, uint flags);
        [DllImport("user32.dll", EntryPoint = "MessageBoxW", CharSet = CharSet.Unicode)] private static extern int MessageBox(IntPtr owner, string text, string title, uint kind);
    }
}
