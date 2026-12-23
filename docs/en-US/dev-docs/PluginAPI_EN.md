[Русский](../../ru-RU/dev-docs/PluginAPI_RU.md) | [English](../../en-US/dev-docs/PluginAPI_EN.md) | [中文](../../zh-CN/dev-docs/PluginAPI_ZH.md)

# Plugin API

Plugin API connects a plugin to BCL game events, networking, and user interfaces. Namespace: `BigCityLegacy.Api`. Target: PC 9.4 with BCL full mode.

## Reference map

- [PTAPI](PluginTransport_EN.md)
- [GEAPI](GameEvents_EN.md)
- [Native UI](NativeUI_EN.md)
- [Activation](LegacyPluginActivation_EN.md)
- [Repository manifests](PluginManager_EN.md)

The [BCL internal API reference](InternalAPI_EN.md) covers the implementation of these services, their lifetime and their call sites.

## Plugin declaration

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
Declare `LegacyPluginApiAttribute(protocolVersion, featureLevel, apiProtocolVersion = LegacyPluginApi.ProtocolVersion)` directly on the plugin class. `protocolVersion` is the positive plugin protocol; `apiProtocolVersion` selects the BCL API contract and is embedded at compilation.


### `LegacyPluginApi.CreateContext(BaseUnityPlugin plugin)`

Returns an `ILegacyPluginContext` for the loaded BepInEx instance. Repeated calls reuse its live context. Unsupported protocol, missing declaration, or a GUID occupied by another instance fails. Call on the Unity thread.

```csharp
context = LegacyPluginApi.CreateContext(this);
```


## Context properties

| Member | Type | Purpose |
|---|---|---|
| Plugin | LegacyPluginDescriptor | Read-only GUID, name, product version, API/plugin protocols, and feature level. |
| Logger | ManualLogSource | Plugin log source. |
| Settings | ILegacySettingsService | Bind<T>, Save |
| Storage | ILegacyPluginStorage | DirectoryPath, Read, Write, Exists, Delete |
| Events | ILegacyGameEvents | GEAPI |
| Game | ILegacyGameActions | [Game object lookups and actions](GameEvents_EN.md) |
| Network | ILegacyNetworkService | PTAPI |
| UI | ILegacyUiService | Native UI |
| IsDisposed | bool | The context has been disposed. |
| IsDedicatedServer | bool | Dedicated-server startup; local UI is unavailable. |


### `context.InvokeAsync(Action action)`

Returns a Task that executes the action on the Unity thread. Use after background work. On the Unity thread the action runs immediately and may throw; queued action failures fault the Task; disposing the context cancels queued jobs.

```csharp
await context.InvokeAsync(() => context.Logger.LogInfo("Background work finished"));
```


### `context.Dispose()`

Removes subscriptions/UI registrations, closes channels, and cancels pending RPCs/jobs. Repeated disposal is safe. BCL also disposes contexts of destroyed or disabled Unity components. The plugin owns its other resources and coroutines.

```csharp
private void OnDestroy() => context?.Dispose();
```


## Threads and lifetime

Call the factory, services, and Dispose on the Unity thread. GEAPI/PTAPI handlers also run there; do not block with `.Result` or `.Wait()`. Logger supports normal background logging. Re-enabling a Unity component needs a new context and registrations. Logical Activation API disabling retains the context; stop the feature yourself while keeping settings available.


## Settings service

`context.Settings`


### `Bind<T>(section, key, defaultValue, description = "")`

Returns a `BepInEx.Configuration.ConfigEntry<T>` from the owning plugin ConfigFile.

```csharp
var enabled = context.Settings.Bind("General", "Enabled", true, "Enable this feature");
enabled.Value = false;
```


### `Save()`

Saves the plugin ConfigFile.

```csharp
context.Settings.Save();
```


## Storage service

`context.Storage.DirectoryPath` identifies a per-GUID directory under `BigCityLegacy/plugin-data`. Files are limited to 16 MiB. Supply a single filename up to 120 characters, without a path. The first write creates the directory. Methods are synchronous.


### `Write(string file, byte[] bytes)`

Writes a complete file; null and oversized data are rejected.

```csharp
context.Storage.Write("state.bin", new byte[] { 1, 2 });
```


### `Read(string file)`

Reads byte[]; missing files and IO errors propagate.

```csharp
byte[] state = context.Storage.Read("state.bin");
```


### `Exists(string file)`

Checks whether a file exists.

```csharp
bool exists = context.Storage.Exists("state.bin");
```


### `Delete(string file)`

Deletes a file.

```csharp
context.Storage.Delete("state.bin");
```


## Versions and feature levels

The BCL product version, native online protocol, API protocol, and plugin protocol are independent. `LegacyPluginApi.ProtocolVersion` and `TransportProtocolVersion` are currently 1. PTAPI requires matching plugin protocols.
| FeatureLevel | Behavior |
|---|---|
| ServerOnly | No client plugin required; no client/server PTAPI channels. |
| ClientOptional | Extra features for compatible BCL clients; plugin is optional. |
| ClientRequired | An active server plugin requires an active compatible client capability. |
| ClientOnly | No automatic server requirement; PTAPI disabled. |


## PluginsPolicy.json

Per-GUID precedence: explicit hardlist/blacklist → featureOverrides → server code declaration. Explicit lists use their existing presence/version/activation checks. Use featureOverrides for API compatibility checks.
```json
{
  "featureOverrides": [
    { "guid": "com.example.sample", "featureLevel": "ClientRequired", "protocolVersion": 7 }
  ]
}
```
A ClientRequired override may require a plugin absent on the server; without protocolVersion it accepts any positive plugin protocol with a supported API. An override does not change ClientOnly/ServerOnly behavior or enable their PTAPI. Automatic ClientRequired still needs API metadata when allowClientsWithoutManifest=true. Disabling PluginsPolicy/Alerts disables these admission requirements. Reconnect after capability changes. Allowing vanilla does not bypass the native onlineProtocolVersion check.


## Buildable example

[Plugin.cs](../../en-US/dev-docs/examples/PluginApi/Plugin.cs)
```powershell
dotnet build docs/en-US/dev-docs/examples/PluginApi/PluginApiExample.csproj -c Release -p:GameDir="R:/BigCityLegacy/prod_game" -p:BigCityLegacyDll="R:/BigCityLegacy/BigCityLegacy/bin/Release/BigCityLegacy.dll"
```
Substitute your game and BCL DLL paths. Game dependencies are not copied to the output. Install the sample on both ends for networking.

---

[API index](README.md)
