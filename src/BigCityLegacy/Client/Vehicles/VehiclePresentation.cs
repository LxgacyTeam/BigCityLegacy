using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        [HarmonyPatch(typeof(Menu_RotCamUI), "UpdateCamRotation")]
        private static class GarageCameraOriginPatch
        {
            private static void Prefix(Menu_RotCamUI __instance)
            {
                var garage=__instance.GetComponentInParent<CarGarageUI>();
                var editor=__instance.GetComponentInParent<EditCar_UI>();
                var car=garage?garage.car:editor && EditCar_Preview.me?EditCar_Preview.me.car:null;
                if(!IsCustom(car) || !car.isUsedInMenu || !car.body)return;
                // body_aabb is in Rigidbody space. Native UI replaces the Y anchor
                // with the podium floor; that is wrong for cars with a shifted origin.
                AlignGarageCamera(__instance,car);
            }
        }

        internal static void AlignGarageCamera(Menu_RotCamUI camera,CarControl car)
        {
            camera.target_pos=car.body.position;
        }

    }
}
