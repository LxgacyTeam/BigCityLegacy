using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BigCityLegacy.Api;
using BigCityLegacy.UI;
using UnityEngine;

internal sealed partial class LegacyPluginManager
{
    LegacyUIWindow settingsWindow;
    LegacyUIWindow helpWindow;
    LegacyMarkdownLayout helpDocument;
    readonly LegacyUIScrollView helpScroll = new LegacyUIScrollView(new Rect()) { ShowHorizontalScrollbar = false };
    string focusRepositoryGuid;
    string repositorySearch = "", installedSearch = "";
    readonly LegacyUIScrollView settingsScroll = new LegacyUIScrollView(new Rect());
    bool sidebar = true, fromMainMenu;
    readonly LegacyUITooltip tips = new LegacyUITooltip();
    readonly List<GameObject> hiddenMenu = new List<GameObject>();
    readonly Dictionary<string, Transfer> transfers = new Dictionary<string, Transfer>();
    sealed class Transfer
    {
        internal long Bytes, Total;
        internal double Started;
    }

    internal static Texture2D Icon(string name) => PluginManagerIcons.Get(name);
    bool IB(Rect rect, string icon, string text = null, GUIStyle style = null, bool selectedButton = false)
    {
        string hint = text ?? (icon == "disable-force" ? L("Force disable: move to disabled folder", "Отключить принудительно: переместить в disabled") : icon == "show-in-folder" ? L("Show in folder", "Показать в папке") : icon == "show-page" ? L("Website", "Вебсайт") : icon == "refresh" ? L("Refresh database", "Обновить базу") : icon == "settings" ? L("Settings", "Настройки") : icon.StartsWith("right-panel") ? L("Toggle sidebar", "Открыть / закрыть боковую панель") : icon == "disable" ? L("Disable", "Отключить") : icon == "enable" ? L("Enable", "Включить") : icon);
        using (tips.Zone(rect, hint))
            return LegacyUI.IconButton(rect, Icon(icon), text, !string.IsNullOrEmpty(text), selectedButton, style);
    }

    void CreateSettingsWindow()
    {
        settingsWindow = new LegacyUIWindow(L("Plugin Manager settings", "Настройки менеджера плагинов"), new Rect(100, 80, 730, 640), new LegacyUIWindowOptions { BackdropBlur = true, Draggable = true, ShowCloseButton = true, ClampToScreen = true });
        settingsWindow.Visible = false;
        helpWindow = new LegacyUIWindow(L("Plugin Manager help", "Справка менеджера плагинов"), new Rect(), new LegacyUIWindowOptions
        { BackdropBlur = true, Draggable = true, ShowCloseButton = true, ClampToScreen = true });
        helpWindow.Visible = false;
    }

    void OpenHelp()
    {
        string language = LegacyLocalizer.IsRussianLanguage ? "ru" : "en";
        using (var stream = typeof(LegacyPluginManager).Assembly.GetManifestResourceStream("PluginManager.Help.manager_help_" + language + ".md"))
        using (var reader = stream == null ? null : new StreamReader(stream))
            helpDocument = LegacyMarkdown.CreateLayout(reader?.ReadToEnd() ?? "");
        var screen = LegacyUI.VirtualScreenSize;
        float width = Mathf.Min(760, screen.x - 24), height = Mathf.Min(590, screen.y - 24);
        helpWindow.Title = L("Plugin Manager help", "Справка менеджера плагинов");
        helpWindow.Rect = new Rect((screen.x - width) / 2, (screen.y - height) / 2, width, height);
        helpScroll.ResetScroll();
        helpWindow.Visible = true;
    }

    void FocusRepositoryEntry(LegacyPluginCatalogEntry entry)
    {
        repositorySearch = "";
        focusRepositoryGuid = entry.Guid;
        details.ResetScroll();
    }

    void HideNativeMenu()
    {
        hiddenMenu.Clear();
        var root = PluginManagerMenuButtons.FindRoot();
        if (!root)
            return;
        string[] paths = fromMainMenu ? new[]
        {
            "top",
            "main_menu"
        }

        : new[]
        {
            "Back ground BLUR",
            "top",
            "Setting"
        };
        foreach (string path in paths)
        {
            var t = root.Find(path);
            if (t && t.gameObject.activeSelf)
            {
                hiddenMenu.Add(t.gameObject);
                t.gameObject.SetActive(false);
            }
        }
    }

    void RestoreNativeMenu()
    {
        foreach (var go in hiddenMenu)
            if (go)
                go.SetActive(true);
        hiddenMenu.Clear();
    }

    private bool nativeControls;
    void OpenSettings(LegacyPluginMenuRegistration registration = null)
    {
        ReleaseSearchFocus();
        nativeControls = false;
        pluginSettings = registration;
        settingsWindow.Title = registration?.Title ?? L("Plugin Manager settings", "Настройки менеджера плагинов");
        var size = LegacyUI.VirtualScreenSize;
        settingsWindow.Rect = new Rect((size.x - 730) / 2, Mathf.Max(10, (size.y - 640) / 2), 730, Mathf.Min(640, size.y - 20));
        settingsWindow.Visible = true;
        settingsScroll.ResetScroll();
    }

    void OnGUI()
    {
        if (!window.Visible) ReleaseSearchFocus();
        if (!window.IsRendered)
            return;
        using (LegacyClientUI.Scope(-22000))
        {
            window.Title = L("Plugin Manager", "Менеджер плагинов");
            var size = LegacyUI.VirtualScreenSize;
            window.Rect = new Rect(8, 8, size.x - 16, size.y - 16);
            bool modal = LegacyDialogUI.ModalVisible || LegacyAlertUI.ModalVisible;
            window.Enabled = !settingsWindow.IsRendered && !helpWindow.IsRendered && !modal;
            helpWindow.Enabled = !modal;
            settingsWindow.Enabled = !modal;
            if (!settingsWindow.Visible)
            {
                buttonPosition.IsOpen = false;
                cacheMode.IsOpen = false;
            }

            if (settingsWindow.Enabled)
            {
                buttonPosition.HandlePopupInput();
                emulatePlatform.HandlePopupInput();
                cacheMode.HandlePopupInput();
            }

            window.Draw(Draw);
            if (settingsWindow.IsRendered)
                settingsWindow.Draw(area =>
                {
                    settingsScroll.ViewRect = area;
                    settingsScroll.ShowHorizontalScrollbar = false;
                    settingsScroll.Draw(c =>
                    {
                        if (pluginSettings != null)
                        {
                            try
                            {
                                bool hasSettings=pluginSettings.DrawSettings!=null||LegacyNativeUI.Settings.ContainsKey(pluginSettings.Guid);
                                bool hasControls=LegacyNativeUI.HasControls(pluginSettings.Guid);
                                bool tabs=hasSettings&&hasControls;
                                if(!tabs)nativeControls=hasControls;
                                if(tabs){
                                    if(LegacyUI.Button(new Rect(c.x,c.y,c.width/2,30),L("Settings","Настройки")))nativeControls=false;
                                    if(LegacyUI.Button(new Rect(c.x+c.width/2,c.y,c.width/2,30),L("Controls","Управление")))nativeControls=true;
                                }
                                var body=new Rect(c.x,c.y+(tabs?40:0),c.width,Mathf.Max(400,c.height-(tabs?40:0)));
                                if(nativeControls)LegacyNativeUI.DrawControls(pluginSettings.Guid,body);
                                else if(LegacyNativeUI.Settings.TryGetValue(pluginSettings.Guid,out var draw))draw(new LegacyPluginMenuContext {PluginGuid=pluginSettings.Guid,Area=body});
                                else pluginSettings.DrawSettings?.Invoke(new LegacyPluginMenuContext {PluginGuid=pluginSettings.Guid,Area=body});
                            }
                            catch (Exception e)
                            {
                                status = e.Message;
                            }
                        }
                        else {
                            Settings(c);

                        }
                    });
                });
            if (settingsWindow.Enabled)
            {
                buttonPosition.DrawPopup();
                emulatePlatform.DrawPopup();
                cacheMode.DrawPopup();
            }

            if (helpWindow.IsRendered && helpDocument != null)
                helpWindow.Draw(area =>
                {
                    helpScroll.ViewRect = area;
                    float width = Mathf.Max(1f, area.width - helpScroll.ScrollbarSize - helpScroll.ScrollbarSpacing);
                    helpScroll.ContentRect = new Rect(0, 0, width, helpDocument.Measure(Mathf.Max(1f, width - helpScroll.Padding * 2f)) + helpScroll.Padding * 2f);
                    helpScroll.Draw(body => helpDocument.Draw(body));
                });

            tips.Draw();
        }
    }

    private static float DrawWarning(Rect bounds, string message)
    {
        var style = new GUIStyle(LegacyUI.Styles.Label)
        {
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(10, 10, 4, 4)
        };
        style.normal.textColor = new Color(1f, .8f, .8f);
        bounds.height = Mathf.Max(28f, style.CalcHeight(new GUIContent(message), bounds.width));
        UnityEngine.GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
            0f, new Color(.52f, .09f, .09f, .95f), 0f, 0f);
        LegacyUI.StyledLabel(bounds, message, style);
        return bounds.height + 5;
    }

    bool HasSidebar => tab == 4 ? transfers.Count > 0 : loadingDetails || selected != null || selectedInstalled != null;

    void Draw(Rect a)
    {
        float x = a.x, y = a.y, h = 32, gap = 5, queueW = Mathf.Min(220, a.width * .19f), right = queueW + 4 * (h + gap) + gap;
        float tabsWidth = Mathf.Min(660, Mathf.Max(270, a.width - right - 35));
        string[] captions =
        {
            L("Repository", "Репозиторий"),
            L("Installed", "Установленные"),
            L("Updates", "Обновления")
        };
        int[] counts =
        {
            CatalogRows().Count(),
            installed.Count,
            Updates().Count()
        };
        string[] icons =
        {
            "tab-repo",
            "tab-installed",
            "tab-updates"
        };
        using (LegacyUI.DisabledScope(busy))
            for (int i = 0; i < 3; i++)
                if (IB(new Rect(x + i * tabsWidth / 3, y, tabsWidth / 3, h), icons[i], captions[i] + " (" + counts[i] + ")", LegacyUI.Styles.Tab, tab == i))
                {
                    if (tab != i)
                    {
                        GUI.FocusControl(null);
                        list.ResetScroll();
                    }
                    tab = i;
                    ++selectionVersion;
                    selected = null;
                    selectedInstalled = null;
                    readme = null;
                    details.ResetScroll();
                }

        float rx = a.xMax - right;
        using (LegacyUI.DisabledScope(!HasSidebar))
            if (IB(new Rect(rx, y, h, h), sidebar ? "right-panel-close" : "right-panel-open"))
                sidebar = !sidebar;
        using (LegacyUI.DisabledScope(busy))
            if (IB(new Rect(rx + h + gap, y, h, h), "refresh"))
                Run(() => Refresh(true));
        if (IB(new Rect(rx + 2 * (h + gap), y, h, h), "settings"))
            OpenSettings();
        var help = new Rect(rx + 3 * (h + gap), y, h, h);
        using (tips.Zone(help, L("Help", "Справка")))
            if (LegacyUI.IconButton(help, Icon("help"), null, false)) OpenHelp();
        using (LegacyUI.DisabledScope((queue?.Items.Count ?? 0) == 0 && !busy))
            if (IB(new Rect(a.xMax - queueW, y, queueW, h), "tab-queue", L("Queue ", "Очередь ") + (queue?.Items.Count ?? 0), LegacyUI.Styles.GreenButton, tab == 4))
            {
                ReleaseSearchFocus();
                tab = 4;
                details.ResetScroll();
            }

        y += 44;
        if (tab == 4)
        {
            float buttonsY = y;
            using (LegacyUI.DisabledScope(queue == null || queue.Items.Count == 0 || File.Exists(Path.Combine(PluginOperations.State, "apply.xml"))))
            {
                if (IB(new Rect(a.xMax - 330, buttonsY, 155, 30), "clear-all-queue", L("Clear queue", "Очистить очередь"), LegacyUI.Styles.DangerButton))
                    foreach (var op in queue.Items.ToArray())
                        Cancel(op);
                using (LegacyUI.DisabledScope(busy))
                    if (IB(new Rect(a.xMax - 168, buttonsY, 168, 30), "installed", L("Apply all", "Применить всё"), LegacyUI.Styles.GreenButton))
                        Run(Apply);
            }

            y += 38;
        }
        else if (tab == 2)
        {
            using (LegacyUI.DisabledScope(busy || !Updates().Any()))
                if (IB(new Rect(a.xMax - 200, y, 200, 28), "install", L("Update all", "Обновить всё"), LegacyUI.Styles.GreenButton))
                    Run(async () =>
                    {
                        var packages = await Task.WhenAll(Updates().Select(row => manifestCache.Get(row)));
                        await AddInstall(packages);
                    });
            y += 34;
        }

        if (tab == 0 || tab == 1)
        {
            string[] labels =
            {
                L("All", "Все"),
                L("Plugins", "Плагины"),
                L("Vehicles", "Транспорт")
            };
            string[] ci =
            {
                "category-all",
                "category-plugins",
                "category-cars"
            };
            float searchWidth = Mathf.Min(320f, a.width * .42f);
            float categoryWidth = Mathf.Min(160f, Mathf.Max(0f, a.width - searchWidth - gap) / labels.Length);
            for (int c = 0; c < labels.Length; c++)
            {
                if (!IB(new Rect(a.x + c * categoryWidth, y, categoryWidth, 30), ci[c], labels[c], LegacyUI.Styles.Tab, category == c) || category == c)
                    continue;
                category = c;
                list.ResetScroll();
            }

            DrawSearch(new Rect(a.xMax - searchWidth, y, searchWidth, 30));
            y += 38;
        }

        float width = sidebar && HasSidebar ? a.width * .62f : a.width;
        if (tab != 4)
        {
            var update = LegacyUpdateChecker.LatestAvailableUpdate;
            if (update != null)
                y += DrawWarning(new Rect(a.x, y, width, 0),
                    L("Update BigCityLegacy to version ", "Обновите BigCityLegacy до версии ") + update.LatestVersion);
            if (repositoryUnavailable)
                y += DrawWarning(new Rect(a.x, y, width, 0),
                    L("Could not load the plugin repository.", "Не удалось загрузить список плагинов из репозитория."));
        }
        var body = new Rect(a.x, y, width, Mathf.Max(0, a.yMax - y - 30));
        if (tab == 4)
            QueueList(body);
        else
            DrawList(body);
        if (width < a.width)
        {
            var side = new Rect(a.x + width + 12, y, a.width - width - 12, a.yMax - y - 30);
            if (tab == 4)
                DownloadPanel(side);
            else
                Detail(side);
        }

        LegacyUI.Status(new Rect(a.x, a.yMax - 24, a.width, 24),
            loadingDetails ? L("Loading plugin details…", "Загрузка данных плагина…") : status);
    }

    private void ReleaseSearchFocus()
    {
        string control = GUI.GetNameOfFocusedControl();
        if (control == "PluginManager.RepositorySearch" || control == "PluginManager.InstalledSearch")
            GUI.FocusControl(null);
    }

    private void DrawSearch(Rect area)
    {
        bool inRepository = tab == 0;
        string query = inRepository ? repositorySearch : installedSearch;
        float labelWidth = Mathf.Min(62f, area.width * .32f);
        LegacyUI.Label(new Rect(area.x, area.y, labelWidth, area.height), L("Search", "Поиск"));
        float fieldX = area.x + labelWidth;
        GUI.SetNextControlName(inRepository ? "PluginManager.RepositorySearch" : "PluginManager.InstalledSearch");
        string input = LegacyUI.TextField(new Rect(fieldX, area.y, Mathf.Max(0f, area.xMax - fieldX - 35f), area.height), query);
        using (LegacyUI.DisabledScope(string.IsNullOrEmpty(query)))
            if (LegacyUI.Button(new Rect(area.xMax - 30f, area.y, 30f, area.height), "×"))
            {
                input = "";
                GUI.FocusControl(null);
            }

        if (input == query) return;
        if (inRepository) repositorySearch = input;
        else installedSearch = input;
        list.ResetScroll();
    }

    private static bool MatchesSearch(string query, string name, string author, string guid) =>
        query.Length == 0 || name?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
        author?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || guid?.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;

    private static LegacyPluginMenuRegistration SettingsRegistration(ManagedPlugin item)
    {
        if (item != null && LegacyPluginMenus.Entries.TryGetValue(item.Guid, out var registration) &&
            (registration.DrawSettings != null || LegacyNativeUI.HasSettings(item.Guid)))
            return registration;
        return null;
    }

    void Header(Rect r, bool update)
    {
        float name = update ? .42f : .56f, author = update ? .18f : .22f;
        LegacyUI.Title(new Rect(r.x + 6, r.y, r.width * name, 24), L("Name", "Имя"));
        LegacyUI.Title(new Rect(r.x + r.width * name, r.y, r.width * author, 24), L("Author", "Автор"));
        LegacyUI.Title(new Rect(r.x + r.width * (name + author), r.y, r.width * .2f, 24), update ? L("Current", "Текущая версия") : L("Version", "Версия"));
        if (update)
            LegacyUI.Title(new Rect(r.x + r.width * .82f, r.y, r.width * .18f, 24), L("New version", "Новая версия"));
    }

    bool TableRow(Rect r, string name, string author, string current, string next, bool chosen)
    {
        bool clicked = LegacyUI.TabButton(r, "", chosen);
        float nameW = next == null ? .56f : .42f, authorW = next == null ? .22f : .18f;
        LegacyUI.Label(new Rect(r.x + 6, r.y, r.width * nameW - 8, r.height), name);
        LegacyUI.Label(new Rect(r.x + r.width * nameW, r.y, r.width * authorW - 4, r.height), author);
        LegacyUI.Label(new Rect(r.x + r.width * (nameW + authorW), r.y, r.width * .19f, r.height), current);
        if (next != null)
            LegacyUI.Label(new Rect(r.x + r.width * .82f, r.y, r.width * .18f, r.height), next);
        return clicked;
    }

    void DrawList(Rect a)
    {
        const float settingsWidth = 30f, disableWidth = 126f, removeWidth = 101f, actionGap = 5f;
        const float installedActions = settingsWidth + disableWidth + removeWidth + 2 * actionGap;
        float actions = tab == 1 ? installedActions : tab == 2 ? 110 : 0;
        string query = (tab == 0 ? repositorySearch : installedSearch).Trim();
        var repositoryRows = tab == 0
            ? CatalogRows().Where(row => MatchesSearch(query, row.Name, row.Author, row.Guid)).ToArray()
            : null;
        list.Padding = 4;
        Header(new Rect(a.x + 4, a.y, a.width - 22 - actions - (tab == 1 ? 8 : 0), 25), tab == 2);
        list.ViewRect = new Rect(a.x, a.y + 30, a.width, a.height - 30);
        list.ShowHorizontalScrollbar = false;
        if (tab == 0 && focusRepositoryGuid != null)
        {
            int index = Array.FindIndex(repositoryRows, row => row.Guid == focusRepositoryGuid);
            if (index >= 0) list.ScrollPosition = new Vector2(0, index * 34f);
        }
        list.Draw(c =>
        {
            float y = c.y;
            if (tab == 1)
                foreach (var item in installed.Where(x => (category == 0 || (category == 2) == x.IsVehicle) &&
                    (PluginManagerSettings.ShowIncompatible || x.Manifest == null || Compatible(x.Manifest.Platforms, x.Manifest.MinimumBclVersion)) &&
                    MatchesSearch(query, x.Name, x.Manifest?.Author, x.Guid)))
                {
                    using (LegacyUI.DisabledScope(busy))
                        if (TableRow(new Rect(c.x, y, c.width - actions - 8, 30), item.Name, item.Manifest?.Author ?? "—", item.Version, null, selectedInstalled == item))
                        {
                            Local(item);
                            sidebar = true;
                            details.ResetScroll();
                        }

                    var registration = SettingsRegistration(item);
                    if (registration != null)
                    {
                        using (LegacyUI.DisabledScope(busy))
                            if (IB(new Rect(c.xMax - installedActions, y, settingsWidth, 30), "settings"))
                                OpenSettings(registration);
                    }

                    using (LegacyUI.DisabledScope(busy || item.Protected))
                    {
                        string caption = ToggleCaption(item);
                        bool off = caption == L("Enable", "Включить");
                        if (IB(new Rect(c.xMax - removeWidth - actionGap - disableWidth, y, disableWidth, 30), off ? "enable" : "disable", caption))
                            Run(() => Toggle(item));
                        if (IB(new Rect(c.xMax - removeWidth, y, removeWidth, 30), "delete", L("Remove", "Удалить"), LegacyUI.Styles.DangerButton))
                            Run(() => Remove(item));
                    }

                    if(item.Manifest!=null&&!Compatible(item.Manifest.Platforms,item.Manifest.MinimumBclVersion,item.Manifest.ApiProtocolVersion))GUI.DrawTexture(new Rect(c.xMax-actions-28,y+5,20,20),Icon("incompatible"),ScaleMode.ScaleToFit);
                    y += 34;
                }
            else
                foreach (var row in repositoryRows ?? Updates().ToArray())
                {
                    var local = installed.FirstOrDefault(i => i.Guid == row.Guid);
                    bool compatible = Compatible(row.Platforms, row.MinimumBclVersion, row.ApiProtocolVersion);
                    using (LegacyUI.DisabledScope(busy))
                    {
                        if (TableRow(new Rect(c.x, y, c.width - actions, 30), row.Name, row.Author, tab == 2 ? local?.Version : row.Version, tab == 2 ? row.Version : null, selected?.Guid == row.Guid))
                        {
                            sidebar = true;
                            details.ResetScroll();
                            Run(() => Select(row, local));
                        }

                        if (tab == 2 && compatible && IB(new Rect(c.xMax - 105, y, 105, 30), "install", L("Update", "Обновить"), LegacyUI.Styles.GreenButton))
                            Run(async () =>
                            {
                                await Select(row, local);
                                if (selected != null) await AddInstall(new[] { selected });
                            });
                    }

                    if (!compatible)
                        GUI.DrawTexture(new Rect(c.xMax - 27, y + 5, 20, 20), Icon("incompatible"), ScaleMode.ScaleToFit);
                    if (compatible && tab == 0 && local != null)
                        GUI.DrawTexture(new Rect(c.xMax - 27, y + 5, 20, 20), Icon(Newer(row.Version, local.Version) ? "tab-updates" : "installed"), ScaleMode.ScaleToFit);
                    y += 34;
                }
            if (y == c.y && tab != 2 && query.Length > 0)
                LegacyUI.Label(new Rect(c.x + 6, y, c.width - 12, 30), L("No matches", "Ничего не найдено"));
        });
        if (Event.current.type == EventType.Repaint) focusRepositoryGuid = null;
    }

    internal static Rect PreviewUv(int width, int height, float availableWidth, float maxHeight, out float drawHeight)
    {
        float natural = availableWidth * Mathf.Max(1, height) / Mathf.Max(1, width);
        drawHeight = Mathf.Min(maxHeight, natural);
        float fraction = drawHeight / Mathf.Max(1, natural);
        return new Rect(0, (1 - fraction) * .5f, 1, fraction);
    }

    void Detail(Rect a)
    {
        if (loadingDetails)
        {
            LegacyUI.Label(new Rect(a.x + 12, a.y + 12, a.width - 24, 32),
                L("Loading plugin details…", "Загрузка данных плагина…"));
            return;
        }
        details.ViewRect = a;
        details.Padding = 0;
        details.ShowHorizontalScrollbar = false;
        details.Draw(c =>
        {
            float y = c.y;
            if (preview)
            {
                float height;
                Rect uv = PreviewUv(preview.width, preview.height, c.width, 260, out height);
                Rect box = new Rect(c.x, y, c.width, height);
                LegacyUI.Panel(box, 0);
                GUI.DrawTextureWithTexCoords(box, preview, uv);
                y += height + 18;
            }

            var item = selectedInstalled;
            var manifest = selected;
            string name = manifest?.Name ?? item?.Name;
            LegacyUI.StyledLabel(new Rect(c.x + 12, y, c.width - 24, 46), name, new GUIStyle(LegacyUI.Styles.Title) { fontSize = 26 });
            y += 50;
            LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 28), (tab == 2 ? L("Current version: ", "Текущая версия: ") + item?.Version : manifest?.Version ?? item?.Version) + " | " + (manifest?.Author ?? "—"));
            y += 32;
            if (tab == 2)
            {
                LegacyUI.Title(new Rect(c.x + 12, y, c.width - 24, 28), L("New version available: ", "Доступна новая версия: ") + manifest?.Version);
                y += 33;
            }

            if (manifest != null)
            {
                string size = Bytes(manifest.Size);
                if (tab == 2 && item?.Manifest != null)
                    size = Bytes(item.Manifest.Size) + " → " + size;
                LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 52), L("Size: ", "Размер: ") + size + " | " + L("Platform: ", "Платформа: ") + string.Join(", ", manifest.Platforms) + "\n" + L("Last update: ", "Последнее обновление: ") + (manifest.UpdatedAt > 0 ? DateTimeOffset.FromUnixTimeSeconds(manifest.UpdatedAt).ToString("yyyy-MM-dd") : "—"));
                y += 54;
            }

            if (PluginManagerSettings.ShowApiDetails && manifest != null)
            {
                if (!string.IsNullOrWhiteSpace(manifest.MinimumBclVersion))
                {
                    LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 24), L("Requires BCL: ", "Требуется BCL: ") + manifest.MinimumBclVersion);
                    y += 28;
                }
                if (!string.IsNullOrEmpty(manifest.FeatureLevel))
                {
                    LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 24), L("Feature level: ", "Уровень взаимодействия: ") + manifest.FeatureLevel);
                    y += 28;
                }
                if (manifest.ApiProtocolVersion.HasValue || manifest.PluginProtocolVersion.HasValue)
                {
                    LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 24),
                        "API: " + (manifest.ApiProtocolVersion?.ToString() ?? "—") + " | " +
                        L("Plugin protocol: ", "Протокол плагина: ") + (manifest.PluginProtocolVersion?.ToString() ?? "—"));
                    y += 28;
                }
            }
            LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 24), "GUID: " + (manifest?.Guid ?? item?.Guid));
            var dependencies = VisibleDependencies(manifest).ToArray();
            if (dependencies.Length > 0)
            {
                y += 28;
                LegacyUI.Label(new Rect(c.x + 12, y, c.width - 24, 24), L("Dependencies", "Зависимости"));
                foreach (var guid in dependencies)
                {
                    y += 22;
                    var dependency = catalog?.Plugins.FirstOrDefault(entry => string.Equals(entry.Guid, guid, StringComparison.OrdinalIgnoreCase));
                    LegacyUI.Label(new Rect(c.x + 20, y, c.width - 32, 22), dependency == null ? guid : dependency.Name + " (" + guid + ")");
                }
            }
            y += 34;
            using (LegacyUI.DisabledScope(busy))
                ManagementButtons(new Rect(c.x + 10, y, c.width - 20, 38), item, manifest);
            y += 52;
            LegacyUI.Separator(new Rect(c.x + 10, y, c.width - 20, 1));
            y += 18;
            if (readme != null)
                readme.Draw(new Rect(c.x + 12, y, c.width - 24, 200));
        });
    }

    private static IEnumerable<string> VisibleDependencies(LegacyPluginManifestInfo manifest) =>
        (manifest?.Dependencies ?? Array.Empty<string>()).Where(guid =>
            !string.IsNullOrWhiteSpace(guid) && !string.Equals(guid, BigCityLegacyPlugin.PluginGuid, StringComparison.OrdinalIgnoreCase));

    void ManagementButtons(Rect r, ManagedPlugin item, LegacyPluginManifestInfo manifest)
    {
        bool update = tab == 2 && manifest != null, force = false;
        var registration = SettingsRegistration(item);
        bool apiSettings = registration != null;
        try
        {
            force = item != null && !item.Disabled && LegacyPlugins.GetStatus(item.Guid).SupportsActivation;
        }
        catch
        {
        }

        int squares = item == null ? 0 : 2 + (force ? 1 : 0) + (update ? 1 : 0) + (apiSettings ? 1 : 0);
        float gap = 6, square = r.height;
        int labels = item == null ? 2 : 2;
        float fluid = Mathf.Max(35, (r.width - squares * square - (squares + labels - 1) * gap) / labels);
        float x = r.x;
        Action<string, string, GUIStyle, Action, bool, bool> draw = (icon, text, style, click, disabled, isSquare) =>
        {
            float w = isSquare ? square : fluid;
            using (LegacyUI.DisabledScope(disabled))
                if (IB(new Rect(x, r.y, w, r.height), icon, text, style))
                    click();
            x += w + gap;
        };
        string guid = item?.Guid ?? manifest?.Guid;
        var queued = queue.Items.FirstOrDefault(op => string.Equals(op.Guid, guid, StringComparison.OrdinalIgnoreCase));
        void DrawAction(string kind, string icon, string label, GUIStyle style, Action action, bool unavailable)
        {
            bool isQueued = queued?.Kind == kind;
            draw(icon, isQueued ? L("Queued", "В очереди") : label, isQueued ? null : style,
                isQueued ? (Action)(() => Cancel(queued)) : action, Prepared || (!isQueued && unavailable), false);
        }

        if (item == null)
        {
            DrawAction("install", "install", L("Install", "Установить"), LegacyUI.Styles.GreenButton,
                () => Run(() => AddInstall(new[] { manifest })),
                manifest == null || !Compatible(manifest.Platforms, manifest.MinimumBclVersion, manifest.ApiProtocolVersion) ||
                string.IsNullOrWhiteSpace(manifest.Download(Platform, (repository ?? new PluginRepository()).Alternate)));
            draw("show-page", L("Website", "Вебсайт"), null, () => OpenUrl(manifest.Website), string.IsNullOrWhiteSpace(manifest?.Website), false);
            return;
        }

        if (update)
            DrawAction("install", "install", L("Update", "Обновить"), LegacyUI.Styles.GreenButton,
                () => Run(() => AddInstall(new[] { manifest })),
                item.Protected || !Compatible(manifest.Platforms, manifest.MinimumBclVersion, manifest.ApiProtocolVersion));
        DrawAction("remove", "delete", L("Remove", "Удалить"), LegacyUI.Styles.DangerButton,
            () => Run(() => Remove(item)), item.Protected);
        bool off = ToggleCaption(item) == L("Enable", "Включить");
        draw(off ? "enable" : "disable", update ? null : ToggleCaption(item), null, () => Run(() => Toggle(item)), item.Protected, update);
        if (force)
            draw("disable-force", null, null, () => Run(() => ForceDisable(item)), item.Protected, true);
        if (apiSettings)
            draw("settings", null, null, () => OpenSettings(registration), false, true);
        draw("show-in-folder", null, null, () => LegacyHelpers.OpenFolder(Path.GetDirectoryName(item.Path)), false, true);
        draw("show-page", null, null, () => OpenUrl(manifest.Website), string.IsNullOrWhiteSpace(manifest?.Website), true);
    }

    static void OpenUrl(string value)
    {
        if (Uri.TryCreate(value, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http"))
            Application.OpenURL(value);
    }

    static string Bytes(long value) => value <= 0 ? "—" : value >= 1048576 ? (value / 1048576d).ToString("0.##") + " MiB" : (value / 1024d).ToString("0.#") + " KiB";
    string Category(PluginOperation op)
    {
        if (op.Kind == "install")
            return op.Installed == null ? "install" : "update";
        return op.Kind == "remove" ? "remove" : "disable";
    }

    string CategoryName(string c) => c == "update" ? L("Updates", "Обновление") : c == "install" ? L("Install", "Установка") : c == "remove" ? L("Remove", "Удаление") : L("Disable / enable", "Отключение / включение");
    void Cancel(PluginOperation op)
    {
        try
        {
            queue.Remove(op);
            transfers.Remove(op.Guid);
        }
        catch (Exception e)
        {
            status = e.Message;
        }
    }

    void QueueList(Rect a)
    {
        list.ViewRect = a;
        list.ShowHorizontalScrollbar = false;
        list.Draw(c =>
        {
            float y = c.y;
            foreach (string category in new[]
            {
                "update",
                "install",
                "remove",
                "disable"
            }

            )
            {
                var items = queue.Items.Where(op => Category(op) == category).ToArray();
                if (items.Length == 0)
                    continue;
                LegacyUI.Title(new Rect(c.x + 8, y, c.width - 16, 26), CategoryName(category));
                y += 32;
                foreach (var op in items)
                {
                    LegacyUI.Label(new Rect(c.x + 8, y, c.width - 190, 30), CategoryName(category) + " — " + (op.Manifest?.Name ?? op.Installed?.Name ?? op.Guid));
                    using (LegacyUI.DisabledScope(File.Exists(Path.Combine(PluginOperations.State, "apply.xml"))))
                        if (IB(new Rect(c.xMax - 180, y, 175, 30), "remove-from-queue", L("Remove from queue", "Убрать из очереди")))
                            Cancel(op);
                    y += 35;
                }

                LegacyUI.Separator(new Rect(c.x + 8, y + 8, c.width - 16, 1));
                y += 25;
            }
        });
    }

    void ReportDownload(string guid, long bytes, long total)
    {
        if (!transfers.TryGetValue(guid, out var t))
            transfers[guid] = t = new Transfer
            {
                Started = Time.realtimeSinceStartup
            };
        t.Bytes = bytes;
        t.Total = total;
        status = (queue.Items.FirstOrDefault(x => x.Guid == guid)?.Manifest?.Name ?? guid) + " — " + Bytes(bytes);
        progress = total > 0 ? (float)bytes / total : 0;
    }

    void DownloadPanel(Rect a)
    {
        details.ViewRect = a;
        details.ShowHorizontalScrollbar = false;
        details.Draw(c =>
        {
            float y = c.y;
            LegacyUI.StyledLabel(new Rect(c.x + 10, y, c.width - 20, 36), L("Download progress", "Прогресс скачивания"), new GUIStyle(LegacyUI.Styles.Title) { fontSize = 20 });
            y += 45;
            long total = transfers.Values.Sum(t => Math.Max(t.Total, t.Bytes)), bytes = transfers.Values.Sum(t => t.Bytes);
            LegacyUI.Label(new Rect(c.x + 10, y, c.width - 20, 24), L("Total ", "Общий ") + "(" + transfers.Count + ") — " + Bytes(total));
            y += 30;
            LegacyUI.ProgressBar(new Rect(c.x + 10, y, c.width - 20, 28), bytes, 0, Math.Max(1, total), (total > 0 ? bytes * 100 / total : 0) + "%");
            y += 50;
            foreach (var pair in transfers)
            {
                var t = pair.Value;
                string name = queue.Items.FirstOrDefault(x => x.Guid == pair.Key)?.Manifest?.Name ?? pair.Key;
                double elapsed = Math.Max(.01, Time.realtimeSinceStartup - t.Started);
                LegacyUI.Separator(new Rect(c.x + 10, y, c.width - 20, 1));
                y += 15;
                LegacyUI.Title(new Rect(c.x + 10, y, c.width - 20, 28), name + " — " + Bytes(t.Bytes) + " / " + Bytes(t.Total));
                y += 28;
                LegacyUI.Label(new Rect(c.x + 10, y, c.width - 20, 24), t.Total > 0 && t.Bytes >= t.Total ? L("Completed", "Завершено") : Bytes((long)(t.Bytes / elapsed)) + "/s");
                y += 30;
                LegacyUI.ProgressBar(new Rect(c.x + 10, y, c.width - 20, 28), t.Bytes, 0, Math.Max(1, Math.Max(t.Bytes, t.Total)));
                y += 48;
            }
        });
    }
}

internal static class PluginManagerIcons
{
    static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    internal static Texture2D Get(string name)
    {
        if (!textures.TryGetValue(name, out var texture))
            textures[name] = texture = LegacyHelpers.LoadEmbeddedTexture("PluginManager.Icons." + name + ".png");
        return texture;
    }
}
