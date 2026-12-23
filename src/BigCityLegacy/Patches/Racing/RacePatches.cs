using System;
using System.Runtime.CompilerServices;
using System.Xml;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

[HarmonyPatch]
internal static class RacePatches
{
    private sealed class RaceWireData { internal string Xml; }
    private static readonly ConditionalWeakTable<RaceDirectionPoints, RaceWireData> RaceWire =
        new ConditionalWeakTable<RaceDirectionPoints, RaceWireData>();
    private static readonly ConditionalWeakTable<RaceDirectionPoints, RaceWireData> ParkourWire =
        new ConditionalWeakTable<RaceDirectionPoints, RaceWireData>();

    private static string BuildWireData(RaceDirectionPoints track, bool parkour)
    {
        var cache = parkour ? ParkourWire : RaceWire;
        return cache.GetValue(track, point =>
        {
            var document = new XmlDocument { XmlResolver = null };
            document.LoadXml(point.SaveRace());
            bool allowNitro = point.GetComponent<LegacyRaceDirectionMetadata>()?.AllowNitroPurchase ?? !parkour;
            document.DocumentElement.SetAttribute("allowNitroPurchase", allowNitro ? "true" : "false");
            string xml = document.OuterXml;
            int bytes = System.Text.Encoding.UTF8.GetByteCount(xml);
            if (bytes <= LegacyRaceXmlNetwork.MaxBytes) return new RaceWireData { Xml = xml };
            Debug.LogWarning($"[BCL Events] Track '{point.name}' exceeds the 4 MiB race XML limit ({bytes} bytes).");
            return new RaceWireData();
        }).Xml;
    }

    private static System.Collections.Generic.IEnumerable<Transform> SupportedTracks(bool parkour)
    {
        string category = parkour ? "Parkurs" : "NetRace";
        foreach (var list in EventsList.instances)
        {
            if (!list || list.savePostfix != category) continue;
            foreach (var item in list.evenTransforms)
            {
                var track = item ? item.GetComponent<RaceDirectionPoints>() : null;
                if (track && !track.dontUseOnline && BuildWireData(track, parkour) != null)
                    yield return item;
            }
        }
    }

    [HarmonyPatch(typeof(Net_EventStartManager), "StartEventIfNeed"), HarmonyPrefix]
    private static bool RequireNetworkableTrack(bool ___needInitOne, float ___timeBetweenRaces)
    {
        if (!NetManager.isServer || !UNet_Settings.me ||
            (!___needInitOne && nTime.NetworkTimeCached - Net_EventStartManager.lastTimeStartEvent <= 30000f + ___timeBetweenRaces))
            return true;
        var mode = UNet_Settings.me.lockMode;
        if (mode != UNet_Settings.Mode.Race && mode != UNet_Settings.Mode.RaceParcur) return true;
        using (var tracks = SupportedTracks(mode == UNet_Settings.Mode.RaceParcur).GetEnumerator())
            return tracks.MoveNext();
    }

    [HarmonyPatch(typeof(EventsList), "GetRandomRace"), HarmonyPrefix]
    private static bool SelectNetworkableTrack(bool isParkurRace, ref int ___useIndexRace,
        ref int ___useIndexParurRace, System.Collections.Generic.List<string> ___lastUsedRaces, ref string __result)
    {
        if (!NetManager.isServer) return true;
        var tracks = new System.Collections.Generic.List<Transform>(SupportedTracks(isParkurRace));
        if (tracks.Count == 0) return true; // The event scheduler defers until a track is available.
        var unused = tracks.FindAll(track => !___lastUsedRaces.Contains(track.name));
        if (unused.Count > 0) tracks = unused;
        ref int index = ref (isParkurRace ? ref ___useIndexParurRace : ref ___useIndexRace);
        index = (index + 1) % tracks.Count;
        __result = tracks[index].name;
        return false;
    }

    [HarmonyPatch(typeof(RaceDirectionPoints), "SaveRace")]
    [HarmonyPostfix]
    private static void RaceDirectionPoints_SaveRace_Postfix(RaceDirectionPoints __instance, ref string __result)
    {
        try
        {
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(__result);
            XmlElement root = (XmlElement)doc.FirstChild;
            if (root.GetCanNull("modPoints") == null)
            {
                LegacyRaceMaps.SaveRuntimeRacePointsToXml(__instance, root);
            }
            __result = doc.OuterXml;
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[BigCityLegacy] SaveRace postfix failed: " + ex.Message);
        }
    }

    [HarmonyPatch(typeof(RaceDirectionPoints), "LoadXml")]
    [HarmonyPostfix]
    private static void RaceDirectionPoints_LoadXml_Postfix(RaceDirectionPoints __instance, string xmlData)
    {
        try
        {
            if (string.IsNullOrEmpty(xmlData))
            {
                return;
            }
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xmlData);
            XmlElement root = (XmlElement)doc.FirstChild;
            LegacyRaceMaps.LoadRuntimeRacePointsFromXml(__instance, root);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("[BigCityLegacy] LoadXml postfix failed: " + ex.Message);
        }
    }

    [HarmonyPatch(typeof(NetRace), "CloneTrassaOnServer")]
    [HarmonyPrefix]
    private static bool NetRace_CloneTrassaOnServer_Prefix(NetRace __instance)
    {
        if (!NetworkServer.active)
        {
            Debug.LogWarning("[Server] function 'System.Void NetRace::CloneTrassaOnServer()' called on client");
            return false;
        }
        if (!NetManager.isServer)
        {
            return false;
        }
        RaceDirectionPoints points = __instance.eventCopyFrom.GetComponent<RaceDirectionPoints>();
        if (!points)
        {
            Debug.LogError("Not found RaceDirectionPoints in event, name " + __instance.eventCopyFrom.name, __instance.eventCopyFrom);
            return false;
        }
        int onlineLaps = LegacyRaceDirectionMetadata.GetOnlineLapsCount(points);
        if (onlineLaps > 0)
        {
            __instance.NetworklapsCount = onlineLaps;
        }
        else
        {
            __instance.NetworklapsCount = points.isSprint ? 1 : __instance.GetRndLapsCount();
        }
        __instance.NetworkeventDataXml = LegacyRaceXmlNetwork.Prepare(__instance, BuildWireData(points, __instance.isParkur));
        __instance.startPoses = points.GetComponent<StartPoses>();
        var obstacles = LegacyParkourObjects.SpawnOnServer(__instance, points);
        RaceRecoveryPatches.SetCourse(__instance, points, obstacles);
        var info = points.GetComponent<UI_Event_Item_Info>();
        __instance.NetworkmapName = info && !string.IsNullOrWhiteSpace(info.txt) ? info.txt : points.name;
        return false;
    }

    [HarmonyPatch(typeof(NetRace), "BeginRaceOnClient")]
    [HarmonyPrefix]
    private static bool NetRace_BeginRaceOnClient_Prefix(NetRace __instance)
    {
        if (!NetworkClient.active)
        {
            Debug.LogWarning("[Client] function 'System.Void NetRace::BeginRaceOnClient()' called on server");
            return false;
        }
        string xml = LegacyRaceXmlNetwork.Resolve(__instance);
        if (!string.IsNullOrEmpty(xml)) StartClientRace(__instance, xml);
        return false;
    }

    [HarmonyPatch(typeof(NetRace), "OnStartClient")]
    [HarmonyPatch(typeof(NetRace), "OnDeserialize")]
    [HarmonyPostfix]
    private static void PreloadRace(NetRace __instance)
    {
        if (NetworkClient.active) LegacyRaceXmlNetwork.Observe(__instance);
    }

    [HarmonyPatch(typeof(Net_BaseEvent), "AddPlayer")]
    [HarmonyPrefix]
    private static bool WaitForRoute(Net_BaseEvent __instance, NetInputControl netInput, string jsonData, ushort setID)
        => !NetManager.isServer || !(__instance is NetRace race) || LegacyRaceXmlNetwork.MayJoin(race, netInput, jsonData, setID);

    [HarmonyPatch(typeof(Net_BaseEvent), "PlayerAsk_RemovedMeFromEvent")]
    [HarmonyPrefix]
    private static void CancelRouteJoin(Net_BaseEvent __instance, NetInputControl inputGo)
    {
        if (NetManager.isServer && __instance is NetRace race) LegacyRaceXmlNetwork.CancelJoin(race, inputGo);
    }

    internal static void StartClientRace(NetRace __instance, string xml)
    {
        if (__instance.racePoints) return;
        var raceDocument = new XmlDocument { XmlResolver = null };
        raceDocument.LoadXml(xml);
        GameObject go = new GameObject();
        __instance.racePoints = go.AddComponent<RaceDirectionPoints>();
        var runtime = go.AddComponent<LegacyOnlineRacePoints>();
        runtime.Owner = __instance;
        runtime.AllowNitroPurchase = bool.TryParse(raceDocument.DocumentElement.GetAttribute("allowNitroPurchase"), out bool allowNitro)
            ? allowNitro : !__instance.isParkur;
        __instance.racePoints.LoadXml(xml);
        go.name = " Used RacePoints, for NetRace# " + __instance.index;
        __instance.racePoints.Init(__instance.lapsCount);
        __instance.racePoints.LapsCompliteCallBack = delegate
        {
            if (__instance.raceUI && __instance.racePoints)
            {
                int lap = __instance.racePoints.lapsComplite + 1;
                if (lap > __instance.lapsCount)
                {
                    lap = __instance.lapsCount;
                }
                __instance.raceUI.SetLaps(lap, __instance.lapsCount);
            }
        };
        __instance.racePoints.FinishCallBack = new RaceDirectionPoints.CallBack(__instance.PlayerFinished_CallBack);
        __instance.raceUI = UnityEngine.Object.Instantiate<RaceUI>(RaceSettings.me.raceUi, GameUI.me.rectUI);
        __instance.raceUI.Init(InputControl.firstUser);
        __instance.raceUI.SetLaps(1, __instance.lapsCount);
        __instance.raceUI.SetPos(__instance.players.Count, __instance.players.Count);
        RaceSettings.me.PlayStart(delegate { }, delegate(InputControl input)
        {
            if (__instance.state == Net_BaseEvent.CurState.Race && __instance.racePoints)
            {
                __instance.racePoints.ActivateFirstPoint();
            }
        });
    }

}
