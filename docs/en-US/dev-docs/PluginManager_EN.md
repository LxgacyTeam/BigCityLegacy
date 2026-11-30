[RU](../../ru-RU/dev-docs/PluginManager_RU.md) | [EN](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# Plugin Manager and Markdown API

Open Plugin Manager from the main menu or Player settings; choose its location in manager settings. The main-menu button sits between Map and Settings. In Player settings it sits to the left of About BigCityLegacy. Three compact tabs (Repository, Installed, Updates) are at the top left; sidebar toggle, refresh, settings and queue are on the right. The sidebar is available when a plugin is selected or download progress exists. Settings open in a separate window. While settings or a dialog are open, the main window is disabled and translucent. Closing restores only the `MenuEsc/Root` panels that were active before opening.

The queue groups updates, installs, removals and disabling/enabling. Adding an operation shows a background hint. Remove from queue also cancels an active download and leaves other operations queued. Repository rows mark installed plugins with a check and available updates with an update icon. Plugins supporting activation API have a separate Force disable button that moves their files into `BepInEx/disabled`.

Installation/update, removal and physical activation changes are staged for a single restart. The required helper is `BepInEx/patchers/BigCityLegacy.PluginManager.Preloader.dll`; the BCL build produces it under `bin/<Configuration>/patchers`. Subproject sources are in `src/PluginManager.Preloader` and `src/PluginManager.Shared`.

Recommended `preview.png`: **1600 × 640 (5:2)**. It fills the scroll content width with a maximum height of 260 virtual pixels. Images exceeding this height at full width are cropped equally at the top and bottom without distorting their proportions.

The version-1 root `pluginsdb.json` lists `name`, `guid`, `author`, `version`, `platforms`, `manifest`. Full manifests live in `plugins/<name>/manager/manifest.json`. GUID/version must match the archive's BepInPlugin metadata. Relative URLs resolve from the repository root; absolute HTTP(S) URLs may use any host. Platforms are either `["universal"]` or a nonempty subset of `win`, `linux`, `macos`. Primary `github` downloads are required for each supported platform; `codeberg` downloads are optional. BCL's global provider selection determines downloads without silent GitHub fallback. `size` is in bytes (0 means unknown), and `updatedAt` is a Unix timestamp in seconds.

PlayerPrefs store settings. Fetch once per session on manager opening (default) or game startup; update notifications also opt into startup checks. Manual refresh bypasses the session cache. Cached databases are isolated by repository root. Custom GitHub/Codeberg roots and Debug-only local repositories are supported.

ZIPs may install files only under `BepInEx` and `BigCityLegacy`. Other roots and launch scripts are ignored. Traversal, links, duplicates and overwriting unowned plugin files are rejected. Existing unowned BigCityLegacy config files are preserved. DLL sidecars hold `.manifest.json`, `.manager.json` and optional `.preview.png`. The preloader verifies hashes, backs up targets and rolls back failures. Queue/error state lives in `BigCityLegacy/plugin-manager`.

Existing activation API is used when explicitly supported. Restart-dependent API changes join the queue; forced disabling moves files regardless of API support. For unmanaged packages without receipts, only the plugin DLL is known; adjacent dependencies/resources are retained. Multiple plugins sharing one DLL require manual package management. BCL cannot remove itself.

Register menus and embedded settings explicitly using `LegacyPluginMenus.Register`. Keep and dispose the registration; callbacks run on Unity's main thread. The context supplies plugin GUID and available Rect; the plugin persists its own settings. Embedded settings open from the plugin details. `openMenu` remains registered for other launchers; there is no plugin-menu tab in the manager. Event/network API and policy classification are separate future work.

`LegacyMarkdown.Parse` uses Markdig 0.31.0 and returns Rich Text plus safe HTTP(S) links. Supported syntax: headings, emphasis, lists and rules. Draw renders link buttons after the text and participates in ScrollView automatic sizing. `ToRichText` returns only formatted text. HTML is not executed; images and tables are outside the minimal format.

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
