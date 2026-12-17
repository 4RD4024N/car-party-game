using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CarParty.Cities.EditorTools
{
    /// <summary>Stylized trees, bushes, clipped hedges and grass clumps whose leaves can be told apart: every crown is a faceted core clad in
    /// bold folded leaves (a kite creased along its midrib, so each half takes the light differently), in two greens that sway in the wind
    /// (CarParty/Map Foliage, both sides drawn). No textures. Made in code, kept in Art/Flora for any map.
    /// Every flora mesh has the same sub-meshes: 0 wood (palette), 1 light leaves, 2 deep leaves, 3 blossom; see <see cref="Materials"/>.
    /// Trees and bushes: a near look with every leaf, a far look of the core alone (LODGroup), then nothing.</summary>
    public static class CityFlora
    {
        public const string Folder = "Assets/_Game/Art/Flora";
        const string MeshFolder = Folder + "/Meshes";
        const string PaletteMaterial = "Assets/_Game/Art/Arenas/Palette_Track.mat";

        // palette cells for the wood
        static readonly Vector2Int Bark = new(9, 15), BarkDark = new(13, 6);
        const int Wood = 0, Light = 1, Deep = 2, Bloom = 3;

        public static readonly string[] StreetTrees = { "StreetTree_Round", "StreetTree_Tall", "StreetTree_Umbrella" };
        public static readonly string[] Bushes = { "Bush_Round", "Bush_Wide", "Bush_Flowering" };
        public static readonly float[] HedgeLengths = { 4f, 3f, 2f };

        // the leaves' greens (saturated, as the race tracks'), the blossom, and the grass blades' (the meadow's own green, lighter and deeper)
        static readonly (string name, string hex, float sway)[] Looks =
        {
            ("Flora_LeafLight", "6DB443", 1f), ("Flora_LeafDeep", "2F7A3A", 1f), ("Flora_Blossom", "F08DB0", 1f),
            ("Flora_GrassLight", "86C653", 0f), ("Flora_GrassDeep", "4E9A3C", 0f),
        };

        [MenuItem("Car Party/City Generator/Make Stylized Flora", priority = 66)]
        public static void MakeMenu()
        {
            Make();
            Debug.Log($"[City] Flora made in {Folder}.");
        }

        /// <summary>The materials of a flora mesh's sub-meshes: wood (the palette), light leaves, deep leaves, blossom.</summary>
        public static Material[] Materials()
        {
            var palette = AssetDatabase.LoadAssetAtPath<Material>(PaletteMaterial);
            return new[] { palette, Look(0), Look(1), Look(2) };
        }

        /// <summary>The grass clump's two materials: light blades, deep blades (still: a clump is a few centimetres of grass).</summary>
        public static Material[] GrassMaterials() => new[] { Look(3), Look(4) };

        static Material Look(int i)
        {
            var (name, hex, sway) = Looks[i];
            string path = $"{Folder}/{name}.mat";
            var shader = Shader.Find("CarParty/Map Foliage");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.18f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Sway", sway);
            m.SetFloat("_Backlight", 0.35f);
            // leaves are thin: both sides drawn
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Makes (or makes again, keeping each asset where it is) every tree, bush, hedge and the grass clump; returns the hedges and the clump.</summary>
        public static (Mesh[] hedges, Mesh grass) Make()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Game/Art", "Flora");
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder(Folder, "Meshes");
            Mesh Keep(Mesh made)
            {
                string path = $"{MeshFolder}/{made.name}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!existing)
                {
                    AssetDatabase.CreateAsset(made, path);
                    return made;
                }
                // in place: prefabs and maps keep pointing at it
                existing.Clear();
                existing.indexFormat = made.indexFormat;
                existing.SetVertices(made.vertices);
                existing.SetNormals(made.normals);
                existing.SetUVs(0, made.uv);
                existing.subMeshCount = made.subMeshCount;
                for (int s = 0; s < made.subMeshCount; s++) existing.SetTriangles(made.GetTriangles(s), s);
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(made);
                return existing;
            }

            var materials = Materials();
            var core = new[] { materials[0], materials[1], materials[2], materials[3] };
            for (int i = 0; i < StreetTrees.Length; i++)
            {
                var (near, far) = Tree(i);
                Prefab(StreetTrees[i], Keep(near), Keep(far), materials, core, 0.14f, 0.025f);
            }
            for (int i = 0; i < Bushes.Length; i++)
            {
                var (near, far) = Bush(i);
                Prefab(Bushes[i], Keep(near), Keep(far), materials, core, 0.25f, 0.04f);
            }
            var hedges = HedgeLengths.Select((length, i) => Keep(Hedge(length, i))).ToArray();
            var grass = Keep(Grass());
            GrassMaterials();
            AssetDatabase.SaveAssets();
            return (hedges, grass);
        }

        static void Prefab(string name, Mesh near, Mesh far, Material[] materials, Material[] farMaterials, float switchAt, float cullAt)
        {
            string path = $"{Folder}/{name}.prefab";
            var root = new GameObject(name);
            try
            {
                var lod0 = Part(root.transform, "LOD0", near, materials, true);
                var lod1 = Part(root.transform, "LOD1", far, farMaterials, false);
                var group = root.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(switchAt, new Renderer[] { lod0 }), new LOD(cullAt, new Renderer[] { lod1 }) });
                group.RecalculateBounds();
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static Renderer Part(Transform parent, string name, Mesh mesh, Material[] materials, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = materials;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        // ---------- building blocks: every face its own vertices (flat shading) ----------

        sealed class Builder
        {
            readonly List<Vector3> v = new();
            readonly List<Vector2> uv = new();
            readonly List<int>[] parts;

            public Builder(int count = 4) => parts = Enumerable.Range(0, count).Select(_ => new List<int>()).ToArray();

            public void Tri(int part, Vector3 a, Vector3 b, Vector3 c, Vector2Int cell = default)
            {
                var u = new Vector2((cell.x + 0.5f) / 16f, (cell.y + 0.5f) / 16f);
                parts[part].Add(v.Count); v.Add(a); uv.Add(u);
                parts[part].Add(v.Count); v.Add(b); uv.Add(u);
                parts[part].Add(v.Count); v.Add(c); uv.Add(u);
            }

            public Mesh Mesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(v);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = parts.Length;
                for (int s = 0; s < parts.Length; s++) mesh.SetTriangles(parts[s], s);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static readonly Vector3[] IcoVertices = Ico(out IcoFaces);
        static readonly int[] IcoFaces;

        static Vector3[] Ico(out int[] faces)
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            }.Select(x => x.normalized).ToArray();
            faces = new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            return p;
        }

        /// <summary>A faceted lump (an icosahedron pushed about, squashed to <paramref name="size"/>, its underside flattened) in one leaf colour:
        /// the dense heart of a crown, seen between the leaves.</summary>
        static void Lump(Builder b, System.Random random, Vector3 centre, Vector3 size, float bottomFlat, int part, float jitter = 0.12f)
        {
            var p = IcoVertices.Select(x =>
            {
                var q = x * (1f + jitter * ((float)random.NextDouble() * 2f - 1f));
                if (q.y < -bottomFlat) q.y = -bottomFlat - (q.y + bottomFlat) * 0.15f;
                return centre + Vector3.Scale(q, size * 0.5f);
            }).ToArray();
            for (int i = 0; i < IcoFaces.Length; i += 3)
                b.Tri(part, p[IcoFaces[i]], p[IcoFaces[i + 2]], p[IcoFaces[i + 1]]);
        }

        /// <summary>One leaf: a kite from <paramref name="foot"/> along <paramref name="along"/>, creased along its midrib towards <paramref name="facing"/>.</summary>
        static void Leaf(Builder b, Vector3 foot, Vector3 along, Vector3 facing, float length, float width, int part)
        {
            along.Normalize();
            var side = Vector3.Cross(facing, along).normalized;
            var up = Vector3.Cross(along, side).normalized;
            Vector3 tip = foot + along * length;
            Vector3 mid = foot + along * (length * 0.42f);
            Vector3 l = mid + side * (width * 0.5f) - up * (width * 0.18f);
            Vector3 r = mid - side * (width * 0.5f) - up * (width * 0.18f);
            Vector3 rib = mid + up * (width * 0.08f);
            b.Tri(part, foot, l, rib);
            b.Tri(part, foot, rib, r);
            b.Tri(part, l, tip, rib);
            b.Tri(part, rib, tip, r);
        }

        /// <summary>Clads an ellipsoid crown in <paramref name="count"/> leaves, each rooted a little inside it and pointing out and down;
        /// light ones mostly on top, deep ones underneath.</summary>
        static void Leaves(Builder b, System.Random random, Vector3 centre, Vector3 size, int count, float length, float underTo = -0.55f)
        {
            float R() => (float)random.NextDouble();
            for (int i = 0; i < count; i++)
            {
                // spread evenly over the surface (golden spiral), jittered
                float y = 1f - 2f * (i + 0.5f) / count;
                if (y < underTo) y = underTo + (y - underTo) * 0.3f;
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float a = i * 2.39996f + R() * 0.5f;
                var n = new Vector3(Mathf.Cos(a) * ring, y, Mathf.Sin(a) * ring);
                var at = centre + Vector3.Scale(n, size * (0.5f * (0.86f + 0.12f * R())));
                var outward = Vector3.Scale(n, new Vector3(1f / Mathf.Max(0.1f, size.x), 1f / Mathf.Max(0.1f, size.y), 1f / Mathf.Max(0.1f, size.z))).normalized;
                // out from the crown, drooping, turned a little at random
                var tangent = Vector3.Cross(outward, Vector3.up);
                if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
                tangent.Normalize();
                var along = (outward * 0.8f + Vector3.down * (0.35f + 0.3f * R()) + tangent * (R() * 2f - 1f) * 0.6f).normalized;
                var facing = (outward + Vector3.up * 0.6f).normalized;
                float len = length * (0.8f + 0.4f * R());
                bool deep = outward.y < -0.2f || R() < 0.3f;
                Leaf(b, at - along * (len * 0.25f), along, facing, len, len * 0.55f, deep ? Deep : Light);
            }
        }

        /// <summary>A tapered prism standing on <paramref name="foot"/>, leaning to <paramref name="top"/>.</summary>
        static void Trunk(Builder b, Vector3 foot, Vector3 top, float r0, float r1, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 d0 = new(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 p0 = foot + d0 * r0, p1 = foot + d1 * r0, q0 = top + d0 * r1, q1 = top + d1 * r1;
                var c = i % 2 == 0 ? Bark : BarkDark;
                b.Tri(Wood, p0, q0, q1, c);
                b.Tri(Wood, p0, q1, p1, c);
            }
        }

        // ---------- the models; sizes in metres at their usual height, scaled by the map ----------

        /// <summary>A crown: a deep faceted heart a little smaller than it, then its leaves.</summary>
        static void Crown(Builder near, Builder far, System.Random random, Vector3 centre, Vector3 size, int leaves, float leaf, float bottomFlat = 0.55f)
        {
            Lump(near, random, centre, size * 0.82f, bottomFlat, Deep);
            Leaves(near, random, centre, size, leaves, leaf);
            Lump(far, random, centre, size * 0.95f, bottomFlat, Light, 0.06f);
        }

        static (Mesh near, Mesh far) Tree(int kind)
        {
            var random = new System.Random(4211 + kind * 97);
            var near = new Builder();
            var far = new Builder();
            string name = StreetTrees[kind];
            switch (kind)
            {
                case 0: // round: a plane tree's crown of five clumps on a straight trunk, 7 m
                    Trunk(near, Vector3.zero, new Vector3(0.05f, 3.4f, 0f), 0.24f, 0.15f, 6);
                    Trunk(near, new Vector3(0.05f, 2.6f, 0f), new Vector3(1f, 3.9f, 0.3f), 0.12f, 0.07f, 5);
                    Trunk(near, new Vector3(0.05f, 2.8f, 0f), new Vector3(-0.9f, 4.1f, -0.4f), 0.12f, 0.07f, 5);
                    Crown(near, far, random, new Vector3(0f, 4.9f, 0f), new Vector3(4f, 3f, 4f), 150, 0.6f);
                    Crown(near, far, random, new Vector3(1.5f, 4.4f, 0.5f), new Vector3(2.4f, 2.1f, 2.4f), 60, 0.55f);
                    Crown(near, far, random, new Vector3(-1.4f, 4.6f, -0.6f), new Vector3(2.4f, 2.2f, 2.4f), 60, 0.55f);
                    Crown(near, far, random, new Vector3(-0.2f, 6.1f, 0.4f), new Vector3(2.4f, 1.9f, 2.4f), 55, 0.55f);
                    Trunk(far, Vector3.zero, new Vector3(0f, 3.4f, 0f), 0.24f, 0.15f, 3);
                    break;
                case 1: // tall: a narrow column of clumps (a lime), 8 m
                    Trunk(near, Vector3.zero, new Vector3(0f, 2.8f, 0f), 0.2f, 0.13f, 6);
                    Crown(near, far, random, new Vector3(0f, 3.8f, 0f), new Vector3(2.8f, 2.6f, 2.8f), 90, 0.5f);
                    Crown(near, far, random, new Vector3(0.15f, 5.4f, 0.1f), new Vector3(2.4f, 2.6f, 2.4f), 80, 0.5f);
                    Crown(near, far, random, new Vector3(-0.1f, 6.9f, -0.1f), new Vector3(1.8f, 2.4f, 1.8f), 60, 0.45f);
                    Crown(near, far, random, new Vector3(0.05f, 8f, 0.05f), new Vector3(1.1f, 1.4f, 1.1f), 26, 0.4f);
                    Trunk(far, Vector3.zero, new Vector3(0f, 2.8f, 0f), 0.2f, 0.13f, 3);
                    break;
                default: // umbrella: the shore's stone pine, a leaning trunk under a flat wide crown, 8 m
                    Trunk(near, Vector3.zero, new Vector3(0.7f, 5.6f, 0.2f), 0.26f, 0.16f, 6);
                    Trunk(near, new Vector3(0.45f, 4.2f, 0.12f), new Vector3(-1.3f, 6f, -0.3f), 0.13f, 0.08f, 5);
                    Trunk(near, new Vector3(0.55f, 4.6f, 0.15f), new Vector3(2.1f, 6.1f, 0.9f), 0.12f, 0.07f, 5);
                    Crown(near, far, random, new Vector3(0.6f, 6.9f, 0.2f), new Vector3(5f, 2.2f, 4.6f), 140, 0.6f, 0.45f);
                    Crown(near, far, random, new Vector3(-1.6f, 6.5f, -0.4f), new Vector3(3.2f, 1.9f, 3f), 70, 0.55f, 0.45f);
                    Crown(near, far, random, new Vector3(2.6f, 6.6f, 1f), new Vector3(3f, 1.8f, 2.8f), 65, 0.55f, 0.45f);
                    Trunk(far, Vector3.zero, new Vector3(0.7f, 5.6f, 0.2f), 0.26f, 0.16f, 3);
                    break;
            }
            return (near.Mesh(name + "_LOD0"), far.Mesh(name + "_LOD1"));
        }

        static (Mesh near, Mesh far) Bush(int kind)
        {
            var random = new System.Random(733 + kind * 51);
            var near = new Builder();
            var far = new Builder();
            string name = Bushes[kind];
            switch (kind)
            {
                case 0: // round, 1.1 m
                    Crown(near, far, random, new Vector3(0f, 0.6f, 0f), new Vector3(1.5f, 1.1f, 1.4f), 70, 0.3f, 0.7f);
                    Crown(near, far, random, new Vector3(0.55f, 0.42f, 0.25f), new Vector3(0.9f, 0.8f, 0.9f), 30, 0.28f, 0.7f);
                    break;
                case 1: // wide and low, 0.8 m
                    Crown(near, far, random, new Vector3(-0.55f, 0.42f, 0f), new Vector3(1.3f, 0.8f, 1.2f), 45, 0.28f, 0.7f);
                    Crown(near, far, random, new Vector3(0.5f, 0.4f, 0.1f), new Vector3(1.3f, 0.75f, 1.2f), 45, 0.28f, 0.7f);
                    break;
                default: // flowering (an oleander), 1.4 m, pink flowers among the leaves
                    Crown(near, far, random, new Vector3(0f, 0.75f, 0f), new Vector3(1.4f, 1.4f, 1.3f), 80, 0.32f, 0.7f);
                    for (int i = 0; i < 14; i++)
                    {
                        var dir = new Vector3((float)random.NextDouble() * 2f - 1f, 0.2f + (float)random.NextDouble(), (float)random.NextDouble() * 2f - 1f).normalized;
                        var at = new Vector3(0f, 0.75f, 0f) + Vector3.Scale(dir, new Vector3(0.72f, 0.72f, 0.68f));
                        Flower(near, at, dir, 0.13f);
                    }
                    break;
            }
            return (near.Mesh(name + "_LOD0"), far.Mesh(name + "_LOD1"));
        }

        // five petals round a point, facing out
        static void Flower(Builder b, Vector3 at, Vector3 facing, float size)
        {
            var side = Vector3.Cross(facing, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            var up = Vector3.Cross(side, facing).normalized;
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                var d = side * Mathf.Cos(a) + up * Mathf.Sin(a);
                var d2 = side * Mathf.Cos(a + 0.6f) + up * Mathf.Sin(a + 0.6f);
                var d0 = side * Mathf.Cos(a - 0.6f) + up * Mathf.Sin(a - 0.6f);
                b.Tri(Bloom, at + facing * 0.03f, at + d0 * size * 0.6f, at + d * size);
                b.Tri(Bloom, at + facing * 0.03f, at + d * size, at + d2 * size * 0.6f);
            }
        }

        /// <summary>A clipped hedge, <paramref name="length"/> along +Z, 1 m high, 0.8 m thick: a deep green core with leaves over its top and
        /// both faces; its ends are rounded in, so two lengths end to end leave a notch, never a shared face.</summary>
        static Mesh Hedge(float length, int index)
        {
            var random = new System.Random(91 + index * 13);
            float R() => (float)random.NextDouble();
            var b = new Builder();
            const float half = 0.36f, height = 0.94f;
            float z0 = -length * 0.5f + 0.08f, z1 = length * 0.5f - 0.08f;
            // the core: a box with bevelled top edges
            Vector3 P(float x, float y, float z) => new(x, y, z);
            float bevel = 0.12f;
            var corners = new[]
            {
                (P(-half, 0f, z0), P(half, 0f, z0), P(half, height - bevel, z0), P(-half, height - bevel, z0), P(half - bevel, height, z0), P(-half + bevel, height, z0)),
                (P(-half, 0f, z1), P(half, 0f, z1), P(half, height - bevel, z1), P(-half, height - bevel, z1), P(half - bevel, height, z1), P(-half + bevel, height, z1)),
            };
            var (a0, a1, a2, a3, a4, a5) = corners[0];
            var (b0, b1, b2, b3, b4, b5) = corners[1];
            void Quad(Vector3 p, Vector3 q, Vector3 r, Vector3 s) { b.Tri(Deep, p, q, r); b.Tri(Deep, p, r, s); }
            Quad(a1, b1, b2, a2); Quad(b0, a0, a3, b3);         // sides
            Quad(a2, b2, b4, a4); Quad(b3, a3, a5, b5);         // bevels
            Quad(a4, b4, b5, a5);                               // top
            Quad(a0, a1, a2, a3); b.Tri(Deep, a3, a2, a4); b.Tri(Deep, a3, a4, a5);   // ends
            Quad(b1, b0, b3, b2); b.Tri(Deep, b2, b3, b5); b.Tri(Deep, b2, b5, b4);
            // leaves laid on the top and both faces, overlapping like a clipped hedge's: about six a square metre, big enough to cover
            int top = Mathf.RoundToInt(length * 0.8f * 6f), face = Mathf.RoundToInt(length * height * 6f);
            for (int i = 0; i < top; i++)
            {
                var at = new Vector3((R() * 2f - 1f) * (half - 0.08f), height + 0.01f, Mathf.Lerp(z0 + 0.1f, z1 - 0.1f, R()));
                float a = R() * Mathf.PI * 2f;
                var along = new Vector3(Mathf.Cos(a), 0.08f + R() * 0.12f, Mathf.Sin(a)).normalized;
                Leaf(b, at - along * 0.12f, along, Vector3.up, 0.32f + 0.1f * R(), 0.2f, R() < 0.7f ? Light : Deep);
            }
            foreach (float s in new[] { -1f, 1f })
                for (int i = 0; i < face; i++)
                {
                    var at = new Vector3(s * (half + 0.01f), Mathf.Lerp(0.15f, height - 0.1f, R()), Mathf.Lerp(z0 + 0.1f, z1 - 0.1f, R()));
                    float a = R() * Mathf.PI * 2f;
                    // in the face's plane, mostly hanging, just lifted off it
                    var along = new Vector3(s * 0.12f, -0.35f + Mathf.Sin(a) * 0.65f, Mathf.Cos(a)).normalized;
                    Leaf(b, at - along * 0.12f, along, new Vector3(s, 0f, 0f), 0.32f + 0.1f * R(), 0.2f, R() < 0.55f ? Light : Deep);
                }
            return b.Mesh($"Hedge_{length:0}m");
        }

        /// <summary>A grass clump: seven blades fanned round its root, each a long creased leaf leaning out; sub-meshes light and deep blades.</summary>
        static Mesh Grass()
        {
            var random = new System.Random(57);
            float R() => (float)random.NextDouble();
            var b = new Builder(2);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.39996f + R() * 0.4f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float lean = 0.25f + 0.35f * R();
                var along = (Vector3.up + dir * lean).normalized;
                float length = 0.28f + 0.2f * R();
                var foot = dir * 0.05f - Vector3.up * 0.03f;
                Leaf(b, foot, along, dir, length, 0.07f, i % 3 == 0 ? 1 : 0);
            }
            return b.Mesh("GrassClump");
        }
    }
}
