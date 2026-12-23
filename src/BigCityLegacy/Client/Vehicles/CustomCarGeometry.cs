using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        // Resolve just this assembly/type once, never enumerate every loaded type on spawn.
        private static readonly bool BclGarageSuspension = AppDomain.CurrentDomain.GetAssemblies()
            .Any(assembly => assembly.GetName().Name == "BigCityLegacy" && assembly.GetType("LegacyGarageSuspension", false) != null);

        private static bool IsCustom(CarControl car) =>
            car && !string.IsNullOrEmpty(car.prefabName) && instance.packages.ContainsKey(car.prefabName);

        [HarmonyPatch(typeof(EditCar_Preview), "UpPos")]
        private static class GarageHeightPatch
        {
            private static void Postfix(EditCar_Preview __instance)
            {
                var car = __instance.car;
                if (!IsCustom(car) || BclGarageSuspension) return;

                // UpPos uses the prefab's spawn offset. The tyre mesh after scaling and
                // suspension updates is the reference for the garage floor instead.
                float bottom = float.PositiveInfinity;
                foreach (var wheel in car.wheels)
                {
                    var filter = wheel.GetComponent<MeshFilter>();
                    if (!filter || !filter.sharedMesh) continue;
                    var bounds = filter.sharedMesh.bounds;
                    var matrix = wheel.transform.localToWorldMatrix;
                    float extent = Mathf.Abs(matrix.m10) * bounds.extents.x
                        + Mathf.Abs(matrix.m11) * bounds.extents.y
                        + Mathf.Abs(matrix.m12) * bounds.extents.z;
                    bottom = Mathf.Min(bottom, matrix.MultiplyPoint3x4(bounds.center).y - extent);
                }
                if (float.IsInfinity(bottom) || float.IsNaN(bottom)) return;

                float floor = EditCar_UI.me && MenuPodium.me
                    ? MenuPodium.me.transform.position.y : __instance.pos_garage.y;
                Vector3 position = car.body.position;
                position.y += floor - bottom;
                car.SetPosAndRot(position, car.body.rotation);
            }
        }

        private static void PrepareWindows(CarPackage package, CarControl stock)
        {
            var car = package.Car;
            var links = package.Links.Where(link => !string.IsNullOrEmpty(link.guid))
                .ToLookup(link => link.guid, StringComparer.Ordinal);
            var defaultGlassPhysics = stock.GetComponentsInChildren<WeaponeCollisionMesh>(true)
                .FirstOrDefault(hit => hit.GetComponent<CarWindow>() && hit.phMat)?.phMat;
            var windows = new List<CarWindow>();
            foreach (var renderer in car.GetComponentsInChildren<MeshRenderer>(true))
            {
                var loader = renderer.GetComponent<MeshLoadFromResources>();
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : null;
                var materials = renderer.sharedMaterials;
                if (loader)
                {
                    mesh = mesh ? mesh : links[loader.mesh_guid].Select(link => link.resource as Mesh).FirstOrDefault(value => value);
                    if (loader.mats_guids?.Length > 0)
                        materials = loader.mats_guids.Select(guid => links[guid]
                            .Select(link => link.resource as Material).FirstOrDefault(value => value)).ToArray();
                }
                if (!mesh || materials.Length == 0 || !materials.All(IsWindowMaterial)) continue;

                var window = renderer.GetComponent<CarWindow>() ?? renderer.gameObject.AddComponent<CarWindow>();
                window.car = car;
                window.aabb = new AABB(mesh.bounds);
                window.damageMesh = renderer.GetComponent<CarDamageMesh>() ?? renderer.gameObject.AddComponent<CarDamageMesh>();
                if (IsCabinPane(renderer.transform, car.tr_view))
                {
                    var visual = renderer.GetComponent<CustomWindowVisual>() ?? renderer.gameObject.AddComponent<CustomWindowVisual>();
                    visual.Bind(mesh);
                }
                if (!renderer.transform.IsChildOf(car.view_LOD2) && mesh.isReadable)
                {
                    var hit = renderer.GetComponent<WeaponeCollisionMesh>() ?? renderer.gameObject.AddComponent<WeaponeCollisionMesh>();
                    hit.mesh = mesh;
                    if (!hit.phMat) hit.phMat = defaultGlassPhysics;
                }
                windows.Add(window);
            }

            car.windows = (car.windows ?? Array.Empty<CarWindow>()).Where(window => window)
                .Concat(windows).Distinct().ToArray();
        }

        private static bool IsWindowMaterial(Material material) =>
            material && material.shader && material.shader.name.StartsWith("Custom/Car/CarWindow", StringComparison.Ordinal);

        private static bool IsCabinPane(Transform node, Transform view)
        {
            for (; node && node != view; node = node.parent)
            {
                if (node.GetComponent<CarLight>()) return false;
                string name = node.name.ToLowerInvariant();
                if (name.Contains("light") || name.Contains("ligth") || name.Contains("lamp") || name.Contains("mirror"))
                    return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(CarDamage), "Awake")]
        private static class WindowDamageRegistrationPatch
        {
            private static void Postfix(CarDamage __instance)
            {
                var car = __instance.car;
                if (!IsCustom(car)) return;
                foreach (var window in car.windows)
                {
                    if (!window || !window.GetComponent<WeaponeCollisionMesh>()) continue;
                    if (!__instance.points.Contains(window)) __instance.points.Add(window);
                }
            }
        }

        [HarmonyPatch(typeof(CarWindow), nameof(CarWindow.Damage), typeof(Vector3), typeof(Vector3),
            typeof(Vector3), typeof(float), typeof(CarDamageMeshs.CarDamageType))]
        private static class WindowDamageCoordinatesPatch
        {
            private static bool Prefix(CarWindow __instance, Vector3 wPos, ref Vector3 local_pos,
                CarDamageMeshs.CarDamageType type)
            {
                var car = __instance.car;
                if (!IsCustom(car)) return true;

                if (type == CarDamageMeshs.CarDamageType.cdt_Collision) return false;
                local_pos = __instance.transform.InverseTransformPoint(wPos);
                var glass = __instance.GetComponent<CustomWindowVisual>();
                if (!glass) return true;
                // The weapon ray already counts direct glass hits through CarWindow.ShotIt.
                // Bullet damage reported by the body is a separate event.
                return type != CarDamageMeshs.CarDamageType.cdt_Bullet || !__instance.GetComponent<WeaponeCollisionMesh>();
            }
        }

        [HarmonyPatch(typeof(CarWindow), nameof(CarWindow.SetState))]
        private static class WindowLodStatePatch
        {
            private static void Postfix(CarWindow __instance, CarWindow.State set, bool canReSet)
            {
                var car = __instance.car;
                if (!IsCustom(car)) return;
                if (!car.view_LOD2 || __instance.transform.IsChildOf(car.view_LOD2)) return;
                foreach (var distant in car.windows)
                {
                    if (!distant || !distant.transform.IsChildOf(car.view_LOD2)) continue;
                    var name = distant.name;
                    if (name.EndsWith("_lod", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                    if (string.Equals(name, __instance.name, StringComparison.OrdinalIgnoreCase))
                        distant.SetState(set, true, canReSet);
                }
            }
        }

        [HarmonyPatch(typeof(CarWindow), "SetMatColor")]
        private static class WindowVisualStatePatch
        {
            private static void Postfix(CarWindow __instance)
            {
                var visual = __instance.GetComponent<CustomWindowVisual>();
                if (visual) visual.Refresh();
            }
        }

        [HarmonyPatch(typeof(MeshLoadFromResources), "Unload")]
        private static class WindowUnloadPatch
        {
            private static void Postfix(MeshLoadFromResources __instance)
            {
                var visual = __instance.GetComponent<CustomWindowVisual>();
                if (visual) visual.Refresh();
            }
        }
    }
}
