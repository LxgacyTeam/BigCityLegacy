using System;
using System.Collections.Generic;

namespace LegacyCarBundles
{
    // Shared by the editor exporter and the runtime loader. These names are reserved
    // for native PC 9.4 shaders; arbitrary Custom/... names are not reserved.
    internal static class VehicleShaderPolicy
    {
        internal const string SourceTag = "LegacyShaderSource";
        internal const string NativeTag = "LegacyNativeShader";
        internal const string BundledTag = "LegacyBundledShader";
        internal const string Native = "native";
        internal const string Bundled = "bundle";

        private static readonly HashSet<string> NativeNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "Custom/Car/Base", "Custom/Car/Base_Lod2", "Custom/Car/Base_Lod3",
            "Custom/Car/CarLight", "Custom/Car/Car_Light_Glass", "Custom/Car/CarLodShader",
            "Custom/Car/CarWheel", "Custom/Car/CarWheel_lod_100", "Custom/Car/CarWheel_lod_200",
            "Custom/Car/CarWindow", "Custom/Car/CarWindow_lod_100", "Custom/Car/CarWindow_lod_200",
            "Custom/Car/Paint", "Custom/Car/Detail", "Custom/Diffuse Spec", "Custom/Diffuse Bump Spec",
            "Custom/Diffuse Bump Spec Raughnes", "Custom/Diffuse_No_Specular", "Custom/Game/Projector/mMultiply",
            "Custom/Lods/Diffuse Bump Spec_lod2", "Custom/Lods/Diffuse Bump Spec_lod3", "Custom/Lods/Diffuse Bump Spec_lod4",
            "Custom/Lods/Diffuse Spec_lod2", "Custom/Lods/Diffuse Spec_lod4", "Custom/Lods/Diffuse_No_Specular_lod_100"
        };

        internal static bool IsNativeName(string name) => name != null && NativeNames.Contains(name);
    }
}
