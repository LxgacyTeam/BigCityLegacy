[Русский](../../ru-RU/dev-docs/LegacySettingsMenuHelper_RU.md) | [English](../../en-US/dev-docs/LegacySettingsMenuHelper_EN.md) | [中文](../../zh-CN/dev-docs/LegacySettingsMenuHelper_ZH.md)

# LegacySettingsMenuHelper

Статический API добавляет кнопки, переключатели, ползунки и списки значений в настройки игры. Типы находятся в глобальном пространстве имён. Регистрация и удаление выполняются в Unity-потоке. Для обычных пунктов используйте RegisterButton, RegisterToggle, RegisterSlider и RegisterTextChoice: все параметры раскладки передаются непосредственно в них.

## Общие параметры

| Parameter | Default | Описание |
|---|---|---|
| id | required | Глобально уникальное имя; используйте префикс GUID плагина. |
| group | required | User, Render, Sound, Keyboard, JoyStick, TODO |
| label | required | string или LegacyLocalizedText; локализованный вариант обновляется при смене языка. |
| sort | "middle" | top / middle / bottom |
| width | null | full / half. По умолчанию half в Keyboard/JoyStick, full в остальных. |
| forcePosition | null | Vector2? относительно верхнего левого угла содержимого. Выводит строку из автоматического потока. |
| forceWidth | null | Положительная конечная ширина в единицах Canvas; приоритетнее width. |
| position | legacy | Старый Vector2 игнорируется. Для ручного размещения используйте forcePosition. |

Штатные строки без override сохраняют исходный порядок перед управляемыми элементами. Зарегистрированные строки и штатные строки с совпавшим override участвуют в общей сортировке top → middle → bottom. При одинаковом sort внутренние регистрации LegacyCustomSettings имеют приоритет перед внешними; далее учитывается порядок объявления регистрации или первого активного override. Если sort у override не задан, используется middle либо значение другого активного правила. Элементы заполняют строку слева направо и переносятся при нехватке ширины. Две half-строки занимают один ряд. Ручные позиции не резервируют место в автоматическом потоке; избегайте пересечений самостоятельно.

## Регистрация элементов

Каждый метод возвращает зарегистрированный LegacySettingsMenuItem. Создавать его вручную не нужно. Все перечисленные формы имеют перегрузку с label типа LegacyLocalizedText. Старые бинарные сигнатуры также сохранены.

### `RegisterButton`

Кнопка вызывает action при нажатии; значения не сохраняет.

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

Переключатель читает и записывает bool через binding.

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

Ползунок использует диапазон и формат binding.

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

Список циклически переключает варианты binding.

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


[Компилируемые примеры всех форм регистрации](../../en-US/dev-docs/examples/PluginApi/SettingsRegistrationExample.cs).

## Локализованные и старые вызовы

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


## Привязки значений

Binding отделяет значение настройки от UI: Get читает, Set записывает, OnChanged вызывается после записи. Можно использовать PlayerPrefs-фабрики или собственные delegates для BepInEx ConfigEntry.


## LegacyBoolSettingBinding

| Field | Назначение |
|---|---|
| Get / Set / OnChanged | Func<bool> / Action<bool> / Action<bool> |
| OnText / OffText | Явные подписи; приоритетнее локализованных. |
| OnLocalizedText / OffLocalizedText | LegacyLocalizedText |


### `PlayerPrefs(string key, bool defaultValue, Action<bool> onChanged = null)`

Создаёт bool-привязку с сохранением в PlayerPrefs.

```csharp
var toggle = LegacyBoolSettingBinding.PlayerPrefs("Sample.Hints", true, value => Debug.Log(value));
```


### `Read()`

Читает Get; при отсутствии возвращает false.

```csharp
bool value = toggle.Read();
```


### `Write(bool value)`

Вызывает Set и OnChanged.

```csharp
toggle.Write(false);
```


### `Format(bool value)`

Возвращает подпись включённого/выключенного состояния.

```csharp
string label = toggle.Format(toggle.Read());
```


## LegacyFloatSettingBinding

| Field | Назначение |
|---|---|
| Get / Set / OnChanged | Func<float> / Action<float> / Action<float> |
| Min / Max | 0f / 1f |
| WholeNumbers | false |
| Format | "0.##" |
| SliderSteps | Точность ползунка, по умолчанию 100 шагов. |


### `PlayerPrefs(key, defaultValue, min, max, wholeNumbers = false, format = "0.##", onChanged = null)`

Создаёт float-привязку с сохранением в PlayerPrefs.

```csharp
var slider = LegacyFloatSettingBinding.PlayerPrefs("Sample.Size", 5, 1, 10, wholeNumbers: true);
```


### `Read()`

Читает и ограничивает значение диапазоном Min..Max.

```csharp
float value = slider.Read();
```


### `Write(float value)`

Ограничивает диапазоном, округляет при WholeNumbers, вызывает Set и OnChanged.

```csharp
slider.Write(8f);
```


### `FormatValue(float value)`

Форматирует число; для WholeNumbers выводит целое.

```csharp
string label = slider.FormatValue(slider.Read());
```


## LegacyTextChoiceSettingBinding

| Field | Назначение |
|---|---|
| Values | string[] |
| LocalizedValues | LegacyLocalizedText[] |
| Get / Set / OnChanged | Func<string> / Action<string> / Action<string> |
| GetIndex / SetIndex / OnIndexChanged | Func<int> / Action<int> / Action<int> |
Values содержит стабильные значения, LocalizedValues — подписи. При строковом хранении локализованные варианты используют English как стабильное значение (при отсутствии — Russian). Не сохраняйте переведённую подпись самостоятельно. Индексная привязка хранит номер варианта.


### `PlayerPrefs(key, string defaultValue, string[] values, Action<string> onChanged = null)`

Сохраняет выбранное значение строкой.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, string defaultValue, LegacyLocalizedText[] values, Action<string> onChanged = null)`

Строковое хранение с локализованными подписями.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", "Basic", new[] {
    new LegacyLocalizedText("Basic", "Простой"), new LegacyLocalizedText("Advanced", "Расширенный") });
```


### `PlayerPrefs(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

Алиас PlayerPrefsIndex со строковыми подписями.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefs(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

Алиас PlayerPrefsIndex с локализацией.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefs("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `PlayerPrefsIndex(key, int defaultIndex, string[] values, Action<int> onChanged = null)`

Сохраняет индекс в PlayerPrefs, ограничивает длиной списка.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { "Basic", "Advanced" });
```


### `PlayerPrefsIndex(key, int defaultIndex, LegacyLocalizedText[] values, Action<int> onChanged = null)`

Индексное хранение с локализованными подписями.

```csharp
var choice = LegacyTextChoiceSettingBinding.PlayerPrefsIndex("Sample.Mode", 0, new[] { new LegacyLocalizedText("Basic", "Простой") });
```


### `GetDisplayValues()`

Возвращает массив подписей для текущего языка.

```csharp
string[] labels = choice.GetDisplayValues();
```


### `Read()`

Возвращает текущую отображаемую подпись.

```csharp
string label = choice.Read();
```


### `ReadIndex()`

Возвращает текущий индекс; при неизвестном значении — 0.

```csharp
int index = choice.ReadIndex();
```


### `Write(string value)`

Ищет подпись/стабильное значение и вызывает WriteIndex; неизвестное значение передаётся Set/OnChanged напрямую.

```csharp
choice.Write("Advanced");
```


### `WriteIndex(int index)`

Ограничивает индекс, вызывает индексные или строковые setters и соответствующие callbacks.

```csharp
choice.WriteIndex(1);
```


## Собственное хранилище

```csharp
var option = Config.Bind("UI", "Hints", true);
var binding = new LegacyBoolSettingBinding {
    Get = () => option.Value,
    Set = value => option.Value = value,
    OnChanged = value => Logger.LogInfo(value)
};
LegacySettingsMenuHelper.RegisterToggle("com.example.sample.hints", "User", "Hints", binding);
```


## Изменение штатных строк




### `OverrideStockItem(group, objectName, width = null, forceWidth = null, sort = null, forcePosition = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

Возвращает IDisposable с override раскладки. Любое совпавшее правило, включая override только ширины, включает штатную строку в общую сортировку с Register*-элементами. null не меняет свойство; позднее совпадающее правило заменяет только явно заданные свойства. Порядок объявления определяется первым активным совпавшим override. Dispose возвращает предыдущее правило; после снятия последнего override строка снова занимает исходное место среди штатных строк перед управляемым списком.

```csharp
LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.render", "Render", "My option", OpenPanel, sort: "top");
var rule = LegacySettingsMenuHelper.OverrideStockItem(
    "Render", "Shadow", width: "half", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemAnyGroup(objectName, width = null, forceWidth = null, sort = null, forcePosition = null)`

То же для любого раздела.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemAnyGroup("Shadow", sort: "bottom");
rule.Dispose();
```


### `OverrideStockItemWidth(group, objectName, width = null, forceWidth = null, groupMatchMode = NameContains, nameMatchMode = NameContains)`

Совместимая краткая форма только для ширины.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidth("Render", "Shadow", forceWidth: 360);
rule.Dispose();
```


### `OverrideStockItemWidthAnyGroup(objectName, width = null, forceWidth = null)`

Override ширины без ограничения раздела.

```csharp
var rule = LegacySettingsMenuHelper.OverrideStockItemWidthAnyGroup("Shadow", width: "half");
rule.Dispose();
```


## Сопоставление целей

| Enum | Values |
|---|---|
| LegacySettingsGroupMatchMode | NameContains, NameEquals, PathContains, PathEquals |
| LegacySettingsStockItemNameMatchMode | NameEquals, NameContains |
Имена сопоставляются без учёта регистра. JoyGroup распознаётся как JoyStick. null group в override/скрытии означает любой раздел. Для точных имён передавайте NameEquals; по умолчанию override ищет вхождение имени, скрытие — точное имя объекта.


## Скрытие штатных пунктов




### `HideStockItem(string objectName)`

Регистрирует скрытие точного имени во всех разделах; возвращает LegacySettingsHiddenStockItem.

```csharp
LegacySettingsMenuHelper.HideStockItem("NativeOption");
```


### `HideStockItem(string group, string objectName)`

Скрытие в указанном разделе.

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption");
```


### `HideStockItem(group, objectName, LegacySettingsGroupMatchMode groupMatchMode)`

Скрытие с явным способом поиска раздела.

```csharp
LegacySettingsMenuHelper.HideStockItem("TODO", "NativeOption", LegacySettingsGroupMatchMode.NameEquals);
```


### `RegisterHiddenStockItem(LegacySettingsHiddenStockItem item)`

Регистрирует правило с Group, ObjectName, GroupMatchMode и NameMatchMode; пустое ObjectName запрещено.

```csharp
var rule = new LegacySettingsHiddenStockItem { Group="TODO", ObjectName="Native", NameMatchMode=LegacySettingsStockItemNameMatchMode.NameContains };
rule.Validate();
LegacySettingsMenuHelper.RegisterHiddenStockItem(rule);
```


### `UnhideStockItem(string group, string objectName)`

Удаляет совпадающие правила. Уже деактивированные объекты не включает: для восстановления пересоздайте меню.

```csharp
LegacySettingsMenuHelper.UnhideStockItem("TODO", "NativeOption");
```


### `ClearHiddenStockItems()`

Удаляет все правила скрытия; глобальный вызов затрагивает другие плагины.

```csharp
LegacySettingsMenuHelper.ClearHiddenStockItems();
```


## Управление регистрациями




### `Unregister(string id)`

Удаляет определение и созданные UI-строки этого ID. Используйте при выгрузке плагина.

```csharp
LegacySettingsMenuHelper.Unregister("com.example.sample.hints");
```


### `ClearRegisteredItems()`

Очищает глобальные определения и кэш регистрации. Уже созданные строки не уничтожает. Для плагина используйте Unregister собственных ID.

```csharp
LegacySettingsMenuHelper.ClearRegisteredItems();
```


### `Register(LegacySettingsMenuItem item)`

Низкоуровневая регистрация готового определения; Validate выполняется до добавления. Для обычного UI используйте Register*-методы выше.

```csharp
LegacySettingsMenuHelper.Register(definition);
```


## Дополнительные поля возвращённого определения

| Field | Назначение |
|---|---|
| Id / Group / Type / Label / LocalizedLabel | Идентификатор, цель, тип и подпись. Type: Button, Toggle, Slider, TextChoice. |
| GroupMatchMode | LegacySettingsGroupMatchMode |
| Sort / Width / ForcePosition / ForceWidth | Те же параметры, что в Register*. |
| ButtonAction / BoolBinding / FloatBinding / TextChoiceBinding | Обработчик или binding по типу. |
| OnCreated | Action<GameObject> |
| Tooltip / TemplateNameContains | Подсказка и фильтр шаблона. |
| Size / SiblingIndex / IgnoreUnityLayout | Начальный размер, индекс и использование ручной раскладки Unity. Автораскладка управляет текущей шириной/позицией. |
| AnchoredPosition / UseAnchoredPosition | Поля совместимости; не задают позицию в авто-раскладке. |

```csharp
var item = LegacySettingsMenuHelper.RegisterButton(
    "com.example.sample.info", "User", "Info", OpenPanel, width: "half");
item.OnCreated = go => Logger.LogInfo(go.name);
item.Validate();
```
Validate() проверяет ID, группу, типовые bindings и параметры раскладки. Глобальные регистрации не привязаны к контексту автоматически.


## Диагностика и язык

| Property | Описание |
|---|---|
| DebugLogging | Включает логирование групп настроек. |
| CurrentLanguageCode | Текущий язык через LegacyLocalizer. |
| IsRussianLanguage | Текущий язык — русский. |

```csharp
LegacySettingsMenuHelper.DebugLogging = true;
string language = LegacySettingsMenuHelper.CurrentLanguageCode;
bool russian = LegacySettingsMenuHelper.IsRussianLanguage;
```

---

[API index](README.md)
