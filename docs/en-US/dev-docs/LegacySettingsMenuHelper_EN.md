[Русский](../../ru-RU/dev-docs/LegacySettingsMenuHelper_RU.md) | [English](../../en-US/dev-docs/LegacySettingsMenuHelper_EN.md) | [中文](../../zh-CN/dev-docs/LegacySettingsMenuHelper_ZH.md)

# LegacySettingsMenuHelper

This static API adds buttons, toggles, sliders, and choices to game settings. Types use the global namespace. Register/remove entries on the Unity thread. Use RegisterButton, RegisterToggle, RegisterSlider, and RegisterTextChoice directly; each accepts all layout parameters.

## Common parameters

| Parameter | Default | Description |
|---|---|---|
| id | required | Globally unique ID; prefix with your plugin GUID. |
| group | required | User, Render, Sound, Keyboard, JoyStick, TODO |
| label | required | string or LegacyLocalizedText; localized labels follow language changes. |
| sort | "middle" | top / middle / bottom |
| width | null | full / half; defaults to half in Keyboard/JoyStick and full elsewhere. |
| forcePosition | null | Vector2? from the content top-left; removes the row from automatic flow. |
| forceWidth | null | Positive finite Canvas width; overrides width. |
| position | legacy | The legacy Vector2 is ignored; use forcePosition for manual placement. |

Native rows without overrides keep their original order before managed entries. Registered rows and native rows with a matching override share top → middle → bottom sorting. Within the same sort rank, internal LegacyCustomSettings registrations precede external registrations; declaration order of the registration or first active override breaks remaining ties. An unspecified override sort uses middle or the value supplied by another active rule. Entries fill rows left-to-right and wrap; two half entries share a row. Manual positions do not reserve automatic-flow space; avoid overlaps yourself.

## Entry registration

Each method returns the registered LegacySettingsMenuItem; you do not need to construct one. Every form also accepts LegacyLocalizedText in place of string label. Original binary signatures remain available.

### `RegisterButton`

A button invokes action; it has no persisted value.

```csharp
LegacySettingsMenuItem RegisterButton(string id, string group, string label, Action action,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
LegacySettingsMenuItem RegisterButton(string id, string group, Vector2 position, string label, Action action,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
```

```csharp
LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.open", "User", "Open panel", OpenPanel,
    sort: "bottom", width: "half");
```

### `RegisterToggle`

A toggle reads/writes bool through its binding.

```csharp
LegacySettingsMenuItem RegisterToggle(string id, string group, string label, LegacyBoolSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
LegacySettingsMenuItem RegisterToggle(string id, string group, Vector2 position, string label, LegacyBoolSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
```

```csharp
LegacySettingsMenuHelper.RegisterToggle(
    "com.example.sample.hints", "User", "Hints",
    LegacyBoolSettingBinding.PlayerPrefs("Sample.Hints", true),
    sort: "top", width: "half");
```

### `RegisterSlider`

A slider uses its binding range and formatting.

```csharp
LegacySettingsMenuItem RegisterSlider(string id, string group, string label, LegacyFloatSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
LegacySettingsMenuItem RegisterSlider(string id, string group, Vector2 position, string label, LegacyFloatSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
```

```csharp
LegacySettingsMenuHelper.RegisterSlider(
    "com.example.sample.volume", "Sound", "Volume",
    LegacyFloatSettingBinding.PlayerPrefs("Sample.Volume", 0.5f, 0f, 1f),
    width: "full", forceWidth: 600f);
```

### `RegisterTextChoice`

A choice cycles through binding values.

```csharp
LegacySettingsMenuItem RegisterTextChoice(string id, string group, string label, LegacyTextChoiceSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
LegacySettingsMenuItem RegisterTextChoice(string id, string group, Vector2 position, string label, LegacyTextChoiceSettingBinding binding,
    string sort = "middle", string width = null, Vector2? forcePosition = null, float? forceWidth = null);
```

```csharp
LegacySettingsMenuHelper.RegisterTextChoice(
    "com.example.sample.mode", "User", "Mode",
    LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { "Basic", "Advanced" }),
    sort: "middle", width: "half");
```


[Buildable examples of every registration form](../../en-US/dev-docs/examples/PluginApi/SettingsRegistrationExample.cs).

## Localized and legacy calls

```csharp
LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.info", "User", new LegacyLocalizedText("Info", "Информация"), OpenPanel,
    sort: "bottom", width: "full");

LegacySettingsMenuHelper.RegisterTextChoice(
    "com.example.sample.mode", "User", position: Vector2.zero,
    label: new LegacyLocalizedText("Mode", "Режим"),
    binding: LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { "A", "B" }),
    sort: "top", width: "half", forcePosition: new Vector2(0, -120), forceWidth: 360);
```


## Value bindings

A binding separates values from UI: Get reads, Set writes, OnChanged runs after writing. Use PlayerPrefs factories or custom delegates for BepInEx ConfigEntry.


## LegacyBoolSettingBinding

| Field | Purpose |
|---|---|
| Get / Set / OnChanged | Func<bool> / Action<bool> / Action<bool> |
| OnText / OffText | Explicit labels override localized labels. |
| OnLocalizedText / OffLocalizedText | LegacyLocalizedText |


### `PlayerPrefs(string key, bool defaultValue, Action<bool> onChanged = null)`

Creates a bool binding persisted in PlayerPrefs.

```csharp
var toggle = LegacyBoolSettingBinding.PlayerPrefs("Sample.Hints", true, value => Debug.Log(value));
```


### `Read()`

Calls Get; returns false if absent.

```csharp
bool value = toggle.Read();
```


### `Write(bool value)`

Calls Set and OnChanged.

```csharp
toggle.Write(false);
```


### `Format(bool value)`

Returns the on/off label.

```csharp
string label = toggle.Format(toggle.Read());
```


## LegacyFloatSettingBinding

| Field | Purpose |
|---|---|
| Get / Set / OnChanged | Func<float> / Action<float> / Action<float> |
| Min / Max | 0f / 1f |
| WholeNumbers | false |
| Format | "0.##" |
| SliderSteps | Slider resolution; default 100 steps. |


### `PlayerPrefs(key, defaultValue, min, max, wholeNumbers = false, format = "0.##", onChanged = null)`

Creates a float binding persisted in PlayerPrefs.

```csharp
var slider = LegacyFloatSettingBinding.PlayerPrefs("Sample.Size", 5, 1, 10, wholeNumbers: true);
```


### `Read()`

Reads and clamps to Min..Max.

```csharp
float value = slider.Read();
```


### `Write(float value)`

Clamps, rounds when WholeNumbers, then calls Set and OnChanged.

```csharp
slider.Write(8f);
```


### `FormatValue(float value)`

Formats a number; WholeNumbers produces integer text.

```csharp
string label = slider.FormatValue(slider.Read());
```


## LegacyTextChoiceSettingBinding

| Field | Purpose |
|---|---|
| Values | string[] |
| LocalizedValues | LegacyLocalizedText[] |
| Get / Set / OnChanged | Func<string> / Action<string> / Action<string> |
| GetIndex / SetIndex / OnIndexChanged | Func<int> / Action<int> / Action<int> |
Values contains stable values; LocalizedValues contains labels. Localized string storage uses English as the stable value, falling back to Russian. Do not persist translated labels yourself. Index bindings store the selected index.


### `PlayerPrefs(key, string defaultValue, string[] values, Action<string> onChanged = null)`

Persists the selected value as a string.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, string defaultValue, LegacyLocalizedText[] values, Action<string> onChanged = null)`

String storage with localized labels.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] {
    new LegacyLocalizedText("Basic", "Простой"), new LegacyLocalizedText("Advanced", "Расширенный") });
```


### `PlayerPrefs(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

Alias of PlayerPrefsIndex with string labels.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

Localized alias of PlayerPrefsIndex.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `PlayerPrefsIndex(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

Persists the index in PlayerPrefs, clamped to list bounds.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefsIndex(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

Index storage with localized labels.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `GetDisplayValues()`

Returns display labels for the current language.

```csharp
string[] labels = choice.GetDisplayValues();
```


### `Read()`

Returns the current display label.

```csharp
string label = choice.Read();
```


### `ReadIndex()`

Returns the selected index; unknown values fall back to 0.

```csharp
int index = choice.ReadIndex();
```


### `Write(string value)`

Finds a label/stable value and calls WriteIndex; unknown values go directly to Set/OnChanged.

```csharp
choice.Write("Advanced");
```


### `WriteIndex(int index)`

Clamps the index and invokes index/string setters with the corresponding callbacks.

```csharp
choice.WriteIndex(1);
```


## Custom persistence

```csharp
var option = Config.Bind("UI", "Hints", true);
var binding = new LegacyBoolSettingBinding {
    Get = () => option.Value,
    Set = value => option.Value = value,
    OnChanged = value => Logger.LogInfo(value)
};
LegacySettingsMenuHelper.RegisterToggle("com.example.sample.hints", "User", "Hints", binding);
```


## Native row overrides




### `OverrideStockItem(group, objectName, width = null, forceWidth = null, sort = null, forcePosition = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

Returns an IDisposable layout override. Any matching rule, including a width-only override, includes the native row in shared sorting with Register* entries. Null leaves a property unchanged; later matching rules replace only supplied properties. Declaration order comes from the first active matching override. Disposal restores prior rules; removing the last override returns the row to its original place among native rows before the managed list.

```csharp
LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.render", "Render", "My option", OpenPanel, sort: "top");
var rule = LegacySettingsMenuHelper.OverrideStockItem(
    "Render", "Shadow", width: "half", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemAnyGroup(objectName, width = null, forceWidth = null, sort = null, forcePosition = null)`

The same override across all categories.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemAnyGroup("Shadow", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemWidth(group, objectName, width = null, forceWidth = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

Compatible width-only convenience form.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidth("Render", "Shadow", forceWidth: 360);
rule.Dispose();
```


### `OverrideStockItemWidthAnyGroup(objectName, width = null, forceWidth = null)`

Width-only override across categories.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidthAnyGroup("Shadow", width: "half");
rule.Dispose();
```


## Target matching

| Enum | Values |
|---|---|
| LegacySettingsGroupMatchMode | NameContains, NameEquals, PathContains, PathEquals |
| LegacySettingsStockItemNameMatchMode | NameEquals, NameContains |
Matching ignores case. JoyGroup aliases JoyStick. A null group in overrides/hiding matches any category. Use NameEquals for exact matching. Overrides default to substring matching; hiding defaults to exact object names.


## Hiding native items




### `HideStockItem(string objectName)`

Registers exact-name hiding across categories; returns LegacySettingsHiddenStockItem.

```csharp
LegacySettingsMenuHelper.HideStockItem("NativeOption");
```


### `HideStockItem(string group, string objectName)`

Hides in the specified category.

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption");
```


### `HideStockItem(group, objectName, LegacySettingsGroupMatchMode groupMatchMode)`

Hides using an explicit category matching mode.

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption", LegacySettingsGroupMatchMode.NameEquals);
```


### `RegisterHiddenStockItem(LegacySettingsHiddenStockItem item)`

Registers a rule with Group, ObjectName, GroupMatchMode, and NameMatchMode. Empty ObjectName is rejected.

```csharp
var rule = new LegacySettingsHiddenStockItem { Group="TODO", ObjectName="Native", NameMatchMode=LegacySettingsStockItemNameMatchMode.NameContains };
rule.Validate();
LegacySettingsMenuHelper.RegisterHiddenStockItem(rule);
```


### `UnhideStockItem(string group, string objectName)`

Removes matching rules; it does not reactivate already hidden objects. Recreate the menu to restore them.

```csharp
LegacySettingsMenuHelper.UnhideStockItem("TODO", "NativeOption");
```


### `ClearHiddenStockItems()`

Removes all hide rules; this global call affects other plugins.

```csharp
LegacySettingsMenuHelper.ClearHiddenStockItems();
```


## Registration management




### `Unregister(string id)`

Removes the definition and instantiated rows for this ID. Use during plugin teardown.

```csharp
LegacySettingsMenuHelper.Unregister("com.example.sample.hints");
```


### `ClearRegisteredItems()`

Clears global definitions and creation cache, without destroying existing rows. Plugins should Unregister their own IDs.

```csharp
LegacySettingsMenuHelper.ClearRegisteredItems();
```


### `Register(LegacySettingsMenuItem item)`

Low-level registration of a prebuilt definition; validation precedes insertion. Use the Register* methods above for normal UI.

```csharp
LegacySettingsMenuHelper.Register(definition);
```


## Additional definition fields

| Field | Purpose |
|---|---|
| Id / Group / Type / Label / LocalizedLabel | Identity, target, type, and label. Type: Button, Toggle, Slider, TextChoice. |
| GroupMatchMode | LegacySettingsGroupMatchMode |
| Sort / Width / ForcePosition / ForceWidth | Same parameters as Register*. |
| ButtonAction / BoolBinding / FloatBinding / TextChoiceBinding | Action/binding matching the type. |
| OnCreated | Action<GameObject> |
| Tooltip / TemplateNameContains | Tooltip and template filter. |
| Size / SiblingIndex / IgnoreUnityLayout | Initial size, sibling index, and manual Unity layout flag. Automatic layout controls current width/position. |
| AnchoredPosition / UseAnchoredPosition | Compatibility fields; do not set automatic-layout positions. |

```csharp
var item = LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.info", "User", "Info", OpenPanel, width: "half");
item.OnCreated = go => Logger.LogInfo(go.name);
item.Validate();
```
Validate() checks ID, group, required bindings, and layout arguments. Static registrations are not automatically context-owned.


## Diagnostics and language

| Property | Description |
|---|---|
| DebugLogging | Enables settings group logging. |
| CurrentLanguageCode | Current language via LegacyLocalizer. |
| IsRussianLanguage | Whether Russian is selected. |

```csharp
LegacySettingsMenuHelper.DebugLogging = true;
string language = LegacySettingsMenuHelper.CurrentLanguageCode;
bool russian = LegacySettingsMenuHelper.IsRussianLanguage;
```

---

[API index](README.md)
