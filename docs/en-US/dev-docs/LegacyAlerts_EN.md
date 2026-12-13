[Русский](../../ru-RU/dev-docs/LegacyAlerts_RU.md) | [English](../../en-US/dev-docs/LegacyAlerts_EN.md) | [中文](../../zh-CN/dev-docs/LegacyAlerts_ZH.md)

# Alerts

`BigCityLegacy.Api.LegacyAlerts` shows local notifications and sends them from servers to clients. The context equivalent is `context.UI.Alert`.

## LegacyAlertDisplay

| Value | Purpose |
|---|---|
| Small | Small notification window. |
| Large | Large notification window. |
| Hint | Timed hint that never blocks input or activates the cursor. |


## LegacyAlertOptions

| Field | Default | Description |
|---|---|---|
| Message / MessageRu | "" / null | Body / Russian translation, at most 8000 characters each. |
| Title / TitleRu | "" / null | Title / translation, up to 160 characters each. |
| Display | Small | LegacyAlertDisplay |
| Duration | 6f | Seconds: 0.1..3600. |
| HintWidth | 650f | Hint width 100..4096, clamped to the screen. |
| BlockInput | true | Block input for Small/Large; ignored for Hint. |
| Markdown | false | When true, Large content uses Markdown; Hint/Small remain plain text. |


### `Show(LegacyAlertOptions options)`

Shows a local notification with all options. Null and nonfinite numeric values are rejected.

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Message="Saved", MessageRu="Сохранено", Display=LegacyAlertDisplay.Hint, HintWidth=480
});
```


Large Markdown example:

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Display=LegacyAlertDisplay.Large, Markdown=true,
    Message="# Rules\n\nRead the [website](https://example.com)."
});
```


### `Show(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

Convenience form with default width and blocking.

```csharp
LegacyAlerts.Show("Saved", LegacyAlertDisplay.Small, "Plugin", 5);
```


### `ShowLocalized(message, messageRu, display = Small, title = "", titleRu = null, duration = 6f)`

String form with English and Russian text.

```csharp
LegacyAlerts.ShowLocalized("Saved", "Сохранено", title: "Plugin", titleRu: "Плагин");
```


### `Small(string message, string title = "")`

Small with a six-second duration and input blocking.

```csharp
LegacyAlerts.Small("Saved", "Plugin");
```


### `Large(string message, string title = "")`

Large with a six-second duration and input blocking.

```csharp
LegacyAlerts.Large("Operation complete", "Plugin");
```


### `Hint(string message, float duration = 6f)`

A default-width hint without input blocking.

```csharp
LegacyAlerts.Hint("Added to queue", 3);
```


### `SendTo(LegacyNetworkPeer peer, LegacyAlertOptions options)`

Server and Unity thread only. Sends a notification and returns enqueue success, not display acknowledgement. Obtain peers from context.UI.Clients.

```csharp
foreach (var peer in context.UI.Clients)
    LegacyAlerts.SendTo(peer, new LegacyAlertOptions { Message="Server notice", BlockInput=false });
```


## Local and remote limits

Static local Show/ShowLocalized/Small/Large/Hint calls may run on worker threads and enqueue notifications. The local queue holds 32 entries and drops the oldest. Context calls require the Unity thread. Remote JSON is limited to 16 KiB UTF-8 and requires a Native UI-capable client. Nonempty *Ru fields are used for Russian, otherwise the main text.

---

[API index](README.md)
