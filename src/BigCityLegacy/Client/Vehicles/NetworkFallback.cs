using System;
using System.IO;
using System.Xml;
using HarmonyLib;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        private const string DefaultFallback = "BMW_X5";
        private const string ModelAttribute = "BclBundleCar";

        private static string ReadModel(string xml)
        {
            if (string.IsNullOrEmpty(xml) || xml.IndexOf(ModelAttribute, StringComparison.Ordinal) < 0) return null;
            try
            {
                using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    reader.MoveToContent();
                    return reader.Name == "CarMat" ? reader.GetAttribute(ModelAttribute) : null;
                }
            }
            catch (XmlException) { return null; }
        }

        private static string WithModel(string xml, string id)
        {
            var doc = new XmlDocument { XmlResolver = null };
            if (!string.IsNullOrEmpty(xml))
            {
                try
                {
                    using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                        doc.Load(reader);
                }
                catch (XmlException) { doc.RemoveAll(); }
            }
            if (doc.DocumentElement == null) doc.AppendChild(doc.CreateElement("CarMat"));
            doc.DocumentElement.SetAttribute(ModelAttribute, id);
            return doc.DocumentElement.OuterXml;
        }

        private static string NativeFallback(CarPackage package, ControlArray cars)
        {
            var id = package.Bindings.fallbackCar;
            return !instance.packages.ContainsKey(id) && cars.GetByName(id) != null ? id : DefaultFallback;
        }

        private static void PrepareDelivery(ref string name, ref string xml)
        {
            if (string.IsNullOrEmpty(name) || !instance.packages.TryGetValue(name, out var package)) return;
            var cars = ControlArray.byType(ControlArray.Type.Car);
            if (!cars || cars.GetByName(name)?.control != package.Car) return;
            xml = WithModel(xml, package.Car.prefabName);
            name = NativeFallback(package, cars);
        }

        [HarmonyPatch(typeof(NetInputControl), "CallCmd_DeliveryCar")]
        private static class DeliveryCommandPatch
        {
            private static void Prefix(ref string __0, ref string __1) => PrepareDelivery(ref __0, ref __1);
        }

        [HarmonyPatch(typeof(NetInputControl), "DeliveryCar")]
        private static class ServerDeliveryPatch
        {
            private static void Prefix(ref string __0, ref string __1) => PrepareDelivery(ref __0, ref __1);
        }

        [HarmonyPatch(typeof(Net_BaseLobby_Cmds), "CallCmd_SetSelectCar")]
        private static class RaceSelectionPatch
        {
            private static void Prefix(ref string __1, ref string __2) => PrepareDelivery(ref __1, ref __2);
        }

        // Keep the replicated name stock. Only the local traffic-pool lookup uses the bundle.
        [HarmonyPatch(typeof(ControlArray), "GetOrCreateByName")]
        private static class NetworkModelPatch
        {
            private static void Prefix(ControlArray __instance, ref string __0, NetControl __1)
            {
                if (!__1 || __instance != ControlArray.byType(ControlArray.Type.Car)) return;
                var id = ReadModel(__1.xmlData);
                if (string.IsNullOrEmpty(id) || !instance.packages.TryGetValue(id, out var package)) return;
                if (NativeFallback(package, __instance) == __0 && __instance.GetByName(id)?.control == package.Car)
                    __0 = package.Car.prefabName;
            }
        }

        [HarmonyPatch]
        private static class PreserveModelPatch
        {
            private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(NetControl), "CallCmd_XmlData");
                yield return AccessTools.Method(typeof(NetControl), "SetXmlDataServer");
            }

            private static void Prefix(NetControl __instance, ref string __0)
            {
                var id = ReadModel(__instance.xmlData);
                if (!string.IsNullOrEmpty(id) && CarId.IsMatch(id) && ReadModel(__0) != id)
                    __0 = WithModel(__0, id);
            }
        }
    }
}

