[Русский](../../ru-RU/dev-docs/LegacySettingsMenuHelper_RU.md) | [English](../../en-US/dev-docs/LegacySettingsMenuHelper_EN.md) | [中文](../../zh-CN/dev-docs/LegacySettingsMenuHelper_ZH.md)

# LegacySettingsMenuHelper

静态 API 为游戏设置添加按钮、开关、滑块和选项列表，类型位于全局命名空间，注册和移除须在 Unity 主线程。普通项目直接调用四个 Register 方法并传入所有布局参数。

## 通用参数

| Parameter | Default | 说明 |
|---|---|---|
| id | required | 全局唯一 ID，建议加插件 GUID 前缀。 |
| group | required | User, Render, Sound, Keyboard, JoyStick, TODO |
| label | required | string 或 LegacyLocalizedText，本地化标签随语言变化更新。 |
| sort | "middle" | top / middle / bottom |
| width | null | full / half，Keyboard/JoyStick 默认 half，其它默认 full。 |
| forcePosition | null | 相对于内容左上角的 Vector2?，使行退出自动流。 |
| forceWidth | null | 正有限 Canvas 宽度，优先于 width。 |
| position | legacy | 旧 Vector2 被忽略，手动定位使用 forcePosition。 |

无覆盖的原生行在受管理项目之前保留原始顺序。注册行与匹配覆盖规则的原生行共同按 top → middle → bottom 排序。同一 sort 内部 LegacyCustomSettings 注册优先于外部注册，其余按注册或首个有效覆盖的声明顺序排列。覆盖未指定 sort 时使用 middle 或其它有效规则提供的值。项目从左到右填充并换行，两个 half 共用一行。手动定位不为自动流预留空间，需自行避免重叠。

## 注册项目

每个方法返回已注册的 LegacySettingsMenuItem，无需手动构造。所有形式都支持 LegacyLocalizedText 标签，原始二进制签名也保留。

### `RegisterButton`

按钮触发 action，本身不保存值。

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

开关通过 binding 读写 bool。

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

滑块使用 binding 的范围和格式。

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

选项列表循环切换 binding 值。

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


[所有注册形式的可编译示例](../../en-US/dev-docs/examples/PluginApi/SettingsRegistrationExample.cs)。

## 本地化与旧调用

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


## 数值绑定

Binding 将值与 UI 分离：Get 读取，Set 写入，OnChanged 在写入后调用。可使用 PlayerPrefs 工厂或自定义 ConfigEntry 委托。


## LegacyBoolSettingBinding

| Field | 用途 |
|---|---|
| Get / Set / OnChanged | Func<bool> / Action<bool> / Action<bool> |
| OnText / OffText | 显式标签优先于本地化标签。 |
| OnLocalizedText / OffLocalizedText | LegacyLocalizedText |


### `PlayerPrefs(string key, bool defaultValue, Action<bool> onChanged = null)`

创建保存于 PlayerPrefs 的 bool 绑定。

```csharp
var toggle = LegacyBoolSettingBinding.PlayerPrefs("Sample.Hints", true, value => Debug.Log(value));
```


### `Read()`

调用 Get，缺失则返回 false。

```csharp
bool value = toggle.Read();
```


### `Write(bool value)`

调用 Set 和 OnChanged。

```csharp
toggle.Write(false);
```


### `Format(bool value)`

返回开关状态标签。

```csharp
string label = toggle.Format(toggle.Read());
```


## LegacyFloatSettingBinding

| Field | 用途 |
|---|---|
| Get / Set / OnChanged | Func<float> / Action<float> / Action<float> |
| Min / Max | 0f / 1f |
| WholeNumbers | false |
| Format | "0.##" |
| SliderSteps | 滑块精度，默认 100 步。 |


### `PlayerPrefs(key, defaultValue, min, max, wholeNumbers = false, format = "0.##", onChanged = null)`

创建保存于 PlayerPrefs 的 float 绑定。

```csharp
var slider = LegacyFloatSettingBinding.PlayerPrefs("Sample.Size", 5, 1, 10, wholeNumbers: true);
```


### `Read()`

读取并限制到 Min..Max。

```csharp
float value = slider.Read();
```


### `Write(float value)`

限制范围，WholeNumbers 时取整，再调用 Set 和 OnChanged。

```csharp
slider.Write(8f);
```


### `FormatValue(float value)`

格式化数值，WholeNumbers 时输出整数。

```csharp
string label = slider.FormatValue(slider.Read());
```


## LegacyTextChoiceSettingBinding

| Field | 用途 |
|---|---|
| Values | string[] |
| LocalizedValues | LegacyLocalizedText[] |
| Get / Set / OnChanged | Func<string> / Action<string> / Action<string> |
| GetIndex / SetIndex / OnIndexChanged | Func<int> / Action<int> / Action<int> |
Values 为稳定值，LocalizedValues 为标签。本地化字符串存储使用 English，缺失时回退 Russian。不要自行存储翻译标签。索引绑定保存所选索引。


### `PlayerPrefs(key, string defaultValue, string[] values, Action<string> onChanged = null)`

将所选值保存为字符串。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, string defaultValue, LegacyLocalizedText[] values, Action<string> onChanged = null)`

字符串存储加本地化标签。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] {
    new LegacyLocalizedText("Basic", "Простой"), new LegacyLocalizedText("Advanced", "Расширенный") });
```


### `PlayerPrefs(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

字符串标签的 PlayerPrefsIndex 别名。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

本地化 PlayerPrefsIndex 的别名。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `PlayerPrefsIndex(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

保存索引到 PlayerPrefs，限制到列表范围。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefsIndex(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

索引存储加本地化标签。

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `GetDisplayValues()`

返回当前语言标签数组。

```csharp
string[] labels = choice.GetDisplayValues();
```


### `Read()`

返回当前显示标签。

```csharp
string label = choice.Read();
```


### `ReadIndex()`

返回所选索引，未知值回退为 0。

```csharp
int index = choice.ReadIndex();
```


### `Write(string value)`

查找标签/稳定值后调用 WriteIndex，未知值直接交给 Set/OnChanged。

```csharp
choice.Write("Advanced");
```


### `WriteIndex(int index)`

限制索引并调用索引/字符串写入委托和相应回调。

```csharp
choice.WriteIndex(1);
```


## 自定义持久化

```csharp
var option = Config.Bind("UI", "Hints", true);
var binding = new LegacyBoolSettingBinding {
    Get = () => option.Value,
    Set = value => option.Value = value,
    OnChanged = value => Logger.LogInfo(value)
};
LegacySettingsMenuHelper.RegisterToggle("com.example.sample.hints", "User", "Hints", binding);
```


## 覆盖原生项目




### `OverrideStockItem(group, objectName, width = null, forceWidth = null, sort = null, forcePosition = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

返回 IDisposable 布局覆盖。任何匹配规则（包括仅修改宽度的规则）都会使原生行与 Register* 项目共同排序。null 不改变属性，后匹配规则仅替换已指定属性。声明顺序取首个有效匹配覆盖。Dispose 恢复前一规则；移除最后一个覆盖后，该行恢复到受管理列表之前的原生行中的原始位置。

```csharp
LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.render", "Render", "My option", OpenPanel, sort: "top");
var rule = LegacySettingsMenuHelper.OverrideStockItem(
    "Render", "Shadow", width: "half", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemAnyGroup(objectName, width = null, forceWidth = null, sort = null, forcePosition = null)`

跨所有分类进行相同覆盖。

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemAnyGroup("Shadow", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemWidth(group, objectName, width = null, forceWidth = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

兼容的仅宽度简写。

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidth("Render", "Shadow", forceWidth: 360);
rule.Dispose();
```


### `OverrideStockItemWidthAnyGroup(objectName, width = null, forceWidth = null)`

跨分类覆盖宽度。

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidthAnyGroup("Shadow", width: "half");
rule.Dispose();
```


## 目标匹配

| Enum | Values |
|---|---|
| LegacySettingsGroupMatchMode | NameContains, NameEquals, PathContains, PathEquals |
| LegacySettingsStockItemNameMatchMode | NameEquals, NameContains |
不区分大小写，JoyGroup 视为 JoyStick。覆盖/隐藏的 null group 表示任意分类。精确匹配使用 NameEquals；覆盖默认包含匹配，隐藏默认精确对象名。


## 隐藏原生项目




### `HideStockItem(string objectName)`

跨分类注册精确名称隐藏，返回 LegacySettingsHiddenStockItem。

```csharp
LegacySettingsMenuHelper.HideStockItem("NativeOption");
```


### `HideStockItem(string group, string objectName)`

在指定分类隐藏。

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption");
```


### `HideStockItem(group, objectName, LegacySettingsGroupMatchMode groupMatchMode)`

指定分类匹配方式进行隐藏。

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption", LegacySettingsGroupMatchMode.NameEquals);
```


### `RegisterHiddenStockItem(LegacySettingsHiddenStockItem item)`

注册包含 Group、ObjectName、GroupMatchMode、NameMatchMode 的规则，ObjectName 不可为空。

```csharp
var rule = new LegacySettingsHiddenStockItem { Group="TODO", ObjectName="Native", NameMatchMode=LegacySettingsStockItemNameMatchMode.NameContains };
rule.Validate();
LegacySettingsMenuHelper.RegisterHiddenStockItem(rule);
```


### `UnhideStockItem(string group, string objectName)`

移除匹配规则，不会重新激活已隐藏对象；需重建菜单恢复。

```csharp
LegacySettingsMenuHelper.UnhideStockItem("TODO", "NativeOption");
```


### `ClearHiddenStockItems()`

移除全部隐藏规则，影响其它插件。

```csharp
LegacySettingsMenuHelper.ClearHiddenStockItems();
```


## 注册管理




### `Unregister(string id)`

移除该 ID 定义及已创建行，用于插件卸载。

```csharp
LegacySettingsMenuHelper.Unregister("com.example.sample.hints");
```


### `ClearRegisteredItems()`

清空全局定义和注册缓存但不销毁现有行，插件应 Unregister 自己的 ID。

```csharp
LegacySettingsMenuHelper.ClearRegisteredItems();
```


### `Register(LegacySettingsMenuItem item)`

低层接口，注册已有定义，插入前验证。普通 UI 使用前述 Register* 方法。

```csharp
LegacySettingsMenuHelper.Register(definition);
```


## 定义附加字段

| Field | 用途 |
|---|---|
| Id / Group / Type / Label / LocalizedLabel | 标识、目标、类型和标签。类型为 Button/Toggle/Slider/TextChoice。 |
| GroupMatchMode | LegacySettingsGroupMatchMode |
| Sort / Width / ForcePosition / ForceWidth | 与 Register* 参数相同。 |
| ButtonAction / BoolBinding / FloatBinding / TextChoiceBinding | 对应类型的操作或绑定。 |
| OnCreated | Action<GameObject> |
| Tooltip / TemplateNameContains | 提示和模板过滤。 |
| Size / SiblingIndex / IgnoreUnityLayout | 初始尺寸、兄弟索引与手动布局标记，自动布局控制当前宽度/位置。 |
| AnchoredPosition / UseAnchoredPosition | 兼容字段，不决定自动布局位置。 |

```csharp
var item = LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.info", "User", "Info", OpenPanel, width: "half");
item.OnCreated = go => Logger.LogInfo(go.name);
item.Validate();
```
Validate() 验证 ID、分类、必需绑定和布局参数，静态注册不会自动归属上下文。


## 诊断与语言

| Property | 说明 |
|---|---|
| DebugLogging | 启用设置分类日志。 |
| CurrentLanguageCode | 由 LegacyLocalizer 获取当前语言。 |
| IsRussianLanguage | 是否选择俄语。 |

```csharp
LegacySettingsMenuHelper.DebugLogging = true;
string language = LegacySettingsMenuHelper.CurrentLanguageCode;
bool russian = LegacySettingsMenuHelper.IsRussianLanguage;
```

---

[API index](README.md)
