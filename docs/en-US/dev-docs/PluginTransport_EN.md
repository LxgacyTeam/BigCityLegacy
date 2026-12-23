[Русский](../../ru-RU/dev-docs/PluginTransport_RU.md) | [English](../../en-US/dev-docs/PluginTransport_EN.md) | [中文](../../zh-CN/dev-docs/PluginTransport_ZH.md)

# Plugin Transport API (PTAPI)

`context.Network` (`ILegacyNetworkService`) provides GUID-scoped channels between compatible plugins and CarXml extensions.

## Readiness and addressing

| Member | Description |
|---|---|
| IsServer | UNet server is active. |
| IsReady | At least one compatible peer exists for this plugin. |
| Peers | Snapshot of compatible sessions; do not reuse peers after disconnect. |

```csharp
if (context.Network.IsReady)
    foreach (var peer in context.Network.Peers)
        context.Logger.LogInfo(peer.ConnectionId);
```
Peers become available after capability negotiation. On clients, a null destination means the server; servers must specify a peer. On hosts, explicitly pass the upstream server peer for client requests. For remote UI use `context.UI.Clients`, which does not require the same client plugin GUID.


### `OpenChannel(ushort messageId, Action<LegacyNetworkMessage> receive = null, Func<LegacyNetworkMessage, byte[]> request = null)`

Returns an `ILegacyNetworkChannel`. messageId must be nonzero and unique within the context. receive handles Send messages; request synchronously returns RPC bytes. Registration lasts until channel/context disposal. Reuse the channel for continuous updates.

```csharp
var channel = context.Network.OpenChannel(10,
    receive: message => context.Logger.LogInfo(message.Payload.Length),
    request: message => new byte[] { 1 });
```


### `Send(byte[] payload, LegacyNetworkPeer peer = null)`

Returns whether a packet was queued. false indicates no compatible peer, exhausted budget, or send failure. true is not a processing acknowledgement.

```csharp
bool queued = channel.Send(new byte[] { 5 });
```


### `Broadcast(byte[] payload)`

Server only: sends to compatible clients and returns the queued recipient count.

```csharp
int sent = channel.Broadcast(new byte[] { 7 });
```


### `RequestAsync(byte[] payload, LegacyNetworkPeer peer = null, float timeoutSeconds = 10f, CancellationToken cancellation = default)`

Returns the response Task<byte[]>. Timeout: 0.1–120 s. Missing peers, a full queue, or invalid arguments throw at invocation; remote handler errors, disconnects, or timeout fault the Task. Cancellation stops local waiting, not a remote operation.

```csharp
byte[] answer = await channel.RequestAsync(new byte[] { 6 }, timeoutSeconds: 5);
```


### `Dispose()`

Closes the channel and cancels its pending requests. Its MessageId can then be registered again.

```csharp
channel.Dispose();
```


## ILegacyNetworkChannel.MessageId

Read-only ushort channel ID supplied to OpenChannel.
```csharp
ushort id = channel.MessageId;
```


## Message data

| Type | Members | Meaning |
|---|---|---|
| LegacyNetworkEnvelope | PluginId, MessageId, ProtocolVersion, Payload | BCL fills identity and protocol from the context; Payload is byte[]. |
| LegacyNetworkMessage | Sender, Envelope, IsServer, Payload | IsServer describes the handling side; Payload aliases Envelope.Payload. |
| LegacyNetworkPeer | ConnectionId, Player, IsServer | Player is available on the server after negotiation; IsServer identifies an upstream server. |


## Validation and limits

Handlers run on the Unity thread. Before server actions, validate message.IsServer, payload size/content, Sender.Player permissions, and object ownership. Choose your own payload serialization.
| Limit | Value |
|---|---|
| Payload | 16 KiB |
| Channels / pending RPCs per external context | 64 / 64 |
| Connection budget | 120 messages/s; 128 KiB/s |
| Burst allowance | 240 messages; 256 KiB |
Transport is reliable. An unregistered remote channel causes an RPC timeout; a registered channel without request handling returns an error. ClientOnly/ServerOnly do not have compatible client/server channels. Logically disabled plugins cannot exchange messages.


### `ExtendCarXml(Func<CarControl, string> write, Action<CarControl, string> read)`

Registers one writer/reader per context and returns IDisposable. write runs after CarSaveLoad.SaveXml; read after CarSaveLoad.Load, including local and network loading. Return null for no data. Readers receive only compatible data for their GUID.

For online use, the server must register a reader with the same plugin GUID and plugin protocol. Payloads without a compatible server reader are rejected before relaying. Use PTAPI channels for continuous communication.

```csharp
var extension = context.Network.ExtendCarXml(
    write: car => "custom-state",
    read: (car, text) => { if (text == "custom-state") context.Logger.LogInfo(car.name); });
extension.Dispose();
```

Plugin data is limited to 4096 UTF-8 bytes; the complete extension container to 16384 XML bytes. Registration does not periodically save or send cars.

---

[API index](README.md)
