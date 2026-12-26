using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Lit dressing the dyno halls share, each piece one mesh and one draw: strings of bulbs, light rings.</summary>
    public class DynoDress : MonoBehaviour
    {
        Mesh mesh;

        void OnDestroy() => Destroy(mesh);

        /// <summary>A sagging string from a to b (world) with a bulb every <paramref name="step"/> metres</summary>
        public static void Bulbs(Transform parent, Vector3 a, Vector3 b, float sag, float step, Color colour, float brightness)
        {
            var points = new List<Vector3>();
            var wire = new List<int>();
            var glass = new List<int>();
            int count = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(a, b) / step));
            Vector3 At(float t) => Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t));
            Vector3 side = Vector3.Cross(Vector3.up, (b - a).normalized);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = At(i / (float)count), q = At((i + 1f) / count);
                Prism(points, wire, p, q, side, 0.025f);
                if (i > 0) Bulb(points, glass, p + Vector3.down * 0.14f, 0.1f);
            }
            Build(parent, "BulbString", points, wire, glass, ArenaKit.Fade(new Color(0.05f, 0.045f, 0.05f, 1f)), ArenaKit.Glow(colour, brightness));
        }

        /// <summary>A flat ring of light facing down, its middle at <paramref name="centre"/> (world)</summary>
        public static void Ring(Transform parent, Vector3 centre, float radius, float width, Color colour, float brightness)
        {
            const int Sides = 72;
            var points = new List<Vector3>();
            var glass = new List<int>();
            for (int i = 0; i <= Sides; i++)
            {
                float turn = i * Mathf.PI * 2f / Sides;
                var away = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                points.Add(centre + away * (radius - width * 0.5f));
                points.Add(centre + away * (radius + width * 0.5f));
                if (i == Sides) break;
                int k = i * 2;
                glass.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            Build(parent, "LightRing", points, null, glass, null, ArenaKit.Glow(colour, brightness));
        }

        static void Prism(List<Vector3> points, List<int> into, Vector3 p, Vector3 q, Vector3 side, float r)
        {
            int k = points.Count;
            Vector3 up = Vector3.up * r;
            foreach (var end in new[] { p, q })
            {
                points.Add(end + up);
                points.Add(end - up * 0.6f + side * r);
                points.Add(end - up * 0.6f - side * r);
            }
            for (int i = 0; i < 3; i++)
            {
                int j = (i + 1) % 3;
                into.AddRange(new[] { k + i, k + j, k + 3 + i, k + 3 + i, k + j, k + 3 + j });
            }
        }

        static void Bulb(List<Vector3> points, List<int> into, Vector3 at, float r)
        {
            const int Sides = 8, Rows = 3;
            int k = points.Count;
            points.Add(at + Vector3.up * r);
            for (int row = 1; row <= Rows; row++)
                for (int i = 0; i < Sides; i++)
                {
                    float down = row * Mathf.PI / (Rows + 1), turn = i * Mathf.PI * 2f / Sides;
                    points.Add(at + new Vector3(Mathf.Cos(turn) * Mathf.Sin(down), Mathf.Cos(down), Mathf.Sin(turn) * Mathf.Sin(down)) * r);
                }
            int foot = points.Count;
            points.Add(at + Vector3.down * r);
            for (int i = 0; i < Sides; i++)
            {
                int j = (i + 1) % Sides;
                into.AddRange(new[] { k, k + 1 + j, k + 1 + i });
                for (int row = 0; row < Rows - 1; row++)
                {
                    int p = k + 1 + row * Sides, q = p + Sides;
                    into.AddRange(new[] { p + i, p + j, q + i, q + i, p + j, q + j });
                }
                into.AddRange(new[] { foot, foot - Sides + i, foot - Sides + j });
            }
        }

        static void Build(Transform parent, string name, List<Vector3> points, List<int> wire, List<int> glass, Material dark, Material lit)
        {
            var go = new GameObject(name);
            go.transform.position = points[0];
            go.transform.SetParent(parent, true);
            for (int i = points.Count - 1; i >= 0; i--) points[i] = go.transform.InverseTransformPoint(points[i]);
            var made = new Mesh { name = name, subMeshCount = wire == null ? 1 : 2 };
            made.SetVertices(points);
            made.SetTriangles(glass, 0);
            if (wire != null) made.SetTriangles(wire, 1);
            made.RecalculateNormals();
            go.AddComponent<DynoDress>().mesh = made;
            go.AddComponent<MeshFilter>().sharedMesh = made;
            var shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterials = wire == null ? new[] { lit } : new[] { lit, dark };
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = false;
        }
    }
}
