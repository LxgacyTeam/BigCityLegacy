# BCL 内部 API

本页介绍维护 BCL 源码时使用的集成接口。插件通过 `ILegacyPluginContext` 使用 `BigCityLegacy.Api` 的公开契约，通过上下文注册命令、订阅与通道。BCL 的补丁和服务使用下列内部入口。

## 上下文生命周期

`LegacyPluginApiHost` — Plugin API 的上下文宿主。`BigCityLegacyPlugin` 在启动时初始化，在 `Update` 中处理任务，并在卸载时关闭。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Initialize()` / `CheckThread()` | 记录 Unity 线程并检查调用线程。创建上下文和调用服务时使用此检查。 |
| `Create(owner)` / `Describe(owner)` | 创建或返回已加载 BepInEx 插件的上下文。`Describe` 从元数据及特性中读取 GUID、版本、功能级别和协议。公开工厂调用 `Create`。 |
| `CreateInternal(owner)` / `InternalContext` | 创建并提供 BCL 自己的上下文，用于注册内置快捷键和远程 UI 通道。`Find(guid)` 按 GUID 查找上下文，也包括 BCL。 |
| `Declarations(includeDisabled)` | 枚举仍启用的 BepInEx 组件的 API 声明，包括尚未创建上下文的插件。能力报告和服务器准入规则使用这些声明。 |
| `Invoke(owner, action)` / `CancelJobs(owner)` | 在 Unity 线程执行操作或将其加入队列。`CancelJobs` 在释放上下文时取消待执行任务。调度时优先处理内部任务。 |
| `Tick()` / `Shutdown()` | 清理已禁用组件的上下文，处理调度队列与 PTAPI 定时器。`Shutdown` 释放所有上下文并结束传输会话。 |
| `Authoritative(action)` | 将同步游戏操作标记为 BCL 操作，例如服务器的 `kill` 命令。此时拒绝外部 `context.Game` 的重入修改，并跳过此路径中的外部 `BeforeDamage` 处理器。 |

[源文件 LegacyPluginApiHost](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginApiHost.cs)

## GEAPI 事件分发

`LegacyGameEventBus` — 连接游戏方法补丁与 `context.Events` 类型化订阅的分发器。事件键由 BCL 定义。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Subscribe<T>(owner, key, handler, priority)` | 注册处理器并返回可释放的订阅。内部上下文优先于外部上下文，同优先级按注册顺序执行。 |
| `Emit<T>(key, args, filter)` | 在 Unity 线程将同一个参数对象传给匹配的订阅者。补丁可在调用后读取更新后的参数。PTAPI 通过 `filter` 仅通知兼容的上下文。 |
| `Control(control)` / `Life(control, key)` | 为控制对象附加网络侧标记，并分发至玩家或车辆事件组。生命周期补丁用 `Life` 处理生成、移除与修复。 |
| `BeforeChat(player, ref text)` | 在服务器接受聊天消息之前发布事件并应用订阅结果。如果消息被取消或修改后的文本无效，则返回 `false`。 |

[源文件 LegacyGameEventBus](../../../src/BigCityLegacy/API/LegacyGameEvents.cs)

## PTAPI 会话与通道

`LegacyPluginTransport` — `context.Network` 底层的传输服务。UNet 生命周期补丁启动传输，准入流程传递已批准的连接，API 宿主处理定时器。

| 方法 | 用途及调用位置 |
| --- | --- |
| `StartServer()` / `StartClient(client)` | 在相应网络侧注册 BCL 处理器。`StopServer()` 和 `StopClient()` 结束该侧会话与待处理请求。 |
| `Admit(connect, records, apiVersion)` / `Forget(connection)` | 将已批准且传输版本受支持的连接与其能力记录关联。`Forget` 在断开连接时移除会话。 |
| `Peers(owner)` / `Open(owner, id, receive, request)` | 列出与上下文所有者兼容且已就绪的会话，并按插件 GUID 和 ID 注册通道。`Open` 实现公开的 `OpenChannel`。 |
| `Send(channel, peer, kind, correlation, payload)` / `Request(channel, peer, payload, timeout, cancellation)` | 发送消息，或跟踪 RPC 直至收到响应、超时或取消。`ILegacyNetworkChannel` 的实现使用这两个方法。 |
| `Remove(channel)` / `CancelContext(owner)` / `Tick()` | 关闭单个通道或某个上下文的所有通道，并取消其待处理 RPC。`Tick` 处理会话协商和请求超时。 |

[源文件 LegacyPluginTransport](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginTransport.cs)

## 能力协商

`LegacyApiCapabilities` — 在连接报告与 PTAPI 握手中交换的 Plugin API 元数据。服务器据此评估准入与通道兼容性。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Records()` | 汇集本地 API 声明和 Activation API 当前状态，用于生成报告和服务器的 PTAPI 协商响应。 |
| `EncodeBytes(records, transportVersion)` / `DecodeBytes(bytes, out transportVersion)` | 编码及解码能力列表，并校验尺寸、格式版本和记录字段。 |
| `Apply(value, plugins, out transportVersion)` | 根据 GUID 和启用状态，将能力扩展合并到已安装插件列表中。`LegacyPluginManifest` 在解析客户端报告时调用。 |

[源文件 LegacyApiCapabilities](../../../src/BigCityLegacy/Core/PluginApi/LegacyApiCapabilities.cs)

## UI 与快捷键注册

`LegacyNativeUI` — Native UI 的注册实现。保存快捷键绑定并连接管理器、启动器和游戏键盘设置。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Initialize()` / `Register(owner, id, title, action, keys, …)` | 注册内置命令和上下文所有者的组合键。`RegisterHotkey` 调用此方法。BCL 内部绑定显示在游戏键盘设置中。 |
| `Resolve()` / `BeginCapture(binding)` / `Tick()` | 处理快捷键冲突、启动重新绑定并轮询输入。`Tick` 在按键录制之外调用匹配的操作。 |
| `IsHeld(id)` | 判断内置组合键是否仍按住。快捷地图据此区分短按与长按。 |
| `EnsureMenu(owner)` / `HasSettings(guid)` / `HasControls(guid)` | 确保菜单条目存在并查询可用内容。插件管理器据此显示设置按钮与控制页。 |
| `DrawControls(guid, area)` / `Draw()` | 在管理器中绘制快捷键和启动器可见性选项。GUI 宿主通过 `Draw` 显示启动器及冲突提示。 |

[源文件 LegacyNativeUI](../../../src/BigCityLegacy/API/LegacyNativeUI.cs)

## 远程对话框与提示

`LegacyNativeUINetwork` — 为公开 Native UI 远程方法提供 BCL 内部通道。该通道归 BCL 所有，接收方只需完成 BCL 协商。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Initialize()` | 打开通道，并在客户端断开时清理与其相关的待处理对话框。 |
| `Alert(peer, alert)` / `Dialog(owner, peer, options, timeout)` | 在客户端显示提示或对话框。`Dialog` 返回包含玩家回答的任务，并将预期响应与对应会话绑定。 |
| `Tick()` | 等待超时或所有者上下文释放时结束待处理对话框。由 BCL 更新循环调用。 |

[源文件 LegacyNativeUINetwork](../../../src/BigCityLegacy/Core/PluginApi/LegacyNativeUINetwork.cs)

## CarXml 扩展

`LegacyCarXmlExtensions` — 车辆调校文档的扩展注册机制。公开的 `context.Network.ExtendCarXml` 在此注册回调。

| 方法 | 用途及调用位置 |
| --- | --- |
| `Register(owner, write, read)` | 为每个上下文注册一组读写回调并返回可释放的注册对象。 |
| `Write(car, document)` / `Read(car, xml)` | 将插件数据保存到 `BCLPluginData`，并按 GUID 和协议交给相应读取器。由 CarXml 保存及应用流程调用。 |
| `SupportsReader(guid, protocol)` | 检查是否存在匹配的读取器。服务器校验扩展节时使用。 |

[源文件 LegacyCarXmlExtensions](../../../src/BigCityLegacy/Core/PluginApi/LegacyCarXmlExtensions.cs)

## 服务器数据校验

`LegacySyncXmlValidation` 校验原版外观与调校文档。服务器在应用和转发这些数据之前执行校验。

| 方法 | 用途及调用位置 |
| --- | --- |
| `LegacySyncXmlValidation.AcceptOnServer(xml, car)` | 根据 `noXmlValidation` 设置决定是否执行校验。用于原版 PlayerXml、CarXml 以及完成分块重组的 CarXml。 |
| `LegacySyncXmlValidation.Accept(xml, car)` | 解析 XML 并校验文档类型、结构与大小限制。数据无效时返回 `false`。 |
| `LegacyAdmissionConfig.Initialize()` / `Reload()` | 服务器启动时加载 `PluginsPolicy.json` 和 `Alerts.toml`。`reloadcfg` 调用 `Reload`，两个文件都读取成功后才一起替换配置。 |

[LegacySyncXmlValidation](../../../src/BigCityLegacy/Core/Networking/LegacySyncXmlValidation.cs) · [LegacyAdmissionConfig](../../../src/BigCityLegacy/Server/Plugins/LegacyAdmissionConfig.cs)

## 活动文件与运行时数据库

`LegacyEventFiles` — 服务器和 LegacyEventEditor 共用的活动文件层。`LegacyEventsConfig` 构建游戏的活动列表。

| 方法 | 用途及调用位置 |
| --- | --- |
| `LegacyEventFiles.DirectoryPath` / `Load(directory, legacyCollection)` | 解析活动根目录并读取分类。`Load` 跳过模式与分类不匹配或标识重复的文件。 |
| `LegacyEventFiles.Migrate(directory, legacyCollection)` / `SafeName(name)` | 将旧版合并文件 `Events.json` 拆为单项文件，并转换为合法文件名。保留原文件。 |
| `LegacyEventsConfig.TryLoadAndBuild()` / `ReloadAndBuild()` | 将 JSON 定义构建成服务器运行时的 `EventsList`。`reloadcfg` 通过 `ReloadAndBuild` 重建列表。 |
| `LegacyRaceXmlNetwork.Prepare(race, xml)` / `Observe(race)` / `Resolve(race)` | 准备待传输的赛道数据，跟踪客户端同步，并在打开或加入活动时返回解析完成的 XML。跑酷使用同一流程。 |

[源文件 LegacyEventFiles](../../../src/BigCityLegacy/Events/LegacyEventFiles.cs) · [LegacyEventsConfig](../../../src/BigCityLegacy/Events/LegacyEventsConfig.cs) · [LegacyRaceXmlNetwork](../../../src/BigCityLegacy/Core/Networking/LegacyRaceXmlNetwork.cs)

[公开 Plugin API](PluginAPI_ZH.md)
