using HarmonyLib;
using UnityEngine.Networking;

[HarmonyPatch]
internal static class PluginAdmissionPatches
{
    [HarmonyPatch(typeof(hCursor), "NeedHideMouse")]
    [HarmonyPostfix]
    private static void Cursor(ref bool __result) { if (LegacyApiCursor.Visible) __result = false; }
    [HarmonyPatch(typeof(NetManager), "OnStartServer")]
    [HarmonyPostfix]
    private static void ServerStart() { LegacyPluginNetwork.StartServer(); LegacyPluginTransport.StartServer(); LegacyGameEventBus.Emit("network.started", new BigCityLegacy.Api.LegacyNetworkLifecycleEvent { IsServer = true }); }
    [HarmonyPatch(typeof(NetManager), "OnStopServer")]
    [HarmonyPostfix]
    private static void ServerStop() { LegacyPluginTransport.StopServer(); LegacyPluginNetwork.StopServer(); LegacyGameEventBus.Emit("network.stopped", new BigCityLegacy.Api.LegacyNetworkLifecycleEvent { IsServer = true }); }
    [HarmonyPatch(typeof(NetManager), "OnServerDisconnect")]
    [HarmonyPostfix]
    private static void Disconnect(NetworkConnection conn) { LegacyPluginTransport.Forget(conn); LegacyPluginNetwork.Forget(conn); }
    [HarmonyPatch(typeof(NetManager), "OnStartClient")]
    [HarmonyPostfix]
    private static void ClientStart(NetworkClient client) { LegacyPluginNetwork.StartClient(client); LegacyPluginTransport.StartClient(client); LegacyGameEventBus.Emit("network.started", new BigCityLegacy.Api.LegacyNetworkLifecycleEvent { IsServer = false }); }
    [HarmonyPatch(typeof(NetManager), "OnStopClient")]
    [HarmonyPostfix]
    private static void ClientStop() { LegacyPluginTransport.StopClient(); LegacyWelcomeClient.Clear(); LegacyGameEventBus.Emit("network.stopped", new BigCityLegacy.Api.LegacyNetworkLifecycleEvent { IsServer = false }); }
    [HarmonyPatch(typeof(NetManager), "OnClientDisconnect")]
    [HarmonyPrefix]
    private static void ClientDisconnected() { LegacyPluginTransport.StopClient(); }
    [HarmonyPatch(typeof(NetConnect), "CallCmd_SetPrivateID")]
    [HarmonyPrefix]
    private static bool Advertise(ref string setPlayerXml) { return LegacyPluginNetwork.Attach(ref setPlayerXml); }
}
