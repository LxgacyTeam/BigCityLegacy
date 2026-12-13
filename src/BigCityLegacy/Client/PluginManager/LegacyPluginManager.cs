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
    int tab, selectionVersion, category;
    LegacyUIDropdown emulatePlatform = new LegacyUIDropdown(new[] { "Native", "win", "linux", "macos" });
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
        emulatePlatform.SelectionChanged += i => PluginManagerSettings.EmulatePlatform = i == 0 ? "" : new[]
        {
            "",
            "win",
            "linux",
            "macos"
        }[i];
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
        repositoryUnavailable = false;
        repository = null;
        selected = null;
        pendingSource = busy;
        if (visible && !busy)
            Run(() => Refresh(false));
    }

    private static List<LegacyPluginPolicy.Rule> serverRequirements;
    private static string requirementServer;
    private static int requirementGeneration;
    internal static void CancelServerRequirements() {serverRequirements=null;requirementGeneration++;}
    internal static void OfferServerRequirements(List<LegacyPluginPolicy.Rule> rules,string server)
    {
        if(rules==null||rules.Count<1||rules.Count>32)return;
        if(!instance)Initialize(BigCityLegacyPlugin.Instance.gameObject);
        serverRequirements=rules;requirementServer=server;
    }
    private async Task OfferInstall(List<LegacyPluginPolicy.Rule> rules,string server,int generation)
    {
        if (Prepared) { await OfferRestart(); return; }
        await Refresh(true);
        if(generation!=requirementGeneration)return;
        var packages=new List<LegacyPluginManifestInfo>();
        foreach(var rule in rules)
        {
            var entry=catalog.Plugins.FirstOrDefault(e=>string.Equals(e.Guid,rule.Guid,StringComparison.OrdinalIgnoreCase)&&e.Type=="plugin"&&rule.Matches(e.Version)&&Compatible(e.Platforms,e.MinimumBclVersion,e.ApiProtocolVersion));
            if(entry==null)continue;
            var manifest=await repository.Json<LegacyPluginManifestInfo>(entry.Manifest);manifest.Validate();
            if(manifest.Guid!=entry.Guid||manifest.Version!=entry.Version||manifest.Type!="plugin"||!rule.Matches(manifest.Version)||!Compatible(manifest.Platforms,manifest.MinimumBclVersion,manifest.ApiProtocolVersion))continue;
            packages.Add(manifest);
        }
        if(generation!=requirementGeneration)return;
        if(packages.Count==0)
        {
            LegacyAlerts.ShowLocalized("The server requires plugins unavailable in the selected repository.","Серверу требуются плагины, недоступные в выбранном репозитории.");return;
        }
        string names=string.Join("\n",packages.Select(p=>p.Name+" ("+p.Version+")").ToArray());
        bool install=await LegacyDialogs.ShowAsync(new LegacyDialogOptions {Title="Server plugins",TitleRu="Плагины сервера",
            Message=server+" requires these plugins. Add them to the installation queue?\n\n"+names,
            MessageRu="Для сервера "+server+" требуются плагины. Добавить их в очередь установки?\n\n"+names,
            YesBtnText="Install",YesBtnTextRu="Установить",YesBtnType=LegacyDialogButtonType.Green});
        if(!install||generation!=requirementGeneration)return;
        Open();foreach(var manifest in packages)AddInstall(manifest);tab=4;
    }

    void Open()
    {
        if (visible)
            return;
        queue = queue ?? new PluginOperations();
        installed = PluginInventory.Scan().Where(i => !i.Protected).ToList();
        window.Visible = visible = true;
        pluginSettings = null;
        if (File.Exists(Path.Combine(PluginOperations.State, "error.txt")))
            status = File.ReadAllText(Path.Combine(PluginOperations.State, "error.txt"));
        HideNativeMenu();
        LegacyApiCursor.Set(GetInstanceID(), true);
        Run(async () => { if (Prepared) await OfferRestart(); await Refresh(false); });
    }

    void CloseBackground()
    {
        RestoreNativeMenu();
        if (settingsWindow != null)
            settingsWindow.Visible = false;
    }

    void Update()
    {
        if(!busy && serverRequirements!=null)
        {
            var rules=serverRequirements;var server=requirementServer;int generation=requirementGeneration;
            serverRequirements=null;Run(()=>OfferInstall(rules,server,generation));
        }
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

    private bool repositoryUnavailable;

    async Task Refresh(bool force)
    {
        PluginRepository repo;
        try { repo = new PluginRepository(); }
        catch
        {
            repositoryUnavailable = catalog == null;
            throw;
        }
        if (!force && catalog != null && sessionRoot == repo.Root)
            return;
        string cache = Path.Combine(PluginOperations.State, "catalog-" + Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(repo.Root))).Replace("/", "_").Replace("+", "-") + ".json");
        try
        {
            var data = await repo.Json<LegacyPluginCatalog>("pluginsdb.json");
            ValidateCatalog(data);
            data.Plugins.RemoveAll(x => string.Equals(x.Guid, BigCityLegacyPlugin.PluginGuid, StringComparison.OrdinalIgnoreCase));
            catalog = data;
            LegacyFileStorage.WriteTextAtomically(cache, JsonConvert.SerializeObject(data));
            status = L("Repository updated", "База обновлена");
        }
        catch
        {
            if (catalog == null)
            {
                repositoryUnavailable = true;
                if (!File.Exists(cache)) throw;
                var data = JsonConvert.DeserializeObject<LegacyPluginCatalog>(File.ReadAllText(cache));
                ValidateCatalog(data);
                data.Plugins.RemoveAll(x => string.Equals(x.Guid, BigCityLegacyPlugin.PluginGuid, StringComparison.OrdinalIgnoreCase));
                catalog = data;
                status = L("Using cached repository", "Используется сохранённая база");
            }
            else
                throw;
        }

        repositoryUnavailable = false;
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
            if (x.Type != "plugin" && x.Type != "vehicle")
                throw new FormatException("Invalid package type");
            if (!string.IsNullOrWhiteSpace(x.MinimumBclVersion))
                LegacyPluginVersion.Parse(x.MinimumBclVersion);
            LegacyPluginVersion.Parse(x.Version);
            if (x.FeatureLevel != null && !Enum.GetNames(typeof(LegacyPluginFeatureLevel)).Contains(x.FeatureLevel) || x.ApiProtocolVersion.HasValue && x.ApiProtocolVersion < 1 || x.PluginProtocolVersion.HasValue && x.PluginProtocolVersion < 1)
                throw new FormatException("Invalid catalog API metadata.");
        }
    }

    IEnumerable<LegacyPluginCatalogEntry> Updates()
    {
        return (catalog?.Plugins ?? new List<LegacyPluginCatalogEntry>()).Where(x => Compatible(x.Platforms, x.MinimumBclVersion, x.ApiProtocolVersion) && installed.Any(i => !i.Disabled && i.Guid == x.Guid && Newer(x.Version, i.Version)));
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

    static string NativePlatform => Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor ? "win" : Application.platform == RuntimePlatform.OSXPlayer || Application.platform == RuntimePlatform.OSXEditor ? "macos" : "linux";

    static string Platform
    {
        get
        {
#if DEBUG
            if (PluginManagerSettings.EmulatePlatform != "")
                return PluginManagerSettings.EmulatePlatform;
#endif
            return NativePlatform;
        }
    }

    static string BclVersion
    {
        get
        {
#if DEBUG
            if (PluginManagerSettings.EmulateVersion != "")
                return PluginManagerSettings.EmulateVersion;
#endif
            return VersionInfo.ModVersion;
        }
    }

    static bool Compatible(string[] platforms, string minimum, int? apiProtocol = null)
    {
        try
        {
            return (!apiProtocol.HasValue || apiProtocol == LegacyPluginApi.ProtocolVersion) && platforms != null && (platforms.Contains("universal") || platforms.Contains(Platform)) && (string.IsNullOrWhiteSpace(minimum) || LegacyPluginVersion.Parse(BclVersion).CompareTo(LegacyPluginVersion.Parse(minimum)) >= 0);
        }
        catch
        {
            return false;
        }
    }

    IEnumerable<LegacyPluginCatalogEntry> CatalogRows() => (catalog?.Plugins ?? new List<LegacyPluginCatalogEntry>()).Where(x => (category == 0 || (category == 2) == (x.Type == "vehicle")) && (PluginManagerSettings.ShowIncompatible || Compatible(x.Platforms, x.MinimumBclVersion, x.ApiProtocolVersion)));
    async Task Select(LegacyPluginCatalogEntry entry, ManagedPlugin local = null)
    {
        int ticket = ++selectionVersion;
        var repo = repository ?? new PluginRepository();
        var manifest = await repo.Json<LegacyPluginManifestInfo>(entry.Manifest);
        manifest.Validate();
        if (manifest.Guid != entry.Guid || manifest.Version != entry.Version || manifest.Type != entry.Type || (manifest.MinimumBclVersion ?? "") != (entry.MinimumBclVersion ?? "") || manifest.FeatureLevel != entry.FeatureLevel || manifest.ApiProtocolVersion != entry.ApiProtocolVersion || manifest.PluginProtocolVersion != entry.PluginProtocolVersion)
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
        if (item.IsVehicle)
        {
            if (preview)
                Destroy(preview);
            preview = VehiclePackages.Preview(item);
            readme = VehiclePackages.Description(item);
            return;
        }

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
        string action = operation.Kind == "install" ? (operation.Installed == null ? L("Install", "Установка") : L("Update", "Обновление")) : operation.Kind == "remove" ? L("Remove", "Удаление") : operation.Kind == "enable" || operation.Kind == "apiEnable" || operation.Kind == "vehicleEnable" ? L("Enable", "Включение") : L("Disable", "Отключение");
        status = L("Added to queue: ", "Добавлено в очередь: ") + name + " — " + action;
        LegacyAlerts.Hint(status, 3f);
    }

    void AddInstall(LegacyPluginManifestInfo manifest)
    {
        manifest.Validate();
        if (!Compatible(manifest.Platforms, manifest.MinimumBclVersion, manifest.ApiProtocolVersion))
            throw new IOException("Package is incompatible");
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
        if (item.IsVehicle)
        {
            Enqueue(new PluginOperation { Kind = item.Disabled ? "vehicleEnable" : "vehicleDisable", Guid = item.Guid, Installed = item });
            return;
        }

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
        if (Prepared) { await OfferRestart(); return; }
        if (queue.Items.Count == 0) return;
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

        foreach (var op in queue.Items.Where(x => x.Kind == "vehicleEnable" || x.Kind == "vehicleDisable"))
            VehiclePackages.SetEnabled(op.Installed.Manifest.Prefab, op.Kind == "vehicleEnable");
        bool restart = queue.Items.Any(op => !op.Kind.StartsWith("api") || LegacyPlugins.GetStatus(op.Guid).RequiresRestart);
        if (!restart)
        {
            File.Delete(Path.Combine(PluginOperations.State, "apply.xml"));
            queue.ClearApplied();
            return;
        }
        if (LegacyHelpers.IsGameplayRunning)
            LegacyAlerts.Hint(L("Changes are ready. Restart the game to apply them.", "Изменения подготовлены. Перезапустите игру для их применения."));
        else await OfferRestart();
    }

    private static bool Prepared => File.Exists(Path.Combine(PluginOperations.State, "apply.xml"));
    private async Task OfferRestart()
    {
        if (!Prepared) return;
        bool now = await LegacyDialogs.ShowAsync(new LegacyDialogOptions {
            Title="Changes prepared", TitleRu="Изменения подготовлены",
            Message="Restart now to apply the prepared changes?", MessageRu="Перезапустить игру сейчас для применения изменений?",
            YesBtnText="Restart now", YesBtnTextRu="Перезапустить сейчас", NoBtnText="Later", NoBtnTextRu="Позже", YesBtnType=LegacyDialogButtonType.Green });
        if (now) await LegacyGame.RestartAsync(false);
    }

    void Settings(Rect a)
    {
        float y = a.y;
        LegacyUI.Label(new Rect(a.x, y, 300, 28), L("Update repository database", "Обновлять базу плагинов"));
        startup.SelectedIndex = PluginManagerSettings.Startup ? 1 : 0;
        startup.Draw(new Rect(a.x + 310, y, Mathf.Max(160, a.width - 310), 28));
        y += 36;
        PluginManagerSettings.ShowIncompatible = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.ShowIncompatible, L("Show incompatible plugins", "Отображать несовместимые плагины"));
        y += 34;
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
        LegacyUI.Separator(new Rect(a.x, y, a.xMax, 1));
        y += 4;
        LegacyUI.Title(new Rect(a.x, y, 230, 30), "Debug options");
        y += 34;
        LegacyUI.Label(new Rect(a.x, y, 230, 28), "Emulate platform");
        int pi = Array.IndexOf(new[] { "", "win", "linux", "macos" }, PluginManagerSettings.EmulatePlatform);
        emulatePlatform.SelectedIndex = Math.Max(0, pi);
        emulatePlatform.Draw(new Rect(a.x + 240, y, a.width - 240, 28));
        y += 34;
        LegacyUI.Label(new Rect(a.x, y, 230, 28), "Emulate BCL version");
        PluginManagerSettings.EmulateVersion = LegacyUI.TextField(new Rect(a.x + 240, y, a.width - 240, 28), PluginManagerSettings.EmulateVersion);
        y += 34;
        PluginManagerSettings.Local = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Local, "Use local repository");
        y += 34;
        if (PluginManagerSettings.Local)
            PluginManagerSettings.LocalPath = LegacyUI.TextField(new Rect(a.x, y, a.width, 28), PluginManagerSettings.LocalPath);
#endif
    }
}
