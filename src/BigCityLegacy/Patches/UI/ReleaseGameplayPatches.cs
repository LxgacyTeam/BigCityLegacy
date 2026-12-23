using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class ReleaseGameplayPatches
{
    private const string ChatDistanceKey = "BCL.Chat.Distance";

    internal static float MessageOpacity(float distance, int mode, bool menuVisible = false)
    {
        if (mode == 0) return 1f;
        if (menuVisible) return 0f;
        float limit = mode == 1 ? 250f : mode == 3 ? 1000f : 500f;
        return 1f - Mathf.Clamp01((distance - limit * .7f) / (limit * .3f));
    }

    private static bool GarageOrMainMenuVisible()
    {
        var garage = CarGarageUI.me;
        return (MenuEsc.me && MenuEsc.me.isActiveAndEnabled) ||
            (garage && garage.isActiveAndEnabled && garage.root && garage.root.gameObject.activeInHierarchy);
    }
    [HarmonyPatch(typeof(NetInputControlUI), "UpdateNikNamePosImp"), HarmonyPrefix]
    private static bool CullDistantMessage(NetInputControlUI __instance, ref bool __result)
    {
        int mode = PlayerPrefs.GetInt(ChatDistanceKey, 2);
        if (mode == 0) return true;
        var control = __instance.netInput ? __instance.netInput.netControl : null;
        if (MessageOpacity(control ? control.client_dist2cam : 0f, mode, GarageOrMainMenuVisible()) > 0f) return true;
        __result = false;
        return false;
    }

    [HarmonyPatch(typeof(NetPlayerUI), "UpControlData"), HarmonyPostfix]
    private static void MessageDistance(NetPlayerUI __instance) => RefreshMessageOpacity(__instance);

    [HarmonyPatch(typeof(NetPlayerUI), "SetChatTxt"), HarmonyPostfix]
    private static void IncomingMessage(NetPlayerUI __instance) => RefreshMessageOpacity(__instance);

    private static void RefreshMessageOpacity(NetPlayerUI playerUI)
    {
        var root = playerUI.chat_message_root;
        if (!root) return;
        var control = playerUI.input ? playerUI.input.netControl : null;
        int mode = PlayerPrefs.GetInt(ChatDistanceKey, 2);
        float alpha = MessageOpacity(control ? control.client_dist2cam : 0f, mode, GarageOrMainMenuVisible());
        var opacity = root.GetComponent<CanvasGroup>();
        if (!opacity && alpha >= 1f) return;
        if (!opacity) opacity = root.gameObject.AddComponent<CanvasGroup>();
        opacity.alpha = alpha;
        opacity.blocksRaycasts = false;
    }
    [HarmonyPatch(typeof(InputBut), "mUpdate"), HarmonyPrefix]
    private static void MapInput(InputBut __instance,out bool __state)
    {
        __state=__instance.isInputBlocked;
        if(LegacyQuickMap.Visible && __instance.isInputKeyBoard)__instance.isInputBlocked=true;
    }
    [HarmonyPatch(typeof(InputBut), "mUpdate"), HarmonyPostfix]
    private static void RestoreInput(InputBut __instance,bool __state) {__instance.isInputBlocked=__state;}
    [HarmonyPatch(typeof(FlyCamera), "Update"), HarmonyPrefix]
    private static bool PauseFreeCamera() => !MenuEsc.me&&!LegacyQuickMap.Visible;
    [HarmonyPatch(typeof(FlyCamera), "LateUpdate"), HarmonyPrefix]
    private static bool KeepFreeCamera(FlyCamera __instance)
    {
        if(!MenuEsc.me&&!LegacyQuickMap.Visible && (Input.GetKeyDown(KeyCode.Backspace)||JoyStick.GetKeyDown(JoyStick.But.B)))Object.Destroy(__instance.gameObject);
        return false;
    }
    [HarmonyPatch(typeof(Nuligine), "UpEsc"), HarmonyPrefix]
    private static bool FreeCameraMenu(Nuligine __instance)
    {
        if (LegacyPluginManager.HandleEscape()) return false;
        if(LegacyQuickMap.Visible) {if(Input.GetKeyDown(KeyCode.Escape))LegacyQuickMap.Close();return false;}
        if (!FlyCamera.me) return true;
        if ((Input.GetKeyDown(KeyCode.Escape)||JoyStick.GetKeyDown(JoyStick.But.Start)) && MenuSettingBut.waitBut == null && !LegacyDialogUI.ModalVisible)
            __instance.Esc();
        return false;
    }
}
