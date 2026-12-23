[Русский](../../ru-RU/dev-docs/LegacyLocalizer_RU.md) | [English](../../en-US/dev-docs/LegacyLocalizer_EN.md) | [中文](../../zh-CN/dev-docs/LegacyLocalizer_ZH.md)

# LegacyLocalizer

Глобальные LegacyLocalizer и LegacyLocalizedText выбирают английские/русские строки и заменяют штатную локализацию. Текущий язык берётся из настроек игры; до инициализации используется доступный язык менеджера/ОС. Для контекста доступны context.UI.Text и LanguageCode.

## Язык и выбор текста

| Property | Назначение |
|---|---|
| CurrentLanguageCode | Строковый код языка игры. |
| IsRussianLanguage | true для кода ru. |

```csharp
string language = LegacyLocalizer.CurrentLanguageCode;
bool russian = LegacyLocalizer.IsRussianLanguage;
```


### `LegacyLocalizer.Text(string english, string russian)`

Выбирает текст текущего языка. Пустая строка заменяется переводом другого языка.

```csharp
string text = LegacyLocalizer.Text("Saved", "Сохранено");
```


### `LegacyLocalizer.Get(LegacyLocalizedText text)`

Выбирает строку структуры для текущего языка.

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"));
```


### `LegacyLocalizer.Get(LegacyLocalizedText text, string languageCode)`

Явный выбор языка; ru — русский, остальные непустые коды — английский.

```csharp
string text = LegacyLocalizer.Get(new LegacyLocalizedText("Saved", "Сохранено"), "ru");
```


## LegacyLocalizedText

Структура имеет поля English и Russian, свойство IsEmpty, методы Get(), Get(languageCode), Same(value), ToString() и неявное преобразование из string. Get/ToString используют тот же fallback, что LegacyLocalizer. Same и преобразование string заполняют оба языка одинаково.
```csharp
var title = new LegacyLocalizedText("Settings", "Настройки");
string current = title.Get();
string russian = title.Get("ru");
bool empty = title.IsEmpty;
string display = title.ToString();
var version = LegacyLocalizedText.Same("1.0.0");
LegacyLocalizedText same = "Example";
```


## Замена штатных ключей

Вызовы, изменяющие LocalizationManager или Unity-компоненты, выполняются в Unity-потоке. Регистрация меняет существующие ключи, не создавая новые игровые разделы.


### `RegisterReplacement(key, english, russian)`

Регистрирует замену и обновляет загруженные компоненты; пустой ключ запрещён.

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", "New text", "Новый текст");
```


### `RegisterReplacement(key, string value)`

Одна строка для обоих языков.

```csharp
LegacyLocalizer.RegisterReplacement("VersionKey", "1.0.0");
```


### `RegisterReplacement(key, LegacyLocalizedText value)`

Замена из локализованного значения.

```csharp
LegacyLocalizer.RegisterReplacement("SomeKey", new LegacyLocalizedText("New", "Новое"));
```


### `UnregisterReplacement(string key)`

Удаляет правило. Уже изменённые строки менеджера не восстанавливает из исходных ресурсов.

```csharp
LegacyLocalizer.UnregisterReplacement("SomeKey");
```


### `ClearReplacements()`

Удаляет все правила, включая чужие. Не использовать для выгрузки одного плагина.

```csharp
LegacyLocalizer.ClearReplacements();
```


### `ApplyRegisteredReplacements(bool relocalize = true)`

Повторно применяет правила к текущему менеджеру; relocalize обновляет Localize-компоненты.

```csharp
LegacyLocalizer.ApplyRegisteredReplacements(relocalize: true);
```


### `ApplyToManager(LocalizationManager manager, bool relocalize = true)`

Применяет правила к явно указанному менеджеру; null не делает ничего.

```csharp
var manager = UnityEngine.Object.FindObjectOfType<LocalizationManager>();
LegacyLocalizer.ApplyToManager(manager, relocalize: true);
```


### `RelocalizeAllLoadedObjects()`

Вызывает LocalizeIt у загруженных компонентов Localize.

```csharp
LegacyLocalizer.RelocalizeAllLoadedObjects();
```


### `SetLocalize(Localize localize, string value)`

Назначает текст компоненту Localize и его UI; null пропускается.

```csharp
LegacyLocalizer.SetLocalize(component, "Sample");
```


### `SetLocalize(Localize localize, LegacyLocalizedText value)`

Назначает переведённый текст; для последующей смены языка вызывайте повторно.

```csharp
LegacyLocalizer.SetLocalize(component, new LegacyLocalizedText("Sample", "Пример"));
```


### `SetText(UnityEngine.UI.Text text, LegacyLocalizedText value)`

Назначает текущий перевод компоненту Text.

```csharp
LegacyLocalizer.SetText(label, new LegacyLocalizedText("Sample", "Пример"));
```

---

[API index](README.md)
