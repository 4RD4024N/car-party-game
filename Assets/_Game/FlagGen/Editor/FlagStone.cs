using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.FlagGen.EditorTools
{
    /// <summary>Masonry: faces with a picture laid over them in metres, for walls and bridges built of stone (a coat's corner colours carry no picture).</summary>
    public sealed class FlagStone
    {
        readonly List<Vector3> vertices = new(), normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> triangles = new();
        readonly float tile;

        public FlagStone(float tile = 1f) => this.tile = tile;

        /// <summary>A flat face looking along <paramref name="to"/>, the picture upright on it.</summary>
        public void Face(Vector3 to, params Vector3[] p)
        {
            var n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            if (Vector3.Dot(n, to) < 0f) { Array.Reverse(p); n = -n; }
            n.Normalize();
            var right = Mathf.Abs(n.y) > 0.8f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
            var up = Vector3.Cross(n, right);
            int from = vertices.Count;
            foreach (var v in p)
            {
                vertices.Add(v);
                normals.Add(n);
                uvs.Add(new Vector2(Vector3.Dot(v, right), Vector3.Dot(v, up)) / tile);
            }
            for (int i = 1; i < p.Length - 1; i++) triangles.AddRange(new[] { from, from + i, from + i + 1 });
        }

        public void Box(Vector3 middle, Vector3 size, Quaternion? turn = null, float taper = 0f)
        {
            var q = turn ?? Quaternion.identity;
            Vector3 P(int x, int y, int z) => middle + q * Vector3.Scale(new Vector3(x * (y > 0 ? 1f - taper : 1f), y, z * (y > 0 ? 1f - taper : 1f)), size * 0.5f);
            foreach (int k in new[] { -1, 1 })
            {
                Face(q * Vector3.right * k, P(k, -1, -1), P(k, 1, -1), P(k, 1, 1), P(k, -1, 1));
                Face(q * Vector3.forward * k, P(-1, -1, k), P(-1, 1, k), P(1, 1, k), P(1, -1, k));
            }
            Face(Vector3.up, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
        }

        /// <summary>A wall round a closed line (or along an open one): from <paramref name="low"/> under each point up to <paramref name="high"/> over it.</summary>
        public void Wall(Vector2[] line, bool closed, float thick, Func<Vector2, float> foot, float low, float high, float lean = 0.06f)
        {
            int n = line.Length;
            var side = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = line[closed ? (i + n - 1) % n : Mathf.Max(0, i - 1)], b = line[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)], d = (b - a).normalized;
                side[i] = new Vector2(d.y, -d.x) * (thick * 0.5f);
            }
            float along = 0f;
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int j = (i + 1) % n;
                float next = along + Vector2.Distance(line[i], line[j]);
                foreach (int k in new[] { -1, 1 })
                {
                    Vector3 P(int c, bool up)
                    {
                        var q = line[c] + side[c] * k * (up ? 1f - lean / thick * 2f : 1f + lean / thick * 2f);
                        return new Vector3(q.x, foot(line[c]) + (up ? high : low), q.y);
                    }
                    Vector3 p0 = P(i, false), p1 = P(i, true), p2 = P(j, true), p3 = P(j, false);
                    int from = vertices.Count;
                    vertices.AddRange(new[] { p0, p1, p2, p3 });
                    foreach (int c in new[] { i, i, j, j }) normals.Add(new Vector3(side[c].x * k, 0f, side[c].y * k).normalized);
                    uvs.AddRange(new[] { new Vector2(along, low), new Vector2(along, high), new Vector2(next, high), new Vector2(next, low) }.Select(u => u / tile));
                    bool front = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normals[from]) > 0f;
                    triangles.AddRange(front ? new[] { from, from + 1, from + 2, from, from + 2, from + 3 } : new[] { from, from + 2, from + 1, from, from + 3, from + 2 });
                }
                Vector2 l0 = line[i] - side[i], l1 = line[i] + side[i], m0 = line[j] - side[j], m1 = line[j] + side[j];
                float y0 = foot(line[i]) + high, y1 = foot(line[j]) + high;
                Face(Vector3.up, new Vector3(l0.x, y0, l0.y), new Vector3(l1.x, y0, l1.y), new Vector3(m1.x, y1, m1.y), new Vector3(m0.x, y1, m0.y));
                along = next;
            }
        }

        public Mesh Loose(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            (mesh.vertices, mesh.normals, mesh.uv, mesh.triangles) = (vertices.ToArray(), normals.ToArray(), uvs.ToArray(), triangles.ToArray());
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------- pictures ----------

        /// <summary>Stones fitted together, each its own shade, dark in the joints. <paramref name="across"/> × <paramref name="up"/> of them in a tile; wraps.</summary>
        public static Texture2D Rubble(string path, int size, int across, int up, Color a, Color b, Color joint, float wide, float jitter = 0.75f) => PitchGen.EditorTools.PitchKit.Picture(path, size, size, true, (u, v) =>
        {
            float x = u * across, y = v * up, first = 9f, second = 9f, dice = 0f;
            for (int j = -1; j <= 1; j++)
                for (int i = -2; i <= 2; i++)
                {
                    int cy = Mathf.FloorToInt(y) + j, cx = Mathf.FloorToInt(x) + i, wx = (cx % across + across) % across, wy = (cy % up + up) % up;
                    float h1 = Hash(wx, wy), h2 = Hash(wx + 31, wy + 17), h3 = Hash(wx + 7, wy + 53);
                    float dx = cx + (wy % 2) * 0.5f + 0.5f + (h1 - 0.5f) * jitter * 0.8f - x, dy = (cy + 0.5f + (h2 - 0.5f) * jitter * 0.4f - y) * 1.15f;
                    // rounded squares fit closer than circles
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 3f) + Mathf.Pow(Mathf.Abs(dy), 3f), 1f / 3f);
                    if (d < first) { second = first; first = d; dice = h3; }
                    else if (d < second) second = d;
                }
            float gap = Mathf.Clamp01((second - first) / wide);
            float grain = 0.93f + 0.14f * Mathf.PerlinNoise(u * 41f + dice * 90f, v * 41f);
            // light catches the upper edge of each stone
            return Color.Lerp(joint, Color.Lerp(a, b, dice) * grain, Mathf.SmoothStep(0f, 1f, gap));
        });

        public static float Hash(int x, int y) => Mathf.Repeat(Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.547f, 1f);
    }
}
