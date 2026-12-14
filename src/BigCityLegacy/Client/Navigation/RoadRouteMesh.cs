using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class RoadRouteMesh
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();
    private readonly List<Color32> colors = new List<Color32>();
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
        AddStroke(corners, 2.8f * metersPerPixel, new Color32(44, 32, 13, 255));
        AddStroke(corners, 1.65f * metersPerPixel, new Color32(255, 201, 60, 255));
        Mesh.Clear();
        Mesh.SetVertices(vertices);
        Mesh.SetColors(colors);
        Mesh.SetTriangles(triangles, 0);
    }

    private void AddStroke(Vector3[] corners, float radius, Color32 color)
    {
        var from = Flatten(corners[0]);
        AddJoin(from, radius, color);
        for (int i = 1; i < corners.Length; i++)
        {
            var to = Flatten(corners[i]);
            var direction = to - from;
            if (direction.sqrMagnitude < .0001f) continue;

            var side = Vector3.Cross(Vector3.up, direction).normalized * radius;
            int first = vertices.Count;
            AddVertex(from + side, color);
            AddVertex(from - side, color);
            AddVertex(to + side, color);
            AddVertex(to - side, color);
            AddTriangle(first, first + 1, first + 2);
            AddTriangle(first + 2, first + 1, first + 3);
            AddJoin(to, radius, color);
            from = to;
        }
    }

    private void AddJoin(Vector3 point, float radius, Color32 color)
    {
        const int steps = 8;
        int center = vertices.Count;
        AddVertex(point, color);
        for (int i = 0; i < steps; i++)
        {
            float angle = i * 2f * Mathf.PI / steps;
            AddVertex(point + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, color);
            AddTriangle(center, center + 1 + i, center + 1 + (i + 1) % steps);
        }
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
