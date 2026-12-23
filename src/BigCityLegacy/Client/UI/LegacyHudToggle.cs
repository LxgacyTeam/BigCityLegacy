using System;
using System.Collections.Generic;
using UnityEngine;

internal static class LegacyHudToggle
{
    private const string ImgPath = "Data/Canvas/img";
    internal static readonly HashSet<string> ExcludedChildren = new HashSet<string>(StringComparer.Ordinal)
    {
        "GamePhoneUI(Clone)",
        LegacyQuickMap.ObjectName
    };

    private static readonly HashSet<string> HiddenOnMap = new HashSet<string>(StringComparer.Ordinal)
    {
        "MiniMap(Clone)",
        "WeaponeTool(Clone)"
    };

    private static readonly List<GameObject> suppressed = new List<GameObject>();
    private static GameObject canvasImage;
    private static float nextSweep;
    internal static bool IsHidden { get; private set; }
    internal static bool ToggledByMenuEsc;

    internal static void Toggle()
    {
        IsHidden = !IsHidden;
        Refresh();
    }

    internal static void Tick()
    {
        if (!IsHidden && !LegacyQuickMap.Visible && suppressed.Count == 0) return;
        if (Time.unscaledTime >= nextSweep) Refresh();
    }

    internal static void Refresh()
    {
        nextSweep = Time.unscaledTime + .25f;
        for (int i = suppressed.Count - 1; i >= 0; i--)
        {
            var child = suppressed[i];
            if (child && ShouldHide(child)) continue;
            suppressed.RemoveAt(i);
            if (child) child.SetActive(true);
        }

        if (!IsHidden && !LegacyQuickMap.Visible) return;
        if (!canvasImage) canvasImage = GameObject.Find(ImgPath);
        if (!canvasImage) return;
        var parent = canvasImage.transform;
        for (int i = 0; i < parent.childCount; i++)
        {
            var child = parent.GetChild(i).gameObject;
            if (!child.activeSelf || !ShouldHide(child)) continue;
            if (!suppressed.Contains(child)) suppressed.Add(child);
            child.SetActive(false);
        }
    }

    private static bool ShouldHide(GameObject child) =>
        (IsHidden && !ExcludedChildren.Contains(child.name)) ||
        (LegacyQuickMap.Visible && HiddenOnMap.Contains(child.name));
}
