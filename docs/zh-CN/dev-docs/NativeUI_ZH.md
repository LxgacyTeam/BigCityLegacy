[Русский](../../ru-RU/dev-docs/NativeUI_RU.md) | [English](../../en-US/dev-docs/NativeUI_EN.md) | [中文](../../zh-CN/dev-docs/NativeUI_ZH.md)

# Native UI API

`context.UI` 实现 `ILegacyUiService : ILegacyNativeUI`，统一本地化、通知、设置和插件菜单。专用服务器无本地 UI，服务在 Unity 主线程调用。

使用 LegacyUI 绘制示例时需引用 BCL 目录下 LegacyUIFramework.dll，Unity UI 组件还需 UnityEngine.UI.dll。

## 相关参考

- [SettingsMenuHelper](LegacySettingsMenuHelper_ZH.md)
- [本地化](LegacyLocalizer_ZH.md)
- [Alerts](LegacyAlerts_ZH.md)
- [Dialogs / restart](LegacyDialogs_ZH.md)


## 属性与本地化

| Member | 说明 |
|---|---|
| LanguageCode | 当前游戏语言。 |
| Clients | 可进行远程 UI 调用的已协商 BCL 客户端，无需相同插件 GUID。 |

```csharp
string language = context.UI.LanguageCode;
foreach (var peer in context.UI.Clients) context.Logger.LogInfo(peer.ConnectionId);
```


### `Text(string english, string russian)`

按游戏语言选择文本，空翻译回退至另一种语言。

```csharp
string title = context.UI.Text("My plugin", "Мой плагин");
```


## 通知、对话框和重启

选项、限制与静态替代调用见专用参考。


### `Alert(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

以默认选项显示本地通知。

```csharp
context.UI.Alert("Saved", LegacyAlertDisplay.Hint);
```


### `Alert(LegacyAlertOptions options)`

显式设置宽度和输入阻挡的本地通知。

```csharp
context.UI.Alert(new LegacyAlertOptions { Message="Saved", Display=LegacyAlertDisplay.Hint, HintWidth=480 });
```


### `Alert(LegacyNetworkPeer peer, LegacyAlertOptions options)`

服务器发送通知至 BCL 客户端，bool 表示成功入队。

```csharp
bool sent = context.UI.Alert(peer, new LegacyAlertOptions { Message="Server notice" });
```


### `DialogAsync(LegacyDialogOptions options)`

显示本地对话框并返回用户选择。

```csharp
bool yes = await context.UI.DialogAsync(new LegacyDialogOptions { Message="Continue?" });
```


### `DialogAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

向指定客户端发起对话框，断线或超时使 Task 失败，释放上下文取消等待。

```csharp
bool yes = await context.UI.DialogAsync(peer, new LegacyDialogOptions { Message="Continue?" }, 30);
```


### `RestartAsync(bool confirm = true)`

请求重启游戏，默认确认，返回 Task<bool>。

```csharp
bool restarting = await context.UI.RestartAsync();
```


[可编译 Native UI 示例](../../en-US/dev-docs/examples/PluginApi/NativeUiExample.cs)。

## 快捷键




### `RegisterHotkey(string id, string title, Action action, params KeyCode[] keys)`

注册 1–3 个不同按键的组合，返回 IDisposable。id 在插件内唯一且最多 100 字符，title 为设置标签。精确匹配时触发，自动出现在插件控制设置中。

```csharp
var shortcut = context.UI.RegisterHotkey("menu", "Open menu", OpenMenu,
    KeyCode.LeftShift, KeyCode.C);
shortcut.Dispose();
```

左右 Ctrl/Alt/Shift 等价。冲突时保留高优先级绑定，为另一绑定增加修饰键，再尝试 Ctrl+Alt+F1..F12；无空闲组合则禁用。用户收到警告并可重新绑定，修改会保存。无法检查其它插件任意的 Input.GetKey 调用。

## Plugin Launcher




### `RegisterLauncher(string title, Action open)`

为插件添加一个启动项并返回 IDisposable，open 打开插件 UI。默认通过 BackQuote 启动，可在 Keyboard 设置中修改。按名称排序，右键固定，用户可隐藏。

```csharp
var launcher = context.UI.RegisterLauncher("My plugin", OpenMenu);
launcher.Dispose();
```


## 嵌入管理器的设置




### `RegisterSettings(Action<LegacyPluginMenuContext> draw)`

注册管理器中的设置绘制并返回 IDisposable。draw 在 OnGUI 中执行，接收 GUI 坐标 Area 与 PluginGuid。插件自行保存设置。

```csharp
var setting = context.Settings.Bind("UI", "Hints", true);
var registration = context.UI.RegisterSettings(gui => {
    setting.Value = BigCityLegacy.UI.LegacyUI.Toggle(gui.Area, setting.Value, "Show hints");
});
registration.Dispose();
```


### `RegisterMenu(string title, Action open = null, Action<LegacyPluginMenuContext> drawSettings = null)`

同时注册菜单启动和设置绘制，返回 LegacyPluginMenuRegistration。每 GUID 仅一项，RegisterHotkey/Launcher/Settings 自动创建项后不可再次调用；分步注册使用独立方法。

```csharp
var menu = context.UI.RegisterMenu("My plugin", open: OpenMenu, drawSettings: DrawSettings);
menu.Title = "My renamed plugin";
menu.Dispose();
```


## 静态菜单注册

`LegacyPluginMenus.Register(pluginGuid, title, openMenu = null, drawSettings = null)` 提供无上下文的相同回调，调用者须自行释放。
```csharp
var menu = LegacyPluginMenus.Register("com.example.sample", "Sample", OpenMenu, DrawSettings);
menu.OpenMenu = OpenMenu;
menu.DrawSettings = DrawSettings;
menu.Dispose();
```
LegacyPluginMenuRegistration 包含只读 Guid 和可写 Title、OpenMenu、DrawSettings，Dispose 移除注册。


## 游戏设置项

[LegacySettingsMenuHelper](LegacySettingsMenuHelper_ZH.md) 提供带布局参数的普通 RegisterButton/Toggle/Slider/TextChoice 方法，无需创建 LegacySettingsMenuItem。


### `RegisterGameSetting(LegacySettingsMenuItem item)`

低层接口，注册已有定义，Id 自动添加插件 GUID 前缀，返回的 IDisposable 或上下文释放会移除注册。普通注册使用 SettingsMenuHelper 方法。

```csharp
var registration = context.UI.RegisterGameSetting(definition);
registration.Dispose();
```

context.UI 返回的 IDisposable 注册随上下文释放。

---

[API index](README.md)
