# Overview

**BigCityLegacy (BCL)** is a mod for the Steam version of MadOut2 BigCityOnline. It restores offline play and game functionality, and adds new features. It installs as a BepInEx 5 plugin.

## Features

- Play fully offline without requiring a connection to the original online servers.
- Run the game as a server and join it through a dedicated menu. The server offers multiple game modes, flexible configuration, and an interactive CLI. See the [server guide](server_EN.md).
- Join the project's public multiplayer servers as soon as the mod is installed.
- Host the main game modes: FreeRoam, RP, Race, Parkour, Cops vs Bandits, and Survival.
- Use the server CLI and administration tools to ban or kick players, set restrictions, clear items, send messages, and manage configuration files. See the [server guide](server_EN.md).
- Run a Mirror server to provide clients with a server list and server status. See the [server guide](server_EN.md).
- Create custom tracks and venues for online Race, Parkour, Cops vs Bandits, and Survival events.
- Use a shared plugin ecosystem and the BCL Plugin API.
- Create and load custom vehicle models with [Legacy Car Porting Toolkit](https://github.com/LxgacyTeam/LegacyCarPortingToolkit).
- Download and update plugins and vehicles from the official repository through the built-in Plugin Manager.
- Receive automatic updates.
- Build draggable windows and styled UI controls with LegacyUIFramework.
- Play with fixes and additions to the original game, including:
  - A working Antilopa L tow truck.
  - Route guidance to a waypoint on the minimap.
  - A typing indicator beside player names online.
  - Character head movement in multiplayer.
  - Obstacle checks when entering and exiting vehicles.
  - A configurable visibility distance for messages.
  - Additional options for the stock HUD.
  - A kill feed in CS and CS_Sur.
  - Graphics settings for options previously hidden or unavailable.
  - Improved respawning after death and damage cooldown.
  - Further fixes and gameplay improvements in Race, RaceParcur, CS, and CS_Sur.

This list covers the main features and leaves out some smaller fixes and improvements.

### Plugin Manager and vehicles

Use the in-game **Plugin Manager** to install and manage plugins and vehicle models. Download packages from the [official repository](https://github.com/LxgacyTeam/community-plugins) in the **Repository** tab. The **Installed** tab lets you remove or disable packages, change their settings, and view their details. Install, update, and removal actions are added to the **Queue**.

**Apply all** downloads and prepares the packages. The manager lets you know when an operation requires a restart. During gameplay it displays a hint and offers to restart the next time you open the manager. Settings for plugins that support Native UI are accessible from the installed plugin list.

Press **~** to open Plugin Launcher and access menus for plugins with their own interface. You can reassign the key in the controls settings.

The manager can notify you of available updates and new packages. Use its settings to configure notifications, manifest caching, and preloading.

To install a vehicle ZIP manually, place it in `BigCityLegacy/vehicles`. Vehicles from the repository can be installed and disabled in the manager. When you join a server, the manager can offer to install a missing required plugin from the selected repository. See the [server plugin policy](server_EN.md#plugin-admission-and-bcl-version).

### Hotkeys

| Default key | Action |
| --- | --- |
| `M` | Tap to open or close the map over gameplay. Hold to display it until release. Use Back or Esc to close it. |
| `~` (`BackQuote`) | Open Plugin Launcher. Right-click an entry to pin it at the top. |
| `F1` | Toggle the HUD. |
| `F5` | Change the weather. |
| `F6` | Spawn the last vehicle selected in the garage or phone, according to the player setting. Online, the server spawn interval applies. |
| `F12` | Open the dialog for disconnecting from the game server. |

Change key bindings under **Keyboard**. While using the free camera, **Esc** opens the game menu and keeps free camera mode active.

## Launch arguments

Pass arguments to the game executable. Use the `-key:value` format and put values containing spaces in double quotes.

### Client arguments

| Argument | Purpose |
| --- | --- |
| `-connectIP:<address>`, `-connectPort:<port>` | Set the address and port for direct connection. |
| `-useMaster`, `-masterIP:<address>`, `-masterPort:<port>` | Use the saved or specified Mirror for the server list. |
| `-onlineVersion:<number>` | Set the client's online protocol version. BCL 1.5.0 caps this at 95. |
| `-forceFullMode`, `-forceCompatMode` | Force full mode or compatibility mode. |
| `-noUpdCheck` | Skip the update check at startup. |
| `-perfmon` | Enable the performance monitor. |

```text
game.exe -connectIP:127.0.0.1 -connectPort:7800
game.exe -useMaster -masterIP:mirror.example.org -masterPort:35000
```

### Server arguments

> [!NOTE]
> Server options and startup examples are available in the [server guide](server_EN.md).

The server reads `BigCityLegacy/config/ServerConfig.toml`. Launch it with `-bend_GameServer` and use `-serverConfig:<path>` to select another configuration file. See [Start the server](server_EN.md#start-the-server).

# Compatibility Mode

BCL fully supports game version `9.4`, the latest Steam release. On older versions, it starts in Compatibility Mode and attempts to provide basic offline functionality.

> [!WARNING]
> Compatibility Mode is an early implementation. Stable operation of the game and its offline features is **not guaranteed**.

## Connecting to a server

Under **Online**, select a server from the list or open **Connect to server**. Use **Connect to Master** to specify a Mirror and load its lobby list. Use **Direct connect** to enter the game server's address and port. The **Player** settings control how the server list is loaded on startup.

## Connection identifiers

At startup BCL collects a minimal machine fingerprint without elevation and sends it only to the server you join. It contains available identifiers for the motherboard, OS installation, system disk, and physical network adapters in a reversibly encoded hexadecimal string. The Linux machine ID is sent only as a separate application-derived ID. Servers use this data for bans. See the [server guide](server_EN.md#machine-bans) for details and limitations.
