[Русский](../../ru-RU/dev-docs/NativeUI_RU.md) | [English](../../en-US/dev-docs/NativeUI_EN.md) | [中文](../../zh-CN/dev-docs/NativeUI_ZH.md)

# Native UI API

`context.UI` реализует `ILegacyUiService : ILegacyNativeUI`. Этот сервис объединяет локализацию, уведомления, настройки и запуск меню плагинов. Локальный UI недоступен на выделенном сервере. Вызовы сервиса — из Unity-потока.

Для примеров отрисовки через LegacyUI добавьте ссылку на LegacyUIFramework.dll из директории BCL; Unity UI-компоненты требуют UnityEngine.UI.dll.

## Связанные справочники

- [SettingsMenuHelper](LegacySettingsMenuHelper_RU.md)
- [Локализация](LegacyLocalizer_RU.md)
- [Alerts](LegacyAlerts_RU.md)
- [Dialogs / restart](LegacyDialogs_RU.md)


## Свойства и локализация

| Member | Описание |
|---|---|
| LanguageCode | Текущий язык игры. |
| Clients | Согласованные BCL-клиенты для серверных UI-вызовов; одинаковый GUID плагина не требуется. |

```csharp
string language = context.UI.LanguageCode;
foreach (var peer in context.UI.Clients) context.Logger.LogInfo(peer.ConnectionId);
```


### `Text(string english, string russian)`

Выбирает локализованную строку согласно языку игры; пустой перевод заменяется другим.

```csharp
string title = context.UI.Text("My plugin", "Мой плагин");
```


## Уведомления, диалоги и перезапуск

Опции, пределы размеров и варианты статических вызовов описаны в отдельных справочниках.


### `Alert(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

Показывает локальное уведомление с параметрами по умолчанию.

```csharp
context.UI.Alert("Saved", LegacyAlertDisplay.Hint);
```


### `Alert(LegacyAlertOptions options)`

Локальное уведомление с явными настройками ширины и блокировки input.

```csharp
context.UI.Alert(new LegacyAlertOptions { Message="Saved", Display=LegacyAlertDisplay.Hint, HintWidth=480 });
```


### `Alert(LegacyNetworkPeer peer, LegacyAlertOptions options)`

Сервер отправляет уведомление BCL-клиенту; bool означает постановку в очередь.

```csharp
bool sent = context.UI.Alert(peer, new LegacyAlertOptions { Message="Server notice" });
```


### `DialogAsync(LegacyDialogOptions options)`

Показывает локальный диалог; Task<bool> содержит выбор пользователя.

```csharp
bool yes = await context.UI.DialogAsync(new LegacyDialogOptions { Message="Continue?" });
```


### `DialogAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

Серверный диалог с ответом выбранного клиента. Разрыв/тайм-аут завершают Task ошибкой, освобождение контекста отменяет ожидание.

```csharp
bool yes = await context.UI.DialogAsync(peer, new LegacyDialogOptions { Message="Continue?" }, 30);
```


### `RestartAsync(bool confirm = true)`

Запрашивает перезапуск игры с подтверждением по умолчанию; Task<bool>.

```csharp
bool restarting = await context.UI.RestartAsync();
```


[Компилируемый пример Native UI](../../en-US/dev-docs/examples/PluginApi/NativeUiExample.cs).

## Комбинации клавиш




### `RegisterHotkey(string id, string title, Action action, params KeyCode[] keys)`

Регистрирует комбинацию из 1–3 разных клавиш и возвращает IDisposable. id уникален внутри плагина, до 100 символов; title — подпись настройки. Обработчик вызывается при точном совпадении комбинации. Регистрация автоматически доступна в настройках управления плагином.

```csharp
var shortcut = context.UI.RegisterHotkey("menu", "Open menu", OpenMenu,
    KeyCode.LeftShift, KeyCode.C);
shortcut.Dispose();
```

Левые/правые Ctrl, Alt, Shift считаются эквивалентными. При конфликте BCL сохраняет назначение с более высоким приоритетом и добавляет модификатор к другому; затем пытается Ctrl+Alt+F1..F12. Если свободной комбинации нет, привязка отключается. Пользователь получает предупреждение и может переназначить клавиши; изменения сохраняются. Произвольные Input.GetKey сторонних плагинов не проверяются.

## Plugin Launcher




### `RegisterLauncher(string title, Action open)`

Добавляет один пункт меню запуска для плагина и возвращает IDisposable. open открывает собственный UI плагина. Меню по умолчанию вызывается BackQuote; пользователь меняет назначение в Keyboard. Пункты сортируются по имени, закрепляются ПКМ и могут быть скрыты пользователем.

```csharp
var launcher = context.UI.RegisterLauncher("My plugin", OpenMenu);
launcher.Dispose();
```


## Настройки внутри менеджера




### `RegisterSettings(Action<LegacyPluginMenuContext> draw)`

Регистрирует отрисовку настроек плагина в окне менеджера. Возвращает IDisposable. draw вызывается в OnGUI и получает Area (Rect в координатах GUI) и PluginGuid. Хранение настроек организует плагин.

```csharp
var setting = context.Settings.Bind("UI", "Hints", true);
var registration = context.UI.RegisterSettings(gui => {
    setting.Value = BigCityLegacy.UI.LegacyUI.Toggle(gui.Area, setting.Value, "Show hints");
});
registration.Dispose();
```


### `RegisterMenu(string title, Action open = null, Action<LegacyPluginMenuContext> drawSettings = null)`

Совместная регистрация запуска меню и отрисовки настроек. Возвращает LegacyPluginMenuRegistration. Для одного GUID допустима одна такая регистрация; не вызывайте её повторно после автоматического создания записи через RegisterHotkey/Launcher/Settings. Используйте отдельные методы, если регистрируете возможности по частям.

```csharp
var menu = context.UI.RegisterMenu("My plugin", open: OpenMenu, drawSettings: DrawSettings);
menu.Title = "My renamed plugin";
menu.Dispose();
```


## Статическая регистрация меню

`LegacyPluginMenus.Register(pluginGuid, title, openMenu = null, drawSettings = null)` — вариант без контекста с теми же callback. Плагин обязан вызвать Dispose сам.
```csharp
var menu = LegacyPluginMenus.Register("com.example.sample", "Sample", OpenMenu, DrawSettings);
menu.OpenMenu = OpenMenu;
menu.DrawSettings = DrawSettings;
menu.Dispose();
```
LegacyPluginMenuRegistration: Guid (только чтение), Title, OpenMenu, DrawSettings. Dispose удаляет запись.


## Пункты настроек игры

[LegacySettingsMenuHelper](LegacySettingsMenuHelper_RU.md) предоставляет обычные RegisterButton/Toggle/Slider/TextChoice с параметрами раскладки. Создание LegacySettingsMenuItem для этих вызовов не требуется.


### `RegisterGameSetting(LegacySettingsMenuItem item)`

Низкоуровневый вариант контекстной регистрации готового определения. К Id добавляется GUID плагина; возвращённый IDisposable и контекст удаляют регистрацию. Для обычной регистрации используйте методы SettingsMenuHelper, описанные в его справочнике.

```csharp
var registration = context.UI.RegisterGameSetting(definition);
registration.Dispose();
```

Все IDisposable-регистрации, возвращённые context.UI, освобождаются вместе с контекстом.

---

[API index](README.md)
