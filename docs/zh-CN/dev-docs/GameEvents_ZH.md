[Русский](../../ru-RU/dev-docs/GameEvents_RU.md) | [English](../../en-US/dev-docs/GameEvents_EN.md) | [中文](../../zh-CN/dev-docs/GameEvents_ZH.md)

# Game Event API (GEAPI)

`context.Events` 提供事件流，`context.Game` 提供游戏对象操作。订阅观察真实游戏调用，不支持伪造生命周期事件。

### `ILegacyEvent<T>.Subscribe(Action<T> handler, int priority = 0)`

返回 IDisposable，上下文释放时移除订阅。外部优先级限制为 -1000..1000，高值先执行，相同时按注册顺序；BCL 内部处理优先。处理器异常记录后隔离。

```csharp
var subscription = context.Events.Player.Respawned.Subscribe(
    e => context.Logger.LogInfo(e.Control.name), priority: 10);
subscription.Dispose();
```


## 事件目录

各事件以 `context.Events.<Group>.<Event>.Subscribe(...)` 使用，下面的示例展示可用字段，可替换为实际处理逻辑。

### Player

#### `Player.Spawned` — `LegacyControlEvent`

角色激活，包括对象池。

```csharp
context.Events.Player.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Despawned` — `LegacyControlEvent`

角色停用。

```csharp
context.Events.Player.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Respawned` — `LegacyControlEvent`

服务器/客户端重生，Host 不重复。

```csharp
context.Events.Player.Respawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Died` — `LegacyHealthEvent`

生命值从正数降至非正数。

```csharp
context.Events.Player.Died.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.HealthChanged` — `LegacyHealthEvent`

生命变化，包括同步和初始化。

```csharp
context.Events.Player.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.BeforeDamage` — `LegacyDamageEvent`

权威生命值降低前，可修改 Amount 或通过 Cancel 取消。

```csharp
context.Events.Player.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Player.VehicleChanged` — `LegacySeatEvent`

角色车辆/座位变化。

```csharp
context.Events.Player.VehicleChanged.Subscribe(e => context.Logger.LogInfo(e.Vehicle));
```

#### `Player.Connected` — `LegacyPlayerConnectionEvent`

服务器注册玩家连接。

```csharp
context.Events.Player.Connected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.Disconnected` — `LegacyPlayerConnectionEvent`

服务器处理玩家断线。

```csharp
context.Events.Player.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.NicknameChanged` — `LegacyPlayerConnectionEvent`

服务器昵称变化。

```csharp
context.Events.Player.NicknameChanged.Subscribe(e => context.Logger.LogInfo(e.PreviousNickname));
```

#### `Player.BeforeChat` — `LegacyChatEvent`

服务器聊天处理前，可修改 Text 或取消。

```csharp
context.Events.Player.BeforeChat.Subscribe(e => context.Logger.LogInfo(e.Text));
```

### Vehicle

#### `Vehicle.Spawned` — `LegacyControlEvent`

车辆激活，包括对象池。

```csharp
context.Events.Vehicle.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Despawned` — `LegacyControlEvent`

车辆停用。

```csharp
context.Events.Vehicle.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Destroyed` — `LegacyHealthEvent`

车辆生命降为非正数。

```csharp
context.Events.Vehicle.Destroyed.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.HealthChanged` — `LegacyHealthEvent`

车辆生命变化。

```csharp
context.Events.Vehicle.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.BeforeDamage` — `LegacyDamageEvent`

权威车辆伤害前。

```csharp
context.Events.Vehicle.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Vehicle.Repaired` — `LegacyControlEvent`

原生修理完成。

```csharp
context.Events.Vehicle.Repaired.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

### Weapon

#### `Weapon.BeforeFire` — `LegacyWeaponEvent`

本地 Fire 前，可取消调用。

```csharp
context.Events.Weapon.BeforeFire.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.FireCalled` — `LegacyWeaponEvent`

Fire 返回，不代表命中或消耗弹药。

```csharp
context.Events.Weapon.FireCalled.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.Selected` — `LegacyWeaponSelectionEvent`

角色选择武器。

```csharp
context.Events.Weapon.Selected.Subscribe(e => context.Logger.LogInfo(e.Current));
```

### Modes

#### `Modes.StateChanged` — `LegacyModeEvent`

在线模式状态变化。

```csharp
context.Events.Modes.StateChanged.Subscribe(e => context.Logger.LogInfo(e.State));
```

### CS

#### `CS.MatchStarted` — `LegacyModeEvent`

CS 进入 Race 状态。

```csharp
context.Events.CS.MatchStarted.Subscribe(e => context.Logger.LogInfo(e.State));
```

#### `CS.MatchEnded` — `LegacyModeEvent`

CS 进入 Complite 状态。

```csharp
context.Events.CS.MatchEnded.Subscribe(e => context.Logger.LogInfo(e.State));
```

### Network

#### `Network.Started` — `LegacyNetworkLifecycleEvent`

客户端/服务器网络启动。

```csharp
context.Events.Network.Started.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Stopped` — `LegacyNetworkLifecycleEvent`

客户端/服务器网络停止。

```csharp
context.Events.Network.Stopped.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Ready` — `LegacyNetworkEvent`

此上下文的兼容 PTAPI peer 已协商。

```csharp
context.Events.Network.Ready.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```

#### `Network.Disconnected` — `LegacyNetworkEvent`

此上下文的已协商 PTAPI peer 断开。

```csharp
context.Events.Network.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```


## 事件参数与结果修改

| Type | 字段 |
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
仅标记 `(set)` 的字段可修改，Cancel=true 不可被后续订阅撤销。Amount 必须有限且在 0..100000，聊天最多 2048 字符。Spawned 不保证图形加载完成，不应保留停用对象或断线 peer 引用。
```csharp
context.Events.Player.BeforeDamage.Subscribe(e => {
    if (e.IsServer) e.Amount *= 0.5f;
});
context.Events.Player.BeforeChat.Subscribe(e => {
    if (e.Text == "/sample") e.Cancel = true;
});
```


## 通过 context.Game 查找游戏对象

请在 Unity 主线程调用这些方法。每次调用返回当前状态的快照。对象不存在、已销毁或尚未激活时，方法返回 `false`，输出参数为 `null`。角色加载、重生或换座后请重新查找。

| 方法 | 返回结果 |
|---|---|
| `TryGetLocalPlayer(out PlayerControl player)` | 本地玩家角色。专用服务器上返回 `false`。 |
| `TryGetPlayer(NetInputControl networkPlayer, out PlayerControl player)` | 当前游戏实例中网络玩家对应的活动角色。服务端可传入 PTAPI 的 `message.Sender.Player`。角色生成前可能返回 `false`。 |
| `TryGetVehicle(Control control, out CarControl vehicle)` | 传入的活动车辆，或角色当前乘坐的车辆。角色步行时返回 `false`。 |
| `TryGetVehicleOwner(CarControl vehicle, out NetInputControl networkPlayer)` | 当前端已知的车辆网络所有者。离线车辆、无主车辆或所有者尚未同步时返回 `false`。 |

车辆所有者与驾驶员可能不同。所有者记录可能在断开连接后继续存在。执行服务端操作时，请在服务端验证发送方、权限和车辆的当前状态。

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

## 游戏操作：context.Game

通过原生方法修改真实状态并产生事件。修改需服务器权威或离线模式，Health 只读取。BCL 内部权威操作期间拒绝外部重入修改。


### `Health(Control target)`

读取现有对象 float 生命值。

```csharp
float hp = context.Game.Health(car);
```


### `Damage(Control target, float amount)`

通过 MinusLive 施加 0..100000 有限伤害。

```csharp
context.Game.Damage(car, 10f);
```


### `SetHealth(Control target, float health)`

设定 0..100 有限生命值。

```csharp
context.Game.SetHealth(car, 80f);
```


### `Teleport(Control target, Vector3 position, Quaternion rotation)`

传送并同步对象。已乘车角色应传送父车辆或使用 Respawn。位置与四元数需有限且四元数非零。

```csharp
context.Game.Teleport(car, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Respawn(NetInputControl player, Vector3 position, Quaternion rotation)`

仅服务器且玩家已初始化；执行原生重生并退出车辆。

```csharp
context.Game.Respawn(player, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Repair(CarControl vehicle)`

执行原生车辆修理。

```csharp
context.Game.Repair(car);
```

## 地图标记与检查点

在客户端 Unity 线程通过 `context.Game` 操作地图。可调用返回对象的 `Dispose()` 提前移除标记或检查点。卸载时，上下文会清理剩余对象。

### `TryGetUserWaypoint(out Vector3 position)`

存在已启用的原版用户路线标记时，返回 `true` 和其坐标。没有可用标记时返回 `false`。

```csharp
if (context.Game.TryGetUserWaypoint(out Vector3 position))
    context.Logger.LogInfo(position);
```

### `TrySetUserWaypoint(Vector3 position)`

放置或移动原版用户路线标记。标记对象尚未初始化或不可用时返回 `false`。导航器将该位置用作目的地。

```csharp
bool placed = context.Game.TrySetUserWaypoint(destination);
```

### `AddMapMarker(Vector3 position, Color color, string label = null, Sprite icon = null, bool route = false)`

创建带颜色、标签与 `Sprite` 的标记。`icon` 为 null 时使用已加载的原版图标。`route: true` 将其设为导航目的地。最近添加且仍有效的路线标记优先于原版路线标记。

```csharp
IDisposable marker = context.Game.AddMapMarker(destination, Color.cyan, "Meeting point", route: true);
```

### `AddMapCheckpoint(Vector3 position, Quaternion rotation, float radius = 12f, bool finish = false, bool showIcon = true, bool showEventPoint = true, Action collected = null)`

在客户端放置 `RaceStrelka` 或 `RaceStrelka_Finish`。`showIcon` 控制箭头或终点图标，`showEventPoint` 控制额外活动对象。`Radius` 改变触发半径，并按 X 和 Z 轴缩放视觉效果。角色或所驾车辆首次进入范围时，检查点自动移除并调用 `collected`。

```csharp
ILegacyMapCheckpoint checkpoint = context.Game.AddMapCheckpoint(
    destination, Quaternion.identity, finish: true, showIcon: false,
    collected: () => context.Logger.LogInfo("Checkpoint reached"));
checkpoint.Radius = 16f;
```

---

[API index](README.md)
