using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Threading;
using BigCityLegacy.Api;
using Newtonsoft.Json;

internal sealed class PluginRepository
{
    internal readonly string Root;
    internal readonly bool Alternate, Local;
    internal PluginRepository()
    {
        Alternate = LegacyRepository.Current == LegacyRepositorySource.Codeberg;
#if DEBUG
        Local = PluginManagerSettings.Local;
        if (Local)
        {
            Root = Path.GetFullPath(PluginManagerSettings.LocalPath);
            return;
        }

#endif
        string custom = Alternate ? PluginManagerSettings.Codeberg : PluginManagerSettings.Github;
        Root = PluginManagerSettings.Custom ? custom : (Alternate ? "https://codeberg.org/LxgacyTeam/community-plugins/raw/branch/main/" : "https://raw.githubusercontent.com/LxgacyTeam/community-plugins/main/");
        Root = Normalize(Root, Alternate);
    }

    internal PluginRepository(string root, bool alternate, bool local)
    {
#if !DEBUG
 if(local)throw new InvalidOperationException("Local repositories are Debug-only.");
#endif
        Root = root;
        Alternate = alternate;
        Local = local;
    }

    internal static string Normalize(string url, bool alternate)
    {
        url = (url ?? "").Trim().TrimEnd('/');
        var uri = new Uri(url);
        if (uri.Scheme != "https" && uri.Scheme != "http")
            throw new FormatException("HTTP(S) repository URL required.");
        if (uri.Host == "github.com" && uri.AbsolutePath.Trim('/').Split('/').Length == 2)
            url = "https://raw.githubusercontent.com" + uri.AbsolutePath + "/main";
        if (uri.Host == "codeberg.org" && uri.AbsolutePath.Trim('/').Split('/').Length == 2)
            url += "/raw/branch/main";
        return url + "/";
    }

    internal string Resolve(string path)
    {
        if (Uri.TryCreate(path, UriKind.Absolute, out var u))
        {
            if (u.Scheme != "https" && u.Scheme != "http")
                throw new IOException("Only HTTP(S) URLs are supported.");
            return u.AbsoluteUri;
        }

        if (Local)
        {
            var f = Path.GetFullPath(Path.Combine(Root, path));
            if (!f.StartsWith(Root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new IOException("Repository path escaped root.");
            return f;
        }

        return new Uri(new Uri(Root), path).AbsoluteUri;
    }

    internal Task<byte[]> Get(string path, int maximum = 4194304, Action<long, long> progress = null, CancellationToken cancellation = default(CancellationToken))
    {
        long last = 0;
        Action<long,long> report = progress == null ? (Action<long,long>)null : (done,total) => {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            if (done != total && (now-last) < System.Diagnostics.Stopwatch.Frequency/10) return;
            last=now;LegacyClientThread.Post(() => progress(done,total));
        };
        return Task.Run(() => GetCore(path,maximum,report,cancellation),cancellation);
    }

    private async Task<byte[]> GetCore(string path, int maximum = 4194304, Action<long, long> progress = null, CancellationToken cancellation = default(CancellationToken))
    {
        string location = Resolve(path);
        cancellation.ThrowIfCancellationRequested();
        bool remote = Uri.TryCreate(location, UriKind.Absolute, out var resolved) && (resolved.Scheme == "http" || resolved.Scheme == "https");
        if (!remote)
        {
            var info = new FileInfo(location);
            if (info.Length > maximum)
                throw new IOException("Repository file too large.");
            using (var input = File.OpenRead(location))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[65536];
                int count;
                while ((count = await input.ReadAsync(buffer, 0, buffer.Length, cancellation)) > 0)
                {
                    output.Write(buffer, 0, count);
                    progress?.Invoke(output.Length, info.Length);
                    cancellation.ThrowIfCancellationRequested();
                }

                return output.ToArray();
            }
        }

        using (var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        }

        )
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BigCityLegacy/1.5.0");
            using (var response = await client.GetAsync(location, HttpCompletionOption.ResponseHeadersRead, cancellation))
            {
                using (var abort = cancellation.Register(() => response.Dispose()))
                {
                    response.EnsureSuccessStatusCode();
                    long size = response.Content.Headers.ContentLength ?? -1;
                    if (size > maximum)
                        throw new IOException("Download too large.");
                    using (var input = await response.Content.ReadAsStreamAsync())
                    using (var output = new MemoryStream())
                    {
                        var block = new byte[65536];
                        int n;
                        while ((n = await input.ReadAsync(block, 0, block.Length, cancellation)) > 0)
                        {
                            if (output.Length + n > maximum)
                                throw new IOException("Download too large.");
                            cancellation.ThrowIfCancellationRequested();
                            output.Write(block, 0, n);
                            progress?.Invoke(output.Length, size);
                        }

                        return output.ToArray();
                    }
                }
            }
        }
    }

    internal async Task<T> Json<T>(string path)
    {
        return JsonConvert.DeserializeObject<T>(System.Text.Encoding.UTF8.GetString(await Get(path)));
    }
}

internal static class PluginManagerSettings
{
    const string Prefix = "BCL.PluginManager.";
    static int I(string k, int d = 0) => UnityEngine.PlayerPrefs.GetInt(Prefix + k, d);
    static void S(string k, int v)
    {
        if (UnityEngine.PlayerPrefs.HasKey(Prefix + k) && I(k) == v) return;
        UnityEngine.PlayerPrefs.SetInt(Prefix + k, v);
        UnityEngine.PlayerPrefs.Save();
    }

    static string T(string k) => UnityEngine.PlayerPrefs.GetString(Prefix + k, "");
    static void W(string k, string v)
    {
        if (T(k) == v) return;
        UnityEngine.PlayerPrefs.SetString(Prefix + k, v);
        UnityEngine.PlayerPrefs.Save();
    }

    internal static bool ShowApiDetails { get => I("showApiDetails") != 0; set => S("showApiDetails", value ? 1 : 0); }
    internal static bool ShowIncompatible { get => I("showIncompatible") != 0; set => S("showIncompatible", value ? 1 : 0); }
    internal static int ManifestCache { get => Math.Max(0, Math.Min(2, I("manifestCache", 1))); set => S("manifestCache", value); }
    internal static bool PreloadManifests { get => I("preloadManifests", 1) != 0; set => S("preloadManifests", value ? 1 : 0); }
    internal static string EmulatePlatform { get => T("emulatePlatform"); set => W("emulatePlatform", value); }
    internal static string EmulateVersion { get => T("emulateVersion"); set => W("emulateVersion", value); }
    internal static bool NotifyNew { get => I("notifyNew") != 0; set => S("notifyNew", value ? 1 : 0); }
    internal static bool NotifyUpdates { get => I("notify", 1) != 0; set => S("notify", value ? 1 : 0); }
    internal static bool BadgeNew { get => I("badgeNew", 1) != 0; set => S("badgeNew", value ? 1 : 0); }
#if DEBUG
    internal static bool ForceBadge { get => I("forceBadge") != 0; set => S("forceBadge", value ? 1 : 0); }
#endif
    internal static bool BadgeUpdates { get => I("badgeUpdates", 1) != 0; set => S("badgeUpdates", value ? 1 : 0); }
    internal static bool Force { get => I("force") != 0; set => S("force", value ? 1 : 0); }
    internal static bool Custom { get => I("custom") != 0; set => S("custom", value ? 1 : 0); }
    internal static bool Local { get => I("local") != 0; set => S("local", value ? 1 : 0); }
    internal static string LocalPath { get => T("localPath"); set => W("localPath", value); }
    internal static string Github { get => T("github"); set => W("github", value); }
    internal static string Codeberg { get => T("codeberg"); set => W("codeberg", value); }
    internal static int Button { get => I("button"); set => S("button", value); }
}
