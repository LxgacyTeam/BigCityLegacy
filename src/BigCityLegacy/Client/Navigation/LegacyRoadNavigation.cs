using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

internal static class LegacyRoadNavigation
{
    private const string WindowsBundle = "BigCityLegacy.RoadNavigation.bundle";
    private const string LinuxBundle = "BigCityLegacy.RoadNavigation.Linux.bundle";
    private const string AssetPath = "assets/minimaproadnavmesh.asset";
    // The exported minimap roads were baked on a plane above the gameplay world.
    private const float RoadHeight = 1239.58f;
    private const float OriginSnapRadius = 85f;
    private const float DestinationSnapRadius = 120f;
    private const float RepathDistance = 10f;
    private const float ArrivalDistance = 12f;
    private const float UpdateInterval = .4f;
    private const float RetryInterval = 2f;

    private static readonly Dictionary<int, RoadRouteMesh> Maps = new Dictionary<int, RoadRouteMesh>();
    private static NavMeshPath path;
    private static NavMeshData roadData;
    private static NavMeshDataInstance roadInstance;
    private static bool loadFailed;
    private static bool planned;
    private static bool hasDestination;
    private static Vector3 lastOrigin;
    private static Vector3 lastDestination;
    private static Vector3 roadDestination;
    private static Vector3[] corners = Array.Empty<Vector3>();
    private static float lastQuery;
    private static Material material;

    internal static string BundleForPlatform(RuntimePlatform platform)
    {
        return platform == RuntimePlatform.LinuxPlayer || platform == RuntimePlatform.LinuxEditor
            ? LinuxBundle : WindowsBundle;
    }

    internal static void Draw(MiniMap_Render map, CommandBuffer commands, int renderHeight,
        Vector3 origin, Vector3 destination)
    {
        UpdateRoute(origin, destination, Time.unscaledTime);
        if (corners.Length < 2)
            return;

        if (!material)
        {
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;
            material = new Material(shader) { name = "BCL road route" };
        }

        int id = map.GetInstanceID();
        if (!Maps.TryGetValue(id, out var overlay))
        {
            overlay = new RoadRouteMesh();
            Maps.Add(id, overlay);
        }

        var camera = map.useCamera;
        float metersPerPixel = 2f * camera.orthographicSize / renderHeight;
        overlay.Update(corners, metersPerPixel);
        float visibleHeight = camera.transform.position.y - camera.nearClipPlane - 1f;
        var transform = Matrix4x4.Translate(new Vector3(0f, visibleHeight, 0f));
        commands.DrawMesh(overlay.Mesh, transform, material, 0, 0);
    }

    internal static Vector3[] UpdateRoute(Vector3 origin, Vector3 destination, float time)
    {
        origin.y = destination.y = RoadHeight;
        if (!EnsureRoadData())
            return corners;
        if ((origin - destination).sqrMagnitude <= ArrivalDistance * ArrivalDistance)
        {
            planned = false;
            corners = Array.Empty<Vector3>();
            return corners;
        }

        bool newDestination = !planned || (destination - lastDestination).sqrMagnitude > .25f;
        bool moved = (origin - lastOrigin).sqrMagnitude >= RepathDistance * RepathDistance;
        bool retry = corners.Length == 0 && time - lastQuery >= RetryInterval;
        if (!newDestination && !retry && (!moved || time - lastQuery < UpdateInterval))
            return corners;

        lastOrigin = origin;
        lastQuery = time;
        if (newDestination || !hasDestination)
        {
            lastDestination = destination;
            hasDestination = TrySnapToRoad(destination, DestinationSnapRadius, out roadDestination);
        }
        planned = true;
        if (path == null) path = new NavMeshPath();
        corners = hasDestination &&
            TrySnapToRoad(origin, OriginSnapRadius, out var start) &&
            NavMesh.CalculatePath(start, roadDestination, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete ? path.corners : Array.Empty<Vector3>();
        return corners;
    }

    private static bool TrySnapToRoad(Vector3 point, float radius, out Vector3 position)
    {
        bool found = NavMesh.SamplePosition(point, out var hit, radius, NavMesh.AllAreas);
        position = hit.position;
        return found && Mathf.Abs(position.y - RoadHeight) <= 1f;
    }

    private static bool EnsureRoadData()
    {
        if (roadInstance.valid) return true;
        if (loadFailed) return false;

        try
        {
            if (!roadData)
            {
                string resource = BundleForPlatform(Application.platform);
                using var input = typeof(LegacyRoadNavigation).Assembly.GetManifestResourceStream(resource);
                if (input == null) throw new InvalidDataException("Road NavMesh resource is missing.");
                using var buffer = new MemoryStream();
                input.CopyTo(buffer);
                var bundle = AssetBundle.LoadFromMemory(buffer.ToArray());
                if (!bundle) throw new InvalidDataException("Road NavMesh bundle could not be loaded.");
                try
                {
                    roadData = bundle.LoadAsset<NavMeshData>(AssetPath);
                }
                finally
                {
                    bundle.Unload(false);
                }
            }
            if (!roadData) throw new InvalidDataException("Road NavMesh asset could not be loaded.");
            roadInstance = NavMesh.AddNavMeshData(roadData);
            if (!roadInstance.valid) throw new InvalidDataException("Road NavMesh could not be registered.");
            return true;
        }
        catch (Exception error)
        {
            loadFailed = true;
            BigCityLegacyPlugin.Log?.LogWarning($"GPS route unavailable: {error.Message}");
            return false;
        }
    }

    internal static void Clear()
    {
        planned = false;
        hasDestination = false;
        corners = Array.Empty<Vector3>();
        if (roadInstance.valid) roadInstance.Remove();
    }

    internal static void ReleaseMap(MiniMap_Render map)
    {
        int id = map.GetInstanceID();
        if (Maps.TryGetValue(id, out var overlay))
        {
            UnityEngine.Object.Destroy(overlay.Mesh);
            Maps.Remove(id);
        }
        if (Maps.Count != 0) return;
        Clear();
        if (material) UnityEngine.Object.Destroy(material);
        material = null;
    }
}
