[Русский](../../ru-RU/dev-docs/NativeUI_RU.md) | [English](../../en-US/dev-docs/NativeUI_EN.md) | [中文](../../zh-CN/dev-docs/NativeUI_ZH.md)

# Native UI API

`context.UI` implements `ILegacyUiService : ILegacyNativeUI`, combining localization, notifications, settings, and plugin menu launching. Local UI is unavailable on dedicated servers. Call the service on the Unity thread.

For LegacyUI drawing examples reference LegacyUIFramework.dll from the BCL directory; Unity UI components also require UnityEngine.UI.dll.

## Related references

- [SettingsMenuHelper](LegacySettingsMenuHelper_EN.md)
- [Localization](LegacyLocalizer_EN.md)
- [Alerts](LegacyAlerts_EN.md)
- [Dialogs / restart](LegacyDialogs_EN.md)


## Properties and localization

| Member | Description |
|---|---|
| LanguageCode | Current game language. |
| Clients | Negotiated BCL clients for remote UI; matching plugin GUIDs are not required. |

```csharp
string language = context.UI.LanguageCode;
foreach (var peer in context.UI.Clients) context.Logger.LogInfo(peer.ConnectionId);
```


### `Text(string english, string russian)`

Selects a game-language string; an empty translation falls back to the other.

```csharp
string title = context.UI.Text("My plugin", "Мой плагин");
```


## Notifications, dialogs, and restart

Option fields, limits, and static alternatives are covered in the dedicated references.


### `Alert(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

Shows a local notification using default options.

```csharp
context.UI.Alert("Saved", LegacyAlertDisplay.Hint);
```


### `Alert(LegacyAlertOptions options)`

Local notification with explicit width and input-blocking options.

```csharp
context.UI.Alert(new LegacyAlertOptions { Message="Saved", Display=LegacyAlertDisplay.Hint, HintWidth=480 });
```


### `Alert(LegacyNetworkPeer peer, LegacyAlertOptions options)`

Server sends a notification to a BCL client; bool indicates enqueue success.

```csharp
bool sent = context.UI.Alert(peer, new LegacyAlertOptions { Message="Server notice" });
```


### `DialogAsync(LegacyDialogOptions options)`

Shows a local dialog; Task<bool> carries the answer.

```csharp
bool yes = await context.UI.DialogAsync(new LegacyDialogOptions { Message="Continue?" });
```


### `DialogAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

Server dialog with the selected client response. Disconnect/timeout faults the Task; context disposal cancels waiting.

```csharp
bool yes = await context.UI.DialogAsync(peer, new LegacyDialogOptions { Message="Continue?" }, 30);
```


### `RestartAsync(bool confirm = true)`

Requests a game restart with confirmation by default; returns Task<bool>.

```csharp
bool restarting = await context.UI.RestartAsync();
```


[Buildable Native UI example](../../en-US/dev-docs/examples/PluginApi/NativeUiExample.cs).

## Keyboard shortcuts




### `RegisterHotkey(string id, string title, Action action, params KeyCode[] keys)`

Registers a chord of 1–3 distinct keys and returns IDisposable. id must be unique within the plugin and at most 100 characters; title labels its setting. The action requires an exact chord match. Registration automatically appears in plugin controls.

```csharp
var shortcut = context.UI.RegisterHotkey("menu", "Open menu", OpenMenu,
    KeyCode.LeftShift, KeyCode.C);
shortcut.Dispose();
```

Left/right Ctrl, Alt, and Shift are equivalent. Conflicts preserve the higher-priority binding and add a modifier to another, then try Ctrl+Alt+F1..F12. A binding is disabled if no chord remains. Users receive a warning and can rebind; changes persist. Arbitrary third-party Input.GetKey calls cannot be checked.

## Plugin Launcher




### `RegisterLauncher(string title, Action open)`

Adds one launcher entry for the plugin and returns IDisposable. open displays the plugin UI. The default launcher key is BackQuote and can be changed in Keyboard settings. Entries sort by name, support right-click pinning, and can be hidden by users.

```csharp
var launcher = context.UI.RegisterLauncher("My plugin", OpenMenu);
launcher.Dispose();
```


## Settings embedded in the manager




### `RegisterSettings(Action<LegacyPluginMenuContext> draw)`

Registers plugin settings drawing inside the manager and returns IDisposable. draw runs during OnGUI and receives Area (GUI Rect) and PluginGuid. The plugin persists its own values.

```csharp
var setting = context.Settings.Bind("UI", "Hints", true);
var registration = context.UI.RegisterSettings(gui => {
    setting.Value = BigCityLegacy.UI.LegacyUI.Toggle(gui.Area, setting.Value, "Show hints");
});
registration.Dispose();
```


### `RegisterMenu(string title, Action open = null, Action<LegacyPluginMenuContext> drawSettings = null)`

Registers menu opening and settings drawing together. Returns LegacyPluginMenuRegistration. One combined registration is allowed per GUID; do not call it again after RegisterHotkey/Launcher/Settings created an entry. Use separate methods for incremental registration.

```csharp
var menu = context.UI.RegisterMenu("My plugin", open: OpenMenu, drawSettings: DrawSettings);
menu.Title = "My renamed plugin";
menu.Dispose();
```


## Static menu registration

`LegacyPluginMenus.Register(pluginGuid, title, openMenu = null, drawSettings = null)` provides the same callbacks without a context. The caller must dispose the registration.
```csharp
var menu = LegacyPluginMenus.Register("com.example.sample", "Sample", OpenMenu, DrawSettings);
menu.OpenMenu = OpenMenu;
menu.DrawSettings = DrawSettings;
menu.Dispose();
```
LegacyPluginMenuRegistration exposes read-only Guid and mutable Title, OpenMenu, DrawSettings. Dispose removes the entry.


## Game settings entries

[LegacySettingsMenuHelper](LegacySettingsMenuHelper_EN.md) provides ordinary RegisterButton/Toggle/Slider/TextChoice methods with layout parameters. They do not require constructing LegacySettingsMenuItem.


### `RegisterGameSetting(LegacySettingsMenuItem item)`

Low-level context registration of a prebuilt definition. The plugin GUID prefixes Id; the returned IDisposable and context remove the registration. For normal registration use the SettingsMenuHelper methods in its reference.

```csharp
var registration = context.UI.RegisterGameSetting(definition);
registration.Dispose();
```

All IDisposable registrations returned by context.UI are disposed with their context.

---

[API index](README.md)
