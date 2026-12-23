using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class LegacyDisplayPatches
{
    internal const string ModeKey = "BCL.Display.Mode";
    internal const string FovKey = "BCL.Camera.FovOffset";
    private static Vector2Int windowSize;

    private static bool Desktop => !Application.isMobilePlatform &&
        !NetManagerTools.isCommandLineArgBatchmode() && !LegacyCommandLine.HasServerArg();

    internal static int ModeIndex
    {
        get
        {
            bool wasFullscreen = SettingsValues.me?.render?.fullScrean?.GetValue() != "false";
            return Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, wasFullscreen ? 2 : 0), 0, 2);
        }
    }

    private static FullScreenMode Mode => ModeIndex == 0 ? FullScreenMode.Windowed :
        ModeIndex == 1 ? FullScreenMode.FullScreenWindow : FullScreenMode.ExclusiveFullScreen;

    internal static void ChangeMode(int index)
    {
        if (ModeIndex == 0 && Screen.fullScreenMode == FullScreenMode.Windowed)
            windowSize = new Vector2Int(Screen.width, Screen.height);
        PlayerPrefs.SetInt(ModeKey, index);
        PlayerPrefs.Save();
        SettingsValues.me?.render?.Apply(false);
    }

    [HarmonyPatch(typeof(SettingsValues.Render), "Apply"), HarmonyPrefix]
    private static bool ApplyDisplay(SettingsValues.Render __instance, bool isChangedCurDisplay)
    {
        // Let the game initiate a monitor switch. Its delayed Apply(false) completes it.
        if (!Desktop || isChangedCurDisplay) return true;
        int monitor = Mathf.Clamp(__instance.activeDisplay.DisplayIndex(), 0, Display.displays.Length - 1);
        var native = __instance.GetMaxResolution(monitor);
        PlayerPrefs.SetInt("UnitySelectMonitor", monitor);
        PlayerPrefs.Save();

        FullScreenMode mode = Mode;
        if (mode == FullScreenMode.FullScreenWindow && LegacyBorderlessWindow.Supported)
        {
            SettingsResolution.SetDefWH(native.width, native.height);
            LegacyBorderlessWindow.Apply(native.width, native.height);
            return false;
        }

        bool wasBorderless = LegacyBorderlessWindow.Active;
        LegacyBorderlessWindow.Restore();
        if (mode == FullScreenMode.Windowed)
        {
            if (wasBorderless || Screen.fullScreenMode != mode)
            {
                int width = windowSize.x > 0 ? windowSize.x : (int)(native.width * .75f);
                int height = windowSize.y > 0 ? windowSize.y : (int)(native.height * .75f);
                Screen.SetResolution(Math.Max(300, width), Math.Max(200, height), mode);
            }
        }
        else
        {
            SettingsResolution.SetDefWH(native.width, native.height);
            if (Screen.fullScreenMode != mode || Screen.width != native.width || Screen.height != native.height)
                Screen.SetResolution(native.width, native.height, mode);
        }
        return false;
    }

    [HarmonyPatch(typeof(SettingsResolution), "Apply"), HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> PreserveModeOnResolutionChange(IEnumerable<CodeInstruction> instructions)
    {
        var native = AccessTools.Method(typeof(Screen), nameof(Screen.SetResolution),
            new[] { typeof(int), typeof(int), typeof(bool) });
        var replacement = AccessTools.Method(typeof(LegacyDisplayPatches), nameof(SetResolution));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(native)) instruction.operand = replacement;
            yield return instruction;
        }
    }

    private static void SetResolution(int width, int height, bool nativeFullscreen)
    {
        if (LegacyBorderlessWindow.Active) return;
        if (Desktop)
            Screen.SetResolution(width, height, Screen.fullScreenMode);
        else
            Screen.SetResolution(width, height, nativeFullscreen);
    }

    [HarmonyPatch(typeof(SettingsValues.Render.VSync), "ApplyQuality"), HarmonyPostfix]
    private static void ApplyVSync(SettingsValues.Render.VSync __instance)
    {
        if (Desktop) QualitySettings.vSyncCount = __instance.GetValue() == "true" ? 1 : 0;
    }

    [HarmonyPatch(typeof(SettingsValues.Render.VSync), "SetValue"), HarmonyPostfix]
    private static void LoadVSync(SettingsValues.Render.VSync __instance) => ApplyVSync(__instance);

    [HarmonyPatch(typeof(SettingsValues.Render.VSync), "UpQulity"), HarmonyPrefix]
    private static bool KeepVSyncAcrossPresets() => !Desktop;

    private static Camera adjustedCamera;
    private static float nativeFov;
    private static bool listening;

    internal static void Start()
    {
        if (listening) return;
        Camera.onPreCull += ApplyFov;
        Camera.onPostRender += RestoreFov;
        listening = true;
    }

    internal static void Stop()
    {
        if (!listening) return;
        Camera.onPreCull -= ApplyFov;
        Camera.onPostRender -= RestoreFov;
        RestoreFov(adjustedCamera);
        LegacyBorderlessWindow.Restore();
        listening = false;
    }

    private static void ApplyFov(Camera camera)
    {
        if (!Cam.me || Cam.me.unityCam != camera || camera.orthographic || hVR.isVrMode || FlyCamera.me)
            return;

        RestoreFov(camera);
        float offset = Mathf.Clamp(PlayerPrefs.GetFloat(FovKey, 0f), -20f, 35f);
        if (offset == 0f) return;

        var menu = MenuEsc.me;
        if (menu)
        {
            var settings = menu.transform.Find("Root/Setting");
            if (!settings || !settings.gameObject.activeInHierarchy) return;
        }
        else if (!LegacyHelpers.IsGameplayRunning)
        {
            return;
        }

        adjustedCamera = camera;
        nativeFov = camera.fieldOfView;
        camera.fieldOfView = Mathf.Clamp(nativeFov + offset, 15f, 130f);
    }

    private static void RestoreFov(Camera camera)
    {
        if (!camera || adjustedCamera != camera) return;
        camera.fieldOfView = nativeFov;
        adjustedCamera = null;
    }
}
