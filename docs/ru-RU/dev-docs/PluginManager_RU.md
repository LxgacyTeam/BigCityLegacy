[RU](../../ru-RU/dev-docs/PluginManager_RU.md) | [EN](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# Менеджер плагинов и Markdown API

Менеджер открывается кнопкой в главном меню либо в настройках игрока — место выбирается в настройках менеджера. В главном меню кнопка расположена между картой и настройками; в настройках — слева от «О BigCityLegacy». Слева сверху расположены вкладки «Репозиторий», «Установленные», «Обновления», справа — переключатель боковой панели, обновление базы, настройки и очередь. Боковая панель доступна при выбранном плагине или наличии прогресса загрузок. Настройки открываются отдельным окном; пока открыты настройки или диалог, основное окно отключено и полупрозрачно. При закрытии восстанавливаются только те панели `MenuEsc/Root`, которые были активны перед открытием.

Очередь группирует обновление, установку, удаление и отключение/включение. Добавление задачи сопровождается фоновым hint. Кнопка «Убрать из очереди» отменяет также активное скачивание; остальные задачи остаются в очереди. Установленные плагины отмечены галочкой, доступные обновления — значком обновления. Для плагинов с API активации отдельная кнопка «Отключить принудительно» перемещает файлы в `BepInEx/disabled`.

Изменения установки/обновления, удаления и физического отключения применяются одной очередью после перезапуска. Для этого сборка содержит `BepInEx/patchers/BigCityLegacy.PluginManager.Preloader.dll`; без неё применение очереди недоступно. Исходники подпроектов находятся в `src/PluginManager.Preloader` и `src/PluginManager.Shared`.

Для `preview.png` рекомендуется **1600 × 640 (5:2)**. Превью занимает всю ширину области прокрутки, высота ограничена 260 виртуальными пикселями. Если изображение при этой ширине выше ограничения, оно обрезается сверху и снизу относительно центра без искажения пропорций.

Каталог — `pluginsdb.json` версии 1 в корне репозитория. Краткая запись содержит `name`, `guid`, `author`, `version`, `platforms`, `manifest`. Полный манифест находится в `plugins/<имя>/manager/manifest.json`. GUID и версия должны совпадать с `BepInPlugin` внутри архива. Относительные ссылки отсчитываются от корня репозитория; HTTP(S)-ссылки могут вести на любой хост. `platforms` — либо `["universal"]`, либо непустой набор `win`, `linux`, `macos`. `github` содержит ссылки для каждой поддерживаемой платформы; соответствующие поля `codeberg` необязательны. Менеджер использует глобальный источник BCL и не переключает скачивание на GitHub при отсутствии альтернативной ссылки. `size` — байты, `updatedAt` — Unix timestamp в секундах. Нулевой размер обозначает неизвестный размер.

Настройки хранятся в PlayerPrefs. База загружается при первом открытии менеджера в сессии либо при запуске игры; включённые уведомления также вызывают проверку при запуске. Ручная кнопка обновляет принудительно. При недоступности сети используется кэш выбранного корня репозитория. Свой репозиторий задаётся двумя URL для GitHub/Codeberg. Локальный каталог доступен только в Debug и не обращается к сети для относительных путей.

Архив устанавливает только файлы `BepInEx` и `BigCityLegacy`. Скрипты запуска и остальные корни игнорируются. Выход за разрешённые пути, символьные ссылки, дубликаты и перезапись чужих файлов отвергаются. Существующие конфиги из `BigCityLegacy`, не принадлежащие пакету, сохраняются. Рядом с DLL сохраняются `.manifest.json`, `.manager.json` и доступное `.preview.png`. Модуль preloader проверяет хэши, резервирует изменяемые файлы и откатывает изменения при ошибке. Данные очереди находятся в `BigCityLegacy/plugin-manager`; сообщение об ошибке остаётся в `error.txt`.

Загруженный плагин с `LegacyPluginActivationAttribute` и `ILegacyPluginActivation` управляется через существующий API. Для изменения, требующего перезапуска, вызов API входит в общий пакет очереди. Принудительное отключение перемещает файлы даже при поддержке API. Для стороннего плагина без receipt надёжно определяется только его DLL; соседние библиотеки и ресурсы не удаляются автоматически. Пакет из нескольких плагинов в одной DLL требует ручного управления. BCL защищён от удаления через свой менеджер.

`LegacyPluginMenus.Register` — явное подключение меню и встроенных настроек, возвращающее IDisposable-регистрацию. Колбэки вызываются в главном потоке. `LegacyPluginMenuContext` передаёт GUID и доступную область. Настройки и состояние плагин сохраняет самостоятельно. Встроенные настройки доступны кнопкой в карточке плагина. `openMenu` сохраняется в регистрации для использования другими интерфейсами; отдельной вкладки меню в менеджере нет. Сетевые события и новая классификация плагинов не относятся к этому API.

`LegacyMarkdown.Parse` использует Markdig 0.31.0 и возвращает Rich Text и список безопасных HTTP(S)-ссылок. Поддерживаются заголовки `#`/`##`, жирный и курсив, списки и разделители. Ссылки выводятся отдельными кнопками после текста; HTML не исполняется. `ToRichText` возвращает только форматированный текст. Изображения, таблицы и произвольный HTML не входят в минимальный формат. `Draw` учитывается в автоматической высоте LegacyUIScrollView.

```json
{
  "name": "AdvancedHUD",
  "guid": "com.mods.advancedhud",
  "version": "1.4.0",
  "author": "Mr_Dodep",
  "size": 13650,
  "updatedAt": 1796026112,
  "website": "https://github.com/LxgacyTeam/community-plugins/tree/main/plugins/AdvancedHUD",
  "readmeRu": "plugins/AdvancedHUD/manager/readme-ru.md",
  "readmeEn": "plugins/AdvancedHUD/manager/readme-en.md",
  "preview": "",
  "platforms": [
    "universal"
  ],
  "github": {
    "universal": "https://raw.githubusercontent.com/LxgacyTeam/community-plugins/refs/heads/main/plugins/AdvancedHUD/releases/AdvancedHUD-1.4.0.zip"
  },
  "codeberg": {
    "universal": "https://codeberg.org/LxgacyTeam/community-plugins/raw/branch/main/plugins/AdvancedHUD/releases/AdvancedHUD-1.4.0.zip"
  }
}
```

```csharp
// Keep the registration for the lifetime of the plugin; Dispose it on teardown.
private LegacyPluginMenuRegistration managerUi;
void RegisterManagerUI()
{
    managerUi = LegacyPluginMenus.Register(PluginGuid, "My plugin",
        openMenu: () => ToggleMyWindow(),
        drawSettings: context =>
        {
            bool next = LegacyUI.Toggle(context.Area, mySetting, "My setting");
            if (next != mySetting) mySetting = next;
        });
}
void OnDestroy() => managerUi?.Dispose();

// Conversion is usable outside the manager; Draw includes clickable HTTP(S) links.
var document = LegacyMarkdown.Parse("# Title\n\n**Bold** and *italic*\n\n[Site](https://example.com)");
string richText = document.RichText;
float height = document.Draw(area);
```
