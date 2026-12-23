[Русский](../../ru-RU/dev-docs/LegacyDialogs_RU.md) | [English](../../en-US/dev-docs/LegacyDialogs_EN.md) | [中文](../../zh-CN/dev-docs/LegacyDialogs_ZH.md)

# Dialogs / restart

`LegacyDialogs` 获取用户确认，bool 表示按钮选择而非服务器授权。命名空间为 `BigCityLegacy.Api`。

## LegacyDialogOptions

| Field | Default | 说明 |
|---|---|---|
| Title / TitleRu | "" / null | 标题/翻译，最多 160 字符。 |
| Message / MessageRu | "" / null | 正文/翻译，最多 8000 字符。 |
| NoBtnText / NoBtnTextRu | null | 否定按钮标签/翻译，最多 80 字符，空值使用默认标签。 |
| YesBtnText / YesBtnTextRu | null | 确认按钮标签/翻译，最多 80 字符。 |
| NoBtnType / YesBtnType | Normal | LegacyDialogButtonType: Normal, Green, Danger |
| BlockInput | true | 是否阻挡游戏输入，false 保留对话框交互但不阻挡游戏。 |


### `LegacyDialogs.ShowAsync(LegacyDialogOptions options)`

将本地对话框入队并返回 Task<bool>，true 为确认，false 为拒绝或关闭。拒绝 null，静态本地调用可在工作线程执行。

```csharp
bool accepted = await LegacyDialogs.ShowAsync(new LegacyDialogOptions {
    Title="Delete item", Message="Delete this item?",
    YesBtnText="Delete", YesBtnType=LegacyDialogButtonType.Danger
});
```


### `LegacyDialogs.Show(LegacyDialogOptions options, Action<bool> completed)`

本地对话框回调形式，completed 不可为空并在 Unity 主线程调用。

```csharp
LegacyDialogs.Show(new LegacyDialogOptions { Message="Continue?" },
    accepted => context.Logger.LogInfo(accepted));
```


### `LegacyDialogs.ShowAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

仅服务器和 Unity 主线程，等待指定 BCL 客户端答复。超时 1..3600 秒，需绑定插件生命周期时使用 context.UI.DialogAsync(peer,...)。

```csharp
bool accepted = await LegacyDialogs.ShowAsync(peer,
    new LegacyDialogOptions { Message="Join this event?" }, timeoutSeconds: 30);
```


## 失败与限制

不可在 Unity 主线程使用 Result/Wait。本地最多 32 个等待对话框，超出抛出 InvalidOperationException。远程最多 64 个且 JSON 不超过 16 KiB UTF-8。断线、发送失败或超时使 Task 失败而非返回 false。客户端无需调用插件，但须支持 Native UI。await 后如需 Unity 操作，请通过 context.InvokeAsync。


## 游戏重启

`LegacyGame`


### `LegacyGame.RestartAsync(bool confirm = true)`

返回 Task<bool>，默认先确认，拒绝返回 false；关闭确认则立即开始。不要在 Activation API 的 Enable/Disable 内重启。

```csharp
bool started = await LegacyGame.RestartAsync(confirm: true);
```


## LegacyGame.IsRestarting

只读 bool，表示重启进行中。
```csharp
if (!LegacyGame.IsRestarting) await LegacyGame.RestartAsync();
```

---

[插件启用 API](LegacyPluginActivation_ZH.md) · [开发文档](README.md)
