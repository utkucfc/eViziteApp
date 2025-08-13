using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace eViziteApp
{
    public sealed class UpdateOptions
    {
        public string ChannelUrl { get; init; } = "";  // version.json (GitHub asset linki)
        public string LaunchExeName { get; init; } = "eViziteApp.exe";
        public string UpdaterExeName { get; init; } = "UpdateTool.exe";
        public string TempFolderName { get; init; } = "eViziteApp_Update";
    }

    public static class Updater
    {
        private class Manifest
        {
            public string version { get; set; } = "";
            public string zipUrl { get; set; } = "";
            public string sha256 { get; set; } = "";
            public string launch { get; set; } = "";
        }

        public static async Task CheckAndUpdateAsync(UpdateOptions opt, CancellationToken ct = default)
        {
            try
            {
                var m = await FetchManifestAsync(opt.ChannelUrl, ct);
                if (!IsRemoteNewer(m.version)) return;

                var tmpZip = await DownloadAsync(m.zipUrl, opt.TempFolderName, m.version, ct);

                if (!string.IsNullOrWhiteSpace(m.sha256)) VerifySha256(tmpZip, m.sha256);

                LaunchUpdaterAndExit(opt.UpdaterExeName,
                    AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar),
                    tmpZip,
                    string.IsNullOrWhiteSpace(m.launch) ? opt.LaunchExeName : m.launch);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Update] atlandı: " + ex.Message);
            }
        }

        static async Task<Manifest> FetchManifestAsync(string url, CancellationToken ct)
        {
            using var http = NewHttp();
            using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            r.EnsureSuccessStatusCode();
            await using var s = await r.Content.ReadAsStreamAsync(ct);
            var m = await JsonSerializer.DeserializeAsync<Manifest>(s, cancellationToken: ct) ?? throw new("version.json okunamadı");
            if (string.IsNullOrWhiteSpace(m.version) || string.IsNullOrWhiteSpace(m.zipUrl)) throw new("version.json eksik");
            return m;
        }

        static bool IsRemoteNewer(string remote)
        {
            if (!Version.TryParse(remote, out var rv)) return false;
            var lv = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0, 0);
            return rv > lv;
        }

        static HttpClient NewHttp()
        {
            var h = new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All, UseProxy = true, Proxy = WebRequest.DefaultWebProxy, AllowAutoRedirect = true };
            var c = new HttpClient(h) { Timeout = TimeSpan.FromMinutes(5) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("eViziteApp-Updater/1.0");
            return c;
        }

        static async Task<string> DownloadAsync(string url, string tempFolder, string version, CancellationToken ct)
        {
            var dir = Path.Combine(Path.GetTempPath(), tempFolder);
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, $"pkg_{version}.zip");

            using var http = NewHttp();
            using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            r.EnsureSuccessStatusCode();
            await using var fs = File.Create(target);
            await r.Content.CopyToAsync(fs, ct);
            return target;
        }

        static void VerifySha256(string file, string expectedHex)
        {
            using var sha = SHA256.Create();
            using var fs = File.OpenRead(file);
            var hex = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
            if (!hex.Equals(expectedHex.Trim().ToLowerInvariant(), StringComparison.Ordinal)) throw new("SHA256 doğrulaması başarısız");
        }

        static void LaunchUpdaterAndExit(string updaterExeName, string appDir, string zipPath, string launchExe)
        {
            var updaterPath = Path.Combine(appDir, updaterExeName);
            if (!File.Exists(updaterPath)) throw new FileNotFoundException("Updater bulunamadı", updaterPath);

            var args = $"--appdir \"{appDir}\" --zip \"{zipPath}\" --launch \"{launchExe}\" --pid {Environment.ProcessId}";
            Process.Start(new ProcessStartInfo { FileName = updaterPath, Arguments = args, UseShellExecute = false, CreateNoWindow = true });
            Environment.Exit(0);
        }
    }
}