using System;
using System.IO;
using System.Linq;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using BepInEx;
using BigCityLegacy.Api;
using BigCityLegacy.UI;
using UnityEngine;
using Newtonsoft.Json;

internal sealed partial class LegacyPluginManager : MonoBehaviour
{
    static LegacyPluginManager instance;
    LegacyUIWindow window;
    LegacyUIScrollView list = new LegacyUIScrollView(new Rect()), details = new LegacyUIScrollView(new Rect());
    PluginRepository repository;
    LegacyPluginCatalog catalog;
    List<ManagedPlugin> installed = new List<ManagedPlugin>();
    PluginOperations queue;
    LegacyPluginManifestInfo selected;
    ManagedPlugin selectedInstalled;
    LegacyMarkdownDocument readme;
    Texture2D preview;
    string status = "", sessionRoot;
    bool busy, visible, pendingSource;
    int tab, selectionVersion;
    float progress;
    LegacyPluginMenuRegistration pluginSettings;
    LegacyUIDropdown startup, buttonPosition;
    static string L(string en, string ru) => LegacyLocalizer.Text(en, ru);
    internal static void Initialize(GameObject host)
    {
        if (!instance)
            instance = host.AddComponent<LegacyPluginManager>();
    }

    internal static void Show()
    {
        if (!instance)
            Initialize(BigCityLegacyPlugin.Instance.gameObject);
        instance.fromMainMenu = false;
        instance.Open();
    }

    internal static void ShowFromMainMenu()
    {
        if (!instance)
            Initialize(BigCityLegacyPlugin.Instance.gameObject);
        instance.fromMainMenu = true;
        instance.Open();
    }

    internal static void ShowFromSettings()
    {
        if (!instance)
            Initialize(BigCityLegacyPlugin.Instance.gameObject);
        instance.fromMainMenu = false;
        instance.Open();
    }

    IEnumerator Start()
    {
        queue = new PluginOperations();
        yield return null;
        if (PluginManagerSettings.Startup || PluginManagerSettings.Notify)
            Run(() => Refresh(false));
    }

    void Awake()
    {
        startup = new LegacyUIDropdown(new[] { L("On opening manager", "При открытии менеджера"), L("On game startup", "При запуске игры") });
        buttonPosition = new LegacyUIDropdown(new[] { L("Main menu", "Главное меню"), L("Settings", "Настройки") });
        // Popup input is processed before Settings draws; persist selection immediately
        // so the next draw cannot replace the selected value with the old preference.
        startup.SelectionChanged += index => PluginManagerSettings.Startup = index == 1;
        buttonPosition.SelectionChanged += index => PluginManagerSettings.Button = index;
        window = new LegacyUIWindow("Plugin Manager", new Rect(), new LegacyUIWindowOptions { Draggable = false, ShowCloseButton = true, BackdropBlur = true, InputBlockMode = LegacyUIInputBlockMode.Window });
        window.Visible = false;
        LegacyRepository.Changed += SourceChanged;
        CreateSettingsWindow();
    }

    void OnDestroy()
    {
        LegacyRepository.Changed -= SourceChanged;
        CloseBackground();
        if (preview)
            Destroy(preview);
        LegacyApiCursor.Set(GetInstanceID(), false);
    }

    void SourceChanged()
    {
        sessionRoot = null;
        catalog = null;
        repository = null;
        selected = null;
        pendingSource = busy;
        if (visible && !busy)
            Run(() => Refresh(false));
    }

    void Open()
    {
        if (visible)
            return;
        queue = queue ?? new PluginOperations();
        installed = PluginInventory.Scan();
        window.Visible = visible = true;
        pluginSettings = null;
        if (File.Exists(Path.Combine(PluginOperations.State, "error.txt")))
            status = File.ReadAllText(Path.Combine(PluginOperations.State, "error.txt"));
        HideNativeMenu();
        LegacyApiCursor.Set(GetInstanceID(), true);
        Run(() => Refresh(false));
    }

    void CloseBackground()
    {
        RestoreNativeMenu();
        if (settingsWindow != null)
            settingsWindow.Visible = false;
    }

    void Update()
    {
        if (visible && !window.Visible)
        {
            visible = false;
            CloseBackground();
            LegacyApiCursor.Set(GetInstanceID(), false);
        }
    }

    async void Run(Func<Task> action)
    {
        if (busy)
            return;
        busy = true;
        try
        {
            await action();
        }
        catch (Exception e)
        {
            status = e.Message;
            Debug.LogWarning("[Plugin Manager] " + e);
        }
        finally
        {
            busy = false;
            progress = 0;
            if (pendingSource && visible)
            {
                pendingSource = false;
                Run(() => Refresh(false));
            }
        }
    }

    async Task Refresh(bool force)
    {
        var repo = new PluginRepository();
        if (!force && catalog != null && sessionRoot == repo.Root)
            return;
        string cache = Path.Combine(PluginOperations.State, "catalog-" + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(repo.Root))).Replace("/", "_").Replace("+", "-") + ".json");
        try
        {
            var data = await repo.Json<LegacyPluginCatalog>("pluginsdb.json");
            ValidateCatalog(data);
            catalog = data;
            LegacyFileStorage.WriteTextAtomically(cache, JsonConvert.SerializeObject(data));
            status = L("Repository updated", "База обновлена");
        }
        catch
        {
            if (catalog == null && File.Exists(cache))
            {
                var data = JsonConvert.DeserializeObject<LegacyPluginCatalog>(File.ReadAllText(cache));
                ValidateCatalog(data);
                catalog = data;
                status = L("Using cached repository", "Используется сохранённая база");
            }
            else
                throw;
        }

        repository = repo;
        sessionRoot = repo.Root;
        if (PluginManagerSettings.Notify && Updates().Any())
            LegacyAlerts.ShowLocalized("Plugin updates are available. Open Plugin Manager.", "Доступны обновления плагинов. Откройте менеджер плагинов.", LegacyAlertDisplay.Hint);
    }

    internal static void ValidateCatalog(LegacyPluginCatalog data)
    {
        if (data == null || data.Version != 1 || data.Plugins == null || data.Plugins.Count > 2048)
            throw new FormatException("Invalid pluginsdb.json");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var x in data.Plugins)
        {
            if (x == null || string.IsNullOrWhiteSpace(x.Guid) || !seen.Add(x.Guid) || string.IsNullOrWhiteSpace(x.Manifest) || x.Platforms == null)
                throw new FormatException("Invalid catalog entry.");
            LegacyPluginVersion.Parse(x.Version);
        }
    }

    IEnumerable<LegacyPluginCatalogEntry> Updates()
    {
        return (catalog?.Plugins ?? new List<LegacyPluginCatalogEntry>()).Where(x => installed.Any(i => !i.Disabled && i.Guid == x.Guid && Newer(x.Version, i.Version)));
    }

    static bool Newer(string a, string b)
    {
        try
        {
            return LegacyPluginVersion.Parse(a).CompareTo(LegacyPluginVersion.Parse(b)) > 0;
        }
        catch
        {
            return false;
        }
    }

    static string Platform => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "win" : Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "macos" : "linux";

    async Task Select(LegacyPluginCatalogEntry entry, ManagedPlugin local = null)
    {
        int ticket = ++selectionVersion;
        var repo = repository ?? new PluginRepository();
        var manifest = await repo.Json<LegacyPluginManifestInfo>(entry.Manifest);
        manifest.Validate();
        if (manifest.Guid != entry.Guid || manifest.Version != entry.Version)
            throw new FormatException("Catalog and manifest disagree.");
        if (ticket != selectionVersion)
            return;
        selected = manifest;
        selectedInstalled = local;
        await Description(repo, ticket);
    }

    async Task Description(PluginRepository repo, int ticket)
    {
        readme = null;
        if (preview)
            Destroy(preview);
        preview = null;
        var manifest = selected;
        string path = LegacyLocalizer.IsRussianLanguage ? manifest.ReadmeRu : manifest.ReadmeEn;
        if (string.IsNullOrWhiteSpace(path))
            path = manifest.ReadmeEn ?? manifest.ReadmeRu;
        if (!string.IsNullOrWhiteSpace(path))
        {
            try
            {
                var text = Encoding.UTF8.GetString(await repo.Get(path, 1048576));
                if (ticket == selectionVersion)
                    readme = LegacyMarkdown.Parse(text);
            }
            catch (Exception e)
            {
                status = e.Message;
            }
        }

        if (!string.IsNullOrWhiteSpace(manifest.Preview))
            try
            {
                var bytes = await repo.Get(manifest.Preview, 8388608);
                if (ticket == selectionVersion)
                {
                    var image = new Texture2D(2, 2);
                    if (image.LoadImage(bytes) && image.width <= 8192 && image.height <= 8192)
                        preview = image;
                    else
                        Destroy(image);
                }
            }
            catch (Exception e)
            {
                status = e.Message;
            }
    }

    void Local(ManagedPlugin item)
    {
        selectedInstalled = item;
        selected = item.Manifest;
        readme = null;
        pluginSettings = null;
        if (preview)
            Destroy(preview);
        preview = null;
        ++selectionVersion;
        if (selected != null)
        {
            string localReadme = item.Path + (LegacyLocalizer.IsRussianLanguage ? ".readme-ru.md" : ".readme-en.md");
            if (!File.Exists(localReadme))
                localReadme = item.Path + ".readme-en.md";
            if (File.Exists(localReadme) && new FileInfo(localReadme).Length <= 1048576)
            {
                readme = LegacyMarkdown.Parse(File.ReadAllText(localReadme));
                string image = item.Path + ".preview.png";
                if (File.Exists(image) && new FileInfo(image).Length <= 8388608)
                {
                    preview = new Texture2D(2, 2);
                    if (!preview.LoadImage(File.ReadAllBytes(image)))
                    {
                        Destroy(preview);
                        preview = null;
                    }
                }
            }
            else
                Run(() => Description(repository ?? new PluginRepository(), selectionVersion));
        }
    }

    void Enqueue(PluginOperation operation)
    {
        queue.Add(operation);
        string name = operation.Manifest?.Name ?? operation.Installed?.Name ?? operation.Guid;
        if (name.Length > 200)
            name = name.Substring(0, 200);
        string action = operation.Kind == "install" ? (operation.Installed == null ? L("Install", "Установка") : L("Update", "Обновление")) : operation.Kind == "remove" ? L("Remove", "Удаление") : operation.Kind == "enable" || operation.Kind == "apiEnable" ? L("Enable", "Включение") : L("Disable", "Отключение");
        status = L("Added to queue: ", "Добавлено в очередь: ") + name + " — " + action;
        LegacyAlerts.Hint(status, 3f);
    }

    void AddInstall(LegacyPluginManifestInfo manifest)
    {
        manifest.Validate();
        if (string.IsNullOrWhiteSpace(manifest.Download(Platform, (repository ?? new PluginRepository()).Alternate)))
            throw new IOException("No package for this platform/source.");
        var repo = repository ?? new PluginRepository();
        Enqueue(new PluginOperation { Kind = "install", Guid = manifest.Guid, Manifest = manifest, Installed = installed.FirstOrDefault(x => x.Guid == manifest.Guid), RepositoryRoot = repo.Root, Alternate = repo.Alternate, Local = repo.Local });
    }

    string ToggleCaption(ManagedPlugin item)
    {
        bool off = item.Disabled;
        try
        {
            if (!PluginManagerSettings.Force)
            {
                var state = LegacyPlugins.GetStatus(item.Guid);
                off |= state.SupportsActivation && !state.IsEnabled;
            }
        }
        catch
        {
        }

        return off ? L("Enable", "Включить") : L("Disable", "Отключить");
    }

    async Task Toggle(ManagedPlugin item)
    {
        if (item.Protected)
            return;
        if (!PluginManagerSettings.Force && !item.Disabled)
        {
            var state = LegacyPlugins.GetStatus(item.Guid);
            if (state.SupportsActivation)
            {
                if (state.RequiresRestart)
                {
                    Enqueue(new PluginOperation { Kind = state.IsEnabled ? "apiDisable" : "apiEnable", Guid = item.Guid, Installed = item });
                    return;
                }

                await LegacyPlugins.SetEnabledAsync(item.Guid, !state.IsEnabled);
                return;
            }
        }

        Enqueue(new PluginOperation { Kind = item.Disabled ? "enable" : "disable", Guid = item.Guid, Installed = item });
    }

    Task ForceDisable(ManagedPlugin item)
    {
        Enqueue(new PluginOperation { Kind = "disable", Guid = item.Guid, Installed = item });
        return Task.CompletedTask;
    }

    async Task Remove(ManagedPlugin item)
    {
        if (await LegacyDialogs.ShowAsync(new LegacyDialogOptions { Title = "Remove plugin", TitleRu = "Удалить плагин", Message = "Queue removal of " + item.Name + "?", MessageRu = "Добавить удаление " + item.Name + " в очередь?", YesBtnType = LegacyDialogButtonType.Danger }))
            Enqueue(new PluginOperation { Kind = "remove", Guid = item.Guid, Installed = item });
    }

    async Task Apply()
    {
        if (queue.Items.Count == 0)
            return;
        if (!await LegacyDialogs.ShowAsync(new LegacyDialogOptions { Title = "Apply plugin queue", TitleRu = "Применить очередь", Message = "Prepare all downloads and restart the game to apply queued changes?", MessageRu = "Подготовить загрузки и перезапустить игру для применения очереди?", YesBtnType = LegacyDialogButtonType.Green }))
            return;
        foreach (var op in queue.Items.Where(x => x.Kind.StartsWith("api")))
        {
            LegacyPluginStatus state;
            if (LegacyPlugins.Resolve(op.Guid, out state) == null)
                throw new InvalidOperationException("Activation API unavailable: " + op.Guid);
        }

        transfers.Clear();
        while (queue.Items.Count > 0)
        {
            try
            {
                await queue.Prepare(Platform, ReportDownload);
                break;
            }
            catch (OperationCanceledException)
            {
                status = L("Download cancelled; preparing remaining items", "Загрузка отменена; подготовка оставшихся операций");
                transfers.Clear();
            }
        }

        if (queue.Items.Count == 0)
            return;
        try
        {
            foreach (var op in queue.Items.Where(x => x.Kind.StartsWith("api")))
            {
                LegacyPluginStatus state;
                var adapter = LegacyPlugins.Resolve(op.Guid, out state);
                if (adapter == null)
                    throw new InvalidOperationException("Activation API unavailable: " + op.Guid);
                if (op.Kind == "apiEnable")
                    adapter.Enable();
                else
                    adapter.Disable();
            }
        }
        catch
        {
            File.Delete(Path.Combine(PluginOperations.State, "apply.xml"));
            throw;
        }

        await LegacyGame.RestartAsync(false);
    }

    void Settings(Rect a)
    {
        float y = a.y;
        LegacyUI.Label(new Rect(a.x, y, 300, 28), L("Update repository database", "Обновлять базу плагинов"));
        startup.SelectedIndex = PluginManagerSettings.Startup ? 1 : 0;
        startup.Draw(new Rect(a.x + 310, y, Mathf.Max(160, a.width - 310), 28));
        y += 36;
        PluginManagerSettings.Notify = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Notify, L("Notify about updates", "Уведомлять об обновлениях"));
        y += 34;
        LegacyUI.Label(new Rect(a.x, y, 300, 28), L("Manager button location", "Расположение кнопки менеджера"));
        buttonPosition.SelectedIndex = PluginManagerSettings.Button;
        buttonPosition.Draw(new Rect(a.x + 310, y, Mathf.Max(160, a.width - 310), 28));
        y += 36;
        PluginManagerSettings.Force = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Force, L("Force physical disabling for all plugins", "Принудительно отключать все плагины"));
        y += 36;
        PluginManagerSettings.Custom = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Custom, L("Custom repository", "Использовать свой репозиторий"));
        y += 34;
        if (PluginManagerSettings.Custom)
        {
            LegacyUI.Label(new Rect(a.x, y, 100, 28), "GitHub");
            PluginManagerSettings.Github = LegacyUI.TextField(new Rect(a.x + 105, y, a.width - 110, 28), PluginManagerSettings.Github);
            y += 34;
            LegacyUI.Label(new Rect(a.x, y, 100, 28), "Codeberg");
            PluginManagerSettings.Codeberg = LegacyUI.TextField(new Rect(a.x + 105, y, a.width - 110, 28), PluginManagerSettings.Codeberg);
            y += 34;
            if (LegacyUI.Button(new Rect(a.x, y, 250, 28), L("Test selected repository", "Проверить выбранный репозиторий")))
                Run(() => Refresh(true));
            y += 34;
        }

#if DEBUG
        PluginManagerSettings.Local = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Local, "[DEBUG] Use local repository");
        y += 34;
        if (PluginManagerSettings.Local)
            PluginManagerSettings.LocalPath = LegacyUI.TextField(new Rect(a.x, y, a.width, 28), PluginManagerSettings.LocalPath);
#endif
    }
}
