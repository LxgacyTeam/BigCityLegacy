[Русский](../../ru-RU/dev-docs/LegacyDialogs_RU.md) | [English](../../en-US/dev-docs/LegacyDialogs_EN.md) | [中文](../../zh-CN/dev-docs/LegacyDialogs_ZH.md)

# Dialogs / restart

`LegacyDialogs` получает подтверждение пользователя. Возвращаемый bool — выбор кнопки, а не разрешение на серверное действие. Пространство имён: `BigCityLegacy.Api`.

## LegacyDialogOptions

| Field | Default | Описание |
|---|---|---|
| Title / TitleRu | "" / null | Заголовок / перевод; до 160 символов. |
| Message / MessageRu | "" / null | Текст / перевод; до 8000 символов. |
| NoBtnText / NoBtnTextRu | null | Подпись отрицательной кнопки / перевод; до 80 символов. Пустое значение использует штатную подпись. |
| YesBtnText / YesBtnTextRu | null | Подпись подтверждения / перевод; до 80 символов. |
| NoBtnType / YesBtnType | Normal | LegacyDialogButtonType: Normal, Green, Danger |
| BlockInput | true | Блокировать игровой ввод; false сохраняет взаимодействие с диалогом без блокировки игры. |


### `LegacyDialogs.ShowAsync(LegacyDialogOptions options)`

Ставит локальный диалог в очередь и возвращает Task<bool>. true — подтверждение; false — отказ/закрытие. Null запрещён. Статический локальный вызов допускает рабочий поток.

```csharp
bool accepted = await LegacyDialogs.ShowAsync(new LegacyDialogOptions {
    Title="Delete item", Message="Delete this item?",
    YesBtnText="Delete", YesBtnType=LegacyDialogButtonType.Danger
});
```


### `LegacyDialogs.Show(LegacyDialogOptions options, Action<bool> completed)`

Callback-форма локального диалога. completed вызывается в Unity-потоке. Передайте ненулевой callback.

```csharp
LegacyDialogs.Show(new LegacyDialogOptions { Message="Continue?" },
    accepted => context.Logger.LogInfo(accepted));
```


### `LegacyDialogs.ShowAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120)`

Только сервер и Unity-поток. Ожидает ответ указанного BCL-клиента. Допустимый тайм-аут 1..3600 с. Для привязки ожидания к плагину используйте context.UI.DialogAsync(peer,...).

```csharp
bool accepted = await LegacyDialogs.ShowAsync(peer,
    new LegacyDialogOptions { Message="Join this event?" }, timeoutSeconds: 30);
```


## Ошибки и ограничения

Не используйте Result/Wait в Unity-потоке. Локальная очередь — 32 диалога, переполнение даёт InvalidOperationException. Сеть — максимум 64 ожидающих диалога и JSON до 16 КиБ UTF-8. Разрыв/невозможность отправки и тайм-аут завершают Task ошибкой; это не false. Клиенту не нужен вызывающий плагин, но необходим поддерживаемый Native UI API. После await при необходимости используйте context.InvokeAsync для работы с Unity.


## Перезапуск игры

`LegacyGame`


### `LegacyGame.RestartAsync(bool confirm = true)`

Возвращает Task<bool>. По умолчанию сначала запрашивает подтверждение; отказ возвращает false. Без подтверждения начинает перезапуск сразу. Не вызывайте перезапуск внутри Enable/Disable Activation API.

```csharp
bool started = await LegacyGame.RestartAsync(confirm: true);
```


## LegacyGame.IsRestarting

Read-only bool: перезапуск уже выполняется.
```csharp
if (!LegacyGame.IsRestarting) await LegacyGame.RestartAsync();
```

---

[API index](README.md)
