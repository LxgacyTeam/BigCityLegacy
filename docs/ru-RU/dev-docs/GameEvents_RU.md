[Русский](../../ru-RU/dev-docs/GameEvents_RU.md) | [English](../../en-US/dev-docs/GameEvents_EN.md) | [中文](../../zh-CN/dev-docs/GameEvents_ZH.md)

# Game Event API (GEAPI)

`context.Events` содержит потоки `ILegacyEvent<T>`, `context.Game` — операции над игровыми объектами. Подписки наблюдают реальные вызовы игры; вручную публиковать события жизненного цикла нельзя.

### `ILegacyEvent<T>.Subscribe(Action<T> handler, int priority = 0)`

Возвращает IDisposable; контекст снимает подписку при освобождении. Внешний priority ограничен -1000..1000: больший выполняется раньше, при равенстве — порядок регистрации. Внутренние подписки BCL имеют приоритет. Ошибка обработчика логируется и не останавливает остальных.

```csharp
var subscription = context.Events.Player.Respawned.Subscribe(
    e => context.Logger.LogInfo(e.Control.name), priority: 10);
subscription.Dispose();
```


## Справочник событий

Каждое имя ниже используется как `context.Events.<Group>.<Event>.Subscribe(...)`. Пример у каждого события показывает доступное поле; в обработчике можно выполнять собственную логику.

### Player

#### `Player.Spawned` — `LegacyControlEvent`

Активация персонажа, включая пул.

```csharp
context.Events.Player.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Despawned` — `LegacyControlEvent`

Деактивация персонажа.

```csharp
context.Events.Player.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Respawned` — `LegacyControlEvent`

Респавн на сервере и клиенте без дублирования host.

```csharp
context.Events.Player.Respawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Player.Died` — `LegacyHealthEvent`

Здоровье перешло из положительного в неположительное.

```csharp
context.Events.Player.Died.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.HealthChanged` — `LegacyHealthEvent`

Изменение здоровья, включая репликацию и инициализацию.

```csharp
context.Events.Player.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Player.BeforeDamage` — `LegacyDamageEvent`

До авторитетного уменьшения здоровья; Amount можно изменить, Cancel отменяет.

```csharp
context.Events.Player.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Player.VehicleChanged` — `LegacySeatEvent`

Смена текущего транспорта/места персонажа.

```csharp
context.Events.Player.VehicleChanged.Subscribe(e => context.Logger.LogInfo(e.Vehicle));
```

#### `Player.Connected` — `LegacyPlayerConnectionEvent`

Сервер зарегистрировал подключение игрока.

```csharp
context.Events.Player.Connected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.Disconnected` — `LegacyPlayerConnectionEvent`

Сервер обрабатывает отключение игрока.

```csharp
context.Events.Player.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Nickname));
```

#### `Player.NicknameChanged` — `LegacyPlayerConnectionEvent`

Смена ника на сервере.

```csharp
context.Events.Player.NicknameChanged.Subscribe(e => context.Logger.LogInfo(e.PreviousNickname));
```

#### `Player.BeforeChat` — `LegacyChatEvent`

До обработки чата на сервере; Text можно изменить, Cancel отменяет.

```csharp
context.Events.Player.BeforeChat.Subscribe(e => context.Logger.LogInfo(e.Text));
```

### Vehicle

#### `Vehicle.Spawned` — `LegacyControlEvent`

Активация транспорта, включая пул.

```csharp
context.Events.Vehicle.Spawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Despawned` — `LegacyControlEvent`

Деактивация транспорта.

```csharp
context.Events.Vehicle.Despawned.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

#### `Vehicle.Destroyed` — `LegacyHealthEvent`

Здоровье транспорта перешло в неположительное.

```csharp
context.Events.Vehicle.Destroyed.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.HealthChanged` — `LegacyHealthEvent`

Изменение здоровья транспорта.

```csharp
context.Events.Vehicle.HealthChanged.Subscribe(e => context.Logger.LogInfo(e.Current));
```

#### `Vehicle.BeforeDamage` — `LegacyDamageEvent`

До авторитетного урона транспорту.

```csharp
context.Events.Vehicle.BeforeDamage.Subscribe(e => context.Logger.LogInfo(e.Amount));
```

#### `Vehicle.Repaired` — `LegacyControlEvent`

Завершён штатный ремонт.

```csharp
context.Events.Vehicle.Repaired.Subscribe(e => context.Logger.LogInfo(e.Control.name));
```

### Weapon

#### `Weapon.BeforeFire` — `LegacyWeaponEvent`

Перед локальным Fire; Cancel отменяет вызов.

```csharp
context.Events.Weapon.BeforeFire.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.FireCalled` — `LegacyWeaponEvent`

Вызов Fire завершён; это не подтверждает попадание или расход патрона.

```csharp
context.Events.Weapon.FireCalled.Subscribe(e => context.Logger.LogInfo(e.Weapon));
```

#### `Weapon.Selected` — `LegacyWeaponSelectionEvent`

Выбрано оружие персонажа.

```csharp
context.Events.Weapon.Selected.Subscribe(e => context.Logger.LogInfo(e.Current));
```

### Modes

#### `Modes.StateChanged` — `LegacyModeEvent`

Изменилось состояние сетевого игрового режима.

```csharp
context.Events.Modes.StateChanged.Subscribe(e => context.Logger.LogInfo(e.State));
```

### CS

#### `CS.MatchStarted` — `LegacyModeEvent`

Режим CS перешёл в состояние Race.

```csharp
context.Events.CS.MatchStarted.Subscribe(e => context.Logger.LogInfo(e.State));
```

#### `CS.MatchEnded` — `LegacyModeEvent`

Режим CS перешёл в состояние Complite.

```csharp
context.Events.CS.MatchEnded.Subscribe(e => context.Logger.LogInfo(e.State));
```

### Network

#### `Network.Started` — `LegacyNetworkLifecycleEvent`

Запущена клиентская или серверная сеть.

```csharp
context.Events.Network.Started.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Stopped` — `LegacyNetworkLifecycleEvent`

Клиентская или серверная сеть остановлена.

```csharp
context.Events.Network.Stopped.Subscribe(e => context.Logger.LogInfo(e.IsServer));
```

#### `Network.Ready` — `LegacyNetworkEvent`

Согласован совместимый PTAPI-peer этого контекста.

```csharp
context.Events.Network.Ready.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```

#### `Network.Disconnected` — `LegacyNetworkEvent`

Согласованный PTAPI-peer этого контекста отключился.

```csharp
context.Events.Network.Disconnected.Subscribe(e => context.Logger.LogInfo(e.Peer.ConnectionId));
```


## Аргументы и изменение результата

| Type | Поля |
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
Только поля с `(set)` доступны для изменения. Cancel после true нельзя вернуть в false другим подписчиком. Amount должен быть конечным и находиться в 0..100000; чат — не более 2048 символов. Spawned не гарантирует завершённую загрузку графики. Не сохраняйте ссылки на отключённые объекты/peer.
```csharp
context.Events.Player.BeforeDamage.Subscribe(e => {
    if (e.IsServer) e.Amount *= 0.5f;
});
context.Events.Player.BeforeChat.Subscribe(e => {
    if (e.Text == "/sample") e.Cancel = true;
});
```


## Поиск игровых объектов через context.Game

Все методы вызываются из Unity-потока. Результат — текущий снимок. Если объект отсутствует, уничтожен или ещё не активен, метод возвращает `false` и записывает `null` в выходной параметр. Повторите поиск после загрузки персонажа, респавна или смены места.

| Метод | Что возвращает |
|---|---|
| `TryGetLocalPlayer(out PlayerControl player)` | Персонажа местного игрока. На выделенном сервере возвращает `false`. |
| `TryGetPlayer(NetInputControl networkPlayer, out PlayerControl player)` | Активного персонажа сетевого игрока в текущем процессе. На сервере передайте `message.Sender.Player` из PTAPI. Сразу после подключения и до создания персонажа поиск может вернуть `false`. |
| `TryGetVehicle(Control control, out CarControl vehicle)` | Переданный активный автомобиль или автомобиль, в котором сидит персонаж. Для персонажа на ногах возвращает `false`. |
| `TryGetVehicleOwner(CarControl vehicle, out NetInputControl networkPlayer)` | Владельца сетевого автомобиля, известного на этой стороне. У офлайн-машины, транспорта без владельца и ещё не реплицированного владельца результат `false`. |

Владелец и водитель могут быть разными игроками. Наличие сетевого владельца не гарантирует активного соединения. Для серверных действий проверяйте отправителя, права и состояние транспорта на сервере.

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

## Игровые действия: context.Game

Методы изменяют настоящее состояние через игровые методы и порождают соответствующие события. Изменения требуют серверного владения или офлайн-режима; чтение Health доступно отдельно. Во время приоритетной внутренней операции BCL внешний повторный вызов изменения отклоняется.


### `Health(Control target)`

Читает float здоровья существующего объекта.

```csharp
float hp = context.Game.Health(car);
```


### `Damage(Control target, float amount)`

Наносит конечный урон 0..100000 через MinusLive.

```csharp
context.Game.Damage(car, 10f);
```


### `SetHealth(Control target, float health)`

Задаёт конечное здоровье 0..100.

```csharp
context.Game.SetHealth(car, 80f);
```


### `Teleport(Control target, Vector3 position, Quaternion rotation)`

Телепортирует и синхронизирует объект. Для сидящего персонажа укажите родительский транспорт либо используйте Respawn. Позиция и quaternion конечные, quaternion ненулевой.

```csharp
context.Game.Teleport(car, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Respawn(NetInputControl player, Vector3 position, Quaternion rotation)`

Только сервер: требует инициализированного игрока. Выполняет штатный респавн с выходом из транспорта.

```csharp
context.Game.Respawn(player, new Vector3(0, 5, 0), Quaternion.identity);
```


### `Repair(CarControl vehicle)`

Выполняет штатный ремонт транспорта.

```csharp
context.Game.Repair(car);
```

## Метки и чекпойнты

Для карты используйте `context.Game` на клиенте в Unity-потоке. Возвращаемые объекты меток можно вызвать через `Dispose()`, чтобы удалить их досрочно. Контекст освобождает оставшиеся объекты при выгрузке плагина.

### `TryGetUserWaypoint(out Vector3 position)`

Возвращает `true` и координаты активной пользовательской путевой метки. Если метки нет, возвращает `false`.

```csharp
if (context.Game.TryGetUserWaypoint(out Vector3 position))
    context.Logger.LogInfo(position);
```

### `TrySetUserWaypoint(Vector3 position)`

Ставит или перемещает штатную пользовательскую метку. Возвращает `false`, если игровой объект метки ещё не создан или недоступен. Навигатор использует её как точку назначения.

```csharp
bool placed = context.Game.TrySetUserWaypoint(destination);
```

### `AddMapMarker(Vector3 position, Color color, string label = null, Sprite icon = null, bool route = false)`

Создаёт метку с заданными цветом, подписью и `Sprite`. При `icon: null` используется штатный спрайт, если он загружен. С `route: true` метка задаёт цель для навигатора. Последняя добавленная активная метка с маршрутом имеет приоритет над пользовательской меткой.

```csharp
IDisposable marker = context.Game.AddMapMarker(destination, Color.cyan, "Meeting point", route: true);
```

### `AddMapCheckpoint(Vector3 position, Quaternion rotation, float radius = 12f, bool finish = false, bool showIcon = true, bool showEventPoint = true, Action collected = null)`

Размещает `RaceStrelka` или `RaceStrelka_Finish` для локального сбора. `showIcon` управляет стрелкой или символом финиша, `showEventPoint` — дополнительным объектом события. `Radius` меняет радиус сбора и пропорционально масштабирует визуал по X и Z. При первом входе персонажа или его машины в радиус метка удаляется и вызывается `collected`.

```csharp
ILegacyMapCheckpoint checkpoint = context.Game.AddMapCheckpoint(
    destination, Quaternion.identity, finish: true, showIcon: false,
    collected: () => context.Logger.LogInfo("Checkpoint reached"));
checkpoint.Radius = 16f;
```

---

[API index](README.md)
