using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Mono.Cecil;
using BigCityLegacy.Api;
using Newtonsoft.Json;
using BepInEx;
using BepInEx.Bootstrap;

internal sealed class ManagedPlugin
{
    public string Guid, Name, Version, Path;
    public bool Disabled;
    public bool IsVehicle => Manifest != null && Manifest.IsVehicle;

    public LegacyPluginManifestInfo Manifest;
    public List<string> Files = new List<string>();
    public bool Protected => Guid == BigCityLegacyPlugin.PluginGuid;
}

internal static class PluginInventory
{
    internal static List<ManagedPlugin> Scan()
    {
        var list = new List<ManagedPlugin>();
        foreach (string dir in new[]
        {
            "plugins",
            "disabled"
        }

        )
        {
            string root = System.IO.Path.Combine(Paths.BepInExRootPath, dir);
            if (!Directory.Exists(root))
                continue;
            foreach (string file in Walk(root))
            {
                if (!file.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    using (var asm = AssemblyDefinition.ReadAssembly(file))
                    {
                        foreach (var t in asm.MainModule.GetTypes())
                        {
                            var a = t.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == "BepInEx.BepInPlugin");
                            if (a == null || a.ConstructorArguments.Count != 3)
                                continue;
                            var item = new ManagedPlugin
                            {
                                Guid = (string)a.ConstructorArguments[0].Value,
                                Name = (string)a.ConstructorArguments[1].Value,
                                Version = (string)a.ConstructorArguments[2].Value,
                                Path = file,
                                Disabled = dir == "disabled"
                            };
                            string receipt = PluginManagerMetadata.Existing(file, PluginManagerMetadata.Receipt);
                            if (File.Exists(receipt))
                            {
                                var saved = JsonConvert.DeserializeObject<ManagedPlugin>(File.ReadAllText(receipt));
                                if (saved.Guid == item.Guid)
                                {
                                    item.Manifest = saved.Manifest;
                                    item.Files = saved.Files ?? new List<string>();
                                }
                            }

                            if (item.Files.Count == 0)
                                item.Files.Add(Relative(file));
                            list.Add(item);
                        }
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[Plugin Manager] Cannot inspect " + file + ": " + ex.Message);
                }
            }
        }

        foreach (var info in Chainloader.PluginInfos.Values)
        {
            if (info?.Metadata == null || list.Any(x => x.Guid == info.Metadata.GUID))
                continue;
            var item = new ManagedPlugin
            {
                Guid = info.Metadata.GUID,
                Name = info.Metadata.Name,
                Version = info.Metadata.Version.ToString(),
                Path = info.Location
            };
            try
            {
                item.Files.Add(Relative(info.Location));
            }
            catch
            {
            }

            list.Add(item);
        }

        list.AddRange(VehiclePackages.Scan());
        return list.OrderBy(x => x.Name).ToList();
    }

    static IEnumerable<string> Walk(string dir)
    {
        foreach (string f in Directory.GetFiles(dir))
            if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) == 0)
                yield return f;
        foreach (string d in Directory.GetDirectories(dir))
            if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0)
                foreach (string f in Walk(d))
                    yield return f;
    }

    internal static string Relative(string file)
    {
        string root = System.IO.Path.GetFullPath(Paths.GameRootPath).TrimEnd(System.IO.Path.DirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
        file = System.IO.Path.GetFullPath(file);
        if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Plugin outside game folder.");
        return file.Substring(root.Length).Replace('\\', '/');
    }

    internal static string GuidIn(string file)
    {
        using (var a = AssemblyDefinition.ReadAssembly(file))
            foreach (var t in a.MainModule.GetTypes())
            {
                var info = t.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == "BepInEx.BepInPlugin");
                if (info != null)
                    return (string)info.ConstructorArguments[0].Value;
            }

        return null;
    }

    internal static string VersionIn(string file)
    {
        using (var a = AssemblyDefinition.ReadAssembly(file))
            foreach (var t in a.MainModule.GetTypes())
            {
                var info = t.CustomAttributes.FirstOrDefault(x => x.AttributeType.FullName == "BepInEx.BepInPlugin");
                if (info != null)
                    return (string)info.ConstructorArguments[2].Value;
            }

        return null;
    }
}
