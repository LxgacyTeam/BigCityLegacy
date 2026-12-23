using System;
using System.Linq;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        [Serializable] private sealed class LampTextureReference { public string asset="",textureName=""; public Vector2 scale=Vector2.one,offset=Vector2.zero; }
        private static void RestoreLampShader(Material material, Shader native, AssetBundle bundle = null)
        {
            var slots = native.name == "Custom/Car/CarLight" ?
                new[] { ("_MainTex", "_Base"), ("_OcclusionMap", "_DeadMask") } :
                native.name == "Custom/Car/Car_Light_Glass" ?
                new[] { ("_MainTex", "_TextureGlass"), ("_BumpMap", "_Normal"), ("_DetailMask", "_CarWindows") } :
                Array.Empty<(string, string)>();
            var maps = slots.Where(slot => material.HasProperty(slot.Item1) && material.GetTexture(slot.Item1))
                .Select(slot => (Name: slot.Item2, Texture: material.GetTexture(slot.Item1),
                    Scale: material.GetTextureScale(slot.Item1), Offset: material.GetTextureOffset(slot.Item1))).ToArray();
            material.shader = native;
            // A manually reassigned opaque lamp is no longer a tintable glass lens.
            if(native.name=="Custom/Car/CarLight")material.SetOverrideTag("LegacyLampLens","");
            foreach (var map in maps)
            {
                // Native shader defaults (e.g. white) are non-null, too. The carrier is authoritative.
                if (!material.HasProperty(map.Name)) continue;
                material.SetTexture(map.Name, map.Texture);
                material.SetTextureScale(map.Name, map.Scale);
                material.SetTextureOffset(map.Name, map.Offset);
            }
            if(bundle)
            foreach(var slot in slots)
            {
                string json=material.GetTag("LegacyLampTexture"+slot.Item2,false,"");
                if(string.IsNullOrEmpty(json))continue;
                var binding=JsonUtility.FromJson<LampTextureReference>(json);
                var texture=bundle.LoadAsset<Texture>(binding.asset);
                if(!texture || texture.name!=binding.textureName)
                    texture=bundle.LoadAssetWithSubAssets<Texture>(binding.asset).FirstOrDefault(t=>t.name==binding.textureName);
                if(!texture)throw new System.IO.InvalidDataException("Missing lamp texture: "+binding.asset+" / "+binding.textureName);
                material.SetTexture(slot.Item2,texture);
                material.SetTextureScale(slot.Item2,binding.scale);material.SetTextureOffset(slot.Item2,binding.offset);
            }
        }
    }
}
