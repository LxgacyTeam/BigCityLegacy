# 服务器

## 游戏服务器（Game Server）

每个游戏服务器运行一个在线大厅。客户端可以通过地址和游戏端口直连。如需在游戏内服务器列表中发布一个或多个大厅，请配置 [Mirror](#mirror-服务器)。Master 同时运行游戏服务器与内置 Mirror，Base 单独运行游戏服务器。

### 启动服务器

将 BigCityLegacy 安装到独立的游戏目录。使用 `-bend_GameServer` 直接启动游戏，也可使用 `runServer.cmd` 或 `runServer.sh`。以无图形模式运行时，加上 `-batchmode -nographics`。

```text
game.exe -bend_GameServer -batchmode -nographics
game.exe -bend_GameServer -batchmode -nographics -serverConfig:"C:\Servers\race.toml"
```

服务器默认读取 `BigCityLegacy/config/ServerConfig.toml`，并在首次启动时创建该文件。`-serverConfig` 可选择其他 TOML 文件。显式启动参数优先于 TOML。使用 `-键:值` 格式，带空格的值用双引号包裹。TOML 中的相对路径从游戏根目录计算。留空时使用可用的默认路径。

### 大厅模式与设置

下面的设置足以首次启动。直连时使用游戏端口 `7800`。如需同时运行内置 Mirror，将 `masterServer` 设为 `true`（默认值）。

```toml
[server]
port = 7800
maxConn = 16
Mode = "None"

[mirror]
masterServer = false
```

| `Mode` | 游戏模式 |
| --- | --- |
| `None` | 自由漫游（FreeRoam）。 |
| `RP` | 禁用武器的自由漫游。 |
| `Race` | 轮换在线竞速活动。 |
| `RaceParcur` | 轮换在线跑酷赛道。 |
| `CS` | 警匪对抗团队比赛。 |
| `CS_Sur` | 生存模式自由对抗。 |

`port` 的范围为 1–65535，`maxConn` 的范围为 1–100。`lang` 设置大厅语言，默认 `en`。仓库中提供了完整的配置示例。 [ServerConfig.toml](../../../config_example/ServerConfig.toml)

| `[server]` 中的设置 | 用途 |
| --- | --- |
| `maxCars`、`maxCarsByPlayer` | 全服与每名玩家的车辆数量上限，默认为 100 和 15。 |
| `maxBombs`、`maxBombsByPlayer` | 全服与每名玩家的炸弹数量上限，默认为 1000 和 100。 |
| `CarSpawnTimeout`、`maxVinylLayers` | 同一玩家生成车辆的间隔（1000 毫秒）和贴花层数上限（默认 1024）。 |
| `maxNikLength`、`maxChatLength` | 昵称长度上限（20）和聊天消息长度上限（默认 60，范围 1–1024）。 |
| `idleKickTimeout`、`disconnectedKickTimeout` | 空闲（120 秒）和断开连接（30 秒）超时。写法示例为 `"120s"` 和 `"30000ms"`。 |
| `noChatEvents`、`noKillChat` | 分别关闭进出提示和击杀聊天通知。 |
| `globalDamageCooldown`、`noCsDamageCooldown` | 分别在 CS/CS_Sur 比赛之外启用重生伤害保护，以及在这两类比赛中关闭默认保护。 |
| `useVanillaRespawn`、`requireFingerprint` | 分别使用原版重生点选择方式，以及要求连接方提供机器 fingerprint。 |

车辆或炸弹上限设为 `0` 可取消对应限制。`maxVinylLayers` 设为 `0` 时采用 4096 层的技术上限。

### 配置文件与重载

| `[files]` 中的键 | 加载内容 |
| --- | --- |
| `eventsDir` | 活动分类目录，默认 `BigCityLegacy/events`。 |
| `vehiclesDir` | ZIP 车型目录，默认 `BigCityLegacy/vehicles`。多个安装可读取同一目录，各自保存解包缓存。 |
| `raceCarPools` | 可选的竞速和跑酷车辆列表 JSON。 |
| `respawnPoints`、`banList` | `BigCityLegacy/config` 下的 `RespawnPoints.json` 和 `BanList.json`。 |
| `pluginsPolicy`、`alerts` | `BigCityLegacy/config` 下的 `PluginsPolicy.json` 和 `Alerts.toml`。 |
| `serversList` | Mirror 大厅列表，默认 `BigCityLegacy/config/ServersList.json`。 |

使用 `reloadcfg` 重载活动、重生点、封禁、准入规则与提示模板。使用 `reloadmirror` 重载 Mirror 列表。修改 TOML 设置、路径或车辆池后需重启服务器。`showcfg` 可显示当前启动参数。`[console]` 控制控制台窗口及命令（`noServerConsole`、`noServerCli`、`verboseServerConsole`）和更新检查（`noUpdCheck`）。

### 活动与车辆

运行含活动的模式时，将对应分类中的文件放入 `eventsDir`。[LegacyEventEditor 指南](events_ZH.md)介绍了随附活动、编辑和部署流程。

`raceCarPools` 中的 `race` 与 `parkour` 将分类名称对应到车辆预制体名称列表。每次活动开始时，服务器随机选择一个有效的非空分类。没有可用分类时沿用游戏原有选择方式。在 `[server]` 中设置 `raceUseCustomCars = true` 可让服务器已安装的自定义车辆进入车辆池。 [RaceCarPools.json](../../../config_example/RaceCarPools.json)

在服务器和客户端上安装相同的 ZIP 车型，以使外观和物理行为一致。缺少文件的一端使用替代车型。生成服务器缺少的车型时，BCL 客户端会提示物理行为可能有差异。

### 同步校验

服务器在转发前校验 PlayerXml（角色数据）和 CarXml（车辆数据）的结构，格式错误的文档可能被拒绝。排查兼容问题时，可在 `[server]` 中设置 `noXmlValidation = true` 并重启。传输与贴花层数限制继续有效。插件自己的同步数据通过 [PTAPI](../dev-docs/PluginTransport_ZH.md) 传输。

## Mirror 服务器

Mirror 查询游戏服务器并向客户端提供大厅列表。列表决定在线菜单显示哪些大厅，以及哪些大厅可参与自动选择。在 `[mirror]` 中设置 `masterServer = true` 可启用内置 Mirror，`masterPort` 设置端口（默认 35000）。一个 Mirror 可以发布多个游戏服务器，其余大厅可使用 `masterServer = false`。

独立版 Mirror 使用 .NET 8，并读取同一格式的 `ServersList.json`。运行 `dotnet LegacyMirrorServer.dll -serversList:ServersList.json -masterPort:35000`。`"lang": ""` 隐藏语言标记。省略该字段时使用游戏服务器报告的语言。

Mirror 服务器的配置存储在独立的 JSON 配置文件中，默认路径为 `BigCityLegacy/config/ServersList.json`。配置示例：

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

### 服务器列表字段

| 字段 | 用途 |
| --- | --- |
| `pollIntervalMs` | 轮询游戏服务器、检查其是否在线的时间间隔。 |
| `staleAfterMs` | 服务器不再可用后，经过多长时间将其列表条目视为已过期。 |
| `servers` | 列表中显示的游戏服务器数组。 |
| `id` | 每台服务器的唯一 ID。 |
| `name` | 菜单中显示的服务器名称。 |
| `connectIp` | 传递给游戏客户端的服务器公网 IP。 |
| `queryIp` | Mirror 用于轮询的服务器 IP。如果服务器位于同一局域网或同一台机器上，将公网 IP 与内部 IP 分开设置会更方便。 |
| `port` | 传递给游戏客户端的服务器端口。 |
| `maxPlayers` | 菜单中显示的服务器最大玩家数。 |
| `lang` | 菜单中显示的服务器语言。 |
| `menuGroup` | 游戏菜单中显示该服务器的分类。可接受的值：`FreeRoam`、`RP`、`Race` 或 `CS`。 |
| `serverMode` | 服务器上的游戏模式。 |
| `onlineProtocolVersion` | 为在线协议版本，默认值为 `95`。全局值由 `BigCityLegacyPlugin.cs` 中的 `OnlineProtocolVersion` 常量定义。Mirror 的自身条目（`self`）使用该值；其他服务器条目可明确指定各自的版本。客户端参数 `-onlineVersion:93` 可降低版本；高于全局值的输入会被限制为全局值。 |
| `includeInAuto` | 是否将该服务器纳入自动连接的候选范围。 |
| `showIfOffline` | 服务器离线时是否仍在游戏中显示。 |
| `self` | 标记内置 Mirror 所在的游戏大厅。最多设置一次。 |

### 客户端发现地址

`PublicMirror.json` 的 `hosts` 接受形如 `{"host": "mirror.example.org", "port": 35000}` 的对象数组。客户端按顺序查询，直到收到服务器列表。修改列表后请增加 `updated_at`。程序集内置的配置提供最后的备用地址。

## 插件准入与 BCL 版本

连接时，BCL 客户端上报自身 BigCityLegacy 版本，以及已加载的 BepInEx 插件 GUID、版本和名称。依赖 DLL 和未被 BepInEx 作为插件加载的文件不在列表中。服务器在创建玩家角色之前决定是否允许进入。`playerinfo <PlayerID>` 显示收到的插件列表。

规则保存在 `BigCityLegacy/config/PluginsPolicy.json`。`allowClientsWithoutManifest` 和 `allowClientsWithoutBclVersion` 分别控制是否允许缺少插件列表或 BCL 版本的客户端。两者默认均为 `true`，`bcl` 默认为 `null`，两个列表均为空，因此原版和旧版客户端可以进入。若要求完整上报，将两个设置均设为 `false`。

`[plugins] noPluginsPolicyAndAlerts = true` 或 `-noPluginsPolicyAndAlerts` 完全关闭服务器的插件/BCL 版本检查和 Alerts 发送。两个文件均不读取，普通封禁仍然有效。该设置在启动时生效。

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

`hardlist` 要求存在指定 GUID 且版本符合规则。`blacklist` 禁止指定 GUID；若设置了版本或范围，则仅禁止匹配的版本。GUID 比较不区分大小写，名称仅用于显示。`version` 要求精确匹配，`minVersion` 和 `maxVersion` 为包含边界的范围；可选择精确版本，或单独/同时使用上下限。缺少的数字段补零（`1.4 == 1.4.0.0`）；预发行版低于对应正式版，build metadata 不参与比较。`bcl` 独立限制 BCL 版本；已上报但不符合规则的版本始终被拒绝，即使允许不报版本。

### 插件启用状态

每条规则的 `controlByStatus` 默认为 `false`。设为 `true` 且插件显式支持 API 时，hardlist 要求启用状态；blacklist 允许已安装但关闭的插件。GUID 与版本检查仍然有效。未支持 API 或未上报状态时，按常规安装情况检查。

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

如果所有不兼容项都能通过状态切换解决，服务器会在生成角色前结束连接尝试，并请求客户端启用/关闭列出的插件。客户端显示服务器地址及重启提醒，等待用户确认。确认前不会调用插件方法；拒绝则不做更改。应用更改或重启后，玩家需重新连接。如果缺少插件或版本不兼容，服务器不会提出部分启用状态更改。可用的安装提示见下文。

每次请求最多 32 个插件。`bcl` 规则不能使用 `controlByStatus`，同一 GUID 也不能在 hardlist 与 blacklist 中同时启用此选项。`playerinfo` 显示 `enabled`、`disabled` 或 `unsupported`。实现方式参见[插件启用 API](../dev-docs/LegacyPluginActivation_ZH.md)。

规则中的 `message` 替换该插件的全局不兼容模板，`extra` 追加一个段落，`bcl` 规则也支持这些字段。所有不兼容项合并显示。缺少插件名称时，使用规则的 `name` 或 GUID。

允许缺少上报时，服务器无法检查该客户端的 hardlist/blacklist；允许缺少 BCL 版本时也不检查该版本。已提交但损坏的上报会被拒绝，不视为缺失。该机制依赖客户端报告的兼容性信息，不能证明客户端没有作弊：修改后的客户端可以伪造上报。

上报限制：最多 256 个插件；GUID/名称各 128 字符；版本 64 字符；二进制列表 20000 字节；包含列表的完整连接 XML 30000 字节。完整列表放不下时，客户端取消连接并显示原因，不发送残缺列表。通道使用原生登录 XML 的附加属性，旧服务器会忽略它们。当前在线协议版本为 95；API 与插件兼容性另行协商。

### Plugin API 自动要求

服务器启用的 ClientRequired 插件自动要求客户端启用对应插件/capability，且 API 与插件协议兼容，即使 allowClientsWithoutManifest=true 也有效。ServerOnly、ClientOptional、ClientOnly 本身不拒绝原版客户端。网络 API 协议独立于 BCL 产品版本。

PluginsPolicy.json 可使用 featureOverrides 数组覆盖代码声明：`{"guid":"com.example.map","featureLevel":"ClientOptional"}` 取消自动要求；`{"guid":"com.example.sync","featureLevel":"ClientRequired","protocolVersion":7}` 增加要求。支持全部四种级别。服务器未安装该 GUID 且省略 protocolVersion 时，接受受支持 API 的任意正数插件协议。显式 hardlist/blacklist 优先级最高，替代对应 GUID 的自动检查并保留原 allowClientsWithoutManifest 语义。reloadcfg 仅影响之后的连接，不重新协商现有 transport 通道。完全禁用 PluginsPolicy/Alerts 会禁用准入要求，但已协商的 PTAPI 仍可使用。

格式及示例参见 [Plugin API](../dev-docs/PluginAPI_ZH.md)。

### 安装必需插件

双方支持安装请求时，客户端会在用户所选仓库查找缺失的 hardlist/ClientRequired 插件并请求确认。服务器仅提供 GUID 和版本限制，不提供下载 URL。确认后加入管理器队列，应用、重启后重新连接。

## 玩家提示

模板保存在 `BigCityLegacy/config/Alerts.toml`。节包括 `plugins`、`missingManifest`、`missingBclVersion`、`invalidManifest`、`banRejected`、`banned`、`kicked`、`welcome`。每节支持 `enabled`、`title`、`message`、`display`、`duration`。省略的节使用内置默认模板。Welcome 默认关闭，其余默认开启；默认类型为 `small`，Welcome 为 `large`。

`banRejected` 用于已被封禁的玩家尝试连接；`banned` 用于封禁已连接玩家。两个模板分别配置。

`small` 使用带 HintBox 的可拖动窗口；`large` 使用 ScrollView；`hint` 在屏幕顶部显示 HintBoxAlt，持续 `duration` 秒（0.1–3600，默认 6）。较长的 small 消息自动启用滚动。Small 与 Large 默认屏蔽输入；Hint 始终不屏蔽输入，也不启用鼠标。最后一个模态 Alert/Dialog 关闭后恢复原有鼠标状态，其他原生菜单仍需要鼠标时除外。拒绝连接和踢出消息在断线后仍保留。队列大小有限；Hint 从实际显示时开始计时。

Alerts.toml 每节都可选填 `titleRu` 和 `messageRu`。客户端按当前游戏语言选择俄语文本；俄语字段缺少或为空时回退至主要字段。PluginsPolicy.json 的每条规则也支持 `messageRu` 和 `extraRu`，包括 `bcl`。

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

双引号字符串使用 `\n` 换行、`\t` 制表；长消息支持三重双引号。TOML 单引号字符串为字面量。JSON 中的 `message`/`extra` 使用标准 JSON 转义。变量仅替换一次，不会再次解析转义序列或 rich text。

| 变量 | 适用范围 |
| --- | --- |
| `{nickname}`、`{serverPort}`、`{bclVersion}`、`{reason}` | 通用模板及手动消息；未知版本为 `not reported`，未指定原因为 `Not specified`。 |
| `{playerId}` | 创建服务器会话后可用，准入前为空字符串。 |
| `{banId}`、`{until}`、`{duration}` | 封禁 ID、到期 Unix 时间戳或 `permanent`、剩余时长或 `perm`。原因来自 `BanList.json` 的 `Reason`。 |
| `{pluginGuid}`、`{pluginName}`、`{pluginVersion}`、`{requiredVersion}`、`{rule}` | 插件/BCL 不兼容；规则为 `hardlist`、`blacklist` 或 `bcl`，未安装插件的版本为 `not installed`。 |

命令：

```text
alert <PlayerID|all> <message> <small|large|hint> [seconds] [title="Text"] [titleRu="Текст"] [messageRu="Текст"] [markdown=true]
alert all "Welcome, {nickname}!\nRead the rules." large
alert all "Maintenance soon" hint 10 title="Notice" titleRu="Объявление" messageRu="Скоро техработы"
help alert
```

封禁时长使用 `s/m/h/d`，不指定则为永久。原因随封禁保存，可用于后续连接被拒绝时的消息。`all` 会为每位接收者分别替换变量。旧版/原版客户端不接收 alert；拒绝连接、踢出或封禁时按原有流程断开，提示 UI 需要 BCL 1.4.2+。服务器立即清理游戏会话，同时最多保留两秒传输时间等待 alert 确认；未收到确认不会保留会话。

启动和执行 `reloadcfg` 时，服务器分别记录 PluginsPolicy 和 Alerts 加载成功或失败的信息。

`reloadcfg` 原子重载 PluginsPolicy 和 Alerts；错误时保留之前可用的一对配置。规则仅影响后续连接，不会自动踢出已连接玩家。启动时配置损坏会阻止服务器启动。可通过 ServerConfig.toml 的 `[files] pluginsPolicy = '...'`、`alerts = '...'`，或 `-pluginsPolicy:"path"`、`-alerts:"path"` 指定路径。相对路径以游戏目录为基准；明确指定但不存在的文件视为错误。

Welcome 等待游戏世界加载、角色生成和 fade 完全结束后显示。

Welcome 带有“不再显示”开关。选择及 `updatedAt` 按服务器实际 IP:port 分别保存到 PlayerPrefs。修改规则时，将 `updatedAt` 设为新的 Unix 时间戳（UTC 整数秒，默认 `0`），并执行 `reloadcfg`。值变化后取消隐藏，再次显示更新后的消息。

### Markdown 欢迎信息与 Large 通知

欢迎模板可读取单独 Markdown 文件。相对路径基于 Alerts.toml 所在目录。一个文件用于两种语言，两个文件提供翻译。每文件最多 32 KiB UTF-8、8000 字符，重载失败保留旧配置。

```toml
[welcome]
enabled = true
display = 'large'
markdownFile = 'welcome.md'
markdownFileRu = 'welcome-ru.md'
updatedAt = 1797200000
```

其它 Large 模板设置 markdown=true。CLI 示例：`alert all "# Rules\n\n[Website](https://example.com)" large markdown=true`。支持标题、强调、列表、表格和 HTTP(S) 链接，不执行 HTML 或加载图像。

客户端 C# API 另见：[BigCityLegacy.Api.LegacyAlerts](../dev-docs/LegacyAlerts_ZH.md)。

## 管理与 CLI

在交互式 Linux 控制台（包括 tmux）中，↑/↓ 可浏览最近最多 100 条非空命令，连续重复的命令只保留一条。在最新记录后按 ↓ 可恢复尚未提交的输入。支持 ←/→、Home/End、Backspace/Delete 和 Ctrl+U（清空输入）。长命令会水平滚动，输入上限为 4096 个字符。历史仅保留到当前进程结束；日志输出会保留正在输入的文本。重定向输入和 `TERM=dumb` 使用普通的逐行输入，不提供交互式历史。

游戏服务器运行期间，可以通过服务器控制台窗口中的交互式 CLI 进行控制。支持以下命令：

| 命令 | 操作 |
| --------------------- | ------------------------------------------------------------------------------------------------- |
| players | 显示服务器当前的玩家列表。 |
| playerinfo {PlayerID} | 显示某位玩家的信息。 |
| banlist | 显示当前有效的封禁列表。 |
| kick {PlayerID} [reason] | 踢出玩家。 |
| kill {PlayerID} [silent] | 杀死玩家角色。 |
| ban {PlayerID} {1/2/3/4} [time] [reason] | 封禁玩家；1 = 按 GUID 封禁，2 = 按 IP 封禁。 |
| unban {BanID} | 根据 BanID 解除封禁。 |
| setprop {PlayerID} {prop} {0/1} [time] [silent] | 设置或移除属性；`help setprop` |
| tp {PlayerID} {preset/x y z/json} [wcar] | 按坐标传送；`help tp` |
| tpto {PlayerID} {to PlayerID} [wcar] | 传送到玩家 |
| clearchat [silent] | 清理聊天 |
| help [setprop/tp/alert] | 命令帮助 |
| reloadmirror | Mirror 运行时重载当前 ServersList.json。 |
| reloadcfg | 重载活动、重生点、封禁、准入规则与提示模板 |
| alert {PlayerID/all} {message} {small/large/hint} [seconds] | 向指定玩家或所有人显示提示；`help alert` |
| msg {text} | 以服务器名义发送消息。详见下方说明。 |
| cleardrop [silent] | 清理服务器上的所有掉落物：医疗包和武器。 |
| delcars all [silent] | 删除服务器上的所有车辆。 |
| delcars {PlayerID} [silent] | 删除指定玩家的所有车辆。 |
| stats | 显示资源消耗和加载统计信息。 |
| showcfg | 显示当前生效的服务器配置。 |
| stop | 停止服务器。 |

`clearchat`、`cleardrop` 和 `delcars all` 会向所有受支持的 BCL 客户端发送清理结果的 `hint` 提示。`delcars {PlayerID}`、`kill {PlayerID}` 和 `setprop` 仅向指定玩家发送个人提示；属性提示说明启用或移除状态及有效时长。提示支持英语和俄语，并遵循 Alerts 的全局开关。在命令末尾添加 `silent` 可关闭提示及相关游戏聊天通知，包括击杀消息和属性公告；管理员控制台仍显示执行结果及错误。例如：`clearchat silent`、`delcars 15 silent`、`kill 15 silent`、`setprop 15 nochat 1 15m silent`。

`reloadmirror` 仅在 Mirror 运行时可用：重新读取 ServersList.json，无需重启游戏服务器，出错时保留旧列表。`banlist` 显示有效封禁，不包含已过期封禁和 Type 0 记录。`showcfg` 显示启动时加载的 ServerConfig 值，包括默认值及启动参数覆盖。

> [!WARNING]
> 目前，`msg` 命令要求服务器上至少有一名玩家，并且实质上以该玩家的名义发送消息，仅将昵称替换为 "Server"。这是由游戏当前的聊天架构造成的。

### PlayerID

服务器会为每位玩家分配一个临时且唯一的 **PlayerID**，仅在该玩家当前的游戏会话中有效。每次有新玩家连接，PlayerID 计数器都会递增，且永不清零、永不递减。玩家重新连接服务器时会获得新的 PlayerID，旧 ID 不会再次使用。PlayerID 显示在 `players` 命令输出的玩家列表中。

### 封禁与玩家属性

`ban <PlayerID> <1|2|3|4> [time] [reason]` 根据封禁类型（见下文），使用其中一种标识符来阻止其连接至服务器。可选时长为正整数加 `s`、`m`、`h` 或 `d`，例如 `30s`、`15m`、`12h`、`5d`；省略表示永久封禁。示例：`ban 15 1 12h`。命令不接受类型 `0`。

GUID 标识游戏存档并保存在 PlayerPrefs 中。删除存档会生成另一个 GUID，因此按 GUID 封禁不能阻止创建新存档。

`setprop <PlayerID> <noweapon|nomove|nocars|nochat|invisible> <0|1> [time] [silent]` 设置（`1`）或移除（`0`）属性。时长格式与封禁相同，移除时忽略时长。重复设置会替换该属性的时长。示例：`setprop 15 nochat 1 15m`、`setprop 15 nochat 0`。

| 属性 | 作用 |
| --- | --- |
| `noweapon` | 禁止射击及放置、引爆炸弹，并将所选武器切换为拳头。 |
| `nomove` | 冻结角色并使其离开车辆。服务器拒绝移动和进入车辆；BCL 客户端还会屏蔽移动输入。原版客户端通过原有的地形加载与传送流程修正位置。 |
| `nocars` | 禁止生成车辆，不删除已有车辆。 |
| `nochat` | 不发送该玩家的聊天消息。 |
| `invisible` | 在 BCL 客户端隐藏头顶昵称、生命条、地图标记和玩家列表中的该玩家。服务器不发送关于该玩家的连接、重连、断线、改名及击杀聊天事件；隐身玩家击杀他人时不会暴露其昵称。角色本身仍可见。原版客户端没有对应的 UI 隐藏网络标志，继续按原有规则显示。 |

玩家进入车辆时，服务器检查车辆在服务器上的锁定状态。进入锁定车辆会删除该车，并以 `Suspicion of cheat usage` 为由踢出玩家。伪造请求若指向远处车辆或无效座位，玩家仍会被踢出，但车辆不会被删除。

封禁与属性保存在 `BigCityLegacy/config/BanList.json`，可用 `banList` 指定路径。属性仅按 GUID 匹配，即使同一记录按 IP 封禁。`until` 为 UTC 秒数形式的 Unix 时间戳，支持 JSON 数字或数字字符串；省略表示永久。封禁与各属性分别计时，过期后立即失效并由服务器定期从文件中清理。手动编辑后使用 `reloadcfg`。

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

`Type`：`0` 为仅属性、未封禁；`1` 按 GUID 封禁；`2` 按 GUID + IP 封禁；`3` 按 GUID + fingerprint 封禁；`4` 关联 GUID、fingerprint 和 IP。临时封禁在 `Type`、`Nickname` 同级使用自己的 `until` 字段。

`unban <BanID>` 解除封禁：若记录仍有属性，则保留并设置 `Type: 0`；否则删除记录。该命令不移除属性。`playerinfo <PlayerID>` 会显示有效属性，例如 `Props: noweapon (5h), nochat (perm)`。

踢出与封禁公告显示具体原因和封禁时长，代替普通断开消息。启用聊天事件时，武器、车辆、聊天和移动限制也会发送公告。

GUID 是所有有效封禁类型的基础拦截标识。类型 `1–3` 仅增加 GUID 检查，不学习其他标识：IP 封禁通过 GUID 匹配时不添加新 IP，通过 IP/fingerprint 匹配的其他 GUID 也不保存。类型 `3` 还检查机器，但不检查 IP。

类型 `4` 在任一已知 GUID、fingerprint **或** IP 匹配时拒绝连接，并在同一 BanID 的 `GUIDs`、`IPs`、`Fingerprints` 数组中保存新的非空 GUID/IP 和有效 fingerprint。主 `GUID` 和 `IP` 字段保持兼容，现有记录无需迁移即检查主 GUID。所有别名共享期限和原因；上限为 256 个 GUID、256 个 IP、128 个 fingerprint，达到上限不取消已有封禁。解封停用全部别名，并保留仍只按主 GUID 匹配的玩家属性。

类型 `4` 至少需要一个非空标识：主 `GUID`/`IP`、`GUIDs`/`IPs` 中的条目，或 `Fingerprints` 中的有效 fingerprint。其余字段和数组可省略或留空。已有标识匹配时，会按类型 `4` 的规则补充缺失数据。完全为空的记录和无效 fingerprint 会被拒绝。类型 `3` 仍要求有效 fingerprint。

类型 4 会按设计将 NAT、家庭或 VPN 下共用公网 IP 的机器关联到同一封禁记录。缺少 fingerprint 的旧客户端仍检查 GUID，类型 4 还检查其 IP。设置 `[server] requireFingerprint = true` 或 `-requireFingerprint` 可强制上报（默认 false），此时缺失、不可用或损坏的报告均被拒绝。该要求及机器封禁独立于 `noPluginsPolicyAndAlerts`。

### 按机器封禁

`ban <PlayerID> <3|4> [time] [reason]` 使用 BCL 客户端在启动时一次性采集、连接时发送给所选服务器的 fingerprint。`playerinfo <PlayerID>` 显示其 HEX 字符串。

Windows 使用 MachineGuid、主板序列号/SMBIOS UUID、系统磁盘序列号和物理网卡的永久 MAC。ProcessorId 不作为唯一 CPU 标识。Linux 使用当前用户可读取的 DMI 字段、由 machine-id 派生的独立 BCL 标识、系统磁盘序列号/根文件系统 UUID 和物理网卡永久 MAC。不请求 sudo/UAC；不可读取的值及已知 OEM 占位符会被省略。

### 传送与清理聊天

`tp <PlayerID> <预设|x y z|json> [wcar]` 接受预设名称、小数点坐标或 Point Tool JSON，例如 `tp 15 police`、`tp 15 100.5 20 -30` 或 `tp 15 {"x":100.5,"y":20,"z":-30,"yaw":90} wcar`。JSON 必须包含 `x`、`y`、`z`，`yaw` 可选。预设包含位置和朝向：police, park, airport, sto1, sto2, sto3, sto4, desert, mountain, cemetry, derbyarena, mansion, farm。名称不区分大小写，省略 yaw 时保留原朝向。`tpto <PlayerID> <to PlayerID> [wcar]` 传送到另一玩家的当前位置。添加 `wcar` 时，车内角色会连同车辆及全部乘客一起传送；否则角色会下车。传送保留生命值并使用原有地形加载流程，冻结角色在目标位置继续冻结。例如：`tpto 15 16 wcar`。

`kill <PlayerID> [silent]` 通过原有服务器死亡机制将角色生命值设为零。`kick` 和 `ban` 立即删除游戏会话与角色。`disconnectedKickTimeout` 仅用于连接丢失后的会话保留，不用于管理员移除玩家。

`clearchat` 清空服务器历史，并通过已有 RPC 发送空消息来替换原版客户端聊天历史，无需新客户端协议。空行高亮按原有聊天高亮时间消退。

`help` 显示命令列表，`help setprop` 和 `help tp` 提供详细示例。

CS/CS_Sur 比赛进行时，自由模式角色在竞技区内停留五秒后会被击杀；驶入区域的车辆在五秒后也会被删除，即使司机已下车。离开区域或载有赛事参与者的车辆不会被删除，删除前会先让乘客下车。

服务器每 500 毫秒最多接受每位玩家的一条炸弹生成命令。限制使用真实的单调时钟；被拒绝的数据包不会延长间隔，空闲时间也不会累积批量生成额度。已放置炸弹的引爆不受此间隔限制。

## 日志与诊断

服务器每次启动都会创建独立文件 `serverlog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log`。文件名和记录时间均使用 UTC。日志收集所有线程的 Unity 消息、BepInEx 日志（避免重复记录 Unity 消息），以及 BCL 控制台输出和输入的 CLI 命令。每条记录包含级别、来源、线程 ID 及 Unity 提供的堆栈信息。记录会立即刷新到文件系统，BCL 不在内存中保留历史列表。采用原子文件创建方式，即使多个实例同时启动也不会覆盖彼此的文件。旧日志不会自动删除。

`[logging]` 中的 `chatLogging = true` 或 `-chatLogging` 启用独立的 `chatlog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log` 文件。该设置独立于 `noLogging` 和服务器日志级别。

在 `[logging]` 中设置 `playersLogging = true` 或使用 `-playersLogging`，可启用独立文件 `playerslog_<port>_<yyyy-MM-dd_HH-mm-ss-fff>.log`。它记录连接尝试，包括被封禁或插件策略拒绝的尝试：昵称、GUID、IP 以及客户端提供的 fingerprint。每条记录包含紧凑 JSON，控制字符会转义。`playersLogPlugins = true` 或 `-playersLogPlugins` 还会记录客户端上报的插件 GUID、版本、名称、启用状态以及 BCL 版本，并区分缺失、空和无效的清单。两项设置默认均为 false；`playersLogPlugins` 仅在启用 `playersLogging` 时生效。连接日志独立于 `noLogging`、`logLevel` 和 PluginsPolicy/Alerts，使用公共目录 `logsDir`。

日志默认保存在 `BigCityLegacy/logs`。

`[logging]` 中的参数也可通过启动参数设置：

| TOML | 启动参数 | 用途 |
| --- | --- | --- |
| `logsDir = ''` | `-logsDir:"server-logs/instance-1"` | 日志目录。空值使用 `BigCityLegacy/logs`；相对路径以游戏目录为基准，也支持绝对路径。目录会自动创建。 |
| `noLogging = false` | `-noLogging` | 关闭默认启用的 BCL 文件日志。 |
| `chatLogging = true` | `-chatLogging` | 启用聊天日志，默认关闭。 |
| `playersLogging = true` | `-playersLogging` | 启用连接日志，默认关闭。 |
| `playersLogPlugins = true` | `-playersLogPlugins` | 在连接日志中记录插件清单，默认关闭。 |
| `logLevel = "Log"` | `-logLevel:Warning` | 最低级别，按严重程度递增为 `Log`、`Warning`、`Error`、`Exception`；`Assert` 按 `Error` 记录。 |

详细诊断仅在 Debug 构建中通过 `-serverDiagnostics` 启用；完整追踪需设置 `logLevel = "Log"`。诊断会在网络缓冲区接收、UNet 分发、玩家初始化、车辆生成、XML 加载和父对象设置周围记录 `ENTER`/`EXIT`/`THROW`，包含操作 ID、父操作 ID 和嵌套深度。可用时还记录字符串/缓冲区长度、读取位置、消息类型、通道、连接 ID 和网络对象 ID。追踪不会读取或修改数据包，也不会保存数据包或 XML 的内容。在深度 32 和 64 时记录 managed stack trace；每 30 秒记录内存、GC 和玩家数。诊断会增加磁盘负载，适用于问题调查。`noLogging = true` 会禁用诊断；普通运行不安装这些网络追踪补丁。

原生 `m_log_<port>.log` 默认关闭。仅在启动时传入 **`-mlog`** 可独立于 BCL 日志启用它。

如需诊断联网车辆的加载和行为，请在 BCL Debug 构建中使用启动参数 `-carNetworkDiagnostics`。
