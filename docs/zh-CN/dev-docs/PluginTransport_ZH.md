[Русский](../../ru-RU/dev-docs/PluginTransport_RU.md) | [English](../../en-US/dev-docs/PluginTransport_EN.md) | [中文](../../zh-CN/dev-docs/PluginTransport_ZH.md)

# Plugin Transport API (PTAPI)

`context.Network` 提供按 GUID 隔离的兼容插件通道和 CarXml 扩展。

## 就绪状态与寻址

| Member | 说明 |
|---|---|
| IsServer | UNet 服务器已激活。 |
| IsReady | 该插件至少有一个兼容 peer。 |
| Peers | 兼容会话快照，断线后不可复用 peer。 |

```csharp
if (context.Network.IsReady)
    foreach (var peer in context.Network.Peers)
        context.Logger.LogInfo(peer.ConnectionId);
```
能力协商后 peer 才可用。客户端 null 表示服务器，服务器必须指定 peer。Host 模式下客户端请求需显式传入上游服务器 peer。远程 UI 使用 `context.UI.Clients`，无需客户端具有相同插件 GUID。


### `OpenChannel(ushort messageId, Action<LegacyNetworkMessage> receive = null, Func<LegacyNetworkMessage, byte[]> request = null)`

返回通道，messageId 必须非零且在上下文中唯一。receive 处理 Send 消息；request 同步返回 RPC 数据。通道或上下文释放前注册有效，可复用于持续通信。

```csharp
var channel = context.Network.OpenChannel(10,
    receive: message => context.Logger.LogInfo(message.Payload.Length),
    request: message => new byte[] { 1 });
```


### `Send(byte[] payload, LegacyNetworkPeer peer = null)`

返回是否入队；false 表示无兼容 peer、超预算或发送失败。true 不表示已处理。

```csharp
bool queued = channel.Send(new byte[] { 5 });
```


### `Broadcast(byte[] payload)`

仅服务器：向兼容客户端广播，返回成功入队的数量。

```csharp
int sent = channel.Broadcast(new byte[] { 7 });
```


### `RequestAsync(byte[] payload, LegacyNetworkPeer peer = null, float timeoutSeconds = 10f, CancellationToken cancellation = default)`

返回响应 Task<byte[]>，超时为 0.1–120 秒。无 peer、队列已满或参数无效会立即抛异常；远端错误、断线或超时使 Task 失败；取消仅停止本地等待。

```csharp
byte[] answer = await channel.RequestAsync(new byte[] { 6 }, timeoutSeconds: 5);
```


### `Dispose()`

关闭通道并取消等待请求，此后可重新注册相同 MessageId。

```csharp
channel.Dispose();
```


## ILegacyNetworkChannel.MessageId

OpenChannel 指定的只读 ushort 通道编号。
```csharp
ushort id = channel.MessageId;
```


## 消息数据

| Type | Members | 含义 |
|---|---|---|
| LegacyNetworkEnvelope | PluginId, MessageId, ProtocolVersion, Payload | BCL 从上下文填充标识和协议；Payload 为 byte[]。 |
| LegacyNetworkMessage | Sender, Envelope, IsServer, Payload | IsServer 是处理侧，Payload 为 Envelope.Payload 的别名。 |
| LegacyNetworkPeer | ConnectionId, Player, IsServer | Player 在服务器协商后可用，IsServer 表示远端服务器。 |


## 验证与限制

回调在 Unity 主线程执行。服务器操作前须验证处理侧、数据大小/内容、玩家权限与对象归属。Payload 序列化格式由插件定义。
| 限制 | 值 |
|---|---|
| Payload | 16 KiB |
| 每个外部上下文通道/等待 RPC | 64 / 64 |
| 连接预算 | 120 messages/s; 128 KiB/s |
| 突发容量 | 240 messages; 256 KiB |
传输可靠。远端通道未注册会超时，已注册但无 request 处理器会返回错误。ClientOnly/ServerOnly 无兼容客户端/服务器通道，逻辑禁用插件不可通信。


### `ExtendCarXml(Func<CarControl, string> write, Action<CarControl, string> read)`

每个上下文注册一对写入/读取回调，返回 IDisposable。write 在 SaveXml 后执行，read 在 Load 后执行，涵盖本地与网络加载。无数据返回 null，仅读取本 GUID 的兼容协议数据。

在线使用时，服务器必须注册 GUID 和插件协议均匹配的读取回调。没有兼容服务器读取器的数据会在转发前被拒绝。持续通信应使用 PTAPI 通道。

```csharp
var extension = context.Network.ExtendCarXml(
    write: car => "custom-state",
    read: (car, text) => { if (text == "custom-state") context.Logger.LogInfo(car.name); });
extension.Dispose();
```

每插件数据不超过 4096 UTF-8 字节，整个扩展容器不超过 16384 XML 字节。注册本身不定期保存或发送车辆。

---

[API index](README.md)
