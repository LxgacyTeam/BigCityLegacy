using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

internal sealed class LegacyMirrorAddress
{
    internal string Host;
    internal int Port;
}

internal sealed class LegacyMirrorConfig
{
    internal List<LegacyMirrorAddress> Hosts;
    internal long UpdatedAt;
}

internal static class LegacyPublicMirror
{
    private static LegacyMirrorConfig loaded, fallback;
    private static MonoBehaviour owner;
    private static bool refreshing;
    internal static bool StartupComplete { get; private set; }
    internal static string CachePath { get { return Path.Combine(LegacyHelpers.ModDataPath, "config", "PublicMirror.json"); } }
    internal static LegacyMirrorConfig Config
    {
        get
        {
            if (loaded == null)
            {
                using (var stream = typeof(LegacyPublicMirror).Assembly.GetManifestResourceStream("BigCityLegacy.PublicMirror.json"))
                using (var reader = stream == null ? null : new StreamReader(stream))
                    if (reader == null || !TryParse(reader.ReadToEnd(), out fallback))
                        fallback = new LegacyMirrorConfig { Hosts = new List<LegacyMirrorAddress>(), UpdatedAt = -1 };
                loaded = fallback;
                try
                {
                    if (File.Exists(CachePath) && TryParse(File.ReadAllText(CachePath), out var cached)) loaded = cached;
                }
                catch (Exception ex) { Debug.LogWarning("[BCL Mirror] Cannot read cache: " + ex.Message); }
            }
            return loaded;
        }
    }
    internal static LegacyMirrorAddress[] Hosts
    {
        get
        {
            var config = Config;
            return config.Hosts.Concat(fallback.Hosts)
                .GroupBy(host => (host.Host.ToUpperInvariant(), host.Port)).Select(group => group.First()).ToArray();
        }
    }
    internal static void Start(MonoBehaviour coroutineOwner)
    {
        owner = coroutineOwner;
        var cached = Config;
        LegacyRepository.Changed += Refresh;
        Refresh();
    }
    internal static void Refresh()
    {
        if (owner && !refreshing) owner.StartCoroutine(RefreshRoutine());
    }
    private static IEnumerator RefreshRoutine()
    {
        refreshing = true;
        try
        {
            // If the user changes providers during a request, discard that response
            // and perform the request against the newly selected provider.
            LegacyRepositorySource source;
            do
            {
                source = LegacyRepository.Current;
                using (var request = UnityWebRequest.Get(LegacyRepository.RawUrl("remote_config/PublicMirror.json", source)))
                {
                    LegacyRepository.ConfigureRequest(request);
                    yield return request.SendWebRequest();
                    if (source != LegacyRepository.Current) continue;
                    if (request.isNetworkError || request.isHttpError)
                    {
                        Debug.LogWarning("[BCL Mirror] Remote unavailable; using cached/fallback mirror. " + request.error);
                        break;
                    }
                    LegacyMirrorConfig remote;
                    if (!TryParse(request.downloadHandler.text, out remote))
                    {
                        Debug.LogWarning("[BCL Mirror] Invalid PublicMirror.json; cached/fallback mirror retained.");
                        break;
                    }
                    if (remote.UpdatedAt > Config.UpdatedAt || ReferenceEquals(Config, fallback) && remote.UpdatedAt == Config.UpdatedAt)
                    {
                        try { LegacyFileStorage.WriteTextAtomically(CachePath, Serialize(remote)); }
                        catch (Exception ex) { Debug.LogWarning("[BCL Mirror] Cannot save cache: " + ex.Message); }
                        loaded = remote;
                    }
                }
            } while (source != LegacyRepository.Current);
        }
        finally { refreshing = false; StartupComplete = true; }
    }
    internal static bool TryParse(string json, out LegacyMirrorConfig result)
    {
        result = null;
        try
        {
            var root = JObject.Parse(json);
            var hosts = new List<LegacyMirrorAddress>();
            if (root["hosts"] is JArray list)
            {
                foreach (var token in list)
                {
                    if (!(token is JObject item) || !TryHost(item, "host", "port", out var host)) return false;
                    hosts.Add(host);
                }
            }
            else if (root["hosts"] != null) return false;
            if (hosts.Count == 0 && TryHost(root, "masterIp", "masterPort", out var legacy)) hosts.Add(legacy);
            if (hosts.Count == 0) return false;
            JToken timestamp = root["updated_at"];
            long seconds;
            if (timestamp != null && timestamp.Type == JTokenType.Date)
                seconds = timestamp.ToObject<DateTimeOffset>().ToUnixTimeSeconds();
            else if (timestamp == null || !long.TryParse(timestamp.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds))
            {
                DateTimeOffset parsed;
                if (timestamp == null || !DateTimeOffset.TryParse(timestamp.ToString(), CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed)) return false;
                seconds = parsed.ToUnixTimeSeconds();
            }
            if (seconds < 0) return false;
            result = new LegacyMirrorConfig { Hosts = hosts, UpdatedAt = seconds };
            return true;
        }
        catch { return false; }
    }
    private static bool TryHost(JObject item, string hostKey, string portKey, out LegacyMirrorAddress address)
    {
        address = null;
        if (item[hostKey]?.Type != JTokenType.String || item[portKey]?.Type != JTokenType.Integer) return false;
        string host = ((string)item[hostKey]).Trim();
        int port = (int)item[portKey];
        if (string.IsNullOrEmpty(host) || host.Any(char.IsWhiteSpace) ||
            (Uri.CheckHostName(host) == UriHostNameType.Unknown && !IPAddress.TryParse(host, out _)) ||
            port < 1 || port > 65535) return false;
        address = new LegacyMirrorAddress { Host = host, Port = port };
        return true;
    }

    internal static string Serialize(LegacyMirrorConfig value) => new JObject
    {
        ["hosts"] = new JArray(value.Hosts.Select(host => new JObject { ["host"] = host.Host, ["port"] = host.Port })),
        ["masterIp"] = value.Hosts[0].Host,
        ["masterPort"] = value.Hosts[0].Port,
        ["updated_at"] = value.UpdatedAt
    }.ToString();
}
