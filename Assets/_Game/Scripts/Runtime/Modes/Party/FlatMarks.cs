using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Flat rectangles on the ground (streets, lines, zebras, parking bays) gathered into one mesh per colour: thousands
    /// of marks, few draws. Add them, then <see cref="Build"/> once.
    /// </summary>
    public sealed class FlatMarks
    {
        readonly Dictionary<Color32, (List<Vector3> vertices, List<int> triangles)> byColor = new();

        public void Add(Color color, Vector3 middle, float sizeX, float sizeZ, float yaw = 0f)
        {
            if (!byColor.TryGetValue(color, out var mesh)) byColor[color] = mesh = (new List<Vector3>(), new List<int>());
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 x = turn * Vector3.right * sizeX * 0.5f, z = turn * Vector3.forward * sizeZ * 0.5f;
            int first = mesh.vertices.Count;
            mesh.vertices.Add(middle - x - z);
            mesh.vertices.Add(middle - x + z);
            mesh.vertices.Add(middle + x + z);
            mesh.vertices.Add(middle + x - z);
            mesh.triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
        }

        public void Build(Transform parent)
        {
            foreach (var (color, (vertices, triangles)) in byColor)
            {
                var mesh = new Mesh { name = "FlatMarks", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                var normals = new Vector3[vertices.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.normals = normals;
                mesh.RecalculateBounds();
                var go = new GameObject("FlatMarks");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ArenaKit.Lit(color);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
