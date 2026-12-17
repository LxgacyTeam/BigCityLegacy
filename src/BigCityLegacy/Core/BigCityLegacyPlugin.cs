using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using BigCityLegacy.UI;

[BepInPlugin(PluginGuid, PluginName, VersionInfo.ModVersion)]
[BigCityLegacy.Api.LegacyPluginApi(1, BigCityLegacy.Api.LegacyPluginFeatureLevel.ClientOptional)]
public sealed class BigCityLegacyPlugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.bigcitylegacy.baseplugin";
    public const string PluginName = "BigCityLegacy";
    public const int OnlineProtocolVersion = 95;
    public const bool IsPrerelease = false;

    internal static ManualLogSource Log;
    internal static Harmony Harmony;
    internal static BigCityLegacyPlugin Instance;

    private bool _serverProcess;

    private void Awake()
    {
        Log = Logger;
        Instance = this;
        LegacyPluginApiHost.Initialize();
        LegacyUI.ScaleSettings.BaseScale = 1.1f;
        LegacyUI.ScaleSettings.MinScale = 0.8f;

        // Validate before patching or letting native server startup use its defaults.
        string[] rawArgs = LegacyCommandLine.GetRawProcessArgs();
        LegacyServerLog.Begin(rawArgs);
        try { LegacyServerLog.Configure(LegacyServerConfig.Apply(rawArgs)); }
        catch (System.Exception ex)
        {
            LegacyServerLog.Configure(rawArgs, startupFailed: true);
            Logger.LogError("Server configuration prevents startup: " + ex);
            enabled = false;
            UnityEngine.Application.Quit();
            return;
        }
        LegacyCompatibility.DetectFromRuntime();
        LegacyClientUI.ConfigureDiagnostics(Config, Logger);
        LegacyRaceCarRules.Configure(Config);

        Harmony = new Harmony(PluginGuid);
        try
        {
            LegacyMigrationEvents.Init();
            LegacyRepository.Init();

            if (LegacyCompatibility.IsFullMode)
            {
                LegacyCommandLine.UpdateFromArgs();
                LegacyOnlineProtocol.Apply();
                _serverProcess = LegacyCommandLine.HasServerArg();
                VehicleNetworkDiagnostics.Enabled = LegacyCommandLine.HasArg("-carNetworkDiagnostics");
                LegacyCsDiagnostics.Initialize();
                LegacyPluginApiHost.CreateInternal(this);
                LegacyNativeUINetwork.Initialize();

                if (_serverProcess)
                {
                    try { LegacyAdmissionConfig.Initialize(); }
                    catch (System.Exception ex)
                    {
                        Logger.LogError("Admission configuration prevents server startup: " + ex);
                        enabled = false; UnityEngine.Application.Quit(); return;
                    }
                }
                LegacyServerConsole.PrepareForServerMode();
                LegacyServerShutdown.Initialize();
                LegacyPerformanceMonitor.Ensure(gameObject);

                LegacyCarBundles.Plugin.Initialize(gameObject);

                // Do not instantiate/register client-only systems on a dedicated server.
                if (!_serverProcess)
                {
                    LegacyRuntimeStamp.Begin();
                    LegacyClientUI.Initialize(gameObject);
                    LegacyClientThread.Initialize();
                    gameObject.AddComponent<LegacyDialogUI>();
                    gameObject.AddComponent<LegacyAlertUI>();
                    LegacyRemoteLook.Configure(Config);
                    LegacyCustomSettings.Register();
                    LegacyDisplayPatches.Start();
                    LegacyPluginManager.Initialize(gameObject);
                    LegacyNativeUI.Initialize();
                    LegacyHotkeys.Initialize();
                    gameObject.AddComponent<LegacyNativeUIDraw>();
                    gameObject.AddComponent<PluginManagerMenuButtons>();
                    LegacyPublicMirror.Start(this);
                }
            }

            LegacyHelpers.ResetSubsStatus();
            LegacyPatchManager.PatchForCurrentMode(Harmony, Logger);
            LegacyUpdateChecker.StartIfNeeded(this);

            if (LegacyCompatibility.IsFullMode)
            {
                Logger.LogInfo(PluginName + " " + VersionInfo.ModVersionName + " loaded in full mode for game version " + LegacyCompatibility.CurrentGameVersion);
            }
            else
            {
                Logger.LogWarning(PluginName + " " + VersionInfo.ModVersionName + " loaded in compatibility mode for game version " + LegacyCompatibility.CurrentGameVersion + ". Only offline patches are enabled.");
            }
        }
        catch (System.Exception ex)
        {
            Logger.LogError(PluginName + " Harmony patching failed: " + ex);
        }
    }

    private void Update()
    {
        LegacyPluginApiHost.Tick();
        LegacyNativeUINetwork.Tick();
        LegacyPluginNetwork.Tick();
        LegacyRaceXmlNetwork.Tick();
        if (!_serverProcess) { LegacyWelcomeClient.Tick(); LegacyPlayerProperties.TickClient(); }
        LegacyCsDiagnostics.Tick();
        if (_serverProcess)
        {
            LegacyServerShutdown.Tick();
            LegacyChatEventQueue.Tick();
            LegacyServerDiagnostics.Tick();
            return;
        }

        LegacyNativeUI.Tick();
        LegacyBorderlessWindow.Tick();
        LegacyQuickMap.Tick();
        if (LegacyCompatibility.IsFullMode) LegacyGroundRecovery.Tick();
        LegacyHotkeys.Update();
        LegacyHudToggle.Tick();
        LegacyGarageVinylButton.Ensure();
        LegacyTypingIndicator.Ensure();
    }

    private void OnDestroy()
    {
        LegacyPluginApiHost.Shutdown();
        if (Harmony != null)
        {
            Harmony.UnpatchSelf();
            Harmony = null;
        }
        LegacyDisplayPatches.Stop();
        LegacyClientUI.Shutdown();
        LegacyServerLog.Shutdown();
        LegacyCsDiagnostics.Shutdown();
    }
}
