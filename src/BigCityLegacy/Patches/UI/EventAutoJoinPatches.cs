using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class EventAutoJoinPatches
{
    internal const string PreferenceKey = "BCL.Events.AutoJoin";

    private static readonly ConditionalWeakTable<Net_BaseEvent, object> HandledLobbies =
        new ConditionalWeakTable<Net_BaseEvent, object>();
    private static readonly object Handled = new object();
    private static Net_BaseEvent pendingLobby;

    [HarmonyPatch(typeof(Net_BaseEvent), "Update"), HarmonyPostfix]
    private static void JoinAvailableLobby(Net_BaseEvent __instance)
    {
        var lobby = __instance;
        if (!NetManager.isOnlineClient || !lobby.isClient || !IsSupportedLobby(lobby) || !lobby.ui ||
            HandledLobbies.TryGetValue(lobby, out _) ||
            lobby.players.Count >= lobby.maxPlayersCount || PlayerPrefs.GetInt(PreferenceKey, 1) == 0)
            return;

        var local = InputControl.firstUser;
        var input = local ? local.netInput : null;
        if (!input || !input.hasAuthority || !input.baseLobby_cmds ||
            input.curEvent || Net_BaseEvent.curUserInRaceInst ||
            pendingLobby && pendingLobby.state == Net_BaseEvent.CurState.Lobbi)
            return;

        // A player can already be on a lobby roster before curEvent is assigned.
        foreach (var active in Net_BaseEvent.instances)
            if (active && active.GetPlayerByInput(input) != null)
                return;

        // Use the same command as the join button, including the server's route-transfer checks.
        lobby.ui.PressClientAcpect();
    }

    [HarmonyPatch(typeof(Net_BaseEventLobbiUI), nameof(Net_BaseEventLobbiUI.PressClientAcpect)), HarmonyPostfix]
    private static void RememberJoin(Net_BaseEventLobbiUI __instance)
    {
        var lobby = __instance.baseEvent;
        if (!NetManager.isOnlineClient || !IsSupportedLobby(lobby))
            return;

        HandledLobbies.GetValue(lobby, _ => Handled);
        pendingLobby = lobby;
    }

    [HarmonyPatch(typeof(Net_BaseEventLobbiUI), nameof(Net_BaseEventLobbiUI.PressCancel)), HarmonyPostfix]
    private static void RememberWithdrawal(Net_BaseEventLobbiUI __instance)
    {
        var lobby = __instance.baseEvent;
        if (!NetManager.isOnlineClient || !IsSupportedLobby(lobby))
            return;

        HandledLobbies.GetValue(lobby, _ => Handled);
        if (pendingLobby == lobby)
            pendingLobby = null;
    }

    private static bool IsSupportedLobby(Net_BaseEvent lobby) =>
        lobby && (lobby is Net_CS || lobby is NetRace) && lobby.state == Net_BaseEvent.CurState.Lobbi;
}
