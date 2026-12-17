using System;
using HarmonyLib;
using UnityEngine;

// Static equilibrium of the native wheel springs, without simulating rigidbodies
// in the paused garage. Native force = mass * 60 / 2 * springCompression * stiffness.
internal static class LegacyGarageSuspension
{
    internal static void Apply(EditCar_Preview preview)
    {
        var car=preview?preview.car:null;
        if (!car || !car.isUsedInMenu || !car.body) return;
        // EditCar_Preview owns a separate clone. Lock its rigidbody against
        // simulation while leaving the computed wheel travel visible.
        if (car.body.constraints != RigidbodyConstraints.FreezeAll)
            car.body.constraints = RigidbodyConstraints.FreezeAll;
        if (!car.ph_car || car.wheels == null) return;
        int count=0;double z=0,h=0,zz=0,zh=0;
        foreach(var visual in car.wheels)
        {
            var wheel=visual?visual.ph_wheel:null;
            if(!wheel || !wheel.wheelParams)continue;
            float travel=Mathf.Max(.001f,wheel.suspension_mm);
            float compression=Mathf.Clamp01(Physics.gravity.magnitude/(30f*Mathf.Max(1,car.wheels.Length)*Mathf.Max(.0001f,wheel.wheelParams.stiffness)));
            float length=travel*(1-compression);
            wheel.m_suspensionLength=wheel.m_suspensionLengthLast=length;
            wheel.resultPosForView=wheel.create_pos-Vector3.up*length;
            visual.UpViewPos();
            float support=Mathf.Max(.001f,wheel.radius_with_tire_mm)-wheel.resultPosForView.y;
            float wz=wheel.create_pos.z;
            count++;z+=wz;h+=support;zz+=wz*(double)wz;zh+=wz*(double)support;
        }
        if(count==0)return;
        double d=zz-z*z/count,slope=d>.000001?(zh-z*h/count)/d:0;
        float height=(float)((h-slope*z)/count);
        float pitch=(float)(-Math.Atan(slope)*Mathf.Rad2Deg);
        // Use the same anchor as UpPos. The rigidbody pose may already contain drift.
        Vector3 position = EditCar_UI.me && MenuPodium.me ? MenuPodium.me.transform.position :
            preview.pos_garage - preview.baseRot * preview.GetWheelOffset(car);
        position.y += height * Mathf.Cos(pitch * Mathf.Deg2Rad);
        car.SetPosAndRot(position,preview.baseRot*Quaternion.Euler(pitch,0,0));
        car.SetViewPosOnBody();
    }
}

[HarmonyPatch(typeof(EditCar_Preview), "UpPos")]
internal static class GarageSuspensionPositionPatch
{
    [HarmonyPriority(Priority.Last)]
    private static void Postfix(EditCar_Preview __instance)=>LegacyGarageSuspension.Apply(__instance);
}

[HarmonyPatch(typeof(EditCar_Preview), "Update")]
internal static class GarageSuspensionRefreshPatch
{
    private static void Postfix(EditCar_Preview __instance)=>LegacyGarageSuspension.Apply(__instance);
}
