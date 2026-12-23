using System.Diagnostics;
using BigCityLegacy.Api;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        [HarmonyPatch(typeof(CarMaterial), nameof(CarMaterial.CheckSharedMats))]
        private static class VehicleMaterialBinding
        {
            private static bool Prefix(CarMaterial __instance, MeshRenderer mr, ref Material[] __result)
            {
                var car = __instance.car;
                if (!mr || !IsCustom(car)) return true;

                int trace = VehicleTimings.RecordRuntime ? VehicleTimings.NewTrace() : 0;
                long started = trace == 0 ? 0 : Stopwatch.GetTimestamp();
                var materials = mr.sharedMaterials;
                Record(car, mr, "Read materials", started, trace);
                var part = mr.GetComponent<CarMaterialPart>();
                bool changed = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (!source) continue;
                    Material replacement = null;
                    if (part && part.mat != null && part.mat.mat == source && __instance.parts != null &&
                        System.Array.IndexOf(__instance.parts, part) >= 0)
                        replacement = part.mat.usedMatreial;
                    else if (__instance.body.mat == source) replacement = __instance.body.usedMatreial;
                    else if (__instance.wheel.mat == source) replacement = __instance.wheel.usedMatreial;
                    if (!replacement || replacement == source) continue;
                    materials[i] = replacement;
                    changed = true;
                }

                // Setting even the same slots can make Unity create renderer/material
                // state synchronously the first time this renderer is activated.
                if (changed)
                {
                    started = trace == 0 ? 0 : Stopwatch.GetTimestamp();
                    mr.sharedMaterials = materials;
                    Record(car, mr, "Assign changed material slots", started, trace);
                }
                __result = materials;
                return false;
            }

            private static void Record(CarControl car, MeshRenderer renderer, string stage, long started, int trace)
            {
                if (trace != 0) VehicleTimings.Record(car.prefabName, stage + " · " + renderer.name,
                    Time.frameCount, started, car.GetInstanceID(), 0, trace);
            }
        }

        [HarmonyPatch(typeof(CarDamageMesh), "InitSharedMaterials")]
        private static class StreamedDamageMaterials
        {
            private static bool Prefix(CarDamageMesh __instance)
            {
                var loader = __instance.GetComponent<MeshLoadFromResources>();
                if (!loader || loader.linkResource || string.IsNullOrEmpty(loader.mesh_guid) ||
                    loader.mats_guids == null || loader.mats_guids.Length == 0) return true;
                var car = __instance.GetComponentInParent<CarControl>();
                // The native mesh initializer assigns the final slots later. Reading the
                // authoring slots here forces Unity to resolve cold material dependencies
                // during Instantiate, before the loader can spread its work across frames.
                return !IsCustom(car);
            }
        }
    }
}
