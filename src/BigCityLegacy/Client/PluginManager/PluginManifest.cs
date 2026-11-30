using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace BigCityLegacy.Api
{
    public sealed class LegacyPluginDownloads
    {
        public string Universal, Win, Linux, Macos;
        public string For(string platform) => platform == "universal" ? Universal : platform == "win" ? Win : platform == "linux" ? Linux : Macos;
    }

    public sealed class LegacyPluginManifestInfo
    {
        public int ManifestVersion = 1;
        public string Name, Guid, Version, Author, Website, Preview, ReadmeRu, ReadmeEn;
        public long Size, UpdatedAt;
        public string[] Platforms;
        public LegacyPluginDownloads Github = new LegacyPluginDownloads(), Codeberg = new LegacyPluginDownloads();
        public void Validate()
        {
            if (ManifestVersion != 1)
                throw new FormatException("Unsupported manifest version.");
            if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Guid) || Guid.Length > 128 || Guid.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Guid.Contains("/") || Guid.Contains("\\") || string.IsNullOrWhiteSpace(Author))
                throw new FormatException("Invalid plugin identity.");
            LegacyPluginVersion.Parse(Version);
            if (Size < 0 || UpdatedAt < 0 || UpdatedAt > 253402300799L || Platforms == null || Platforms.Length == 0 || Platforms.Distinct().Count() != Platforms.Length || Platforms.Any(x => !new[] { "universal", "win", "linux", "macos" }.Contains(x)) || Platforms.Contains("universal") && Platforms.Length != 1)
                throw new FormatException("Invalid platforms or size.");
            if (Github == null || Codeberg == null)
                throw new FormatException("Missing download objects.");
            foreach (var v in Platforms)
                if (string.IsNullOrWhiteSpace(Github.For(v)))
                    throw new FormatException("Missing primary download: " + v);
        }

        public string Download(string platform, bool alternate)
        {
            if (Platforms.Contains("universal"))
                platform = "universal";
            else if (!Platforms.Contains(platform))
                return null;
            return (alternate ? Codeberg : Github).For(platform);
        }
    }

    public sealed class LegacyPluginCatalogEntry
    {
        public string Name, Guid, Author, Version, Manifest;
        public string[] Platforms;
    }

    public sealed class LegacyPluginCatalog
    {
        public int Version = 1;
        public List<LegacyPluginCatalogEntry> Plugins = new List<LegacyPluginCatalogEntry>();
    }
}
