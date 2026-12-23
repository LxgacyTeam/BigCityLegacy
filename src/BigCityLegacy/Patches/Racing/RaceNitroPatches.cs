using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class RaceNitroPatches
{
    private static bool IsPurchaseBlocked()
    {
        var race = Net_BaseEvent.curUserInRaceInst as NetRace;
        if (!race || !race.racePoints || race.state == Net_BaseEvent.CurState.Complite) return false;
        var runtime = race.racePoints.GetComponent<LegacyOnlineRacePoints>();
        return runtime && !runtime.AllowNitroPurchase;
    }

    [HarmonyPatch(typeof(WeaponeSelectItem), "isShowForCar")]
    [HarmonyPostfix]
    private static void HidePurchase(WeaponeSelectItem __instance, ref bool __result)
    {
        if (__instance.subType == WeaponeSelectItem.SubTypes.Car_Nitro && IsPurchaseBlocked()) __result = false;
    }

    [HarmonyPatch(typeof(WeaponeSelectItem), "doEvent")]
    [HarmonyPrefix]
    private static bool RejectPurchase(WeaponeSelectItem __instance)
    {
        return __instance.subType != WeaponeSelectItem.SubTypes.Car_Nitro || !IsPurchaseBlocked();
    }

    [HarmonyPatch(typeof(MiniMapShop), "Update"), HarmonyPostfix]
    private static void HideMapPurchase(MiniMapShop __instance)
    {
        if (__instance.azot && IsPurchaseBlocked()) __instance.azot.gameObject.SetActive(false);
    }

    [HarmonyPatch(typeof(MiniMapShop), "DoAzot"), HarmonyPrefix]
    private static bool RejectMapPurchase() => !IsPurchaseBlocked();

    [HarmonyPatch(typeof(Bonus), "PlusOne"), HarmonyPrefix]
    private static bool NitroPickup(Bonus __instance, Control c, ref bool __result)
    {
        if (__instance.type != Bonus.BonusType.BonusAzot || !(c is CarControl car)) return true;
        __result = GiveNitro(car);
        return false;
    }

    [HarmonyPatch(typeof(BonusBox), "AddWeapone"), HarmonyPrefix]
    private static bool NitroBox(BonusBox __instance, CarControl car)
    {
        if (__instance.type != Bonus.BonusType.BonusAzot) return true;
        GiveNitro(car);
        return false;
    }

    [HarmonyPatch(typeof(BonusBox), "NewCollision"), HarmonyPrefix]
    private static bool NitroBoxInOnlineRace(BonusBox __instance, Collision coll)
    {
        if (__instance.type != Bonus.BonusType.BonusAzot || !NetManager.isOnlineClient || Race.cur) return true;
        var race = Net_BaseEvent.curUserInRaceInst as NetRace;
        if (!race || race.state != Net_BaseEvent.CurState.Race || !__instance.gameObject.activeInHierarchy) return false;
        foreach (var contact in coll.contacts)
        {
            var input = contact.otherCollider.TryGetHandleInput(-1f);
            if (!input || input != InputControl.firstUser || !(input.currentOrParent is CarControl car)) continue;
            if (!GiveNitro(car)) break;
            if (__instance.Particle && CachParticles.me)
                CachParticles.me.PlayAll(__instance.transform, __instance.Particle.gameObject);
            var prefab = RaceSettings.me ? RaceSettings.me.bonuses.ByType(__instance.type) : null;
            if (__instance.cachItem != null) __instance.cachItem.ReturnToCach();
            else if (prefab && CachObj.me) __instance.cachItem = CachObj.me.ReturnToCach(__instance.gameObject, prefab.gameObject);
            else __instance.gameObject.SetActive(false);
            break;
        }
        return false;
    }

    private static bool GiveNitro(CarControl car)
    {
        if (!car) return false;
        var nitro = car.GetWeapone(Weapone.Type.CarAzot);
        if (nitro && nitro.totalBulletsCount >= nitro.maxTotalBulletsCount()) return false;
        return WeaponeAzot1.FillNitro(car, true);
    }
}
