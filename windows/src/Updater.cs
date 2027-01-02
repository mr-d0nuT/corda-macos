using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CordaWin
{
    internal sealed record Release(Version Version, string Address, string Sha256, long Size);

    /// <summary>
    /// Busca, descarga e instala versiones nuevas desde las publicaciones de GitHub. Solo
    /// acepta el instalador si su huella es la que GitHub calculó al publicarlo.
    /// </summary>
    internal sealed class Updater
    {
        /// <summary>El número del repositorio, que no cambia aunque cambie de nombre.</summary>
        private const string Latest = "https://api.github.com/repositories/1514943235/releases/latest";
        private static readonly string[] Downloads =
        {
            "https://github.com/mr-d0nuT/corda-windows/releases/download/",
            "https://github.com/mr-d0nuT/cuerda-windows/releases/download/"   // como se llamaba el repositorio
        };
        private const string Installer = "CordaSetup.exe";

        private readonly HttpClient _http;
        private readonly string _folder;

        public Version Current { get; }

        public Updater(string folder, Version current = null, HttpMessageHandler network = null)
        {
            _folder = folder;
            Current = Short(current ?? Assembly.GetExecutingAssembly().GetName().Version);
            _http = new HttpClient(network ?? new HttpClientHandler());
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Corda", Current.ToString()));
        }

        /// <summary>La versión publicada, si es más nueva que esta. Si no, null. Sin conexión, lanza una excepción.</summary>
        public async Task<Release> FindAsync()
        {
            Release latest = Read(await _http.GetStringAsync(Latest));
            return latest != null && latest.Version > Current ? latest : null;
        }

        /// <summary>Null si la publicación no trae un instalador que se pueda comprobar.</summary>
        internal static Release Read(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;
                if (!Version.TryParse(root.GetProperty("tag_name").GetString().TrimStart('v'), out Version version)) return null;
                foreach (JsonElement asset in root.GetProperty("assets").EnumerateArray())
                {
                    if (asset.GetProperty("name").GetString() != Installer) continue;
                    string address = asset.GetProperty("browser_download_url").GetString();
                    string digest = asset.TryGetProperty("digest", out JsonElement value) ? value.GetString() ?? "" : "";
                    if (!Array.Exists(Downloads, d => address.StartsWith(d, StringComparison.OrdinalIgnoreCase)) || !digest.StartsWith("sha256:")) return null;
                    return new Release(Short(version), address, digest.Substring(7), asset.GetProperty("size").GetInt64());
                }
                return null;
            }
        }

        private static Version Short(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        /// <summary>Descarga el instalador y devuelve dónde está. Si no es el publicado, lo borra y lanza una excepción.</summary>
        public async Task<string> DownloadAsync(Release release, IProgress<double> progress, CancellationToken cancel)
        {
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, "CordaSetup-" + release.Version + ".exe");
            try
            {
                using (HttpResponseMessage answer = await _http.GetAsync(release.Address, HttpCompletionOption.ResponseHeadersRead, cancel))
                {
                    answer.EnsureSuccessStatusCode();
                    using (Stream source = await answer.Content.ReadAsStreamAsync(cancel))
                    using (FileStream file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
                    using (IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
                    {
                        byte[] buffer = new byte[81920];
                        long total = 0;
                        int read;
                        while ((read = await source.ReadAsync(buffer, cancel)) > 0)
                        {
                            total += read;
                            if (total > release.Size) break;
                            hash.AppendData(buffer, 0, read);
                            await file.WriteAsync(buffer.AsMemory(0, read), cancel);
                            progress?.Report((double)total / release.Size);
                        }
                        if (total != release.Size || !Convert.ToHexString(hash.GetHashAndReset()).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("El instalador descargado no es el publicado.");
                    }
                }
                return path;
            }
            catch
            {
                Clean();
                throw;
            }
        }

        /// <summary>
        /// Instala sin preguntar y vuelve a abrir Corda. Se conserva lo elegido al instalar,
        /// salvo el arranque con Windows, que puede haberse cambiado en el menú.
        /// </summary>
        internal static ProcessStartInfo Command(string installer, bool startsWithWindows)
        {
            ProcessStartInfo command = new ProcessStartInfo(installer) { UseShellExecute = false };
            command.ArgumentList.Add("/SILENT");
            command.ArgumentList.Add("/SUPPRESSMSGBOXES");
            command.ArgumentList.Add("/NORESTART");
            command.ArgumentList.Add("/REABRIR=1");
            command.ArgumentList.Add("/MERGETASKS=" + (startsWithWindows ? "startup" : "!startup"));
            return command;
        }

        /// <summary>Borra los instaladores ya usados o a medias.</summary>
        public void Clean()
        {
            try
            {
                if (!Directory.Exists(_folder)) return;
                foreach (string file in Directory.GetFiles(_folder, "CordaSetup-*.exe"))
                {
                    try { File.Delete(file); }
                    catch { }
                }
            }
            catch { }
        }
    }
}
