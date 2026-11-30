[RU](../../ru-RU/dev-docs/PluginManager_RU.md) | [EN](../../en-US/dev-docs/PluginManager_EN.md) | [中文](../../zh-CN/dev-docs/PluginManager_ZH.md)

# 插件管理器与 Markdown API

可从主菜单或玩家设置打开插件管理器，位置由管理器设置决定。主菜单按钮位于地图和设置之间；玩家设置按钮位于“关于 BigCityLegacy”左侧。左上角为仓库、已安装和更新三个选项卡；右侧为侧栏开关、刷新、设置及队列。选中插件或有下载进度时才可打开侧栏。设置在独立窗口显示；设置或对话框打开时，主窗口不可交互并呈半透明。关闭后仅恢复打开前处于激活状态的 `MenuEsc/Root` 面板。

队列按更新、安装、删除及禁用/启用分类。添加任务时显示不影响操作的 hint 通知。“从队列移除”也会取消正在下载的任务，保留其他任务。仓库列表使用勾选图标标记已安装插件，使用更新图标标记可更新插件。支持激活 API 的插件另有“强制禁用”按钮，将文件移到 `BepInEx/disabled`。

安装、更新、删除和物理启停操作在一次重启后集中应用。必须安装 `BepInEx/patchers/BigCityLegacy.PluginManager.Preloader.dll`；构建 BCL 时会在 `bin/<Configuration>/patchers` 中生成该文件。子项目源码位于 `src/PluginManager.Preloader` 和 `src/PluginManager.Shared`。

`preview.png` 推荐尺寸为 **1600 × 640（5:2）**。图片占满滚动区域宽度，高度上限为 260 虚拟像素。按完整宽度缩放后超过高度上限的图片从上下居中裁剪，保持比例。

仓库根目录的 `pluginsdb.json`（version=1）包含 name、guid、author、version、platforms、manifest。完整清单位于 `plugins/<名称>/manager/manifest.json`，GUID 和版本必须匹配压缩包中的 BepInPlugin。相对链接以仓库根目录为基准，HTTP(S) 绝对链接不限域名。平台可以是 universal 或 win/linux/macos。github 中必须提供各平台链接，codeberg 链接可空；根据全局来源选择，不自动回退 GitHub。size 单位为字节，0 表示未知；updatedAt 为秒级 Unix 时间戳。

设置保存在 PlayerPrefs。默认在本次会话首次打开管理器时加载数据库，也可选择启动时加载；启用更新通知会触发启动检查。可手动强制刷新；离线使用对应仓库根地址的缓存。支持自定义 GitHub/Codeberg 地址，Debug 构建支持本地目录。

仅安装 ZIP 中 BepInEx 与 BigCityLegacy 下的文件。禁止路径穿越、符号链接、重复路径及覆盖其他插件文件；保留未归属该包的已有配置。DLL 旁保存 manifest、文件清单和可用预览图。preloader 校验哈希、备份并在失败时回滚。队列和错误保存在 BigCityLegacy/plugin-manager。

显式支持激活 API 的插件通过 API 管理，需要重启的变化加入队列。强制禁用则移动文件。没有管理清单时仅管理可确认归属的 DLL，不删除相邻依赖；共用 DLL 的多个插件需手动管理。BCL 自身受到保护。

使用 LegacyPluginMenus.Register 注册菜单和设置绘制回调，保留注册对象并在销毁时 Dispose。回调在主线程执行，上下文提供 GUID 和 Rect，插件自行保存设置。插件详情中的设置按钮可打开内嵌设置。`openMenu` 注册仍供其他界面使用，管理器不显示单独的插件菜单选项卡。

LegacyMarkdown 基于 Markdig 0.31.0，提供 RichText 和安全 HTTP(S) 链接列表。支持标题、强调、列表、分隔线；链接以正文后的按钮显示。Draw 支持 ScrollView 自动高度。不会执行 HTML，图片和表格不在最小格式内。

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
