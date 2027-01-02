using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualBasic.FileIO;

namespace CordaWin
{
    /// <summary>
    /// Mueve y copia los archivos que se cuelgan. Regla única: un original nunca se borra.
    /// Los movidos van a una carpeta visible, para encontrarlos aunque falte Corda.
    /// </summary>
    internal sealed class FileKeeper
    {
        private readonly string _moved;
        private readonly string _copies;

        public FileKeeper(string movedFolder, string copiesFolder)
        {
            _moved = movedFolder;
            _copies = copiesFolder;
        }

        public static string DefaultMovedFolder()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Corda");
        }

        public static bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

        /// <summary>Una unidad entera, o una carpeta que contenga las de Corda, solo admite acceso directo.</summary>
        public bool CanMoveOrCopy(string path)
        {
            string full = WithSlash(path);
            return NameOf(path) != path &&
                   !WithSlash(_moved).StartsWith(full, StringComparison.OrdinalIgnoreCase) &&
                   !WithSlash(_copies).StartsWith(full, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Lo que ya está en la carpeta de Corda puede ser de otra prenda: no se vuelve a mover.</summary>
        public bool CanMove(string path) => CanMoveOrCopy(path) && !IsHere(path);

        private static string WithSlash(string path)
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)) + Path.DirectorySeparatorChar;
        }

        // ---------------------------------------------------------------- copias

        public List<string> Copy(IEnumerable<string> paths)
        {
            List<string> copies = new List<string>();
            foreach (string path in paths)
            {
                string target = NewCopyPath(NameOf(path));
                if (Directory.Exists(path)) FileSystem.CopyDirectory(path, target, UIOption.AllDialogs, UICancelOption.ThrowException);
                else FileSystem.CopyFile(path, target, UIOption.AllDialogs, UICancelOption.ThrowException);
                copies.Add(target);
            }
            return copies;
        }

        /// <summary>Cada copia en una carpeta nueva, para que conserve su nombre.</summary>
        public string NewCopyPath(string name)
        {
            string folder = Path.Combine(_copies, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return Path.Combine(folder, name);
        }

        // ---------------------------------------------------------------- capturas solo en la cuerda

        /// <summary>Se lleva una captura a la carpeta de Corda. Si no puede, lanza una excepción y la deja donde estaba.</summary>
        public string Take(string path)
        {
            string target = NewCopyPath(NameOf(path));
            try
            {
                File.Move(path, target);
                return target;
            }
            catch
            {
                try { Directory.Delete(Path.GetDirectoryName(target)); }
                catch { }
                throw;
            }
        }

        /// <summary>
        /// Manda a la papelera una captura que solo estaba en la cuerda. Antes deja una copia en la
        /// caché, que se limpia sola, para poder deshacerlo.
        /// </summary>
        public static bool ThrowAway(Garment garment, string cacheFolder)
        {
            string file = garment.FilePath;
            if (!garment.OnlyHere || !File.Exists(file)) return true;
            try
            {
                string spare = Intake.NewCachePath(cacheFolder, Path.GetExtension(file));
                File.Copy(file, spare);
                File.SetLastWriteTimeUtc(spare, DateTime.UtcNow);   // la limpieza cuenta desde hoy, no desde que se hizo
                garment.FilePath = file;
                garment.Spare = spare;
            }
            catch
            {
                return false;   // sin poder deshacerlo, mejor no tocarla
            }
            return Recycle(file);
        }

        public static bool Recycle(string path)
        {
            try
            {
                FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Manda a la papelera las copias que ya no cuelgan. No las borra: puede que se
        /// abrieran desde la cuerda y se cambiaran.
        /// </summary>
        public void CleanCopies(ICollection<string> keep)
        {
            try
            {
                if (!Directory.Exists(_copies)) return;
                foreach (string folder in Directory.GetDirectories(_copies))
                {
                    if (Directory.GetLastWriteTimeUtc(folder) > DateTime.UtcNow.AddDays(-1)) continue;
                    string inside = WithSlash(folder);
                    if (keep.Any(path => path.StartsWith(inside, StringComparison.OrdinalIgnoreCase))) continue;
                    try { FileSystem.DeleteDirectory(folder, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin); }
                    catch { }
                }
            }
            catch { }
        }

        // ---------------------------------------------------------------- originales

        /// <summary>Trae los originales. Si uno falla, devuelve a su sitio los que ya había movido.</summary>
        public List<string> Move(IReadOnlyList<string> paths)
        {
            List<string> moved = new List<string>();
            try
            {
                foreach (string path in paths)
                {
                    string target = FreePath(_moved, NameOf(path));
                    MoveOne(path, target);
                    moved.Add(target);
                }
                return moved;
            }
            catch
            {
                for (int i = 0; i < moved.Count; i++)
                {
                    try { MoveOne(moved[i], paths[i]); }
                    catch { }   // sigue a salvo en la carpeta de Corda
                }
                throw;
            }
        }

        /// <summary>
        /// Devuelve los originales a la carpeta de la que salieron. Lo que no se pueda
        /// devolver se queda en la carpeta de Corda.
        /// </summary>
        /// <returns>false si alguno no ha podido volver.</returns>
        public bool Return(Garment garment)
        {
            if (garment.MovedFrom == null) return true;
            bool all = true;
            string[] now = (string[])garment.Files.Clone();
            for (int i = 0; i < now.Length; i++)
            {
                if (!IsHere(now[i])) continue;
                try
                {
                    string home = Path.GetDirectoryName(garment.MovedFrom[i]);
                    if (!Directory.Exists(home)) { all = false; continue; }
                    string target = FreePath(home, NameOf(garment.MovedFrom[i]));
                    MoveOne(now[i], target);
                    now[i] = target;
                }
                catch
                {
                    all = false;
                }
            }
            garment.Files = now;
            return all;
        }

        /// <summary>Al deshacer, los originales vuelven a la cuerda. Los que no puedan se quedan donde están.</summary>
        public void Retake(Garment garment)
        {
            if (garment.MovedFrom == null) return;
            string[] now = (string[])garment.Files.Clone();
            for (int i = 0; i < now.Length; i++)
            {
                if (IsHere(now[i])) continue;
                try
                {
                    string target = FreePath(_moved, NameOf(now[i]));
                    MoveOne(now[i], target);
                    garment.MovedFrom[i] = now[i];
                    now[i] = target;
                }
                catch { }
            }
            garment.Files = now;
        }

        private bool IsHere(string path)
        {
            return WithSlash(path).StartsWith(WithSlash(_moved), StringComparison.OrdinalIgnoreCase);
        }

        private static void MoveOne(string from, string to)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            // Sirve también entre discos distintos, y enseña el progreso si tarda.
            if (!Directory.Exists(from))
            {
                FileSystem.MoveFile(from, to, UIOption.AllDialogs, UICancelOption.ThrowException);
                return;
            }
            try
            {
                FileSystem.MoveDirectory(from, to, UIOption.AllDialogs, UICancelOption.ThrowException);
            }
            catch
            {
                // Una carpeta puede quedarse a medias entre dos discos: se vuelve a juntar donde estaba.
                try { if (Directory.Exists(to)) FileSystem.MoveDirectory(to, from, false); }
                catch { }
                throw;
            }
        }

        /// <summary>Una unidad como C:\ no tiene nombre: se usa la ruta.</summary>
        public static string NameOf(string path)
        {
            string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
            return name.Length > 0 ? name : path;
        }

        /// <summary>Nunca sustituye algo que ya exista: añade un número.</summary>
        private static string FreePath(string folder, string name)
        {
            string path = Path.Combine(folder, name);
            for (int i = 2; Exists(path); i++)
                path = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name));
            return path;
        }
    }
}
