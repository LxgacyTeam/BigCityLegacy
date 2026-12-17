using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

[HarmonyPatch]
internal static class RoadNavigationPatches
{
    [HarmonyPatch(typeof(MiniMap_Render), "ManualRender")]
    [HarmonyPostfix]
    private static void DrawRoute(MiniMap_Render __instance, CommandBuffer ___buff, Control ___curControl,
        RenderTexture ___renderTexure)
    {
        var marker = MiniMap_Icon.globalUserPoint;
        bool hasDestination = LegacyPluginMapMarker.TryGetRoute(out var destination);
        if (!hasDestination && marker && marker.isActiveAndEnabled)
        {
            destination = marker.position;
            hasDestination = true;
        }
        if (!___curControl || !hasDestination)
        {
            LegacyRoadNavigation.Clear();
            return;
        }

        if (__instance.useCamera && ___renderTexure && ___renderTexure.height > 0)
        {
            LegacyRoadNavigation.Draw(__instance, ___buff, ___renderTexure.height,
                ___curControl.body_pos, destination);
        }
    }

    [HarmonyPatch(typeof(MiniMap_Icon), "SetImg"), HarmonyPostfix]
    private static void DrawMarkerLabel(MiniMap_Icon __instance, bool isMiniMap, Image setImg)
    {
        if (isMiniMap) LegacyPluginMapMarker.SetLabel(__instance, setImg);
    }

    [HarmonyPatch(typeof(MiniMap_Render), "OnDestroy")]
    [HarmonyPostfix]
    private static void ReleaseRouteMesh(MiniMap_Render __instance)
    {
        LegacyRoadNavigation.ReleaseMap(__instance);
    }
}
