using HarmonyLib;
using UnityEngine;

[HarmonyPatch(typeof(Nuligine), "isDownAndPossibe")]
internal static class MenuHotkeyPatches
{
    [HarmonyPrefix]
    private static bool Prefix(KeyCode kc, ref bool __result)
    {
        if (kc != KeyCode.BackQuote) return true;
        __result = false;
        return false;
    }
}
