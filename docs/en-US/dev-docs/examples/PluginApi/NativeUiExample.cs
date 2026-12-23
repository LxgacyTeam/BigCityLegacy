using System;
using BigCityLegacy.Api;
using BigCityLegacy.UI;
using UnityEngine;

namespace PluginApiExample
{
    public static class NativeUiExample
    {
        // Registrations belong to context and are removed by its Dispose().
        public static void Register(ILegacyPluginContext context, Action openMenu)
        {
            if (context.IsDedicatedServer) return;
            var showHints = context.Settings.Bind("UI", "Hints", true, "Show plugin hints");
            string title = context.UI.Text("Example UI", "Пример UI");
            context.UI.RegisterLauncher(title, openMenu);
            context.UI.RegisterHotkey("exampleMenu", title, openMenu, KeyCode.LeftShift, KeyCode.C);
            context.UI.RegisterSettings(gui => {
                showHints.Value = LegacyUI.Toggle(gui.Area, showHints.Value,
                    LegacyLocalizer.Get(new LegacyLocalizedText("Show hints", "Показывать подсказки")));
            });
        }
    }
}
