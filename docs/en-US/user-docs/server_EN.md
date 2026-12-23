# Server

## Game Server

A game server hosts one online lobby. Clients can connect directly by address and game port. To publish one or more lobbies in the in-game server list, use a [Mirror](#mirror-server). Master runs the built-in Mirror alongside the game server. Base runs the game server on its own.

### Start the server

Install BigCityLegacy in a separate game installation. Start the game with `-bend_GameServer` directly or through `runServer.cmd` / `runServer.sh`. Use `-batchmode -nographics` to run headless.

```text
game.exe -bend_GameServer -batchmode -nographics
game.exe -bend_GameServer -batchmode -nographics -serverConfig:"C:\Servers\race.toml"
```

The server reads `BigCityLegacy/config/ServerConfig.toml` by default and creates it on first launch. `-serverConfig` selects another TOML file. Explicit launch arguments take precedence over TOML. Use `-key:value` syntax and double-quote values containing spaces. Relative paths in TOML resolve from the game directory. Empty paths use the default location where one exists.

### Lobby mode and settings

These settings are enough for a first launch. Use game port `7800` for direct connections. Set `masterServer = true` to use the built-in Mirror (the default).

```toml
[server]
port = 7800
maxConn = 16
Mode = "None"

[mirror]
masterServer = false
```

| `Mode` | Gameplay |
| --- | --- |
| `None` | FreeRoam. |
| `RP` | FreeRoam with weapons disabled. |
| `Race` | Online race rotation. |
| `RaceParcur` | Online parkour rotation. |
| `CS` | Cops vs Bandits team matches. |
| `CS_Sur` | Free-for-all Survival matches. |

`port` accepts 1–65535 and `maxConn` accepts 1–100. `lang` sets the lobby language and defaults to `en`. The repository includes a full configuration example. [ServerConfig.toml](../../../config_example/ServerConfig.toml)

| Settings under `[server]` | Purpose |
| --- | --- |
| `maxCars`, `maxCarsByPlayer` | Server and per-player vehicle limits. Defaults are 100 and 15. |
| `maxBombs`, `maxBombsByPlayer` | Server and per-player bomb limits. Defaults are 1000 and 100. |
| `CarSpawnTimeout`, `maxVinylLayers` | Per-player vehicle spawn interval (1000 ms) and vinyl layer limit (1024 by default). |
| `maxNikLength`, `maxChatLength` | Nickname limit (20) and chat message limit (60, range 1–1024). |
| `idleKickTimeout`, `disconnectedKickTimeout` | Idle (120 s) and disconnect (30 s) timeouts. Example values are `"120s"` and `"30000ms"`. |
| `noChatEvents`, `noKillChat` | Disable join/leave messages and kill messages respectively. |
| `globalDamageCooldown`, `noCsDamageCooldown` | Enable respawn damage protection outside CS/CS_Sur matches and disable the default protection within those matches respectively. |
| `useVanillaRespawn`, `requireFingerprint` | Use vanilla spawn point selection and require a machine fingerprint on connection respectively. |

Use `0` to remove a vehicle or bomb limit. For `maxVinylLayers`, `0` selects the technical maximum of 4096 layers.

### Configuration files and reloading

| Key under `[files]` | What it loads |
| --- | --- |
| `eventsDir` | Event category folders. Default is `BigCityLegacy/events`. |
| `vehiclesDir` | ZIP vehicle models. Default is `BigCityLegacy/vehicles`. Multiple installations can read the same directory and keep separate extraction caches. |
| `raceCarPools` | Optional JSON with race and parkour vehicle lists. |
| `respawnPoints`, `banList` | `RespawnPoints.json` and `BanList.json` under `BigCityLegacy/config`. |
| `pluginsPolicy`, `alerts` | `PluginsPolicy.json` and `Alerts.toml` under `BigCityLegacy/config`. |
| `serversList` | Mirror lobby list, defaulting to `BigCityLegacy/config/ServersList.json`. |

`reloadcfg` reloads events, respawn points, bans, admission rules and alert templates. Use `reloadmirror` for the Mirror list. Restart to apply changes to TOML settings, paths or vehicle pools. `showcfg` displays the effective startup settings. The `[console]` section controls the console window and commands (`noServerConsole`, `noServerCli`, `verboseServerConsole`) and update checks (`noUpdCheck`).

### Events and vehicles

For a mode with events, place its category's files in `eventsDir`. The [LegacyEventEditor guide](events_EN.md) covers the included events, editing and server installation.

In `raceCarPools`, the `race` and `parkour` sections map category names to lists of prefab names. For each event, the server picks one eligible nonempty category at random. If there are no eligible categories, the server uses the standard selection. Set `raceUseCustomCars = true` under `[server]` to allow installed custom vehicles in the pool. [RaceCarPools.json](../../../config_example/RaceCarPools.json)

Install the same ZIP models on the server and clients for matching appearance and physics. A fallback is used where the model is missing. When a player spawns a model missing on the server, the BCL client displays a warning about possible physics differences.

### Synchronization validation

The server validates the structure of PlayerXml (character data) and CarXml (vehicle data) before relaying them. An invalid document may be rejected. To diagnose a compatibility issue, set `noXmlValidation = true` under `[server]` and restart. Transport and vinyl limits still apply. Plugins use [PTAPI](../dev-docs/PluginTransport_EN.md) for their own network data.

## Mirror server

Mirror polls game servers and supplies their list to clients. This list controls which lobbies appear under Online and participate in automatic selection. Enable the built-in Mirror with `[mirror] masterServer = true`. Set its port with `masterPort` (default 35000). One Mirror can advertise multiple game servers. The other lobbies can run with `masterServer = false`.

Standalone Mirror on .NET 8 accepts the same `ServersList.json`. Run `dotnet LegacyMirrorServer.dll -serversList:ServersList.json -masterPort:35000`. An explicit `"lang": ""` hides the language badge. Omit the field to use the language reported by the game server when available.

Mirror server configuration is stored in a separate JSON config. By default, it is stored in `BigCityLegacy/config/ServersList.json`. Example config:

```json
{
  "version": 1,
  "pollIntervalMs": 1500,
  "staleAfterMs": 6000,
  "servers": [
    {
      "id": "master-self",
      "name": "RU FreeRoam #1",
      "connectIp": "127.0.0.1",
      "queryIp": "127.0.0.1",
      "port": 7800,
      "maxPlayers": 16,
      "lang": "ru",
      "menuGroup": "FreeRoam",
      "serverMode": "None",
      "onlineProtocolVersion": 95,
      "includeInAuto": true,
      "showIfOffline": false,
      "self": true
    }
  ]
}
```

### Server list fields

| Field | Purpose |
| --- | --- |
| `pollIntervalMs` | interval for polling game servers to check whether they are online. |
| `staleAfterMs` | defines how long it takes for a server entry to be considered stale if the server is no longer available. |
| `servers` | array of game servers shown in the list. |
| `id` | unique ID for each server. |
| `name` | server name displayed in the menu. |
| `connectIp` | public server IP passed to the game client. |
| `queryIp` | server IP used by the mirror for polling. If the server is in the same local network or on the same machine, it is convenient to separate the public IP from the internal IP. |
| `port` | server port passed to the game client. |
| `maxPlayers` | maximum number of players on the server, displayed in the menu. |
| `lang` | server language displayed in the menu. |
| `menuGroup` | category where the server is displayed in the game menu. Accepted values: `FreeRoam`, `RP`, `Race`, or `CS`. |
| `serverMode` | game mode on the server. |
| `onlineProtocolVersion` | the online protocol version, default `95`. The global value is the `OnlineProtocolVersion` constant in `BigCityLegacyPlugin.cs`. The mirror uses that value for its own `self` entry. Entries for other servers may explicitly specify their version. The client option `-onlineVersion:93` lowers the version; values above the global version are capped at the global value. |
| `includeInAuto` | whether the server is included in auto-connect selection. |
| `showIfOffline` | whether to show the server in the game if it is offline. |
| `self` | Marks the game lobby hosted by the built-in Mirror. Use at most once. |

### Client discovery addresses

In `PublicMirror.json`, set `hosts` to an array of objects such as `{"host": "mirror.example.org", "port": 35000}`. The client tries the addresses in order until it receives a server list. Increase `updated_at` after editing the list. The bundled copy supplies the final fallback addresses.

## Plugin admission and BCL version

BCL clients report their own BigCityLegacy version and loaded BepInEx plugins (GUID, version, name) before the server creates the player. Dependency DLLs and plugins not loaded by BepInEx are not included. `playerinfo <PlayerID>` displays the reported plugins.

`BigCityLegacy/config/PluginsPolicy.json` controls admission. `allowClientsWithoutManifest` and `allowClientsWithoutBclVersion` independently allow missing plugin lists and missing BCL versions. Both default to `true`, `bcl` defaults to `null`, and both lists are empty, preserving access for vanilla and older clients. Set both flags to `false` to require the complete report.

`[plugins] noPluginsPolicyAndAlerts = true`, or `-noPluginsPolicyAndAlerts`, completely disables server plugin/BCL version checks and outgoing Alerts. Neither file is read; ordinary bans remain active. This setting applies at startup.

```json
{
  "version": 1,
  "allowClientsWithoutManifest": false,
  "allowClientsWithoutBclVersion": false,
  "bcl": {
    "minVersion": "1.5.0",
    "message": "BigCityLegacy {pluginVersion} is not supported. Required: {requiredVersion}.",
    "messageRu": "BigCityLegacy версии {pluginVersion} не поддерживается. Необходима версия: {requiredVersion}."
  },
  "hardlist": [
    {
      "guid": "com.bigcitylegacy.enhancedcartuning",
      "name": "EnhancedCarTuning",
      "minVersion": "1.0.0",
      "extra": "Install the required plugin before reconnecting.",
      "extraRu": "Перед повторным подключением установите необходимый плагин."

    }
  ],
  "blacklist": [
    {
      "guid": "com.example.prohibited",
      "message": "Remove {pluginName} before joining.",
      "messageRu": "Удалите {pluginName} перед подключением."
    }
  ]
}
```

`hardlist` requires a GUID and matching version. `blacklist` prohibits a GUID; with a version or range, only matching versions are prohibited. GUID comparison ignores case; names are display labels. `version` means exact equality; `minVersion` and `maxVersion` are inclusive bounds. Use either exact version or one or both bounds. Missing numeric components are zero (`1.4 == 1.4.0.0`); prereleases sort below the corresponding release; build metadata is ignored. `bcl` independently constrains the reported BCL version. A reported incompatible version is rejected even if missing versions are allowed.

### Plugin activation status

Per-rule `controlByStatus` defaults to `false`. With `true` and explicit plugin API support, hardlist requires the enabled state, while blacklist allows an installed but disabled plugin. GUID and version checks still apply. Without API support or a status report, the usual installation check applies.

```json
{
  "version": 1,
  "hardlist": [
    { "guid": "com.example.map", "minVersion": "1.0.0", "controlByStatus": true }
  ],
  "blacklist": [
    { "guid": "com.example.othermap", "controlByStatus": true }
  ]
}
```

If state changes can resolve every incompatibility, the server ends the attempt before spawning and asks the client to enable/disable the listed plugins. The client displays the server endpoint and a restart warning for confirmation. Methods are not called before approval; declining changes nothing. Players reconnect after applying changes or restarting. A missing plugin or incompatible version prevents partial activation changes. The installation offer is described below.

A request contains at most 32 plugins. `controlByStatus` is invalid on `bcl`, or on the same GUID in both hardlist and blacklist. `playerinfo` displays `enabled`, `disabled` or `unsupported`. See the [plugin activation API](../dev-docs/LegacyPluginActivation_EN.md) for implementation.

Per-rule `message` replaces the global plugin-incompatibility template; `extra` appends a paragraph. This also applies to the `bcl` rule. All mismatches are combined. If the absent plugin has no reported name, the rule's `name` or GUID is used.

Allowing an absent manifest means its hardlist/blacklist cannot be checked; allowing an absent BCL version skips that version check. A malformed submitted report is rejected, not treated as absent. This is compatibility metadata reported by the client, not proof that a modified client has no cheats.

Report limits: 256 plugins, GUID/name 128 characters, version 64 characters, binary manifest 20000 bytes, complete login XML 30000 bytes. A client that cannot submit the full list cancels login with a local explanation; it never submits a partial list. The channel uses additional native-login XML attributes, which older servers ignore. The current online protocol version is 95; API and plugin compatibility are negotiated separately.

### Automatic Plugin API requirements

Active server plugins declared `ClientRequired` automatically require an active matching client plugin/capability with compatible API and plugin protocols, even when `allowClientsWithoutManifest=true`. ServerOnly, ClientOptional and ClientOnly alone do not reject vanilla clients. Network API compatibility is separate from the BCL product version.

The optional `featureOverrides` array in PluginsPolicy.json overrides code declarations: `{"guid":"com.example.map","featureLevel":"ClientOptional"}` removes an automatic requirement; `{"guid":"com.example.sync","featureLevel":"ClientRequired","protocolVersion":7}` adds one. All four levels are accepted. For a GUID absent on the server, omitting protocolVersion accepts any positive plugin protocol with a supported API. Explicit hardlist/blacklist rules have highest priority and replace automatic checks for that GUID while retaining previous allowClientsWithoutManifest semantics. Reloaded policy applies to subsequent connections; existing transport sessions/channels are not renegotiated. Disabling PluginsPolicy/Alerts disables admission requirements; negotiated PTAPI remains available.

See [Plugin API](../dev-docs/PluginAPI_EN.md) for the format and examples.

### Installing required plugins

When both ends support installation requests, missing hardlist/ClientRequired plugins are looked up in the user's selected repository. The server supplies GUID/version constraints, never a download URL. Confirmation queues compatible packages in the manager. Apply, restart, and reconnect afterwards.

## Player alerts

Templates are stored in `BigCityLegacy/config/Alerts.toml`. Sections: `plugins`, `missingManifest`, `missingBclVersion`, `invalidManifest`, `banRejected`, `banned`, `kicked`, `welcome`. Each supports `enabled`, `title`, `message`, `display`, `duration`. Omitted sections inherit built-in defaults. Welcome is disabled by default; the others are enabled. Default display is `small`, except welcome (`large`).

`banRejected` applies when an already-banned player attempts to join; `banned` applies when banning a connected player. These templates are configured independently.

`small` is a draggable window with a HintBox; `large` uses a ScrollView; `hint` is a HintBoxAlt at the top of the screen for `duration` seconds (0.1–3600, default 6). Long small messages automatically gain scrolling. Small and Large messages block input by default. Hints never block input or enable the cursor. The cursor state is restored after the last modal Alert/Dialog closes unless another native menu needs it. Rejection/kick messages survive disconnection. Queues are bounded; hint duration starts when shown, not when received.

Optional `titleRu` and `messageRu` fields in each Alerts.toml section provide Russian text. The client uses its current game language; a missing or empty Russian field falls back to the primary field. PluginsPolicy.json supports per-rule `messageRu` and `extraRu`, including in `bcl`.

```toml
[plugins]
title = "Plugin compatibility"
titleRu = "Совместимость плагинов"
message = "{reason}\n{pluginName}: {pluginVersion}\nRequired: {requiredVersion}"
messageRu = "{reason}\n{pluginName}: {pluginVersion}\nНеобходима: {requiredVersion}"
display = "small"

[missingManifest]
enabled = true
title = "Client update required"
titleRu = "Требуется обновление клиента"
message = "{nickname}, this server requires a plugin list. Use BigCityLegacy 1.4.2 or newer."
messageRu = "{nickname}, сервер требует список плагинов. Используйте BigCityLegacy 1.4.2 или новее."
display = "small"

[missingBclVersion]
enabled = true
title = "Client update required"
titleRu = "Требуется обновление клиента"
message = "{nickname}, this server requires the client BigCityLegacy version. Use BCL 1.5.0 or newer."
messageRu = "{nickname}, сервер требует версию BigCityLegacy. Используйте BCL 1.5.0 или новее."
display = "small"

[invalidManifest]
enabled = true
title = "Connection rejected"
titleRu = "Подключение отклонено"
message = "The client plugin list is invalid: {reason}"
messageRu = "Некорректный список плагинов: {reason}"
display = "small"

[banRejected]
enabled = true
title = "Connection rejected"
titleRu = "Подключение отклонено"
message = "{nickname}, you cannot join while banned.\nDuration: {duration}\nBan ID: {banId}\nReason: {reason}"
messageRu = "{nickname}, вход заблокирован баном.\nСрок: {duration}\nID бана: {banId}\nПричина: {reason}"
display = "small"

[banned]
title = "Banned!"
titleRu = "Вы были забанены!"
message = "{nickname}\nBan ID: {banId}\nDuration: {duration}\nReason: {reason}"
messageRu = "{nickname}\nID бана: {banId}\nДлительность: {duration}\nПричина: {reason}"
display = "hint"
duration = 15

[kicked]
title = "Disconnected by administrator"
titleRu = "Отключен администратором"
message = "{nickname}, you were kicked.\nReason: {reason}"
messageRu = "{nickname}, вы были отключены от сервера.\nПричина: {reason}"
display = "small"

[welcome]
enabled = true
title = "Server rules"
titleRu = "Правила сервера"
display = "large"
message = """
Welcome, {nickname}!
1. Respect other players.
2. Follow the server rules.
"""
messageRu = """
Добро пожаловать, {nickname}!
1. Уважай других игроков.
2. Соблюдай правила сервера.
"""
updatedAt = 1793150000
```

Use `\n` for a newline and `\t` for a tab in double-quoted strings; triple double quotes support long messages. Single-quoted TOML strings are literal. JSON `message`/`extra` strings use normal JSON escaping. Variables are substituted once, without another pass over escape sequences or rich-text markup.

| Variables | Availability |
| --- | --- |
| `{nickname}`, `{serverPort}`, `{bclVersion}`, `{reason}` | General templates and manual messages; unknown version is `not reported`, missing reason is `Not specified`. |
| `{playerId}` | After the server session is created; empty before admission. |
| `{banId}`, `{until}`, `{duration}` | Ban ID, expiry Unix timestamp or `permanent`, remaining duration or `perm`. The reason comes from `BanList.json` (`Reason`). |
| `{pluginGuid}`, `{pluginName}`, `{pluginVersion}`, `{requiredVersion}`, `{rule}` | Plugin/BCL incompatibility; rule is `hardlist`, `blacklist` or `bcl`. An absent plugin's version is `not installed`. |

Commands:

```text
alert <PlayerID|all> <message> <small|large|hint> [seconds] [title="Text"] [titleRu="Текст"] [messageRu="Текст"] [markdown=true]
alert all "Welcome, {nickname}!\nRead the rules." large
alert all "Maintenance soon" hint 10 title="Notice" titleRu="Объявление" messageRu="Скоро техработы"
help alert
```

Ban durations use `s/m/h/d`; omitting the duration makes the ban permanent. Reasons are saved with the ban and available on later rejected connections. Sending to `all` formats the message separately for each recipient. Older/vanilla clients are skipped when sending alerts and receive ordinary disconnection on rejection, kick or ban: the UI requires BCL 1.4.2+. The server removes the game session immediately while allowing the transport up to two seconds to acknowledge the alert. Missing acknowledgement does not preserve the session.

At startup and during `reloadcfg`, the server logs success or failure separately for PluginsPolicy and Alerts.

`reloadcfg` reloads PluginsPolicy and Alerts atomically; errors retain the previous working pair. Rules apply to subsequent connections and do not automatically disconnect existing players. Invalid startup configs stop server startup. Paths can be set through `[files] pluginsPolicy = '...'`, `alerts = '...'` in ServerConfig.toml or `-pluginsPolicy:"path"` and `-alerts:"path"`. Relative paths resolve from the game directory. An explicitly selected missing file is an error.

Welcome appears after the game world loads, the character spawns, and fade finishes completely.

Welcome includes a “Don't show again” toggle. The choice and `updatedAt` are saved in PlayerPrefs separately for the server's actual IP:port. When changing the rules, set a new Unix timestamp in `updatedAt` (integer UTC seconds, default `0`) and run `reloadcfg`. A different value resets suppression and allows the updated message to appear.

### Markdown welcome and Large alerts

A welcome template can read separate Markdown files. Relative paths resolve beside Alerts.toml. One file serves both languages; two files provide translations. Each file is limited to 32 KiB UTF-8 and 8000 characters. A reload read failure preserves the previous working configuration.

```toml
[welcome]
enabled = true
display = 'large'
markdownFile = 'welcome.md'
markdownFileRu = 'welcome-ru.md'
updatedAt = 1797200000
```

For other Large templates set `markdown = true`. CLI: `alert all "# Rules\n\n[Website](https://example.com)" large markdown=true`. Headings, emphasis, lists, tables and HTTP(S) links are supported. HTML and images are not executed/loaded.

The client C# API is documented separately: [BigCityLegacy.Api.LegacyAlerts](../dev-docs/LegacyAlerts_EN.md).

## Administration and CLI interface

In an interactive Linux console (including tmux), ↑/↓ browse up to 100 recent nonempty commands. Consecutive duplicates are omitted. Moving down past the newest entry restores the unfinished input. ←/→, Home/End, Backspace/Delete and Ctrl+U (clear line) are supported. Long input scrolls horizontally; the line limit is 4096 characters. History lasts for the current process only. Log output preserves the input text. Redirected input and `TERM=dumb` use ordinary line input without interactive history.

While the game server is running, it can be controlled through the interactive CLI interface in the server console window. The following commands are supported:

| Command | Action |
| --------------------- | ------------------------------------------------------------------------------------------------- |
| players | Display the current list of players on the server. |
| playerinfo {PlayerID} | Display information about a player. |
| banlist | Display active bans. |
| kick {PlayerID} [reason] | Kick a player. |
| kill {PlayerID} [silent] | Kill a player character. |
| ban {PlayerID} {1/2/3/4} [time] [reason] | Ban a player; 1 = ban by GUID, 2 = ban by IP. |
| unban {BanID} | Unban a player by BanID. |
| setprop {PlayerID} {prop} {0/1} [time] [silent] | Set/remove a property; `help setprop` |
| tp {PlayerID} {preset/x y z/json} [wcar] | Teleport to coordinates; `help tp` |
| tpto {PlayerID} {to PlayerID} [wcar] | Teleport to a player |
| clearchat [silent] | Clear chat |
| help [setprop/tp/alert] | Command help |
| reloadmirror | Reload the current ServersList.json while the mirror is running. |
| reloadcfg | Reload events, respawn points, bans, admission rules and alert templates |
| alert {PlayerID/all} {message} {small/large/hint} [seconds] | Display an alert; `help alert` |
| msg {text} | Send a message as the server. See note. |
| cleardrop [silent] | Clear all drops on the server: medkits and weapons. |
| delcars all [silent] | Delete all cars on the server. |
| delcars {PlayerID} [silent] | Delete all cars of a specific player. |
| stats | Display resource consumption and utilization statistics. |
| showcfg | Display the effective server configuration. |
| stop | Stop the server. |

`clearchat`, `cleardrop` and `delcars all` send a cleanup-result `hint` to all supported BCL clients. `delcars {PlayerID}`, `kill {PlayerID}` and `setprop` send a personal hint to the selected player; property hints describe enabling/removal and duration. Messages support English and Russian and respect the global Alerts switch. Append `silent` as the last argument to suppress hints and related game-chat messages, including killchat and property announcements. Results and errors remain visible in the administrator console. Examples: `clearchat silent`, `delcars 15 silent`, `kill 15 silent`, `setprop 15 nochat 1 15m silent`.

`reloadmirror` is available only while the mirror is active: it rereads ServersList.json without restarting the game server, retaining the previous list on error. `banlist` shows active bans, excluding expired bans and Type 0 records. `showcfg` displays ServerConfig values loaded at startup, including defaults and launch-argument overrides.

> [!WARNING]
> At the moment, the `msg` command requires at least one player on the server and sends the message effectively on their behalf, only replacing the nickname with "Server". This is caused by the current chat architecture in the game.

### PlayerID

Each player on the server is assigned a temporary unique **PlayerID** valid within their current game session. The PlayerID counter advances on every new player connection, is never cleared, and never decreases. If a player reconnects to the server, they receive a new PlayerID, and the old one will never be used again. PlayerIDs are displayed in the player list shown by the `players` command.

<a id="ban-system"></a>

### Bans and player properties

`ban <PlayerID> <1|2|3|4> [time] [reason]` blocks connection to the server using one of the identifiers, determined by the type of ban (see below). The optional duration is a positive integer followed by `s`, `m`, `h` or `d`, for example `30s`, `15m`, `12h` or `5d`. Omitting it makes the ban permanent. Example: `ban 15 1 12h`. The command does not accept type `0`.

GUID identifies a game profile and is stored in PlayerPrefs. Deleting the save creates another GUID, so a GUID ban does not prevent a new profile.

`setprop <PlayerID> <noweapon|nomove|nocars|nochat|invisible> <0|1> [time] [silent]` enables (`1`) or removes (`0`) a property. Durations follow the ban syntax and are ignored when removing a property. Assigning it again replaces its duration. Examples: `setprop 15 nochat 1 15m`, `setprop 15 nochat 0`.

| Property | Effect |
| --- | --- |
| `noweapon` | Blocks shooting and bomb placement/activation; switches the selected weapon to hands. |
| `nomove` | Freezes the character and ejects it from a vehicle. The server rejects movement and vehicle entry; BCL clients also suppress movement controls. Stock clients receive position corrections through the normal terrain/teleport handshake. |
| `nocars` | Blocks car spawning; existing cars remain. |
| `nochat` | Suppresses the player's chat messages. |
| `invisible` | Hides the overhead nickname/health, map marker, and player-list row on BCL clients. The server suppresses chat events about this player: connection, reconnection, disconnection, nickname change, and kill chat. A kill by an invisible player does not reveal their nickname. The character remains visible. Stock clients have no network flag for the UI hiding and retain their normal UI rules. |

When a player enters a vehicle, the server checks its own lock state. Entering a locked vehicle deletes the car and kicks the player with reason `Suspicion of cheat usage`. A forged request naming a distant car or invalid seat kicks the player without deleting the car.

Bans and properties are stored in `BigCityLegacy/config/BanList.json`, whose path can be set with `banList`. Properties match only by GUID, including on an IP-ban record. `until` is a Unix timestamp in UTC seconds; JSON numbers and numeric strings are accepted. Omitting `until` means permanent. Ban and property durations are independent. Expired restrictions are ignored immediately and periodically removed from disk. Use `reloadcfg` after manual edits.

```json
{
  "Version": 1,
  "Bans": [
    {
      "BanID": 1,
      "GUID": "1d9b4ba4-76f9-417f-b275-49e863726cb7",
      "IP": "1.2.3.4",
      "Type": 0,
      "Nickname": "BadPlayer",
      "Props": [
        { "Prop": "noweapon", "until": 1792388642 },
        { "Prop": "nochat" }
      ]
    }
  ]
}
```

`Type`: `0` — properties only, no ban; `1` — ban by GUID; `2` — ban by GUID + IP; `3` — GUID + fingerprint; `4` — linked GUID, fingerprint, and IP. A temporary ban has its own `until` field beside `Type` and `Nickname`.

`unban <BanID>` removes the ban. Entries with properties remain as `Type: 0`; otherwise they are deleted. It does not remove properties. `playerinfo <PlayerID>` includes an active-property line such as `Props: noweapon (5h), nochat (perm)`.

Kick/ban chat events describe the reason and ban duration instead of the normal disconnect message. Weapon, car, chat and movement restrictions are announced when chat events are enabled.

GUID is a base blocking identifier for every active ban type. For types `1–3`, it provides an additional check without learning other identifiers: matching a GUID on an IP ban does not add the new IP, and matching a different GUID through IP/fingerprint does not save that GUID. Type `3` additionally checks the machine, but not IP.

Type `4` rejects a match on **any** known GUID, fingerprint or IP. Such a match learns new nonempty GUIDs/IPs and usable fingerprints in the same BanID's `GUIDs`, `IPs`, `Fingerprints` arrays. Primary `GUID` and `IP` fields remain compatible; existing entries use their primary GUID without migration. All aliases share the BanID's duration and reason. Limits are 256 GUIDs, 256 IPs and 128 fingerprints; reaching a limit does not cancel enforcement. Unbanning disables all aliases while preserving player properties, which still match only the primary GUID.

Type `4` requires at least one nonempty identifier: primary `GUID`/`IP`, an entry in `GUIDs`/`IPs`, or a usable fingerprint in `Fingerprints`. Other fields and arrays may be omitted or empty. Matching an existing identifier learns the missing data using the usual type `4` rules. Completely empty entries and malformed fingerprints are rejected. Type `3` still requires a usable fingerprint.

For type 4, shared public IPs behind NAT, in a household or on a VPN link machines into one ban record by design. Older clients without a fingerprint are still checked by GUID; type 4 also checks their IP. Require a report with `[server] requireFingerprint = true` or `-requireFingerprint` (default false). Missing, unusable or corrupt reports are then rejected. This requirement and machine bans operate independently of `noPluginsPolicyAndAlerts`.

### Machine bans

`ban <PlayerID> <3|4> [time] [reason]` uses a fingerprint that BCL clients collect once at startup and send to the selected server when connecting. `playerinfo <PlayerID>` prints its HEX string.

Windows uses MachineGuid, baseboard serial/SMBIOS UUID, system disk serial, and permanent physical NIC MAC addresses. ProcessorId is not used as a unique CPU identifier. Linux uses DMI fields readable by the current user, a separate BCL-derived machine-id identifier, system disk serial/root filesystem UUID, and permanent physical NIC MAC addresses. No sudo/UAC requests are made; unavailable values and known OEM placeholders are omitted.

### Teleportation and chat cleanup

`tp <PlayerID> <preset|x y z|json> [wcar]` accepts a preset name, decimal-dot coordinates or Point Tool JSON: `tp 15 police`, `tp 15 100.5 20 -30`, or `tp 15 {"x":100.5,"y":20,"z":-30,"yaw":90} wcar`. JSON requires `x`, `y`, `z`; `yaw` is optional. Presets include coordinates and heading: police, park, airport, sto1, sto2, sto3, sto4, desert, mountain, cemetry, derbyarena, mansion, farm. Names are case insensitive. Without yaw, rotation is preserved. `tpto <PlayerID> <to PlayerID> [wcar]` moves to another player’s current position. With `wcar`, a seated character travels with the vehicle and all its passengers; otherwise the character exits the vehicle. Teleportation preserves health and uses the stock terrain-loading handshake; frozen players remain frozen at the destination. Example: `tpto 15 16 wcar`.

`kill <PlayerID> [silent]` sets the character’s health to zero through the stock server death system. `kick` and `ban` immediately remove the game session and character. `disconnectedKickTimeout` applies to lost connections rather than administrative removal.

`clearchat` clears server history and replaces stock-client chat history with empty messages through the existing RPC. No new client protocol is required. Empty-row highlighting fades with the normal chat highlight timer.

`help` lists commands; `help setprop` and `help tp` provide detailed examples.

During active CS/CS_Sur matches, a freeroam character is killed after five seconds inside the arena. Vehicles driven into the arena are also removed after five seconds, even if the driver gets out. Vehicles that leave the zone or carry event participants are retained; passengers are ejected before removal.

The server accepts at most one bomb-spawn command per player every 500 ms. The limiter uses real monotonic time; rejected packets do not extend the interval, and idle time does not accumulate a burst allowance. Detonating existing bombs is not subject to this interval.

## Logging and diagnostics

Each server start creates a separate `serverlog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log` file. Filenames and record timestamps use UTC. It captures Unity messages from all threads, BepInEx logs without duplicating Unity messages, and BCL console output including entered CLI commands. Records include severity, source, thread ID and any stack trace supplied by Unity. Each record is flushed immediately; BCL retains no in-memory history. Atomic file creation prevents overwriting another instance's log when startup timestamps coincide. Existing logs are retained without automatic deletion.

`chatLogging = true` in `[logging]`, or `-chatLogging`, enables a separate `chatlog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log` file. This setting is independent of `noLogging` and the server log level.

`playersLogging = true` in `[logging]`, or `-playersLogging`, enables a separate `playerslog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log` file. It records connection attempts, including those rejected by bans or plugin policy: nickname, GUID, IP and fingerprint when supplied. Each entry contains compact JSON with escaped control characters. `playersLogPlugins = true`, or `-playersLogPlugins`, also records the client-reported plugin GUIDs, versions, names and activation states, plus the BCL version. Missing, empty and invalid manifests remain distinct. Both settings default to false; `playersLogPlugins` requires `playersLogging`. This log is independent of `noLogging`, `logLevel` and PluginsPolicy/Alerts, and uses the shared `logsDir`.

Logs are stored in `BigCityLegacy/logs` by default.

The `[logging]` options also accept launch arguments:

| TOML | Argument | Purpose |
| --- | --- | --- |
| `logsDir = ''` | `-logsDir:"server-logs/instance-1"` | Log directory. An empty value uses `BigCityLegacy/logs`. Relative paths resolve from the game directory; absolute paths are supported. The directory is created automatically. |
| `noLogging = false` | `-noLogging` | Disable the BCL file log, which is enabled by default. |
| `chatLogging = true` | `-chatLogging` | Enable the chat log; disabled by default. |
| `playersLogging = true` | `-playersLogging` | Enable the connection log; disabled by default. |
| `playersLogPlugins = true` | `-playersLogPlugins` | Include plugin inventory in the connection log; disabled by default. |
| `logLevel = "Log"` | `-logLevel:Warning` | Minimum severity: `Log`, `Warning`, `Error`, `Exception`, from least to most severe. `Assert` maps to `Error`. |

Detailed diagnostics is available in a Debug build with `-serverDiagnostics`; use `logLevel = "Log"` for a complete trace. Diagnostics writes `ENTER`/`EXIT`/`THROW` records with operation ID, parent ID and nesting depth around network buffer reception, UNet dispatch, player initialization, car spawning, XML loading and parent assignment. It records string/buffer sizes, reader positions, message type, channel, connection ID and network object ID when available. It does not consume or modify packets or save packet/XML contents. Managed stacks are recorded at nesting depths 32 and 64; memory, GC and player counts are sampled every 30 seconds. Tracing increases disk traffic and is intended for investigations. `noLogging = true` disables diagnostics; ordinary runs do not install its network patches.

The native `m_log_<port>.log` is disabled by default. The launch-only **`-mlog`** flag enables it independently of BCL logging.

For diagnostics of network vehicle loading and behavior, use `-carNetworkDiagnostics` with a Debug build of BCL.
