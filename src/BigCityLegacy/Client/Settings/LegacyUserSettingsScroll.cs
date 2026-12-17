using System.Linq;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class LegacyUserSettingsScroll : MonoBehaviour
{
    private const float ValueRightInset = 36f;
    private MenuGroup group;
    private MenuSroll_Area area;
    private RectTransform viewport;
    private RectTransform content;
    private MenuButton about, pluginManager, restoreDefaults, gamepadSettings;
    private readonly List<MenuButton> rows = new List<MenuButton>();
    private Canvas canvas;
    internal static void Ensure(MenuGroup group)
    {
        if (!group || !System.Array.Exists(new[]{"User","Render","Sound","Keyboard","JoyStick","JoyGroup","TODO"},n=>string.Equals(n,group.name,StringComparison.OrdinalIgnoreCase)))
            return;
        if(group.name=="JoyStick" && group.GetComponentsInChildren<MenuGroup>(true).Any(g=>g!=group&&g.name=="JoyGroup"))return;
        var scroll = group.GetComponent<LegacyUserSettingsScroll>();
        if (!scroll)
            scroll = group.gameObject.AddComponent<LegacyUserSettingsScroll>();
        scroll.group = group;
        if (!scroll.area)
            scroll.Initialize();
    }

    private void Initialize()
    {
        var parent = group.transform.parent;
        Transform source=null;
        for(var ancestor=parent;ancestor&&!source;ancestor=ancestor.parent)source=ancestor.Find("Render/items");
        var template = source ? source.GetComponent<MenuSroll_Area>() : null;
        if (!template || !template.bar || !template.scroll_root)
            return;
        area=group.GetComponentInChildren<MenuSroll_Area>(true);
        GameObject clone;
        if(area) {clone=area.gameObject;viewport=clone.GetComponent<RectTransform>();content=area.scroll_root;}
        else {
            clone=Instantiate(template.gameObject);clone.SetActive(false);clone.name="BigCityLegacySettingsScroll";clone.transform.SetParent(group.transform,false);
            area=clone.GetComponent<MenuSroll_Area>();viewport=clone.GetComponent<RectTransform>();content=area.scroll_root;
            foreach(var copiedGroup in clone.GetComponentsInChildren<MenuGroup>(true))DestroyImmediate(copiedGroup);
            for(int i=content.childCount-1;i>=0;i--)DestroyImmediate(content.GetChild(i).gameObject);
        }
        if(group.name=="Keyboard"||group.name=="JoyGroup")content.name=group.name;
        viewport.anchorMin = viewport.anchorMax = new Vector2(0f, 1f);
        viewport.pivot = new Vector2(0f, 1f);
        viewport.anchoredPosition = Vector2.zero;
        content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;
        viewport.localScale = content.localScale = Vector3.one;
        area.isHorizontal = false;
        area.resizeBar = false;
        area.scrollAlpha_100 = 0f;
        canvas = GetComponentInParent<Canvas>();
        RefreshRows();
        LayoutRows();
        clone.SetActive(true);
    }

    private RectTransform information;
    private float managedHeight;
    internal bool Owns(MenuSroll_Area value)=>area==value;
    internal void ApplyMetrics() { if(area&&viewport&&content){area.cur_max_size=managedHeight;area.area_size=viewport.rect.height;content.sizeDelta=new Vector2(viewport.rect.width,managedHeight);} }
    private static bool Quality(Transform node,Transform root) {for(var p=node;p&&p!=root;p=p.parent)if(p.name=="QualityPanel")return true;return false;}
    private readonly Dictionary<int,float> order=new Dictionary<int,float>();
    private readonly Dictionary<int,int> stockSequence = new Dictionary<int,int>();
    private static int Rank(string sort)=>sort=="top"?0:sort=="bottom"?2:1;
    private float rowsOrder(MenuButton b)=>order.TryGetValue(b.GetInstanceID(),out var value)?value:0;
    private void RefreshRows()
    {

        rows.RemoveAll(row => !row);
        if (group.name == "JoyGroup" && !gamepadSettings && group.transform.parent)
        {
            var setup = group.transform.parent.Find("Setup");
            if (setup) gamepadSettings = setup.GetComponent<MenuButton>();
            if (gamepadSettings) PinFooter(gamepadSettings, false);
        }
        if(group.name=="TODO"&&!information)
            information=group.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t=>t.name=="Information"||t.name.StartsWith("Information (",StringComparison.Ordinal));
        if(information&&information.parent!=content)information.SetParent(content,false);
        foreach (var button in group.GetComponentsInChildren<MenuButton>(true))
        {
            if (Quality(button.transform,group.transform))continue;
            if (button.GetComponentsInParent<MenuGroup>(true).FirstOrDefault() != group)
                continue;
            if (button.transform.parent && button.transform.parent.GetComponentInParent<MenuButton>())
                continue;
            if (LegacySettingsMenuHelper.IsStockFooter(button))
            {
                if (button.name == "Setup") gamepadSettings = button;
                else restoreDefaults = button;
                PinFooter(button, true);
                continue;
            }
            if (button.name == "BigCityLegacySetting_user.about" || button.name == "BigCityLegacySetting_user.plugin_manager")
            {
                if (button.name == "BigCityLegacySetting_user.about")
                    about = button;
                else
                    pluginManager = button;
                rows.Remove(button);
                button.isStaickPos = true;
                if (button.transform.parent != group.transform)
                    button.transform.SetParent(group.transform, false);
                foreach (var press in button.GetComponentsInChildren<MenuPress>(true))
                    press.maskArea = null;
                continue;
            }

            if (!button.gameObject.activeSelf && !rows.Contains(button))
                continue;
            if (rows.Contains(button))
                continue;
            order[button.GetInstanceID()]=-((RectTransform)button.transform).anchoredPosition.y*10000+((RectTransform)button.transform).anchoredPosition.x;
            stockSequence[button.GetInstanceID()] = stockSequence.Count;
            rows.Add(button);

        }

        sorting.Clear();
        foreach (var row in rows)
        {
            var metadata = row.GetComponent<LegacySettingsLayoutMetadata>();
            if (metadata)
                sorting[row.GetInstanceID()] = new RowSorting {
                    Sort = metadata.Item.Sort, Internal = metadata.Item.InternalRegistration,
                    BeforeStock = metadata.Item.BeforeStock,
                    Order = metadata.Item.RegistrationOrder > 0 ? metadata.Item.RegistrationOrder : metadata.Sequence
                };
            else if (LegacySettingsMenuHelper.TryGetStockSorting(group, row.name, out var sort, out var internalRegistration, out var registrationOrder))
                sorting[row.GetInstanceID()] = new RowSorting { Sort = sort, Internal = internalRegistration, Order = registrationOrder };
            else
                sorting[row.GetInstanceID()] = new RowSorting { UntouchedStock = true };
        }
        rows.Sort(CompareRows);
        var mask = viewport.GetComponent<MenuMaskArea>();
        foreach (var row in rows)
        {
            row.isStaickPos = true;
            if (row.transform.parent != content)
                row.transform.SetParent(content, false);
            foreach (var press in row.GetComponentsInChildren<MenuPress>(true))
                press.maskArea = mask;
        }
    }

    private void LayoutRows()
    {
        var rect = (RectTransform)group.transform;
        var width = Mathf.Max(100f, rect.rect.width);
        var height = Mathf.Max(100f, rect.rect.height);
        if (pluginManager)
            pluginManager.gameObject.SetActive(PluginManagerSettings.Button == 1);
        var footers = new List<MenuButton>();
        foreach (var button in new[] { pluginManager, about, gamepadSettings, restoreDefaults })
            if (button && button.gameObject.activeSelf) footers.Add(button);
        float footerHeight = 40f;
        foreach (var button in footers) footerHeight = Mathf.Max(footerHeight, ((RectTransform)button.transform).rect.height);
        float reserved = footers.Count > 0 ? footerHeight + 20f : 0f;
        float buttonWidth = footers.Count > 0 ? (width - 8f * (footers.Count - 1)) / footers.Count : width;
        for (int i = 0; i < footers.Count; i++)
            LayoutFooterButton(footers[i], i * (buttonWidth + 8f), buttonWidth, footerHeight, rect);
        viewport.sizeDelta = new Vector2(width, Mathf.Max(80f, height - reserved));
        var bar = (RectTransform)area.bar.transform;
        bar.anchorMin = bar.anchorMax = new Vector2(1f, 1f);
        bar.pivot = new Vector2(1f, 1f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(Mathf.Max(12f, bar.sizeDelta.x), viewport.sizeDelta.y);
        var y = 0f; float x=0,rowHeight=0,manualBottom=0;
        float available=width-bar.sizeDelta.x-8;
        bool halfDefault=group.name=="Keyboard"||group.name=="JoyStick"||group.name=="JoyGroup";
        if(information&&information.gameObject.activeSelf)
        {
            information.anchorMin=information.anchorMax=new Vector2(0,1);information.pivot=new Vector2(0,1);
            information.anchoredPosition=Vector2.zero;
            float scale=Mathf.Max(.001f,Mathf.Abs(information.localScale.x));information.sizeDelta=new Vector2(available/scale,information.sizeDelta.y);
            float bottom=0;var corners=new Vector3[4];
            foreach(var text in information.GetComponentsInChildren<Text>(true))
            {
                if(!text.gameObject.activeSelf)continue;
                var tr=text.rectTransform;
                tr.anchorMin=new Vector2(0,tr.anchorMin.y);tr.anchorMax=new Vector2(1,tr.anchorMax.y);
                tr.offsetMin=new Vector2(16/scale,tr.offsetMin.y);tr.offsetMax=new Vector2(-16/scale,tr.offsetMax.y);
                tr.GetWorldCorners(corners);foreach(var corner in corners)bottom=Mathf.Max(bottom,-content.InverseTransformPoint(corner).y);
            }
            y=(bottom>0?bottom:Mathf.Abs(information.rect.height*information.localScale.y))+12;
        }
        foreach (var row in rows)
        {
            var rowRect = (RectTransform)row.transform;
            rowRect.localScale = Vector3.one;
            row.customIntersectionRect=rowRect;
            rowRect.anchorMin = rowRect.anchorMax = new Vector2(0f, 1f);
            rowRect.pivot = new Vector2(0f, 1f);
            var meta=row.GetComponent<LegacySettingsLayoutMetadata>();var item=meta?meta.Item:null;
            string widthMode=item?.Width;float? forcedWidth=item?.ForceWidth;
            Vector2? forcedPosition = item?.ForcePosition; string sort = null;
            if(item==null)LegacySettingsMenuHelper.StockLayout(group,row.name,ref widthMode,ref forcedWidth,ref sort,ref forcedPosition);
            float w=forcedWidth ?? ((widthMode=="half"||widthMode==null&&halfDefault)?available*.5f:available);
            if(!row.gameObject.activeSelf)continue;
            if(forcedPosition.HasValue)
            {
                rowRect.anchoredPosition=forcedPosition.Value;rowRect.sizeDelta=new Vector2(w,rowRect.sizeDelta.y);
                manualBottom=Mathf.Max(manualBottom,-forcedPosition.Value.y+rowRect.rect.height);
                LayoutValue(row,w);LayoutSlider(row,w);continue;
            }
            if(x+w>available+.1f&&x>0){y+=rowHeight+5;x=0;rowHeight=0;}
            rowRect.sizeDelta = new Vector2(w, rowRect.sizeDelta.y);
            rowRect.anchoredPosition = new Vector2(x,-y);
            x+=w;rowHeight=Mathf.Max(rowHeight,Mathf.Max(36,rowRect.rect.height));
            LayoutValue(row, rowRect.rect.width);
            LayoutSlider(row, rowRect.rect.width);

        }

        managedHeight = Mathf.Max(manualBottom, y+rowHeight);
        area.cur_max_size = managedHeight;
        area.area_size = viewport.sizeDelta.y;
        content.sizeDelta = new Vector2(width, area.cur_max_size);
        if (area.cur_max_size <= area.area_size)
            area.scrollAlpha_100 = 0f;
    }

    internal void RefreshLayout()
    {
        if (!area)
            return;
        RefreshRows();
        LayoutRows();
    }

    private void PinFooter(MenuButton button, bool moveToGroup)
    {
        rows.Remove(button);
        button.isStaickPos = true;
        if (moveToGroup && button.transform.parent != group.transform) button.transform.SetParent(group.transform, false);
        foreach (var press in button.GetComponentsInChildren<MenuPress>(true)) press.maskArea = null;
    }

    private struct RowSorting
    {
        internal bool UntouchedStock, Internal, BeforeStock;
        internal string Sort;
        internal long Order;
    }
    private readonly Dictionary<int, RowSorting> sorting = new Dictionary<int, RowSorting>();

    private int CompareRows(MenuButton a, MenuButton b)
    {
        var ak = sorting[a.GetInstanceID()];
        var bk = sorting[b.GetInstanceID()];
        if (ak.BeforeStock != bk.BeforeStock) return ak.BeforeStock ? -1 : 1;
        if (ak.UntouchedStock != bk.UntouchedStock) return ak.UntouchedStock ? -1 : 1;
        if (ak.UntouchedStock)
        {
            int nativeOrder = rowsOrder(a).CompareTo(rowsOrder(b));
            if (nativeOrder != 0) return nativeOrder;
        }
        else
        {
            int rank = Rank(ak.Sort).CompareTo(Rank(bk.Sort));
            if (rank != 0) return rank;
            if (ak.Internal != bk.Internal) return ak.Internal ? -1 : 1;
            int declarationOrder = ak.Order.CompareTo(bk.Order);
            if (declarationOrder != 0) return declarationOrder;
        }
        return stockSequence[a.GetInstanceID()].CompareTo(stockSequence[b.GetInstanceID()]);
    }

    private static void LayoutFooterButton(MenuButton button, float x, float width, float height, RectTransform layoutRoot)
    {
        var footer = (RectTransform)button.transform;
        footer.anchorMin = footer.anchorMax = footer.pivot = Vector2.zero;
        // Gamepad Setup stays under JoyStick so its native navigation group is unchanged.
        var parent = (RectTransform)footer.parent;
        var target = layoutRoot.TransformPoint(new Vector3(layoutRoot.rect.xMin + x, layoutRoot.rect.yMin + 8f, 0f));
        var local = parent.InverseTransformPoint(target);
        footer.anchoredPosition = new Vector2(local.x - parent.rect.xMin, local.y - parent.rect.yMin);
        footer.sizeDelta = new Vector2(width, height);
        footer.localScale = Vector3.one;
        button.customIntersectionRect = footer;
        foreach (var text in button.GetComponentsInChildren<Text>(true))
        {
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.offsetMin = new Vector2(8f, 0f);
            rect.offsetMax = new Vector2(-8f, 0f);
            text.alignment = TextAnchor.MiddleCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(18, text.fontSize);
            text.resizeTextMaxSize = text.fontSize;
        }
    }

    private static void LayoutValue(MenuButton row, float width)
    {
        var choice = row as MenuSettingText;
        var boolean = row as MenuSettingBool;
        var slider = row as MenuSettingSlider;
        var key = row as MenuSettingBut;
        var text = choice && choice.value ? choice.value.ui : boolean && boolean.value ? boolean.value.ui : slider ? slider.value : key && key.value ? key.value.ui : null;
        if (!text)
            return;
        var slot = Mathf.Min(width * 0.43f, Mathf.Max(68f, text.preferredWidth + 8f));
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-ValueRightInset, 0f);
        rect.sizeDelta = new Vector2(slot, Mathf.Max(30f, rect.sizeDelta.y));
        text.alignment = TextAnchor.MiddleRight;
        if (!choice)
            return;
        LayoutArrow(choice.R, 6f);
        LayoutArrow(choice.L, ValueRightInset + slot + 6f);
    }

    private static void LayoutArrow(Text text, float inset)
    {
        if (!text)
            return;
        var rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-inset, 0f);
        rect.sizeDelta = new Vector2(22f, Mathf.Max(30f, rect.sizeDelta.y));
    }

    private static void LayoutSlider(MenuButton row, float width)
    {
        var slider = row as MenuSettingSlider;
        if (!slider || !slider.text || !slider.value)
            return;
        var track = slider.transform.Find("SliderRoot") as RectTransform;
        if (!track)
            return;
        const float nativeTrackWidth = 273.3f;
        var trackWidth = Mathf.Min(nativeTrackWidth, width * .32f);
        var valueWidth = Mathf.Min(Mathf.Max(68f, slider.value.preferredWidth + 8f), width * .3f);
        float right = ValueRightInset + valueWidth + 12f;
        var labelWidth = Mathf.Max(0f, width - right - trackWidth - 20f);
        var label = slider.text.rectTransform;
        label.anchorMin = label.anchorMax = new Vector2(0f, 0.5f);
        label.pivot = new Vector2(0f, 0.5f);
        label.anchoredPosition = new Vector2(8f, 0f);
        label.sizeDelta = new Vector2(labelWidth, ((RectTransform)row.transform).rect.height);
        slider.text.resizeTextForBestFit = true;
        slider.text.resizeTextMinSize = Mathf.Min(18, slider.text.fontSize);
        slider.text.resizeTextMaxSize = slider.text.fontSize;
        var value = slider.value.rectTransform;
        value.anchorMin = value.anchorMax = new Vector2(1f, 0.5f);
        value.pivot = new Vector2(1f, 0.5f);
        value.anchoredPosition = new Vector2(-ValueRightInset, 0f);
        value.sizeDelta = new Vector2(valueWidth, value.sizeDelta.y);
        track.anchorMin = track.anchorMax = new Vector2(1f, 0.5f);
        track.pivot = new Vector2(1f, 0.5f);
        track.anchoredPosition = new Vector2(-right, 0f);
        track.sizeDelta = new Vector2(trackWidth, track.sizeDelta.y);
        if(track.childCount>0&&track.GetChild(0) is RectTransform fill)
            fill.sizeDelta=new Vector2(track.rect.width*Mathf.Clamp01(slider.GetAlpha()),fill.sizeDelta.y);
    }

    private void LateUpdate()
    {
        if (!area)
            return;
        RefreshRows();
        LayoutRows();
        var overflow = area.cur_max_size - area.area_size;
        if (overflow <= 0f)
            return;
        var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (RectTransformUtility.RectangleContainsScreenPoint(viewport, Input.mousePosition, camera))
            area.scrollAlpha_100 = Mathf.Clamp(area.scrollAlpha_100 - Input.mouseScrollDelta.y * 55f / overflow * 100f, 0f, 100f);
        if (!Cursor.visible || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.DownArrow))
        {
            var focus = GetComponentInParent<MenuFocusManager>();
            var active = focus ? focus.curActive : null;
            if (active && rows.Contains(active))
            {
                var row = (RectTransform)active.transform;
                var offset = overflow * Mathf.Clamp01(area.scrollAlpha_100 / 100f);
                var top = -row.anchoredPosition.y;
                if (top < offset)
                    area.scrollAlpha_100 = top / overflow * 100f;
                else if (top + row.rect.height > offset + area.area_size)
                    area.scrollAlpha_100 = (top + row.rect.height - area.area_size) / overflow * 100f;
            }
        }

        area.scrollAlpha_100 = Mathf.Clamp(area.scrollAlpha_100, 0f, 100f);
        content.anchoredPosition = new Vector2(0f, overflow * area.scrollAlpha_100 / 100f);
    }
}
