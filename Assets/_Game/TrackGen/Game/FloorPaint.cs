using System.Collections.Generic;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Paint on level made ground, gathered into one mesh in the race tracks' paint. Points are (x, z) metres from the parent.
    /// What is added on a higher <see cref="layer"/> lies over the rest.
    /// </summary>
    public sealed class FloorPaint
    {
        public static readonly Color White = new(0.922f, 0.922f, 0.902f), Red = new(0.84f, 0.16f, 0.16f), Yellow = new(0.96f, 0.78f, 0.14f), Navy = new(0.11f, 0.17f, 0.28f),
            Teal = new(0.06f, 0.5f, 0.54f), Orange = new(0.95f, 0.44f, 0.1f), Dark = new(0.13f, 0.14f, 0.17f), Stone = new(0.7f, 0.71f, 0.69f);

        const float Over = 0.014f, Layer = 0.005f;

        /// <summary>0 the coloured fields, 1 lines on them, 2 what is on the lines.</summary>
        public int layer;
        /// <summary>The ground's height under what is added next (m).</summary>
        public float ground;

        readonly List<Vector3> vertices = new();
        readonly List<Color> colours = new();
        readonly List<int> triangles = new();

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
        {
            int first = vertices.Count;
            foreach (var p in new[] { a, b, c, d })
            {
                vertices.Add(new Vector3(p.x, ground + Over + layer * Layer, p.y));
                colours.Add(new Color(colour.linear.r, colour.linear.g, colour.linear.b, 0f));
            }
            // clockwise from above
            Vector2 u = c - a, v = d - b;
            bool clockwise = u.x * v.y - u.y * v.x < 0f;
            triangles.AddRange(clockwise ? new[] { first, first + 1, first + 2, first, first + 2, first + 3 } : new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
        }

        public void Rect(float x0, float x1, float z0, float z1, Color colour) =>
            Quad(new Vector2(x0, z0), new Vector2(x0, z1), new Vector2(x1, z1), new Vector2(x1, z0), colour);

        public void Line(Vector2 from, Vector2 to, float width, Color colour)
        {
            Vector2 side = Vector2.Perpendicular((to - from).normalized) * (width * 0.5f);
            Quad(from + side, to + side, to - side, from - side, colour);
        }

        public void Frame(float x0, float x1, float z0, float z1, float width, Color colour)
        {
            float h = width * 0.5f;
            Line(new Vector2(x0 - h, z0), new Vector2(x1 + h, z0), width, colour);
            Line(new Vector2(x0 - h, z1), new Vector2(x1 + h, z1), width, colour);
            Line(new Vector2(x0, z0 + h), new Vector2(x0, z1 - h), width, colour);
            Line(new Vector2(x1, z0 + h), new Vector2(x1, z1 - h), width, colour);
        }

        /// <summary>Blocks of two colours along a line, whole ones only.</summary>
        public void Blocks(Vector2 from, Vector2 to, float width, float block, Color a, Color b)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((to - from).magnitude / block));
            for (int i = 0; i < n; i++) Line(Vector2.Lerp(from, to, i / (float)n), Vector2.Lerp(from, to, (i + 1f) / n), width, i % 2 == 0 ? a : b);
        }

        /// <summary>A band round a middle, between two radii; pieces take turns between two colours.</summary>
        public void Ring(Vector2 middle, float inner, float outer, int pieces, Color a, Color b, float share = 1f)
        {
            int fine = Mathf.Max(1, Mathf.CeilToInt(64f / pieces));
            for (int i = 0; i < pieces; i++)
                for (int k = 0; k < fine; k++)
                {
                    float from = (i + share * k / fine) / pieces * Mathf.PI * 2f, to = (i + share * (k + 1) / fine) / pieces * Mathf.PI * 2f;
                    Vector2 d0 = new(Mathf.Cos(from), Mathf.Sin(from)), d1 = new(Mathf.Cos(to), Mathf.Sin(to));
                    Quad(middle + d0 * inner, middle + d0 * outer, middle + d1 * outer, middle + d1 * inner, i % 2 == 0 ? a : b);
                }
        }

        /// <summary>A chevron pointing along <paramref name="ahead"/>.</summary>
        public void Chevron(Vector2 at, Vector2 ahead, float half, float thick, Color colour)
        {
            Vector2 side = Vector2.Perpendicular(ahead);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector2 wing = at + side * (s * half) - ahead * (half * 0.8f);
                Quad(at, wing, wing - ahead * thick, at - ahead * thick, colour);
            }
        }

        /// <summary>Words lying on the ground, read by someone looking along <paramref name="ahead"/>.</summary>
        public static TextMesh Word(Transform parent, string name, Vector2 at, float ground, Vector2 ahead, string words, float height, Color colour)
        {
            var up = new Vector3(ahead.x, 0f, ahead.y);
            return RaceGateKit.Word(parent, name, new Vector3(at.x, ground + Over + Layer * 4f, at.y), Quaternion.LookRotation(Vector3.down, up), words, height, colour);
        }

        public Mesh Show(Transform parent, string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            if (!Application.isPlaying) mesh.hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            var normals = new Vector3[vertices.Count];
            System.Array.Fill(normals, Vector3.up);
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = RaceGateLook.Instance ? RaceGateLook.Instance.paint : null;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return mesh;
        }
    }
}
