using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

[HarmonyPatch]
internal static class RoadNavigationPatches
{
    [HarmonyPatch(typeof(MiniMap_Render), "ManualRender")]
    [HarmonyPostfix]
    private static void DrawRoute(MiniMap_Render __instance, CommandBuffer ___buff, Control ___curControl,
        RenderTexture ___renderTexure)
    {
        var marker = MiniMap_Icon.globalUserPoint;
        if (!___curControl || !marker || !marker.isActiveAndEnabled)
        {
            LegacyRoadNavigation.Clear();
            return;
        }

        if (__instance.useCamera && ___renderTexure && ___renderTexure.height > 0)
        {
            LegacyRoadNavigation.Draw(__instance, ___buff, ___renderTexure.height,
                ___curControl.body_pos, marker.transform.position);
        }
    }

    [HarmonyPatch(typeof(MiniMap_Render), "OnDestroy")]
    [HarmonyPostfix]
    private static void ReleaseRouteMesh(MiniMap_Render __instance)
    {
        LegacyRoadNavigation.ReleaseMap(__instance);
    }
}
