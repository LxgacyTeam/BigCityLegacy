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
        public string Type = "plugin", Prefab, Fallback, MinimumBclVersion;
        public string FeatureLevel;
        public int? ApiProtocolVersion, PluginProtocolVersion;
        [JsonIgnore]
        public bool MissingName;
        public bool IsVehicle => Type == "vehicle";

        public string Name, Guid, Version, Author, Website, Preview, ReadmeRu, ReadmeEn;
        public long Size, UpdatedAt;
        public string[] Platforms;
        public LegacyPluginDownloads Github = new LegacyPluginDownloads(), Codeberg = new LegacyPluginDownloads();
        public void Validate()
        {
            if (FeatureLevel != null && !Enum.GetNames(typeof(LegacyPluginFeatureLevel)).Contains(FeatureLevel) || ApiProtocolVersion.HasValue && ApiProtocolVersion.Value < 1 || PluginProtocolVersion.HasValue && PluginProtocolVersion.Value < 1)
                throw new FormatException("Invalid plugin API metadata.");
            if (Type != "plugin" && Type != "vehicle")
                throw new FormatException("Invalid package type.");
            if (!string.IsNullOrEmpty(MinimumBclVersion))
                LegacyPluginVersion.Parse(MinimumBclVersion);
            if (IsVehicle && (string.IsNullOrEmpty(Prefab) || !System.Text.RegularExpressions.Regex.IsMatch(Prefab, @"\A[A-Za-z0-9][A-Za-z0-9_.-]{1,63}\z") || Guid != "vehicle." + Prefab))
                throw new FormatException("Invalid vehicle identity.");
            if (ManifestVersion != 1)
                throw new FormatException("Unsupported manifest version.");
            if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(Guid) || Guid.Length > 128 || Guid.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Guid.Contains("/") || Guid.Contains("\\") || (!IsVehicle && string.IsNullOrWhiteSpace(Author)))
                throw new FormatException("Invalid plugin identity.");
            LegacyPluginVersion.Parse(Version);
            if (Size < 0 || UpdatedAt < 0 || UpdatedAt > 253402300799L || Platforms == null || Platforms.Length == 0 || Platforms.Distinct().Count() != Platforms.Length || Platforms.Any(x => !new[] { "universal", "win", "linux", "macos" }.Contains(x)) || Platforms.Contains("universal") && Platforms.Length != 1)
                throw new FormatException("Invalid platforms or size.");
            if (IsVehicle && Platforms.Contains("universal")) throw new FormatException("Vehicle platforms must be explicit.");
            if (Github == null || Codeberg == null)
                throw new FormatException("Missing download objects.");
            foreach (var v in Platforms)
                if (string.IsNullOrWhiteSpace(Download(v, false)))
                    throw new FormatException("Missing primary download: " + v);
        }

        public string Download(string platform, bool alternate)
        {
            if (IsVehicle)
            {
                if (!Platforms.Contains(platform)) return null;
                var source = alternate ? Codeberg : Github;
                var url = source.For(platform);
                return string.IsNullOrWhiteSpace(url) ? source.Universal : url;
            }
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
        public string Type = "plugin", MinimumBclVersion, FeatureLevel;
        public int? ApiProtocolVersion, PluginProtocolVersion;
        public string[] Platforms;
    }

    public sealed class LegacyPluginCatalog
    {
        public int Version = 1;
        public List<LegacyPluginCatalogEntry> Plugins = new List<LegacyPluginCatalogEntry>();
    }
}
