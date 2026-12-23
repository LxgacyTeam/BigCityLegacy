using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BigCityLegacy.Api;

// Optional V1 extension. The original installed-plugin list remains byte-for-byte compatible.
internal static class LegacyApiCapabilities
{
    internal const string Attribute = "BCLApiV1";
    private const int MaxBytes = 12000;
    internal static List<LegacyPluginRecord> Records()
    {
        return LegacyPluginApiHost.Declarations(includeDisabled: true).Select(d => new LegacyPluginRecord { Guid = d.Guid, Name = d.Name, Version = d.Version,
            ApiProtocol = d.ApiProtocolVersion, PluginProtocol = d.ProtocolVersion, FeatureLevel = d.FeatureLevel,
            IsEnabled = LegacyPlugins.GetStatus(d.Guid).IsEnabled }).ToList();
    }
    internal static byte[] EncodeBytes(IList<LegacyPluginRecord> records, int transportVersion)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream, new UTF8Encoding(false, true)))
        {
            var supported = records.Where(p => p.ApiProtocol != 0).ToArray();
            if (supported.Length > 256 || transportVersion < 1) throw new FormatException("Invalid API capabilities.");
            writer.Write((byte)1); writer.Write(transportVersion); writer.Write((ushort)supported.Length);
            foreach (var p in supported)
            {
                Validate(p); byte[] guid = Encoding.UTF8.GetBytes(p.Guid); writer.Write((ushort)guid.Length); writer.Write(guid);
                writer.Write(p.ApiProtocol); writer.Write(p.PluginProtocol); writer.Write((byte)p.FeatureLevel); writer.Write(p.IsEnabled);
            }
            if (stream.Length > MaxBytes) throw new FormatException("API capabilities exceed 12000 bytes.");
            return stream.ToArray();
        }
    }
    internal static List<LegacyPluginRecord> DecodeBytes(byte[] bytes, out int transportVersion)
    {
        if (bytes == null || bytes.Length > MaxBytes) throw new FormatException("Invalid API capability size.");
        var records = new List<LegacyPluginRecord>(); var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var stream = new MemoryStream(bytes, false))
        using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true)))
        {
            if (reader.ReadByte() != 1) throw new FormatException("Unsupported API capability schema.");
            transportVersion = reader.ReadInt32(); int count = reader.ReadUInt16();
            if (transportVersion < 1 || count > 256) throw new FormatException("Invalid API capability header.");
            for (int i = 0; i < count; i++)
            {
                int length = reader.ReadUInt16(); if (length > 512 || length > stream.Length - stream.Position) throw new FormatException("Invalid capability GUID length.");
                var p = new LegacyPluginRecord { Guid = new UTF8Encoding(false, true).GetString(reader.ReadBytes(length)), ApiProtocol = reader.ReadInt32(),
                    PluginProtocol = reader.ReadInt32(), FeatureLevel = (LegacyPluginFeatureLevel)reader.ReadByte() };
                byte enabled = reader.ReadByte(); if (enabled > 1 || !seen.Add(p.Guid)) throw new FormatException("Duplicate/invalid API capability.");
                p.IsEnabled = enabled == 1; Validate(p); records.Add(p);
            }
            if (stream.Position != stream.Length) throw new FormatException("Trailing API capability data.");
        }
        return records;
    }
    private static void Validate(LegacyPluginRecord p)
    {
        if (string.IsNullOrWhiteSpace(p.Guid) || p.Guid.Length > 128 || p.Guid != p.Guid.Trim() || p.Guid.Any(char.IsControl) ||
            p.ApiProtocol < 1 || p.PluginProtocol < 1 || !Enum.IsDefined(typeof(LegacyPluginFeatureLevel), p.FeatureLevel)) throw new FormatException("Invalid API declaration.");
    }
    internal static void Apply(string value, IList<LegacyPluginRecord> plugins, out int transportVersion)
    {
        transportVersion = 0; if (value == null) return;
        if (value.Length > (MaxBytes + 2) / 3 * 4 || plugins == null) throw new FormatException("API capabilities require an installed-plugin manifest.");
        var capabilities = DecodeBytes(Convert.FromBase64String(value), out transportVersion);
        foreach (var capability in capabilities)
        {
            var plugin = plugins.FirstOrDefault(p => string.Equals(p.Guid, capability.Guid, StringComparison.OrdinalIgnoreCase));
            if (plugin == null || plugin.IsEnabled != capability.IsEnabled) throw new FormatException("API capability does not match installed plugin state.");
            plugin.ApiProtocol = capability.ApiProtocol; plugin.PluginProtocol = capability.PluginProtocol; plugin.FeatureLevel = capability.FeatureLevel;
        }
    }
}
