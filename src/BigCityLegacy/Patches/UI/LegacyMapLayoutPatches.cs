using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

[HarmonyPatch]
internal static class LegacyMapLayoutPatches
{
    internal const string SideKey = "BCL.Minimap.Side";
    internal const string SizeKey = "BCL.Minimap.Size";
    private static readonly ConditionalWeakTable<RectTransform, HudPlacement> placements =
        new ConditionalWeakTable<RectTransform, HudPlacement>();
    private static readonly Vector3[] corners = new Vector3[4];

    internal static int VisibilityIndex => SettingsValues.User.ShowGui.isVisibleGui ? (OnLeft ? 2 : 1) : 0;
    private static bool OnLeft => PlayerPrefs.GetInt(SideKey, 0) == 1;
    private static bool Small => PlayerPrefs.GetInt(SizeKey, 0) == 1;

    internal static void SetVisibility(int index)
    {
        if (index != 0) PlayerPrefs.SetInt(SideKey, index == 2 ? 1 : 0);
        var settings = SettingsValues.me;
        if (settings?.user?.showGui != null)
        {
            settings.user.showGui.SetValue(index == 0 ? "false" : "true");
            settings.Save();
        }
        PlayerPrefs.Save();
    }

    private sealed class HudPlacement
    {
        internal Vector3 StockScale, AppliedScale, StockPosition, AppliedPosition;
        internal bool Applied;
    }

    [HarmonyPatch(typeof(EscMapRender), "SetStartPress"), HarmonyPrefix]
    private static bool BlockDragOverBack(EscMapRender __instance, Vector2 mousePosition)
        => !LegacyQuickMap.BlocksMapPress(__instance, mousePosition);

    [HarmonyPatch(typeof(MiniMap_Render), "UpdateRtSize"), HarmonyPrefix]
    private static void FitMap(MiniMap_Render __instance, ref bool forceUpdate)
    {
        if (LegacyQuickMap.FitRenderer(__instance)) forceUpdate = true;
    }

    [HarmonyPatch(typeof(MiniMap_Render), "UpIcons"), HarmonyPrefix]
    private static void AttachMenuIcons(MiniMap_Render __instance)
    {
        if (__instance.isMiniMap || !__instance.PlayerImg) return;
        var layer = __instance.PlayerImg.transform.parent;
        // The native icon registry shares one Image per icon between full-screen maps.
        foreach (var icon in MiniMap_Icon.arr)
        {
            if (!icon || !icon.menuImg || icon.menuImg.transform.parent == layer) continue;
            var rect = icon.menuImg.rectTransform;
            rect.SetParent(layer, false);
            rect.anchoredPosition = new Vector2(-10000, -10000);
        }
    }

    [HarmonyPatch(typeof(MiniMap_Render), "SetImgPos"), HarmonyPrefix]
    private static bool ProjectQuickMapIcon(MiniMap_Render __instance, Image img, Vector3 usePos)
    {
        if (!LegacyQuickMap.Owns(__instance)) return true;
        Vector3 viewport = __instance.useCamera.WorldToViewportPoint(usePos);
        Vector2 size = __instance.rawImage.rectTransform.rect.size;
        var rect = img.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.anchoredPosition3D = new Vector3(viewport.x * size.x, viewport.y * size.y, .005f);
        rect.localRotation = Quaternion.identity;
        return false;
    }

    [HarmonyPatch(typeof(MiniMap), "LateUpdate"), HarmonyPrefix]
    private static void RestoreMiniMap(MiniMap __instance) => RestorePlacement(__instance.root);

    [HarmonyPatch(typeof(MiniMap), "LateUpdate"), HarmonyPostfix]
    private static void PlaceMiniMap(MiniMap __instance)
    {
        if (!__instance.render || !__instance.render.rawImage) return;
        PlaceHud(__instance.root, __instance.render.rawImage.rectTransform, __instance.imgRoot, bottom: true);
    }

    [HarmonyPatch(typeof(WeaponeUI_Tool), "Update"), HarmonyPrefix]
    private static void PlaceWeaponBar(WeaponeUI_Tool __instance)
    {
        if (!__instance.root || !__instance.mainItem || !GameUI.me) return;
        var root = __instance.root.transform as RectTransform;
        RestorePlacement(root);
        PlaceHud(root, __instance.mainItem.transform as RectTransform, GameUI.me.rectUI, bottom: false);
        PlaceWeaponItems(__instance);
    }

    [HarmonyPatch(typeof(WeaponeUI_Tool), "AddItem"), HarmonyPostfix]
    private static void PlaceNewWeaponItem(WeaponeUI_Tool __instance) => PlaceWeaponItems(__instance);

    private static void PlaceWeaponItems(WeaponeUI_Tool tool)
    {
        bool left = !hVR.isVrNoVirtualScreen && OnLeft;
        for (int i = 0; i < tool.items.Count; i++)
        {
            var item = tool.items[i];
            if (!item || !(item.transform is RectTransform rect)) continue;
            Vector2 position = rect.anchoredPosition;
            position.x = (left ? 1 : -1) * Mathf.Abs(position.x);
            rect.anchoredPosition = position;
        }
    }

    private static void RestorePlacement(RectTransform root)
    {
        if (!root || !placements.TryGetValue(root, out var layout) || !layout.Applied) return;
        // RectTransformSize can update native scale on a resolution change between frames.
        if (root.localScale == layout.AppliedScale) root.localScale = layout.StockScale;
        if (root.localPosition == layout.AppliedPosition) root.localPosition = layout.StockPosition;
        layout.Applied = false;
    }

    private static void PlaceHud(RectTransform root, RectTransform image, RectTransform display, bool bottom)
    {
        if (hVR.isVrNoVirtualScreen || !root || !root.parent || !image || !display) return;
        bool left = OnLeft, small = Small;
        if (bottom && !left && !small) return;

        var layout = placements.GetValue(root, _ => new HudPlacement());
        layout.StockScale = root.localScale;
        layout.StockPosition = root.localPosition;
        int rightCorner = bottom ? 3 : 2;
        int leftCorner = bottom ? 0 : 1;
        image.GetWorldCorners(corners);
        Vector3 desired = display.InverseTransformPoint(corners[rightCorner]);
        if (!bottom)
        {
            desired.x = display.rect.xMax - 43f;
            desired.y = display.rect.yMax - 13f;
        }
        if (small) root.localScale *= .75f;
        if (left) desired.x = display.rect.xMin + display.rect.xMax - desired.x;
        if (small)
        {
            desired.x += left ? -30f : 30f;
            if (bottom) desired.y -= 35f;
        }

        image.GetWorldCorners(corners);
        Vector3 current = display.InverseTransformPoint(corners[left ? leftCorner : rightCorner]);
        root.localPosition += root.parent.InverseTransformVector(display.TransformVector(desired - current));
        layout.AppliedScale = root.localScale;
        layout.AppliedPosition = root.localPosition;
        layout.Applied = true;
    }
}
