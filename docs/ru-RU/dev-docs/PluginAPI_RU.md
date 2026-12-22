[Русский](../../ru-RU/dev-docs/PluginAPI_RU.md) | [English](../../en-US/dev-docs/PluginAPI_EN.md) | [中文](../../zh-CN/dev-docs/PluginAPI_ZH.md)

# Plugin API

Plugin API — интерфейс плагина к игровым событиям, сетевому обмену и пользовательскому интерфейсу BCL. Пространство имён: `BigCityLegacy.Api`. Целевая игра: PC 9.4, полный режим BCL.

## Разделы

- [PTAPI](PluginTransport_RU.md)
- [GEAPI](GameEvents_RU.md)
- [Native UI](NativeUI_RU.md)
- [Activation](LegacyPluginActivation_RU.md)
- [Repository manifests](PluginManager_RU.md)

[Внутренние API BCL](InternalAPI_RU.md) описывают реализацию этих сервисов, их жизненный цикл и места вызова.

## Объявление плагина

```csharp
using BepInEx;
using BigCityLegacy.Api;

[BepInPlugin("com.example.sample", "Sample", "1.0.0")]
[BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
[LegacyPluginApi(7, LegacyPluginFeatureLevel.ClientOptional)]
public sealed class Plugin : BaseUnityPlugin
{
    private ILegacyPluginContext context;
    private void Awake() => context = LegacyPluginApi.CreateContext(this);
    private void OnDestroy() => context?.Dispose();
}
```
Атрибут `LegacyPluginApiAttribute(protocolVersion, featureLevel, apiProtocolVersion = LegacyPluginApi.ProtocolVersion)` обязателен непосредственно на классе плагина. `protocolVersion` — положительная версия протокола самого плагина, `apiProtocolVersion` — версия контракта BCL API. Она записывается в сборку при компиляции.


### `LegacyPluginApi.CreateContext(BaseUnityPlugin plugin)`

Возвращает `ILegacyPluginContext` для загруженного экземпляра BepInEx. Повторный вызов возвращает живой контекст этого экземпляра. Неподдерживаемый протокол, отсутствие декларации или занятый другим экземпляром GUID приводят к ошибке. Вызывать из Unity-потока.

```csharp
context = LegacyPluginApi.CreateContext(this);
```


## Свойства контекста

| Member | Type | Назначение |
|---|---|---|
| Plugin | LegacyPluginDescriptor | GUID, имя, версия сборки, API-протокол, протокол плагина и FeatureLevel. Только чтение. |
| Logger | ManualLogSource | Журнал плагина. |
| Settings | ILegacySettingsService | Bind<T>, Save |
| Storage | ILegacyPluginStorage | DirectoryPath, Read, Write, Exists, Delete |
| Events | ILegacyGameEvents | GEAPI |
| Game | ILegacyGameActions | [Поиск объектов и игровые действия](GameEvents_RU.md) |
| Network | ILegacyNetworkService | PTAPI |
| UI | ILegacyUiService | Native UI |
| IsDisposed | bool | Контекст освобождён. |
| IsDedicatedServer | bool | Игра запущена как выделенный сервер; локальный UI недоступен. |


### `context.InvokeAsync(Action action)`

Возвращает `Task`, выполняющий действие в Unity-потоке. Используйте после фоновых вычислений. В Unity-потоке действие выполняется сразу и может выбросить исключение; у задания из фонового потока ошибка передаётся в Task; освобождение контекста отменяет ещё не выполненные задания.

```csharp
await context.InvokeAsync(() => context.Logger.LogInfo("Background work finished"));
```


### `context.Dispose()`

Снимает подписки и UI-регистрации, закрывает каналы, отменяет ожидающие RPC и задания. Повторный вызов безопасен. BCL также освобождает контекст уничтоженного или отключённого Unity-компонента. Собственные файлы, корутины и сторонние ресурсы освобождает плагин.

```csharp
private void OnDestroy() => context?.Dispose();
```


## Потоки и время жизни

Фабрика, сервисы и `Dispose` вызываются из Unity-потока. Обработчики GEAPI/PTAPI также выполняются в нём; не блокируйте его через `.Result` или `.Wait()`. `Logger` допускает обычное фоновое логирование. При повторном включении Unity-компонента создайте новый контекст и регистрации. Логическое отключение через Activation API не уничтожает контекст: плагин сам останавливает свою функциональность, сохраняя настройки.


## Настройки

`context.Settings`


### `Bind<T>(section, key, defaultValue, description = "")`

Возвращает `BepInEx.Configuration.ConfigEntry<T>` из ConfigFile владельца.

```csharp
var enabled = context.Settings.Bind("General", "Enabled", true, "Enable this feature");
enabled.Value = false;
```


### `Save()`

Сохраняет ConfigFile плагина.

```csharp
context.Settings.Save();
```


## Файловое хранилище

`context.Storage.DirectoryPath` — отдельная директория в `BigCityLegacy/plugin-data`. Имя директории соответствует GUID. Файлы до 16 МиБ; передавайте одно имя файла до 120 символов, без пути. Первая запись создаёт директорию. Методы синхронные.


### `Write(string file, byte[] bytes)`

Записывает файл целиком; null и превышение лимита запрещены.

```csharp
context.Storage.Write("state.bin", new byte[] { 1, 2 });
```


### `Read(string file)`

Читает byte[]; отсутствие файла и ошибки IO передаются вызывающему коду.

```csharp
byte[] state = context.Storage.Read("state.bin");
```


### `Exists(string file)`

Проверяет наличие файла.

```csharp
bool exists = context.Storage.Exists("state.bin");
```


### `Delete(string file)`

Удаляет файл.

```csharp
context.Storage.Delete("state.bin");
```


## Версии и feature level

Версия продукта BCL, ванильный сетевой протокол, API-протокол и протокол плагина независимы. `LegacyPluginApi.ProtocolVersion` и `TransportProtocolVersion` сейчас равны 1. Для PTAPI протоколы плагина должны совпадать.
| FeatureLevel | Поведение |
|---|---|
| ServerOnly | Клиентский плагин не требуется; PTAPI-каналы между клиентом и сервером недоступны. |
| ClientOptional | Возможности для совместимых BCL-клиентов; плагин необязателен. |
| ClientRequired | Активный серверный плагин требует активную совместимую клиентскую capability. |
| ClientOnly | Сервер не требует плагин автоматически; PTAPI отключён. |


## PluginsPolicy.json

Приоритет для GUID: явные hardlist/blacklist → featureOverrides → серверная декларация в коде. Явные списки используют свои проверки наличия/версии/активации. Для проверки API-совместимости используйте featureOverrides.
```json
{
  "featureOverrides": [
    { "guid": "com.example.sample", "featureLevel": "ClientRequired", "protocolVersion": 7 }
  ]
}
```
ClientRequired-override может требовать плагин, отсутствующий на сервере; без protocolVersion допускается любой положительный протокол плагина при поддерживаемом API. Override не изменяет работу кода ClientOnly/ServerOnly и не включает его PTAPI. Автоматический ClientRequired требует API-метаданные даже при allowClientsWithoutManifest=true. При отключённой PluginsPolicy/Alerts эти ограничения допуска не применяются. Изменение capabilities требует переподключения. Vanilla-допуск не отменяет проверку штатного onlineProtocolVersion.


## Сборка примера

[Plugin.cs](../../en-US/dev-docs/examples/PluginApi/Plugin.cs)
```powershell
dotnet build docs/en-US/dev-docs/examples/PluginApi/PluginApiExample.csproj -c Release -p:GameDir="R:/BigCityLegacy/prod_game" -p:BigCityLegacyDll="R:/BigCityLegacy/BigCityLegacy/bin/Release/BigCityLegacy.dll"
```
Укажите собственные пути к игре и DLL BCL. Зависимости игры не копируются в результат. Для сетевого примера установите плагин на обе стороны.

---

[API index](README.md)
