using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class ReleaseGameplayPatches
{
    internal static float MessageOpacity(float distance, int mode)
    {
        float limit = mode == 1 ? 250 : mode == 3 ? 1000 : 500;
        return mode == 0 ? 1 : 1 - Mathf.Clamp01((distance - limit * .7f) / (limit * .3f));
    }
    [HarmonyPatch(typeof(NetInputControlUI), "UpdateNikNamePosImp"), HarmonyPrefix]
    private static bool CullDistantMessage(NetInputControlUI __instance,ref bool __result)
    {
        int mode=PlayerPrefs.GetInt("BCL.Chat.Distance",2);
        if(mode==0 || !__instance.netInput || !__instance.netInput.netControl)return true;
        if(MessageOpacity(__instance.netInput.netControl.client_dist2cam,mode)>0)return true;
        __result=false;return false;
    }
    [HarmonyPatch(typeof(NetPlayerUI), "UpControlData"), HarmonyPostfix]
    private static void MessageDistance(NetPlayerUI __instance)
    {
        if (!__instance.chat_message_root || !__instance.input || !__instance.input.netControl) return;
        var root = __instance.chat_message_root;
        var opacity = root.GetComponent<CanvasGroup>() ?? root.gameObject.AddComponent<CanvasGroup>();
        opacity.alpha = MessageOpacity(__instance.input.netControl.client_dist2cam, PlayerPrefs.GetInt("BCL.Chat.Distance", 2));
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
