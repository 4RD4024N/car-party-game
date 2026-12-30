using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>
    /// Rocks as frost splits them: a body bounded by a few planes, its edges worn round, the light on it that of the planes. Many in one mesh; each hands back its
    /// outline over the ground, for a solid that is where the rock is seen.
    /// </summary>
    public sealed class FlagRock
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();

        /// <summary>One rock.</summary>
        /// <param name="foot">Where it stands.</param>
        /// <param name="half">Half its width, its height over the ground, half its depth.</param>
        /// <param name="block">0 a boulder, 1 a squared pillar.</param>
        /// <param name="worn">How round its edges are (0.05 sharp, 0.3 a river stone).</param>
        public Vector2[] Add(Vector3 foot, Vector3 half, float yaw, int seed, float block = 0.6f, float worn = 0.1f, int around = 22, int up = 11, float sunk = 0.6f)
        {
            var random = new System.Random(seed * 7919 + 13);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            // planes round a body of half size one, its middle at 0
            var planes = new List<(Vector3 n, float d)>();
            void Plane(Vector3 n, float d) => planes.Add((n.normalized, d));
            int sides = 5 + random.Next(3);
            float turn = Next(0f, 1f);
            for (int i = 0; i < sides; i++)
            {
                float a = (i + turn + Next(-0.22f, 0.22f)) * Mathf.PI * 2f / sides;
                Plane(new Vector3(Mathf.Cos(a), Next(0.02f, 0.5f) * (1f - block * 0.85f), Mathf.Sin(a)), Next(0.78f, 1f));
            }
            Plane(new Vector3(Next(-0.25f, 0.25f), 1f, Next(-0.25f, 0.25f)), 0.94f);
            for (int i = 0; i < 6; i++)
            {
                float a = Next(0f, Mathf.PI * 2f), rise = Next(0.5f, 1.4f);
                Plane(new Vector3(Mathf.Cos(a), rise, Mathf.Sin(a)), Next(0.86f, 1.12f) * Mathf.Lerp(0.92f, 1.12f, block));
            }
            float power = 1f / Mathf.Max(0.02f, worn);
            var q = Quaternion.Euler(0f, yaw, 0f);
            // the body's middle: half.y is all it shows, sunk metres go under
            float tall = (half.y + sunk) * 0.5f, middle = half.y - tall;
            var size = new Vector3(half.x, tall, half.z);
            float Field(Vector3 u, out Vector3 normal)
            {
                float sum = 0f;
                normal = Vector3.zero;
                foreach (var (n, d) in planes)
                {
                    float f = Vector3.Dot(n, u) / d;
                    if (f <= 0f) continue;
                    float w = Mathf.Pow(f, power);
                    sum += w;
                    normal += n * (w / (f * d));
                }
                return Mathf.Pow(sum, 1f / power);
            }
            int from = vertices.Count;
            for (int j = 0; j <= up; j++)
            {
                // from under the ground to the top, rows closer where the top turns over
                float v = j / (float)up, lift = Mathf.Lerp(-0.42f * Mathf.PI, 0.5f * Mathf.PI, v);
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2f / around + (j % 2) * 0.5f * Mathf.PI * 2f / around * (j == up ? 0f : 1f);
                    var u = new Vector3(Mathf.Cos(a) * Mathf.Cos(lift), Mathf.Sin(lift), Mathf.Sin(a) * Mathf.Cos(lift));
                    float r = 1f / Mathf.Max(0.2f, Field(u, out var n));
                    var p = Vector3.Scale(u * r, size);
                    // shallow joints across it
                    var world = foot + q * p;
                    float joint = 1f - Mathf.Abs(2f * Mathf.PerlinNoise((world.x + world.z * 0.4f) / 2.1f + seed, world.y / 2.7f + seed * 0.37f) - 1f);
                    p *= 1f - 0.05f * Mathf.Pow(joint, 6f);
                    vertices.Add(foot + q * (p + Vector3.up * middle));
                    normals.Add(q * new Vector3(n.x / size.x, n.y / size.y, n.z / size.z).normalized);
                    uvs.Add(new Vector2(a * (half.x + half.z) * 0.5f, p.y));
                }
            }
            int row = around + 1;
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int a = from + j * row + i, b = a + 1, c = a + row, d = c + 1;
                    if (j % 2 == 0) { triangles.AddRange(new[] { a, c, b }); if (j < up - 1) triangles.AddRange(new[] { b, c, d }); }
                    else { triangles.AddRange(new[] { a, c, d }); triangles.AddRange(new[] { a, d, b }); }
                }
            // its outline a bumper's height over the ground
            float at = (Mathf.Min(0.6f, half.y * 0.5f) - middle) / tall;
            return Enumerable.Range(0, 9).Select(i =>
            {
                float a = i * Mathf.PI * 2f / 9f, low = 0f, high = 2f;
                for (int k = 0; k < 14; k++)
                {
                    float r = (low + high) * 0.5f;
                    if (Field(new Vector3(Mathf.Cos(a) * r, at, Mathf.Sin(a) * r), out _) < 1f) low = r; else high = r;
                }
                var p = foot + q * Vector3.Scale(new Vector3(Mathf.Cos(a) * low, 0f, Mathf.Sin(a) * low), size);
                return new Vector2(p.x, p.z);
            }).ToArray();
        }

        /// <summary>
        /// A rock along X with a way through it: the way (half width, height) is kept clear, its lips worn round; beds stand out of its flanks.
        /// </summary>
        public void Arch(Vector3 foot, float half, Vector2 way, Func<float, Vector2> body, float bed, int seed, int along = 18, int inside = 26)
        {
            int outside = inside, from = vertices.Count, n = inside + outside;
            for (int i = 0; i <= along; i++)
            {
                float t = i / (float)along * 2f - 1f, x = Mathf.Sign(t) * half * (1f - Mathf.Pow(1f - Mathf.Abs(t), 1.35f)), lip = Mathf.Pow(Mathf.Abs(t), 9f);
                var outer = body(x);
                for (int j = 0; j <= n; j++)
                {
                    Vector3 p;
                    if (j <= inside)
                    {
                        float a = Mathf.PI * (1f - j / (float)inside), c = Mathf.Cos(a), s = Mathf.Sin(a), rough = 0.35f * Mathf.PerlinNoise(x / 2.3f + seed, j / 3f) + 0.7f * lip;
                        p = new Vector3(x, (way.y + rough) * Mathf.Pow(Mathf.Max(0f, s), 0.6f), (way.x + rough) * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.6f));
                    }
                    else
                    {
                        float a = Mathf.PI * (j - inside) / outside, c = Mathf.Cos(a), s = Mathf.Sin(a);
                        float w = Mathf.Lerp(outer.x, way.x + 1.25f, lip), h = Mathf.Lerp(outer.y, way.y + 1.4f, lip);
                        p = new Vector3(x, h * Mathf.Pow(Mathf.Max(0f, s), 0.72f), w * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.72f));
                        float lump = Mathf.PerlinNoise(x / 4.2f + seed, p.y / 3.6f + p.z / 5f + 20f) - 0.5f, step = Mathf.Repeat(p.y / bed + 0.5f * Mathf.PerlinNoise(x / 6f, p.z / 6f + seed), 1f);
                        float ledge = Mathf.SmoothStep(0f, 1f, Mathf.Min(step * 1.25f, (1f - step) * 6f));
                        p += new Vector3(0f, p.y, p.z).normalized * ((1f - lip) * (lump * 1.5f + (ledge - 0.6f) * 0.75f * Mathf.Abs(c)));
                    }
                    vertices.Add(foot + p);
                    normals.Add(Vector3.zero);
                    uvs.Add(new Vector2(x, j * 0.8f));
                }
            }
            int row = n + 1;
            for (int i = 0; i < along; i++)
                for (int j = 0; j < n; j++)
                {
                    int a = from + i * row + j, b = a + 1, c = a + row, d = c + 1;
                    foreach (var (p, q, r) in (i + j) % 2 == 0 ? new[] { (a, b, d), (a, d, c) } : new[] { (a, b, c), (b, d, c) })
                    {
                        // the face counts for as much of its corners' light as it is large
                        var face = Vector3.Cross(vertices[q] - vertices[p], vertices[r] - vertices[p]);
                        triangles.AddRange(new[] { p, q, r });
                        foreach (int k in new[] { p, q, r }) normals[k] += face;
                    }
                }
            // its two ends: from the way's lip across to the outside's
            foreach (int i in new[] { 0, along })
                for (int j = 0; j < inside; j++)
                {
                    int a = from + i * row + j, b = a + 1, c = from + i * row + n - j, d = c - 1;
                    foreach (var (p, q, r) in i == 0 ? new[] { (a, d, b), (a, c, d) } : new[] { (a, b, d), (a, d, c) })
                    {
                        var face = Vector3.Cross(vertices[q] - vertices[p], vertices[r] - vertices[p]);
                        triangles.AddRange(new[] { p, q, r });
                        foreach (int k in new[] { p, q, r }) normals[k] += face;
                    }
                }
            // which way round it came out: the crown looks up
            int crown = from + (along / 2) * row + inside + outside / 2;
            if (normals[crown].y < 0f)
            {
                for (int k = triangles.Count - along * n * 6 - inside * 12; k < triangles.Count; k += 3) (triangles[k], triangles[k + 1]) = (triangles[k + 1], triangles[k]);
                for (int k = from; k < vertices.Count; k++) normals[k] = -normals[k];
            }
            for (int k = from; k < vertices.Count; k++) normals[k] = normals[k].normalized;
        }

        public Mesh Loose(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles) = (vertices.ToArray(), normals.ToArray(), uvs.ToArray(), triangles.ToArray());
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
