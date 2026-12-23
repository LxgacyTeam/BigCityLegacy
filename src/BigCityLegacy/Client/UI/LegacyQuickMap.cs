using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

internal static class LegacyQuickMap
{
    internal const string ObjectName = "BCL Gameplay Map";
    private const int CursorId = -194881;
    private const float ReferenceMapHeight = 1177f;
    private static RectTransform root, back;
    private static Canvas screenCanvas;
    private static MiniMap_Render renderer;
    private static EscMapRender controls;
    private static bool pressed, wasVisible, backPressed;
    private static float started;
    internal static bool Visible => root && root.gameObject.activeInHierarchy;

    internal static void Press()
    {
        if (!LegacyHelpers.IsGameplayRunning || MenuEsc.me || hVR.isVrNoVirtualScreen) return;
        wasVisible = Visible;
        pressed = true;
        started = Time.realtimeSinceStartup;
        if (!Visible) Show();
    }

    internal static void Tick()
    {
        if (Visible && (!LegacyHelpers.IsGameplayRunning || MenuEsc.me)) Close();
        if (Visible && backPressed && !Input.GetMouseButton(0) && Input.touchCount == 0) Close();
        if (pressed && !LegacyNativeUI.IsHeld("map"))
        {
            pressed = false;
            if (!KeepOpen(wasVisible, Time.realtimeSinceStartup - started)) Close();
        }
        if (!Visible) LegacyApiCursor.Set(CursorId, false);
    }

    internal static bool KeepOpen(bool wasOpen, float duration) => !wasOpen && duration < .3f;

    private static void Show()
    {
        if (!root && !Build()) return;
        FitRenderer(renderer);
        EscMapRender.isNeedUpZoomAtPlayer = true;
        root.gameObject.SetActive(true);
        LegacyApiCursor.Set(CursorId, true);
        LegacyHudToggle.Refresh();
    }

    private static bool Build()
    {
        // The prefab has no allocated camera target or already-created map icons.
        var prefab = Nuligine.me?.ui?.menuEsc;
        var source = prefab ? prefab.transform.Find("Root") : null;
        var mapSource = source ? source.Find("Map") : null;
        var blurSource = source ? source.Find("Back ground BLUR/BLUR") : null;
        var backSource = source ? source.Find("top/BackButtonSeparate") : null;
        if (!mapSource || !backSource || !backSource.GetComponent<MenuButtonEvent>() ||
            !GameUI.me || !mapSource.GetComponent<EscMapRender>() ||
            !mapSource.GetComponentInChildren<MiniMap_Render>(true)) return false;

        screenCanvas = GameUI.me.rectUI.GetComponentInParent<Canvas>()?.rootCanvas;
        if (!screenCanvas) return false;
        var overlay = new GameObject(ObjectName, typeof(RectTransform));
        overlay.SetActive(false);
        root = (RectTransform)overlay.transform;
        root.SetParent(screenCanvas.transform, false);
        Stretch(root);
        var canvas = overlay.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 20000;
        overlay.AddComponent<GraphicRaycaster>();
        overlay.AddComponent<MenuFocusManager>();
        overlay.AddComponent<MenuGroup>();

        if (blurSource)
        {
            var blur = Object.Instantiate(blurSource.gameObject, root, false);
            var rect = (RectTransform)blur.transform;
            Stretch(rect);
            rect.offsetMin = -Vector2.one * 2f;
            rect.offsetMax = Vector2.one * 2f;
            blur.SetActive(true);
        }

        var map = Object.Instantiate(mapSource.gameObject, root, false);
        Stretch((RectTransform)map.transform);
        map.AddComponent<RectMask2D>();
        map.SetActive(true);
        controls = map.GetComponent<EscMapRender>();
        controls.isNeedUpdateRtAcpect = false;
        renderer = map.GetComponentInChildren<MiniMap_Render>(true);

        var button = Object.Instantiate(backSource.gameObject, root, false);
        back = (RectTransform)button.transform;
        back.anchorMin = back.anchorMax = back.pivot = new Vector2(0, 1);
        back.anchoredPosition3D = Vector3.zero;
        back.localRotation = Quaternion.identity;
        var close = button.GetComponent<MenuButtonEvent>();
        var style = close.style;
        Object.DestroyImmediate(close);
        close = button.AddComponent<MenuButtonEvent>();
        close.style = style;
        close.isSkipSaves = true;
        close.isStaickPos = true;
        close.customIntersectionRect = back;
        close.OnClickEvent = new UnityEvent();
        close.OnClickEvent.AddListener(Close);
        controls.ingorePastUserPoint = null;
        button.SetActive(true);
        return true;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition3D = Vector3.zero;
        rect.sizeDelta = Vector2.zero;
    }

    internal static bool Owns(MiniMap_Render map) => root && map == renderer;
    internal static bool BlocksMapPress(EscMapRender map, Vector2 point)
    {
        if (!Visible || map != controls) return false;
        // The overlay is screen-aligned, while native menu hit tests depend on MenuEsc.
        var eventCamera = screenCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : screenCanvas.worldCamera;
        if (!RectTransformUtility.RectangleContainsScreenPoint(back, point, eventCamera)) return false;
        backPressed = true;
        return true;
    }

    internal static bool FitRenderer(MiniMap_Render map)
    {
        if (!Owns(map)) return false;
        var rect = (RectTransform)map.transform;
        var size = root.rect.size;
        if (size.x < 1f || size.y < 1f) return false;
        float buttonScale = size.y / ReferenceMapHeight;
        back.localScale = new Vector3(buttonScale, buttonScale, 1f);
        if (rect.sizeDelta == size && rect.anchorMin == new Vector2(.5f, .5f)) return false;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition3D = Vector3.zero;
        rect.sizeDelta = size;
        return true;
    }

    internal static void Close()
    {
        pressed = false;
        backPressed = false;
        if (root) root.gameObject.SetActive(false);
        LegacyApiCursor.Set(CursorId, false);
        LegacyHudToggle.Refresh();
    }
}
