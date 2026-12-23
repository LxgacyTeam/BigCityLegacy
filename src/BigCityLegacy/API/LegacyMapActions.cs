using System;
using System.Collections.Generic;
using BigCityLegacy.Api;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

internal sealed partial class LegacyGameActions
{
    private void CheckMap()
    {
        owner.Check();
        if (owner.IsDedicatedServer) throw new InvalidOperationException("Map markers are client-side.");
    }

    public bool TryGetUserWaypoint(out Vector3 position)
    {
        owner.Check();
        var marker = MiniMap_Icon.globalUserPoint;
        if (!owner.IsDedicatedServer && marker && marker.isActiveAndEnabled)
        {
            position = marker.position;
            return true;
        }
        position = default;
        return false;
    }

    public bool TrySetUserWaypoint(Vector3 position)
    {
        owner.Check();
        Validate(position, Quaternion.identity);
        var marker = MiniMap_Icon.globalUserPoint;
        if (owner.IsDedicatedServer || !marker || !marker.gameObject.activeInHierarchy) return false;
        marker.transform.position = position;
        marker.enabled = true;
        return true;
    }

    public IDisposable AddMapMarker(Vector3 position, Color color, string label = null, Sprite icon = null, bool route = false)
    {
        CheckMap();
        Validate(position, Quaternion.identity);
        Finite(color.r); Finite(color.g); Finite(color.b); Finite(color.a);
        if (!icon && MiniMap_Icon.globalUserPoint) icon = MiniMap_Icon.globalUserPoint.spriteTexture;
        if (!icon) throw new InvalidOperationException("The default map icon is unavailable. Wait for the map or supply a sprite.");
        var node = new GameObject("BCL plugin map marker");
        node.SetActive(false);
        node.transform.position = position;
        var marker = node.AddComponent<LegacyPluginMapMarker>();
        marker.Owner = owner;
        var native = node.AddComponent<MiniMap_Icon>();
        native.spriteTexture = icon;
        native.color = color;
        native.infoText = label ?? "";
        native.ShowTextOnMap = !string.IsNullOrWhiteSpace(label);
        owner.Track(marker);
        if (route) LegacyPluginMapMarker.Routes.Add(marker);
        node.SetActive(true);
        return marker;
    }

    public ILegacyMapCheckpoint AddMapCheckpoint(Vector3 position, Quaternion rotation, float radius = 12f,
        bool finish = false, bool showIcon = true, bool showEventPoint = true, Action collected = null)
    {
        CheckMap();
        Validate(position, rotation);
        LegacyPluginMapCheckpoint.ValidateRadius(radius);
        string name = finish ? "RaceStrelka_Finish" : "RaceStrelka";
        var template = LegacyPluginMapCheckpoint.FindTemplate(name);
        if (!template) throw new InvalidOperationException("Race checkpoint prefab is unavailable: " + name);

        var node = new GameObject("BCL plugin checkpoint");
        node.SetActive(false);
        node.transform.SetPositionAndRotation(position, rotation);
        var visual = Object.Instantiate(template, node.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour is RaceDirection || behaviour is RaceSpawnPoint || behaviour is MiniMap_Icon)
                behaviour.enabled = false;
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        var direction = visual.GetComponentInChildren<RaceDirection>(true);
        if (direction && direction.rotByDirection) direction.rotByDirection.gameObject.SetActive(showIcon && !finish);
        if (finish && !showIcon)
        {
            var renderer = visual.GetComponent<MeshRenderer>();
            var normal = LegacyPluginMapCheckpoint.FindTemplate("RaceStrelka");
            var beam = normal ? normal.GetComponent<MeshFilter>() : null;
            var filter = visual.GetComponent<MeshFilter>();
            if (renderer && beam && filter)
            {
                filter.sharedMesh = beam.sharedMesh;
                var materials = renderer.sharedMaterials;
                if (materials.Length > 0) renderer.sharedMaterials = new[] { materials[0] };
            }
        }
        if (!showEventPoint)
        {
            foreach (var child in visual.GetComponentsInChildren<Transform>(true))
                if (child != visual.transform && (child.name == "Event Point" || child.name == "RaceEvent" ||
                    child.GetComponent<RaceSpawnPoint>())) child.gameObject.SetActive(false);
        }
        var checkpoint = node.AddComponent<LegacyPluginMapCheckpoint>();
        checkpoint.Initialize(owner, visual.transform, radius, collected);
        owner.Track(checkpoint);
        node.SetActive(true);
        return checkpoint;
    }
}

internal sealed class LegacyPluginMapMarker : MonoBehaviour, IDisposable
{
    internal static readonly List<LegacyPluginMapMarker> Routes = new List<LegacyPluginMapMarker>();
    internal LegacyPluginContext Owner;
    private bool disposed;

    internal static bool TryGetRoute(out Vector3 destination)
    {
        for (int i = Routes.Count - 1; i >= 0; i--)
        {
            var marker = Routes[i];
            if (!marker || !marker.isActiveAndEnabled) continue;
            destination = marker.transform.position;
            return true;
        }
        destination = default;
        return false;
    }

    internal static void SetLabel(MiniMap_Icon marker, Image image)
    {
        if (!marker.GetComponent<LegacyPluginMapMarker>() || !marker.ShowTextOnMap) return;
        var label = image.GetComponentInChildren<Text>(true);
        if (!label)
        {
            var node = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            node.transform.SetParent(image.transform, false);
            label = node.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.fontSize = 14;
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(1f, .5f);
            label.rectTransform.pivot = new Vector2(0f, .5f);
            label.rectTransform.anchoredPosition = new Vector2(4, 0);
            label.rectTransform.sizeDelta = new Vector2(160, 24);
        }
        label.supportRichText = false;
        label.raycastTarget = false;
        label.color = marker.color;
        label.text = marker.infoText;
        label.gameObject.SetActive(true);
    }

    public void Dispose()
    {
        LegacyPluginApiHost.CheckThread();
        if (disposed || !this) return;
        disposed = true;
        gameObject.SetActive(false);
        OnDestroy();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        Routes.Remove(this);
        Owner?.Untrack(this);
        Owner = null;
    }
}

internal sealed class LegacyPluginMapCheckpoint : MonoBehaviour, ILegacyMapCheckpoint
{
    private LegacyPluginContext owner;
    private Transform visual;
    private Vector3 nativeScale;
    private float radius;
    private Action collected;
    private bool disposed;

    internal static GameObject FindTemplate(string name)
    {
        foreach (var link in Resources.LoadAll<LinkResource>("RaceObjects"))
            if (link && link.resource is GameObject prefab && prefab.name == name) return prefab;
        foreach (var prefab in Resources.FindObjectsOfTypeAll<GameObject>())
            if (prefab.name == name && !prefab.scene.IsValid()) return prefab;
        foreach (var point in Resources.FindObjectsOfTypeAll<RaceDirection>())
            if ((point.name == name || point.name == name + "(Clone)") &&
                point.GetComponentsInParent<LegacyPluginMapCheckpoint>(true).Length == 0) return point.gameObject;
        return null;
    }

    internal static void ValidateRadius(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
            throw new ArgumentOutOfRangeException(nameof(value), "Radius must be positive and finite.");
    }

    internal void Initialize(LegacyPluginContext context, Transform root, float meters, Action callback)
    {
        owner = context;
        visual = root;
        nativeScale = root.localScale;
        collected = callback;
        Radius = meters;
    }

    public float Radius
    {
        get => radius;
        set
        {
            LegacyPluginApiHost.CheckThread();
            if (disposed) throw new ObjectDisposedException(nameof(LegacyPluginMapCheckpoint));
            ValidateRadius(value);
            radius = value;
            float scale = radius / LegacyRaceCheckpointTrigger.DefaultRadius;
            visual.localScale = new Vector3(nativeScale.x * scale, nativeScale.y, nativeScale.z * scale);
        }
    }

    private void Update()
    {
        var input = InputControl.GetFirstUser();
        var control = input ? input.currentOrParent : null;
        if (!control || !control.isAlive || (control.body_pos - transform.position).sqrMagnitude > radius * radius)
            return;
        var callback = collected;
        var context = owner;
        Dispose();
        try { callback?.Invoke(); }
        catch (Exception ex) { context?.Logger.LogError(ex); }
    }

    public void Dispose()
    {
        LegacyPluginApiHost.CheckThread();
        if (disposed || !this) return;
        disposed = true;
        gameObject.SetActive(false);
        OnDestroy();
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        disposed = true;
        owner?.Untrack(this);
        owner = null;
        collected = null;
    }
}
