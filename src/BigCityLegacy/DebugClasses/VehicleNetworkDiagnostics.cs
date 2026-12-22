using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class VehicleNetworkDiagnostics
{
    private static bool Enabled => DebugOnlyArgs.CarNetworkDiagnostics;

    [HarmonyPatch(typeof(NetControl), "ActualCreateControl"), HarmonyPostfix]
    private static void Created(NetControl __instance)
    {
        if (!Enabled || !(__instance.control is CarControl car)) return;
        string model = LegacyCarBundles.Plugin.ReadModel(__instance.xmlData);
        if (string.IsNullOrEmpty(model)) return;
        var probe = __instance.GetComponent<VehicleNetworkProbe>();
        if (!probe) probe = __instance.gameObject.AddComponent<VehicleNetworkProbe>();
        probe.SetVehicle(__instance, car, model);
    }

    [HarmonyPatch(typeof(CarShop_Item), "DeliveryCarAlign"), HarmonyPostfix]
    private static void Delivery(CarControl car)
    {
        if (Enabled && car && car.net_control && car.net_control.GetComponent<VehicleNetworkProbe>() is VehicleNetworkProbe probe)
            probe.Record("delivery aligned");
    }

    [HarmonyPatch(typeof(NetControl), "SetOwner_WithChecks"), HarmonyPostfix]
    private static void Authority(NetControl __instance)
    {
        if (Enabled && __instance.GetComponent<VehicleNetworkProbe>() is VehicleNetworkProbe probe)
            probe.Record("server authority changed");
    }

    [HarmonyPatch(typeof(NetControl), "SetParentControl", new[] { typeof(Control.SetParentData) })]
    [HarmonyPrefix]
    private static void BeforeSeat(NetControl __instance, out VehicleNetworkProbe __state)
    {
        __state = Enabled && __instance.control && __instance.control.parent_control &&
            __instance.control.parent_control.net_control
            ? __instance.control.parent_control.net_control.GetComponent<VehicleNetworkProbe>() : null;
    }

    [HarmonyPatch(typeof(NetControl), "SetParentControl", new[] { typeof(Control.SetParentData) })]
    [HarmonyPostfix]
    private static void Seat(NetControl __instance, Control.SetParentData data, VehicleNetworkProbe __state)
    {
        if (!Enabled || !__instance.control) return;
        var parent = __instance.control.parent_control;
        var probe = parent && parent.net_control ? parent.net_control.GetComponent<VehicleNetworkProbe>() : __state;
        if (probe) probe.Record((parent ? "seat entered" : "seat left") + " playerY=" + __instance.control.body_pos.y.ToString("F2") +
            " resetPose=" + data.resetPosRot + " requestedY=" + data.pos.y.ToString("F2"));
    }
}

internal sealed class VehicleNetworkProbe : MonoBehaviour
{
    private NetControl network;
    private CarControl car;
    private string model;
    private float nextSample;
    private int samples;
    private bool previousAuthority;
    private bool previousServerOwnership;

    internal void SetVehicle(NetControl control, CarControl physical, string modelId)
    {
        if (car == physical) return;
        network = control;
        car = physical;
        model = modelId;
        samples = 0;
        nextSample = Time.realtimeSinceStartup;
        Record("spawned; seats=" + string.Join(", ", (car.sitdowns ?? Array.Empty<Sitdown>()).Where(seat => seat)
            .Select(seat => seat.name + "/" + seat.sitID.zIndex + "/" + (seat.steering_wheel ? "driver" : "passenger"))) +
            "; wheels=" + string.Join(", ", (car.wheels ?? Array.Empty<CarWheel>()).Where(wheel => wheel)
                .Select(wheel => wheel.name + " " + wheel.transform.localPosition.ToString("F2"))));
    }

    private void Update()
    {
        if (!car || !network || network.control != car || Time.realtimeSinceStartup < nextSample) return;
        bool serverOwnership = network.netIdentity && network.netIdentity.clientAuthorityOwner != null;
        bool changed = previousAuthority != network.hasAuthority || previousServerOwnership != serverOwnership;
        previousAuthority = network.hasAuthority;
        previousServerOwnership = serverOwnership;
        nextSample = Time.realtimeSinceStartup + (samples < 6 ? 1f : 5f);
        if (samples++ < 10 || changed || car.linM > .15f)
            Record(changed ? "authority changed" : "sample");
    }

    internal void Record(string phase)
    {
        if (!car || !car.body) return;
        var body = car.body;
        var hits = Physics.RaycastAll(body.position + Vector3.up, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore);
        float distance = float.PositiveInfinity;
        string ground = "none";
        foreach (var hit in hits)
        {
            if (hit.distance >= distance || hit.collider.transform.IsChildOf(car.transform)) continue;
            distance = hit.distance;
            ground = hit.collider.name + "/" + (body.position.y - hit.point.y).ToString("F2");
        }
        bool driver = car.hadnle_sit && car.hadnle_sit.who_sit_here;
        var collider = car.body_collider;
        Debug.Log($"[BCL car-net] {(NetManager.isServer ? "server" : "client")} {phase}; net={network.netId.Value}; " +
            $"model={model}; wire={network.objName}; prefab={car.prefabName}; pos={body.position:F2}; cached={car.body_pos:F2}; " +
            $"vel={body.velocity:F2}; bodyActive={body.gameObject.activeInHierarchy}; kinematic={body.isKinematic}; " +
            $"sleep={body.IsSleeping()}/{car.isBodySleep}; gravity={body.useGravity}; " +
            $"contacts={(car.ph_car ? car.ph_car.num_wheel_contacts : -1)}; driver={driver}; clientAuthority={network.hasAuthority}; " +
            $"remoteOwner={(network.netIdentity && network.netIdentity.clientAuthorityOwner != null)}; " +
            $"bottom={car.buttomY:F3}; collider={(collider ? collider.GetType().Name : "none")}; ground={ground}");
    }
}
