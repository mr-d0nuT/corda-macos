using System;
using System.IO;
using Microsoft.Win32;

namespace CuerdaWin
{
    /// <summary>
    /// Arrancar con Windows: un acceso directo en la carpeta Inicio, el mismo que crea el
    /// instalador. Así el menú y el instalador siempre dicen lo mismo.
    /// </summary>
    internal sealed class StartupShortcut
    {
        /// <summary>Donde Windows apunta lo que se desactiva desde el Administrador de tareas.</summary>
        private const string ApprovalKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        private readonly string _file;
        private readonly string _target;

        public StartupShortcut(string file, string target)
        {
            _file = file;
            _target = target;
        }

        public static StartupShortcut ForThisUser() => new StartupShortcut(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Cuerda.lnk"),
            Environment.ProcessPath);

        public bool Enabled => File.Exists(_file) && !BlockedByWindows();

        public void Set(bool enabled)
        {
            if (!enabled)
            {
                File.Delete(_file);
                return;
            }
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic shortcut = shell.CreateShortcut(_file);
            shortcut.TargetPath = _target;
            shortcut.WorkingDirectory = Path.GetDirectoryName(_target);
            shortcut.Save();
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovalKey, true))
                key?.DeleteValue(Path.GetFileName(_file), false);
        }

        private bool BlockedByWindows()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ApprovalKey))
                return key?.GetValue(Path.GetFileName(_file)) is byte[] state && state.Length > 0 && (state[0] & 1) == 1;
        }
    }
}
