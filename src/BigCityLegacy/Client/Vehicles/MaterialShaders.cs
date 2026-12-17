using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        private static void ValidateBundledShaders(Shader[] shaders, Material[] materials)
        {
            var nativeNames = materials.Where(material => material.GetTag(VehicleShaderPolicy.SourceTag, false, "") != VehicleShaderPolicy.Bundled)
                .Select(material => material.GetTag(VehicleShaderPolicy.NativeTag, false, ""))
                .Where(name => name.StartsWith("Custom/", StringComparison.Ordinal)).ToArray();
            var copies = shaders.Where(shader => shader &&
                (VehicleShaderPolicy.IsNativeName(shader.name) || nativeNames.Contains(shader.name))).Select(shader => shader.name).ToArray();
            if (copies.Length != 0)
                throw new InvalidDataException("The package contains native game shader copies: " + string.Join(", ", copies) +
                    ". Re-export with the current Toolkit: native authoring placeholders must not be bundled.");
        }

        private void RestoreMaterialShader(Material material, AssetBundle bundle, string usages)
        {
            bool hasGraphicsDevice = SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            string source = material.GetTag(VehicleShaderPolicy.SourceTag, false, "");
            if (source == VehicleShaderPolicy.Bundled)
            {
                string expected = material.GetTag(VehicleShaderPolicy.BundledTag, false, "");
                var shader = material.shader;
                Trace("Bundled shader reference: expected='" + expected + "'; actual=" + AssetLabel(shader) +
                    "; supported=" + (shader && shader.isSupported) + "; graphics=" + SystemInfo.graphicsDeviceType);
                if (string.IsNullOrEmpty(expected) || !shader || shader.name != expected || hasGraphicsDevice && !shader.isSupported)
                    throw new InvalidDataException("Bundled shader is missing or unsupported: '" + expected + "' for material '" + material.name +
                        "' (actual=" + AssetLabel(shader) + ", graphics=" + SystemInfo.graphicsDeviceType + "). Used by: " + usages +
                        ". Rebuild for the target platform/graphics API in Unity 2019.1.8f1 Built-in Render Pipeline.");
                if (VehicleShaderPolicy.IsNativeName(expected))
                    throw new InvalidDataException("Reserved native game shader cannot use bundle mode: " + expected);
                // Use the serialized reference, never Shader.Find: different vehicles can
                // carry shaders with the same name, and the base game need not include them.
                return;
            }
            if (!string.IsNullOrEmpty(source) && source != VehicleShaderPolicy.Native)
                throw new InvalidDataException("Unknown shader source '" + source + "' for material '" + material.name + "'. Used by: " + usages);

            // Bundles exported before shader-source metadata used native bindings for every material.
            string name = material.GetTag(VehicleShaderPolicy.NativeTag, false, "");
            if (string.IsNullOrEmpty(name))
                throw new InvalidDataException("Missing shader binding for material '" + material.name + "'. Re-export with the current Toolkit. Used by: " + usages);
            if (name == "Custom/Car/Detail") name = "Custom/Diffuse Spec";
            var native = Shader.Find(name);
            Trace("Native Shader.Find('" + name + "'): found=" + !!native + "; supported=" + (native && native.isSupported));
            if (!native || hasGraphicsDevice && !native.isSupported)
                throw new InvalidDataException("Native game shader is unavailable: '" + name + "' for material '" + material.name +
                    "' (found=" + !!native + ", supported=" + (native && native.isSupported) + "). Used by: " + usages +
                    ". Re-export with the current Toolkit to embed non-native shaders.");
            RestoreLampShader(material, native, bundle);
        }
    }
}
