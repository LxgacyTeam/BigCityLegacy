using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BigCityLegacy.Api;
using Newtonsoft.Json;

internal sealed class LegacyPluginManifestCache : IDisposable
{
    private const int ManifestLimit = 64 * 1024;
    internal const int PreviewLimit = 8 * 1024 * 1024, ReadmeLimit = 1024 * 1024;
    private const int AssetMemoryLimit = 128 * 1024 * 1024;
    private sealed class Asset
    {
        internal Task<byte[]> Work;
        internal LinkedListNode<string> Node;
        internal int Size;
    }
    private readonly object gate = new object();
    private readonly Dictionary<string, Task<LegacyPluginManifestInfo>> entries =
        new Dictionary<string, Task<LegacyPluginManifestInfo>>(StringComparer.Ordinal);
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private readonly Dictionary<string, Asset> assets = new Dictionary<string, Asset>(StringComparer.Ordinal);
    private readonly LinkedList<string> assetOrder = new LinkedList<string>();
    private int assetBytes;
    private readonly CancellationToken token;
    private bool disposed;
    internal readonly PluginRepository Repository;
    internal readonly string Revision;
    internal readonly int Mode;

    internal LegacyPluginManifestCache(PluginRepository repository, string revision, int mode)
    {
        Repository = repository;
        Revision = revision;
        Mode = mode;
        token = lifetime.Token;
    }

    internal static string Hash(byte[] bytes)
    {
        using (var hash = SHA256.Create())
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
    }

    private static string SourceDirectory(PluginRepository repository) =>
        Path.Combine(PluginOperations.State, "manifests",
            Hash(Encoding.UTF8.GetBytes(repository.Root + "|" + repository.Local + "|" + repository.Alternate)));

    internal static void ClearDisk(PluginRepository repository)
    {
        string directory = SourceDirectory(repository);
        if (!Directory.Exists(directory)) return;
        foreach (var path in Directory.EnumerateFiles(directory))
            if (Path.GetExtension(path) == ".json" || Path.GetExtension(path) == ".bin") File.Delete(path);
    }

    internal Task<byte[]> GetAsset(string path, int limit)
    {
        if (string.IsNullOrWhiteSpace(path)) return Task.FromResult<byte[]>(null);
        if (Mode == 0) return Repository.Get(path, limit, cancellation: token);
        string key = limit + "|" + path;
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (assets.TryGetValue(key, out var existing))
            {
                if (!existing.Work.IsFaulted && !existing.Work.IsCanceled)
                {
                    assetOrder.Remove(existing.Node);
                    assetOrder.AddLast(existing.Node);
                    return existing.Work;
                }
                RemoveAsset(existing);
            }
            var asset = new Asset { Node = assetOrder.AddLast(key) };
            assets.Add(key, asset);
            asset.Work = Task.Run(async () =>
            {
                string diskPath = Mode == 2 ? Path.Combine(SourceDirectory(Repository),
                    Hash(Encoding.UTF8.GetBytes(Revision + "|" + key)) + ".bin") : null;
                byte[] bytes = ReadAsset(diskPath, limit);
                bool write = bytes == null && diskPath != null;
                if (bytes == null)
                    bytes = await Repository.Get(path, limit, cancellation: token).ConfigureAwait(false);
                lock (gate)
                {
                    token.ThrowIfCancellationRequested();
                    if (write) SaveAsset(diskPath, bytes);
                    asset.Size = bytes.Length;
                    assetBytes += asset.Size;
                    while (assetBytes > AssetMemoryLimit)
                    {
                        var oldest = assetOrder.First;
                        while (assets[oldest.Value].Size == 0) oldest = oldest.Next;
                        RemoveAsset(assets[oldest.Value]);
                    }
                }
                return bytes;
            }, token);
            return asset.Work;
        }
    }

    private void RemoveAsset(Asset asset)
    {
        assets.Remove(asset.Node.Value);
        assetOrder.Remove(asset.Node);
        assetBytes -= asset.Size;
    }

    private static byte[] ReadAsset(string path, int limit)
    {
        if (path == null || !File.Exists(path)) return null;
        try { return new FileInfo(path).Length <= limit ? File.ReadAllBytes(path) : null; }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { return null; }
    }

    private static void SaveAsset(string path, byte[] bytes)
    {
        string directory = Path.GetDirectoryName(path);
        string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            BigCityLegacyPlugin.Log?.LogWarning("Could not save plugin preview/readme cache: " + ex.Message);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    internal Task<LegacyPluginManifestInfo> Get(LegacyPluginCatalogEntry entry)
    {
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (Mode == 0) return Fetch(entry);
            if (!entries.TryGetValue(entry.Guid, out var work) || work.IsCanceled || work.IsFaulted)
                entries[entry.Guid] = work = Fetch(entry);
            return work;
        }
    }

    private Task<LegacyPluginManifestInfo> Fetch(LegacyPluginCatalogEntry entry) => Task.Run(async () =>
    {
        string path = Mode == 2 ? Path.Combine(SourceDirectory(Repository),
            Hash(Encoding.UTF8.GetBytes(Revision + "|" + entry.Guid + "|" + entry.Manifest)) + ".json") : null;
        if (path != null && File.Exists(path))
        {
            try
            {
                if (new FileInfo(path).Length <= ManifestLimit)
                    return Parse(File.ReadAllText(path), entry);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException || e is JsonException)
            {
                // Retry using the catalog's source when a disk entry is unreadable or stale.
            }
        }

        string json = Encoding.UTF8.GetString(await Repository.Get(entry.Manifest, ManifestLimit, cancellation: token).ConfigureAwait(false));
        var manifest = Parse(json, entry);
        lock (gate)
        {
            token.ThrowIfCancellationRequested();
            if (path != null)
            {
                try { LegacyFileStorage.WriteTextAtomically(path, json); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                { BigCityLegacyPlugin.Log?.LogWarning("Could not save plugin manifest cache: " + e.Message); }
            }
        }
        return manifest;
    }, token);

    private static LegacyPluginManifestInfo Parse(string json, LegacyPluginCatalogEntry entry)
    {
        var manifest = JsonConvert.DeserializeObject<LegacyPluginManifestInfo>(json);
        if (manifest == null) throw new FormatException("Empty manifest.");
        manifest.Validate();
        if (manifest.Guid != entry.Guid || manifest.Version != entry.Version || manifest.Type != entry.Type ||
            (manifest.MinimumBclVersion ?? "") != (entry.MinimumBclVersion ?? "") ||
            manifest.FeatureLevel != entry.FeatureLevel || manifest.ApiProtocolVersion != entry.ApiProtocolVersion ||
            manifest.PluginProtocolVersion != entry.PluginProtocolVersion)
            throw new FormatException("Catalog and manifest disagree.");
        return manifest;
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            lifetime.Cancel();
            lifetime.Dispose();
            entries.Clear();
            assets.Clear();
            assetOrder.Clear();
            assetBytes = 0;
        }
    }
}
