using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Threading.Tasks;
using System.Threading;
using BepInEx;
using BigCityLegacy.Api;
using Newtonsoft.Json;

internal sealed class PluginOperation
{
    public string Kind, Guid;
    public ManagedPlugin Installed;
    public LegacyPluginManifestInfo Manifest;
    public string RepositoryRoot;
    public bool Alternate, Local;
}

internal sealed class PluginOperations
{
    internal static string State => Path.Combine(LegacyHelpers.ModDataPath, "plugin-manager");

    private CancellationTokenSource activeDownload;
    private string activeGuid;
    internal void Cancel(string guid)
    {
        if (activeGuid == guid)
            activeDownload?.Cancel();
    }

    internal List<PluginOperation> Items = new List<PluginOperation>();
    internal PluginOperations()
    {
        string f = Path.Combine(State, "queue.json");
        if (File.Exists(f))
            try
            {
                Items = JsonConvert.DeserializeObject<List<PluginOperation>>(File.ReadAllText(f)) ?? Items;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning(e.Message);
            }
    }

    internal void ClearApplied() { Items.Clear(); Save(); }

    void Save()
    {
        LegacyFileStorage.WriteTextAtomically(Path.Combine(State, "queue.json"), JsonConvert.SerializeObject(Items));
    }

    internal void Add(PluginOperation op)
    {
        if (op.Guid == BigCityLegacyPlugin.PluginGuid)
            throw new InvalidOperationException("BCL cannot manage itself.");
        if (File.Exists(Path.Combine(State, "apply.xml")))
            throw new InvalidOperationException("A prepared queue is pending. Restart first.");
        Items.RemoveAll(x => x.Guid == op.Guid);
        Items.Add(op);
        Items = Items.OrderBy(x => x.Kind == "install" ? 0 : x.Kind == "remove" ? 1 : 2).ToList();
        Save();
    }

    internal void Remove(PluginOperation op)
    {
        if (File.Exists(Path.Combine(State, "apply.xml")))
            throw new InvalidOperationException("Restart is already prepared.");
        activeDownload?.Cancel();
        Items.Remove(op);
        Save();
    }

    internal static Dictionary<string, string> Extract(byte[] bytes, string destination)
    {
        Directory.CreateDirectory(destination);
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        long total = 0;
        using (var zip = new ZipArchive(new MemoryStream(bytes), ZipArchiveMode.Read))
        {
            if (zip.Entries.Count > 20000)
                throw new IOException("Too many archive files.");
            foreach (var e in zip.Entries)
            {
                string path = e.FullName.Replace('\\', '/');
                if (path.EndsWith("/"))
                    continue;
                if (((e.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                    throw new IOException("Symbolic link in archive.");
                if (path.Split('/').Any(x => x == ".." || x == "." || x.Contains(":")) || path.StartsWith("/"))
                    throw new IOException("Unsafe ZIP path.");
                if (!(path.StartsWith("BepInEx/", StringComparison.OrdinalIgnoreCase) || path.StartsWith("BigCityLegacy/", StringComparison.OrdinalIgnoreCase)))
                    continue;
                if (path.EndsWith(".manager.json", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".manifest.json", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Archive contains reserved manager sidecar.");
                PluginFileTransaction.Resolve(Paths.GameRootPath, path);
                if (result.ContainsKey(path))
                    throw new IOException("Duplicate archive path.");
                total += e.Length;
                if (total > 2147483648L || e.Length > 1073741824L)
                    throw new IOException("Expanded ZIP too large.");
                string file = Path.Combine(destination, result.Count.ToString());
                using (var input = e.Open())
                using (var output = File.Create(file))
                {
                    byte[] block = new byte[65536];
                    int n;
                    long copied = 0;
                    while ((n = input.Read(block, 0, block.Length)) > 0)
                    {
                        copied += n;
                        if (copied > e.Length)
                            throw new IOException("ZIP length mismatch.");
                        output.Write(block, 0, n);
                    }

                    if (copied != e.Length)
                        throw new IOException("Incomplete ZIP entry.");
                }

                result.Add(path, file);
            }
        }

        if (result.Count == 0)
            throw new IOException("Archive has no supported plugin files.");
        return result;
    }

    internal async Task Prepare(string platform, Action<string, long, long> progress)
    {
        try
        {
            await PrepareCore(platform, progress);
        }
        finally
        {
            activeGuid = null;
            activeDownload?.Dispose();
            activeDownload = null;
        }
    }

    private async Task PrepareCore(string platform, Action<string, long, long> progress)
    {
        if (Items.Count == 0)
            return;
        if (!File.Exists(Path.Combine(Paths.BepInExRootPath, "patchers/BigCityLegacy.PluginManager.Preloader.dll")))
            throw new IOException("Install BigCityLegacy.PluginManager.Preloader.dll in BepInEx/patchers before applying the queue.");
        if (File.Exists(Path.Combine(State, "apply.xml")))
            throw new IOException("A queue is already prepared.");
        string staging = Path.Combine(State, "staging", System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var changes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var op in Items.ToArray())
        {
            if (!Items.Contains(op))
                continue;
            activeGuid = op.Guid;
            activeDownload?.Dispose();
            activeDownload = new CancellationTokenSource();
            CancellationToken cancellation = activeDownload.Token;
            if (op.Guid == BigCityLegacyPlugin.PluginGuid)
                throw new IOException("BCL is protected.");
            cancellation.ThrowIfCancellationRequested();
            if (op.Manifest?.IsVehicle == true || op.Installed?.IsVehicle == true)
            {
                await VehiclePackages.Prepare(op, platform, staging, changes, progress, cancellation);
                continue;
            }

            var old = op.Installed == null ? null : JsonConvert.DeserializeObject<ManagedPlugin>(JsonConvert.SerializeObject(op.Installed));
            var oldFiles = old?.Files ?? new List<string>();
            if (old != null && PluginInventory.Scan().Any(x => x.Path == old.Path && x.Guid != old.Guid))
                throw new IOException("Multiple plugins share this DLL; manage the package together manually.");
            if (old != null && PluginInventory.GuidIn(old.Path) != op.Guid)
                throw new IOException("Installed plugin changed.");
            if (op.Kind == "install")
            {
                var repo = new PluginRepository(op.RepositoryRoot, op.Alternate, op.Local);
                string url = op.Manifest.Download(platform, op.Alternate);
                if (string.IsNullOrWhiteSpace(url))
                    throw new IOException("No download for selected source/platform.");
                byte[] bytes;
                try
                {
                    bytes = await repo.Get(url, 536870912, (a, b) => progress?.Invoke(op.Guid, a, b), cancellation);
                }
                catch (Exception)when (cancellation.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellation);
                }

                cancellation.ThrowIfCancellationRequested();
                var files = await Task.Run(() => Extract(bytes, Path.Combine(staging, op.Guid)), cancellation);
                cancellation.ThrowIfCancellationRequested();
                var dlls = files.Where(x => x.Key.StartsWith("BepInEx/plugins/", StringComparison.OrdinalIgnoreCase) && x.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Where(x =>
                {
                    try
                    {
                        return PluginInventory.GuidIn(x.Value) == op.Guid;
                    }
                    catch
                    {
                        return false;
                    }
                }).ToArray();
                if (dlls.Length != 1)
                    throw new IOException("ZIP must contain exactly one plugin matching GUID " + op.Guid);
                if (LegacyPluginVersion.Parse(PluginInventory.VersionIn(dlls[0].Value)).CompareTo(LegacyPluginVersion.Parse(op.Manifest.Version)) != 0)
                    throw new IOException("Plugin version differs from manifest.");
                string primary = dlls[0].Key;
                foreach (var file in files.ToArray())
                {
                    string target = PluginFileTransaction.Resolve(Paths.GameRootPath, file.Key);
                    if (File.Exists(target) && !oldFiles.Contains(file.Key))
                    {
                        if (file.Key.StartsWith("BigCityLegacy/", StringComparison.OrdinalIgnoreCase))
                        {
                            files.Remove(file.Key);
                            continue;
                        }

                        throw new IOException("Unowned file would be overwritten: " + file.Key);
                    }
                }

                string metadata = primary + ".manifest.json", receipt = primary + ".manager.json";
                var managed = new ManagedPlugin
                {
                    Guid = op.Guid,
                    Name = op.Manifest.Name,
                    Version = op.Manifest.Version,
                    Manifest = op.Manifest,
                    Path = Path.Combine(Paths.GameRootPath, primary)
                };
                managed.Files = files.Keys.Concat(new[] { metadata, receipt }).ToList();
                string manifestFile = Path.Combine(staging, op.Guid + ".manifest");
                File.WriteAllText(manifestFile, JsonConvert.SerializeObject(op.Manifest, new JsonSerializerSettings { ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver() }));
                files.Add(metadata, manifestFile);
                if (!string.IsNullOrWhiteSpace(op.Manifest.Preview))
                    try
                    {
                        var image = await repo.Get(op.Manifest.Preview, 8388608, null, cancellation);
                        string img = Path.Combine(staging, op.Guid + ".preview");
                        File.WriteAllBytes(img, image);
                        files.Add(primary + ".preview.png", img);
                        managed.Files.Add(primary + ".preview.png");
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        UnityEngine.Debug.LogWarning("[Plugin Manager] Preview: " + e.Message);
                    }

                foreach (string language in new[]
                {
                    "en",
                    "ru"
                }

                )
                {
                    string readme = language == "ru" ? op.Manifest.ReadmeRu : op.Manifest.ReadmeEn;
                    if (string.IsNullOrWhiteSpace(readme))
                        continue;
                    try
                    {
                        var content = await repo.Get(readme, 1048576, null, cancellation);
                        string copy = Path.Combine(staging, op.Guid + ".readme-" + language);
                        File.WriteAllBytes(copy, content);
                        string target = primary + ".readme-" + language + ".md";
                        files.Add(target, copy);
                        managed.Files.Add(target);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception e)
                    {
                        UnityEngine.Debug.LogWarning("[Plugin Manager] Readme: " + e.Message);
                    }
                }

                string receiptFile = Path.Combine(staging, op.Guid + ".receipt");
                File.WriteAllText(receiptFile, JsonConvert.SerializeObject(managed));
                files.Add(receipt, receiptFile);
                foreach (var f in files)
                {
                    if (File.Exists(PluginFileTransaction.Resolve(Paths.GameRootPath, f.Key)) && !oldFiles.Contains(f.Key))
                        throw new IOException("Unowned metadata/file collision: " + f.Key);
                    if (changes.ContainsKey(f.Key))
                        throw new IOException("Queued plugins share a file: " + f.Key);
                    changes.Add(f.Key, f.Value);
                }

                foreach (string f in oldFiles)
                    if (!files.ContainsKey(f))
                        changes[f] = null;
            }
            else if (op.Kind == "apiDisable" || op.Kind == "apiEnable")
                continue;
            else
            {
                if (old == null || old.Protected)
                    throw new IOException("Unknown installed plugin.");
                foreach (string f in oldFiles)
                {
                    string source = PluginFileTransaction.Resolve(Paths.GameRootPath, f);
                    if (!File.Exists(source))
                        continue;
                    if (op.Kind == "remove")
                    {
                        changes[f] = null;
                        continue;
                    }

                    if (!f.StartsWith("BepInEx/plugins/", StringComparison.OrdinalIgnoreCase) && !f.StartsWith("BepInEx/disabled/", StringComparison.OrdinalIgnoreCase))
                        continue;
                    string to = op.Kind == "enable" ? f.Replace("BepInEx/disabled/", "BepInEx/plugins/") : f.Replace("BepInEx/plugins/", "BepInEx/disabled/");
                    if (to == f)
                        throw new IOException("Plugin is already in requested folder.");
                    if (File.Exists(PluginFileTransaction.Resolve(Paths.GameRootPath, to)))
                        throw new IOException("Destination already exists.");
                    string copy = Path.Combine(staging, System.Guid.NewGuid().ToString("N"));
                    File.Copy(source, copy);
                    changes[f] = null;
                    changes[to] = copy;
                }

                if (op.Kind != "remove")
                {
                    var targetFiles = oldFiles.Select(f => op.Kind == "enable" ? f.Replace("BepInEx/disabled/", "BepInEx/plugins/") : f.Replace("BepInEx/plugins/", "BepInEx/disabled/")).ToList();
                    string primary = PluginInventory.Relative(old.Path);
                    primary = op.Kind == "enable" ? primary.Replace("BepInEx/disabled/", "BepInEx/plugins/") : primary.Replace("BepInEx/plugins/", "BepInEx/disabled/");
                    old.Files = targetFiles;
                    old.Disabled = op.Kind == "disable";
                    old.Path = Path.Combine(Paths.GameRootPath, primary);
                    string receipt = primary + ".manager.json";
                    if (!old.Files.Contains(receipt))
                        old.Files.Add(receipt);
                    string copy = Path.Combine(staging, System.Guid.NewGuid().ToString("N"));
                    File.WriteAllText(copy, JsonConvert.SerializeObject(old));
                    changes[receipt] = copy;
                }
            }
        }

        activeDownload?.Token.ThrowIfCancellationRequested();
        if (Items.Count == 0)
            throw new OperationCanceledException();
        string rollback = Path.Combine(State, "rollback");
        if (Directory.Exists(rollback))
            Directory.Delete(rollback, true);
        var xml = new XmlDocument();
        var root = xml.CreateElement("operations");
        xml.AppendChild(root);
        int id = 0;
        foreach (var f in changes)
        {
            var e = xml.CreateElement("file");
            e.SetAttribute("id", (id++).ToString());
            e.SetAttribute("path", f.Key);
            e.SetAttribute("old", PluginFileTransaction.Hash(PluginFileTransaction.Resolve(Paths.GameRootPath, f.Key)));
            e.SetAttribute("source", f.Value == null ? "" : f.Value.Substring(Path.Combine(State, "staging").Length + 1));
            e.SetAttribute("sha", f.Value == null ? "" : PluginFileTransaction.Hash(f.Value));
            root.AppendChild(e);
        }

        string temp = Path.Combine(State, "apply.xml.tmp");
        xml.Save(temp);
        File.Move(temp, Path.Combine(State, "apply.xml"));
    }
}
