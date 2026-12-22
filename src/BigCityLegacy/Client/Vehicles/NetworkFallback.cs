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

        internal static string ReadModel(string xml)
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

        internal static bool HasBundleCar(string name) =>
            instance && !string.IsNullOrEmpty(name) && instance.packages.ContainsKey(name);

        internal static void PrepareDelivery(ref string name, ref string xml)
        {
            if (!instance || string.IsNullOrEmpty(name) || !instance.packages.TryGetValue(name, out var package)) return;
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
            private static void Prefix(UnityEngine.GameObject __0, ref string __1, ref string __2)
            {
                var race = __0 ? __0.GetComponent<NetRace>() : null;
                if (!race || race.carNames.IndexOf(__1) < 0) PrepareDelivery(ref __1, ref __2);
            }
        }

        private bool TryGetNetworkPackage(ControlArray cars, string id, out CarPackage package)
        {
            if (!packages.TryGetValue(id, out package)) return false;
            if (cars.GetByName(id)?.control != package.Car) RegisterCars();
            return cars.GetByName(id)?.control == package.Car;
        }

        internal static bool UsesServerFallback(string xml, out string model)
        {
            model = ReadModel(xml);
            if (string.IsNullOrEmpty(model) || !CarId.IsMatch(model)) return false;
            var cars = ControlArray.byType(ControlArray.Type.Car);
            return !instance || !cars || !instance.TryGetNetworkPackage(cars, model, out _);
        }

        // The wire carries a stock name for peers without the bundle.
        // A registered bundle takes precedence over that name on either side.
        [HarmonyPatch(typeof(ControlArray), "GetOrCreateByName")]
        private static class NetworkModelPatch
        {
            private static void Prefix(ControlArray __instance, ref string __0, NetControl __1)
            {
                if (!__1 || __instance != ControlArray.byType(ControlArray.Type.Car)) return;
                var id = ReadModel(__1.xmlData);
                if (!string.IsNullOrEmpty(id) && instance && instance.TryGetNetworkPackage(__instance, id, out var package))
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

            private static void Prefix(NetControl __instance, ref string __0) => PreserveNetworkModel(__instance, ref __0);
        }

        internal static void PreserveNetworkModel(NetControl car, ref string xml)
        {
            var id = ReadModel(car.xmlData);
            if (!string.IsNullOrEmpty(id) && CarId.IsMatch(id) && ReadModel(xml) != id)
                xml = WithModel(xml, id);
        }
    }
}

