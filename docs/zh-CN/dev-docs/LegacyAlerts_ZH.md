[Русский](../../ru-RU/dev-docs/LegacyAlerts_RU.md) | [English](../../en-US/dev-docs/LegacyAlerts_EN.md) | [中文](../../zh-CN/dev-docs/LegacyAlerts_ZH.md)

# Alerts

`BigCityLegacy.Api.LegacyAlerts` 显示本地通知并支持服务器发送，等价上下文接口为 `context.UI.Alert`。

## LegacyAlertDisplay

| Value | 用途 |
|---|---|
| Small | 小通知窗口。 |
| Large | 大通知窗口。 |
| Hint | 定时提示，永不阻挡输入或激活光标。 |


## LegacyAlertOptions

| Field | Default | 说明 |
|---|---|---|
| Message / MessageRu | "" / null | 正文/俄语翻译，各最多 8000 字符。 |
| Title / TitleRu | "" / null | 标题/翻译，各最多 160 字符。 |
| Display | Small | LegacyAlertDisplay |
| Duration | 6f | 秒：0.1..3600。 |
| HintWidth | 650f | 提示宽度 100..4096，受屏幕限制。 |
| BlockInput | true | Small/Large 是否阻挡输入，Hint 忽略此项。 |
| Markdown | false | true 时 Large 使用 Markdown，Hint/Small 保持纯文本。 |


### `Show(LegacyAlertOptions options)`

以完整选项显示本地通知，拒绝 null 和非有限数值。

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Message="Saved", MessageRu="Сохранено", Display=LegacyAlertDisplay.Hint, HintWidth=480
});
```


Large Markdown 示例：

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Display=LegacyAlertDisplay.Large, Markdown=true,
    Message="# Rules\n\nRead the [website](https://example.com)."
});
```


### `Show(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

使用默认宽度和输入阻挡的简写。

```csharp
LegacyAlerts.Show("Saved", LegacyAlertDisplay.Small, "Plugin", 5);
```


### `ShowLocalized(message, messageRu, display = Small, title = "", titleRu = null, duration = 6f)`

所有类型（包括 Hint）均使用 `LegacyUIInputBlockMode.Window`，只在窗口范围内屏蔽输入。显示期间启用鼠标；最后一个 Alert/Dialog 关闭后，如果之前隐藏鼠标，则在兼顾其他原生菜单的情况下恢复隐藏状态。对话框使用 LegacyUIFramework 动画；HintBoxAlt 还可通过 BCL 的视觉设置使用背景和 backdrop blur。LegacyAlerts 的公开方法不提供逐条消息的样式参数。

```csharp
LegacyAlerts.ShowLocalized("Saved", "Сохранено", title: "Plugin", titleRu: "Плагин");
```


### `Small(string message, string title = "")`

6 秒且阻挡输入的 Small。

```csharp
LegacyAlerts.Small("Saved", "Plugin");
```


### `Large(string message, string title = "")`

6 秒且阻挡输入的 Large。

```csharp
LegacyAlerts.Large("Operation complete", "Plugin");
```


### `Hint(string message, float duration = 6f)`

默认宽度且不阻挡输入的提示。

```csharp
LegacyAlerts.Hint("Added to queue", 3);
```


### `SendTo(LegacyNetworkPeer peer, LegacyAlertOptions options)`

仅服务器和 Unity 主线程，返回入队结果而非显示确认。peer 来自 context.UI.Clients。

```csharp
foreach (var peer in context.UI.Clients)
    LegacyAlerts.SendTo(peer, new LegacyAlertOptions { Message="Server notice", BlockInput=false });
```


## 本地和远程限制

静态本地通知接口可由工作线程调用并入队；队列最多 32 条，超出时丢弃最旧项。上下文调用须在 Unity 主线程。远程 JSON 最多 16 KiB UTF-8，客户端需支持 Native UI。俄语使用非空 *Ru 字段，否则使用主文本。

---

源文件：[LegacyAlerts.cs](../../../src/BigCityLegacy/API/LegacyAlerts.cs)。[开发者文档](README.md)。
