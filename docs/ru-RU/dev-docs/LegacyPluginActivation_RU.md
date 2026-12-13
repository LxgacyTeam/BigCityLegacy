[Русский](../../ru-RU/dev-docs/LegacyPluginActivation_RU.md) | [English](../../en-US/dev-docs/LegacyPluginActivation_EN.md) | [中文](../../zh-CN/dev-docs/LegacyPluginActivation_ZH.md)

# Plugin Activation API

Activation API позволяет менеджеру и серверной политике запросить включение/отключение функциональности загруженного плагина. Пространство имён: BigCityLegacy.Api.

## Объявление поддержки

Основной класс должен непосредственно объявить LegacyPluginActivationAttribute и реализовать ILegacyPluginActivation. Отсутствие любого из них или Supported=false означает отсутствие поддержки. RequiresRestart по умолчанию true.
```csharp
[LegacyPluginActivation(RequiresRestart = false)]
public sealed class Plugin : BaseUnityPlugin, ILegacyPluginActivation
{
    private BepInEx.Configuration.ConfigEntry<bool> enabledSetting;
    private bool active;
    public bool IsEnabled => active;
    private void Awake() {
        enabledSetting = Config.Bind("General", "Enabled", true);
        if (enabledSetting.Value) Enable();
    }
    public void Enable() { enabledSetting.Value = true; active = true; }
    public void Disable() { enabledSetting.Value = false; active = false; }
}
```
Дополните пример инициализацией и остановкой своей функциональности. Методы и getter вызываются синхронно в Unity-потоке. Не отключайте/уничтожайте сам Unity-компонент, если хотите сохранить возможность включения и UI настроек.


## ILegacyPluginActivation

| Member | Контракт |
|---|---|
| IsEnabled | Фактическое состояние текущего процесса. |
| Enable() | Сохраняет желаемое true; при RequiresRestart=false также включает функциональность до возврата. |
| Disable() | Сохраняет желаемое false; при RequiresRestart=false также выключает функциональность до возврата. |
При RequiresRestart=true IsEnabled остаётся фактическим состоянием до перезапуска, а Enable/Disable только сохраняют желаемое. Не перезапускайте игру из этих методов: пакет изменений применяет BCL.


### `LegacyPlugins.GetStatus(string pluginGuid)`

Возвращает LegacyPluginStatus. GUID сравнивается без регистра; пустой GUID запрещён. Сначала проверяйте Installed и SupportsActivation, затем IsEnabled.

```csharp
var status = LegacyPlugins.GetStatus("com.example.sample");
if (status.Installed && status.SupportsActivation) Logger.LogInfo(status.IsEnabled);
```


## LegacyPluginStatus

| Members | Значение |
|---|---|
| Guid, Name, Version | Метаданные плагина. |
| Installed, SupportsActivation | Установлен и явно поддерживает контракт. |
| IsEnabled, RequiresRestart | Текущее состояние и необходимость перезапуска. |


### `LegacyPlugins.SetEnabledAsync(string pluginGuid, bool enabled, bool confirm = true)`

Возвращает Task<bool>. Спрашивает подтверждение, вызывает метод в Unity-потоке и при необходимости перезапускает игру. false — отказ пользователя; true — выполненное изменение/принятая попытка перезапуска. Отсутствие поддержки, смена плагина или ошибка метода завершают Task ошибкой.

```csharp
bool applied = await LegacyPlugins.SetEnabledAsync("com.example.sample", false);
```


## Серверная политика

Флаги активации передаются только для плагинов, поддерживающих этот контракт. В смешанном списке установленный плагин без Activation API считается активным. Перед переключением плагина проверяйте `SupportsActivation`.

controlByStatus в hardlist/blacklist включает проверку фактической активации поддерживаемых плагинов. Без него применяется проверка установки. Hardlist предлагает включить отключённый плагин, blacklist — отключить активный. Версионные ограничения продолжают действовать. Feature level и приоритет политики описаны в Plugin API.
```json
{
  "version": 1,
  "hardlist": [{ "guid": "com.example.sample", "controlByStatus": true }]
}
```
Изменения требуют согласия клиента; после применения нужно подключиться заново. Если часть причин отказа не устраняется переключением, частичного предложения нет. BCL нельзя управлять через controlByStatus.

[Plugin API](PluginAPI_RU.md)

---

[API index](README.md)
