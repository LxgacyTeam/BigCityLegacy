[Русский](../../ru-RU/dev-docs/LegacyLocalizer_RU.md) | [English](../../en-US/dev-docs/LegacyLocalizer_EN.md) | [中文](../../zh-CN/dev-docs/LegacyLocalizer_ZH.md)

# LegacyLocalizer

全局 LegacyLocalizer 与 LegacyLocalizedText 选择英语/俄语字符串并覆盖原生本地化。优先游戏设置，初始化前使用可用的管理器/系统语言。上下文等价接口为 context.UI.Text 和 LanguageCode。

## 语言与文本选择

| Property | 用途 |
|---|---|
| CurrentLanguageCode | 当前游戏语言代码。 |
| IsRussianLanguage | 语言代码为 ru 时 true。 |

```csharp
string language = LegacyLocalizer.CurrentLanguageCode;
bool russian = LegacyLocalizer.IsRussianLanguage;
```


### `LegacyLocalizer.Text(string english, string russian)`

选择当前语言文本，空值回退至另一非空翻译。

```csharp
string text = LegacyLocalizer.Text("Saved", "Сохранено");
```


### `LegacyLocalizer.Get(LegacyLocalizedText text)`

按当前语言解析结构值。

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"));
```


### `LegacyLocalizer.Get(LegacyLocalizedText text, string languageCode)`

显式语言选择，ru 为俄语，其它非空代码为英语。

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"), "ru");
```


## LegacyLocalizedText

结构包含 English、Russian、IsEmpty、Get()、Get(languageCode)、Same(value)、ToString() 以及 string 隐式转换。Get/ToString 使用相同回退，Same 和 string 转换为两种语言赋相同值。
```csharp
var title = new LegacyLocalizedText("Settings", "Настройки");
string current = title.Get();
string russian = title.Get("ru");
bool empty = title.IsEmpty;
string display = title.ToString();
var version = LegacyLocalizedText.Same("1.0.0");
LegacyLocalizedText same = "Example";
```


## 覆盖原生键

修改 LocalizationManager 或 Unity 组件的调用需在主线程。替换只更改现有键，不创建游戏本地化分类。


### `RegisterReplacement(key, english, russian)`

注册替换并刷新已加载组件，key 不可为空。

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", "New text", "Новый текст");
```


### `RegisterReplacement(key, string value)`

两种语言使用同一值。

```csharp
LegacyLocalizer.RegisterReplacement("VersionKey", "1.0.0");
```


### `RegisterReplacement(key, LegacyLocalizedText value)`

注册本地化值。

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", new LegacyLocalizedText("New", "Новое"));
```


### `UnregisterReplacement(string key)`

移除规则，不会从原始资源恢复已修改的管理器字符串。

```csharp
LegacyLocalizer.UnregisterReplacement("SomeKey");
```


### `ClearReplacements()`

移除所有规则，包括其它插件，不应用于单插件卸载。

```csharp
LegacyLocalizer.ClearReplacements();
```


### `ApplyRegisteredReplacements(bool relocalize = true)`

重新应用规则到当前管理器，relocalize 刷新 Localize 组件。

```csharp
LegacyLocalizer.ApplyRegisteredReplacements(relocalize: true);
```


### `ApplyToManager(LocalizationManager manager, bool relocalize = true)`

应用到指定管理器，null 无操作。

```csharp
var manager = UnityEngine.Object.FindObjectOfType<LocalizationManager>();
LegacyLocalizer.ApplyToManager(manager, relocalize: true);
```


### `RelocalizeAllLoadedObjects()`

对已加载的 Localize 组件调用 LocalizeIt。

```csharp
LegacyLocalizer.RelocalizeAllLoadedObjects();
```


### `SetLocalize(Localize localize, string value)`

设置 Localize 及其 UI 文本，忽略 null。

```csharp
LegacyLocalizer.SetLocalize(component, "Sample");
```


### `SetLocalize(Localize localize, LegacyLocalizedText value)`

设置解析后的文本，语言变化后需再次调用。

```csharp
LegacyLocalizer.SetLocalize(component, new LegacyLocalizedText("Sample", "Пример"));
```


### `SetText(UnityEngine.UI.Text text, LegacyLocalizedText value)`

给 Text 组件设置当前翻译。

```csharp
LegacyLocalizer.SetText(label, new LegacyLocalizedText("Sample", "Пример"));
```

---

[API index](README.md)
