using System.IO;
using System.Runtime.CompilerServices;
using System.Xml;
using HarmonyLib;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        [HarmonyPatch]
        private static class VehicleAppearanceDefaults
        {
            private sealed class Applied { }
            private static readonly ConditionalWeakTable<CarControl, Applied> Initialized = new ConditionalWeakTable<CarControl, Applied>();

            internal static XmlDocument Parse(string xml)
            {
                var result = new XmlDocument { XmlResolver = null };
                using (var text = new StringReader(xml))
                using (var reader = XmlReader.Create(text, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8 * 1024 * 1024
                }))
                    result.Load(reader);
                if (result.DocumentElement?.Name != "CarMat") throw new InvalidDataException("Invalid car appearance defaults.");
                return result;
            }

            private static XmlElement Defaults(CarControl car)
            {
                return instance && car && !string.IsNullOrEmpty(car.prefabName) &&
                    instance.packages.TryGetValue(car.prefabName, out var package)
                    ? package.DefaultAppearance?.DocumentElement : null;
            }

            [HarmonyPatch(typeof(CarSaveLoad), "Load")]
            [HarmonyPrefix]
            private static void Merge(CarSaveLoad __instance, ref XmlDocument doc)
            {
                var defaults = Defaults(__instance.car);
                if (defaults == null) return;
                bool localSave = doc == null;
                var saved = doc?.DocumentElement;
                if (localSave)
                {
                    var raw = CarSaveLoad.GetXmlForCar(__instance.car.prefabName);
                    if (!string.IsNullOrEmpty(raw))
                    {
                        try { saved = Parse(raw).DocumentElement; }
                        catch (XmlException) { return; }
                        catch (InvalidDataException) { return; }
                    }
                }
                Initialized.GetValue(__instance.car, _ => new Applied());
                if (saved != null && saved.Name != "CarMat") return;
                // A saved CarMat represents a complete appearance. Empty CarXml uses
                // the prefab defaults, including for newly-created traffic.
                if (saved != null)
                    foreach (string key in AppearanceNodes)
                        if (saved[key] != null) return;
                var merged = new XmlDocument { XmlResolver = null };
                var root = saved == null ? merged.CreateElement("CarMat") : (XmlElement)merged.ImportNode(saved, true);
                merged.AppendChild(root);
                foreach (string key in AppearanceNodes)
                    if (defaults[key] != null) root.AppendChild(merged.ImportNode(defaults[key], true));
                doc = merged;
            }

            [HarmonyPatch(typeof(Control), "EventAllMeshesLoaded")]
            [HarmonyPostfix]
            private static void ViewLoaded(Control __instance)
            {
                if (!(__instance is CarControl car) || Initialized.TryGetValue(car, out _)) return;
                var defaults = Defaults(car);
                if (defaults == null) return;
                var save = car.GetComponent<CarSaveLoad>();
                if (save) save.Load((XmlDocument)defaults.OwnerDocument.CloneNode(true));
            }

            [HarmonyPatch(typeof(Control), "OnDisable")]
            [HarmonyPostfix]
            private static void Recycle(Control __instance)
            {
                if (__instance is CarControl car) Initialized.Remove(car);
            }

            private static readonly string[] AppearanceNodes =
            {
                "CarMaterial", "CarPaint", "EnhancedBodyPaint", "EnhancedGlassPaint",
                "EnhancedRimPaint", "EnhancedPolicePaint", "EnhancedPlates", "SvgAssets"
            };
        }
    }
}
