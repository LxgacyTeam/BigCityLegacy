[Русский](../../ru-RU/dev-docs/PluginManager_RU.md) | [English](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# Repository manifests and Markdown API

This page defines package publication metadata and public manager types. Use Native UI API for plugin UI registration. [Native UI](NativeUI_EN.md).

## Repository layout

```text
plugins/Example/manager/manifest.json
plugins/Example/manager/readme-ru.md
plugins/Example/manager/readme-en.md
plugins/Example/manager/preview.png
vehicles/ExampleCar/manager/manifest.json
pluginsdb.json
```
Source and archives may live elsewhere. Relative URLs resolve from the repository root; absolute HTTP(S) URLs may point to other hosts.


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

| Field | Contract |
|---|---|
| manifestVersion | 1 |
| type | plugin (default) / vehicle |
| name / guid / version / author | Name, BepInPlugin GUID, version, and author. Vehicle author is optional. |
| website | Project website. |
| readmeRu / readmeEn / preview | Description/image URLs. |
| platforms | ["universal"] for plugins, or a nonempty distinct subset of win/linux/macos. Vehicles require explicit platforms. |
| dependencies | Optional array of BepInPlugin GUIDs. Plugin Manager queues missing dependencies from the repository with the requested package. |
| github / codeberg | Download objects with universal, win, linux, macos. Primary links are required for supported platforms; alternate links are optional. |
| minimumBclVersion | Optional minimum BCL product version for installation. |
| featureLevel / apiProtocolVersion / pluginProtocolVersion | API metadata for the manager; must agree with the index. Does not replace code attributes. |
| size / updatedAt | Size in bytes (0 unknown) / Unix timestamp in seconds. |


## pluginsdb.json

Root LegacyPluginCatalog index. Version=1. Its plugins array contains LegacyPluginCatalogEntry, including vehicles.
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


## Platform and provider selection

The manager filters by platform, minimumBclVersion, and API protocol. An option permits inspecting incompatible packages but not installing them. GitHub/Codeberg selection is global, without silent primary fallback. Universal plugins use universal; platform-specific packages use their matching link.


## Archives and vehicles

Plugin ZIPs contain installation paths rooted at BepInEx or BigCityLegacy. GUID/version must match BepInPlugin. Do not include arbitrary root paths or launch scripts. Installation metadata tracks file ownership for updates/removal.
```text
ExampleCar-win.zip/
  win/ExampleCar.carbundle
  manifest.json
  preview.png
  readme-ru.md
  readme-en.md
```
For vehicles set prefab (case-sensitive ID), guid="vehicle.<Prefab>", and fallback. Export separate *-win.zip, *-linux.zip, *-macos.zip archives with one platform in each internal manifest and per-platform repository URLs. Legacy vehicle archives may use a shared universal URL while listing explicit platforms. Installed descriptions/previews come from the ZIP, with embedded carbundle preview as fallback. Internal manifests may omit download URLs. Installation uses BigCityLegacy/vehicles.


## Public metadata types

Types use BigCityLegacy.Api. LegacyPluginManifestInfo has PascalCase manifest fields and IsVehicle; LegacyPluginDownloads has Universal, Win, Linux, Macos. LegacyPluginCatalog has Version and Plugins; LegacyPluginCatalogEntry represents an index record.


### `LegacyPluginManifestInfo.Validate()`

Validates repository metadata and required primary URLs; throws FormatException on failure. Do not apply to a reduced internal vehicle manifest without supplying its missing URLs.

```csharp
manifest.Validate();
```


### `LegacyPluginManifestInfo.Download(string platform, bool alternate)`

Returns the platform/provider URL or null for unsupported platforms. alternate=true selects Codeberg.

```csharp
string url = manifest.Download("win", alternate: false);
```


### `LegacyPluginDownloads.For(string platform)`

Selects a link field. Supply only universal, win, linux, macos; the manifest performs validation.

```csharp
string url = manifest.Github.For("linux");
```


## Description and preview

Recommended preview: 1600×640 (5:2). Provide both readme languages. Minimal Markdown supports #/## headings, *italic*, **bold**, - lists, --- rules, and [text](https://...) links. Pipe tables are supported. HTML is not executed and images are not loaded.


### `LegacyMarkdown.Parse(string markdown)`

Returns LegacyMarkdownDocument with RichText and IReadOnlyList<LegacyMarkdownLink> Links. null means empty; limit 1048576 characters. Links must be absolute HTTP(S).

```csharp
var document = LegacyMarkdown.Parse("# Sample\n\n**Bold** [Site](https://example.com)");
string richText = document.RichText;
foreach (var link in document.Links) Logger.LogInfo(link.Text + " " + link.Url);
```


### `LegacyMarkdown.ToRichText(string markdown)`

Returns formatted text only, without clickable link buttons.

```csharp
string text = LegacyMarkdown.ToRichText("**Bold**");
```


### `LegacyMarkdownDocument.Draw(Rect area)`

Draws the document layout during OnGUI and returns its used height. Links are inline buttons with an icon; table cells wrap their contents. Use the height to position the next element.

```csharp
float usedHeight = document.Draw(area);
```

### `LegacyMarkdown.CreateLayout(string markdown)`

Returns a ready `LegacyMarkdownLayout` for a LegacyUIFramework window. Parsing happens once; retain the layout between frames.

```csharp
var layout = LegacyMarkdown.CreateLayout("[Site](https://example.com)\n\n| Name | Value |\n|---|---|\n| One | Two |");
```

### `LegacyMarkdownDocument.CreateLayout()`

Creates an independent layout from an already parsed document. `document.RichText` remains a separate representation with colored link labels and text rows for tables.

```csharp
var document = LegacyMarkdown.Parse(source);
string richText = document.RichText;
var layout = document.CreateLayout();
```

### `LegacyMarkdownLayout.Measure(float width)` / `Draw(Rect area)`

Measure returns the wrapped height, including tables. Draw renders into the supplied area and returns the used height. Call on the Unity thread in the same GUI scope and at the same width. A layout does not create its own window or ScrollView.

```csharp
// Inside a window/ScrollView callback:
float height = layout.Measure(area.width);
layout.Draw(new Rect(area.x, area.y, area.width, height));
```

---

[API index](README.md)
