[Русский](../../ru-RU/dev-docs/LegacyPluginActivation_RU.md) | [English](../../en-US/dev-docs/LegacyPluginActivation_EN.md) | [中文](../../zh-CN/dev-docs/LegacyPluginActivation_ZH.md)

# Plugin Activation API

Activation API 允许管理器和服务器策略请求启用/禁用已加载插件功能，命名空间为 BigCityLegacy.Api。

## 声明支持

主类需直接声明 LegacyPluginActivationAttribute 并实现 ILegacyPluginActivation，缺少任意一项或 Supported=false 表示不支持，RequiresRestart 默认 true。
```csharp
[LegacyPluginActivation(RequiresRestart = false)]
public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
{
    private BepInEx.Configuration.ConfigEntry<bool> enabledSetting;
    private bool active;
    public bool IsEnabled => active;
    private void Awake() {
        enabledSetting = Config.Bind("General", "Enabled", true);
        if (enabledSetting.Value) Enable();
    }
    public void Enable() { enabledSetting.Value = true; active = true; }
    public void Disable() { enabledSetting.Value = false; active = false; }
}
```
需补充实际功能启动/停止逻辑。方法和 getter 在主线程同步调用。若需可重新启用并显示设置，应保持 Unity 组件存活。


## ILegacyPluginActivation

| Member | 契约 |
|---|---|
| IsEnabled | 当前进程真实状态。 |
| Enable() | 保存 true；RequiresRestart=false 时需在返回前启用。 |
| Disable() | 保存 false；RequiresRestart=false 时需在返回前禁用。 |
RequiresRestart=true 时 IsEnabled 在重启前保持真实状态，Enable/Disable 仅保存目标状态。不要在方法内重启，由 BCL 应用整个批次。


### `LegacyPlugins.GetStatus(string pluginGuid)`

返回 LegacyPluginStatus，GUID 不区分大小写且不可为空，先检查 Installed 和 SupportsActivation 再检查 IsEnabled。

```csharp
var status = LegacyPlugins.GetStatus("com.example.sample");
if (status.Installed && status.SupportsActivation) Logger.LogInfo(status.IsEnabled);
```


## LegacyPluginStatus

| Members | 含义 |
|---|---|
| Guid, Name, Version | 插件标识。 |
| Installed, SupportsActivation | 已安装且显式支持契约。 |
| IsEnabled, RequiresRestart | 当前状态及重启要求。 |


### `LegacyPlugins.SetEnabledAsync(string pluginGuid, bool enabled, bool confirm = true)`

返回 Task<bool>，确认后在主线程调用并按需重启。false 为用户拒绝，true 为已应用或接受重启尝试。不支持、插件变化或方法异常会失败。

```csharp
bool applied = await LegacyPlugins.SetEnabledAsync("com.example.sample", false);
```


## 服务器策略

激活标记仅适用于支持该契约的插件。在混合清单中，已安装但不支持 Activation API 的插件视为已启用。尝试切换前请检查 `SupportsActivation`。

hardlist/blacklist 的 controlByStatus 检查支持插件的真实激活状态，否则仅检查安装。hardlist 提议启用，blacklist 提议禁用，版本约束仍有效。功能级别和策略优先级见 Plugin API。
```json
{
  "version": 1,
  "hardlist": [{ "guid": "com.example.sample", "controlByStatus": true }]
}
```
必须经客户端同意，应用后需重新连接。若部分拒绝原因无法通过激活解决，则不提供部分修改。controlByStatus 不能控制 BCL。

[Plugin API](PluginAPI_ZH.md)

---

[对话框与重启](LegacyDialogs_ZH.md) · [服务器](../user-docs/server_ZH.md) · [开发文档](README.md)
