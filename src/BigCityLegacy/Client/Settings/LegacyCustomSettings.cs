using System;
using UnityEngine;

internal static class LegacyCustomSettings
{
    private const string F6SpawnModeKey = "BigCityLegacy.F6_SpawnMode";

    internal static void Register() { LegacySettingsMenuHelper.RegisteringInternal=true;try { RegisterCore(); } finally {LegacySettingsMenuHelper.RegisteringInternal=false;} }
    private static void RegisterCore()
    {
        LegacySettingsMenuHelper.RegisterTextChoice("user.message_distance", "User",
            new LegacyLocalizedText("Message distance limit", "Ограничение дистанции сообщений"),
            LegacyTextChoiceSettingBinding.PlayerPrefsIndex("BCL.Chat.Distance", 2, new[] {
                new LegacyLocalizedText("Off", "Выкл"), new LegacyLocalizedText("250 m", "250м"),
                new LegacyLocalizedText("500 m", "500м"), new LegacyLocalizedText("1000 m", "1000м") }));
        LegacySettingsMenuHelper.RegisterToggle("user.vehicle_obstacles", "User",
            new LegacyLocalizedText("Check obstacles when entering vehicles", "Учет препятствий при посадке в авто"),
            LegacyBoolSettingBinding.PlayerPrefs("BCL.Vehicle.Obstacles", true));
        LegacySettingsMenuHelper.RegisterToggle("user.auto_join_events", "User",
            new LegacyLocalizedText("Automatically join events", "Автоматически участвовать в ивентах"),
            LegacyBoolSettingBinding.PlayerPrefs(EventAutoJoinPatches.PreferenceKey, true));
        if (!Application.isMobilePlatform)
        {
            LegacySettingsMenuHelper.RegisterTextChoice("user.minimap_visibility", "User",
                new LegacyLocalizedText("Show minimap", "Показать Мини Карту"),
                new LegacyTextChoiceSettingBinding
                {
                    GetIndex = () => LegacyMapLayoutPatches.VisibilityIndex,
                    SetIndex = LegacyMapLayoutPatches.SetVisibility,
                    LocalizedValues = new[]
                    {
                        new LegacyLocalizedText("Off", "Выкл"),
                        new LegacyLocalizedText("Right", "Справа"),
                        new LegacyLocalizedText("Left", "Слева")
                    }
                });
            LegacySettingsMenuHelper.HideStockItem("User", "ShowGui", LegacySettingsGroupMatchMode.NameEquals);

            LegacySettingsMenuHelper.RegisterTextChoice("render.display_mode", "Render",
                new LegacyLocalizedText("Fullscreen mode", "Полноэкранный режим"),
                new LegacyTextChoiceSettingBinding
                {
                    GetIndex = () => LegacyDisplayPatches.ModeIndex,
                    SetIndex = LegacyDisplayPatches.ChangeMode,
                    LocalizedValues = new[]
                    {
                        new LegacyLocalizedText("Windowed", "Окно"),
                        new LegacyLocalizedText("Borderless window", "Окно без рамок"),
                        new LegacyLocalizedText("Fullscreen", "Полный экран")
                    }
                }, sort: "top").BeforeStock = true;
            LegacySettingsMenuHelper.HideStockItem("Render", "FullScrean", LegacySettingsGroupMatchMode.NameEquals);
        }

        LegacySettingsMenuHelper.RegisterSlider("render.camera_fov", "Render",
            new LegacyLocalizedText("Camera FOV", "FOV камеры"),
            LegacyFloatSettingBinding.PlayerPrefs(LegacyDisplayPatches.FovKey, 0f, -20f, 35f, wholeNumbers: true),
            sort: "top").BeforeStock = true;

        LegacySettingsMenuHelper.RegisterTextChoice("user.minimap_size", "User",
            new LegacyLocalizedText("Minimap size", "Размер миникарты"),
            LegacyTextChoiceSettingBinding.PlayerPrefsIndex(LegacyMapLayoutPatches.SizeKey, 0, new[]
            {
                new LegacyLocalizedText("Normal", "Обычный"), new LegacyLocalizedText("Small (75%)", "Малый (75%)")
            }));

        LegacySettingsMenuHelper.RegisterToggle("render.ground_lod", "Render",
            new LegacyLocalizedText("Ground LOD", "Ground LOD"),
            LegacyBoolSettingBinding.PlayerPrefs(LegacyReflectionAndGroundPatches.GroundLodKey, true,
                onChanged: LegacyReflectionAndGroundPatches.ApplyGroundLod));

        LegacyMasterClient.EnsureStartupMode();
        LegacySettingsMenuHelper.RegisterTextChoice(
            id: "user.master_autoresolve",
            group: "User",
            position: new Vector2(0f, -312f),
            label: new LegacyLocalizedText("Resolve servers list on startup", "Получать список серверов при запуске"),
            binding: LegacyTextChoiceSettingBinding.PlayerPrefs(
                key: LegacyMasterClient.StartupModeKey,
                defaultIndex: 1,
                values: new[]
                {
                    new LegacyLocalizedText("No", "Нет"),
                    new LegacyLocalizedText("Official", "Официальный"),
                    new LegacyLocalizedText("Last", "Последний")
                }));

        if (!PlayerPrefs.HasKey(F6SpawnModeKey))
        {
            PlayerPrefs.SetInt(F6SpawnModeKey, 1);
            PlayerPrefs.Save();
        }

        LegacySettingsMenuHelper.RegisterTextChoice(
            id: "user.f6_spawnmode",
            group: "User",
            position: new Vector2(0f, -357f),
            label: new LegacyLocalizedText("F6 spawns last car selected:", "F6 создаёт последнюю машину:"),
            binding: LegacyTextChoiceSettingBinding.PlayerPrefs(
                key: F6SpawnModeKey,
                defaultIndex: 1,
                values: new[]
                {
                    new LegacyLocalizedText("In phone", "Из телефона"),
                    new LegacyLocalizedText("In garage", "Из гаража"),
                }));

        LegacySettingsMenuHelper.RegisterToggle(
            id: "user.remote_head_look",
            group: "User",
            position: new Vector2(0f, -445f),
            label: new LegacyLocalizedText("Character head movement", "Поворот головы персонажей"),
            binding: new LegacyBoolSettingBinding
            {
                Get = () => LegacyRemoteLook.Enabled,
                Set = value => LegacyRemoteLook.Enabled = value
            });

        LegacyShadowFix.EnsureDefault();
        LegacySettingsMenuHelper.RegisterToggle(
            id: "render.shadow_fix",
            group: "Render",
            position: new Vector2(0f, -612f),
            label: new LegacyLocalizedText("Character shadow", "Тень от персонажа"),
            binding: new LegacyBoolSettingBinding
            {
                Get = () => LegacyShadowFix.IsEnabled,
                Set = LegacyShadowFix.SetEnabled
            });
        LegacyWeatherLock.EnsureDefault();

        LegacySettingsMenuItem weatherLock = LegacySettingsMenuHelper.RegisterToggle(
            id: "todo.weather_lock",
            group: "TODO",
            position: Vector2.zero,
            label: new LegacyLocalizedText("Lock weather change", "Отключить смену погоды"),
            binding: new LegacyBoolSettingBinding
            {
                Get = () => LegacyWeatherLock.IsEnabled,
                Set = LegacyWeatherLock.SetEnabled,
                OnLocalizedText = new LegacyLocalizedText("On", "Да"),
                OffLocalizedText = new LegacyLocalizedText("Off", "Выкл")
            },
            sort: "top");
        //weatherLock.UseAnchoredPosition = false;

        LegacySettingsMenuItem profile = LegacySettingsMenuHelper.RegisterButton(
            id: "todo.player_profile",
            group: "TODO",
            position: Vector2.zero,
            label: new LegacyLocalizedText("Player profile", "Профиль игрока"),
            sort: "bottom",
            action: LegacyProfileWindow.Show);
        //profile.UseAnchoredPosition = false;

        LegacySettingsMenuItem about = LegacySettingsMenuHelper.RegisterButton(
            id: "user.about",
            group: "User",
            position: new Vector2(0f, -520f),
            label: new LegacyLocalizedText("About BigCityLegacy", "О BigCityLegacy"),
            action: LegacyAboutWindow.Show);

        about.OnCreated = PluginManagerMenuButtons.BindAbout;
        LegacySettingsMenuItem manager = LegacySettingsMenuHelper.RegisterButton(id: "user.plugin_manager", group: "User", position: new Vector2(0f,-565f),
            label: new LegacyLocalizedText("Plugin Manager", "Менеджер плагинов"), action: LegacyPluginManager.ShowFromSettings);
        manager.OnCreated = PluginManagerMenuButtons.BindSetting;

        LegacySettingsMenuHelper.OverrideStockItem("TODO", "BonusBoxesInRace", null, null, "middle");
        LegacySettingsMenuHelper.OverrideStockItem("TODO", "Remove Setting Saves", "half", null, "bottom");
        LegacySettingsMenuHelper.OverrideStockItem("TODO", "Remove All Game Saves", "half", null, "bottom");

        // Use HideStockItem ONLY AFTER registering custom elements.
        LegacySettingsMenuHelper.HideStockItem("User", "Restore Purchases");
        LegacySettingsMenuHelper.HideStockItem("User", "Change Button Poses");
    }
}
