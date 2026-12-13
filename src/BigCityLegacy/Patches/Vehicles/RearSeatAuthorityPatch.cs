using HarmonyLib;

[HarmonyPatch(typeof(PlayerControl), "isPossibleToHandleParent")]
internal static class RearSeatAuthorityPatch
{
    [HarmonyPostfix]
    private static void KeepRearOccupantsAsPassengers(PlayerControl __instance, ref bool __result)
    {
        if (!__result || !(__instance.parent_control is CarControl)) return;
        Sitdown seat = __instance.enterTo.sit_data;
        // A bad steering-wheel reference on a rear seat must not make its occupant a driver.
        if (seat && seat.sitID.zIndex > 1) __result = false;
    }
}
