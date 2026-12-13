[Русский](../../ru-RU/dev-docs/PluginTransport_RU.md) | [English](../../en-US/dev-docs/PluginTransport_EN.md) | [中文](../../zh-CN/dev-docs/PluginTransport_ZH.md)

# Plugin Transport API (PTAPI)

`context.Network` (`ILegacyNetworkService`) предоставляет именованные GUID-ом каналы между совместимыми плагинами и расширение CarXml.

## Готовность и адресация

| Member | Описание |
|---|---|
| IsServer | Активна серверная сторона UNet. |
| IsReady | Есть хотя бы один совместимый peer для этого плагина. |
| Peers | Снимок совместимых соединений; не храните peer после разрыва. |

```csharp
if (context.Network.IsReady)
    foreach (var peer in context.Network.Peers)
        context.Logger.LogInfo(peer.ConnectionId);
```
Соединение доступно после согласования capabilities. На клиенте null-адрес означает сервер; на сервере укажите peer явно. В host-режиме явно передавайте peer сервера для клиентского запроса. Для серверных UI-вызовов используйте `context.UI.Clients`, а не этот список: UI не требует одинаковый GUID плагина у клиента.


### `OpenChannel(ushort messageId, Action<LegacyNetworkMessage> receive = null, Func<LegacyNetworkMessage, byte[]> request = null)`

Возвращает `ILegacyNetworkChannel`. messageId ненулевой и уникален внутри контекста. receive обрабатывает сообщения Send; request синхронно возвращает ответ на RPC. Регистрация хранится до Dispose канала/контекста. Повторно используйте канал для непрерывного обмена.

```csharp
var channel = context.Network.OpenChannel(10,
    receive: message => context.Logger.LogInfo(message.Payload.Length),
    request: message => new byte[] { 1 });
```


### `Send(byte[] payload, LegacyNetworkPeer peer = null)`

Возвращает bool: пакет поставлен в очередь. false означает отсутствие совместимого адресата, исчерпание бюджета или ошибку отправки. true не подтверждает обработку.

```csharp
bool queued = channel.Send(new byte[] { 5 });
```


### `Broadcast(byte[] payload)`

Только сервер: отправляет всем совместимым клиентам и возвращает число успешных постановок в очередь.

```csharp
int sent = channel.Broadcast(new byte[] { 7 });
```


### `RequestAsync(byte[] payload, LegacyNetworkPeer peer = null, float timeoutSeconds = 10f, CancellationToken cancellation = default)`

Возвращает Task<byte[]> ответа. Тайм-аут 0.1–120 с. Отсутствие peer, переполнение очереди или неверные аргументы дают исключение при вызове; ошибка удалённого обработчика, разрыв или истечение срока завершают Task ошибкой; отмена прекращает локальное ожидание, не удалённую операцию.

```csharp
byte[] answer = await channel.RequestAsync(new byte[] { 6 }, timeoutSeconds: 5);
```


### `Dispose()`

Закрывает канал и отменяет его ожидающие запросы. MessageId можно зарегистрировать снова.

```csharp
channel.Dispose();
```


## ILegacyNetworkChannel.MessageId

Номер канала (ushort), заданный при OpenChannel; только чтение.
```csharp
ushort id = channel.MessageId;
```


## Данные сообщения

| Type | Members | Значение |
|---|---|---|
| LegacyNetworkEnvelope | PluginId, MessageId, ProtocolVersion, Payload | Идентификаторы заполняются BCL из контекста; Payload — byte[]. |
| LegacyNetworkMessage | Sender, Envelope, IsServer, Payload | IsServer — сторона обработчика, Payload — сокращение Envelope.Payload. |
| LegacyNetworkPeer | ConnectionId, Player, IsServer | Player доступен на сервере после согласования; IsServer означает удалённый сервер. |


## Проверки и ограничения

Все обработчики работают в Unity-потоке. До выполнения серверного действия проверяйте message.IsServer, размер и содержимое Payload, права Sender.Player и принадлежность объекта. Данные не сериализуются автоматически: выберите собственный формат.
| Ограничение | Значение |
|---|---|
| Payload | 16 KiB |
| Каналы / ожидающие RPC на внешний контекст | 64 / 64 |
| Бюджет соединения | 120 messages/s; 128 KiB/s |
| Разовый burst | 240 messages; 256 KiB |
Транспорт надёжный. Неизвестный удалённый канал приводит к тайм-ауту RPC; зарегистрированный канал без request-обработчика возвращает ошибку. ClientOnly/ServerOnly не открывают совместимые клиент-серверные каналы. Логически отключённый плагин не участвует в обмене.


### `ExtendCarXml(Func<CarControl, string> write, Action<CarControl, string> read)`

Регистрирует одного писателя/читателя на контекст и возвращает IDisposable. write вызывается после CarSaveLoad.SaveXml, read — после CarSaveLoad.Load, включая локальное и сетевое чтение. Возвращайте null для отсутствующих данных. Читатель получает только совместимый протокол своего GUID.

Для работы в онлайне сервер должен зарегистрировать читатель с тем же GUID плагина и протоколом плагина. Данные без совместимого серверного читателя отклоняются до пересылки. Для непрерывного общения используйте каналы PTAPI.

```csharp
var extension = context.Network.ExtendCarXml(
    write: car => "custom-state",
    read: (car, text) => { if (text == "custom-state") context.Logger.LogInfo(car.name); });
extension.Dispose();
```

Данные плагина ограничены 4096 байтами UTF-8, весь контейнер — 16384 байтами XML. Регистрация не запускает периодическое сохранение/отправку автомобиля.

---

[API index](README.md)
