[Русский](../../ru-RU/dev-docs/LegacyAlerts_RU.md) | [English](../../en-US/dev-docs/LegacyAlerts_EN.md) | [中文](../../zh-CN/dev-docs/LegacyAlerts_ZH.md)

# Alerts

`BigCityLegacy.Api.LegacyAlerts` показывает уведомления локально и отправляет их клиентам с сервера. Контекстный эквивалент — `context.UI.Alert`.

## LegacyAlertDisplay

| Value | Назначение |
|---|---|
| Small | Небольшое окно уведомления. |
| Large | Большое окно уведомления. |
| Hint | Временная подсказка без блокировки input и активации курсора. |


## LegacyAlertOptions

| Field | Default | Описание |
|---|---|---|
| Message / MessageRu | "" / null | Основной текст / русский перевод, до 8000 символов каждый. |
| Title / TitleRu | "" / null | Заголовок / перевод, до 160 символов. |
| Display | Small | LegacyAlertDisplay |
| Duration | 6f | Секунды: 0.1..3600. |
| HintWidth | 650f | Ширина hint 100..4096, ограничивается экраном. |
| BlockInput | true | Блокировать ввод для Small/Large; для Hint игнорируется. |
| Markdown | false | При true содержимое Large разбирается как Markdown; Hint/Small остаются обычным текстом. |


### `Show(LegacyAlertOptions options)`

Показывает локальное уведомление с полными настройками. Null запрещён; числовые параметры конечные.

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Message="Saved", MessageRu="Сохранено", Display=LegacyAlertDisplay.Hint, HintWidth=480
});
```


Пример Large с Markdown:

```csharp
LegacyAlerts.Show(new LegacyAlertOptions {
    Display=LegacyAlertDisplay.Large, Markdown=true,
    Message="# Rules\n\nRead the [website](https://example.com)."
});
```


### `Show(string message, LegacyAlertDisplay display = Small, string title = "", float duration = 6f)`

Краткая форма с параметрами по умолчанию для ширины и блокировки.

```csharp
LegacyAlerts.Show("Saved", LegacyAlertDisplay.Small, "Plugin", 5);
```


### `ShowLocalized(message, messageRu, display = Small, title = "", titleRu = null, duration = 6f)`

Строковая форма с английским и русским текстами.

```csharp
LegacyAlerts.ShowLocalized("Saved", "Сохранено", title: "Plugin", titleRu: "Плагин");
```


### `Small(string message, string title = "")`

Small с длительностью 6 с и блокировкой ввода.

```csharp
LegacyAlerts.Small("Saved", "Plugin");
```


### `Large(string message, string title = "")`

Large с длительностью 6 с и блокировкой ввода.

```csharp
LegacyAlerts.Large("Operation complete", "Plugin");
```


### `Hint(string message, float duration = 6f)`

Подсказка с шириной по умолчанию, без блокировки ввода.

```csharp
LegacyAlerts.Hint("Added to queue", 3);
```


### `SendTo(LegacyNetworkPeer peer, LegacyAlertOptions options)`

Только сервер и Unity-поток. Отправляет клиенту уведомление и возвращает bool постановки в очередь; подтверждения отображения нет. Используйте peer из context.UI.Clients.

```csharp
foreach (var peer in context.UI.Clients)
    LegacyAlerts.SendTo(peer, new LegacyAlertOptions { Message="Server notice", BlockInput=false });
```


## Локальные и сетевые ограничения

Статические локальные Show/ShowLocalized/Small/Large/Hint допускают вызов из рабочего потока и ставят уведомление в очередь. Локальная очередь хранит 32 элемента, вытесняя старейший. Контекстные вызовы требуют Unity-потока. Сетевой JSON ограничен 16 КиБ UTF-8; клиент должен поддерживать Native UI API. Для русского языка используются непустые *Ru поля, иначе основной текст.

---

[API index](README.md)
