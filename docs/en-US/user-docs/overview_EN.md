# Overview

**BigCityLegacy (BCL)** is a MadOut2 BigCityOnline mod for offline play and community-hosted multiplayer. It installs as a BepInEx 5 plugin. Full support targets PC game version 9.4.

## Features and capabilities in detail

Single-player works without the original online services. Multiplayer offers FreeRoam, RP, racing, parkour, Cops vs Bandits and Survival. Game servers can run headless on Windows and Linux. Use LegacyEventEditor to create tracks and arenas. [Server guide](server_EN.md) · [Events guide](events_EN.md)

When a BCL update is available, the client displays an update window. On Windows it can launch the installer. On other platforms it can open the archive link.

### Plugin manager and vehicles

Open **Plugin Manager** from the main menu. You can configure the button location in the manager. Use the search fields in **Installed** and **Repository** to find plugins and vehicles. Install, update and remove actions go into the **Queue**. Click **Queued** again on a plugin's page to remove its action.

**Apply all** downloads and stages the packages. When a restart is required, the manager lets you restart now or later. During gameplay it displays a hint and offers to restart the next time you open the manager. Installed plugins that register Native UI settings have a settings button. The **Controls** tab contains their hotkeys and launcher visibility options.

Manager settings control manifest caching and preloading. The default cache keeps manifests, README files and previews until restart, and preloading is enabled. Badges for available updates and new plugins are enabled. Startup update notifications are on by default, and startup notifications for new plugins can be enabled separately.

BCL includes the vehicle loader. To install a model manually, place its ZIP in `BigCityLegacy/vehicles`. Models from the repository can be installed and disabled in the manager. When you join a server, the manager can offer to install a missing required plugin from the selected repository. [Server plugin policy](server_EN.md#plugin-admission-and-bcl-version)

### Map and controls

| Default key | Action |
| --- | --- |
| `M` | Tap to open or close the map over gameplay. Hold to display it until release. Use Back or Esc to close it. |
| `~` (`BackQuote`) | Open Plugin Launcher. Right-click an entry to pin it at the top. |
| `F1` | Toggle the HUD. The phone and full-screen map remain available. |
| `F5` | Change the weather. |
| `F6` | Spawn the last vehicle selected in the garage or phone, according to the player setting. Online, the server spawn interval applies. |
| `F12` | Disconnect from the game server. |

Change BCL hotkeys under **Keyboard**. While using the free camera, **Esc** opens the game menu and keeps free camera mode active.

In **Player** settings, **Show minimap** offers Off, Right and Left. **Minimap size** sets the minimap and weapon display to normal or 75%. A waypoint can display a route on the minimap.

**Message distance limit** applies to messages above players. Choose Off, 250 m, 500 m (default) or 1000 m. Messages fade near the limit and are hidden in the garage whenever the limit is enabled. **Check obstacles when entering vehicles** checks the space around doors. When blocked, the character enters without the animation and can exit onto a clear spot on the roof when one is available. The **Character head movement** setting in the same section controls remote players' head movement.

### Graphics

**Fullscreen mode** (Windowed, Borderless window, Fullscreen) and **Camera FOV** are at the top of **Graphics**. FOV changes are visible immediately in the preview. **Reflections (SSR)** can be set independently of color correction. **Ground LOD** controls the distant ground mesh. The same section includes VSync, the FPS limit and the character shadow.

## Launch arguments

Pass arguments to the game executable. Use `-key:value` syntax and double-quote values containing spaces. For server options and startup examples, see the [server guide](server_EN.md).

### Client arguments

| Argument | Purpose |
| --- | --- |
| `-connectIP:<address>`, `-connectPort:<port>` | Set the direct-connect address and game port. |
| `-useMaster`, `-masterIP:<address>`, `-masterPort:<port>` | Use the saved or specified Mirror for the server list. |
| `-onlineVersion:<number>` | Select the client online protocol version, capped at 95 in BCL 1.5.0. |
| `-forceFullMode`, `-forceCompatMode` | Override the automatic choice of full or compatibility mode. |
| `-noUpdCheck` | Skip the update check at startup. |
| `-perfmon` | Enable the performance monitor. |

```text
game.exe -connectIP:127.0.0.1 -connectPort:7800
game.exe -useMaster -masterIP:mirror.example.org -masterPort:35000
```

### Server arguments

The server reads `BigCityLegacy/config/ServerConfig.toml`. Launch it with `-bend_GameServer` and use `-serverConfig:<path>` to select another configuration. [Configure and start a server](server_EN.md#start-the-server)

## Compatibility Mode

BCL defaults to Compatibility Mode on game versions older than 9.4. This mode provides basic offline play. Multiplayer and the Plugin API require full mode on the supported game version.

## Connecting to a server

Under **Online**, select a server from the list or open **Connect to server**. Use **Connect to Master** to specify a Mirror and load its lobby list. Use **Direct connect** to enter a game server's address and port. The **Player** settings control which server list is loaded on startup.

## Connection identifiers

At startup BCL collects a minimal machine fingerprint without elevation and sends it only to the server you join. Available board, OS installation, system disk and physical NIC identifiers are packed in a reversibly encoded HEX string. Linux machine-id is sent only as a separate application-derived ID. Servers use this for bans; see the [server guide](server_EN.md#machine-bans) for details and limitations.
