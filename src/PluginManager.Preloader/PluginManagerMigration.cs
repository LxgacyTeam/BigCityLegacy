using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;

internal static class PluginManagerMigration
{
    // Paths are relative to the game directory. Add enabled and disabled variants here.
    private static readonly (string From, string To)[] FileMoves =
    {
        ("BepInEx/plugins/CinematicCameraPlus.dll", "BepInEx/plugins/CinematicCameraPlus/CinematicCameraPlus.dll"),
        ("BepInEx/plugins/WinterPack.dll", "BepInEx/plugins/WinterPack/WinterPack.dll"),
    };

    // A null replacement is suitable for a file that has been retired entirely.
    // For relocated dependencies, keep the old copy until the new package supplies its replacement.
    private const string Shared = "BepInEx/plugins/_SharedLibs/";
    private const string Core = "BepInEx/plugins/BigCityLegacy/";
    private const string Tuning = "BepInEx/plugins/EnhancedCarTuning/";
    private static readonly string[] SharedSystemLibraries =
    {
        "System.Buffers.dll", "System.Memory.dll", "System.Numerics.Vectors.dll",
        "System.Runtime.CompilerServices.Unsafe.dll",
        "System.IO.Compression.dll", "System.IO.Compression.FileSystem.dll"
    };
    private static readonly (string Path, string Replacement)[] FileRemovals = new[]
    {
        (Core + "LegacyUIFramework.dll", Shared + "LegacyUIFramework.dll"),
        (Core + "LegacyUIFramework.Blur.dll", Shared + "LegacyUIFramework.Blur.dll"),
        (Core + "THIRD-PARTY-NOTICES/LICENSE.Mono.Compression.txt", Shared + "THIRD-PARTY-NOTICES/LICENSE.Mono.Compression.txt"),
        (Tuning + "RuntimeGizmos.dll", Shared + "RuntimeGizmos.dll"),
        ("BepInEx/plugins/LegacyEventEditor/RuntimeGizmos.dll", Shared + "RuntimeGizmos.dll")
    }.Concat(SharedSystemLibraries.SelectMany(name => new[]
    {
        (Core + name, Shared + name), (Core + "runtime/" + name, Shared + name), (Tuning + name, Shared + name)
    })).ToArray();

    internal static void Run(string root)
    {
        string state = Path.Combine(root, "BigCityLegacy", "plugin-manager", "migration");
        PluginFileTransaction.ApplyAt(root, state, coreMigration: true);
        var moves = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var receipts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var log = BepInEx.Logging.Logger.CreateLogSource("BCL Plugin Migration");
        foreach (var move in FileMoves)
            AddMove(root, moves, move.From, move.To, log);

        var removals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in FileRemovals)
        {
            string target = PluginFileTransaction.Resolve(root, entry.Path, coreMigration: true);
            if (!File.Exists(target)) continue;
            if (entry.Replacement != null && !File.Exists(PluginFileTransaction.Resolve(root, entry.Replacement))) continue;
            removals.Add(entry.Path);
        }

        foreach (var folder in new[] { "plugins", "disabled" })
        {
            string directory = Path.Combine(root, "BepInEx", folder);
            foreach (string dll in Walk(directory).Where(file => file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)))
            {
                string path = Relative(root, dll);
                if (removals.Contains(path)) continue;
                string destination = moves.TryGetValue(path, out var relocated) ? relocated : path;
                foreach (string suffix in PluginManagerMetadata.Suffixes)
                {
                    string target = PluginManagerMetadata.Relative(destination, suffix);
                    string legacy = path + suffix;
                    string nested = PluginManagerMetadata.Relative(path, suffix);
                    string source = File.Exists(Path.Combine(root, nested)) ? nested : legacy;
                    if (!File.Exists(Path.Combine(root, source))) continue;
                    AddMove(root, moves, source, target, log);
                    if (suffix == PluginManagerMetadata.Receipt)
                        receipts[source] = moves.TryGetValue(source, out var moved) ? moved : source;
                }
            }
        }

        if (moves.Count == 0 && removals.Count == 0) return;
        string staging = Path.Combine(state, "staging");
        Directory.CreateDirectory(staging);
        var changes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var move in moves)
        {
            string staged = Path.Combine(staging, Guid.NewGuid().ToString("N"));
            File.Copy(PluginFileTransaction.Resolve(root, move.Key), staged);
            changes.Add(move.Key, null);
            changes.Add(move.Value, staged);
        }
        foreach (string path in removals) changes.Add(path, null);
        foreach (var receipt in receipts)
        {
            string source = PluginFileTransaction.Resolve(root, receipt.Key);
            if (new FileInfo(source).Length > 4 * 1024 * 1024) throw new IOException("Oversized plugin receipt: " + receipt.Key);
            if (!changes.TryGetValue(receipt.Value, out string staged))
                staged = Path.Combine(staging, Guid.NewGuid().ToString("N"));
            if (RewriteReceipt(root, source, staged, moves, removals)) changes[receipt.Value] = staged;
        }
        PluginFileTransaction.WritePlan(root, state, changes, coreMigration: true);
        PluginFileTransaction.ApplyAt(root, state, coreMigration: true);
        log.LogInfo("Moved " + moves.Count + " and removed " + removals.Count + " obsolete plugin files.");
    }

    private static void AddMove(string root, Dictionary<string, string> moves, string source, string destination,
        BepInEx.Logging.ManualLogSource log)
    {
        if (string.Equals(source, destination, StringComparison.OrdinalIgnoreCase)) return;
        if (!File.Exists(Path.Combine(root, source))) return;
        PluginFileTransaction.Resolve(root, source);
        string target = PluginFileTransaction.Resolve(root, destination);
        if (File.Exists(target) || Directory.Exists(target) ||
            moves.Values.Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            log.LogWarning("Kept " + source + " because migration destination exists: " + destination);
            return;
        }
        moves[source] = destination;
    }

    private static bool RewriteReceipt(string root, string source, string destination, Dictionary<string, string> moves, HashSet<string> removals)
    {
        var json = new XmlDocument { XmlResolver = null };
        using (var stream = File.OpenRead(source))
        using (var reader = JsonReaderWriterFactory.CreateJsonReader(stream, XmlDictionaryReaderQuotas.Max))
            json.Load(reader);
        bool changed = false;
        var path = json.DocumentElement["Path"];
        if (path != null && !string.IsNullOrEmpty(path.InnerText) &&
            moves.TryGetValue(Relative(root, Path.GetFullPath(Path.Combine(root, path.InnerText))), out var primary))
        {
            path.InnerText = Path.Combine(root, primary);
            changed = true;
        }
        foreach (XmlNode entry in json.SelectNodes("/root/Files/item").Cast<XmlNode>().ToArray())
        {
            string original = entry.InnerText.Replace('\\', '/');
            if (removals.Contains(original))
            {
                entry.ParentNode.RemoveChild(entry);
                changed = true;
            }
            else if (moves.TryGetValue(original, out var replacement))
            {
                entry.InnerText = replacement;
                changed = true;
            }
        }
        if (!changed) return false;
        using (var stream = File.Create(destination))
        using (var writer = JsonReaderWriterFactory.CreateJsonWriter(stream, Encoding.UTF8, ownsStream: false))
            json.WriteTo(writer);
        return true;
    }

    private static string Relative(string root, string path)
    {
        string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string absolute = Path.GetFullPath(path);
        return absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ?
            absolute.Substring(prefix.Length).Replace('\\', '/') : "";
    }

    private static IEnumerable<string> Walk(string directory)
    {
        if (!Directory.Exists(directory) || (File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) yield break;
        foreach (string file in Directory.EnumerateFiles(directory))
            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0) yield return file;
        foreach (string subdirectory in Directory.EnumerateDirectories(directory))
            if (!string.Equals(Path.GetFileName(subdirectory), "manager", StringComparison.OrdinalIgnoreCase))
                foreach (string file in Walk(subdirectory)) yield return file;
    }
}
