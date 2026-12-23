# Online events

Online events are race and parkour tracks, Cops vs Bandits arenas, and Survival locations. The server loads the event files and sends the selected event data to participants. Use the [included tracks and locations](../../../config_example/events) or create your own with [LegacyEventEditor](https://github.com/LxgacyTeam/LegacyEventEditor).
.

## Joining online events

**Player → Automatically join events** signs you up when a race, parkour, Cops vs Bandits or Survival lobby opens. This setting is enabled by default. Turn it off to join through the invitation yourself. If you withdraw, the game will skip automatic signup for that event.

## Creating and editing events in LegacyEventEditor

1. Install [LegacyEventEditor](https://github.com/LxgacyTeam/community-plugins/tree/main/plugins/LegacyEventEditor) through Plugin Manager and apply the queue. For a manual installation, extract the package into the game directory with BCL 1.5.0 installed. Remove the old LegacyParkourEditor DLL if you used that editor.
2. Enter single-player. Press **F11** or select **Legacy Event Editor** in Plugin Launcher, then choose the event editor.
3. Use **File → New** and choose a mode. To edit an existing event, use **File → Open** and select its category.
4. Set the event properties. The display name is what players see. The `name` field identifies the event within its mode, and the filename determines where it is saved. Give a new track a unique `name`.
5. Place points in the world and adjust them in the inspector. Select a point in the world or in **Objects**. Middle mouse toggles camera and cursor control. Press **1 / 2 / 3** to move, rotate or scale. **Shift + click** adds to the selection, and **Ctrl+Z / Ctrl+Shift+Z** undo and redo changes.
6. Press **Ctrl+S** to save the JSON in its mode folder. Use **File → Save as** for a separate copy. Give the copy a different `name` if both versions will run on the same server.

## Online races: creating tracks

Place starting positions (`Ctrl+C`) and checkpoints (`Ctrl+X`) in running order. Rotate the starts toward the first leg. Set a checkpoint's radius in the inspector. The cylinder around a selected checkpoint shows its trigger area.

In the event properties, choose a sprint or a lap race, set the reward, and enable checkpoint respawn if desired. **Allow nitro purchases** applies to the current track. Older files without this option allow purchases for races and disable them for parkour.

Select **Play** to test the route. The editor needs a start and at least two checkpoints. Check their order and radii. If you enabled checkpoint respawn, press **R** during the run to test it. Select **Stop** to return to editing.

## Parkour

Create a **Parkour** event and place the start and checkpoints as you would for a race. Open the object catalog with **Ctrl+N** and place obstacles. The test run uses the in-game colliders, so you can check that the route is passable and that checkpoint and respawn settings work.

## Cops vs Bandits: creating locations

For **CS**, place spawn points for both teams. **Ctrl+X** places a cop spawn and **Ctrl+C** places a bandit spawn. For **CS_Sur**, **Ctrl+X** places a shared Survival spawn. Set each point's position and facing. Set the dropped-item cleanup radius in the event properties. Check the positions in the editor and run a test match on the server.

## Installing events on a server

Copy the saved JSON to the matching category on the server. The default root is `BigCityLegacy/events`. If you configured `[files] eventsDir` or `-eventsDir:<path>`, use that directory.

| Event | Folder | `Mode` in ServerConfig.toml |
| --- | --- | --- |
| Race | `Race/` | `Race` |
| Parkour | `Parkour/` | `RaceParcur` |
| Cops vs Bandits | `CS/` | `CS` |
| Survival | `CS_Sur/` | `CS_Sur` |

On a running server, use `reloadcfg` between matches and check the log for the result. Restart the server after changing `Mode` or the `eventsDir` path. Copy the event JSON files to the server and keep the editor's working copies and history in the client installation. [Server configuration](server_EN.md)

If an event is missing from rotation, check `Mode`, the file category and `[BCL Events]` messages in the server log. Large tracks are sent to BCL clients in chunks. The resulting track XML is limited to 4 MiB.

### Existing event files

When the server loads an older combined `Events.json`, it splits the events into category folders and keeps the original file. Parkour files in `Race/` can still be loaded. When you move one into `Parkour/`, remove the duplicate because the server loads only one event with a given `name` per mode.

## Point Tool v2

Open Point Tool from the same F11 menu in single-player or online. Use it to view and copy coordinates. Use LegacyEventEditor to place points, test routes, and save events.
