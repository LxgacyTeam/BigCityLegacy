using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        private static class LampTint
        {
            private static PropertyInfo paint;
            private static FieldInfo surfaces, window, filter, renderer, slot, group, original, isLens;
            private static ConstructorInfo createSurface;
            private static object front, back;

            internal static void Install(Harmony harmony)
            {
                var state = AccessTools.TypeByName("EnhancedCarTuning.Appearance.Glass.GlassPrototypeState");
                if (state == null) return;
                var scan = AccessTools.DeclaredMethod(state, "ScanLampLenses");
                if (scan == null)
                {
                    var combinedScan = AccessTools.DeclaredMethod(state, "Scan");
                    if (combinedScan != null)
                        harmony.Patch(combinedScan, transpiler: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(LampTint), nameof(AcceptAuthoredLenses))));
                    return;
                }
                var surface = AccessTools.Inner(state, "Surface");
                if (scan == null || surface == null) return;

                paint = AccessTools.Property(state, "Paint");
                surfaces = AccessTools.Field(state, "surfaces");
                window = AccessTools.Field(surface, "Window");
                filter = AccessTools.Field(surface, "Filter");
                renderer = AccessTools.Field(surface, "Renderer");
                slot = AccessTools.Field(surface, "Slot");
                group = AccessTools.Field(surface, "Group");
                original = AccessTools.Field(surface, "Original");
                isLens = AccessTools.Field(surface, "IsLampLens");
                createSurface = AccessTools.Constructor(surface, Type.EmptyTypes);
                if (paint == null || createSurface == null ||
                    new[] { surfaces, window, filter, renderer, slot, group, original, isLens }.Any(field => field == null)) return;

                var groupType = group.FieldType;
                if (!groupType.IsEnum || !Enum.IsDefined(groupType, "Front") || !Enum.IsDefined(groupType, "Back")) return;
                front = Enum.Parse(groupType, "Front");
                back = Enum.Parse(groupType, "Back");
                harmony.Patch(scan, postfix: new HarmonyMethod(AccessTools.DeclaredMethod(typeof(LampTint), nameof(AfterScan))));
            }

            private static IEnumerable<CodeInstruction> AcceptAuthoredLenses(IEnumerable<CodeInstruction> instructions)
            {
                var code = instructions.ToList();
                var shader = AccessTools.PropertyGetter(typeof(Material), "shader");
                var name = AccessTools.PropertyGetter(typeof(UnityEngine.Object), "name");
                var startsWith = AccessTools.Method(typeof(string), nameof(string.StartsWith), new[] { typeof(string), typeof(StringComparison) });
                for (int i = 0; i + 4 < code.Count; i++)
                {
                    if (!code[i].Calls(shader) || !code[i + 1].Calls(name) ||
                        code[i + 2].opcode != OpCodes.Ldstr || !Equals(code[i + 2].operand, "Custom/Car/Car_Light_Glass") ||
                        code[i + 3].opcode != OpCodes.Ldc_I4_4 || !code[i + 4].Calls(startsWith)) continue;
                    code[i].opcode = OpCodes.Call;
                    code[i].operand = AccessTools.DeclaredMethod(typeof(LampTint), nameof(IsLampLensMaterial));
                    for (int offset = 1; offset <= 4; offset++)
                    {
                        code[i + offset].opcode = OpCodes.Nop;
                        code[i + offset].operand = null;
                    }
                    break;
                }
                return code;
            }

            private static void AfterScan(object __instance)
            {
                var items = paint.GetValue(__instance) as CarPaintItems;
                var car = items ? items.car : null;
                if (!IsCustom(car) || !car.tr_view || !(surfaces.GetValue(__instance) is IList list)) return;

                var seen = new HashSet<(MeshRenderer, int)>();
                foreach (var surface in list)
                    seen.Add(((MeshRenderer)renderer.GetValue(surface), (int)slot.GetValue(surface)));

                string prefix = car.prefabName + "_Win_Light_";
                foreach (var lens in car.tr_view.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (!lens.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    var mesh = lens.GetComponent<MeshFilter>();
                    if (!mesh || !mesh.sharedMesh) continue;
                    bool rear = lens.name.IndexOf("_Back", prefix.Length, StringComparison.OrdinalIgnoreCase) >= 0;
                    var materials = lens.sharedMaterials;
                    int count = Math.Min(materials.Length, mesh.sharedMesh.subMeshCount);
                    for (int i = 0; i < count; i++)
                    {
                        if (!IsLampLensMaterial(materials[i]) || !seen.Add((lens, i))) continue;
                        var surface = createSurface.Invoke(null);
                        window.SetValue(surface, lens.GetComponent<CarWindow>());
                        filter.SetValue(surface, mesh);
                        renderer.SetValue(surface, lens);
                        slot.SetValue(surface, i);
                        group.SetValue(surface, rear ? back : front);
                        original.SetValue(surface, materials[i]);
                        isLens.SetValue(surface, true);
                        list.Add(surface);
                    }
                }
            }

            private static bool IsLampLensMaterial(Material material) => material && material.shader &&
                (IsWindowMaterial(material) || material.shader.name.StartsWith("Custom/Car/Car_Light_Glass", StringComparison.Ordinal) ||
                 material.GetTag("LegacyLampLens", false, "") == "1");
        }
    }
}
