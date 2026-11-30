using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using HarmonyLib;

internal sealed class PluginManagerMenuMarker : MonoBehaviour
{
}

[HarmonyPatch(typeof(MenuButtonGroup), "MakeActive")]
internal static class PluginManagerMenuActivationPatch
{
    [HarmonyPrefix]
    static bool Prefix(MenuButtonGroup __instance, bool isMouseKlick)
    {
        if (!__instance.GetComponent<PluginManagerMenuMarker>())
            return true;
        if (!isMouseKlick && __instance.focusManger && __instance.focusManger.curActive != __instance)
        {
            __instance.focusManger.curActive = __instance;
            __instance.isUnderMouseChanget();
            return false;
        }

        LegacyPluginManager.ShowFromMainMenu();
        return false;
    }
}

internal sealed class PluginManagerMenuButtons : MonoBehaviour
{
    Transform map, clone;
    Vector3 mapPosition;
    float next;
    static GameObject about, setting;
    internal static Transform FindRoot()
    {
        // OpenIt instantiates/caches MenuEsc, so its scene name normally ends in (Clone).
        var menu = MenuEsc.me ? MenuEsc.me : MenuEsc.me_cached;
        if (menu && menu.gameObject.scene.IsValid())
        {
            var root = menu.transform.Find("Root");
            if (root)
                return root;
        }

        // Include inactive cached menus, but never mutate the prefab asset itself.
        return Resources.FindObjectsOfTypeAll<Transform>().Where(t => t.gameObject.scene.IsValid() && t.name == "Root" && t.parent && (t.parent.name == "MenuEsc" || t.parent.name == "MenuEsc(Clone)")).OrderByDescending(t => t.gameObject.activeInHierarchy).FirstOrDefault();
    }

    internal static void BindAbout(GameObject go)
    {
        about = go;
        ApplySettings();
    }

    internal static void BindSetting(GameObject go)
    {
        setting = go;
        ApplySettings();
    }

    static void ApplySettings()
    {
        if (setting)
            setting.SetActive(PluginManagerSettings.Button == 1);
        // User's scroll component owns the fixed footer and reapplies its layout in LateUpdate.
        var scroll = about ? about.GetComponentInParent<LegacyUserSettingsScroll>() : null;
        if (scroll)
            scroll.RefreshLayout();
    }

    void Update()
    {
        if (Time.unscaledTime < next)
            return;
        next = Time.unscaledTime + .25f;
        ApplySettings();
        var root = FindRoot();
        if (!root)
            return;
        var bottom = root.Find("main_menu/Bottom");
        if (!bottom)
            return;
        var source = bottom.Find("Settings");
        var currentMap = bottom.Find("Map");
        if (!source || !currentMap)
            return;
        if (map != currentMap)
        {
            map = currentMap;
            mapPosition = map.localPosition;
            clone = null;
        }

        bool enabled = PluginManagerSettings.Button == 0;
        if (enabled && !clone)
        {
            var existing = bottom.Find("PluginManager");
            if (existing)
                clone = existing;
            else
            {
                var holder = new GameObject("PluginManagerCloneHolder");
                holder.SetActive(false);
                var go = Instantiate(source.gameObject, holder.transform, false);
                go.SetActive(false);
                go.name = "PluginManager";
                go.AddComponent<PluginManagerMenuMarker>();
                var group = go.GetComponent<MenuButtonGroup>();
                if (group)
                {
                    group.content = null;
                    group.manualGroup = null;
                    group.SwithEvent = null;
                }

                var action = go.GetComponent<MenuButtonEvent>();
                if (action)
                {
                    action.OnClickEvent = new UnityEvent();
                    action.OnClickEvent.AddListener(LegacyPluginManager.ShowFromMainMenu);
                    action.CallBackEvent = null;
                }

                go.transform.SetParent(bottom, false);
                clone = go.transform;
                go.transform.localPosition = source.localPosition + new Vector3(-140, 0, 0);
                var icon = go.transform.Find("Image");
                var image = icon ? icon.GetComponent<Image>() : go.GetComponentInChildren<Image>(true);
                var texture = PluginManagerIcons.Get("MenuStart_PluginManager");
                if (image && texture)
                {
                    image.sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                }

                foreach (var mb in go.GetComponents<MenuButton>())
                {
                    var parent = bottom.GetComponentsInParent<MenuGroup>(true).FirstOrDefault();
                    if (parent && !parent.buttons.Contains(mb))
                        parent.buttons.Add(mb);
                }

                Destroy(holder);
            }
        }

        map.localPosition = mapPosition + (enabled ? new Vector3(-140, 0, 0) : Vector3.zero);
        if (clone)
            clone.gameObject.SetActive(enabled);
    }

    void OnDestroy()
    {
        if (map)
            map.localPosition = mapPosition;
        if (clone)
            Destroy(clone.gameObject);
    }
}
