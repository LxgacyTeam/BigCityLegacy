using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class ServerPolishPatches
{
    private static int clientChatLimit;

    internal static void SetClientChatLimit(int limit)
    {
        clientChatLimit = limit;
        if (NetChat.me && NetChat.me.inputField)
            NetChat.me.inputField.characterLimit = limit > 0 ? limit : RemoteSettings.GetInt("ChatMaxLen", LegacyServerLimits.DefaultMaxChatLength);
    }

    [HarmonyPatch(typeof(NetChat), "Awake"), HarmonyPostfix]
    private static void ApplyChatLimit(NetChat __instance)
    {
        if (!NetManager.isServer && clientChatLimit > 0 && __instance.inputField)
            __instance.inputField.characterLimit = clientChatLimit;
    }

    [HarmonyPatch(typeof(Net_EventStartManager), "StartEventIfNeed")]
    [HarmonyPrefix]
    private static bool Events() { return !NetManager.isServer || !UNet_Settings.me || UNet_Settings.me.lockMode != UNet_Settings.Mode.RP; }

    // This is reached once per accepted outgoing chat message (including server/system messages),
    // after the native duplicate filter. Muted/rejected text never reaches the log.
    [HarmonyPatch(typeof(NetChat), "CallRpc_NewMessage")]
    [HarmonyPrefix]
    private static void Chat(NetChat.ChatMessageStruct add) { LegacyChatLog.Record(add); }
}
