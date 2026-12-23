[Русский](../../ru-RU/dev-docs/LegacyLocalizer_RU.md) | [English](../../en-US/dev-docs/LegacyLocalizer_EN.md) | [中文](../../zh-CN/dev-docs/LegacyLocalizer_ZH.md)

# LegacyLocalizer

Global LegacyLocalizer and LegacyLocalizedText select English/Russian strings and override native localization. The game language is used; before initialization the available manager/OS language is used. Context equivalents are context.UI.Text and LanguageCode.

## Language and text selection

| Property | Purpose |
|---|---|
| CurrentLanguageCode | Current game language code. |
| IsRussianLanguage | true for language code ru. |

```csharp
string language = LegacyLocalizer.CurrentLanguageCode;
bool russian = LegacyLocalizer.IsRussianLanguage;
```


### `LegacyLocalizer.Text(string english, string russian)`

Selects current-language text, falling back to the other nonempty translation.

```csharp
string text = LegacyLocalizer.Text("Saved", "Сохранено");
```


### `LegacyLocalizer.Get(LegacyLocalizedText text)`

Resolves a text value using the current language.

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"));
```


### `LegacyLocalizer.Get(LegacyLocalizedText text, string languageCode)`

Explicit language selection; ru selects Russian, other nonempty codes select English.

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"), "ru");
```


## LegacyLocalizedText

The struct exposes English, Russian, IsEmpty, Get(), Get(languageCode), Same(value), ToString(), and implicit conversion from string. Get/ToString use the same fallback as LegacyLocalizer. Same and string conversion set both translations identically.
```csharp
var title = new LegacyLocalizedText("Settings", "Настройки");
string current = title.Get();
string russian = title.Get("ru");
bool empty = title.IsEmpty;
string display = title.ToString();
var version = LegacyLocalizedText.Same("1.0.0");
LegacyLocalizedText same = "Example";
```


## Replacing native keys

Calls that modify LocalizationManager or Unity components run on the Unity thread. Replacement changes existing keys; it does not create game localization sections.


### `RegisterReplacement(key, english, russian)`

Registers a replacement and refreshes loaded components; key must not be empty.

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", "New text", "Новый текст");
```


### `RegisterReplacement(key, string value)`

Uses one value for both languages.

```csharp
LegacyLocalizer.RegisterReplacement("VersionKey", "1.0.0");
```


### `RegisterReplacement(key, LegacyLocalizedText value)`

Registers a localized value.

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", new LegacyLocalizedText("New", "Новое"));
```


### `UnregisterReplacement(string key)`

Removes a rule; it does not restore already modified manager strings from original resources.

```csharp
LegacyLocalizer.UnregisterReplacement("SomeKey");
```


### `ClearReplacements()`

Removes every rule, including other plugins. Do not use for single-plugin teardown.

```csharp
LegacyLocalizer.ClearReplacements();
```


### `ApplyRegisteredReplacements(bool relocalize = true)`

Reapplies rules to the current manager; relocalize refreshes Localize components.

```csharp
LegacyLocalizer.ApplyRegisteredReplacements(relocalize: true);
```


### `ApplyToManager(LocalizationManager manager, bool relocalize = true)`

Applies rules to an explicit manager; null is a no-op.

```csharp
var manager = UnityEngine.Object.FindObjectOfType<LocalizationManager>();
LegacyLocalizer.ApplyToManager(manager, relocalize: true);
```


### `RelocalizeAllLoadedObjects()`

Calls LocalizeIt on loaded Localize components.

```csharp
LegacyLocalizer.RelocalizeAllLoadedObjects();
```


### `SetLocalize(Localize localize, string value)`

Sets Localize text and its UI; null inputs are ignored.

```csharp
LegacyLocalizer.SetLocalize(component, "Sample");
```


### `SetLocalize(Localize localize, LegacyLocalizedText value)`

Sets resolved text; call again after language changes.

```csharp
LegacyLocalizer.SetLocalize(component, new LegacyLocalizedText("Sample", "Пример"));
```


### `SetText(UnityEngine.UI.Text text, LegacyLocalizedText value)`

Sets the current translation on a Text component.

```csharp
LegacyLocalizer.SetText(label, new LegacyLocalizedText("Sample", "Пример"));
```

---

[API index](README.md)
