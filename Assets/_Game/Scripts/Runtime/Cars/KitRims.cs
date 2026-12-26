using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// The garage's modelled rims (ArtSource/RealCars/rims.blend, gen_rims.py) from Resources/Rims, sized to a wheel: axle
    /// along X, outboard +X. A model is a face, standing where the tyre's outer edge is, and all share one barrel, which is
    /// stretched along the axle to the tyre's width.
    /// </summary>
    public static class KitRims
    {
        /// <summary>The rim style the models start at; those before are drawn by KitWheels.</summary>
        public const int FirstModel = 7;
        // garage order: new ones go to the end
        public static readonly string[] Ids = { "twin", "fork", "tri", "eight", "fivehole", "wire", "beadlock", "muscle" };

        const string Path = "Rims/rims", Barrel = "barrel";
        // as modelled (gen_rims.py): where tyre and rim meet, the outer flange along the axle, the well's radius
        const float Seat = 0.218f, Flange = 0.080f, Well = 0.194f;
        // the barrel beyond this keeps its shape, the part between stretches
        const float BarrelEnd = 0.045f;
        // a face is pressed flatter over a big caliper, but not past this; the rest it stands further out
        const float Flattest = 0.5f;

        class Part
        {
            public int slot;
            public readonly List<Vector3> points = new(), normals = new();
            public readonly List<int> triangles = new();
        }

        static readonly Dictionary<string, List<Part>> Models = new();

        public static bool Has(int style) => style >= FirstModel && style < FirstModel + Ids.Length;

        /// <summary>
        /// Adds the rim to a wheel. k: tyre radius over the modelled one; flange: the outer flange along the axle; rimR: where
        /// tyre and rim meet. Returns the well's radius.
        /// </summary>
        public static float Fit(KitMesh g, int style, float k, float flange, float rimR, KitWheels.Caliper cal)
        {
            float s = rimR / Seat;
            float end = Mathf.Min(BarrelEnd * k, flange * 0.6f), endScale = end / BarrelEnd;
            foreach (var part in Load(Barrel))
                Add(g, part, s, x =>
                {
                    float beyond = Mathf.Abs(x) - (Flange - BarrelEnd);
                    return beyond > 0f ? Mathf.Sign(x) * (flange - end + beyond * endScale) : x / (Flange - BarrelEnd) * (flange - end);
                });

            var face = Load(Ids[style - FirstModel]);
            float back = float.MaxValue;
            // the face's deepest point over the caliper
            foreach (var part in face)
                foreach (var p in part.points)
                {
                    float r = new Vector2(p.y, p.z).magnitude * s;
                    if (cal.has && r > cal.rMin * 0.95f && r < cal.rMax * 1.03f) back = Mathf.Min(back, p.x);
                }
            float press = 1f, shift = 0f;
            if (cal.has && back < Flange)
            {
                float room = cal.uMax + 0.006f * k - flange;
                // depths below the flange, toward the caliper: (back - Flange) * k * press must stay above room
                float depth = (back - Flange) * k;
                if (depth < room) press = room < 0f ? Mathf.Clamp(room / depth, Flattest, 1f) : Flattest;
                shift = Mathf.Max(0f, room - depth * press);
            }
            foreach (var part in face)
                Add(g, part, s, x => flange + shift + (x - Flange) * k * (x < Flange ? press : 1f));
            return Well * s;
        }

        static void Add(KitMesh g, Part part, float s, System.Func<float, float> along)
        {
            var points = new Vector3[part.points.Count];
            var normals = new Vector3[points.Length];
            const float Step = 0.0005f;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = part.points[i], n = part.normals[i];
                points[i] = new Vector3(along(p.x), p.y * s, p.z * s);
                float stretch = (along(p.x + Step) - along(p.x - Step)) / (2f * Step);
                normals[i] = new Vector3(n.x / stretch, n.y / s, n.z / s);
            }
            g.Add(part.slot, points, normals, part.triangles);
        }

        /// <summary>Reads a style's model in (main thread), so that <see cref="Fit"/> can then run on any.</summary>
        public static void Prepare(int style)
        {
            if (!Has(style)) return;
            Load(Barrel);
            Load(Ids[style - FirstModel]);
        }

        static List<Part> Load(string id)
        {
            if (Models.TryGetValue(id, out var parts)) return parts;
            Models[id] = parts = new List<Part>();
            var root = Resources.Load<GameObject>(Path);
            var node = root ? root.transform.Find(id) : null;
            if (!node || !node.TryGetComponent(out MeshFilter filter) || !node.TryGetComponent(out MeshRenderer renderer))
            {
                Debug.LogError($"[CarParty] rim model '{id}' not found in Resources/{Path}");
                return parts;
            }
            var mesh = filter.sharedMesh;
            var toRoot = node.localToWorldMatrix;
            Vector3[] points = mesh.vertices, normals = mesh.normals;
            var materials = renderer.sharedMaterials;
            for (int m = 0; m < mesh.subMeshCount; m++)
            {
                string name = materials[m] ? materials[m].name : "";
                var part = new Part { slot = name.StartsWith("RimDark") ? KitWheels.DarkSlot : name.StartsWith("Chrome") ? KitWheels.ChromeSlot : KitWheels.RimSlot };
                var moved = new Dictionary<int, int>();
                foreach (int i in mesh.GetTriangles(m))
                {
                    if (!moved.TryGetValue(i, out int at))
                    {
                        moved[i] = at = part.points.Count;
                        part.points.Add(toRoot.MultiplyPoint3x4(points[i]));
                        part.normals.Add(toRoot.MultiplyVector(normals[i]).normalized);
                    }
                    part.triangles.Add(at);
                }
                if (part.triangles.Count > 0) parts.Add(part);
            }
            return parts;
        }
    }
}
