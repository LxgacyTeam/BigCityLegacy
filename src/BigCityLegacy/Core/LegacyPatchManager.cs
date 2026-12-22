using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine.UI;

internal static class LegacyPatchManager
{
    private static Harmony _harmony;
    private static ManualLogSource _log;

    internal static void PatchForCurrentMode(Harmony harmony, ManualLogSource log)
    {
        _harmony = harmony;
        _log = log;

        if (LegacyCompatibility.IsCompatibilityMode)
        {
            PatchCompatibilityMode();
            return;
        }

        PatchFullMode();
    }

    private static void PatchFullMode()
    {
        PatchClass(typeof(GeneralPatches));
        PatchClass(typeof(MenuHotkeyPatches));
        PatchClass(typeof(OnlineProtocolPatches));
        PatchClass(typeof(PluginAdmissionPatches));
        PatchClass(typeof(PluginApiGamePatches));
        PatchClass(typeof(PluginApiWeaponPatches));
        PatchClass(typeof(ServerPolishPatches));
        PatchClass(typeof(TerrainShadowPatches));
        PatchClass(typeof(ExistingTerrainShadowPatches));
        PatchClass(typeof(PlayerHealthPatches));
        PatchClass(typeof(CarSaveIdentityPatches));
        PatchClass(typeof(SocialLinkRewardPatches));
        PatchClass(typeof(NetConnectAndControlPatches));
        PatchClass(typeof(NetUIPatches));
        if (!NetManagerTools.isCommandLineArgHaveServerStr())
        {
            PatchClass(typeof(RoadNavigationPatches));
            PatchClass(typeof(EventAutoJoinPatches));
        }
        PatchClass(typeof(ServerConfigPatches));
        PatchClass(typeof(NetworkPatches));
        PatchClass(typeof(CarXmlNetworkPatches));
        PatchClass(typeof(GazelVehiclePatches));
        PatchClass(typeof(ServerHeadlessOptimizationPatches));
        PatchClass(typeof(ServerPerformancePatches));
        PatchClass(typeof(ServerCarSleepPatches));
        PatchClass(typeof(ServerCarAudioPatches));
        //PatchClass(typeof(ServerCarPresentationPatches)); NEEDS TO REWORK
        PatchClass(typeof(ServerNetworkBufferPatches));
        PatchClass(typeof(ServerReliableSendPatches));
        PatchClass(typeof(RacePatches));
#if DEBUG
        if (DebugOnlyArgs.CarNetworkDiagnostics) PatchClass(typeof(VehicleNetworkDiagnostics));
#endif
        PatchClass(typeof(OnlineRacePatches));
        PatchClass(typeof(RaceNitroPatches));
        PatchClass(typeof(RaceRecoveryPatches));
        PatchClass(typeof(ParkourPatches));
        PatchClass(typeof(CsWorldPatches));
        PatchClass(typeof(WorldSpawnPatches));
        PatchClass(typeof(InputPatches));
        PatchClass(typeof(VinylPortCameraPatches));
        PatchClass(typeof(BigCityLegacy.Vinyls.VinylEditorRedrawPatch));
        PatchClass(typeof(BigCityLegacy.Vinyls.VinylEditorLayerOrderPatch));
        PatchClass(typeof(VehicleCameraSafetyPatches));
        PatchClass(typeof(VehicleCameraSetupRecoveryPatch));
        PatchClass(typeof(VehicleCameraPitchRecoveryPatch));
        PatchClass(typeof(GarageSuspensionPositionPatch));
        PatchClass(typeof(GarageSuspensionRefreshPatch));
        PatchClass(typeof(ReporterDebugButtonsPatch));
        PatchClass(typeof(CollisionWireframePostEffectsPatch));
        PatchClass(typeof(ChatEventsPatches));
        PatchClass(typeof(PlayerPropertiesPatches));
        PatchClass(typeof(LockedVehicleEntryPatches));
        PatchClass(typeof(ShadowFixPatches));
        PatchClass(typeof(RemoteLookPatches));
        PatchClass(typeof(SyncXmlValidationPatches));
        PatchClass(typeof(VehicleEntryObstacles));
        PatchClass(typeof(ReleaseGameplayPatches));
        PatchClass(typeof(LegacyMapLayoutPatches));
        PatchClass(typeof(LegacyDisplayPatches));
        PatchClass(typeof(LegacyReflectionAndGroundPatches));
        PatchClass(typeof(RearSeatAuthorityPatch));
        PatchClass(typeof(SettingsMenuPatches));
        PatchClass(typeof(ManagedSettingsScrollMetricsPatch));
        PatchClass(typeof(PluginManagerMenuActivationPatch));
        PatchClass(typeof(SuppressReporterGesturePatch));
        PatchClass(typeof(KillChatPatches));
        PatchClass(typeof(CsPatches));
        PatchClass(typeof(CsServerPosePatches));
        PatchClass(typeof(CsKillZonePatches));

        // Removed from compile
        // To use, move classes from "Unused" folder
        //PatchClass(typeof(RadialMenuPatches));
        //PatchClass(typeof(CombatRaceAiPatches));
        //PatchClass(typeof(CombatRacePatches));

#if DEBUG
        if (LegacyCsDiagnostics.Enabled)
        {
            PatchClass(typeof(CsDiagnosticsPatches));
            PatchClass(typeof(CsDiagnosticsLifecyclePatches));
            PatchClass(typeof(CsDiagnosticsDamageCalculationPatch));
            PatchClass(typeof(CsDiagnosticsImpactDeliveryPatch));
        }

        if (LegacyServerLog.DiagnosticsEnabled) PatchClass(typeof(ServerDiagnosticsPatches));
        #endif

        PatchClass(typeof(AsyncRequestString_Patch));
        PatchClass(typeof(ServerLoggingPatches));

    }

    private static void PatchCompatibilityMode()
    {
        // For older game builds, ONLY offline functionality remains.
        // Do not touch networking, master server, events config, direct connect UI, target FPS or debug overlay here.
        SafePrefix("AlwaysOnline.Start", "AlwaysOnline", "Start", typeof(GeneralPatches), "AlwaysOnline_Start");
        SafePostfix("FirstScene.OnGUI", "FirstScene", "OnGUI", typeof(GeneralPatches), "FirstScene_OnGUI_Postfix");
        SafeConstructorPostfix("LocalizationManager.ctor", "LocalizationManager", typeof(GeneralPatches), "LocalizationManager_Ctor_Postfix");
        SafePrefix("MenuEsc.RestorePurchases", "MenuEsc", "RestorePurchases", typeof(GeneralPatches), "MenuEsc_RestorePurchases");
        SafePrefix("MenuEsc.EditTouches", "MenuEsc", "EditTouches", typeof(GeneralPatches), "MenuEsc_EditTouches");
        SafePrefix("SteamManager.Awake", "SteamManager", "Awake", typeof(GeneralPatches), "SteamManager_Awake");
        SafePrefix("MenuShop.OnEnable", "MenuShop", "OnEnable", typeof(GeneralPatches), "MenuShop_OnEnable");
        SafePrefix("MenuShop.Update", "MenuShop", "Update", typeof(GeneralPatches), "MenuShop_Update");
        SafePostfix("App_DeliveryCar.Awake", "App_DeliveryCar", "Awake", typeof(GeneralPatches), "AppDeliveryCar_Awake_Postfix");
        SafePrefix("App_DeliveryCar.Delivery", "App_DeliveryCar", "Delivery", typeof(GeneralPatches), "AppDeliveryCar_Delivery_Prefix");
        SafePostfix("CarShop_Item.Awake", "CarShop_Item", "Awake", typeof(GeneralPatches), "CarShopItem_Awake_Postfix");
        SafePostfix("CarShop_Item.SetCar", "CarShop_Item", "SetCar", typeof(GeneralPatches), "CarShopItem_SetCar_Postfix");
        SafePrefix("CarShop_Item.Delivery", "CarShop_Item", "Delivery", typeof(GeneralPatches), "CarShopItem_Delivery_Prefix");
    }

    private static void PatchClass(Type patchClass)
    {
        try
        {
            _harmony.CreateClassProcessor(patchClass).Patch();
            _log.LogDebug("Patched " + patchClass.Name);
        }
        catch (Exception ex)
        {
            _log.LogError("Failed to patch " + patchClass.Name + ": " + ex);
        }
    }

    private static void SafePrefix(string label, string typeName, string methodName, Type patchClass, string patchMethodName)
    {
        SafePatch(label, typeName, methodName, null, patchClass, patchMethodName, prefix: true);
    }

    private static void SafePrefix(string label, string typeName, string methodName, Type[] parameters, Type patchClass, string patchMethodName)
    {
        SafePatch(label, typeName, methodName, parameters, patchClass, patchMethodName, prefix: true);
    }

    private static void SafePostfix(string label, string typeName, string methodName, Type patchClass, string patchMethodName)
    {
        SafePatch(label, typeName, methodName, null, patchClass, patchMethodName, prefix: false);
    }

    private static void SafeConstructorPostfix(string label, string typeName, Type patchClass, string patchMethodName)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                LogSkipped(label, "target type not found");
                return;
            }
            ConstructorInfo ctor = AccessTools.Constructor(targetType, Type.EmptyTypes);
            if (ctor == null)
            {
                LogSkipped(label, "constructor not found");
                return;
            }
            Patch(ctor, patchClass, patchMethodName, prefix: false, label);
        }
        catch (Exception ex)
        {
            LogSkipped(label, ex.Message);
        }
    }

    private static void SafeGetterPrefix(string label, string typeName, string propertyName, Type patchClass, string patchMethodName)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                LogSkipped(label, "target type not found");
                return;
            }
            MethodInfo getter = AccessTools.PropertyGetter(targetType, propertyName);
            if (getter == null)
            {
                getter = AccessTools.Method(targetType, "get_" + propertyName);
            }
            if (getter == null)
            {
                LogSkipped(label, "getter not found");
                return;
            }
            Patch(getter, patchClass, patchMethodName, prefix: true, label);
        }
        catch (Exception ex)
        {
            LogSkipped(label, ex.Message);
        }
    }

    private static void SafePatch(string label, string typeName, string methodName, Type[] parameters, Type patchClass, string patchMethodName, bool prefix)
    {
        try
        {
            Type targetType = FindType(typeName);
            if (targetType == null)
            {
                LogSkipped(label, "target type not found");
                return;
            }

            MethodInfo target = parameters == null
                ? AccessTools.DeclaredMethod(targetType, methodName)
                : AccessTools.DeclaredMethod(targetType, methodName, parameters);

            if (target == null)
            {
                LogSkipped(label, "target method not found");
                return;
            }

            Patch(target, patchClass, patchMethodName, prefix, label);
        }
        catch (Exception ex)
        {
            LogSkipped(label, ex.Message);
        }
    }

    private static void Patch(MethodBase target, Type patchClass, string patchMethodName, bool prefix, string label)
    {
        MethodInfo patch = AccessTools.DeclaredMethod(patchClass, patchMethodName);
        if (patch == null)
        {
            LogSkipped(label, "patch method not found: " + patchMethodName);
            return;
        }

        HarmonyMethod harmonyMethod = new HarmonyMethod(patch);
        if (prefix)
        {
            _harmony.Patch(target, prefix: harmonyMethod);
        }
        else
        {
            _harmony.Patch(target, postfix: harmonyMethod);
        }
        _log.LogDebug("Patched " + label);
    }

    private static Type FindType(params string[] names)
    {
        for (int i = 0; i < names.Length; i++)
        {
            Type type = AccessTools.TypeByName(names[i]);
            if (type != null)
            {
                return type;
            }
        }

        // Support both reflection and C# nested type separators for older decompiler output.
        List<string> variants = new List<string>();
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i].IndexOf('+') >= 0)
            {
                variants.Add(names[i].Replace('+', '.'));
            }
            if (names[i].IndexOf('.') >= 0)
            {
                variants.Add(names[i].Replace('.', '+'));
            }
        }
        for (int i = 0; i < variants.Count; i++)
        {
            Type type = AccessTools.TypeByName(variants[i]);
            if (type != null)
            {
                return type;
            }
        }
        return null;
    }

    private static void LogSkipped(string label, string reason)
    {
        if (_log != null)
        {
            _log.LogDebug("Skipped optional patch " + label + ": " + reason);
        }
    }
}
