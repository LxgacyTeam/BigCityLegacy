[Русский](../../ru-RU/dev-docs/PluginAPI_RU.md) | [English](../../en-US/dev-docs/PluginAPI_EN.md) | [中文](../../zh-CN/dev-docs/PluginAPI_ZH.md)

# Plugin API

Plugin API 提供 BCL 游戏事件、网络与 UI 接口。命名空间为 `BigCityLegacy.Api`，面向 PC 9.4 的 BCL 完整模式。

## 参考分类

- [PTAPI](PluginTransport_ZH.md)
- [GEAPI](GameEvents_ZH.md)
- [Native UI](NativeUI_ZH.md)
- [Activation](LegacyPluginActivation_ZH.md)
- [Repository manifests](PluginManager_ZH.md)

[BCL 内部 API 参考](InternalAPI_ZH.md)介绍这些服务的实现、生命周期和调用位置。

## 声明插件

```csharp
using BepInEx;
using BigCityLegacy.Api;

[BepInPlugin("com.example.sample", "Sample", "1.0.0")]
[BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
[LegacyPluginApi(7, LegacyPluginFeatureLevel.ClientOptional)]
public sealed class Plugin : BaseUnityPlugin
{
    private ILegacyPluginContext context;
    private void Awake() => context = LegacyPluginApi.CreateContext(this);
    private void OnDestroy() => context?.Dispose();
}
```
插件类必须直接声明 `LegacyPluginApiAttribute(protocolVersion, featureLevel, apiProtocolVersion = LegacyPluginApi.ProtocolVersion)`。前者是插件自身的正整数协议版本，后者是编译时写入程序集的 BCL API 契约版本。


### `LegacyPluginApi.CreateContext(BaseUnityPlugin plugin)`

为已加载的 BepInEx 实例返回上下文；重复调用复用存活的上下文。不支持的协议、缺少声明或 GUID 被其它实例占用会失败。必须在 Unity 主线程调用。

```csharp
context = LegacyPluginApi.CreateContext(this);
```


## 上下文属性

| Member | Type | 用途 |
|---|---|---|
| Plugin | LegacyPluginDescriptor | 只读 GUID、名称、产品版本、API/插件协议和功能级别。 |
| Logger | ManualLogSource | 插件日志。 |
| Settings | ILegacySettingsService | Bind<T>, Save |
| Storage | ILegacyPluginStorage | DirectoryPath, Read, Write, Exists, Delete |
| Events | ILegacyGameEvents | GEAPI |
| Game | ILegacyGameActions | [游戏对象查找与操作](GameEvents_ZH.md) |
| Network | ILegacyNetworkService | PTAPI |
| UI | ILegacyUiService | Native UI |
| IsDisposed | bool | 上下文已释放。 |
| IsDedicatedServer | bool | 以专用服务器运行；本地 UI 不可用。 |


### `context.InvokeAsync(Action action)`

返回在 Unity 主线程执行操作的 Task。后台工作结束后使用；主线程立即执行且可能抛异常；排队操作异常传递至 Task，释放上下文会取消未执行任务。

```csharp
await context.InvokeAsync(() => context.Logger.LogInfo("Background work finished"));
```


### `context.Dispose()`

移除订阅和 UI 注册、关闭通道并取消等待的 RPC/任务。可重复释放。Unity 组件销毁或禁用时 BCL 也会释放上下文；插件须自行管理其它资源和协程。

```csharp
private void OnDestroy() => context?.Dispose();
```


## 线程与生命周期

工厂、服务、Dispose 及事件/网络回调均在 Unity 主线程调用；不要使用 `.Result` 或 `.Wait()` 阻塞。Logger 可用于后台日志。重新启用 Unity 组件时重新创建上下文和注册。Activation API 的逻辑禁用保留上下文，由插件自行停止功能并保留设置。


## 设置服务

`context.Settings`


### `Bind<T>(section, key, defaultValue, description = "")`

返回所属插件 ConfigFile 的 `ConfigEntry<T>`。

```csharp
var enabled = context.Settings.Bind("General", "Enabled", true, "Enable this feature");
enabled.Value = false;
```


### `Save()`

保存插件 ConfigFile。

```csharp
context.Settings.Save();
```


## 文件存储

`context.Storage.DirectoryPath` 是 `BigCityLegacy/plugin-data` 下按 GUID 分配的目录。单文件不超过 16 MiB，文件名不超过 120 个字符且不可包含路径。首次写入创建目录，方法同步执行。


### `Write(string file, byte[] bytes)`

完整写入文件，拒绝 null 或超限数据。

```csharp
context.Storage.Write("state.bin", new byte[] { 1, 2 });
```


### `Read(string file)`

读取 byte[]，文件缺失或 IO 错误会抛出。

```csharp
byte[] state = context.Storage.Read("state.bin");
```


### `Exists(string file)`

检查文件是否存在。

```csharp
bool exists = context.Storage.Exists("state.bin");
```


### `Delete(string file)`

删除文件。

```csharp
context.Storage.Delete("state.bin");
```


## 版本与功能级别

BCL 产品版本、原生网络协议、API 协议和插件协议互相独立。目前 `LegacyPluginApi.ProtocolVersion` 和 `TransportProtocolVersion` 均为 1，PTAPI 要求插件协议匹配。
| FeatureLevel | 行为 |
|---|---|
| ServerOnly | 无需客户端插件，不提供客户端/服务器 PTAPI 通道。 |
| ClientOptional | 为兼容 BCL 客户端提供额外功能，插件可选。 |
| ClientRequired | 已激活的服务器插件要求兼容且已激活的客户端能力。 |
| ClientOnly | 服务器不自动要求该插件，PTAPI 禁用。 |


## PluginsPolicy.json

每个 GUID 的优先级为显式 hardlist/blacklist → featureOverrides → 服务器代码声明。显式列表采用存在性、版本和激活检查；API 兼容性检查请使用 featureOverrides。
```json
{
  "featureOverrides": [
    { "guid": "com.example.sample", "featureLevel": "ClientRequired", "protocolVersion": 7 }
  ]
}
```
ClientRequired 覆盖可要求服务器未安装的插件；省略 protocolVersion 时允许受支持 API 的任意正整数插件协议。覆盖不会改变 ClientOnly/ServerOnly 代码或启用其 PTAPI。即使 allowClientsWithoutManifest=true，自动 ClientRequired 仍要求 API 元数据。禁用 PluginsPolicy/Alerts 会禁用此准入要求。能力变化后须重连，允许原版客户端也不绕过原生协议检查。


## 可编译示例

[Plugin.cs](../../en-US/dev-docs/examples/PluginApi/Plugin.cs)
```powershell
dotnet build docs/en-US/dev-docs/examples/PluginApi/PluginApiExample.csproj -c Release -p:GameDir="R:/BigCityLegacy/prod_game" -p:BigCityLegacyDll="R:/BigCityLegacy/BigCityLegacy/bin/Release/BigCityLegacy.dll"
```
请替换游戏和 BCL DLL 路径。不会复制游戏依赖，网络示例需在两端安装。

---

[API index](README.md)
