using System;
using HarmonyLib;
using UnityEngine;

// Native Cam.update remembers the target before FromObject clears/rebuilds slots.
// An interrupted rebuild leaves cur_slot null forever for that target, and UpPitch
// aborts the common input/update loop on every subsequent frame.
[HarmonyPatch(typeof(Cam), "update")]
internal static class VehicleCameraSafetyPatches
{
    private static void Prefix(Cam __instance, Control control)
    {
        if (__instance.cur_slot != null || !control) return;
        // Do not call FromObject recursively: SelectSlotByType can call UpUserCamera.
        RestoreSlot(__instance, control);
    }

    internal static void RestoreSlot(Cam cam, Control control)
    {
        if (cam.cur_slot != null) return;
        for (int i=0;i<cam.slots.Count;i++)
            if (cam.slots[i]!=null && cam.slots[i].type==Cam.Type.Cam_BackLow)
            { cam.setSlot(i);return; }
        var car=control as CarControl;
        float height=car?Mathf.Max(.5f,car.bounds.max.y):1.6f;
        float rear=car?Mathf.Min(-1,car.bounds.min.z):-.8f;
        cam.slots.Add(new Cam.Slot {type=Cam.Type.Cam_BackLow,pos=new Vector3(0,height+.7f,rear*1.6f-height),
            rot=Quaternion.Euler(12,0,0), fovy=car?45:60});
        cam.setSlot(cam.slots.Count-1);
    }
}

[HarmonyPatch(typeof(Cam), "FromObject")]
internal static class VehicleCameraSetupRecoveryPatch
{
    private static void Finalizer(Cam __instance, Control control, Exception __exception)
    {
        if (__instance.cur_slot == null && control)
        {
            VehicleCameraSafetyPatches.RestoreSlot(__instance,control);
            if (__exception != null)
                Debug.LogWarning("[BCL Camera] Restored camera slot after setup failed for " + control.name + ": " + __exception);
        }
        // Keep the original failure visible. Recovery prevents the secondary endless NRE.
    }
}

[HarmonyPatch(typeof(Cam), "UpPitch")]
internal static class VehicleCameraPitchRecoveryPatch
{
    private static void Prefix(Cam __instance, Control control) => VehicleCameraSafetyPatches.RestoreSlot(__instance,control);
}
