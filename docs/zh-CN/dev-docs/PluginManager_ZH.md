[Русский](../../ru-RU/dev-docs/PluginManager_RU.md) | [English](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# 仓库清单与 Markdown API

本页定义包发布元数据和管理器公开类型，插件 UI 注册请参阅 Native UI API。 [Native UI](NativeUI_ZH.md).

## 仓库布局

```text
plugins/Example/manager/manifest.json
plugins/Example/manager/readme-ru.md
plugins/Example/manager/readme-en.md
plugins/Example/manager/preview.png
vehicles/ExampleCar/manager/manifest.json
pluginsdb.json
```
源码与存档可位于其它位置。相对 URL 基于仓库根目录，绝对 HTTP(S) URL 可指向其它主机。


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

| Field | 契约 |
|---|---|
| manifestVersion | 1 |
| type | plugin (default) / vehicle |
| name / guid / version / author | 名称、BepInPlugin GUID、版本、作者；车辆作者可选。 |
| website | 项目网站。 |
| readmeRu / readmeEn / preview | 说明/预览图 URL。 |
| platforms | 插件可使用 ["universal"]，或 win/linux/macos 非空且不重复子集；车辆需显式平台。 |
| dependencies | 可选的 BepInPlugin GUID 数组。插件管理器会把仓库中缺少的依赖加入同一安装队列。 |
| github / codeberg | 含 universal/win/linux/macos 的下载对象，支持平台必须有主链接，备用可选。 |
| minimumBclVersion | 可选的最低 BCL 产品版本。 |
| featureLevel / apiProtocolVersion / pluginProtocolVersion | 管理器 API 元数据，须与索引一致，不替代代码属性。 |
| size / updatedAt | 字节大小，0 表示未知；秒级 Unix 时间戳。 |


## pluginsdb.json

根索引 LegacyPluginCatalog，Version=1，plugins 数组包含 LegacyPluginCatalogEntry，车辆也在此字段。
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


## 平台与来源选择

按平台、minimumBclVersion 和 API 协议过滤。可选择查看不兼容包但不可安装。GitHub/Codeberg 为全局选择，不自动切换主来源。通用插件使用 universal，平台包使用对应链接。


## 存档与车辆

插件 ZIP 安装路径须位于 BepInEx 或 BigCityLegacy 下，GUID/版本须与 BepInPlugin 一致，不包含任意根路径或启动脚本。安装元数据记录文件归属供更新/卸载。
```text
ExampleCar-win.zip/
  win/ExampleCar.carbundle
  manifest.json
  preview.png
  readme-ru.md
  readme-en.md
```
车辆需指定区分大小写的 prefab、guid="vehicle.<Prefab>" 和 fallback。分别导出平台 ZIP，内部清单含单个平台，仓库含各平台链接。旧包可保留 universal 共用链接，但 platforms 需显式列出。已安装说明/预览来自 ZIP，缺图时回退 carbundle 内置预览。内部清单可省略下载 URL，安装目录为 BigCityLegacy/vehicles。


## 公开元数据类型

类型位于 BigCityLegacy.Api。LegacyPluginManifestInfo 含 PascalCase 清单字段和 IsVehicle，LegacyPluginDownloads 含 Universal/Win/Linux/Macos，Catalog 含 Version/Plugins，CatalogEntry 表示索引记录。


### `LegacyPluginManifestInfo.Validate()`

验证仓库元数据和主链接，失败抛出 FormatException。精简内部车辆清单需补齐 URL 后才能调用。

```csharp
manifest.Validate();
```


### `LegacyPluginManifestInfo.Download(string platform, bool alternate)`

返回平台/来源 URL，不支持的平台为 null，alternate=true 选择 Codeberg。

```csharp
string url = manifest.Download("win", alternate: false);
```


### `LegacyPluginDownloads.For(string platform)`

选择链接字段，仅传 universal/win/linux/macos，验证由清单负责。

```csharp
string url = manifest.Github.For("linux");
```


## 说明与预览

预览建议 1600×640（5:2），提供两种语言 readme。支持标题、斜体、粗体、列表、分隔线和 HTTP(S) 链接。支持管道表格；HTML 不执行，不加载图像。


### `LegacyMarkdown.Parse(string markdown)`

返回含 RichText 与 Links 的 LegacyMarkdownDocument，null 视为空，最多 1048576 字符，链接仅绝对 HTTP(S)。

```csharp
var document = LegacyMarkdown.Parse("# Sample\n\n**Bold** [Site](https://example.com)");
string richText = document.RichText;
foreach (var link in document.Links) Logger.LogInfo(link.Text + " " + link.Url);
```


### `LegacyMarkdown.ToRichText(string markdown)`

仅返回富文本，不含可点击链接按钮。

```csharp
string text = LegacyMarkdown.ToRichText("**Bold**");
```


### `LegacyMarkdownDocument.Draw(Rect area)`

在 OnGUI 绘制布局并返回实际高度；链接为文字流中的图标按钮，表格单元格自动换行。用返回高度定位下一项目。

```csharp
float usedHeight = document.Draw(area);
```

### `LegacyMarkdown.CreateLayout(string markdown)`

返回可在 LegacyUIFramework 窗口使用的布局。仅解析一次，应跨帧保存布局。

```csharp
var layout = LegacyMarkdown.CreateLayout("[Site](https://example.com)\n\n| Name | Value |\n|---|---|\n| One | Two |");
```

### `LegacyMarkdownDocument.CreateLayout()`

从已解析文档创建独立布局。RichText 是另一个输出形式：链接标签带颜色，表格以文字行表示。

```csharp
var document = LegacyMarkdown.Parse(source);
string richText = document.RichText;
var layout = document.CreateLayout();
```

### `LegacyMarkdownLayout.Measure(float width)` / `Draw(Rect area)`

Measure 返回换行及表格后的高度。Draw 在指定区域绘制并返回实际高度。需在 Unity 主线程、相同 GUI 作用域和宽度下调用；布局不会自行创建窗口或 ScrollView。

```csharp
float height = layout.Measure(area.width);
layout.Draw(new Rect(area.x, area.y, area.width, height));
```

---

[API index](README.md)
