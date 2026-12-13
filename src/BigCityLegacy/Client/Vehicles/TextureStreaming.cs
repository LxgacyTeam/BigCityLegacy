using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        private ConfigEntry<int> textureBudget;
        private float reportedBudget;

        private void InitTextureStreaming()
        {
            textureBudget = Config.Bind("Graphics", "TextureStreamingBudgetMiB", 0,
                "Minimum memory for streamed world and character textures. 0 = automatic based on VRAM, -1 = stock game settings.");
            ApplyTextureStreaming();
        }

        private void ApplyTextureStreaming()
        {
            if (Application.isBatchMode || !QualitySettings.streamingMipmapsActive) return;
            int minimum = textureBudget.Value;
            int vram = SystemInfo.graphicsMemorySize;
            if (minimum == 0)
            {
                if (vram < 2048) return;
                minimum = Math.Min(2048, vram / 4);
            }
            float previous = QualitySettings.streamingMipmapsMemoryBudget;
            if (minimum <= previous) return;

            QualitySettings.streamingMipmapsMemoryBudget = minimum;
            if (reportedBudget == minimum) return;
            reportedBudget = minimum;
            Logger.LogInfo($"Texture streaming memory budget: {previous:0} -> {minimum} MiB ({vram} MiB VRAM).");
        }

        [HarmonyPatch(typeof(SettingsQuality), "UpdateTextureStreamingQuality")]
        private static class TextureBudgetPatch
        {
            private static void Postfix() => instance.ApplyTextureStreaming();
        }
    }
}
