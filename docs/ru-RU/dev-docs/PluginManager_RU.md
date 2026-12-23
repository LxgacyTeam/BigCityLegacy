[Русский](../../ru-RU/dev-docs/PluginManager_RU.md) | [English](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# Манифесты репозитория и Markdown API

Эта страница описывает формат публикации пакета и публичные типы менеджера. Для регистрации UI плагина используйте Native UI API. [Native UI](NativeUI_RU.md).

## Структура репозитория

```text
plugins/Example/manager/manifest.json
plugins/Example/manager/readme-ru.md
plugins/Example/manager/readme-en.md
plugins/Example/manager/preview.png
vehicles/ExampleCar/manager/manifest.json
pluginsdb.json
```
Исходники и архивы могут храниться отдельно. Относительные URL разрешаются от корня репозитория; абсолютные HTTP(S) могут вести на другой хост.


## manifest.json

```json
{
  "manifestVersion": 1,
  "type": "plugin",
  "name": "Example",
  "guid": "com.example.sample",
  "version": "1.0.0",
  "author": "Author",
  "minimumBclVersion": "1.5.0",
  "dependencies": ["com.example.library"],
  "featureLevel": "ClientOptional",
  "apiProtocolVersion": 1,
  "pluginProtocolVersion": 7,
  "website": "https://example.com",
  "readmeRu": "plugins/Example/manager/readme-ru.md",
  "readmeEn": "plugins/Example/manager/readme-en.md",
  "preview": "plugins/Example/manager/preview.png",
  "platforms": [
    "universal"
  ],
  "github": {
    "universal": "https://example.com/Example.zip"
  },
  "codeberg": {}
}
```

| Field | Контракт |
|---|---|
| manifestVersion | 1 |
| type | plugin (default) / vehicle |
| name / guid / version / author | Имя, GUID сборки BepInPlugin, версия и автор. Для vehicle author необязателен. |
| website | Ссылка на страницу проекта. |
| readmeRu / readmeEn / preview | URL описаний и изображения. |
| platforms | ["universal"] для плагина либо непустое подмножество win/linux/macos без повторов. Vehicle требует явные платформы. |
| dependencies | Необязательный массив GUID из атрибутов BepInPlugin. Менеджер добавляет отсутствующие зависимости из репозитория в ту же очередь установки. |
| github / codeberg | Объекты ссылок universal, win, linux, macos. Основная ссылка обязательна для каждой заявленной платформы, альтернативная необязательна. |
| minimumBclVersion | Минимальная версия продукта BCL для установки, необязательная. |
| featureLevel / apiProtocolVersion / pluginProtocolVersion | Декларация API для менеджера; сверяется с индексом. Не заменяет атрибут в коде. |
| size / updatedAt | Размер в байтах (0 — неизвестно) / Unix timestamp в секундах. |


## pluginsdb.json

Корневой индекс LegacyPluginCatalog. Version=1. Массив plugins содержит LegacyPluginCatalogEntry; имя поля остаётся plugins и для транспорта.
```json
{
  "version": 1,
  "plugins": [
    {
      "name": "Example",
      "guid": "com.example.sample",
      "author": "Author",
      "version": "1.0.0",
      "type": "plugin",
      "platforms": [
        "universal"
      ],
      "minimumBclVersion": "1.5.0",
      "featureLevel": "ClientOptional",
      "apiProtocolVersion": 1,
      "pluginProtocolVersion": 7,
      "manifest": "plugins/Example/manager/manifest.json"
    }
  ]
}
```


## Выбор платформы и источника

Менеджер фильтрует пакеты по платформе, minimumBclVersion и API-протоколу. Несовместимый пакет можно просмотреть при соответствующей настройке, но нельзя установить. Выбор GitHub/Codeberg глобальный, без скрытого перехода на основной источник. Для универсального плагина используется universal; для платформенного — соответствующая ссылка.


## Архивы и транспорт

Плагины распространяются ZIP-пакетами с установочными путями под BepInEx или BigCityLegacy. GUID/версия должны совпадать с BepInPlugin. Не включайте произвольные корневые пути и скрипты запуска. Метаданные установки определяют владельца файлов и возможность обновления/удаления.
```text
ExampleCar-win.zip/
  win/ExampleCar.carbundle
  manifest.json
  preview.png
  readme-ru.md
  readme-en.md
```
Для vehicle задайте prefab (регистрозависимый ID), guid="vehicle.<Prefab>" и fallback. Экспортируйте отдельные *-win.zip, *-linux.zip, *-macos.zip, указывая одну платформу во внутреннем манифесте и ссылки по платформам в репозитории. Старый vehicle-пакет с общей universal-ссылкой также читается при явно перечисленных platforms. Установленные описания/превью берутся из ZIP; при отсутствии preview используется встроенное превью carbundle. Внутренний манифест может содержать только метаданные без download URL. Установка находится в BigCityLegacy/vehicles.


## Публичные модели

Типы находятся в BigCityLegacy.Api. LegacyPluginManifestInfo содержит поля манифеста в PascalCase и свойство IsVehicle; LegacyPluginDownloads — Universal, Win, Linux, Macos. LegacyPluginCatalog — Version и Plugins; LegacyPluginCatalogEntry — поля записи индекса.


### `LegacyPluginManifestInfo.Validate()`

Проверяет метаданные репозитория и наличие основных ссылок; FormatException при ошибке. Не применяйте без дополнения ссылок к сокращённому внутреннему манифесту vehicle.

```csharp
manifest.Validate();
```


### `LegacyPluginManifestInfo.Download(string platform, bool alternate)`

Возвращает URL выбранной платформы/источника или null для несовместимой платформы. alternate=true выбирает Codeberg.

```csharp
string url = manifest.Download("win", alternate: false);
```


### `LegacyPluginDownloads.For(string platform)`

Выбирает поле ссылки. Передавайте только universal, win, linux, macos; валидацию выполняет манифест.

```csharp
string url = manifest.Github.For("linux");
```


## Описание и превью

Для preview рекомендуется 1600×640 (5:2). Подготовьте readme на обоих языках. Минимальный Markdown: # / ## заголовки, *курсив*, **жирный**, - список, --- разделитель, [текст](https://...). Таблицы задаются Markdown-разметкой с вертикальными разделителями. HTML не исполняется, изображения не загружаются.


### `LegacyMarkdown.Parse(string markdown)`

Возвращает LegacyMarkdownDocument: RichText и IReadOnlyList<LegacyMarkdownLink> Links. null — пустой текст; лимит 1048576 символов. Ссылки только абсолютные HTTP(S).

```csharp
var document = LegacyMarkdown.Parse("# Sample\n\n**Bold** [Site](https://example.com)");
string richText = document.RichText;
foreach (var link in document.Links) Logger.LogInfo(link.Text + " " + link.Url);
```


### `LegacyMarkdown.ToRichText(string markdown)`

Возвращает только форматированный текст без кликабельных кнопок ссылок.

```csharp
string text = LegacyMarkdown.ToRichText("**Bold**");
```


### `LegacyMarkdownDocument.Draw(Rect area)`

Рисует layout документа в OnGUI и возвращает фактическую высоту. Ссылки отображаются кнопками с иконкой внутри текстового потока; таблицы переносят текст внутри ячеек. Используйте возвращённую высоту для следующего элемента.

```csharp
float usedHeight = document.Draw(area);
```

### `LegacyMarkdown.CreateLayout(string markdown)`

Возвращает готовый `LegacyMarkdownLayout` для отрисовки внутри окна LegacyUIFramework. Парсинг выполняется однократно; сохраняйте layout между кадрами.

```csharp
var layout = LegacyMarkdown.CreateLayout("[Сайт](https://example.com)\n\n| Имя | Значение |\n|---|---|\n| Один | Два |");
```

### `LegacyMarkdownDocument.CreateLayout()`

Создаёт независимый layout уже разобранного документа. `document.RichText` остаётся отдельным представлением: ссылки в нём выделены цветом, таблицы представлены текстовыми строками.

```csharp
var document = LegacyMarkdown.Parse(source);
string richText = document.RichText;
var layout = document.CreateLayout();
```

### `LegacyMarkdownLayout.Measure(float width)` / `Draw(Rect area)`

`Measure` возвращает высоту с учётом переносов и таблиц. `Draw` рисует в указанной области и возвращает занятую высоту. Вызывайте их из Unity-потока в том же GUI-скоупе и с той же шириной. Layout не создаёт собственное окно или ScrollView.

```csharp
// В callback окна/ScrollView:
float height = layout.Measure(area.width);
layout.Draw(new Rect(area.x, area.y, area.width, height));
```

---

[API index](README.md)
