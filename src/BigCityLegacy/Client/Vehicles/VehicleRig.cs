using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        [HarmonyPatch(typeof(CarControl), "LiveChanget")]
        private static class EngineEffectPositionPatch
        {
            private static void Postfix(CarControl __instance)
            {
                if (!IsCustom(__instance) || !__instance.tr_view) return;
                var particles = __instance.engine_particles;
                if (particles == null || !particles.obj) return;
                var data = CarData.me;
                bool burning = data && data.percent_15 && particles.fromObject == data.percent_15.gameObject;
                var marker = __instance.tr_view.Find(burning ? "Engine_Fire" : "Engine_Smoke");
                if (!marker) return;
                particles.obj.transform.SetPositionAndRotation(marker.position, marker.rotation);
            }
        }

        private static void BindNativeLights(CarControl car, CarControl stock)
        {
            if (!car.lights) return;
            var lamps = car.GetComponentsInChildren<CarLight>(true);
            var nativeSpots = stock.GetComponentsInChildren<Light>(true)
                .Where(light => light.type == LightType.Spot).ToArray();
            var defaultCookie = nativeSpots.FirstOrDefault(light => light.name == "LFront" && light.cookie)?.cookie
                ?? nativeSpots.FirstOrDefault(light => light.cookie)?.cookie;
            var halo = stock.GetComponentsInChildren<MeshRenderer>(true)
                .FirstOrDefault(renderer => renderer.name == "Oreol" && renderer.sharedMaterial);
            var haloMesh = halo ? halo.GetComponent<MeshFilter>()?.sharedMesh : null;
            car.lights.car = car;
            car.lights.lights = lamps;
            foreach (var lamp in lamps)
            {
                lamp.car = car;
                var spot = lamp.GetComponentInChildren<Light>(true);
                if (spot && spot.type == LightType.Spot)
                {
                    var native = nativeSpots.FirstOrDefault(light => light.name == spot.name)
                        ?? nativeSpots.FirstOrDefault(light => light.name == (lamp.IsBack ? "LBack" : "LFront"));
                    var cookie = native && native.cookie ? native.cookie : defaultCookie;
                    if (cookie && (!spot.cookie || spot.cookie.name == "CarLights" ||
                        spot.cookie.name.StartsWith("CarLights-resources-", System.StringComparison.Ordinal)))
                        spot.cookie = cookie;
                    if (native)
                    {
                        if (spot.cullingMask == 0) spot.cullingMask = native.cullingMask;
                    }
                    // CarLight toggles the whole object. A disabled Light component would
                    // otherwise stay dark even when the CarLight goes to On.
                    if (!spot.GetComponent<DistanceViewLight>()) spot.enabled = true;
                }

                // CarLight expects the halo renderer on its first child.
                var first = lamp.transform.childCount > 0 ? lamp.transform.GetChild(0) : null;
                if (!first || first.name != "Oreol" || !halo || !haloMesh) continue;
                var filter = first.GetComponent<MeshFilter>() ?? first.gameObject.AddComponent<MeshFilter>();
                if (!filter.sharedMesh) filter.sharedMesh = haloMesh;
                var renderer = first.GetComponent<MeshRenderer>() ?? first.gameObject.AddComponent<MeshRenderer>();
                if (!renderer.sharedMaterial || renderer.sharedMaterial.name == halo.sharedMaterial.name)
                    renderer.sharedMaterial = halo.sharedMaterial;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        [HarmonyPatch(typeof(SteeringWheel), "Awake")]
        private static class SteeringHandTargetsPatch
        {
            private static void Postfix(SteeringWheel __instance)
            {
                if (!__instance.data || !IsCustom(__instance.GetComponentInParent<CarControl>())) return;
                ApplyHand(__instance, __instance.data.ik_left, "IK_Hand_Left");
                ApplyHand(__instance, __instance.data.ik_right, "IK_Hand_Right");
            }

            private static void ApplyHand(SteeringWheel wheel, TargetIK target, string name)
            {
                var marker = wheel.transform.Find(name);
                if (!target || !marker) return;
                target.transform.SetPositionAndRotation(marker.position, marker.rotation);
                target.useRotation = true;
            }
        }
    }
}
