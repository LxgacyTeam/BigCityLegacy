# BCL internal APIs

This reference covers integration points for maintainers of the BCL source. Plugins use the public `BigCityLegacy.Api` contract through `ILegacyPluginContext`. Register commands, subscriptions and channels through the context. BCL patches and services use the internal entry points below.

## Context lifecycle

`LegacyPluginApiHost` — The Plugin API context host. `BigCityLegacyPlugin` initializes it at startup, services it from `Update`, and shuts it down on unload.

| Method | Purpose and call site |
| --- | --- |
| `Initialize()` / `CheckThread()` | Record the Unity thread and enforce thread affinity. Context creation and service calls use the check. |
| `Create(owner)` / `Describe(owner)` | Create or return the context of a loaded BepInEx plugin. `Describe` reads the GUID, version, feature level and protocols from its metadata and attribute. The public factory delegates to `Create`. |
| `CreateInternal(owner)` / `InternalContext` | Create and expose BCL's own context. It owns built-in hotkeys and the remote UI channel. `Find(guid)` resolves a context by GUID, including BCL's. |
| `Declarations(includeDisabled)` | Enumerate API declarations of active BepInEx components, including plugins without a context. Capability reporting and server admission rules use these declarations. |
| `Invoke(owner, action)` / `CancelJobs(owner)` | Run an action on the Unity thread or enqueue it. `CancelJobs` cancels pending work when the context is disposed. Internal jobs are serviced first. |
| `Tick()` / `Shutdown()` | Dispose contexts of disabled components, drain the dispatcher and service PTAPI timers. `Shutdown` disposes all contexts and stops the transport sessions. |
| `Authoritative(action)` | Mark a synchronous game action as a BCL operation. The server `kill` command uses it. Reentrant external `context.Game` mutations are rejected and external `BeforeDamage` handlers are skipped on this path. |

[Source LegacyPluginApiHost](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginApiHost.cs)

## GEAPI event dispatch

`LegacyGameEventBus` — The dispatcher between patched game methods and typed `context.Events` subscriptions. BCL defines the event keys.

| Method | Purpose and call site |
| --- | --- |
| `Subscribe<T>(owner, key, handler, priority)` | Register a handler and return a disposable subscription. The internal context takes priority over external ones. Ties follow registration order. |
| `Emit<T>(key, args, filter)` | Pass one argument object to matching Unity-thread subscribers. A patch can read mutations after the call. PTAPI uses `filter` to notify compatible contexts about peer readiness. |
| `Control(control)` / `Life(control, key)` | Attach the runtime-side flags to a control and dispatch to the player or vehicle event group. Lifecycle patches use `Life` for spawn, despawn and repair. |
| `BeforeChat(player, ref text)` | Publish the pre-chat event and apply the subscribers' result before the server accepts the message. Return `false` for cancellation or invalid resulting text. |

[Source LegacyGameEventBus](../../../src/BigCityLegacy/API/LegacyGameEvents.cs)

## PTAPI sessions and channels

`LegacyPluginTransport` — The transport behind `context.Network`. UNet lifecycle patches start the transport, admission hands it accepted connections, and the API host services its timers.

| Method | Purpose and call site |
| --- | --- |
| `StartServer()` / `StartClient(client)` | Register the BCL network handlers on the corresponding side. `StopServer()` and `StopClient()` end that side's sessions and pending requests. |
| `Admit(connect, records, apiVersion)` / `Forget(connection)` | Associate an approved connection and supported transport version with its capabilities. `Forget` removes the session on disconnect. |
| `Peers(owner)` / `Open(owner, id, receive, request)` | List ready sessions compatible with the context owner and register channels by plugin GUID and ID. `Open` implements the public `OpenChannel`. |
| `Send(channel, peer, kind, correlation, payload)` / `Request(channel, peer, payload, timeout, cancellation)` | Send a message or track an RPC until response, timeout or cancellation. The `ILegacyNetworkChannel` implementation uses these methods. |
| `Remove(channel)` / `CancelContext(owner)` / `Tick()` | Close one channel or all channels owned by a context and cancel their pending RPCs. `Tick` services session negotiation and request deadlines. |

[Source LegacyPluginTransport](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginTransport.cs)

## Capability negotiation

`LegacyApiCapabilities` — Plugin API metadata exchanged in the connection report and PTAPI handshake. The server uses it for admission and channel compatibility.

| Method | Purpose and call site |
| --- | --- |
| `Records()` | Collect local API declarations and current Activation API states. Used when building the report and the server's PTAPI negotiation response. |
| `EncodeBytes(records, transportVersion)` / `DecodeBytes(bytes, out transportVersion)` | Encode and decode the capability list with size, format-version and record validation. |
| `Apply(value, plugins, out transportVersion)` | Merge capabilities into the installed-plugin list by GUID and activation state. `LegacyPluginManifest` uses it when parsing the client report. |

[Source LegacyApiCapabilities](../../../src/BigCityLegacy/Core/PluginApi/LegacyApiCapabilities.cs)

## UI and shortcut registration

`LegacyNativeUI` — The Native UI registry. It stores bindings and connects the manager, launcher and game's Keyboard settings.

| Method | Purpose and call site |
| --- | --- |
| `Initialize()` / `Register(owner, id, title, action, keys, …)` | Initialize built-in actions and register an owner's key chord. `RegisterHotkey` delegates here. Internal BCL bindings appear in Keyboard settings. |
| `Resolve()` / `BeginCapture(binding)` / `Tick()` | Resolve binding conflicts, begin rebinding and poll input. `Tick` invokes matching actions outside key capture. |
| `IsHeld(id)` | Report whether a built-in chord is held. The quick map uses it to distinguish taps from holds. |
| `EnsureMenu(owner)` / `HasSettings(guid)` / `HasControls(guid)` | Ensure a menu entry exists and query available content. Plugin Manager uses the queries for its settings button and controls view. |
| `DrawControls(guid, area)` / `Draw()` | Draw shortcut and launcher visibility controls inside the manager. The GUI host calls `Draw` for the launcher and conflict warnings. |

[Source LegacyNativeUI](../../../src/BigCityLegacy/API/LegacyNativeUI.cs)

## Remote dialogs and alerts

`LegacyNativeUINetwork` — BCL's internal channel for the public remote Native UI methods. A negotiated BCL client is enough because BCL owns the channel.

| Method | Purpose and call site |
| --- | --- |
| `Initialize()` | Open the channel and arrange cleanup of pending dialogs when a client disconnects. |
| `Alert(peer, alert)` / `Dialog(owner, peer, options, timeout)` | Send an alert or show a dialog on a client. `Dialog` returns a task for the player's answer and associates that expected reply with the session. |
| `Tick()` | Expire pending dialogs after the timeout or disposal of their owning context. Called from the BCL update loop. |

[Source LegacyNativeUINetwork](../../../src/BigCityLegacy/Core/PluginApi/LegacyNativeUINetwork.cs)

## CarXml extensions

`LegacyCarXmlExtensions` — The extension registry for vehicle customization documents. The public `context.Network.ExtendCarXml` registers callbacks here.

| Method | Purpose and call site |
| --- | --- |
| `Register(owner, write, read)` | Register one writer/reader pair per context and return a disposable registration. |
| `Write(car, document)` / `Read(car, xml)` | Store plugin data in `BCLPluginData` and deliver it to a reader that matches the GUID and protocol. Called during CarXml serialization and application. |
| `SupportsReader(guid, protocol)` | Check for a matching reader. The server validator uses it when checking the extension section. |

[Source LegacyCarXmlExtensions](../../../src/BigCityLegacy/Core/PluginApi/LegacyCarXmlExtensions.cs)

## Server data validation

`LegacySyncXmlValidation` validates native appearance and tuning documents. Server handlers use it before applying and forwarding data.

| Method | Purpose and call site |
| --- | --- |
| `LegacySyncXmlValidation.AcceptOnServer(xml, car)` | Apply the `noXmlValidation` setting. Used for native PlayerXml and CarXml and for CarXml reassembled after a chunked transfer. |
| `LegacySyncXmlValidation.Accept(xml, car)` | Parse the XML and validate the document type, structure and size limits. Return `false` for invalid data. |
| `LegacyAdmissionConfig.Initialize()` / `Reload()` | Load `PluginsPolicy.json` and `Alerts.toml` at server startup. `reloadcfg` calls `Reload`, which replaces the pair of configurations after both files are read successfully. |

[LegacySyncXmlValidation](../../../src/BigCityLegacy/Core/Networking/LegacySyncXmlValidation.cs) · [LegacyAdmissionConfig](../../../src/BigCityLegacy/Server/Plugins/LegacyAdmissionConfig.cs)

## Event files and runtime database

`LegacyEventFiles` — The event file layer shared by the server and LegacyEventEditor. `LegacyEventsConfig` builds the game's event lists.

| Method | Purpose and call site |
| --- | --- |
| `LegacyEventFiles.DirectoryPath` / `Load(directory, legacyCollection)` | Resolve the event root and load its categories. `Load` skips files with a category mismatch or a duplicate identity. |
| `LegacyEventFiles.Migrate(directory, legacyCollection)` / `SafeName(name)` | Split a legacy combined `Events.json` into separate files and convert names into valid filenames. The original is retained. |
| `LegacyEventsConfig.TryLoadAndBuild()` / `ReloadAndBuild()` | Build server-side `EventsList` objects from JSON definitions. `ReloadAndBuild` rebuilds the lists for `reloadcfg`. |
| `LegacyRaceXmlNetwork.Prepare(race, xml)` / `Observe(race)` / `Resolve(race)` | Prepare track data for transfer, observe synchronization on the client and return the resolved XML when opening or joining an event. This also applies to parkour. |

[Source LegacyEventFiles](../../../src/BigCityLegacy/Events/LegacyEventFiles.cs) · [LegacyEventsConfig](../../../src/BigCityLegacy/Events/LegacyEventsConfig.cs) · [LegacyRaceXmlNetwork](../../../src/BigCityLegacy/Core/Networking/LegacyRaceXmlNetwork.cs)

[Public Plugin API](PluginAPI_EN.md)
