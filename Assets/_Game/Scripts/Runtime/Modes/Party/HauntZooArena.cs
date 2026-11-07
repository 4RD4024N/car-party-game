using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>
    /// Gece Avı's "Gece Hayvanat Bahçesi": a zoo after closing, an octagon 300 m across with a wall 3 m high and an
    /// invisible shell above it. A ring path runs round a shallow lake (0.35 m deep, drivable, slowing, with an island
    /// in the middle), and spokes lead off it to the houses, which are the cover: the keepers' office in the north (the
    /// hunters' start, its door to the south, as the mode faces them), the aquarium in the east with a tunnel to drive
    /// through (the one place that glows: a hiding place that gives you away), the aviary in the west, the savanna
    /// paddocks in the south-west, the sleeping elephants in the north-west, the cages in the north-east, the reptile
    /// house in the south-east and the locked main gate in the south.
    /// <para>
    /// Built alike on every machine (a seeded generator, no networking). All coordinates are (x, z) from the arena's
    /// middle; the ground's top is at the centre's height. The models and their boxes come from
    /// ArtSource/Maps/_build/HauntZoo.py (HauntZoo_report.json).
    /// </para>
    /// </summary>
    public static class HauntZooArena
    {
        public const string ArenaName = "Gece Hayvanat Bahçesi";

        /// <summary>The wall's inner face stands this far from the middle (on all eight sides).</summary>
        public const float Apothem = 150f;

        /// <summary>
        /// This map's night, for the mode's <c>SetNight</c>: a cold moonlit blue, clearer than the village's so the glow
        /// of the aquarium carries. Hunters keep their red-tinted, thinner night.
        /// </summary>
        public static readonly (Color fog, float density, Color ambient, Color hunterFog, float hunterDensity, Color hunterAmbient) Night =
            (new Color(0.12f, 0.16f, 0.24f), 0.021f, new Color(0.065f, 0.08f, 0.115f),
             new Color(0.17f, 0.11f, 0.13f), 0.016f, new Color(0.12f, 0.065f, 0.08f));

        // The ground: the same numbers as HauntZoo.py's height_at / rings; the mesh collider and the model match exactly.
        internal const float Bed = -0.35f, Isle = 1f, WaterLevel = -0.06f;
        internal const float WaterInner = 10.14f, WaterOuter = 38.3f; // where the water meets the island and the bank
        const float GroundApothem = 152f;
        const int Sectors = 64;
        static readonly float[] Rings = { 0f, 7f, 11f, 30f, 40f };

        static readonly Color Lawn = new(0.184f, 0.227f, 0.153f);
        static readonly Color Brick = new(0.478f, 0.243f, 0.188f);
        static readonly Color Concrete = new(0.557f, 0.553f, 0.525f);
        static readonly Color Iron = new(0.165f, 0.227f, 0.278f);
        static readonly Color Wood = new(0.369f, 0.29f, 0.212f);
        static readonly Color Leaf = new(0.231f, 0.353f, 0.208f);
        static readonly Color Rock = new(0.553f, 0.518f, 0.471f);
        static readonly Color WaterColour = new(0.102f, 0.18f, 0.302f);

        static readonly Color AquariumBlue = new(0.2f, 0.58f, 1f);
        static readonly Color ReptileGreen = new(0.35f, 1f, 0.6f);
        static readonly Color LampWarm = new(1f, 0.84f, 0.58f);

        /// <summary>Everything the mode's <c>BuildMap</c> takes from this map.</summary>
        public static void Build(Transform root, Vector3 center, List<Vector3> hiderSpots, List<Vector3> hunterSpots,
            List<Vector3> hidingPlaces, List<Vector3> patrol, List<(Light light, float seed, float level)> lamps)
        {
            new Builder(root, center, hiderSpots, hunterSpots, hidingPlaces, patrol, lamps).Run();
        }

        /// <summary>The ground's height at <paramref name="radius"/> from the middle (the profile of the lake and the island).</summary>
        internal static float HeightAt(float radius)
        {
            if (radius <= 7f) return Isle;
            if (radius <= 11f) return Mathf.Lerp(Isle, Bed, (radius - 7f) / 4f);
            if (radius <= 30f) return Bed;
            if (radius <= 40f) return Mathf.Lerp(Bed, 0f, (radius - 30f) / 10f);
            return 0f;
        }

        sealed class Builder
        {
            readonly Transform root;
            readonly Vector3 center;
            readonly List<Vector3> hiderSpots, hunterSpots, hidingPlaces, patrol;
            readonly List<(Light light, float seed, float level)> lamps;
            readonly HauntZooRig rig;
            readonly System.Random random = new(7342);
            readonly List<Rect> keepOut = new();
            readonly List<(Vector2 middle, float radius)> keepRound = new();

            public Builder(Transform root, Vector3 center, List<Vector3> hiderSpots, List<Vector3> hunterSpots, List<Vector3> hidingPlaces,
                List<Vector3> patrol, List<(Light, float, float)> lamps)
            {
                this.root = root;
                this.center = center;
                this.hiderSpots = hiderSpots;
                this.hunterSpots = hunterSpots;
                this.hidingPlaces = hidingPlaces;
                this.patrol = patrol;
                this.lamps = lamps;
                rig = root.gameObject.AddComponent<HauntZooRig>();
                rig.Setup(center);
            }

            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

            Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

            public void Run()
            {
                Ground();
                Perimeter();
                Spots();
                Office();
                Aquarium();
                Aviary();
                Reptiles();
                Cages();
                Elephants();
                Savanna();
                MainGate();
                Kiosks();
                LampPosts();
                Hedges();
                Trees();
                rig.AddMoon(new Vector3(-0.65f, 0.62f, -0.44f), new Color(0.62f, 0.74f, 1f), 0.42f);
                // Next frame: a box's collider that was taken off (collider: false) goes only at the end of this one.
                rig.AfterBuild(Validate);
            }

            // ================= Pieces =================

            /// <summary>A model's box standing at (x, z) on height y, no collider (the plain box where no model has come).</summary>
            GameObject Look(string name, float x, float z, float y, Vector3 size, Color color, string key, float turn = 0f) =>
                ArenaKit.Box(root, name, At(x, z, y + size.y * 0.5f), size, color, Quaternion.Euler(0f, turn, 0f), false, key);

            /// <summary>A model's box with its box for a collider.</summary>
            GameObject Whole(string name, float x, float z, float y, Vector3 size, Color color, string key, float turn = 0f) =>
                ArenaKit.Box(root, name, At(x, z, y + size.y * 0.5f), size, color, Quaternion.Euler(0f, turn, 0f), true, key);

            /// <summary>An invisible box that stops cars.</summary>
            void Stop(string name, Vector3 middle, Vector3 size, Quaternion? rotation = null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(middle, rotation ?? Quaternion.identity);
                go.AddComponent<BoxCollider>().size = size;
            }

            /// <summary>A model wider than what stops a car (a lamp's arms, a tree's crown): the model free, a small collider.</summary>
            void Thin(string name, float x, float z, float y, Vector3 look, Vector2 solid, Color color, string key, float turn = 0f)
            {
                Look(name, x, z, y, look, color, key, turn);
                Stop(name + "Solid", At(x, z, y + look.y * 0.5f), new Vector3(solid.x, look.y, solid.y), Quaternion.Euler(0f, turn, 0f));
            }

            /// <summary>A flat see-through pane of light (or of glass), held out of any model's face by the caller.</summary>
            void Pane(string name, Vector3 middle, Vector3 size, Material material)
            {
                var go = ArenaKit.Box(root, name, middle, size, Color.white, collider: false);
                var renderer = go.GetComponent<Renderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }

            Light PointLight(Vector3 at, Color color, float range, float intensity)
            {
                var go = new GameObject("ZooLight");
                go.transform.SetParent(root, false);
                go.transform.position = at;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = color;
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                return light;
            }

            /// <summary>Letters read by someone looking along <paramref name="view"/> (bright in the dark, as neon).</summary>
            void Letters(string name, Vector3 at, Vector3 view, string text, float size, Color color) =>
                ArenaKit.Label(root, name, at, Quaternion.LookRotation(view), text, size, color);

            /// <summary>A board on a post beside a way in, for someone looking along <paramref name="view"/>.</summary>
            void Sign(float x, float z, Vector3 view, string text)
            {
                var rotation = Quaternion.LookRotation(view);
                ArenaKit.Box(root, "SignPost", At(x, z, 1.5f), new Vector3(0.18f, 3f, 0.18f), Iron, rotation);
                ArenaKit.Box(root, "SignBoard", At(x, z, 3.2f), new Vector3(5.2f, 1.1f, 0.12f), Wood, rotation, false);
                // A letter is about 0.62 em wide and an em 6.4 x the size: long names come smaller, to stay on the board.
                float size = Mathf.Min(0.13f, 4.8f / (0.62f * text.Length * 6.4f));
                Letters("SignText", At(x, z, 3.2f) - view.normalized * 0.09f, view, text, size, new Color(0.96f, 0.9f, 0.7f));
                keepRound.Add((new Vector2(x, z), 4f));
            }

            void Fence(Vector2 a, Vector2 b)
            {
                Vector2 d = b - a;
                float length = d.magnitude;
                int pieces = Mathf.Max(1, Mathf.CeilToInt(length / 12f));
                var rotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.y));
                for (int i = 0; i < pieces; i++)
                {
                    Vector2 m = a + d * ((i + 0.5f) / pieces);
                    ArenaKit.Box(root, "Fence", At(m.x, m.y, 0.79f), new Vector3(0.3f, 1.6f, length / pieces), Wood, rotation, art: "HauntZooFence");
                }
            }

            void KeepOut(float x0, float z0, float x1, float z1) => keepOut.Add(Rect.MinMaxRect(x0, z0, x1, z1));

            bool Clear(float x, float z, float room)
            {
                var p = new Vector2(x, z);
                foreach (var rect in keepOut)
                    if (x > rect.xMin - room && x < rect.xMax + room && z > rect.yMin - room && z < rect.yMax + room) return false;
                foreach (var (middle, radius) in keepRound)
                    if (Vector2.Distance(middle, p) < radius + room) return false;
                return true;
            }

            void Hide(float x, float z)
            {
                hidingPlaces.Add(At(x, z, HeightAt(new Vector2(x, z).magnitude)));
                keepRound.Add((new Vector2(x, z), 5f));
            }

            // ================= The ground, the lake =================

            void Ground()
            {
                // The model shows it; a mesh of the same profile carries the cars (a box could not hold a lake).
                var look = ArenaKit.Box(root, "Ground", At(0f, 0f, -0.25f), new Vector3(304f, 2.5f, 304f), Lawn, collider: false, art: "HauntZooGround");
                if (!ArenaKit.HasModel("HauntZooGround"))
                {
                    look.transform.position = At(0f, 0f, -0.5f);
                    look.transform.localScale = new Vector3(304f, 0.96f, 304f);
                }
                var surface = new GameObject("GroundCollider");
                surface.transform.SetParent(root, false);
                surface.transform.position = center;
                var mesh = GroundMesh();
                surface.AddComponent<MeshCollider>().sharedMesh = mesh;
                rig.Own(mesh);

                // The water, opaque: a car stands in it to its hubs. Its surface is 6 cm under the bank's lip.
                Vector3 lakeSize = new(77.2f, 1.815f, 77.2f);
                Look("Lake", 0f, 0f, WaterLevel - 0.01f, lakeSize, WaterColour, "HauntZooLake");
                keepRound.Add((Vector2.zero, 68f)); // the lake and the ring path: no random piece here

                // The island: a willow to hide under, flamingos asleep in the shallows.
                Thin("Willow", 0f, 0f, Isle - 0.01f, new Vector3(10.18f, 9f, 10.18f), new Vector2(1.3f, 1.3f), Leaf, "HauntZooWillow");
                Hide(4.2f, -3.8f);
                Hide(-4.4f, 3.4f);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40f + R(-10f, 10f), r = R(14f, 30f);
                    var go = Look("Flamingo", Mathf.Cos(a * Mathf.Deg2Rad) * r, Mathf.Sin(a * Mathf.Deg2Rad) * r, Bed, new Vector3(0.93f, 1.7f, 0.5f),
                        new Color(0.94f, 0.72f, 0.75f), "HauntZooFlamingo", R(0f, 360f));
                    rig.AddSway(go.transform, 1.6f, R(0f, 6f));
                }

                // The patrol: round the ring path, then past each house (spokes and fronts).
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    patrol.Add(At(Mathf.Cos(a) * 59f, Mathf.Sin(a) * 59f));
                }
            }

            Mesh GroundMesh()
            {
                int rings = Rings.Length + 1;
                var vertices = new Vector3[rings * (Sectors + 1)];
                for (int s = 0; s <= Sectors; s++)
                {
                    float angle = s * 2f * Mathf.PI / Sectors;
                    var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    for (int r = 0; r < rings; r++)
                    {
                        float radius = r < Rings.Length ? Rings[r] : OctagonRadius(angle);
                        vertices[r + s * rings] = direction * radius + Vector3.up * HeightAt(radius);
                    }
                }
                var triangles = new List<int>(Sectors * rings * 6);
                for (int s = 0; s < Sectors; s++)
                    for (int r = 0; r < rings - 1; r++)
                    {
                        int inner0 = r + s * rings, outer0 = r + 1 + s * rings, inner1 = r + (s + 1) * rings, outer1 = r + 1 + (s + 1) * rings;
                        // Wound so the faces look up (the rings go round from x towards z).
                        triangles.Add(inner0);
                        triangles.Add(outer1);
                        triangles.Add(outer0);
                        if (r == 0) continue; // the first ring is a fan
                        triangles.Add(inner0);
                        triangles.Add(inner1);
                        triangles.Add(outer1);
                    }
                var mesh = new Mesh { name = "HauntZooGroundCollider" };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            static float OctagonRadius(float angle)
            {
                float degrees = angle * Mathf.Rad2Deg;
                float off = Mathf.Repeat(degrees + 22.5f, 45f) - 22.5f;
                return GroundApothem / Mathf.Cos(off * Mathf.Deg2Rad);
            }

            void Perimeter()
            {
                for (int k = 0; k < 8; k++)
                {
                    Vector3 normal = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                    var along = Quaternion.Euler(0f, k * 45f + 90f, 0f);
                    ArenaKit.Box(root, "ZooWall", center + normal * (Apothem + 0.6f) + Vector3.up * 1.5f, new Vector3(1.2f, 3f, 125.25f),
                        Brick, along, art: "HauntZooWall");
                    // The shell over it, out of sight in the fog.
                    Stop("ZooShell", center + normal * (Apothem + 1.2f) + Vector3.up * 20f, new Vector3(2.4f, 40f, 128f), along);
                }
            }

            void Spots()
            {
                // Hiders round the edge, in an order that spreads the first few (the mode gives them out by index).
                foreach (var (x, z) in new[]
                         {
                             (124.7f, 51.7f), (-124.7f, -51.7f), (-51.7f, 124.7f), (51.7f, -124.7f),
                             (124.7f, -51.7f), (-124.7f, 51.7f), (51.7f, 124.7f), (-51.7f, -124.7f),
                             (135f, 0f), (-135f, 0f), (0f, -135f), (0f, 135f),
                             (100f, 100f), (-104f, -92f), (95f, -100f), (-104f, 100f),
                         })
                {
                    hiderSpots.Add(At(x, z));
                    keepRound.Add((new Vector2(x, z), 8f));
                }
            }

            // ================= North: the keepers' office (the hunters' start) =================

            void Office()
            {
                const float x0 = 0f, z0 = 112f;
                Look("Office", x0, z0, 0f, new Vector3(22f, 6.5f, 16f), Concrete, "HauntZooOffice");
                Stop("OfficeWall_W", At(-10.55f, z0, 2.75f), new Vector3(0.9f, 5.5f, 16f));
                Stop("OfficeWall_E", At(10.55f, z0, 2.75f), new Vector3(0.9f, 5.5f, 16f));
                Stop("OfficeWall_N", At(0f, z0 + 7.55f, 2.75f), new Vector3(22f, 5.5f, 0.9f));
                Stop("OfficeWall_SW", At(-7.9f, z0 - 7.55f, 2.75f), new Vector3(5.8f, 5.5f, 0.9f));
                Stop("OfficeWall_SE", At(7.9f, z0 - 7.55f, 2.75f), new Vector3(5.8f, 5.5f, 0.9f));
                Stop("OfficeLintel", At(0f, z0 - 7.55f, 4.75f), new Vector3(10f, 1.5f, 0.9f));
                KeepOut(-13f, z0 - 10f, 13f, z0 + 10f);
                KeepOut(-9f, 66f, 9f, z0);

                // The mode faces hunters south, out of the door. Four spots, a car's length between the rows.
                foreach (var (x, z) in new[] { (-4.5f, -3f), (4.5f, -3f), (-4.5f, 3f), (4.5f, 3f) })
                    hunterSpots.Add(At(x0 + x, z0 + z));

                var warm = ArenaKit.Glow(new Color(1f, 0.82f, 0.5f, 0.9f), 1.25f);
                rig.Own(warm);
                foreach (float s in new[] { -1f, 1f })
                    Pane("OfficeWindow", At(s * 7.85f, z0 - 7.87f, 2.3f), new Vector3(3.7f, 2.2f, 0.03f), warm);
                PointLight(At(0f, z0, 4.4f), LampWarm, 13f, 6f);
                PointLight(At(0f, z0 - 10f, 3.5f), LampWarm, 12f, 4f);
                Letters("OfficeName", At(0f, z0 - 7.95f, 4.65f), Vector3.forward, "BEKÇİ OFİSİ", 0.1f, new Color(0.2f, 0.12f, 0.08f));

                Hide(17f, z0 - 2f);
                Hide(-17f, z0 + 2f);
                patrol.Add(At(0f, z0 - 14f));
            }

            // ================= East: the aquarium, a glowing tunnel to drive through =================

            void Aquarium()
            {
                const float x0 = 108f;
                Look("Aquarium", x0, 0f, 0f, new Vector3(30f, 8f, 20f), new Color(0.2f, 0.34f, 0.5f), "HauntZooAquarium");
                Stop("AquariumNorth", At(x0, 7.25f, 4f), new Vector3(30f, 8f, 5.5f));
                Stop("AquariumSouth", At(x0, -7.25f, 4f), new Vector3(30f, 8f, 5.5f));
                Stop("AquariumOver", At(x0, 0f, 6.6f), new Vector3(30f, 2.8f, 9f));
                KeepOut(x0 - 17f, -12f, x0 + 17f, 12f);
                KeepOut(64f, -7f, 148f, 7f);

                // The tunnel's glass: each side, and overhead (a shark above you). All of it stands clear of the model's
                // faces: the sides 6 cm behind the tunnel's edge, the ceiling 6 cm under the lintels.
                var glass = ArenaKit.Fade(new Color(0.28f, 0.62f, 0.95f, 0.2f));
                rig.Own(glass);
                foreach (float s in new[] { -1f, 1f })
                    Pane("TunnelGlass", At(x0, s * 4.56f, 2.6f), new Vector3(28.3f, 5.2f, 0.03f), glass);
                Pane("TunnelGlassOver", At(x0, 0f, 5.14f), new Vector3(28.3f, 0.03f, 9f), glass);

                // The windows on the two long faces: 8 cm out of the plates, between the pilasters.
                var pane = ArenaKit.Glow(new Color(AquariumBlue.r, AquariumBlue.g, AquariumBlue.b, 0.85f), 1.2f);
                rig.Own(pane);
                rig.AddPulsing(pane, AquariumBlue, 1.2f, 0.85f);
                foreach (float s in new[] { -1f, 1f })
                    for (int k = 0; k < 6; k++)
                        Pane("AquariumWindow", At(x0 - 14.2f + (k + 0.5f) * 4.8f, s * 9.8f, 3.9f), new Vector3(3.9f, 5.2f, 0.03f), pane);

                // The blue light, inside and spilling out of both ends and both faces: the glow gives a car away.
                foreach (var (x, z, y, range, intensity) in new[]
                         {
                             (-8f, 0f, 4.4f, 15f, 11f), (8f, 0f, 4.4f, 15f, 11f),
                             (-16.5f, 0f, 3.5f, 18f, 12f), (16.5f, 0f, 3.5f, 18f, 12f),
                             (0f, 13f, 4f, 18f, 12f), (0f, -13f, 4f, 18f, 12f),
                         })
                    rig.AddPulsing(PointLight(At(x0 + x, z, y), AquariumBlue, range, intensity), intensity);
                Letters("AquariumName", At(x0 - 14f, 0f, 9.6f), Vector3.right, "AKVARYUM", 0.42f, new Color(0.45f, 0.82f, 1f));

                // Fish in both side tanks, a shark over the tunnel, up and down.
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < 8; i++)
                    {
                        var go = Look("Fish", x0, s * 6.7f, 0f, new Vector3(1.4f, 0.7f, 0.34f), new Color(0.95f, 0.55f, 0.15f), "HauntZooFish");
                        rig.AddSwimmer(go.transform, At(x0, s * R(5.7f, 8.4f), R(1.2f, 4.9f)), R(6f, 12.5f), R(0.25f, 0.6f), R(0f, 6.28f), R(0.2f, 0.6f));
                    }
                var shark = Look("Shark", x0, 0f, 0f, new Vector3(6f, 2f, 2.8f), new Color(0.44f, 0.52f, 0.59f), "HauntZooShark");
                rig.AddSwimmer(shark.transform, At(x0, 0f, 6.42f), 10.5f, 0.16f, 0f, 0.3f);

                Hide(x0, 2.2f);                 // in the tunnel, in the light
                Hide(x0 + 6f, 16.5f);
                Hide(x0 - 6f, -16.5f);
                Hide(x0 + 20f, -4f);
                patrol.Add(At(x0, 0f));
                patrol.Add(At(x0 + 22f, 0f));
            }

            // ================= West: the aviary =================

            void Aviary()
            {
                const float x0 = -104f;
                const int segments = 24;
                const float radius = 11.85f;
                Look("Aviary", x0, 0f, 0f, new Vector3(24.16f, 16f, 24.16f), Iron, "HauntZooAviary");
                // The wall of the cage: 24 straight stops but the eight at the two doors (east and west).
                float chord = 2f * radius * Mathf.Tan(Mathf.PI / segments) + 0.3f;
                for (int i = 0; i < segments; i++)
                {
                    if (i is 22 or 23 or 0 or 1 or 10 or 11 or 12 or 13) continue;
                    float mid = (i + 0.5f) * 15f * Mathf.Deg2Rad;
                    var direction = new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid));
                    Stop("AviaryWire", At(x0, 0f, 3f) + direction * radius, new Vector3(0.5f, 6f, chord), Quaternion.LookRotation(Vector3.Cross(Vector3.up, direction)));
                }
                Stop("AviaryTree", At(x0, 0f, 3f), new Vector3(1.6f, 6f, 1.6f));
                KeepOut(x0 - 15f, -15f, x0 + 15f, 15f);
                KeepOut(-92f, -7f, -66f, 7f);

                // White birds circling in the dome.
                for (int i = 0; i < 7; i++)
                {
                    var go = Look("Bird", x0, 0f, 0f, new Vector3(1f, 0.55f, 1.6f), Color.white, "HauntZooBird");
                    rig.AddFlyer(go.transform, At(x0, 0f, R(5.5f, 10.5f)), R(3.5f, 7.5f), R(0.4f, 0.8f) * (i % 2 == 0 ? 1f : -1f), R(0f, 6.28f));
                }
                PointLight(At(x0, 0f, 9f), new Color(0.75f, 0.8f, 1f), 18f, 7f);
                Sign(x0 + 16f, 11f, Vector3.left, "KUŞ EVİ");

                Hide(x0 + 1f, 7.5f);
                Hide(x0 - 1f, -7.5f);
                Hide(x0 - 19f, 8f);
                patrol.Add(At(x0 + 20f, 0f));
                patrol.Add(At(x0 - 22f, 0f));
            }

            // ================= South-east: the reptile house =================

            void Reptiles()
            {
                const float x0 = 76f, z0 = -76f;
                Whole("ReptileHouse", x0, z0, 0f, new Vector3(24f, 6.05f, 14.06f), Brick, "HauntZooReptile");
                KeepOut(x0 - 14f, z0 - 9f, x0 + 14f, z0 + 9f);
                var pane = ArenaKit.Glow(new Color(ReptileGreen.r, ReptileGreen.g, ReptileGreen.b, 0.55f), 0.8f);
                rig.Own(pane);
                foreach (float s in new[] { -1f, 1f })
                    Pane("ReptileGlow", At(x0, z0 + s * 6.86f, 3.3f), new Vector3(23f, 1.7f, 0.03f), pane);
                foreach (float s in new[] { -1f, 1f })
                    PointLight(At(x0, z0 + s * 9.5f, 3.2f), ReptileGreen, 13f, 5f);
                Letters("ReptileName", At(x0, z0 + 2f, 7.1f), Vector3.back, "SÜRÜNGENLER", 0.28f, new Color(0.55f, 1f, 0.7f));

                // Crocodiles asleep on the lawn: low, but they stop a car.
                foreach (var (x, z, turn) in new[] { (57f, -84f, 35f), (97f, -64f, 200f), (95f, -84f, 120f) })
                {
                    Whole("Croc", x, z, -0.01f, new Vector3(5.5f, 0.8f, 1.66f), new Color(0.3f, 0.35f, 0.23f), "HauntZooCroc", turn);
                    keepRound.Add((new Vector2(x, z), 4f));
                }
                Hide(x0, z0 - 11f);
                Hide(x0 + 16f, z0 - 3f);
                patrol.Add(At(x0, z0 + 12f));
            }

            // ================= North-east: the cages =================

            void Cages()
            {
                // An L of cages, their barred fronts to the lake.
                foreach (var (x, z, turn, key) in new[]
                         {
                             (60f, 92f, 180f, "HauntZooCage"), (72f, 92f, 180f, "HauntZooCageBear"), (84f, 92f, 180f, "HauntZooCage"),
                             (92f, 80f, 270f, "HauntZooCageBear"), (92f, 68f, 270f, "HauntZooCage"),
                         })
                {
                    Whole("Cage", x, z, 0f, new Vector3(9f, 5f, 7f), Iron, key, turn);
                    PointLight(At(x, z, 4.1f), new Color(1f, 0.9f, 0.65f), 8f, 1.8f);
                }
                KeepOut(54f, 87f, 90f, 97f);
                KeepOut(87f, 62f, 97f, 87f);
                Sign(76f, 80f, Vector3.forward, "VAHŞİ HAYVANLAR");
                Hide(72f, 101f);
                Hide(100f, 74f);
                Hide(89f, 89f + 12f);
                patrol.Add(At(72f, 72f));
            }

            // ================= North-west: the sleeping elephants =================

            void Elephants()
            {
                // The paddock (x -98 .. -66, z 66 .. 98): a way in on each of two sides and at the far end.
                Vector2 nw = new(-98f, 98f), ne = new(-66f, 98f), se = new(-66f, 66f), sw = new(-98f, 66f);
                Fence(sw, new Vector2(-88f, 66f));
                Fence(new Vector2(-76f, 66f), se);
                Fence(se, new Vector2(-66f, 76f));
                Fence(new Vector2(-66f, 88f), ne);
                Fence(ne, new Vector2(-78f, 98f));
                Fence(new Vector2(-90f, 98f), nw);
                Fence(nw, sw);
                KeepOut(-100f, 64f, -64f, 100f);

                foreach (var (x, z, turn) in new[] { (-84f, 86f, 20f), (-75f, 74f, 205f) })
                {
                    var look = Look("ElephantSleep", x, z, 0f, new Vector3(9.04f, 3.4f, 5f), new Color(0.49f, 0.51f, 0.54f), "HauntZooElephantSleep", turn);
                    rig.AddSleeper(look.transform, 0.016f, x * 0.1f);
                    Stop("ElephantBody", At(x, z, 1.6f), new Vector3(7.5f, 3.2f, 3.6f), Quaternion.Euler(0f, turn, 0f));
                }
                Sign(-58f, 68f, new Vector3(-1f, 0f, 1f), "FİLLER");
                PointLight(At(-82f, 80f, 7f), new Color(0.75f, 0.82f, 1f), 18f, 3f);
                Hide(-91f, 76f);
                Hide(-104f, 82f);
                patrol.Add(At(-82f, 62f));
            }

            // ================= South-west: the savanna =================

            void Savanna()
            {
                // Two paddocks (a five-sided fence and a divider), each with its own gaps; dry earth underfoot.
                Vector2 a = new(-70f, -66f), b = new(-118f, -66f), c = new(-118f, -90f), d = new(-90f, -118f), e = new(-70f, -118f);
                Fence(a, new Vector2(-74f, -66f));
                Fence(new Vector2(-86f, -66f), new Vector2(-100f, -66f));
                Fence(new Vector2(-112f, -66f), b);
                Fence(b, c);
                Fence(c, d);
                Fence(d, e);
                Fence(e, new Vector2(-70f, -98f));
                Fence(new Vector2(-70f, -86f), a);
                // The divider, with a gap in the middle.
                Fence(new Vector2(-94f, -66f), new Vector2(-94f, -84f));
                Fence(new Vector2(-94f, -96f), new Vector2(-94f, -114f));
                KeepOut(-120f, -120f, -68f, -64f);

                Vector3 giraffe = new(3.68f, 5.5f, 0.84f);
                foreach (var (x, z, turn) in new[] { (-108f, -78f, 30f), (-78f, -106f, 200f), (-86f, -75f, 120f) })
                {
                    var look = Look("Giraffe", x, z, -0.01f, giraffe, new Color(0.86f, 0.72f, 0.36f), "HauntZooGiraffe", turn);
                    rig.AddSway(look.transform, 0.8f, x);
                    Stop("GiraffeLegs", At(x, z, 2.7f), new Vector3(2f, 5.4f, 0.8f), Quaternion.Euler(0f, turn, 0f));
                }
                Thin("Baobab", -82f, -90f, -0.01f, new Vector3(8.17f, 9f, 8.29f), new Vector2(3.4f, 3.4f), Leaf, "HauntZooBaobab");
                Whole("Kopje", -100f, -100f, -0.01f, new Vector3(6f, 3.2f, 5f), Rock, "HauntZooRock", 25f);
                Whole("Kopje", -76f, -80f, -0.01f, new Vector3(6f, 3.2f, 5f), Rock, "HauntZooRock", 200f);
                Sign(-56f, -66f, new Vector3(-1f, 0f, -1f), "SAVANA");
                PointLight(At(-92f, -92f, 8f), new Color(0.85f, 0.8f, 0.7f), 20f, 3f);
                Hide(-82f, -97f);
                Hide(-107f, -93f);
                Hide(-103f, -75f);
                patrol.Add(At(-80f, -60f));
            }

            // ================= South: the main gate, locked =================

            void MainGate()
            {
                Whole("MainGate", 0f, -147.5f, 0f, new Vector3(24f, 9f, 3f), new Color(0.71f, 0.68f, 0.6f), "HauntZooGate");
                KeepOut(-14f, -150f, 14f, -143f);
                KeepOut(-9f, -143f, 9f, -66f);
                Letters("GateName", At(0f, -147.03f, 6.75f), Vector3.back, "HAYVANAT BAHÇESİ", 0.17f, new Color(1f, 0.85f, 0.45f));
                foreach (float s in new[] { -1f, 1f })
                {
                    var light = PointLight(At(s * 10f, -146.8f, 7.6f), LampWarm, 16f, 3f);
                    lamps.Add((light, s * 2.3f + 9f, 3f));
                }
                Hide(19f, -140f);
                Hide(-19f, -140f);
                patrol.Add(At(0f, -125f));
                patrol.Add(At(0f, -90f));
            }

            // ================= On the way round =================

            void Kiosks()
            {
                var lit = ArenaKit.Glow(new Color(1f, 0.82f, 0.45f, 0.9f), 1.15f);
                rig.Own(lit);
                foreach (var (x, z) in new[] { (68f, 30f), (-30f, 68f), (-68f, -30f), (30f, -68f) })
                {
                    float turn = Quaternion.LookRotation(new Vector3(-x, 0f, -z)).eulerAngles.y;
                    var rotation = Quaternion.Euler(0f, turn, 0f);
                    Look("Kiosk", x, z, 0f, new Vector3(5f, 4.5f, 5f), new Color(0.72f, 0.23f, 0.23f), "HauntZooKiosk", turn);
                    Stop("KioskBody", At(x, z, 2f), new Vector3(4.2f, 4f, 3.7f), rotation);
                    Pane("KioskWindow", At(x, z, 1.8f) + rotation * Vector3.forward * 1.66f, new Vector3(3f, 1.2f, 0.03f), lit);
                    keepRound.Add((new Vector2(x, z), 5f));
                    PointLight(At(x, z, 1.8f) + rotation * Vector3.forward * 3f, LampWarm, 9f, 2.2f);
                    // Behind it, from the ring.
                    Vector2 behind = new Vector2(x, z).normalized * (new Vector2(x, z).magnitude + 6f);
                    Hide(behind.x, behind.y);
                }
            }

            void LampPosts()
            {
                Vector3 look = new(1.34f, 4.6f, 1.34f);
                int seed = 0;
                void Post(float r, float degrees)
                {
                    float a = degrees * Mathf.Deg2Rad;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    Thin("ZooLamp", x, z, -0.01f, look, new Vector2(0.4f, 0.4f), Iron, "HauntZooLamp");
                    var light = PointLight(At(x, z, 4.3f), LampWarm, 15f, 2.6f);
                    lamps.Add((light, seed++ * 3.1f, 2.6f));
                }
                // The outer edge of the ring every 22.5 degrees, off the spokes (at each 45); the inner edge every 45.
                for (int k = 0; k < 16; k++) Post(67.5f, 11.25f + k * 22.5f);
                for (int k = 0; k < 8; k++) Post(50.5f, 22.5f + k * 45f);
            }

            void Hedges()
            {
                Vector3 size = new(10f, 2.2f, 1.8f);
                float[] angles = { 5f, 18f, 62f, 75f, 110f, 124f, 158f, 172f, 188f, 202f, 248f, 262f, 280f, 296f, 338f, 352f };
                foreach (float degrees in angles)
                {
                    float r = R(76f, 92f);
                    float a = degrees * Mathf.Deg2Rad;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    if (!Clear(x, z, 6f)) continue;
                    Whole("Hedge", x, z, -0.01f, size, Leaf, "HauntZooHedge", 90f - degrees);
                    keepRound.Add((new Vector2(x, z), 6f));
                }
            }

            void Trees()
            {
                Vector3 look = new(4.87f, 7.5f, 4.7f);
                // A loose ring of them on the lawn between the bank and the path.
                for (int k = 0; k < 14; k++)
                {
                    float a = (k * 360f / 14f + 12f + R(-6f, 6f)) * Mathf.Deg2Rad, r = R(43.5f, 48f);
                    Thin("ZooTree", Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.01f, look, new Vector2(0.8f, 0.8f), Leaf, "HauntZooTree", R(0f, 360f));
                }
                int placed = 0;
                for (int i = 0; i < 400 && placed < 84; i++)
                {
                    float x = R(-145f, 145f), z = R(-145f, 145f);
                    // Inside the octagon, a little clear of the wall.
                    if (Mathf.Abs(x) + Mathf.Abs(z) > 202f) continue;
                    if (!Clear(x, z, 3.5f)) continue;
                    Thin("ZooTree", x, z, -0.01f, look, new Vector2(0.8f, 0.8f), Leaf, "HauntZooTree", R(0f, 360f));
                    keepRound.Add((new Vector2(x, z), 7f));
                    placed++;
                }
            }

            // ================= A check for the logs =================

            /// <summary>Every place a car is sent to stands on the ground and clear of what stops cars.</summary>
            void Validate()
            {
                if (!root) return;
                Physics.SyncTransforms();
                int bad = 0;
                void Check(string what, Vector3 p, Vector3 half)
                {
                    // (The cars already standing on their starts don't count as ground.)
                    bool ground = false;
                    foreach (var hit in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.attachedRigidbody && Mathf.Abs(hit.point.y - p.y) < 0.6f) ground = true;
                    Vector3 middle = p + Vector3.up * (half.y + 0.45f);
                    bool free = true;
                    foreach (var other in Physics.OverlapBox(middle, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!other.attachedRigidbody) free = false; // cars already standing there don't count
                    if (ground && free) return;
                    bad++;
                    Debug.LogWarning($"[CarParty] {ArenaName}: {what} at {p - center} is {(ground ? "blocked" : "off the ground")}.");
                }
                Vector3 car = new(1.1f, 0.5f, 2.3f), small = new(0.8f, 0.4f, 0.8f);
                foreach (var p in hiderSpots) Check("hider start", p, car);
                foreach (var p in hunterSpots) Check("hunter start", p, car);
                foreach (var p in hidingPlaces) Check("hiding place", p, small);
                foreach (var p in patrol) Check("patrol point", p, small);
                Debug.Log($"[CarParty] {ArenaName} built: {hiderSpots.Count} hider starts, {hunterSpots.Count} hunter starts, " +
                          $"{hidingPlaces.Count} hiding places, {patrol.Count} patrol points, {lamps.Count} lamps, {bad} bad.");
            }
        }
    }
}
