using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using MapPaint = CarParty.Fx.MapPaint;

namespace CarParty.Modes
{
    // the car park's looks: a rooftop deck on a downtown tower. Paint, pillar sleeves, rim planters, lift cores, the tower's
    // own storeys below and a loose skyline round it. All merged into one mesh per material, no colliders, nothing that glows:
    // the blind driver sees only what their headlights hit (white reflective bands catch them), the fog hides the rest
    public partial class ValetMode
    {
        // row zones front to back: cobalt, magenta, orange (never green: that is the target)
        static readonly Color[] Zones = { new(0.16f, 0.42f, 0.95f), new(0.9f, 0.26f, 0.6f), new(1f, 0.52f, 0.12f) };
        static readonly Color Reflector = new(0.97f, 0.97f, 0.94f);
        static readonly Color Hatch = new(0.15f, 0.17f, 0.21f);
        static readonly Color StopConcrete = new(0.78f, 0.77f, 0.73f);
        static readonly Color Walkway = new(0.8f, 0.77f, 0.7f);
        static readonly Color Facade = new(0.9f, 0.87f, 0.8f);
        static readonly Color FacadeColumn = new(0.78f, 0.76f, 0.71f);
        static readonly Color Recess = new(0.18f, 0.22f, 0.3f);
        static readonly Color Brand = new(0.16f, 0.36f, 0.8f);
        static readonly Color Glass = new(0.16f, 0.27f, 0.45f);
        static readonly Color Planter = new(0.93f, 0.92f, 0.88f);
        static readonly Color Soil = new(0.32f, 0.22f, 0.15f);
        static readonly Color Bush = new(0.24f, 0.56f, 0.2f), BushLight = new(0.34f, 0.66f, 0.22f);
        static readonly Color Cypress = new(0.13f, 0.38f, 0.2f), Trunk = new(0.42f, 0.28f, 0.17f);
        static readonly Color[] Towers =
        {
            new(0.92f, 0.86f, 0.74f), new(0.86f, 0.68f, 0.5f), new(0.5f, 0.62f, 0.76f), new(0.82f, 0.46f, 0.36f), new(0.93f, 0.93f, 0.9f),
        };
        static readonly Color TowerRoof = new(0.42f, 0.45f, 0.5f);

        const float RowHalf = BaysPerSide * 0.5f * BayWidth;
        const float RimInner = Half + 1.1f, RimOuter = Half + 9f;
        const float Storey = 3.2f;
        const int Storeys = 36;
        // lift cores sit on the north and south rim (turn frames 0 and 2), this far along
        const float CoreAlong = 10f;

        readonly List<Mesh> decorMeshes = new();
        readonly Dictionary<Look, Material> decorMaterials = new();

        readonly struct Look : System.IEquatable<Look>
        {
            public readonly Color32 color;
            public readonly MapPaint.Kind kind;
            public readonly byte gloss;

            public Look(Color color, MapPaint.Kind kind, float gloss = 0.3f)
            {
                this.color = color;
                this.kind = kind;
                this.gloss = (byte)Mathf.RoundToInt(Mathf.Clamp01(gloss) * 255f);
            }

            public bool Equals(Look o) => color.r == o.color.r && color.g == o.color.g && color.b == o.color.b && kind == o.kind && gloss == o.gloss;
            public override bool Equals(object o) => o is Look l && Equals(l);
            public override int GetHashCode() => (color.r | color.g << 8 | color.b << 16) ^ ((int)kind << 24) ^ (gloss * 7919);
        }

        static Look PaintOf(Color c, float gloss = 0.3f) => new(c, MapPaint.Kind.Paint, gloss);

        Material DecorMaterial(Look look)
        {
            if (decorMaterials.TryGetValue(look, out var material) && material) return material;
            Color color = look.color;
            material = MapPaint.Create(color, look.gloss / 255f, look.kind);
            if (material)
            {
                Color32 c = look.color;
                material.name = $"Valet_{look.kind}_{c.r:X2}{c.g:X2}{c.b:X2}";
                paint.Add(material);
            }
            else material = ArenaKit.Lit(color);
            decorMaterials[look] = material;
            return material;
        }

        void ClearDecor()
        {
            foreach (var mesh in decorMeshes) if (mesh) Destroy(mesh);
            decorMeshes.Clear();
            decorMaterials.Clear();
        }

        /// <summary>Flat-shaded faces gathered per material, then built as one mesh each</summary>
        sealed class Shapes
        {
            sealed class Part
            {
                public readonly List<Vector3> vertices = new(), normals = new();
                public readonly List<int> triangles = new();
            }

            readonly Dictionary<Look, Part> parts = new();

            Part Of(Look look)
            {
                if (!parts.TryGetValue(look, out var part)) parts[look] = part = new Part();
                return part;
            }

            /// <summary>Convex polygon facing roughly <paramref name="facing"/></summary>
            public void Poly(Look look, Vector3 facing, params Vector3[] ring)
            {
                Vector3 normal = Vector3.Cross(ring[1] - ring[0], ring[2] - ring[0]);
                if (normal.sqrMagnitude < 1e-12f) return;
                bool flip = Vector3.Dot(normal, facing) < 0f;
                normal = (flip ? -normal : normal).normalized;
                var part = Of(look);
                int first = part.vertices.Count;
                for (int i = 0; i < ring.Length; i++)
                {
                    part.vertices.Add(ring[flip ? ring.Length - 1 - i : i]);
                    part.normals.Add(normal);
                }
                for (int i = 1; i < ring.Length - 1; i++)
                {
                    part.triangles.Add(first);
                    part.triangles.Add(first + i);
                    part.triangles.Add(first + i + 1);
                }
            }

            /// <summary>Flat ground mark, like FlatMarks.Add</summary>
            public void Flat(Look look, Vector3 middle, float sizeX, float sizeZ, float yaw = 0f)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 x = turn * Vector3.right * (sizeX * 0.5f), z = turn * Vector3.forward * (sizeZ * 0.5f);
                Poly(look, Vector3.up, middle - x - z, middle - x + z, middle + x + z, middle + x - z);
            }

            public void Box(Look look, Vector3 middle, Vector3 size, Quaternion rotation, bool bottom = false)
            {
                Vector3 half = size * 0.5f;
                for (int axis = 0; axis < 3; axis++)
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Vector3 n = rotation * (Axis(axis) * sign);
                        if (!bottom && n.y < -0.9f) continue;
                        int j = (axis + 1) % 3, k = (axis + 2) % 3;
                        Vector3 u = rotation * Axis(j) * half[j], w = rotation * Axis(k) * half[k];
                        Vector3 c = middle + n * half[axis];
                        Poly(look, n, c - u - w, c - u + w, c + u + w, c + u - w);
                    }
            }

            public void Box(Look look, Vector3 middle, Vector3 size) => Box(look, middle, size, Quaternion.identity);

            static Vector3 Axis(int i) => i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward;

            /// <summary>Faceted round body: rings of (height, radius) from <paramref name="foot"/>; a last radius of 0 is a point</summary>
            public void Spire(Look look, Vector3 foot, (float height, float radius)[] profile, int sides, float turn)
            {
                Vector3 At(int ring, int i)
                {
                    float a = turn + i * Mathf.PI * 2f / sides;
                    var (h, r) = profile[ring];
                    return foot + new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r);
                }
                for (int ring = 0; ring < profile.Length - 1; ring++)
                    for (int i = 0; i < sides; i++)
                    {
                        Vector3 a = At(ring, i), b = At(ring, i + 1), c = At(ring + 1, i + 1), d = At(ring + 1, i);
                        Vector3 mid = (a + b + c + d) * 0.25f - foot;
                        Vector3 outward = new Vector3(mid.x, 0f, mid.z) + Vector3.up * (profile[ring].radius - profile[ring + 1].radius);
                        if (profile[ring + 1].radius <= 1e-4f) Poly(look, outward, a, b, c);
                        else Poly(look, outward, a, b, c, d);
                    }
            }

            static readonly Vector3[] Ico = Icosahedron();
            static readonly int[] IcoFaces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };

            static Vector3[] Icosahedron()
            {
                float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
                var v = new[]
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
                };
                for (int i = 0; i < v.Length; i++) v[i] = v[i].normalized;
                return v;
            }

            /// <summary>Faceted bush: a lumpy icosahedron with a flattened foot</summary>
            public void Blob(Look look, Vector3 middle, Vector3 radii, System.Random random)
            {
                var corners = new Vector3[Ico.Length];
                for (int i = 0; i < Ico.Length; i++)
                {
                    float lump = 0.86f + (float)random.NextDouble() * 0.24f;
                    Vector3 p = Vector3.Scale(Ico[i] * lump, radii);
                    p.y = Mathf.Max(p.y, -radii.y * 0.45f);
                    corners[i] = middle + p;
                }
                for (int f = 0; f < IcoFaces.Length; f += 3)
                {
                    Vector3 a = corners[IcoFaces[f]], b = corners[IcoFaces[f + 1]], c = corners[IcoFaces[f + 2]];
                    Poly(look, (a + b + c) / 3f - middle, a, b, c);
                }
            }

            /// <summary>One renderer per material; a backdrop is left out of MapLook's map bounds</summary>
            public void Build(ValetMode owner, Transform parent, string name, bool shadows, bool backdrop = false)
            {
                foreach (var (look, part) in parts)
                {
                    if (part.triangles.Count == 0) continue;
                    var mesh = new Mesh { name = name };
                    if (part.vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.SetVertices(part.vertices);
                    mesh.SetNormals(part.normals);
                    mesh.SetTriangles(part.triangles, 0);
                    mesh.RecalculateBounds();
                    owner.decorMeshes.Add(mesh);
                    var go = new GameObject(name);
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = owner.DecorMaterial(look);
                    renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    if (backdrop) go.AddComponent<Fx.MapBackdrop>();
                }
                parts.Clear();
            }
        }

        // ---------------------------------------------------------------- on the deck

        /// <summary>The row's zone: a tinted asphalt field under its bays and a bright spine where the two halves meet</summary>
        void PaintZone(Shapes ground, int row)
        {
            float z = Rows[row];
            Color zone = Zones[row];
            ground.Flat(new Look(Color.Lerp(Asphalt, zone, 0.2f), MapPaint.Kind.Asphalt, 0.2f), center + new Vector3(0f, 0.008f, z), RowHalf * 2f + 0.6f, BayDepth * 2f + 0.4f);
            ground.Flat(PaintOf(zone), center + new Vector3(0f, 0.026f, z), RowHalf * 2f + 0.14f, 0.26f);
        }

        /// <summary>Zone sleeve on a pillar, a white band at headlight height and a coloured cap for the high camera</summary>
        void SleevePillar(Shapes props, Vector3 foot, int row)
        {
            var zone = PaintOf(Zones[row]);
            props.Box(PaintOf(Reflector, 0.85f), foot + Vector3.up * 1.15f, new Vector3(0.86f, 0.24f, 0.86f));
            props.Box(zone, foot + Vector3.up * 2.45f, new Vector3(0.84f, 1.9f, 0.84f));
            props.Box(zone, foot + Vector3.up * 4.06f, new Vector3(0.92f, 0.12f, 0.92f));
        }

        /// <summary>Dark stripes across a yellow row-end island</summary>
        static void HatchIsland(Shapes ground, Vector3 middle)
        {
            for (int k = -3; k <= 3; k++)
                ground.Flat(PaintOf(Hatch), middle + new Vector3(0f, 0.083f, k * 1.6f), 2.4f, 0.55f);
        }

        /// <summary>A wheel stop at the bay's head: light concrete, two yellow bands</summary>
        static void WheelStop(Shapes ground, Vector3 at, Vector3 into)
        {
            var turn = Quaternion.LookRotation(into);
            ground.Box(PaintOf(StopConcrete, 0.25f), at, new Vector3(1.8f, 0.15f, 0.25f), turn);
            var band = PaintOf(Warning, 0.6f);
            foreach (float side in new[] { -0.52f, 0.52f })
                ground.Box(band, at + turn * new Vector3(side, 0.001f, 0f), new Vector3(0.2f, 0.152f, 0.252f), turn);
        }

        static void Arrow(Shapes ground, Look look, Vector3 at, Vector3 dir)
        {
            Vector3 side = new(dir.z, 0f, -dir.x);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            ground.Flat(look, at - dir * 0.5f, 0.34f, 2.2f, yaw);
            ground.Poly(look, Vector3.up, at + dir * 1.55f, at + dir * 0.5f + side * 0.62f, at + dir * 0.5f - side * 0.62f);
        }

        static void Zebra(Shapes ground, Look look, Vector3 at, Vector3 across, float from, float to, float length)
        {
            float yaw = Mathf.Atan2(across.x, across.z) * Mathf.Rad2Deg;
            for (float s = from + 0.3f; s <= to - 0.25f; s += 1.05f)
                ground.Flat(look, at + across * s, length, 0.52f, yaw);
        }

        /// <summary>Aisle and ring road paint (dashes, lane arrows, crossings), booth hatches, rim, tower and skyline</summary>
        void DressLot(Shapes ground, Shapes props, Shapes far)
        {
            var white = PaintOf(Line);
            var up = Vector3.up * 0.02f;

            // aisles between the rows and the ring road's long sides: dashed middle, an arrow each way
            foreach (float z in AisleLines)
            {
                // no dash under a crossing: the pillar line inside, the lift core's on the ring road
                float crossing = Mathf.Abs(z) < 20f ? 0f : z > 0f ? CoreAlong : -CoreAlong;
                for (float x = -28f; x <= 28.1f; x += 4f)
                    if (Mathf.Abs(x - crossing) > 2.6f)
                        ground.Flat(white, center + up + new Vector3(x, 0f, z), 2f, 0.15f);
                float s = Mathf.Sign(z);
                foreach (float x in new[] { -18f, 18f })
                {
                    // the starts' rule: the lane on the far side of the middle heads +x
                    Arrow(ground, white, center + up + new Vector3(x - 1f, 0f, z + s * 1.6f), Vector3.right);
                    Arrow(ground, white, center + up + new Vector3(x + 1f, 0f, z - s * 1.6f), Vector3.left);
                }
            }
            // the ring road's short sides
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 34.6f;
                for (float z = -28f; z <= 28.1f; z += 4f)
                    ground.Flat(white, center + up + new Vector3(x, 0f, z), 0.15f, 2f);
                foreach (float z in new[] { -11f, 11f })
                {
                    Arrow(ground, white, center + up + new Vector3(x + sx * 1.6f, 0f, z + sx), Vector3.back * sx);
                    Arrow(ground, white, center + up + new Vector3(x - sx * 1.6f, 0f, z - sx), Vector3.forward * sx);
                }
            }
            // walkways: across the middle aisles on the pillar line, across the ring road to each lift core
            foreach (float s in new[] { -1f, 1f })
                Zebra(ground, white, center + up, Vector3.forward * s, Rows[1] + BayDepth + 0.2f, Rows[1] + BayDepth + 9.8f, 2.6f);
            for (int side = 0; side < 4; side += 2)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Zebra(ground, white, center + up + turn * new Vector3(CoreAlong, 0f, 0f), turn * Vector3.forward, 28.2f, 37.8f, 2.6f);
            }

            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                // yellow frame round the booth, which stands corner-on
                Vector3 booth = center + turn * new Vector3(Half - 3.5f, 0.016f, Half - 3.5f);
                float yaw = side * 90f + 225f;
                var frame = Quaternion.Euler(0f, yaw, 0f);
                var yellow = PaintOf(Warning, 0.6f);
                foreach (float s in new[] { -1f, 1f })
                {
                    ground.Flat(yellow, booth + frame * new Vector3(s * 2.1f, 0f, 0f), 0.3f, 4.5f, yaw);
                    ground.Flat(yellow, booth + frame * new Vector3(0f, 0f, s * 2.1f), 3.9f, 0.3f, yaw);
                }
                // white reflectors along the foot of the barrier, clear of the lamps
                for (float along = -36f; along <= 36.1f; along += 3f)
                {
                    if (Mathf.Abs(Mathf.Repeat(along + 10f, 20f) - 10f) < 1.2f) continue;
                    props.Box(PaintOf(Reflector, 0.85f), center + turn * new Vector3(along, 0.1f, Half - 0.01f), new Vector3(0.7f, 0.12f, 0.06f), turn);
                }
            }

            var random = new System.Random(5531);
            Rim(props, far, random);
            Skyline(far, random);
        }

        // ---------------------------------------------------------------- round the deck

        /// <summary>Walkway, parapet, planters with bushes and cypresses, two lift cores; the tower's storeys under it all</summary>
        void Rim(Shapes props, Shapes far, System.Random random)
        {
            var walk = new Look(Walkway, MapPaint.Kind.Paver, 0.25f);
            var wall = new Look(Facade, MapPaint.Kind.Plaster, 0.25f);
            var coping = PaintOf(Brand, 0.35f);
            float width = RimOuter - RimInner, middle = (RimOuter + RimInner) * 0.5f;
            float wallMiddle = RimOuter - 0.35f;
            float depth = Storeys * Storey;

            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                // the long sides (0, 2) run past the corners, the short ones fit between
                float run = side % 2 == 0 ? RimOuter * 2f : RimInner * 2f;
                float wallRun = side % 2 == 0 ? RimOuter * 2f : (RimOuter - 0.7f) * 2f;
                props.Box(walk, center + turn * new Vector3(0f, 0.05f, middle), new Vector3(run, 0.2f, width), turn);
                props.Box(wall, center + turn * new Vector3(0f, 0.7f, wallMiddle), new Vector3(wallRun, 1.1f, 0.7f), turn);
                props.Box(coping, center + turn * new Vector3(0f, 1.325f, wallMiddle), new Vector3(wallRun + 0.2f, 0.15f, 0.9f), turn);

                // below: dark open storeys behind light spandrels, columns down the face
                far.Box(new Look(Recess, MapPaint.Kind.Concrete, 0.2f), center + turn * new Vector3(0f, -0.05f - depth * 0.5f, RimOuter - 1.3f),
                    new Vector3(wallRun - 1.4f, depth, 0.6f), turn);
                for (int k = 0; k < Storeys; k++)
                {
                    float top = -0.05f - k * Storey - 1.9f;
                    far.Box(wall, center + turn * new Vector3(0f, top - 0.65f, wallMiddle), new Vector3(wallRun, 1.3f, 0.7f), turn);
                }
                var column = new Look(FacadeColumn, MapPaint.Kind.Concrete, 0.25f);
                for (float along = -36f; along <= 36.1f; along += 12f)
                    far.Box(column, center + turn * new Vector3(along, 1.25f - (depth + 1.3f) * 0.5f, RimOuter - 0.2f), new Vector3(1.4f, depth + 1.3f, 1.2f), turn);
                far.Box(column, center + turn * new Vector3(RimOuter - 0.6f, 1.25f - (depth + 1.3f) * 0.5f, RimOuter - 0.6f), new Vector3(1.8f, depth + 1.3f, 1.8f), turn);

                // planters along the rim, clear of the lift core
                bool core = side % 2 == 0;
                for (float along = -32f; along <= 32.1f; along += 9.15f)
                {
                    if (core && Mathf.Abs(along - CoreAlong) < 6.5f) continue;
                    PlanterBox(props, center + turn * new Vector3(along, 0f, middle + 0.3f), turn, new Vector2(6f, 1.6f), random);
                }
                // a corner bed with cypresses
                Vector3 corner = center + turn * new Vector3(middle, 0f, middle);
                PlanterBox(props, corner, turn, new Vector2(4.6f, 4.6f), random);
                CypressTree(props, corner + turn * new Vector3(0.4f, 0.88f, 0.4f), 7.2f, 1.15f, random);
                CypressTree(props, corner + turn * new Vector3(-1.3f, 0.88f, 1.1f), 4.4f, 0.75f, random);
                CypressTree(props, corner + turn * new Vector3(1.2f, 0.88f, -1.3f), 3.8f, 0.7f, random);

                if (core) LiftCore(props, turn, middle + 0.2f);
            }
        }

        void PlanterBox(Shapes props, Vector3 foot, Quaternion turn, Vector2 size, System.Random random)
        {
            const float height = 0.7f, deck = 0.15f;
            props.Box(new Look(Planter, MapPaint.Kind.Concrete, 0.25f), foot + Vector3.up * (deck + height * 0.5f), new Vector3(size.x, height, size.y), turn);
            props.Box(new Look(Soil, MapPaint.Kind.Paint, 0.1f), foot + Vector3.up * (deck + height + 0.01f), new Vector3(size.x - 0.4f, 0.04f, size.y - 0.4f), turn);
            int count = Mathf.Max(1, Mathf.RoundToInt(size.x / 2f));
            for (int i = 0; i < count; i++)
            {
                float along = (i - (count - 1) * 0.5f) * (size.x - 1.2f) / Mathf.Max(1, count - 1);
                float across = (float)(random.NextDouble() - 0.5) * (size.y - 1.2f);
                float r = 0.6f + (float)random.NextDouble() * 0.25f;
                var look = PaintOf(i % 2 == 0 ? Bush : BushLight, 0.15f);
                props.Blob(look, foot + turn * new Vector3(along, deck + height + r * 0.45f, across), new Vector3(r * 1.15f, r * 0.85f, r), random);
            }
        }

        static void CypressTree(Shapes props, Vector3 foot, float height, float radius, System.Random random)
        {
            props.Box(PaintOf(Trunk, 0.1f), foot + Vector3.up * 0.3f, new Vector3(0.3f, 0.6f, 0.3f));
            float turn = (float)random.NextDouble() * Mathf.PI;
            props.Spire(PaintOf(Cypress, 0.15f), foot + Vector3.up * 0.45f, new[]
            {
                (0f, radius * 0.55f), (height * 0.22f, radius), (height * 0.55f, radius * 0.82f), (height * 0.85f, radius * 0.38f), (height - 0.45f, 0f),
            }, 7, turn);
        }

        /// <summary>Stair and lift core on the rim: cream block, blue band, glass door and a big P facing the deck</summary>
        void LiftCore(Shapes props, Quaternion turn, float distance)
        {
            const float deck = 0.15f, height = 5.6f, width = 6f, depth = 5.2f;
            Vector3 middle = center + turn * new Vector3(CoreAlong, deck + height * 0.5f, distance);
            props.Box(new Look(Facade, MapPaint.Kind.Plaster, 0.25f), middle, new Vector3(width, height, depth), turn);
            props.Box(PaintOf(Brand, 0.35f), middle + Vector3.up * (height * 0.5f - 0.2f), new Vector3(width + 0.2f, 0.5f, depth + 0.2f), turn);
            props.Box(new Look(TowerRoof, MapPaint.Kind.Roof, 0.2f), middle + Vector3.up * (height * 0.5f + 0.12f), new Vector3(width + 0.3f, 0.14f, depth + 0.3f), turn);

            Vector3 n = turn * Vector3.back, right = Vector3.Cross(Vector3.up, -n), face = middle + n * (depth * 0.5f);
            Vector3 At(float u, float v, float off) => face + right * u + Vector3.up * (v - height * 0.5f) + n * off;
            props.Box(PaintOf(Glass, 0.75f), At(-1.6f, 1.25f, 0.04f), new Vector3(1.8f, 2.5f, 0.1f), turn);
            var sign = PaintOf(Brand, 0.35f);
            props.Box(sign, At(1.2f, 3.6f, 0.05f), new Vector3(2.8f, 2.8f, 0.1f), turn);
            var letter = PaintOf(Line, 0.35f);
            void Stroke(float u0, float u1, float v0, float v1) =>
                props.Box(letter, At(1.2f + (u0 + u1) * 0.5f, 3.6f + (v0 + v1) * 0.5f, 0.11f), new Vector3(u1 - u0, v1 - v0, 0.04f), turn);
            // the P, read from the deck
            Stroke(-0.75f, -0.3f, -1.05f, 1.05f);
            Stroke(-0.3f, 0.45f, 0.65f, 1.05f);
            Stroke(-0.3f, 0.45f, -0.1f, 0.3f);
            Stroke(0.3f, 0.7f, -0.1f, 1.05f);
        }

        /// <summary>Loose clusters of towers round the deck, sky between them; glass bands, roof caps, one stepped landmark</summary>
        void Skyline(Shapes far, System.Random random)
        {
            var glass = PaintOf(Glass, 0.75f);
            var roof = new Look(TowerRoof, MapPaint.Kind.Roof, 0.2f);
            const float floorY = -150f;
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            void Tower(Vector3 at, float yaw, float w, float d, float top, Look body)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                far.Box(body, center + new Vector3(at.x, (top + floorY) * 0.5f, at.z), new Vector3(w, top - floorY, d), turn);
                for (float y = top - 3.6f; y > floorY + 2f; y -= 4.2f)
                    far.Box(glass, center + new Vector3(at.x, y, at.z), new Vector3(w + 0.3f, 2.1f, d + 0.3f), turn);
                far.Box(roof, center + new Vector3(at.x, top + 0.35f, at.z), new Vector3(w + 0.6f, 0.7f, d + 0.6f), turn);
                far.Box(roof, center + new Vector3(at.x, top + 1.5f, at.z) + turn * new Vector3(w * 0.15f, 0f, -d * 0.1f), new Vector3(w * 0.4f, 2.4f, d * 0.35f), turn);
            }

            float[] clusters = { 15f, 72f, 138f, 205f, 262f, 322f };
            foreach (float heading in clusters)
            {
                int count = 3 + random.Next(3);
                for (int i = 0; i < count; i++)
                {
                    float a = (heading + R(-17f, 17f)) * Mathf.Deg2Rad;
                    float r = R(105f, 235f);
                    var at = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    // nearer towers stay lower so the deck keeps its sky
                    float top = R(-48f, 12f) + (r - 105f) * 0.28f;
                    var body = new Look(Towers[random.Next(Towers.Length)], MapPaint.Kind.Plaster, 0.25f);
                    Tower(at, -a * Mathf.Rad2Deg + R(-12f, 12f), R(14f, 28f), R(14f, 28f), top, body);
                }
            }

            // the landmark: three stepped tiers and a blue crown
            float la = 100f * Mathf.Deg2Rad;
            var land = new Vector3(Mathf.Cos(la), 0f, Mathf.Sin(la)) * 175f;
            var white = new Look(Towers[4], MapPaint.Kind.Plaster, 0.25f);
            Tower(land, -10f, 34f, 34f, 22f, white);
            Tower(land, -10f, 24f, 24f, 52f, white);
            Tower(land, -10f, 14f, 14f, 76f, white);
            far.Box(PaintOf(Brand, 0.35f), center + land + Vector3.up * 81f, new Vector3(10f, 9f, 10f), Quaternion.Euler(0f, -10f, 0f));
        }
    }
}
