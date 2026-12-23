using System.Linq;
using HarmonyLib;
using UnityEngine;

[HarmonyPatch]
internal static class VehicleEntryObstacles
{
    private static bool Enabled => PlayerPrefs.GetInt("BCL.Vehicle.Obstacles",1)!=0;
    private static bool Own(Collider c,PlayerControl player,CarControl car) => c.transform.IsChildOf(player.transform)||c.transform.IsChildOf(car.transform);
    internal static bool Space(Vector3 feet,PlayerControl player,CarControl car)
        => !Physics.OverlapCapsule(feet+Vector3.up*.4f,feet+Vector3.up*1.45f,.32f,~0,QueryTriggerInteraction.Ignore).Any(c=>!Own(c,player,car));
    private static bool Ground(ref Vector3 feet,PlayerControl player,CarControl car)
    {
        var hits=Physics.RaycastAll(feet+Vector3.up*1.2f,Vector3.down,2.5f,~0,QueryTriggerInteraction.Ignore).OrderBy(h=>h.distance);
        foreach(var hit in hits)if(!Own(hit.collider,player,car)&&hit.normal.y>.5f){feet=hit.point+Vector3.up*.08f;return true;}
        return false;
    }
    private static bool Path(Vector3 start,Vector3 end,PlayerControl player,CarControl car)
    {
        var vector=end-start;
        return !Physics.CapsuleCastAll(start+Vector3.up*.4f,start+Vector3.up*1.45f,.3f,vector.normalized,vector.magnitude,~0,QueryTriggerInteraction.Ignore).Any(h=>!Own(h.collider,player,car));
    }
    private static Vector3 Door(PlayerControl player,CarControl car)
    {
        var sit=player.enterTo.sit_data;
        return car.body_pos+car.body_rot*(sit.GetZopaPos()-new Vector3(sit.sitID.isLeft?.82f:-.82f,.54f,.68f));
    }
    [HarmonyPatch(typeof(PlayerEnterTo), "UpEnterTo"), HarmonyPrefix]
    private static bool Enter(PlayerEnterTo __instance)
    {
        var player=__instance.player;var car=__instance.enter_to_control as CarControl;
        if(!Enabled || !player || !player.isInputFromUser() || !car || car.isLocked || !__instance.sit_data || __instance.sit_data.who_sit_here || player.parent_control || (player.body_pos-car.body_pos).sqrMagnitude>36)return true;
        var target=Door(player,car);
        if(Ground(ref target,player,car)&&Space(target,player,car)&&Path(player.body_pos,target,player,car))return true;
        var data=Control.SetParentData.Def(car,__instance.sitID,PlayerEnterTo.CarExitType.Def);data.needAnimEnter=0;
        __instance.ResetInterTo();
        if(player.net_control)player.net_control.Send2Server_TrySetParent(data);else player.SetParentControlV(data);
        return false;
    }
    [HarmonyPatch(typeof(PlayerInCar), "ExitFromParent"), HarmonyPrefix]
    private static bool Exit(PlayerInCar __instance,bool exitFromWindow)
    {
        var player=__instance.player;var car=player?player.parent_control as CarControl:null;
        if(!Enabled || !car || player.isDead || exitFromWindow || !player.isInputFromUser() || !player.enterTo.sit_data || __instance.carState!=PlayerInCar.CarState.InCar || player.net_control&&!player.net_control.hasAuthority)return true;
        var target=Door(player,car);
        if(Ground(ref target,player,car)&&Space(target,player,car))return true;
        // Use the physical vehicle bounds, excluding camera/trigger volumes and effects.
        Bounds bounds=new Bounds(car.body_pos,Vector3.zero);bool found=false;
        foreach(var collider in car.GetComponentsInChildren<Collider>())if(!collider.isTrigger&&collider.enabled&&collider.name.IndexOf("CamView",System.StringComparison.OrdinalIgnoreCase)<0&&collider.GetType().Name!="WheelCollider"){if(!found){bounds=collider.bounds;found=true;}else bounds.Encapsulate(collider.bounds);}
        Vector3 safe=Vector3.zero;bool available=false;
        foreach(var offset in new[]{Vector3.zero,Vector3.right*.6f,Vector3.left*.6f,Vector3.forward*.6f,Vector3.back*.6f})
        {
            var point=new Vector3(bounds.center.x,bounds.max.y+.15f,bounds.center.z)+offset;
            if(!Space(point,player,car))continue;
            // A candidate must actually be supported by this car's roof.
            if(Physics.Raycast(point+Vector3.up*.1f,Vector3.down,out var hit,1.2f,~0,QueryTriggerInteraction.Ignore)&&hit.collider.transform.IsChildOf(car.transform)){safe=point;available=true;break;}
        }
        if(!available)return false; // Stay seated rather than teleporting into an obstructed ceiling.
        var data=new Control.SetParentData { resetPosRot=true,pos=safe,rot=NetCompress.Rotation.Compress(Quaternion.Euler(0,car.body_rot.eulerAngles.y,0)) };
        if(player.net_control)player.net_control.Send2Server_TrySetParent(data);else player.SetParentControlV(data);
        return false;
    }
}
