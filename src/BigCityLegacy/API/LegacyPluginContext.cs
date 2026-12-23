using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

namespace BigCityLegacy.Api
{
    public enum LegacyPluginFeatureLevel { ServerOnly, ClientOptional, ClientRequired, ClientOnly }

    /// <summary>Code declaration; independent of the BCL product version and repository manifest.</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class LegacyPluginApiAttribute : Attribute
    {
        public int ProtocolVersion { get; }
        public LegacyPluginFeatureLevel FeatureLevel { get; }
        public int ApiProtocolVersion { get; set; }
        // Optional constructor arguments are embedded in the caller's attribute
        // blob. A property initializer would silently adopt the *runtime* BCL
        // protocol when an old plugin is loaded by a future BCL build.
        public LegacyPluginApiAttribute(int protocolVersion, LegacyPluginFeatureLevel featureLevel, int apiProtocolVersion = LegacyPluginApi.ProtocolVersion)
        { ProtocolVersion = protocolVersion; FeatureLevel = featureLevel; ApiProtocolVersion = apiProtocolVersion; }
    }

    public sealed class LegacyPluginDescriptor
    {
        public string Guid { get; internal set; }
        public string Name { get; internal set; }
        public string Version { get; internal set; }
        public int ApiProtocolVersion { get; internal set; }
        public int ProtocolVersion { get; internal set; }
        public LegacyPluginFeatureLevel FeatureLevel { get; internal set; }
    }

    public interface ILegacySettingsService
    {
        ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = "");
        void Save();
    }
    public interface ILegacyPluginStorage
    {
        string DirectoryPath { get; }
        byte[] Read(string file);
        void Write(string file, byte[] bytes);
        bool Exists(string file);
        void Delete(string file);
    }
    public interface ILegacyUiService : ILegacyNativeUI
    {
        void Alert(string message, LegacyAlertDisplay display = LegacyAlertDisplay.Small, string title = "", float duration = 6f);
        Task<bool> DialogAsync(LegacyDialogOptions options);
        Task<bool> RestartAsync(bool confirm = true);
        LegacyPluginMenuRegistration RegisterMenu(string title, Action open = null, Action<LegacyPluginMenuContext> drawSettings = null);
    }
    public interface ILegacyPluginContext : IDisposable
    {
        LegacyPluginDescriptor Plugin { get; }
        ManualLogSource Logger { get; }
        ILegacySettingsService Settings { get; }
        ILegacyGameEvents Events { get; }
        ILegacyGameActions Game { get; }
        ILegacyNetworkService Network { get; }
        ILegacyPluginStorage Storage { get; }
        ILegacyUiService UI { get; }
        bool IsDisposed { get; }
        bool IsDedicatedServer { get; }
        Task InvokeAsync(Action action);
    }

    public static class LegacyPluginApi
    {
        public const int ProtocolVersion = 1;
        public const int TransportProtocolVersion = 1;
        /// <summary>Call once from Awake, on the Unity thread. Repeated calls return the same live context.</summary>
        public static ILegacyPluginContext CreateContext(BaseUnityPlugin plugin) => LegacyPluginApiHost.Create(plugin);
    }
}

internal sealed class LegacyPluginContext : BigCityLegacy.Api.ILegacyPluginContext,
    BigCityLegacy.Api.ILegacySettingsService, BigCityLegacy.Api.ILegacyPluginStorage, BigCityLegacy.Api.ILegacyUiService
{
    internal readonly BaseUnityPlugin Owner;
    internal readonly bool Internal;
    private readonly List<IDisposable> resources = new List<IDisposable>();
    public BigCityLegacy.Api.LegacyPluginDescriptor Plugin { get; }
    public ManualLogSource Logger { get; }
    public BigCityLegacy.Api.ILegacySettingsService Settings => this;
    public BigCityLegacy.Api.ILegacyGameEvents Events { get; }
    public BigCityLegacy.Api.ILegacyGameActions Game { get; }
    public BigCityLegacy.Api.ILegacyNetworkService Network { get; }
    public BigCityLegacy.Api.ILegacyPluginStorage Storage => this;
    public BigCityLegacy.Api.ILegacyUiService UI => this;
    public bool IsDisposed { get; private set; }
    public bool IsDedicatedServer { get { Check(); return LegacyCommandLine.HasServerArg(); } }
    public string DirectoryPath { get; }
    internal LegacyPluginContext(BaseUnityPlugin owner, BigCityLegacy.Api.LegacyPluginDescriptor descriptor, bool internalUse)
    {
        Owner = owner; Plugin = descriptor; Internal = internalUse;
        Logger = BepInEx.Logging.Logger.CreateLogSource("BCL API / " + descriptor.Guid);
        // Hex keeps GUIDs portable and prevents path traversal/case collisions.
        string id;
        using (var hash = System.Security.Cryptography.SHA256.Create())
            id = BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(descriptor.Guid.ToLowerInvariant()))).Replace("-", "").ToLowerInvariant();
        DirectoryPath = Path.Combine(BepInEx.Paths.GameRootPath, "BigCityLegacy", "plugin-data", id);
        Events = new LegacyGameEvents(this); Game = new LegacyGameActions(this); Network = new LegacyNetworkService(this);
    }
    internal void Check()
    {
        LegacyPluginApiHost.CheckThread();
        if (IsDisposed) throw new ObjectDisposedException(Plugin.Guid);
    }
    internal T Track<T>(T resource) where T : IDisposable { Check(); resources.Add(resource); return resource; }
    internal void Untrack(IDisposable resource) { resources.Remove(resource); }
    public void Dispose()
    {
        LegacyPluginApiHost.CheckThread();
        if (IsDisposed) return;
        IsDisposed = true;
        LegacyPluginTransport.CancelContext(this);
        LegacyPluginApiHost.CancelJobs(this);
        foreach (var resource in resources.ToArray()) try { resource.Dispose(); } catch (Exception ex) { Logger.LogError(ex); }
        resources.Clear(); BepInEx.Logging.Logger.Sources.Remove(Logger); Logger.Dispose();
        LegacyPluginApiHost.Remove(this);
    }
    public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = "")
    { Check(); return Owner.Config.Bind(section, key, defaultValue, description); }
    public void Save() { Check(); Owner.Config.Save(); }
    public Task InvokeAsync(Action action) => LegacyPluginApiHost.Invoke(this, action);
    private string FilePath(string file)
    {
        Check();
        if (string.IsNullOrWhiteSpace(file) || file.Length > 120 || file == "." || file == ".." ||
            file.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || file.Contains("/") || file.Contains("\\")) throw new ArgumentException("A single file name is required.");
        return Path.Combine(DirectoryPath, file);
    }
    public byte[] Read(string file) { var path = FilePath(file); if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new IOException("Storage file exceeds 16 MiB."); return File.ReadAllBytes(path); }
    public void Write(string file, byte[] bytes)
    {
        var path = FilePath(file); if (bytes == null || bytes.Length > 16 * 1024 * 1024) throw new ArgumentException("Storage limit is 16 MiB per file.");
        Directory.CreateDirectory(DirectoryPath); File.WriteAllBytes(path, bytes);
    }
    public bool Exists(string file) => File.Exists(FilePath(file));
    public void Delete(string file) { File.Delete(FilePath(file)); }
    public void Alert(string message, BigCityLegacy.Api.LegacyAlertDisplay display = BigCityLegacy.Api.LegacyAlertDisplay.Small, string title = "", float duration = 6f)
    { CheckClient(); BigCityLegacy.Api.LegacyAlerts.Show(message, display, title, duration); }
    public Task<bool> DialogAsync(BigCityLegacy.Api.LegacyDialogOptions options) { CheckClient(); return BigCityLegacy.Api.LegacyDialogs.ShowAsync(options); }
    public Task<bool> RestartAsync(bool confirm = true) { CheckClient(); return BigCityLegacy.Api.LegacyGame.RestartAsync(confirm); }
    public BigCityLegacy.Api.LegacyPluginMenuRegistration RegisterMenu(string title, Action open = null, Action<BigCityLegacy.Api.LegacyPluginMenuContext> drawSettings = null)
    {
        CheckClient(); var registration = Track(BigCityLegacy.Api.LegacyPluginMenus.Register(Plugin.Guid, title, open, drawSettings));
        registration.OnDisposed = () => Untrack(registration); return registration;
    }
    public string LanguageCode { get {Check();return LegacyLocalizer.CurrentLanguageCode;} }
    public System.Collections.Generic.IReadOnlyList<BigCityLegacy.Api.LegacyNetworkPeer> Clients { get {Check();return LegacyPluginApiHost.InternalContext.Network.Peers;} }
    public void Alert(BigCityLegacy.Api.LegacyAlertOptions options) { CheckClient();BigCityLegacy.Api.LegacyAlerts.Show(options); }
    public string Text(string en,string ru) { Check(); return LegacyLocalizer.Text(en,ru); }
    public IDisposable RegisterGameSetting(LegacySettingsMenuItem item) { CheckClient(); item.Id=Plugin.Guid+"."+item.Id; LegacySettingsMenuHelper.Register(item); return Track(new NativeUIRegistration(()=>LegacySettingsMenuHelper.Unregister(item.Id))); }
    public IDisposable RegisterHotkey(string id,string title,Action action,params KeyCode[] keys) { CheckClient(); return LegacyNativeUI.Register(this,id,title,action,keys); }
    public IDisposable RegisterLauncher(string title,Action open) { CheckClient(); LegacyNativeUI.EnsureMenu(this); var menu=BigCityLegacy.Api.LegacyPluginMenus.Entries[Plugin.Guid];menu.Title=title;menu.OpenMenu=open;return Track(new NativeUIRegistration(()=>menu.OpenMenu=null)); }
    public IDisposable RegisterSettings(Action<BigCityLegacy.Api.LegacyPluginMenuContext> draw) { CheckClient(); if(draw==null)throw new ArgumentNullException(nameof(draw));LegacyNativeUI.EnsureMenu(this);LegacyNativeUI.Settings[Plugin.Guid]=draw;return Track(new NativeUIRegistration(()=>LegacyNativeUI.Settings.Remove(Plugin.Guid))); }
    public bool Alert(BigCityLegacy.Api.LegacyNetworkPeer peer,BigCityLegacy.Api.LegacyAlertOptions options) { Check(); return LegacyNativeUINetwork.Alert(peer,options); }
    public Task<bool> DialogAsync(BigCityLegacy.Api.LegacyNetworkPeer peer,BigCityLegacy.Api.LegacyDialogOptions options,float timeoutSeconds=120) { Check(); return LegacyNativeUINetwork.Dialog(this,peer,options,timeoutSeconds); }
    private void CheckClient() { Check(); if (LegacyCommandLine.HasServerArg()) throw new InvalidOperationException("Client UI is unavailable on a dedicated server."); }
}
