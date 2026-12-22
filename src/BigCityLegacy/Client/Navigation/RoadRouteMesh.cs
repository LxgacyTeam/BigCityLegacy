using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class RoadRouteMesh
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();
    private readonly List<Color32> colors = new List<Color32>();
    private static readonly Vector3[] RoundJoin = BuildRoundJoin();
    private Vector3[] lastCorners;
    private float lastScale;
    internal readonly Mesh Mesh = new Mesh { name = "BCL GPS route", indexFormat = IndexFormat.UInt32 };

    internal void Update(Vector3[] corners, float metersPerPixel)
    {
        if (ReferenceEquals(corners, lastCorners) && Mathf.Abs(metersPerPixel - lastScale) < lastScale * .05f)
            return;

        lastCorners = corners;
        lastScale = metersPerPixel;
        vertices.Clear();
        triangles.Clear();
        colors.Clear();
        float feather = .65f * metersPerPixel;
        AddStroke(corners, 5.6f * metersPerPixel, feather, new Color32(44, 32, 13, 255));
        AddStroke(corners, 3.3f * metersPerPixel, feather, new Color32(255, 201, 60, 255));
        Mesh.Clear();
        Mesh.SetVertices(vertices);
        Mesh.SetColors(colors);
        Mesh.SetTriangles(triangles, 0);
    }

    private void AddStroke(Vector3[] corners, float radius, float feather, Color32 color)
    {
        float inner = radius - feather, outer = radius + feather;
        var clear = new Color32(color.r, color.g, color.b, 0);
        var from = Flatten(corners[0]);
        AddJoin(from, inner, outer, color, clear);
        for (int i = 1; i < corners.Length; i++)
        {
            var to = Flatten(corners[i]);
            var direction = to - from;
            if (direction.sqrMagnitude < .0001f) continue;

            var side = Vector3.Cross(Vector3.up, direction).normalized;
            var near = side * inner;
            var far = side * outer;
            int first = vertices.Count;
            AddVertex(from + far, clear);
            AddVertex(from + near, color);
            AddVertex(from - near, color);
            AddVertex(from - far, clear);
            AddVertex(to + far, clear);
            AddVertex(to + near, color);
            AddVertex(to - near, color);
            AddVertex(to - far, clear);
            for (int band = first; band < first + 3; band++)
            {
                AddTriangle(band, band + 1, band + 4);
                AddTriangle(band + 4, band + 1, band + 5);
            }
            AddJoin(to, inner, outer, color, clear);
            from = to;
        }
    }

    private void AddJoin(Vector3 point, float inner, float outer, Color32 color, Color32 clear)
    {
        int center = vertices.Count;
        AddVertex(point, color);
        for (int i = 0; i < RoundJoin.Length; i++)
        {
            AddVertex(point + RoundJoin[i] * inner, color);
            AddVertex(point + RoundJoin[i] * outer, clear);
            int current = center + 1 + i * 2;
            int next = center + 1 + (i + 1) % RoundJoin.Length * 2;
            AddTriangle(center, current, next);
            AddTriangle(current, current + 1, next);
            AddTriangle(next, current + 1, next + 1);
        }
    }

    private static Vector3[] BuildRoundJoin()
    {
        var points = new Vector3[24];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = i * 2f * Mathf.PI / points.Length;
            points[i] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
        return points;
    }

    private void AddVertex(Vector3 vertex, Color32 color)
    {
        vertices.Add(vertex);
        colors.Add(color);
    }

    private void AddTriangle(int a, int b, int c)
    {
        triangles.Add(a);
        triangles.Add(b);
        triangles.Add(c);
    }

    private static Vector3 Flatten(Vector3 point) => new Vector3(point.x, 0f, point.z);
}
