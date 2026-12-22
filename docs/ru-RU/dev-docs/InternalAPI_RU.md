# Внутренние API BCL

Эта страница описывает точки интеграции для сопровождения исходников BCL. Публичный контракт для плагинов предоставляет `BigCityLegacy.Api` через `ILegacyPluginContext`. Внешний код регистрирует команды, подписки и каналы через контекст. В игровых патчах и сервисах BCL используются внутренние точки входа, перечисленные ниже.

## Жизненный цикл контекстов

`LegacyPluginApiHost` — Хост контекстов Plugin API. `BigCityLegacyPlugin` запускает его при загрузке, обслуживает из `Update` и завершает при выгрузке.

| Метод | Назначение и место вызова |
| --- | --- |
| `Initialize()` / `CheckThread()` | Фиксирует Unity-поток и проверяет, что вызывающий код работает в этом потоке. Проверка используется при создании контекста и обращении к сервисам. |
| `Create(owner)` / `Describe(owner)` | Создаёт или возвращает контекст загруженного BepInEx-плагина. `Describe` читает GUID, версию, feature level и протоколы из метаданных и атрибута плагина. Публичная фабрика делегирует `Create`. |
| `CreateInternal(owner)` / `InternalContext` | Создаёт и хранит контекст самого BCL. Из него регистрируются штатные горячие клавиши и канал сетевого UI. `Find(guid)` ищет контекст по GUID, включая BCL. |
| `Declarations(includeDisabled)` | Перечисляет API-декларации активных компонентов BepInEx, даже если они ещё не создали контекст. Используется при формировании списка сетевых возможностей и вычислении требований при входе. |
| `Invoke(owner, action)` / `CancelJobs(owner)` | Выполняет действие на Unity-потоке или ставит его в очередь. `CancelJobs` отменяет ожидающие задачи при `Dispose` контекста. Внутренние задачи обслуживаются первыми. |
| `Tick()` / `Shutdown()` | Удаляет контексты отключённых компонентов, обслуживает очередь и таймеры PTAPI. `Shutdown` освобождает все контексты и завершает транспортные сессии. |
| `Authoritative(action)` | Помечает синхронное игровое действие как операцию BCL. Вызывается, например, при серверной команде `kill`. Вложенные внешние изменения через `context.Game` отклоняются, внешний `BeforeDamage` на этом пути пропускается. |

[Исходник LegacyPluginApiHost](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginApiHost.cs)

## Диспетчер GEAPI

`LegacyGameEventBus` — Общая шина между патчами игровых методов и типизированными подписками `context.Events`. Ключи событий определены внутри BCL.

| Метод | Назначение и место вызова |
| --- | --- |
| `Subscribe<T>(owner, key, handler, priority)` | Регистрирует обработчик и возвращает освобождаемую подписку. Внутренний контекст получает приоритет выше внешнего. При равном приоритете действует порядок регистрации. |
| `Emit<T>(key, args, filter)` | Передаёт один объект аргументов подходящим подписчикам на Unity-потоке. Патч может прочитать изменённые аргументы после вызова. PTAPI использует `filter`, чтобы сообщать о готовности только совместимым владельцам каналов. |
| `Control(control)` / `Life(control, key)` | Добавляет к объекту признак стороны сети и направляет событие в группу персонажа или транспорта. Патчи жизненного цикла используют `Life` для спавна, удаления и ремонта. |
| `BeforeChat(player, ref text)` | Публикует событие перед принятием сообщения сервером и применяет результат обработчиков. Возвращает `false`, если отправку отменили или итоговый текст недопустим. |

[Исходник LegacyGameEventBus](../../../src/BigCityLegacy/API/LegacyGameEvents.cs)

## Сессии и каналы PTAPI

`LegacyPluginTransport` — Сетевой слой под `context.Network`. Патчи жизненного цикла UNet поднимают транспорт, admission передаёт ему одобренное подключение, а хост API вызывает его таймеры.

| Метод | Назначение и место вызова |
| --- | --- |
| `StartServer()` / `StartClient(client)` | Регистрирует сетевые обработчики BCL на соответствующей стороне. `StopServer()` и `StopClient()` завершает сессии этой стороны и ожидающие запросы. |
| `Admit(connect, records, apiVersion)` / `Forget(connection)` | Привязывает одобренное соединение с поддерживаемой версией транспорта к описанию возможностей. `Forget` удаляет сессию при отключении. |
| `Peers(owner)` / `Open(owner, id, receive, request)` | Перечисляет готовые сессии, совместимые с владельцем контекста, и регистрирует канал по GUID плагина и ID. За `Open` стоит публичный `OpenChannel`. |
| `Send(channel, peer, kind, correlation, payload)` / `Request(channel, peer, payload, timeout, cancellation)` | Отправляет сообщение или ведёт RPC до ответа, тайм-аута либо отмены. Используется реализацией `ILegacyNetworkChannel`. |
| `Remove(channel)` / `CancelContext(owner)` / `Tick()` | Закрывает один канал или все каналы владельца и отменяет их ожидающие RPC. `Tick` обслуживает согласование сессий и дедлайны запросов. |

[Исходник LegacyPluginTransport](../../../src/BigCityLegacy/Core/PluginApi/LegacyPluginTransport.cs)

## Согласование возможностей

`LegacyApiCapabilities` — Дополнительные метаданные Plugin API в отчёте подключения и handshake PTAPI. Сервер сопоставляет эти данные с политикой и использует их при выборе совместимых каналов.

| Метод | Назначение и место вызова |
| --- | --- |
| `Records()` | Собирает API-декларации и текущие статусы Activation API на этой стороне. Используется при формировании отчёта и ответе сервера во время согласования PTAPI. |
| `EncodeBytes(records, transportVersion)` / `DecodeBytes(bytes, out transportVersion)` | Преобразует список в сетевое представление и обратно с проверкой размеров, версии формата и полей записей. |
| `Apply(value, plugins, out transportVersion)` | Сопоставляет расширение возможностей с основным списком установленных плагинов по GUID и статусу. Используется при разборе клиентского отчёта в `LegacyPluginManifest`. |

[Исходник LegacyApiCapabilities](../../../src/BigCityLegacy/Core/PluginApi/LegacyApiCapabilities.cs)

## Регистрация UI и горячих клавиш

`LegacyNativeUI` — Реализация общего реестра Native UI. Хранит привязки и соединяет менеджер, лаунчер и раздел штатных настроек клавиатуры.

| Метод | Назначение и место вызова |
| --- | --- |
| `Initialize()` / `Register(owner, id, title, action, keys, …)` | Регистрирует штатные команды и добавляет сочетание владельца. `RegisterHotkey` делегирует сюда. Внутренние привязки BCL попадают в раздел «Клавиатура». |
| `Resolve()` / `BeginCapture(binding)` / `Tick()` | Разрешает конфликты сочетаний, начинает переназначение и опрашивает ввод. `Tick` вызывает действия подходящих привязок вне режима записи клавиш. |
| `IsHeld(id)` | Сообщает, удерживается ли внутреннее сочетание. Карта использует его для различения короткого нажатия и удержания. |
| `EnsureMenu(owner)` / `HasSettings(guid)` / `HasControls(guid)` | Создаёт запись для владельца и проверяет наличие доступного содержимого. Менеджер использует эти проверки для кнопки настроек и списка управления. |
| `DrawControls(guid, area)` / `Draw()` | Рисует настройки сочетаний и видимости пункта лаунчера в менеджере. `Draw` вызывается из GUI-хоста для окна лаунчера и предупреждений о конфликтах. |

[Исходник LegacyNativeUI](../../../src/BigCityLegacy/API/LegacyNativeUI.cs)

## Сетевые диалоги и оповещения

`LegacyNativeUINetwork` — Внутренний канал BCL для публичных сетевых вызовов Native UI. Получателю достаточно согласованного BCL-клиента, поскольку канал принадлежит самому BCL.

| Метод | Назначение и место вызова |
| --- | --- |
| `Initialize()` | Открывает канал и подписывает обработчик очистки ожидающих диалогов при отключении клиента. |
| `Alert(peer, alert)` / `Dialog(owner, peer, options, timeout)` | Передаёт уведомление или показывает диалог на клиенте. `Dialog` возвращает задачу с выбором игрока и привязывает ожидаемый ответ к конкретной сессии. |
| `Tick()` | Завершает ожидающие диалоги при истечении времени или освобождении контекста владельца. Вызывается из цикла BCL. |

[Исходник LegacyNativeUINetwork](../../../src/BigCityLegacy/Core/PluginApi/LegacyNativeUINetwork.cs)

## Расширения CarXml

`LegacyCarXmlExtensions` — Механизм дополнительных секций сохранения машины. Публичный `context.Network.ExtendCarXml` регистрирует здесь обработчики.

| Метод | Назначение и место вызова |
| --- | --- |
| `Register(owner, write, read)` | Добавляет одну пару обработчиков на контекст и возвращает регистрацию для освобождения. |
| `Write(car, document)` / `Read(car, xml)` | Сохраняет данные плагина в `BCLPluginData` и восстанавливает их зарегистрированным reader по GUID и протоколу. Вызывается при сохранении и применении CarXml. |
| `SupportsReader(guid, protocol)` | Проверяет наличие подходящего reader. Серверный валидатор использует метод при проверке секции расширений. |

[Исходник LegacyCarXmlExtensions](../../../src/BigCityLegacy/Core/PluginApi/LegacyCarXmlExtensions.cs)

## Проверка данных на сервере

`LegacySyncXmlValidation` проверяет штатные документы внешности и тюнинга. Она используется в серверных обработчиках до применения данных и их передачи клиентам.

| Метод | Назначение и место вызова |
| --- | --- |
| `LegacySyncXmlValidation.AcceptOnServer(xml, car)` | Принимает решение с учётом `noXmlValidation`. Вызывается при приёме PlayerXml и CarXml обычным путём и после сборки CarXml, переданного частями. |
| `LegacySyncXmlValidation.Accept(xml, car)` | Разбирает XML и проверяет допустимую структуру, тип документа и пределы размера. Возвращает `false`, если данные недопустимы. |
| `LegacyAdmissionConfig.Initialize()` / `Reload()` | Загружает `PluginsPolicy.json` и `Alerts.toml` при запуске сервера. `Reload` применяется через `reloadcfg` и заменяет пару конфигураций только при успешном чтении обоих файлов. |

[LegacySyncXmlValidation](../../../src/BigCityLegacy/Core/Networking/LegacySyncXmlValidation.cs) · [LegacyAdmissionConfig](../../../src/BigCityLegacy/Server/Plugins/LegacyAdmissionConfig.cs)

## Файлы ивентов и игровая база

`LegacyEventFiles` — Файловый слой ивентов, общий для сервера и LegacyEventEditor. Построение игровых списков выполняет `LegacyEventsConfig`.

| Метод | Назначение и место вызова |
| --- | --- |
| `LegacyEventFiles.DirectoryPath` / `Load(directory, legacyCollection)` | Находит корень ивентов и читает категории. `Load` пропускает файл при несовпадении режима и категории или повторе идентификатора. |
| `LegacyEventFiles.Migrate(directory, legacyCollection)` / `SafeName(name)` | Разделяет прежний общий `Events.json` на отдельные файлы и приводит имена к допустимым файловым именам. Оригинал сохраняется. |
| `LegacyEventsConfig.TryLoadAndBuild()` / `ReloadAndBuild()` | Преобразует определения JSON в игровые `EventsList` на сервере. `ReloadAndBuild` пересоздаёт списки по команде `reloadcfg`. |
| `LegacyRaceXmlNetwork.Prepare(race, xml)` / `Observe(race)` / `Resolve(race)` | Готовит данные трассы для передачи, наблюдает состояние синхронизации на клиенте и возвращает готовое XML при открытии или присоединении к гонке. Обёртка применяется также к паркуру. |

[Исходник LegacyEventFiles](../../../src/BigCityLegacy/Events/LegacyEventFiles.cs) · [LegacyEventsConfig](../../../src/BigCityLegacy/Events/LegacyEventsConfig.cs) · [LegacyRaceXmlNetwork](../../../src/BigCityLegacy/Core/Networking/LegacyRaceXmlNetwork.cs)

[Публичный Plugin API](PluginAPI_RU.md)
