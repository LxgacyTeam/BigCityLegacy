using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal static class LegacyPlayersLog
{
    private static LegacyServerLogWriter writer;
    private static bool includePlugins, failureReported;
    internal static string CurrentPath { get { return writer == null ? null : writer.FilePath; } }

    internal static void Initialize(string directory, int port, bool plugins)
    {
        includePlugins = plugins;
        try { writer = new LegacyServerLogWriter(directory, LegacyServerLogLevel.Log, "playerslog_" + port.ToString(CultureInfo.InvariantCulture)); }
        catch (Exception ex) { Report(ex.Message); }
    }

    // Admission can be disabled without disabling this independent audit log.
    internal static void RecordWithoutPolicy(NetConnect connect, string guid, string nickname, string xml)
    {
        if (writer == null) return;
        List<LegacyPluginRecord> plugins = null; string version = null, status = "notRequested";
        if (includePlugins)
        {
            try { bool advertised; plugins = LegacyPluginManifest.Extract(ref xml, out advertised, out version); status = advertised ? "reported" : "notReported"; }
            catch { status = "invalid"; }
        }
        Record(connect, guid, nickname, plugins, version, status);
    }

    internal static void Record(NetConnect connect, string guid, string nickname, IList<LegacyPluginRecord> plugins, string version, string manifestStatus)
    {
        if (writer == null) return;
        try
        {
            var record = CreateRecord(nickname, guid, connect && connect.conn != null ? connect.conn.address : null,
                LegacyConnectionStamp.Get(connect), includePlugins, plugins, version, manifestStatus);
            writer.Write(LegacyServerLogLevel.Log, "Connection", record.ToString(Formatting.None));
            if (writer.Failure != null) Report(writer.Failure);
        }
        catch (Exception ex) { Report(ex.Message); } // A file/audit failure must never change admission decisions.
    }

    internal static JObject CreateRecord(string nickname, string guid, string ip, string fingerprint, bool pluginsEnabled,
        IList<LegacyPluginRecord> plugins, string version, string manifestStatus)
    {
        var record = new JObject { ["nickname"] = nickname ?? "", ["guid"] = guid ?? "", ["ip"] = LegacyBanList.NormalizeIp(ip), ["fingerprint"] = fingerprint };
        if (pluginsEnabled)
        {
            record["bclVersion"] = version;
            record["manifestStatus"] = manifestStatus;
            if (plugins == null) record["plugins"] = JValue.CreateNull();
            else
            {
                var list = new JArray();
                foreach (var plugin in plugins)
                    list.Add(new JObject { ["guid"] = plugin.Guid, ["version"] = plugin.Version, ["name"] = plugin.Name,
                        ["supportsActivation"] = plugin.SupportsActivation, ["enabled"] = plugin.IsEnabled });
                record["plugins"] = list;
            }
        }
        return record;
    }
    private static void Report(string error)
    { if (failureReported) return; failureReported = true; try { Console.Error.WriteLine("[BCL PlayersLog] " + error); } catch { } }
    internal static void Shutdown() { writer?.Dispose(); writer = null; }
}
