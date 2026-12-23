using System;
using System.Net;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;
using UnityEngine;

public class LegacyMasterClient
{
    internal const string StartupModeKey = "ModMaster_StartupMode";
    private static bool officialSelected;
    internal static void EnsureStartupMode()
    {
        if (PlayerPrefs.HasKey(StartupModeKey)) return;
        PlayerPrefs.SetInt(StartupModeKey, PlayerPrefs.HasKey("ModMaster_AutoResolve") &&
            PlayerPrefs.GetInt("ModMaster_AutoResolve") == 0 ? 0 : 1);
        PlayerPrefs.Save();
    }
    internal static int StartupMode
    {
        get { EnsureStartupMode(); return Mathf.Clamp(PlayerPrefs.GetInt(StartupModeKey, 1), 0, 2); }
    }
    internal static void UseOfficial()
    {
        LoadFromPrefsAndArgs();
        officialSelected = true;
        useMasterList = true;
        UpdateOfficialAddress();
    }
    internal static bool IsOfficialSelected
    {
        get { LoadFromPrefsAndArgs(); return officialSelected; }
    }
    private static void UpdateOfficialAddress()
    {
        if (!officialSelected) return;
        var official = LegacyPublicMirror.Hosts.FirstOrDefault();
        if (official == null) { masterHost = ""; masterPort = 0; cachedEndPoint = null; return; }
        if (workingMirror != null && LegacyPublicMirror.Hosts.Any(host => host.Host == workingMirror.Host && host.Port == workingMirror.Port))
            official = workingMirror;
        if (masterHost != official.Host || masterPort != official.Port)
        {
            masterHost = official.Host; masterPort = official.Port; cachedEndPoint = null;
        }
    }
    internal static async Task PrepareStartupAddress()
    {
        LoadFromPrefsAndArgs();
        var deadline = DateTime.UtcNow.AddSeconds(12);
        while (officialSelected && !LegacyPublicMirror.StartupComplete && DateTime.UtcNow < deadline) await Task.Delay(50);
        UpdateOfficialAddress();
    }
    internal static void LoadFromPrefsAndArgs()
    {
        if (LegacyMasterClient.loaded)
        {
            return;
        }
        LegacyMasterClient.loaded = true;
        LegacyMasterClient.masterHost = PlayerPrefs.GetString("ModMaster_Host", "127.0.0.1");
        LegacyMasterClient.masterPort = PlayerPrefs.GetInt("ModMaster_Port", 35000);
        LegacyMasterClient.autoResolve = StartupMode != 0;
        LegacyMasterClient.useMasterList = LegacyMasterClient.autoResolve;
        officialSelected = StartupMode == 1;
        UpdateOfficialAddress();
        string masterHostArg = LegacyCommandLine.GetArgValue("-masterHost");
        if (!string.IsNullOrEmpty(masterHostArg))
        {
            LegacyMasterClient.masterHost = masterHostArg;
            LegacyMasterClient.useMasterList = true;
            officialSelected = false;
        }
        string masterIpArg = LegacyCommandLine.GetArgValue("-masterIP");
        if (!string.IsNullOrEmpty(masterIpArg))
        {
            LegacyMasterClient.masterHost = masterIpArg;
            LegacyMasterClient.useMasterList = true;
            officialSelected = false;
        }
        string masterPortArg = LegacyCommandLine.GetArgValue("-masterPort");
        int masterPortValue;
        if (!string.IsNullOrEmpty(masterPortArg) && int.TryParse(masterPortArg, out masterPortValue) && masterPortValue > 0)
        {
            LegacyMasterClient.masterPort = masterPortValue;
            LegacyMasterClient.useMasterList = true;
            officialSelected = false;
        }
        if (ArgParcer.GetArgValue("-useMaster").isExists)
        {
            LegacyMasterClient.useMasterList = true;
        }
        if (LegacyCommandLine.AutoConnectFromArgs && officialSelected)
        {
            officialSelected = false;
            LegacyMasterClient.useMasterList = false;
        }
        LegacyMasterClient.DebugLog(string.Concat(new string[]
        {
            "Loaded settings: host=",
            LegacyMasterClient.masterHost,
            ", port=",
            LegacyMasterClient.masterPort.ToString(),
            ", autoResolve=",
            LegacyMasterClient.autoResolve.ToString(),
            ", useMasterList=",
            LegacyMasterClient.useMasterList.ToString()
        }));
    }

    internal static bool IsMasterListEnabled()
    {
        LegacyMasterClient.LoadFromPrefsAndArgs();
        return LegacyMasterClient.useMasterList;
    }

    internal static void SetMaster(string host, int port, bool auto, bool useNow)
    {
        LegacyMasterClient.LoadFromPrefsAndArgs();
        officialSelected = false;
        LegacyMasterClient.masterHost = (host ?? string.Empty).Trim();
        LegacyMasterClient.masterPort = port;
        LegacyMasterClient.autoResolve = auto;
        LegacyMasterClient.useMasterList = useNow;
        LegacyMasterClient.cachedEndPoint = null;
        RememberMaster(LegacyMasterClient.masterHost, LegacyMasterClient.masterPort);
        LegacyMasterClient.DebugLog(string.Concat(new string[]
        {
            "SetMaster: host=",
            LegacyMasterClient.masterHost,
            ", port=",
            LegacyMasterClient.masterPort.ToString(),
            ", auto=",
            auto.ToString(),
            ", useNow=",
            useNow.ToString()
        }));
    }

    internal static void RememberMaster(string host, int port)
    {
        if (string.IsNullOrWhiteSpace(host) || port < 1 || port > 65535) return;
        PlayerPrefs.SetString("ModMaster_Host", host.Trim());
        PlayerPrefs.SetInt("ModMaster_Port", port);
        PlayerPrefs.Save();
    }
    internal static void UseDirectConnection()
    {
        LoadFromPrefsAndArgs();
        officialSelected = false;
        useMasterList = false;
    }

    internal static string MasterHost
    {
        get
        {
            LegacyMasterClient.LoadFromPrefsAndArgs();
            UpdateOfficialAddress();
            return LegacyMasterClient.masterHost;
        }
    }

    internal static int MasterPort
    {
        get
        {
            LegacyMasterClient.LoadFromPrefsAndArgs();
            UpdateOfficialAddress();
            return LegacyMasterClient.masterPort;
        }
    }

    internal static bool AutoResolve
    {
        get
        {
            LegacyMasterClient.LoadFromPrefsAndArgs();
            return LegacyMasterClient.autoResolve;
        }
    }

    internal static IPEndPoint GetMasterEndPoint()
    {
        LegacyMasterClient.LoadFromPrefsAndArgs();
        UpdateOfficialAddress();
        if (LegacyMasterClient.cachedEndPoint != null)
        {
            return LegacyMasterClient.cachedEndPoint;
        }
        if (string.IsNullOrEmpty(LegacyMasterClient.masterHost) || LegacyMasterClient.masterPort <= 0)
        {
            LegacyMasterClient.DebugLog("GetMasterEndPoint failed: empty host or invalid port. host=" + LegacyMasterClient.masterHost + ", port=" + LegacyMasterClient.masterPort.ToString());
            return null;
        }
        IPAddress ipaddress;
        if (IPAddress.TryParse(LegacyMasterClient.masterHost, out ipaddress))
        {
            LegacyMasterClient.cachedEndPoint = new IPEndPoint(ipaddress, LegacyMasterClient.masterPort);
            LegacyMasterClient.DebugLog("Master endpoint: " + LegacyMasterClient.cachedEndPoint.ToString());
            return LegacyMasterClient.cachedEndPoint;
        }
        try
        {
            IPHostEntry hostEntry = Dns.GetHostEntry(LegacyMasterClient.masterHost);
            for (int i = 0; i < hostEntry.AddressList.Length; i++)
            {
                if (hostEntry.AddressList[i].AddressFamily == AddressFamily.InterNetwork)
                {
                    LegacyMasterClient.cachedEndPoint = new IPEndPoint(hostEntry.AddressList[i], LegacyMasterClient.masterPort);
                    LegacyMasterClient.DebugLog("Master endpoint resolved: " + LegacyMasterClient.masterHost + " -> " + LegacyMasterClient.cachedEndPoint.ToString());
                    return LegacyMasterClient.cachedEndPoint;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Failed to resolve master host: " + LegacyMasterClient.masterHost + ", " + ex.Message);
        }
        return null;
    }

    internal static void ResetListRequestTime()
    {
        lastListRequest = -10f;
        IPEndPoint masterEndPoint = LegacyMasterClient.GetMasterEndPoint();
        if (masterEndPoint != null)
        {
            RequestUDP.ResetRequestTime(masterEndPoint, "/match/list/");
        }
    }

    private static LegacyMirrorAddress workingMirror;
    private static Task<bend_MatchMaking.AnsverItem[]> listRequest;
    private static float lastListRequest = -10f;
    internal static bool ListRequestPending => listRequest != null && !listRequest.IsCompleted;

    internal static Task<bend_MatchMaking.AnsverItem[]> RequestServerList()
    {
        if (ListRequestPending) return listRequest;
        if (Time.realtimeSinceStartup - lastListRequest < 2f) return Task.FromResult<bend_MatchMaking.AnsverItem[]>(null);
        lastListRequest = Time.realtimeSinceStartup;
        return listRequest = RequestServerListCore();
    }

    private static LegacyMirrorAddress[] Candidates(bool useWorkingMirror)
    {
        LoadFromPrefsAndArgs();
        if (!officialSelected) return new[] { new LegacyMirrorAddress { Host = masterHost, Port = masterPort } };
        var ordered = LegacyPublicMirror.Hosts;
        if (!useWorkingMirror || workingMirror == null) return ordered;
        return ordered.OrderBy(host => host.Host == workingMirror.Host && host.Port == workingMirror.Port ? 0 : 1).ToArray();
    }

    private static async Task<IPAddress[]> Resolve(string host)
    {
        if (string.IsNullOrEmpty(host)) return Array.Empty<IPAddress>();
        if (IPAddress.TryParse(host, out var address)) return new[] { address };
        try
        {
            var lookup = Dns.GetHostAddressesAsync(host);
            if (await Task.WhenAny(lookup, Task.Delay(2500)) != lookup) return Array.Empty<IPAddress>();
            return (await lookup).Where(ip => ip.AddressFamily == AddressFamily.InterNetwork ||
                ip.AddressFamily == AddressFamily.InterNetworkV6).Distinct().ToArray();
        }
        catch (SocketException error)
        {
            DebugLog("Mirror DNS " + host + ": " + error.Message);
            return Array.Empty<IPAddress>();
        }
    }

    private static async Task<T> Request<T>(string path, object payload, bool preferWorking, Func<string, T> parse) where T : class
    {
        var candidates = Candidates(preferWorking);
        foreach (var host in candidates)
        {
            if (host.Port < 1 || host.Port > 65535) continue;
            foreach (var ip in await Resolve(host.Host))
            {
                var endpoint = new IPEndPoint(ip, host.Port);
                if (RequestUDP.isInRequest(endpoint, path, 0f)) continue;
                try
                {
                    var reply = await RequestUDP.AsyncRequestObj2Json(endpoint, path, payload, candidates.Length > 1 ? 3f : 10f);
                    if (reply == null || reply.isError != 0 || string.IsNullOrWhiteSpace(reply.result)) continue;
                    var result = parse(reply.result);
                    if (result == null) continue;
                    if (officialSelected) workingMirror = host;
                    return result;
                }
                catch (Exception ex) { DebugLog("Mirror " + endpoint + " " + path + ": " + ex.Message); }
            }
        }
        return null;
    }

    private static Task<bend_MatchMaking.AnsverItem[]> RequestServerListCore() => Request(
        "/match/list/", new ListRequest
        {
            online_protocol_version = AlwaysOnline.onlineVersion,
            userNetGuid = NetConnect.GetPrivateID(),
            lang = Application.systemLanguage.ToString()
        }, false, body => JsonHelper.FromJson<bend_MatchMaking.AnsverItem>(body));

    internal static Task<bend_MatchMaking.ConnectToGameServerAnswer> RequestConnect(string serverGUID, string selectModeGroup) => Request(
        "/match/try_connect_to_game_server/", new bend_MatchMaking.ConnectToGameServer
        {
            token = bend_Client.getAcessToken,
            serverGUID = string.IsNullOrEmpty(serverGUID) ? "auto" : serverGUID,
            userNetGuid = NetConnect.GetPrivateID(),
            selectModeGroup = selectModeGroup,
            online_protocol_version = AlwaysOnline.onlineVersion,
            lang = Application.systemLanguage.ToString()
        }, true, body => body == "fail_because_busy" ? null : JsonUtility.FromJson<bend_MatchMaking.ConnectToGameServerAnswer>(body));

    private static bool IsDebugEnabled()
    {
        return ArgParcer.GetArgValue("-masterDebug").isExists || ArgParcer.GetArgValue("-debugMaster").isExists;
    }

    private static void DebugLog(string text)
    {
        if (LegacyMasterClient.IsDebugEnabled())
        {
            Debug.Log("[ModMasterClient] " + text);
        }
    }

    private static bool loaded;

    private static string masterHost;

    private static int masterPort;

    private static bool autoResolve;

    private static bool useMasterList;

    private static IPEndPoint cachedEndPoint;

    [Serializable]
    private class ListRequest
    {
        public string userNetGuid;

        public int online_protocol_version;

        public string lang;
    }
}
