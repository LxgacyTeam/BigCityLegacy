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
    string status = "";
    bool busy, visible, pendingSource;
    int tab, selectionVersion, category;
    LegacyUIDropdown emulatePlatform = new LegacyUIDropdown(new[] { "Native", "win", "linux", "macos" });
    float progress;
    LegacyPluginMenuRegistration pluginSettings;
    LegacyUIDropdown buttonPosition, cacheMode;
    LegacyPluginManifestCache manifestCache;
    Task manifestPreload;
    System.Threading.CancellationTokenSource preloadCancellation;
    string catalogRevision;
    bool loadingDetails;
    bool startupNotices = true, newAvailable, updatesAvailable;
    string seenCatalogKey;
    int escapeFrame = -1;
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
        ScanInventory();
        Run(() => Refresh(false));
    }

    void Awake()
    {
        buttonPosition = new LegacyUIDropdown(new[] { L("Main menu", "Главное меню"), L("Settings", "Настройки") });
        // Popup input is processed before Settings draws; persist selection immediately
        // so the next draw cannot replace the selected value with the old preference.
        cacheMode = new LegacyUIDropdown(new[] { L("Off", "Выкл"), L("Until game restart", "До перезапуска игры"), L("Persistent", "Постоянное") });
        cacheMode.SelectionChanged += mode =>
        {
            PluginManagerSettings.ManifestCache = mode;
            ConfigureManifestCache();
        };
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
        StopManifestPreload();
        manifestCache?.Dispose();
        CloseBackground();
        if (preview)
            Destroy(preview);
        LegacyApiCursor.Set(GetInstanceID(), false);
    }

    void SourceChanged()
    {
        StopManifestPreload();
        manifestCache?.Dispose();
        manifestCache = null;
        ++selectionVersion;
        loadingDetails = false;
        catalogRevision = null;
        catalog = null;
        updatesAvailable = newAvailable = false;
        repositoryUnavailable = false;
        repository = null;
        ClearDetails();
        pendingSource = busy;
        if (!busy)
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
        ScanInventory();
        if (catalog == null) await Refresh(false);
        if (generation != requirementGeneration || catalog == null || manifestCache == null) return;
        var candidates=new List<LegacyPluginCatalogEntry>();
        var packages=new List<LegacyPluginManifestInfo>();
        foreach(var rule in rules)
        {
            var entry=catalog.Plugins.FirstOrDefault(e=>string.Equals(e.Guid,rule.Guid,StringComparison.OrdinalIgnoreCase)&&e.Type=="plugin"&&rule.Matches(e.Version)&&Compatible(e.Platforms,e.MinimumBclVersion,e.ApiProtocolVersion));
            if(entry==null)continue;
            LegacyPluginManifestInfo manifest;
            try { manifest = await manifestCache.Get(entry); }
            catch (Exception ex) { Debug.LogWarning("[Plugin Manager] " + entry.Guid + ": " + ex.Message); continue; }
            if(manifest.Guid!=entry.Guid||manifest.Version!=entry.Version||manifest.Type!="plugin"||!rule.Matches(manifest.Version)||!Compatible(manifest.Platforms,manifest.MinimumBclVersion,manifest.ApiProtocolVersion))continue;
            if (string.IsNullOrWhiteSpace(manifest.Download(Platform, repository.Alternate))) continue;
            candidates.Add(entry);
            packages.Add(manifest);
        }
        if(generation!=requirementGeneration)return;
        if(packages.Count==0)
        {
            LegacyAlerts.ShowLocalized("The server requires plugins unavailable in the selected repository.","Серверу требуются плагины, недоступные в выбранном репозитории.");return;
        }
        string names=string.Join("\n",packages.Select(p=>p.Name+" ("+p.Version+")").ToArray());
        bool install=await LegacyDialogs.ShowAsync(new LegacyDialogOptions {Title="Server plugins",TitleRu="Плагины сервера",
            Message=server+" requires these plugins. Open them in Plugin Manager to install?\n\n"+names,
            MessageRu="Для сервера "+server+" требуются плагины. Открыть их в менеджере для установки?\n\n"+names,
            YesBtnText="Install",YesBtnTextRu="Установить",YesBtnType=LegacyDialogButtonType.Green});
        if(!install||generation!=requirementGeneration)return;
        var mainMenu = PluginManagerMenuButtons.FindRoot()?.Find("main_menu");
        fromMainMenu = mainMenu && mainMenu.gameObject.activeInHierarchy;
        Open();
        tab = 0;
        category = 1;
        FocusRepositoryEntry(candidates[0]);
        await Select(candidates[0]);
        if (generation == requirementGeneration) await AddInstall(packages);
    }

    void Open()
    {
        if (visible)
            return;
        queue = queue ?? new PluginOperations();
        ScanInventory();
        window.Visible = visible = true;
        RememberCatalog();
        pluginSettings = null;
        if (File.Exists(Path.Combine(PluginOperations.State, "error.txt")))
            status = File.ReadAllText(Path.Combine(PluginOperations.State, "error.txt"));
        HideNativeMenu();
        LegacyApiCursor.Set(GetInstanceID(), true);
        Run(async () => { if (Prepared) await OfferRestart(); if (catalog == null) await Refresh(false); });
    }

    void CloseBackground()
    {
        RestoreNativeMenu();
        if (settingsWindow != null)
            settingsWindow.Visible = false;
        if (helpWindow != null) helpWindow.Visible = false;
    }

    internal static bool HandleEscape()
    {
        var manager = instance;
        if (!manager) return false;
        if (manager.escapeFrame == Time.frameCount) return true;
        if (!manager.visible || !manager.window.Visible) return false;
        if (!Input.GetKeyDown(KeyCode.Escape)) return true;
        manager.escapeFrame = Time.frameCount;
        if (LegacyDialogUI.ModalVisible || LegacyAlertUI.ModalVisible || LegacyNativeUI.IsCapturing) return true;
        if (manager.helpWindow.Visible) manager.helpWindow.Visible = false;
        else if (manager.settingsWindow.Visible)
        {
            foreach (var dropdown in new[] { manager.buttonPosition, manager.emulatePlatform, manager.cacheMode })
            {
                if (!dropdown.IsOpen) continue;
                dropdown.IsOpen = false;
                return true;
            }
            manager.settingsWindow.Visible = false;
        }
        else
        {
            manager.window.Visible = false;
        }
        return true;
    }

    void Update()
    {
        if (visible && Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
        bool loading = Loading.me && Loading.me.isActiveAndEnabled;
        bool menuReady = MenuEsc.me && MenuEsc.me.gameObject.activeInHierarchy;
        if (!busy && serverRequirements != null && (!loading || menuReady) && !NetManager.isOnlineClient &&
            !LegacyDialogUI.ModalVisible && !LegacyAlertUI.ModalVisible)
        {
            var rules=serverRequirements;var server=requirementServer;int generation=requirementGeneration;
            serverRequirements=null;Run(()=>OfferInstall(rules,server,generation));
        }
        if (startupNotices && catalog != null && !visible && !loading && menuReady &&
            !LegacyDialogUI.ModalVisible && !LegacyAlertUI.ModalVisible)
        {
            startupNotices = false;
            if (updatesAvailable && PluginManagerSettings.NotifyUpdates)
                LegacyAlerts.ShowLocalized("Plugin updates are available. Open Plugin Manager.", "Доступны обновления плагинов. Откройте менеджер плагинов.", LegacyAlertDisplay.Hint);
            if (newAvailable && PluginManagerSettings.NotifyNew)
                LegacyAlerts.ShowLocalized("New plugins are available in Plugin Manager.", "В менеджере доступны новые плагины.", LegacyAlertDisplay.Hint);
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
            if (pendingSource)
            {
                pendingSource = false;
                Run(() => Refresh(false));
            }
        }
    }

    private bool repositoryUnavailable;

    async Task Refresh(bool force)
    {
        status = L("Loading repository…", "Загрузка базы плагинов…");
        PluginRepository repo;
        try { repo = new PluginRepository(); }
        catch
        {
            repositoryUnavailable = catalog == null;
            throw;
        }
        string cache = Path.Combine(PluginOperations.State, "catalog-" +
            Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes(repo.Root)))
                .Replace("/", "_").Replace("+", "-") + ".json");
        byte[] previous = File.Exists(cache) ? File.ReadAllBytes(cache) : null;
        if (force)
        {
            StopManifestPreload();
            manifestCache?.Dispose();
            manifestCache = null;
            LegacyPluginManifestCache.ClearDisk(repo);
            ClearDetails();
        }
        byte[] bytes;
        LegacyPluginCatalog data;
        try
        {
            bytes = await repo.Get("pluginsdb.json");
            data = JsonConvert.DeserializeObject<LegacyPluginCatalog>(Encoding.UTF8.GetString(bytes));
            ValidateCatalog(data);
            LegacyFileStorage.WriteTextAtomically(cache, Encoding.UTF8.GetString(bytes));
            status = L("Repository updated", "База обновлена");
            repositoryUnavailable = false;
        }
        catch
        {
            repositoryUnavailable = true;
            if (previous == null || force)
            {
                ConfigureManifestCache();
                throw;
            }
            bytes = previous;
            data = JsonConvert.DeserializeObject<LegacyPluginCatalog>(Encoding.UTF8.GetString(bytes));
            ValidateCatalog(data);
            status = L("Using cached repository", "Используется сохранённая база");
        }

        if (pendingSource) return;
        string revision = LegacyPluginManifestCache.Hash(bytes);
        bool changed = previous != null && LegacyPluginManifestCache.Hash(previous) != revision;
        if (changed)
        {
            StopManifestPreload();
            manifestCache?.Dispose();
            manifestCache = null;
            LegacyPluginManifestCache.ClearDisk(repo);
            ClearDetails();
        }

        data.Plugins.RemoveAll(x => string.Equals(x.Guid, BigCityLegacyPlugin.PluginGuid, StringComparison.OrdinalIgnoreCase));
        catalog = data;
        repository = repo;
        catalogRevision = revision;
        ConfigureManifestCache();
        UpdateCatalogNotices(repo, previous);
    }

    internal static bool ShowBadge
    {
        get
        {
#if DEBUG
            if (PluginManagerSettings.ForceBadge) return true;
#endif
            return instance && (instance.updatesAvailable && PluginManagerSettings.BadgeUpdates ||
                instance.newAvailable && PluginManagerSettings.BadgeNew);
        }
    }

    private void ScanInventory()
    {
        installed = PluginInventory.Scan().Where(item => !item.Protected).ToList();
        updatesAvailable = Updates().Any();
    }

    private void UpdateCatalogNotices(PluginRepository repo, byte[] previous)
    {
        seenCatalogKey = "BCL.PluginManager.Seen." + LegacyPluginManifestCache.Hash(Encoding.UTF8.GetBytes(repo.Root));
        var current = catalog.Plugins.Where(entry => entry.Type == "plugin").Select(entry => entry.Guid);
        var seen = PlayerPrefs.GetString(seenCatalogKey, "").Split('\n').ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!PlayerPrefs.HasKey(seenCatalogKey))
        {
            LegacyPluginCatalog old = null;
            try { if (previous != null) old = JsonConvert.DeserializeObject<LegacyPluginCatalog>(Encoding.UTF8.GetString(previous)); }
            catch (JsonException) { }
            seen = (old?.Plugins ?? catalog.Plugins).Select(entry => entry.Guid).ToHashSet(StringComparer.OrdinalIgnoreCase);
            SaveSeenCatalog(seen);
        }
        newAvailable = current.Any(guid => !seen.Contains(guid));
        updatesAvailable = Updates().Any();
        if (visible) RememberCatalog();
    }

    private void RememberCatalog()
    {
        if (catalog == null || seenCatalogKey == null || !newAvailable) return;
        var seen = PlayerPrefs.GetString(seenCatalogKey, "").Split('\n').ToHashSet(StringComparer.OrdinalIgnoreCase);
        seen.UnionWith(catalog.Plugins.Where(entry => entry.Type == "plugin").Select(entry => entry.Guid));
        SaveSeenCatalog(seen);
        newAvailable = false;
    }

    private void SaveSeenCatalog(IEnumerable<string> seen)
    {
        PlayerPrefs.SetString(seenCatalogKey, string.Join("\n", seen.Where(guid => guid.Length != 0)));
        PlayerPrefs.Save();
    }

    void ConfigureManifestCache()
    {
        if (repository == null || catalog == null) return;
        int mode = PluginManagerSettings.ManifestCache;
        if (manifestCache == null || manifestCache.Mode != mode || manifestCache.Revision != catalogRevision ||
            manifestCache.Repository.Root != repository.Root ||
            manifestCache.Repository.Local != repository.Local || manifestCache.Repository.Alternate != repository.Alternate)
        {
            StopManifestPreload();
            manifestCache?.Dispose();
            manifestCache = new LegacyPluginManifestCache(repository, catalogRevision, mode);
        }

        if (mode == 0 || !PluginManagerSettings.PreloadManifests)
        {
            StopManifestPreload();
            return;
        }
        if (manifestPreload != null) return;
        var cache = manifestCache;
        var entries = catalog.Plugins.ToArray();
        preloadCancellation = new System.Threading.CancellationTokenSource();
        var token = preloadCancellation.Token;
        manifestPreload = Task.Run(async () =>
        {
            foreach (var entry in entries)
            {
                if (token.IsCancellationRequested) break;
                try
                {
                    var manifest = await cache.Get(entry).ConfigureAwait(false);
                    if (token.IsCancellationRequested) break;
                    await Task.WhenAll(cache.GetAsset(manifest.Preview, LegacyPluginManifestCache.PreviewLimit),
                        cache.GetAsset(manifest.ReadmeRu, LegacyPluginManifestCache.ReadmeLimit),
                        cache.GetAsset(manifest.ReadmeEn, LegacyPluginManifestCache.ReadmeLimit)).ConfigureAwait(false);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex) { BigCityLegacyPlugin.Log?.LogDebug("Manifest preload " + entry.Guid + ": " + ex.Message); }
            }
        }, token);
    }

    void StopManifestPreload()
    {
        preloadCancellation?.Cancel();
        preloadCancellation?.Dispose();
        preloadCancellation = null;
        manifestPreload = null;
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
    void ClearDetails()
    {
        selected = null;
        selectedInstalled = null;
        readme = null;
        if (preview) Destroy(preview);
        preview = null;
    }

    async Task Select(LegacyPluginCatalogEntry entry, ManagedPlugin local = null)
    {
        int ticket = ++selectionVersion;
        ClearDetails();
        loadingDetails = true;
        sidebar = true;
        try
        {
            var cache = manifestCache;
            var manifest = await cache.Get(entry);
            if (ticket != selectionVersion) return;
            if (!await LoadDescription(cache.Repository, manifest, ticket, cache)) return;
            selected = manifest;
            selectedInstalled = local;
            status = "";
        }
        finally
        {
            if (ticket == selectionVersion) loadingDetails = false;
        }
    }

    private async Task<bool> LoadDescription(PluginRepository repo, LegacyPluginManifestInfo manifest, int ticket,
        LegacyPluginManifestCache cache = null)
    {
        bool russian = LegacyLocalizer.IsRussianLanguage;
        string path = russian ? manifest.ReadmeRu : manifest.ReadmeEn;
        if (string.IsNullOrWhiteSpace(path)) path = russian ? manifest.ReadmeEn : manifest.ReadmeRu;
        var textDownload = LoadDetail(repo, cache, path, LegacyPluginManifestCache.ReadmeLimit);
        var imageDownload = LoadDetail(repo, cache, manifest.Preview, LegacyPluginManifestCache.PreviewLimit);
        await Task.WhenAll(textDownload, imageDownload);
        if (ticket != selectionVersion) return false;

        var text = await textDownload;
        var image = await imageDownload;
        var description = text == null ? null : LegacyMarkdown.Parse(Encoding.UTF8.GetString(text));
        Texture2D texture = null;
        if (image != null)
        {
            texture = new Texture2D(2, 2);
            if (!texture.LoadImage(image) || texture.width > 8192 || texture.height > 8192)
            {
                Destroy(texture);
                texture = null;
            }
        }
        readme = description;
        preview = texture;
        return true;
    }

    private static async Task<byte[]> LoadDetail(PluginRepository repo, LegacyPluginManifestCache cache, string path, int limit)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try { return await (cache == null ? repo.Get(path, limit) : cache.GetAsset(path, limit)); }
        catch (Exception e)
        {
            BigCityLegacyPlugin.Log?.LogWarning("Plugin details " + path + ": " + e.Message);
            return null;
        }
    }

    void Local(ManagedPlugin item)
    {
        ++selectionVersion;
        loadingDetails = false;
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
        if (selected != null)
        {
            string localReadme = PluginManagerMetadata.Existing(item.Path,
                LegacyLocalizer.IsRussianLanguage ? ".readme-ru.md" : ".readme-en.md");
            if (!File.Exists(localReadme))
                localReadme = PluginManagerMetadata.Existing(item.Path, ".readme-en.md");
            if (!File.Exists(localReadme))
                localReadme = PluginManagerMetadata.Existing(item.Path, ".readme-ru.md");
            bool hasReadme = File.Exists(localReadme) && new FileInfo(localReadme).Length <= LegacyPluginManifestCache.ReadmeLimit;
            string image = PluginManagerMetadata.Existing(item.Path, PluginManagerMetadata.Preview);
            bool hasPreview = File.Exists(image) && new FileInfo(image).Length <= LegacyPluginManifestCache.PreviewLimit;
            if (hasReadme)
                readme = LegacyMarkdown.Parse(File.ReadAllText(localReadme));
            if (hasPreview)
            {
                preview = new Texture2D(2, 2);
                if (!preview.LoadImage(File.ReadAllBytes(image)))
                {
                    Destroy(preview);
                    preview = null;
                }
            }
            if (!hasReadme && !hasPreview && !busy)
            {
                var manifest = selected;
                int ticket = selectionVersion;
                loadingDetails = true;
                Run(async () =>
                {
                    try { await LoadDescription(repository ?? new PluginRepository(), manifest, ticket); }
                    finally { if (ticket == selectionVersion) loadingDetails = false; }
                });
            }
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

    async Task AddInstall(IEnumerable<LegacyPluginManifestInfo> manifests)
    {
        var repo = repository ?? new PluginRepository();
        var operations = new Dictionary<string, PluginOperation>(StringComparer.OrdinalIgnoreCase);
        var cancelled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var resolving = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var roots = manifests.ToDictionary(manifest => manifest.Guid, StringComparer.OrdinalIgnoreCase);
        bool Matches(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        async Task Visit(LegacyPluginManifestInfo manifest)
        {
            if (operations.ContainsKey(manifest.Guid)) return;
            if (!resolving.Add(manifest.Guid)) throw new IOException("Circular plugin dependency: " + manifest.Guid);
            manifest.Validate();
            if (!Compatible(manifest.Platforms, manifest.MinimumBclVersion, manifest.ApiProtocolVersion) ||
                string.IsNullOrWhiteSpace(manifest.Download(Platform, repo.Alternate)))
                throw new IOException("No compatible package for " + manifest.Guid + ".");

            foreach (string guid in manifest.Dependencies ?? Array.Empty<string>())
            {
                if (Matches(guid, BigCityLegacyPlugin.PluginGuid)) continue;
                if (roots.TryGetValue(guid, out var root)) { await Visit(root); continue; }
                if (operations.ContainsKey(guid)) continue;
                var existing = installed.FirstOrDefault(item => !item.IsVehicle && Matches(item.Guid, guid));
                var queued = queue.Items.FirstOrDefault(op => Matches(op.Guid, guid));
                if (queued?.Kind == "install") continue;
                if (existing != null)
                {
                    if (queued?.Kind == "remove" || queued?.Kind == "disable" || queued?.Kind == "apiDisable") cancelled.Add(guid);
                    if (existing.Disabled)
                        operations.Add(guid, new PluginOperation { Kind = "enable", Guid = existing.Guid, Installed = existing });
                    else
                    {
                        var activation = LegacyPlugins.GetStatus(existing.Guid);
                        if (activation.SupportsActivation && !activation.IsEnabled)
                            operations.Add(guid, new PluginOperation { Kind = "apiEnable", Guid = existing.Guid, Installed = existing });
                    }
                    continue;
                }
                var entry = catalog?.Plugins.FirstOrDefault(item => item.Type == "plugin" && Matches(item.Guid, guid));
                if (entry == null || manifestCache == null) throw new IOException("Missing plugin dependency: " + guid);
                await Visit(await manifestCache.Get(entry));
            }
            resolving.Remove(manifest.Guid);
            operations.Add(manifest.Guid, new PluginOperation { Kind = "install", Guid = manifest.Guid, Manifest = manifest,
                Installed = installed.FirstOrDefault(item => Matches(item.Guid, manifest.Guid)),
                RepositoryRoot = repo.Root, Alternate = repo.Alternate, Local = repo.Local });
        }
        foreach (var manifest in roots.Values) await Visit(manifest);
        if (pendingSource) throw new IOException("The repository changed. Select the package again.");
        queue.AddRange(operations.Values, cancelled);
        status = L("Queued packages: ", "Добавлено в очередь: ") + string.Join(", ", roots.Values.Select(manifest => manifest.Name));
        LegacyAlerts.Hint(status, 3f);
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
        if (queue.Items.Any(op => op.Kind == "install")) sidebar = true;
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
        LegacyUI.Title(new Rect(a.x, y, a.width, 28), L("General", "Общие"));
        y += 36;
        LegacyUI.Label(new Rect(a.x, y, 300, 28), L("Manifest cache", "Кэш манифестов"));
        cacheMode.SelectedIndex = PluginManagerSettings.ManifestCache;
        cacheMode.Draw(new Rect(a.x + 310, y, Mathf.Max(160, a.width - 310), 28));
        y += 36;
        using (LegacyUI.DisabledScope(PluginManagerSettings.ManifestCache == 0))
        {
            bool old = PluginManagerSettings.PreloadManifests;
            bool preload = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), old, L("Preload manifests", "Предзагружать манифесты"));
            if (preload != old)
            {
                PluginManagerSettings.PreloadManifests = preload;
                ConfigureManifestCache();
            }
        }
        y += 34;
        PluginManagerSettings.ShowIncompatible = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.ShowIncompatible, L("Show incompatible plugins", "Отображать несовместимые плагины"));
        y += 34;
        bool showApi = PluginManagerSettings.ShowApiDetails;
        bool nextShowApi = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), showApi, L("Show API details", "Показывать данные об API"));
        if (nextShowApi != showApi) PluginManagerSettings.ShowApiDetails = nextShowApi;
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
        LegacyUI.Separator(new Rect(a.x, y, a.xMax, 1));
        y += 6;
        LegacyUI.Title(new Rect(a.x, y, a.width, 28), L("Notifications", "Уведомления"));
        y += 34;
        bool notifyNew = PluginManagerSettings.NotifyNew;
        bool nextNotifyNew = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), notifyNew, L("Notify about new plugins on startup", "Уведомлять о новых плагинах при входе в игру"));
        if (nextNotifyNew != notifyNew) PluginManagerSettings.NotifyNew = nextNotifyNew;
        y += 34;
        PluginManagerSettings.NotifyUpdates = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.NotifyUpdates, L("Notify about updates on startup", "Уведомлять об обновлениях при входе в игру"));
        y += 34;
        PluginManagerSettings.BadgeUpdates = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.BadgeUpdates, L("Show badge for available updates", "Отображать бейдж при доступных обновлениях"));
        y += 34;
        PluginManagerSettings.BadgeNew = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.BadgeNew, L("Show badge for new plugins", "Отображать бейдж при доступных новинках"));
        y += 34;

#if DEBUG
        LegacyUI.Separator(new Rect(a.x, y, a.xMax, 1));
        y += 6;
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
        PluginManagerSettings.ForceBadge = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.ForceBadge, "Force show badge");
        y += 34;
        PluginManagerSettings.Local = LegacyUI.Toggle(new Rect(a.x, y, a.width, 28), PluginManagerSettings.Local, "Use local repository");
        y += 34;
        if (PluginManagerSettings.Local)
            PluginManagerSettings.LocalPath = LegacyUI.TextField(new Rect(a.x, y, a.width, 28), PluginManagerSettings.LocalPath);
#endif
    }
}
