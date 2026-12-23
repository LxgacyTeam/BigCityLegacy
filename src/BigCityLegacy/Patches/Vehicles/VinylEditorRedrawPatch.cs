using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;

using HarmonyLib;
using UnityEngine;

namespace BigCityLegacy.Vinyls
{
    [HarmonyPatch(typeof(CarGarageUI), "UpPaint")]
    internal static class VinylEditorRedrawPatch
    {
        private const int VisibleDots = 48;
        private sealed class DotCount { internal int Total; }
        private static readonly ConditionalWeakTable<MenuCircleCount, DotCount> dotCounts =
            new ConditionalWeakTable<MenuCircleCount, DotCount>();
        private static readonly ConditionalWeakTable<CarPaintItems, EditSnapshot> previous =
            new ConditionalWeakTable<CarPaintItems, EditSnapshot>();

        private sealed class EditSnapshot
        {
            internal CarPaintItems.Item Item;
            internal CarPaintSprites.SpriteInfo Sprite;
            internal Vector3 Position, Rotation;
            internal Vector3 Scale;
            internal Color Color;
            internal int Count;
            internal bool Mirror, FlipX, FlipY;

            internal bool Update(CarPaintItems paint, CarPaintItems.Item item)
            {
                var scale = new Vector3(item.size_y, item.acpect, item.depth);

                bool changed = Item != item || Sprite != item.spriteInfo || !Position.Equals(item.pos) ||
                    !Rotation.Equals(item.rot) || !Scale.Equals(scale) || !Color.Equals(item.color) ||
                    Count != paint.items.Count || Mirror != item.isSymetry || FlipX != item.isFlipX || FlipY != item.isFlipY;

                Item = item; Sprite = item.spriteInfo;
                Position = item.pos; Rotation = item.rot; Scale = scale; Color = item.color;
                Count = paint.items.Count; Mirror = item.isSymetry; FlipX = item.isFlipX; FlipY = item.isFlipY;
                return changed;
            }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var draw = AccessTools.Method(typeof(CarPaintItems), "UpImage");
            var count = AccessTools.Method(typeof(MenuCircleCount), "SetCount");
            var select = AccessTools.Method(typeof(MenuCircleCount), "SetSelect");
            foreach (var instruction in instructions)
            {
                bool isDraw = instruction.Calls(draw);
                string replacement = isDraw ? nameof(DrawChanged) : instruction.Calls(count) ? nameof(SetCount) :
                    instruction.Calls(select) ? nameof(SetSelected) : null;
                if (isDraw)
                {
                    var loadGarage = new CodeInstruction(OpCodes.Ldarg_0);
                    loadGarage.labels.AddRange(instruction.labels);
                    loadGarage.blocks.AddRange(instruction.blocks);
                    instruction.labels.Clear();
                    instruction.blocks.Clear();
                    yield return loadGarage;
                }
                if (replacement != null)
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = AccessTools.Method(typeof(VinylEditorRedrawPatch), replacement);
                }
                yield return instruction;
            }
        }

        private static void DrawChanged(CarPaintItems paint, CarGarageUI garage)
        {
            var item = garage.editItem;
            if (item == null) return;
            var snapshot = previous.GetValue(paint, _ => new EditSnapshot());
            if (snapshot.Update(paint, item) || paint.needDraw) paint.UpImage();
        }

        private static void SetCount(MenuCircleCount count, int total)
        {
            dotCounts.GetValue(count, _ => new DotCount()).Total = total;
            count.SetCount(Math.Min(VisibleDots, total));
        }

        private static void SetSelected(MenuCircleCount count, int index)
        {
            int total = dotCounts.GetValue(count, _ => new DotCount()).Total;
            count.SetSelect(total > VisibleDots ? index * (VisibleDots - 1) / (total - 1) : index);
        }
    }

    [HarmonyPatch]
    internal static class VinylEditorLayerOrderPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(CarPaintItems), "Remove");
            yield return AccessTools.Method(typeof(CarPaintItems), "Move");
        }

        private static void Postfix(CarPaintItems __instance, CarPaintItems.Item __0)
        {
            if (__0 != null) __instance.needDraw = true;
        }
    }
}

