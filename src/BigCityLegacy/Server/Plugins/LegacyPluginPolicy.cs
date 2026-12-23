using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using System.Linq;
using BigCityLegacy.Api;

internal sealed class LegacyPluginPolicy
{
    [JsonProperty("version")] public int Version = 1;
    [JsonProperty("allowClientsWithoutManifest")] public bool AllowClientsWithoutManifest = true;
    [JsonProperty("allowClientsWithoutBclVersion")] public bool AllowClientsWithoutBclVersion = true;
    [JsonProperty("bcl")] public Rule Bcl;
    [JsonProperty("hardlist")] public List<Rule> Hardlist = new List<Rule>();
    [JsonProperty("blacklist")] public List<Rule> Blacklist = new List<Rule>();
    [JsonProperty("featureOverrides")] public List<FeatureRule> FeatureOverrides = new List<FeatureRule>();
    internal sealed class FeatureRule
    {
        [JsonProperty("guid")] public string Guid;
        [JsonProperty("featureLevel")] public string FeatureLevel;
        [JsonProperty("protocolVersion")] public int? ProtocolVersion;
    }
    internal sealed class Rule
    {
        [JsonProperty("guid")] public string Guid;
        [JsonProperty("name")] public string Name;
        [JsonProperty("version")] public string Version;
        [JsonProperty("minVersion")] public string MinVersion;
        [JsonProperty("maxVersion")] public string MaxVersion;
        [JsonProperty("message")] public string Message;
        [JsonProperty("extra")] public string Extra;
        [JsonProperty("messageRu")] public string MessageRu;
        [JsonProperty("extraRu")] public string ExtraRu;
        [JsonProperty("controlByStatus")] public bool ControlByStatus;
        internal bool Matches(string version)
        {
            if (Version == null && MinVersion == null && MaxVersion == null) return true;
            LegacyPluginVersion parsed;
            if (!LegacyPluginVersion.TryParse(version, out parsed)) return false;
            return (Version == null || parsed.CompareTo(LegacyPluginVersion.Parse(Version)) == 0) &&
                (MinVersion == null || parsed.CompareTo(LegacyPluginVersion.Parse(MinVersion)) >= 0) &&
                (MaxVersion == null || parsed.CompareTo(LegacyPluginVersion.Parse(MaxVersion)) <= 0);
        }
        internal string Requirement { get { return Version ?? (MinVersion == null && MaxVersion == null ? "installed" :
            (MinVersion == null ? "" : ">= " + MinVersion) + (MinVersion != null && MaxVersion != null ? ", " : "") + (MaxVersion == null ? "" : "<= " + MaxVersion)); } }
    }
    internal sealed class Violation
    {
        internal Rule Rule; internal LegacyPluginRecord Plugin; internal string Kind, Reason;
        internal bool? ActivationTarget;
    }
    internal static LegacyPluginPolicy Parse(string json)
    {
        var policy = JsonConvert.DeserializeObject<LegacyPluginPolicy>(json, new JsonSerializerSettings { MaxDepth = 12, MissingMemberHandling = MissingMemberHandling.Error });
        if (policy == null || policy.Version != 1 || policy.Hardlist == null || policy.Blacklist == null) throw new FormatException("Invalid PluginsPolicy schema/version.");
        if (policy.FeatureOverrides == null || policy.FeatureOverrides.Count > 256) throw new FormatException("Invalid featureOverrides.");
        var overrides = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var feature in policy.FeatureOverrides)
        {
            if (feature == null || string.IsNullOrWhiteSpace(feature.Guid) || feature.Guid.Length > 128 || feature.Guid != feature.Guid.Trim() || feature.Guid.Any(char.IsControl) || !overrides.Add(feature.Guid) ||
                !Enum.TryParse<LegacyPluginFeatureLevel>(feature.FeatureLevel, false, out var level) || !Enum.GetNames(typeof(LegacyPluginFeatureLevel)).Contains(feature.FeatureLevel) ||
                feature.ProtocolVersion.HasValue && feature.ProtocolVersion.Value < 1) throw new FormatException("Invalid feature override.");
        }
        if (policy.Bcl != null) { policy.Bcl.Guid = "com.bigcitylegacy.baseplugin"; policy.Bcl.Name = "BigCityLegacy"; }
        foreach (var list in new[] { policy.Hardlist, policy.Blacklist })
        {
            if (list.Count > 256) throw new FormatException("Too many plugin rules.");
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rule in list)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.Guid) || rule.Guid.Length > 128 || rule.Guid != rule.Guid.Trim() || !seen.Add(rule.Guid)) throw new FormatException("Invalid/duplicate policy GUID.");
                foreach (string version in new[] { rule.Version, rule.MinVersion, rule.MaxVersion }) if (version != null) LegacyPluginVersion.Parse(version);
                if (rule.Version != null && (rule.MinVersion != null || rule.MaxVersion != null)) throw new FormatException("Use version or minVersion/maxVersion, not both.");
                if (rule.MinVersion != null && rule.MaxVersion != null && LegacyPluginVersion.Parse(rule.MinVersion).CompareTo(LegacyPluginVersion.Parse(rule.MaxVersion)) > 0) throw new FormatException("Reversed plugin version range.");
                if ((rule.Name ?? "").Length > 128 || (rule.Message ?? "").Length > 4000 || (rule.Extra ?? "").Length > 4000 || (rule.MessageRu ?? "").Length > 4000 || (rule.ExtraRu ?? "").Length > 4000) throw new FormatException("Plugin policy text is too long.");
            }
        }
        foreach(var required in policy.Hardlist) foreach(var prohibited in policy.Blacklist)
            if(required.ControlByStatus && prohibited.ControlByStatus && string.Equals(required.Guid,prohibited.Guid,StringComparison.OrdinalIgnoreCase))throw new FormatException("A status-controlled GUID cannot appear in both lists.");
        if (policy.Bcl != null)
        {
            if(policy.Bcl.ControlByStatus)throw new FormatException("The BCL version rule cannot control activation.");
            // Reuse the same validation for the independent BCL version constraint.
            var wrapper = new LegacyPluginPolicy(); wrapper.Hardlist.Add(policy.Bcl);
            Parse(JsonConvert.SerializeObject(wrapper));
        }
        return policy;
    }
    internal List<Violation> Evaluate(IList<LegacyPluginRecord> plugins, string bclVersion = null, int transportProtocol = 0)
    { return EvaluateWithDeclarations(plugins, bclVersion, transportProtocol, LegacyPluginApiHost.Declarations()); }
    internal List<Violation> EvaluateWithDeclarations(IList<LegacyPluginRecord> plugins, string bclVersion, int transportProtocol, IEnumerable<LegacyPluginDescriptor> declarations)
    {
        var result = new List<Violation>();
        if (bclVersion == null)
        { if (!AllowClientsWithoutBclVersion) result.Add(new Violation { Kind = "missingBclVersion", Reason = "This server requires the client BCL version." }); }
        else if (Bcl != null && !Bcl.Matches(bclVersion))
            result.Add(new Violation { Rule = Bcl, Plugin = new LegacyPluginRecord { Guid = Bcl.Guid, Name = "BigCityLegacy", Version = bclVersion }, Kind = "bcl", Reason = "Client BigCityLegacy version does not match the server policy." });
        if (plugins == null)
        { if (!AllowClientsWithoutManifest) result.Add(new Violation { Kind = "missingManifest", Reason = "This server requires a plugin manifest (BCL 1.4.2 or newer)." }); EvaluateFeatures(result, plugins, transportProtocol, declarations); return result; }
        var installed = new Dictionary<string, LegacyPluginRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var plugin in plugins) installed.Add(plugin.Guid, plugin);
        foreach (var rule in Hardlist)
        {
            LegacyPluginRecord plugin; installed.TryGetValue(rule.Guid, out plugin);
            if (plugin == null || !rule.Matches(plugin.Version)) result.Add(new Violation { Rule = rule, Plugin = plugin, Kind = "hardlist", Reason = plugin == null ? "Required plugin is missing." : "Required plugin version does not match." });
            else if(rule.ControlByStatus && plugin.SupportsActivation && !plugin.IsEnabled)result.Add(new Violation { Rule=rule,Plugin=plugin,Kind="hardlist",Reason="Required plugin is disabled.",ActivationTarget=true });
        }
        foreach (var rule in Blacklist)
        {
            LegacyPluginRecord plugin;
            if (installed.TryGetValue(rule.Guid, out plugin) && rule.Matches(plugin.Version) && (!rule.ControlByStatus || !plugin.SupportsActivation || plugin.IsEnabled)) result.Add(new Violation { Rule = rule, Plugin = plugin, Kind = "blacklist", Reason = "Installed plugin/version is prohibited.",ActivationTarget=rule.ControlByStatus && plugin.SupportsActivation ? (bool?)false : null });
        }
        EvaluateFeatures(result, plugins, transportProtocol, declarations);
        return result;
    }
    private void EvaluateFeatures(List<Violation> result, IList<LegacyPluginRecord> plugins, int transportProtocol, IEnumerable<LegacyPluginDescriptor> declarations)
    {
        var required = new Dictionary<string, LegacyPluginDescriptor>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in declarations) required[d.Guid] = d;
        foreach (var item in FeatureOverrides)
            if (!required.ContainsKey(item.Guid)) required[item.Guid] = new LegacyPluginDescriptor { Guid = item.Guid, Name = item.Guid, ApiProtocolVersion = LegacyPluginApi.ProtocolVersion };
        foreach (var d in required.Values)
        {
            // Explicit hard/black rules replace automatic admission requirements completely.
            if (Hardlist.Any(r => string.Equals(r.Guid, d.Guid, StringComparison.OrdinalIgnoreCase)) || Blacklist.Any(r => string.Equals(r.Guid, d.Guid, StringComparison.OrdinalIgnoreCase))) continue;
            var feature = FeatureOverrides.Find(f => string.Equals(f.Guid, d.Guid, StringComparison.OrdinalIgnoreCase));
            var level = feature == null ? d.FeatureLevel : (LegacyPluginFeatureLevel)Enum.Parse(typeof(LegacyPluginFeatureLevel), feature.FeatureLevel);
            if (level != LegacyPluginFeatureLevel.ClientRequired) continue;
            int protocol = feature?.ProtocolVersion ?? d.ProtocolVersion;
            var plugin = plugins?.FirstOrDefault(p => string.Equals(p.Guid, d.Guid, StringComparison.OrdinalIgnoreCase));
            string reason = plugin == null ? "Required plugin/capability is missing." : !plugin.IsEnabled ? "Required plugin is disabled." :
                transportProtocol != LegacyPluginApi.TransportProtocolVersion || plugin.ApiProtocol != LegacyPluginApi.ProtocolVersion || d.ApiProtocolVersion != LegacyPluginApi.ProtocolVersion ? "BCL API protocol does not match." :
                protocol > 0 && plugin.PluginProtocol != protocol ? "Plugin protocol does not match." :
                feature == null && (plugin.FeatureLevel == LegacyPluginFeatureLevel.ClientOnly || plugin.FeatureLevel == LegacyPluginFeatureLevel.ServerOnly) ? "Required plugin does not expose a client network capability." : null;
            if (reason != null) result.Add(new Violation { Kind = "capability", Rule = new Rule { Guid = d.Guid, Name = d.Name,
                Extra = "Required API protocol: " + LegacyPluginApi.ProtocolVersion + "; plugin protocol: " + (protocol > 0 ? protocol.ToString() : "any supported"),
                ExtraRu = "Требуемый протокол API: " + LegacyPluginApi.ProtocolVersion + "; протокол плагина: " + (protocol > 0 ? protocol.ToString() : "любой поддерживаемый") },
                Plugin = plugin, Reason = reason, ActivationTarget = plugin != null && plugin.SupportsActivation && !plugin.IsEnabled && transportProtocol == LegacyPluginApi.TransportProtocolVersion && d.ApiProtocolVersion == LegacyPluginApi.ProtocolVersion && plugin.ApiProtocol == LegacyPluginApi.ProtocolVersion && (protocol == 0 || plugin.PluginProtocol == protocol) && (feature != null || plugin.FeatureLevel == LegacyPluginFeatureLevel.ClientOptional || plugin.FeatureLevel == LegacyPluginFeatureLevel.ClientRequired) ? (bool?)true : null });
        }
    }
    internal const string DefaultText = "{\n  \"version\": 1,\n  \"allowClientsWithoutManifest\": true,\n  \"allowClientsWithoutBclVersion\": true,\n  \"bcl\": null,\n  \"hardlist\": [],\n  \"blacklist\": [],\n  \"featureOverrides\": []\n}\n";
}

// Numeric versions (1.2 == 1.2.0), optional fourth component and SemVer prerelease/build suffix.
internal sealed class LegacyPluginVersion : IComparable<LegacyPluginVersion>
{
    private readonly long[] numbers = new long[4]; private string[] prerelease;
    internal static LegacyPluginVersion Parse(string text)
    { LegacyPluginVersion result; if (!TryParse(text, out result)) throw new FormatException("Invalid plugin version: " + text); return result; }
    internal static bool TryParse(string text, out LegacyPluginVersion result)
    {
        result = null;
        if (text == null || text.Length > 64 || !Regex.IsMatch(text, @"^\d+\.\d+(?:\.\d+){0,2}(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?(?:\+[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?$")) return false;
        string clean = text.Split('+')[0]; int dash = clean.IndexOf('-'); string numeric = dash < 0 ? clean : clean.Substring(0, dash);
        var value = new LegacyPluginVersion(); string[] parts = numeric.Split('.');
        for (int i = 0; i < parts.Length; i++) if (!long.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out value.numbers[i])) return false;
        if (dash >= 0) value.prerelease = clean.Substring(dash + 1).Split('.'); result = value; return true;
    }
    public int CompareTo(LegacyPluginVersion other)
    {
        for (int i = 0; i < 4; i++) { int compare = numbers[i].CompareTo(other.numbers[i]); if (compare != 0) return compare; }
        if (prerelease == null || other.prerelease == null) return prerelease == other.prerelease ? 0 : prerelease == null ? 1 : -1;
        for (int i = 0; i < Math.Min(prerelease.Length, other.prerelease.Length); i++)
        {
            string a = prerelease[i], b = other.prerelease[i]; bool an = Regex.IsMatch(a, @"^\d+$"), bn = Regex.IsMatch(b, @"^\d+$");
            int compare;
            if (an && bn) { a = a.TrimStart('0'); b = b.TrimStart('0'); compare = a.Length == b.Length ? string.CompareOrdinal(a, b) : a.Length.CompareTo(b.Length); }
            else compare = an != bn ? (an ? -1 : 1) : string.CompareOrdinal(a, b);
            if (compare != 0) return compare;
        }
        return prerelease.Length.CompareTo(other.prerelease.Length);
    }
}
