using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using BigCityLegacy.Api;
using UnityEngine;

internal static class VehiclePackages
{
    internal const string DisabledKey = "BCL.Vehicles.Disabled";
    internal static string Root => Path.Combine(LegacyHelpers.ModDataPath, "vehicles");

    internal static HashSet<string> Disabled() => new HashSet<string>(JsonConvert.DeserializeObject<string[]>(PlayerPrefs.GetString(DisabledKey, "[]")) ?? new string[0], StringComparer.OrdinalIgnoreCase);
    internal static void SetEnabled(string prefab, bool enabled)
    {
        var items = Disabled();
        if (enabled)
            items.Remove(prefab);
        else
            items.Add(prefab);
        PlayerPrefs.SetString(DisabledKey, JsonConvert.SerializeObject(items.OrderBy(x => x)));
        PlayerPrefs.Save();
    }

    internal static byte[] Read(ZipArchive zip, string name, int max)
    {
        var e = zip.GetEntry(name);
        if (e == null)
            return null;
        if (e.Length > max)
            throw new IOException("Vehicle metadata too large");
        using (var input = e.Open())
        using (var output = new MemoryStream())
        {
            input.CopyTo(output);
            if (output.Length > max)
                throw new IOException("Vehicle metadata too large");
            return output.ToArray();
        }
    }

    internal static LegacyPluginManifestInfo Metadata(ZipArchive zip, string id)
    {
        var raw = Read(zip, "manifest.json", 1048576);
        var m = raw == null ? new LegacyPluginManifestInfo() : JsonConvert.DeserializeObject<LegacyPluginManifestInfo>(System.Text.Encoding.UTF8.GetString(raw));
        if (m == null)
            throw new IOException("Invalid vehicle manifest");
        m.Type = "vehicle";
        if (string.IsNullOrEmpty(m.Prefab))
        {
            var ids = zip.Entries.Where(e => e.FullName.Split('/').Length == 2 && e.FullName.EndsWith(".carbundle", StringComparison.Ordinal)).Select(e => Path.GetFileNameWithoutExtension(e.FullName)).Distinct().ToArray();
            if (ids.Length != 1)
                throw new IOException("Ambiguous vehicle prefab");
            m.Prefab = ids[0];
        }

        if (!System.Text.RegularExpressions.Regex.IsMatch(m.Prefab ?? "", @"\A[A-Za-z0-9][A-Za-z0-9_.-]{1,63}\z"))
            throw new IOException("Invalid vehicle prefab");
        m.Guid = "vehicle." + m.Prefab;
        m.MissingName = string.IsNullOrEmpty(m.Name);
        m.Name = m.MissingName ? m.Prefab : m.Name;
        m.Version = string.IsNullOrEmpty(m.Version) ? "1.0.0" : m.Version;
        m.Author = m.Author ?? "";
        m.Platforms = zip.Entries.Select(e => e.FullName.Split('/')).Where(a => a.Length == 2 && a[1] == m.Prefab + ".carbundle" && new[] { "win", "linux", "macos" }.Contains(a[0])).Select(a => a[0]).Distinct().ToArray();
        if (m.Platforms.Length == 0)
            throw new IOException("No vehicle bundles");
        return m;
    }

    internal static IEnumerable<ManagedPlugin> Scan()
    {
        if (!Directory.Exists(Root))
            yield break;
        var disabled = Disabled();
        foreach (var file in Directory.GetFiles(Root, "*.zip"))
        {
            ManagedPlugin item = null;
            try
            {
                using (var zip = ZipFile.OpenRead(file))
                {
                    var m = Metadata(zip, Path.GetFileNameWithoutExtension(file));
                    item = new ManagedPlugin
                    {
                        Guid = m.Guid,
                        Name = m.Name,
                        Version = m.Version,
                        Path = file,
                        Disabled = disabled.Contains(m.Prefab),
                        Manifest = m,
                        Files = new List<string>
                        {
                            PluginInventory.Relative(file)
                        }
                    };
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Vehicles] " + file + ": " + e.Message);
            }

            if (item != null)
            {
                if (item.Manifest.MissingName || string.IsNullOrEmpty(item.Manifest.Fallback))
                {
                    try
                    {
                        var image = Preview(item);
                        if (image)
                            UnityEngine.Object.Destroy(image);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning(e.Message);
                    }
                }

                yield return item;
            }
        }
    }

    internal static Texture2D Preview(ManagedPlugin item)
    {
        using (var zip = ZipFile.OpenRead(item.Path))
        {
            var bytes = Read(zip, "preview.png", 8388608);
            if (bytes != null && !item.Manifest.MissingName && !string.IsNullOrEmpty(item.Manifest.Fallback))
            {
                var texture = new Texture2D(2, 2);
                if (texture.LoadImage(bytes))
                    return texture;
                UnityEngine.Object.Destroy(texture);
            }

            var platform = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "win" : Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "macos" : "linux";
            var entry = zip.GetEntry(platform + "/" + item.Manifest.Prefab + ".carbundle");
            if (entry == null)
                return null;
            string cache = Path.Combine(Root, ".cache", platform, item.Manifest.Prefab + ".carbundle");
            Directory.CreateDirectory(Path.GetDirectoryName(cache));
            if (!File.Exists(cache) || File.GetLastWriteTimeUtc(cache) < File.GetLastWriteTimeUtc(item.Path))
            {
                using (var input = entry.Open())
                using (var output = File.Create(cache))
                    input.CopyTo(output);
            }

            var existing = AssetBundle.GetAllLoadedAssetBundles().FirstOrDefault(x => x.name == item.Manifest.Prefab.ToLowerInvariant() + ".carbundle");
            var bundle = existing ?? AssetBundle.LoadFromFile(cache);
            if (!bundle)
                return null;
            try
            {
                var car = bundle.LoadAsset<GameObject>("car");
                var bindings = bundle.LoadAsset<TextAsset>("nativeBindings");
                if (car && string.IsNullOrEmpty(item.Manifest.Name))
                    item.Name = car.name;
                if (bindings && string.IsNullOrEmpty(item.Manifest.Fallback))
                    item.Manifest.Fallback = JsonConvert.DeserializeObject<Dictionary<string, string>>(bindings.text)["fallbackCar"];
                if (bytes != null)
                {
                    var image = new Texture2D(2, 2);
                    if (image.LoadImage(bytes))
                        return image;
                    UnityEngine.Object.Destroy(image);
                }

                var tex = bundle.LoadAsset<Texture2D>("Preview.png");
                if (car && item.Manifest.MissingName)
                {
                    item.Manifest.Name = car.name;
                    item.Name = car.name;
                    item.Manifest.MissingName = false;
                }

                return tex ? UnityEngine.Object.Instantiate(tex) : null;
            }
            finally
            {
                if (!existing)
                    bundle.Unload(true);
            }
        }
    }

    internal static LegacyMarkdownDocument Description(ManagedPlugin item)
    {
        using (var zip = ZipFile.OpenRead(item.Path))
        {
            var bytes = Read(zip, LegacyLocalizer.IsRussianLanguage ? "readme-ru.md" : "readme-en.md", 1048576) ?? Read(zip, "readme-en.md", 1048576);
            return bytes == null ? null : LegacyMarkdown.Parse(System.Text.Encoding.UTF8.GetString(bytes));
        }
    }

    internal static async Task Prepare(PluginOperation op, string platform, string staging, Dictionary<string, string> changes, Action<string, long, long> progress, CancellationToken cancel)
    {
        if (op.Kind == "vehicleEnable" || op.Kind == "vehicleDisable")
            return;
        if (op.Kind == "remove")
        {
            foreach (var file in op.Installed.Files)
            {
                if (changes.ContainsKey(file))
                    throw new IOException("Vehicle conflict");
                changes.Add(file, null);
            }

            return;
        }

        if (op.Kind != "install")
            throw new IOException("Unsupported vehicle operation");
        var repo = new PluginRepository(op.RepositoryRoot, op.Alternate, op.Local);
        byte[] bytes;
        try {
            bytes = await repo.Get(op.Manifest.Download(platform, op.Alternate), 536870912, (a, c) => progress?.Invoke(op.Guid, a, c), cancel);
        } catch (Exception) when(cancel.IsCancellationRequested) { throw new OperationCanceledException(cancel); }
        cancel.ThrowIfCancellationRequested();
        using (var zip = new ZipArchive(new MemoryStream(bytes)))
        {
            var m = Metadata(zip, op.Manifest.Prefab);
            if (m.Guid != op.Guid || m.Version != op.Manifest.Version || !m.Platforms.Contains(platform))
                throw new IOException("Vehicle package differs from catalogue");
            long total = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in zip.Entries)
            {
                if (!seen.Add(entry.FullName) || entry.FullName.Split('/').Any(x => x == ".." || x == "." || x.Contains(":")) || entry.FullName.StartsWith("/") || entry.FullName.Contains("\\") || ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000)
                    throw new IOException("Unsafe vehicle ZIP");
                if (!new[]
                {
                    "manifest.json",
                    "preview.png",
                    "readme-en.md",
                    "readme-ru.md"
                }.Contains(entry.FullName) && !new[]
                {
                    "win",
                    "linux",
                    "macos"
                }.Any(p => entry.FullName == p + "/" + m.Prefab + ".carbundle"))
                    throw new IOException("Unexpected vehicle package entry");
                total += entry.Length;
                if (total > 2147483648L)
                    throw new IOException("Vehicle ZIP too large");
            }

            string target = "BigCityLegacy/vehicles/" + m.Prefab + ".zip";
            var absolute = PluginFileTransaction.Resolve(BepInEx.Paths.GameRootPath, target);
            if (File.Exists(absolute) && (op.Installed == null || !op.Installed.Files.Contains(target)))
                throw new IOException("Vehicle file already exists");
            if (changes.ContainsKey(target))
                throw new IOException("Vehicle conflict");
            string staged = Path.Combine(staging, System.Guid.NewGuid().ToString("N") + ".zip");
            File.WriteAllBytes(staged, bytes);
            changes.Add(target, staged);
        }
    }
}
