using System.IO;
using UnityEngine;

internal static class LegacyHotkeys
{
    internal static string LastSelectedCarNameShop;
    internal static string LastSelectedCarNameApp;

    private static System.Collections.Generic.HashSet<string> pressed = new System.Collections.Generic.HashSet<string>();
    private static bool registered;
    internal static void Initialize()
    {
        registered=true;
        var owner=LegacyPluginApiHost.InternalContext;
        LegacyNativeUI.Register(owner,"weather",LegacyLocalizer.Text("Change weather\t", "Сменить погоду\t"),()=>pressed.Add("weather"),new[]{KeyCode.F5});
        LegacyNativeUI.Register(owner,"spawncar",LegacyLocalizer.Text("Spawn last car", "Вызвать автомобиль"),()=>pressed.Add("spawncar"),new[]{KeyCode.F6});
        LegacyNativeUI.Register(owner,"hud",LegacyLocalizer.Text("Toggle HUD\t", "Переключить HUD\t"),()=>pressed.Add("hud"),new[]{KeyCode.F1});
        LegacyNativeUI.Register(owner,"disconnect",LegacyLocalizer.Text("Disconnect\t", "Откл. от сервера\t"),()=>pressed.Add("disconnect"),new[]{KeyCode.F12});
    }
    internal static void Update()
    {
        if (!Application.isPlaying)
        {
            return;
        }
        if (!registered)
        {
            if (Input.GetKeyDown(KeyCode.F1)) pressed.Add("hud");
            if (Input.GetKeyDown(KeyCode.F5)) pressed.Add("weather");
            if (Input.GetKeyDown(KeyCode.F6)) pressed.Add("spawncar");
            if (Input.GetKeyDown(KeyCode.F12)) pressed.Add("disconnect");
        }

        if (pressed.Remove("weather"))
        {
            LegacyHelpers.SafeInvoke(typeof(WeatherManager), "DoRandom");
        }

        if (pressed.Remove("spawncar") &&
           (!string.IsNullOrEmpty(LastSelectedCarNameApp) || !string.IsNullOrEmpty(LastSelectedCarNameShop)) &&
           LegacyHelpers.IsGameplayRunning)
            {
                int F6SpawnMode = PlayerPrefs.GetInt("BigCityLegacy.F6_SpawnMode");

                if (F6SpawnMode == 1)
                {
                    CarShop_Item.CreateDeliveryCar(LastSelectedCarNameShop, false);
                }
                else
                {
                    App_DeliveryCar.CreateDeliveryCar(LastSelectedCarNameApp, false);
                }
            }

        if (pressed.Remove("hud") && LegacyHelpers.IsGameplayRunning)
        {
            LegacyHudToggle.Toggle();
        }


        if (NetManager.isOnlineClient && pressed.Remove("disconnect"))
        {
            AskBoxUI.Show(LegacyLocalizer.Text("Disconnect from server?", "Отключиться с сервера?"), delegate(AskBoxUI box)
            {
                if (box.isYes && NetManager.me)
                {
                    NetManager.me.StopHost();
                }
            });
        }
        pressed.Clear();
    }
}
