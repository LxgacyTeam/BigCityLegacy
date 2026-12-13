using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using BigCityLegacy.Api;
using HarmonyLib;
using UnityEngine.Networking;

[HarmonyPatch]
internal static class PluginApiGamePatches
{
    [HarmonyPatch(typeof(Control), "OnEnable"), HarmonyPostfix]
    private static void Enabled(Control __instance) { LegacyGameEventBus.Life(__instance, "spawn"); }
    [HarmonyPatch(typeof(Control), "OnDisable"), HarmonyPrefix]
    private static void Disabled(Control __instance) { LegacyGameEventBus.Life(__instance, "despawn"); }
    [HarmonyPatch(typeof(Control), "FixIt"), HarmonyPostfix]
    private static void Repaired(Control __instance) { if (__instance is CarControl) LegacyGameEventBus.Life(__instance, "repaired"); }
    [HarmonyPatch(typeof(Control), "_ActualSelectWeapone"), HarmonyPrefix]
    private static void WeaponBefore(Control __instance, out Weapone __state) { __state = __instance.selectWeapone; }
    [HarmonyPatch(typeof(Control), "_ActualSelectWeapone"), HarmonyPostfix]
    private static void WeaponAfter(Control __instance, Weapone __state)
    {
        if (__state != __instance.selectWeapone) LegacyGameEventBus.Emit("weapon.selected", new LegacyWeaponSelectionEvent { Control = __instance, Previous = __state, Current = __instance.selectWeapone,
            IsServer = NetManager.isServer, IsOnline = NetManager.isServer || NetManager.isOnlineClient });
    }

    [HarmonyPatch(typeof(Control), "SetLive"), HarmonyPrefix, HarmonyPriority(Priority.Last)]
    private static void BeforeDamage(Control __instance, ref float value, bool isInitLive, WhoKill who)
    {
        if (isInitLive || !(__instance is PlayerControl || __instance is CarControl) || (!NetManager.isServer && (NetManager.isOnlineClient || __instance.net_control)) || value >= __instance.live) return;
        float current = __instance.live;
        var args = new LegacyDamageEvent { Control = __instance, OriginalAmount = current - value, Amount = current - value, Source = who,
            IsServer = NetManager.isServer, IsOnline = NetManager.isServer || NetManager.isOnlineClient };
        LegacyGameEventBus.Emit(__instance is PlayerControl ? "player.damage" : "vehicle.damage", args,
            owner => LegacyPluginApiHost.AuthorityDepth == 0 || owner.Internal);
        float amount = args.Amount;
        if (float.IsNaN(amount) || float.IsInfinity(amount) || amount < 0 || amount > 100000) amount = args.OriginalAmount;
        value = args.Cancel ? current : Math.Max(0, current - amount);
    }
    [HarmonyPatch(typeof(Control), "_ActualSetLive"), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static void HealthBefore(Control __instance, out float __state) { __state = __instance.live; }
    [HarmonyPatch(typeof(Control), "_ActualSetLive"), HarmonyPostfix]
    private static void HealthAfter(Control __instance, float __state, bool isInitLive)
    {
        if (__state == __instance.live || !(__instance is PlayerControl || __instance is CarControl)) return;
        string prefix = __instance is PlayerControl ? "player." : "vehicle.";
        var args = new LegacyHealthEvent { Control = __instance, Previous = __state, Current = __instance.live, IsInitialization = isInitLive,
            IsServer = NetManager.isServer, IsOnline = NetManager.isServer || NetManager.isOnlineClient };
        LegacyGameEventBus.Emit(prefix + "health", args);
        if (!isInitLive && __state > 0 && __instance.live <= 0) LegacyGameEventBus.Emit(prefix + "died", args);
    }
    [HarmonyPatch(typeof(Control), "SetParentControlV"), HarmonyPrefix]
    private static void SeatBefore(Control __instance, out Control __state) { __state = __instance.parent_control; }
    [HarmonyPatch(typeof(Control), "SetParentControlV"), HarmonyPostfix]
    private static void SeatAfter(Control __instance, Control __state)
    {
        if (!(__instance is PlayerControl) || __state == __instance.parent_control) return;
        LegacyGameEventBus.Emit("player.seat", new LegacySeatEvent { Control = __instance, PreviousVehicle = __state, Vehicle = __instance.parent_control,
            IsServer = NetManager.isServer, IsOnline = NetManager.isServer || NetManager.isOnlineClient });
    }
    [HarmonyPatch(typeof(NetSpawn), "Spawn"), HarmonyPostfix]
    private static void Respawn(NetSpawn __instance)
    { var player = __instance.netInput?.input?.currentPlayer; if (player) LegacyGameEventBus.Emit("player.respawn", LegacyGameEventBus.Control(player)); }
    [HarmonyPatch(typeof(NetSpawn), "Target_StartSpawn"), HarmonyPostfix]
    private static void ClientRespawn(NetSpawn __instance) { if (!NetworkServer.active) Respawn(__instance); }
    [HarmonyPatch(typeof(NetConnect), "InitInputControl"), HarmonyPostfix]
    private static void Connected(NetConnect __instance)
    { if (__instance.netInput) LegacyGameEventBus.Emit("player.connected", new LegacyPlayerConnectionEvent { Player = __instance.netInput, Nickname = __instance.nikName, IsServer = NetworkServer.active }); }
    // Capture before the native disconnect destroys the player/input.
    [HarmonyPatch(typeof(NetManager), "OnServerDisconnect"), HarmonyPrefix]
    private static void Disconnected(NetworkConnection conn)
    {
        for (int i = 0; i < NetManager.curCount; i++)
        {
            var input = NetManager.netControlsByIndex[i]; if (!input || !input.netConnect || input.netConnect.conn != conn) continue;
            LegacyGameEventBus.Emit("player.disconnected", new LegacyPlayerConnectionEvent { Player = input, Nickname = input.nikName, IsServer = true }); break;
        }
    }
    [HarmonyPatch(typeof(NetInputControl), "Cmd_InitNikName"), HarmonyPrefix]
    private static void NameBefore(NetInputControl __instance, out string __state) { __state = __instance.nikName; }
    [HarmonyPatch(typeof(NetInputControl), "Cmd_InitNikName"), HarmonyPostfix]
    private static void NameAfter(NetInputControl __instance, string __state)
    { if (__state != __instance.nikName) LegacyGameEventBus.Emit("player.nickname", new LegacyPlayerConnectionEvent { Player = __instance, Nickname = __instance.nikName, PreviousNickname = __state, IsServer = NetworkServer.active }); }

    [HarmonyPatch(typeof(Net_BaseEvent), "SetState"), HarmonyPrefix]
    private static void ModeBefore(Net_BaseEvent __instance, out int __state) { __state = (int)__instance.state; }
    [HarmonyPatch(typeof(Net_BaseEvent), "SetStateClient"), HarmonyPrefix]
    private static void ModeClientBefore(Net_BaseEvent __instance, out int __state) { ModeBefore(__instance, out __state); }
    [HarmonyPatch(typeof(Net_BaseEvent), "SetState"), HarmonyPostfix]
    private static void ModeAfter(Net_BaseEvent __instance, int __state)
    {
        int now = (int)__instance.state; if (now == __state) return;
        var args = new LegacyModeEvent { Mode = __instance, PreviousState = __state, State = now, IsServer = NetworkServer.active };
        LegacyGameEventBus.Emit("mode.state", args);
        if (__instance is Net_CS) { if (now == 3) LegacyGameEventBus.Emit("cs.start", args); else if (now == 4) LegacyGameEventBus.Emit("cs.end", args); }
    }
    [HarmonyPatch(typeof(Net_BaseEvent), "SetStateClient"), HarmonyPostfix]
    private static void ModeClientAfter(Net_BaseEvent __instance, int __state) { ModeAfter(__instance, __state); }
    [HarmonyPatch(typeof(CarSaveLoad), "SaveXml"), HarmonyPostfix]
    private static void SaveCar(CarSaveLoad __instance, XmlDocument __result) { LegacyCarXmlExtensions.Write(__instance.GetComponent<CarControl>(), __result); }
    [HarmonyPatch(typeof(CarSaveLoad), "Load"), HarmonyPostfix]
    private static void LoadCar(CarSaveLoad __instance, XmlDocument doc)
    { var car = __instance.car; if (car && LegacyCarXmlExtensions.HasReaders) LegacyCarXmlExtensions.Read(car, doc?.OuterXml ?? UnityEngine.PlayerPrefs.GetString("CarSaved_" + car.prefabName, "")); }
}

[HarmonyPatch]
internal static class PluginApiWeaponPatches
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        return typeof(Weapone).Assembly.GetTypes().Where(t => t != typeof(Weapone) && typeof(Weapone).IsAssignableFrom(t))
            .Select(t => t.GetMethod("Fire", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null))
            .Where(m => m != null && !m.IsAbstract).Cast<MethodBase>();
    }
    [HarmonyPrefix]
    private static bool Before(Weapone __instance, out LegacyWeaponEvent __state)
    {
        __state = new LegacyWeaponEvent { Weapon = __instance, IsServer = NetworkServer.active };
        LegacyGameEventBus.Emit("weapon.before", __state); return !__state.Cancel;
    }
    [HarmonyPostfix]
    private static void After(LegacyWeaponEvent __state)
    { if (__state != null && !__state.Cancel) LegacyGameEventBus.Emit("weapon.fire", __state); }
}
