using System.Collections.Generic;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Three chevrons pointing along +z, flat on the ground: a boost pad's paint.</summary>
    public static class BoostPadMesh
    {
        static readonly Dictionary<(float, float), Mesh> Cache = new();

        public static Mesh Chevrons(float halfLength, float halfWidth)
        {
            if (Cache.TryGetValue((halfLength, halfWidth), out var cached) && cached) return cached;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int Count = 3;
            float thickness = halfLength * 2f / Count * 0.45f;
            for (int c = 0; c < Count; c++)
            {
                float tip = -halfLength + (c + 1) * halfLength * 2f / Count;
                float back = tip - halfWidth * 0.8f;
                // each arm a quad from the side at the back to the tip in the middle
                foreach (float side in new[] { -1f, 1f })
                {
                    int start = vertices.Count;
                    vertices.Add(new Vector3(side * halfWidth, 0f, back));
                    vertices.Add(new Vector3(0f, 0f, tip));
                    vertices.Add(new Vector3(0f, 0f, tip - thickness));
                    vertices.Add(new Vector3(side * halfWidth, 0f, back - thickness));
                    if (side < 0f) triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
                    else triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
                }
            }
            var mesh = new Mesh { name = "BoostPad" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            Cache[(halfLength, halfWidth)] = mesh;
            return mesh;
        }
    }
}
