using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BepInEx.Configuration;
using BigCityLegacy.Api;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin
    {
        private ConfigEntry<bool> loaderDiagnostics;
        private bool diagnosticsFromCommandLine;
        private LoadOperation currentOperation;
        private bool forwardingUnityLog;
        private readonly HashSet<string> reportedRuntimeFailures = new HashSet<string>();
        private bool DiagnosticsEnabled => diagnosticsFromCommandLine || DebugOnlyArgs.CarNetworkDiagnostics ||
            (loaderDiagnostics != null && loaderDiagnostics.Value);

        private void InitLoaderDiagnostics()
        {
            loaderDiagnostics = Config.Bind("CarLoader", "Diagnostics", false,
                "Detailed vehicle loading, material/shader, native binding and view diagnostics. Restart the game after changing. Also enabled by -carLoaderDiagnostics.");
            diagnosticsFromCommandLine = Environment.GetCommandLineArgs().Any(arg =>
                string.Equals(arg, "-carLoaderDiagnostics", StringComparison.OrdinalIgnoreCase));
            Application.logMessageReceived += CaptureLoaderUnityLog;
            Logger.LogInfo("Vehicle loader diagnostics: " + (DiagnosticsEnabled ? "enabled" : "disabled") +
                " (config: " + Config.ConfigFilePath + ")");
            Trace("Environment: Unity=" + Application.unityVersion + "; platform=" + Application.platform +
                "; graphics=" + SystemInfo.graphicsDeviceType + "; batch=" + Application.isBatchMode);
        }

        private void OnDestroy() { Application.logMessageReceived -= CaptureLoaderUnityLog; }

        private void Trace(string message)
        {
            if (DiagnosticsEnabled) Logger.LogInfo("[CarLoader] " + (currentOperation == null ? "" : currentOperation.Context + " | ") + message);
        }

        // Unity may report AssetBundle errors without throwing a managed exception.
        // Capture only messages emitted during a loader operation, and guard against logging loops.
        private void CaptureLoaderUnityLog(string message, string stack, LogType type)
        {
            if (!DiagnosticsEnabled || currentOperation == null || forwardingUnityLog ||
                (message != null && message.StartsWith("[CarLoader", StringComparison.Ordinal)) ||
                (type != LogType.Error && type != LogType.Exception && type != LogType.Assert && type != LogType.Warning)) return;
            forwardingUnityLog = true;
            try
            {
                string text = "[CarLoader/Unity] " + currentOperation.Context + " | " + type + ": " + message +
                    (string.IsNullOrEmpty(stack) ? "" : "\n" + stack);
                if (type == LogType.Warning) Logger.LogWarning(text); else Logger.LogError(text);
            }
            finally { forwardingUnityLog = false; }
        }

        private sealed class LoadOperation : IDisposable
        {
            private readonly Plugin owner;
            private readonly LoadOperation previous;
            private readonly Stopwatch timer = Stopwatch.StartNew();
            private readonly string subject;
            private readonly string model;
            private readonly int frame, trace, depth;
            private long started;
            private string stage = "begin";
            internal string Context => subject + " / " + stage;
            internal LoadOperation(Plugin owner, string subject, string model = null, bool startup = false)
            {
                this.owner = owner; this.subject = subject; previous = owner.currentOperation;
                owner.currentOperation = this;
                if (model != null && (startup || VehicleTimings.RecordRuntime))
                {
                    this.model = model;
                    frame = Time.frameCount;
                    depth = previous?.model != null ? previous.depth + 1 : 0;
                    trace = previous?.model == model ? previous.trace : VehicleTimings.NewTrace();
                    started = Stopwatch.GetTimestamp();
                }
                owner.Trace("BEGIN");
            }
            internal void Step(string next)
            {
                Record();
                stage = next;
                if (owner.DiagnosticsEnabled) owner.Trace("STEP (" + timer.ElapsedMilliseconds + " ms)");
                if (model != null) started = Stopwatch.GetTimestamp();
            }
            internal void Fail(Exception error) { owner.Logger.LogError("[CarLoader] " + Context + " FAILED after " + timer.ElapsedMilliseconds + " ms\n" + error); }
            internal void Complete()
            {
                Record();
                stage = "complete";
                if (owner.DiagnosticsEnabled) owner.Trace("SUCCESS after " + timer.ElapsedMilliseconds + " ms");
            }
            private void Record()
            {
                if (model == null || stage == "begin" || stage == "complete") return;
                VehicleTimings.Record(model, stage, frame, started, 0, depth, trace);
            }
            public void Dispose() { Record(); owner.currentOperation = previous; }
        }

        private static string ObjectPath(Transform node)
        {
            var names = new List<string>();
            for (; node; node = node.parent) names.Add(node.name);
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        private static string AssetLabel(UnityEngine.Object asset) => asset ? asset.GetType().Name + " '" + asset.name + "'" : "<missing>";

        private void TracePrefab(GameObject prefab)
        {
            if (!DiagnosticsEnabled || !prefab) return;
            foreach (var node in prefab.GetComponentsInChildren<Transform>(true))
                if (node.GetComponents<Component>().Any(component => !component))
                    Trace("MISSING SCRIPT: " + ObjectPath(node));
            foreach (var renderer in prefab.GetComponentsInChildren<Renderer>(true))
            {
                string path = ObjectPath(renderer.transform);
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter ? filter.sharedMesh : (renderer as SkinnedMeshRenderer)?.sharedMesh;
                Trace("Renderer " + path + "; active=" + renderer.gameObject.activeSelf + "; enabled=" + renderer.enabled +
                    "; mesh=" + AssetLabel(mesh) + (mesh ? "; vertices=" + mesh.vertexCount + "; submeshes=" + mesh.subMeshCount + "; readable=" + mesh.isReadable : ""));
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) Trace("  slot[" + i + "]=" + MaterialLabel(mats[i]));
                var loader = renderer.GetComponent<MeshLoadFromResources>();
                if (loader) Trace("  MeshLoadFromResources: mesh=" + loader.mesh_name + " guid=" + loader.mesh_guid +
                    "; materialGuids=[" + string.Join(", ", loader.mats_guids ?? new string[0]) + "]");
            }
        }

        private static string MaterialLabel(Material material) => material ? "'" + material.name + "'; shader=" +
            AssetLabel(material.shader) + "; source='" + material.GetTag(VehicleShaderPolicy.SourceTag, false, "legacy-native") +
            "'; native='" + material.GetTag(VehicleShaderPolicy.NativeTag, false, "") +
            "'; bundled='" + material.GetTag(VehicleShaderPolicy.BundledTag, false, "") + "'" : "<missing material>";

        private static string MaterialUsages(Material material, GameObject prefab, GameObject view, LinkResource[] links)
        {
            var uses = new List<string>();
            var guids = new HashSet<string>(links.Where(link => link && link.resource == material).Select(link => link.guid));
            foreach (var root in new[] { prefab, view }.Where(root => root))
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = renderer.sharedMaterials;
                var loader = renderer.GetComponent<MeshLoadFromResources>();
                int count = Math.Max(mats.Length, loader && loader.mats_guids != null ? loader.mats_guids.Length : 0);
                for (int slot = 0; slot < count; slot++)
                    if ((slot < mats.Length && mats[slot] == material) ||
                        (loader && loader.mats_guids != null && slot < loader.mats_guids.Length && guids.Contains(loader.mats_guids[slot])))
                        uses.Add(ObjectPath(renderer.transform) + "[" + slot + "]");
            }
            uses.AddRange(links.Where(link => link && link.resource == material).Select(link => "LinkResource '" + link.name + "' guid=" + link.guid));
            return uses.Count == 0 ? "bundle asset / CarMaterial" : string.Join("; ", uses.ToArray());
        }

        private void TraceMaterial(Material material)
        {
            if (!DiagnosticsEnabled) return;
            Trace("Material " + MaterialLabel(material) + "; renderQueue=" + material.renderQueue +
                "; keywords=[" + string.Join(", ", material.shaderKeywords) + "]");
            foreach (string property in material.GetTexturePropertyNames())
            {
                var texture = material.GetTexture(property);
                var image = texture as Texture2D;
                Trace("  " + property + "=" + AssetLabel(texture) + (texture ? " " + texture.width + "x" + texture.height : "") +
                    (image ? "; format=" + image.format + "; mips=" + image.mipmapCount : "") +
                    "; scale=" + material.GetTextureScale(property) + "; offset=" + material.GetTextureOffset(property));
            }
        }

        private void TraceResourceBindings(GameObject prefab, LinkResource[] links)
        {
            if (!DiagnosticsEnabled) return;
            var lookup = links.Where(link => link && !string.IsNullOrEmpty(link.guid)).ToLookup(link => link.guid);
            foreach (var loader in prefab.GetComponentsInChildren<MeshLoadFromResources>(true))
            {
                string path = ObjectPath(loader.transform);
                if (string.IsNullOrEmpty(loader.mesh_guid) || !lookup[loader.mesh_guid].Any(link => link.resource is Mesh))
                    Trace("UNRESOLVED MESH: " + path + "; guid=" + loader.mesh_guid);
                var ids = loader.mats_guids ?? new string[0];
                for (int slot = 0; slot < ids.Length; slot++)
                    if (string.IsNullOrEmpty(ids[slot]) || !lookup[ids[slot]].Any(link => link.resource is Material))
                        Trace("UNRESOLVED MATERIAL: " + path + "[" + slot + "]; guid=" + ids[slot]);
            }
        }

        private void RuntimeFailure(string subject, Exception error)
        {
            // A broken renderer may be called every frame: retain the first full error per location/type.
            string key = subject + ":" + error.GetType().FullName + ":" + error.Message;
            if (reportedRuntimeFailures.Add(key)) Logger.LogError("[CarLoader] " + subject + " FAILED\n" + error);
        }
    }
}
