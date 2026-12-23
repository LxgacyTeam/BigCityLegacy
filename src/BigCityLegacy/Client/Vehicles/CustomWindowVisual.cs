using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace LegacyCarBundles
{
    internal sealed class CustomWindowVisual : MonoBehaviour
    {
        private static readonly int WindowState = Shader.PropertyToID("_CarWindowState");
        private static readonly int WindowAtlas = Shader.PropertyToID("_CarWindows");
        private static readonly Dictionary<Mesh, Mesh> DamageMeshes = new Dictionary<Mesh, Mesh>();
        private static Material stockGlass;

        [SerializeField] private Mesh source;
        private MeshRenderer original;
        private MeshRenderer damaged;
        private MaterialPropertyBlock block;
        private bool replacing;
        private bool originalEnabled;

        internal void Bind(Mesh mesh) => source = mesh;

        internal void Refresh()
        {
            if (NetManager.isServer || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var window = GetComponent<CarWindow>();
            if (!original) original = GetComponent<MeshRenderer>();
            if (window.state == CarWindow.State.Normal)
            {
                if (damaged) damaged.enabled = false;
                if (replacing) original.enabled = originalEnabled;
                replacing = false;
                return;
            }

            if (!GetComponent<MeshFilter>().sharedMesh)
            {
                if (damaged) damaged.enabled = false;
                return;
            }
            var material = FindStockGlass();
            if (!material || !source || !source.isReadable) return;
            if (!damaged)
            {
                var node = new GameObject("Damaged glass");
                node.transform.SetParent(transform, false);
                node.layer = gameObject.layer;
                node.AddComponent<MeshFilter>().sharedMesh = GetDamageMesh(source);
                damaged = node.AddComponent<MeshRenderer>();
                damaged.sharedMaterials = Enumerable.Repeat(material, source.subMeshCount).ToArray();
                damaged.shadowCastingMode = ShadowCastingMode.Off;
                damaged.receiveShadows = false;
            }
            if (!replacing)
            {
                originalEnabled = original.enabled;
                original.enabled = false;
                replacing = true;
            }
            damaged.sortingLayerID = original.sortingLayerID;
            damaged.sortingOrder = original.sortingOrder;
            if (block == null) block = new MaterialPropertyBlock();
            original.GetPropertyBlock(block);
            block.SetColor(WindowState, window.lastSetColor);
            block.SetTexture(WindowAtlas, material.GetTexture(WindowAtlas));
            damaged.SetPropertyBlock(block);
            damaged.enabled = originalEnabled;
        }

        private static Material FindStockGlass()
        {
            if (stockGlass) return stockGlass;
            var view = Resources.Load<GameObject>("Cars/BMW_X5_view");
            if (view)
                stockGlass = view.GetComponents<LinkResource>().Select(link => link.resource as Material)
                    .FirstOrDefault(material => material && material.shader.name == "Custom/Car/CarWindow" &&
                        material.shader.isSupported && material.HasProperty(WindowAtlas) && material.GetTexture(WindowAtlas));
            return stockGlass;
        }

        private static Mesh GetDamageMesh(Mesh source)
        {
            if (DamageMeshes.TryGetValue(source, out var mesh)) return mesh;
            mesh = Instantiate(source);
            mesh.name = source.name + " damaged glass";
            var vertices = source.vertices;
            var bounds = source.bounds;
            var size = bounds.size;
            int depth = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            int horizontal = depth == 0 ? 2 : 0;
            int vertical = depth == 1 ? 2 : 1;
            var min = bounds.min;
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                float u = (vertices[i][horizontal] - min[horizontal]) / Mathf.Max(.001f, size[horizontal]);
                float v = (vertices[i][vertical] - min[vertical]) / Mathf.Max(.001f, size[vertical]);
                // Sample well inside the stock windscreen region of the shared Car_Windows atlas.
                uv[i] = new Vector2(Mathf.Lerp(.24f, .82f, u), Mathf.Lerp(.63f, .94f, v));
            }
            mesh.uv = uv;
            mesh.colors32 = Array.Empty<Color32>();
            mesh.UploadMeshData(true);
            DamageMeshes.Add(source, mesh);
            return mesh;
        }
    }
}
