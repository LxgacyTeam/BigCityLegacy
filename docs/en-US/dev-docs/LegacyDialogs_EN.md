[Русский](../../ru-RU/dev-docs/LegacyDialogs_RU.md) | [English](../../en-US/dev-docs/LegacyDialogs_EN.md) | [中文](../../zh-CN/dev-docs/LegacyDialogs_ZH.md)

# Dialogs / restart

`LegacyDialogs` obtains user confirmation. Its bool is a button choice, not server authorization. Namespace: `BigCityLegacy.Api`.

## LegacyDialogOptions

| Field | Default | Description |
|---|---|---|
| Title / TitleRu | "" / null | Title / translation, up to 160 characters. |
| Message / MessageRu | "" / null | Body / translation, up to 8000 characters. |
| NoBtnText / NoBtnTextRu | null | Negative button label / translation, up to 80 characters. Empty uses the default label. |
| YesBtnText / YesBtnTextRu | null | Affirmative label / translation, up to 80 characters. |
| NoBtnType / YesBtnType | Normal | LegacyDialogButtonType: Normal, Green, Danger |
| BlockInput | true | Block gameplay input; false retains dialog interaction without blocking gameplay. |


### `LegacyDialogs.ShowAsync(LegacyDialogOptions options)`

Enqueues a local dialog and returns Task<bool>. true means affirmative; false means rejection/close. Null is rejected. Static local calls may run on workers.

```csharp
bool accepted = await LegacyDialogs.ShowAsync(new LegacyDialogOptions {
    Title="Delete item", Message="Delete this item?",
    YesBtnText="Delete", YesBtnType=LegacyDialogButtonType.Danger
});
```


### `LegacyDialogs.Show(LegacyDialogOptions options, Action<bool> completed)`

Callback form of a local dialog. completed runs on the Unity thread and must not be null.

```csharp
LegacyDialogs.Show(new LegacyDialogOptions { Message="Continue?" },
    accepted => context.Logger.LogInfo(accepted));
```


### `LegacyDialogs.ShowAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

Server and Unity thread only. Awaits the selected BCL client response. Timeout range: 1..3600 s. Use context.UI.DialogAsync(peer,...) to bind waiting to the plugin lifetime.

```csharp
bool accepted = await LegacyDialogs.ShowAsync(peer,
    new LegacyDialogOptions { Message="Join this event?" }, timeoutSeconds: 30);
```


## Failures and limits

Do not use Result/Wait on the Unity thread. Local queue: 32 dialogs; overflow throws InvalidOperationException. Remote limits: 64 pending dialogs and 16 KiB UTF-8 JSON. Disconnect/send failure/timeout fault the Task rather than returning false. The client does not need the calling plugin, but must support Native UI. After await, use context.InvokeAsync when Unity-thread access is needed.


## Game restart

`LegacyGame`


### `LegacyGame.RestartAsync(bool confirm = true)`

Returns Task<bool>. By default asks for confirmation; rejection returns false. Without confirmation it starts immediately. Do not restart inside Activation API Enable/Disable.

```csharp
bool started = await LegacyGame.RestartAsync(confirm: true);
```


## LegacyGame.IsRestarting

Read-only bool: a restart is in progress.
```csharp
if (!LegacyGame.IsRestarting) await LegacyGame.RestartAsync();
```

---

[API index](README.md)
