[Русский](../../ru-RU/dev-docs/LegacyPluginActivation_RU.md) | [English](../../en-US/dev-docs/LegacyPluginActivation_EN.md) | [中文](../../zh-CN/dev-docs/LegacyPluginActivation_ZH.md)

# Plugin Activation API

Activation API lets the manager and server policy request enabling/disabling a loaded plugin feature. Namespace: BigCityLegacy.Api.

## Declaring support

The main class must directly declare LegacyPluginActivationAttribute and implement ILegacyPluginActivation. Missing either or Supported=false means unsupported. RequiresRestart defaults to true.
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
Add your own feature startup/shutdown to the example. Methods/getter are synchronous on the Unity thread. Keep the Unity component alive if it must remain enableable and expose settings.


## ILegacyPluginActivation

| Member | Contract |
|---|---|
| IsEnabled | Actual current-process state. |
| Enable() | Persists desired true; with RequiresRestart=false also enables before returning. |
| Disable() | Persists desired false; with RequiresRestart=false also disables before returning. |
When RequiresRestart=true, IsEnabled remains the actual state until restart; Enable/Disable persist desired state. Do not restart inside these methods; BCL applies the batch.


### `LegacyPlugins.GetStatus(string pluginGuid)`

Returns LegacyPluginStatus. GUID matching ignores case; empty GUID is rejected. Check Installed and SupportsActivation before IsEnabled.

```csharp
var status = LegacyPlugins.GetStatus("com.example.sample");
if (status.Installed && status.SupportsActivation) Logger.LogInfo(status.IsEnabled);
```


## LegacyPluginStatus

| Members | Meaning |
|---|---|
| Guid, Name, Version | Plugin identity. |
| Installed, SupportsActivation | Installed and explicitly supports the contract. |
| IsEnabled, RequiresRestart | Current state and restart requirement. |


### `LegacyPlugins.SetEnabledAsync(string pluginGuid, bool enabled, bool confirm = true)`

Returns Task<bool>. Confirms, invokes the method on Unity thread, and restarts if needed. false means user rejection; true means an applied change/accepted restart attempt. Missing support, changed plugin, or method failures fault the Task.

```csharp
bool applied = await LegacyPlugins.SetEnabledAsync("com.example.sample", false);
```


## Server policy

Activation flags apply to plugins that support the contract. In a mixed manifest, an installed plugin without Activation API is treated as active. Check `SupportsActivation` before attempting to toggle a plugin.

controlByStatus in hardlist/blacklist checks actual activation of supported plugins; otherwise installation is checked. Hardlist offers enabling a disabled plugin; blacklist offers disabling an active one. Version constraints remain in force. See Plugin API for feature levels and policy precedence.
```json
{
  "version": 1,
  "hardlist": [{ "guid": "com.example.sample", "controlByStatus": true }]
}
```
Client approval is required; reconnect after applying changes. No partial offer is made when some rejection causes cannot be fixed by activation. controlByStatus cannot control BCL.

[Plugin API](PluginAPI_EN.md)

---

[API index](README.md)
