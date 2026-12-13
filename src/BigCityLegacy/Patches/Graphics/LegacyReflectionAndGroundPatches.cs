using HarmonyLib;
using UnityEngine;
using UnityEngine.PostProcessing;

[HarmonyPatch]
internal static class LegacyReflectionAndGroundPatches
{
    internal const string GroundLodKey = "BCL.Render.GroundLod";

    [HarmonyPatch(typeof(SettingsValues.Render.Reflection), "Init"), HarmonyPostfix]
    private static void ShowReflectionsOption(MenuButton it)
    {
        if (Application.isMobilePlatform || !(it is MenuSettingBool toggle)) return;
        it.gameObject.SetActive(true);
    }

    [HarmonyPatch(typeof(SettingsValues.Render.Reflection), "ApplyQuality"), HarmonyPostfix]
    private static void RefreshReflections()
    {
        if (!Application.isMobilePlatform && GameUI.me && Cam.me && Cam.me.unityCam)
            GameUI.me.UpPostEffects();
    }

    [HarmonyPatch(typeof(GameUI), "UpPostEffects"), HarmonyPostfix, HarmonyPriority(Priority.First)]
    private static void ApplyReflections()
    {
        if (Application.isMobilePlatform || !Cam.me || !Cam.me.unityCam) return;
        var processing = Cam.me.unityCam.GetComponent<PostProcessingBehaviour>();
        if (!processing || !processing.profile) return;

        bool reflections = SettingsValues.me?.render?.reflection?.GetValue() == "true";
        processing.profile.screenSpaceReflection.enabled = reflections;
        if (reflections) processing.enabled = true;
    }

    internal static void ApplyGroundLod(bool enabled)
    {
        if (GroundLoader.me) SetGroundLod(GroundLoader.me, enabled);
    }

    [HarmonyPatch(typeof(GroundLoader), "CreateLod"), HarmonyPostfix]
    private static void SetNewGroundLod(GroundLoader __instance)
        => SetGroundLod(__instance, PlayerPrefs.GetInt(GroundLodKey, 1) != 0);

    private static void SetGroundLod(GroundLoader loader, bool enabled)
    {
        if (loader.lod && loader.lod.activeSelf != enabled) loader.lod.SetActive(enabled);
    }
}
