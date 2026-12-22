[Русский](../../ru-RU/dev-docs/GameEvents_RU.md) | [English](../../en-US/dev-docs/GameEvents_EN.md) | [中文](../../zh-CN/dev-docs/GameEvents_ZH.md)

# Game Event API (GEAPI)

`context.Events` exposes `ILegacyEvent<T>` streams; `context.Game` acts on game objects. Subscriptions observe native calls; fabricated lifecycle publishing is not exposed.

### `ILegacyEvent<T>.Subscribe(Action<T> handler, int priority = 0)`

Returns IDisposable; context disposal removes the subscription. External priority is clamped to -1000..1000; higher values run first, then registration order. Internal BCL handlers run first. Handler exceptions are logged and isolated.

```csharp
var subscription = context.Events.Player.Respawned.Subscribe(
    e => context.Logger.LogInfo(e.Control.name), priority: 10);
subscription.Dispose();
```


## Event catalog

Each member is used as `context.Events.<Group>.<Event>.Subscribe(...)`. Each example demonstrates an available field; replace logging with your handler logic.

### Player

#### `Player.Spawned` — `LegacyControlEvent`

Character activation, including pooling.

```csharp
context.Events.Player.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Despawned` — `LegacyControlEvent`

Character deactivation.

```csharp
context.Events.Player.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Respawned` — `LegacyControlEvent`

Server/client respawn without host duplication.

```csharp
context.Events.Player.Respawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Died` — `LegacyHealthEvent`

Health crossed from positive to nonpositive.

```csharp
context.Events.Player.Died.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.HealthChanged` — `LegacyHealthEvent`

Health change, including replication and initialization.

```csharp
context.Events.Player.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.BeforeDamage` — `LegacyDamageEvent`

Before authoritative health reduction; Amount is mutable and Cancel prevents it.

```csharp
context.Events.Player.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Player.VehicleChanged` — `LegacySeatEvent`

Character vehicle/seat change.

```csharp
context.Events.Player.VehicleChanged.Subscribe(e => context.Logger.LogInfo(e.Vehicle));
```

#### `Player.Connected` — `LegacyPlayerConnectionEvent`

Server registered a player connection.

```csharp
context.Events.Player.Connected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.Disconnected` — `LegacyPlayerConnectionEvent`

Server handles a player disconnect.

```csharp
context.Events.Player.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.NicknameChanged` — `LegacyPlayerConnectionEvent`

Server-side nickname change.

```csharp
context.Events.Player.NicknameChanged.Subscribe(e => context.Logger.LogInfo(e.PreviousNickname));
```

#### `Player.BeforeChat` — `LegacyChatEvent`

Before server chat processing; Text is mutable and Cancel prevents it.

```csharp
context.Events.Player.BeforeChat.Subscribe(e => context.Logger.LogInfo(e.Text));
```

### Vehicle

#### `Vehicle.Spawned` — `LegacyControlEvent`

Vehicle activation, including pooling.

```csharp
context.Events.Vehicle.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Despawned` — `LegacyControlEvent`

Vehicle deactivation.

```csharp
context.Events.Vehicle.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Destroyed` — `LegacyHealthEvent`

Vehicle health crossed to nonpositive.

```csharp
context.Events.Vehicle.Destroyed.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.HealthChanged` — `LegacyHealthEvent`

Vehicle health change.

```csharp
context.Events.Vehicle.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.BeforeDamage` — `LegacyDamageEvent`

Before authoritative vehicle damage.

```csharp
context.Events.Vehicle.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Vehicle.Repaired` — `LegacyControlEvent`

Native repair completed.

```csharp
context.Events.Vehicle.Repaired.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

### Weapon

#### `Weapon.BeforeFire` — `LegacyWeaponEvent`

Before local Fire; Cancel prevents the call.

```csharp
context.Events.Weapon.BeforeFire.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.FireCalled` — `LegacyWeaponEvent`

Fire returned; this does not confirm a hit or ammunition use.

```csharp
context.Events.Weapon.FireCalled.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.Selected` — `LegacyWeaponSelectionEvent`

Character weapon selected.

```csharp
context.Events.Weapon.Selected.Subscribe(e => context.Logger.LogInfo(e.Current));
```

### Modes

#### `Modes.StateChanged` — `LegacyModeEvent`

Online mode state changed.

```csharp
context.Events.Modes.StateChanged.Subscribe(e => context.Logger.LogInfo(e.State));
```

### CS

#### `CS.MatchStarted` — `LegacyModeEvent`

CS entered the Race state.

```csharp
context.Events.CS.MatchStarted.Subscribe(e => context.Logger.LogInfo(e.State));
```

#### `CS.MatchEnded` — `LegacyModeEvent`

CS entered the Complite state.

```csharp
context.Events.CS.MatchEnded.Subscribe(e => context.Logger.LogInfo(e.State));
```

### Network

#### `Network.Started` — `LegacyNetworkLifecycleEvent`

Client/server networking started.

```csharp
context.Events.Network.Started.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Stopped` — `LegacyNetworkLifecycleEvent`

Client/server networking stopped.

```csharp
context.Events.Network.Stopped.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Ready` — `LegacyNetworkEvent`

A compatible PTAPI peer for this context negotiated.

```csharp
context.Events.Network.Ready.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```

#### `Network.Disconnected` — `LegacyNetworkEvent`

A negotiated PTAPI peer for this context disconnected.

```csharp
context.Events.Network.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```


## Event arguments and mutation

| Type | Members |
|---|---|
| LegacyControlEvent | Control, IsServer, IsOnline |
| LegacyDamageEvent | LegacyControlEvent + OriginalAmount, Amount (set), Source (WhoKill), Cancel (set) |
| LegacyHealthEvent | LegacyControlEvent + Previous, Current, IsInitialization |
| LegacySeatEvent | LegacyControlEvent + PreviousVehicle, Vehicle |
| LegacyPlayerConnectionEvent | Player (NetInputControl), Nickname, PreviousNickname, IsServer |
| LegacyChatEvent | Player, Text (set), Cancel (set) |
| LegacyWeaponEvent | Weapon (Weapone), IsServer, Cancel (set) |
| LegacyWeaponSelectionEvent | LegacyControlEvent + Previous, Current (Weapone) |
| LegacyModeEvent | Mode (Net_BaseEvent), PreviousState, State, IsServer |
| LegacyNetworkEvent | Peer, IsServer |
| LegacyNetworkLifecycleEvent | IsServer |
Only members marked `(set)` are mutable. A later subscriber cannot undo Cancel=true. Amount must be finite and in 0..100000; chat is limited to 2048 characters. Spawned does not guarantee loaded visuals. Do not retain references to deactivated objects or disconnected peers.
```csharp
context.Events.Player.BeforeDamage.Subscribe(e => {
    if (e.IsServer) e.Amount *= 0.5f;
});
context.Events.Player.BeforeChat.Subscribe(e => {
    if (e.Text == "/sample") e.Cancel = true;
});
```


## Find game objects through context.Game

Call these methods on the Unity thread. Each result is a snapshot. Missing, destroyed, and inactive objects return `false` with a `null` output. Look up objects again after character initialization, respawn, or a seat change.

| Method | Result |
|---|---|
| `TryGetLocalPlayer(out PlayerControl player)` | The local character. Returns `false` on a dedicated server. |
| `TryGetPlayer(NetInputControl networkPlayer, out PlayerControl player)` | The active character for the network player on this game instance. On the server, pass `message.Sender.Player` from PTAPI. The lookup can return `false` before the character spawns. |
| `TryGetVehicle(Control control, out CarControl vehicle)` | The supplied active car or the car the character is seated in. Returns `false` for a character on foot. |
| `TryGetVehicleOwner(CarControl vehicle, out NetInputControl networkPlayer)` | The network owner known to this side. Returns `false` for offline cars, unowned cars, and owners awaiting replication. |

The network owner and driver can be different players. An owner entry can outlive the connection. For server actions, validate the sender, permissions, and current vehicle state on the server.

```csharp
var game = context.Game;
if (message.IsServer &&
    game.TryGetPlayer(message.Sender.Player, out var character) &&
    game.TryGetVehicle(character, out var car) &&
    game.TryGetVehicleOwner(car, out var owner) && owner == message.Sender.Player)
{
    context.Logger.LogInfo(car.name);
}
```

## Game actions: context.Game

Actions change real state through native methods and produce the corresponding events. Mutations require server authority or offline play; Health is read-only. Reentrant external mutations during an internal BCL operation are rejected.


### `Health(Control target)`

Reads the existing target health as float.

```csharp
float hp = context.Game.Health(car);
```


### `Damage(Control target, float amount)`

Applies finite damage in 0..100000 through MinusLive.

```csharp
context.Game.Damage(car, 10f);
```


### `SetHealth(Control target, float health)`

Sets finite health in 0..100.

```csharp
context.Game.SetHealth(car, 80f);
```


### `Teleport(Control target, Vector3 position, Quaternion rotation)`

Teleports and synchronizes the object. For a seated character target the parent vehicle or use Respawn. Position/quaternion must be finite; quaternion must be nonzero.

```csharp
context.Game.Teleport(car, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Respawn(NetInputControl player, Vector3 position, Quaternion rotation)`

Server only; requires an initialized player. Performs native respawn outside the vehicle.

```csharp
context.Game.Respawn(player, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Repair(CarControl vehicle)`

Performs native vehicle repair.

```csharp
context.Game.Repair(car);
```

## Map markers and checkpoints

Use `context.Game` on the client Unity thread to work with the map. Call `Dispose()` on a returned marker or checkpoint to remove it early. The context releases any remaining markers and checkpoints when unloaded.

### `TryGetUserWaypoint(out Vector3 position)`

Return `true` and the position of the active native user waypoint, or `false` when there is no active waypoint.

```csharp
if (context.Game.TryGetUserWaypoint(out Vector3 position))
    context.Logger.LogInfo(position);
```

### `TrySetUserWaypoint(Vector3 position)`

Place or move the native user waypoint. Return `false` if the in-game waypoint object has yet to initialize or is unavailable. The navigator uses it as a destination.

```csharp
bool placed = context.Game.TrySetUserWaypoint(destination);
```

### `AddMapMarker(Vector3 position, Color color, string label = null, Sprite icon = null, bool route = false)`

Add a marker with a color, label and `Sprite`. A null icon uses the native sprite when available. With `route: true`, the marker is a navigation destination. The most recently added active route marker takes precedence over the native user waypoint.

```csharp
IDisposable marker = context.Game.AddMapMarker(destination, Color.cyan, "Meeting point", route: true);
```

### `AddMapCheckpoint(Vector3 position, Quaternion rotation, float radius = 12f, bool finish = false, bool showIcon = true, bool showEventPoint = true, Action collected = null)`

Place `RaceStrelka` or `RaceStrelka_Finish` on the client. `showIcon` controls the arrow or finish symbol, and `showEventPoint` controls the additional event object. `Radius` changes the collection radius and scales the visual along X and Z. When the character or their vehicle first enters the radius, the checkpoint removes itself and invokes `collected`.

```csharp
ILegacyMapCheckpoint checkpoint = context.Game.AddMapCheckpoint(
    destination, Quaternion.identity, finish: true, showIcon: false,
    collected: () => context.Logger.LogInfo("Checkpoint reached"));
checkpoint.Radius = 16f;
```

---

[API index](README.md)
