using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.PostProcessing;
using UnityStandardAssets.ImageEffects;

// Transient debug overrides only. No PlayerPrefs or graphics config writes.
internal sealed class LegacyWireframeRendering
{
    private readonly Dictionary<Camera,RenderingPath> cameras=new Dictionary<Camera,RenderingPath>();
    private readonly Dictionary<Behaviour,bool> effects=new Dictionary<Behaviour,bool>();
    private readonly Dictionary<PostProcessingProfile,ProfileState> profiles=new Dictionary<PostProcessingProfile,ProfileState>();
    private bool active,deferred,actualDeferred;
    private struct ProfileState { internal bool AmbientOcclusion,Reflection; }
    internal void Begin()
    {
        if(active)return;
        active=true;deferred=Settings.isDefferedRendering;actualDeferred=Settings.isActualDefferedRendering;
        Tick();
    }
    internal void Tick()
    {
        if(!active)return;
        Settings.isDefferedRendering=false;Settings.isActualDefferedRendering=false;
        foreach(var camera in Camera.allCameras)Apply(camera);
    }
    internal void Apply(Camera camera)
    {
        if(!active || !camera || camera.cameraType!=CameraType.Game)return;
        if(!cameras.ContainsKey(camera))cameras.Add(camera,camera.renderingPath);
        // Must happen before culling/render setup, not in onPreRender after GBuffer setup.
        camera.renderingPath=RenderingPath.Forward;
        foreach(var effect in camera.GetComponents<ScreenSpaceAmbientOcclusion>())Disable(effect);
        foreach(var effect in camera.GetComponents<GlobalFog>())Disable(effect);
        var processing=camera.GetComponent<PostProcessingBehaviour>();
        var profile=processing?processing.profile:null;
        if(!profile)return;
        if(!profiles.ContainsKey(profile))profiles.Add(profile,new ProfileState {
            AmbientOcclusion=profile.ambientOcclusion.enabled,Reflection=profile.screenSpaceReflection.enabled});
        profile.ambientOcclusion.enabled=false;
        profile.screenSpaceReflection.enabled=false;
    }
    private void Disable(Behaviour effect)
    {
        if(!effects.ContainsKey(effect))effects.Add(effect,effect.enabled);
        effect.enabled=false;
    }
    internal void Restore()
    {
        if(!active)return;
        active=false;
        foreach(var pair in cameras)if(pair.Key)pair.Key.renderingPath=pair.Value;
        foreach(var pair in effects)if(pair.Key)pair.Key.enabled=pair.Value;
        foreach(var pair in profiles)if(pair.Key)
        {pair.Key.ambientOcclusion.enabled=pair.Value.AmbientOcclusion;pair.Key.screenSpaceReflection.enabled=pair.Value.Reflection;}
        Settings.isDefferedRendering=deferred;Settings.isActualDefferedRendering=actualDeferred;
        cameras.Clear();effects.Clear();profiles.Clear();
    }
}

[HarmonyPatch(typeof(GameUI), "UpPostEffects")]
internal static class CollisionWireframePostEffectsPatch
{
    private static void Postfix()=>LegacyCollisionDebug.RefreshWireframeEffects();
}
