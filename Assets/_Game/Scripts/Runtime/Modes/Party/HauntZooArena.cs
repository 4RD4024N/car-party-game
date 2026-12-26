using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>Night hunt zoo: 300 m octagon, ring path round a drivable lake with an island, spokes to the houses. Built alike on every machine; (x, z) from the middle; models and boxes from ArtSource/Maps/_build/HauntZoo.py</summary>
    public static class HauntZooArena
    {
        public const string ArenaName = "Gece Hayvanat Bahçesi";

        public const float Apothem = 150f;

        /// <summary>This map's night for SetNight: cold moonlit blue</summary>
        public static readonly (Color fog, float density, Color ambient, Color hunterFog, float hunterDensity, Color hunterAmbient) Night =
            (new Color(0.12f, 0.16f, 0.24f), 0.019f, new Color(0.22f, 0.26f, 0.34f),
             new Color(0.17f, 0.11f, 0.13f), 0.016f, new Color(0.28f, 0.19f, 0.23f));

        // same numbers as HauntZoo.py height_at / rings
        internal const float Bed = -0.35f, Isle = 1f, WaterLevel = -0.06f;
        internal const float WaterInner = 10.14f, WaterOuter = 38.3f;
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

        public static void Build(Transform root, Vector3 center, List<Vector3> hiderSpots, List<Vector3> hunterSpots,
            List<Vector3> hidingPlaces, List<Vector3> patrol, List<(Light light, float seed, float level)> lamps)
        {
            new Builder(root, center, hiderSpots, hunterSpots, hidingPlaces, patrol, lamps).Run();
        }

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
                Attractions();
                LampPosts();
                Benches();
                Hedges();
                Trees();
                Undergrowth();
                rig.AddMoon(new Vector3(-0.65f, 0.62f, -0.44f), new Color(0.62f, 0.74f, 1f), 0.95f);
                // a collider taken off a box goes only at the end of the frame
                rig.AfterBuild(Validate);
            }


            GameObject Look(string name, float x, float z, float y, Vector3 size, Color color, string key, float turn = 0f) =>
                ArenaKit.Box(root, name, At(x, z, y + size.y * 0.5f), size, color, Quaternion.Euler(0f, turn, 0f), false, key);

            GameObject Whole(string name, float x, float z, float y, Vector3 size, Color color, string key, float turn = 0f) =>
                ArenaKit.Box(root, name, At(x, z, y + size.y * 0.5f), size, color, Quaternion.Euler(0f, turn, 0f), true, key);

            void Stop(string name, Vector3 middle, Vector3 size, Quaternion? rotation = null)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(middle, rotation ?? Quaternion.identity);
                go.AddComponent<BoxCollider>().size = size;
            }

            /// <summary>Model wider than what stops a car: model free, small collider</summary>
            void Thin(string name, float x, float z, float y, Vector3 look, Vector2 solid, Color color, string key, float turn = 0f)
            {
                Look(name, x, z, y, look, color, key, turn);
                Stop(name + "Solid", At(x, z, y + look.y * 0.5f), new Vector3(solid.x, look.y, solid.y), Quaternion.Euler(0f, turn, 0f));
            }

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

            void Letters(string name, Vector3 at, Vector3 view, string text, float size, Color color) =>
                ArenaKit.Label(root, name, at, Quaternion.LookRotation(view), text, size, color);

            void Sign(float x, float z, Vector3 view, string text)
            {
                var rotation = Quaternion.LookRotation(view);
                ArenaKit.Box(root, "SignPost", At(x, z, 1.5f), new Vector3(0.18f, 3f, 0.18f), Iron, rotation);
                ArenaKit.Box(root, "SignBoard", At(x, z, 3.2f), new Vector3(5.2f, 1.1f, 0.12f), Wood, rotation, false);
                // letter ~0.62 em wide, em is 6.4 x the size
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


            void Ground()
            {
                // a mesh of the same profile carries the cars (a box cannot hold a lake)
                var look = ArenaKit.Box(root, "Ground", At(0f, 0f, -0.25f), new Vector3(304f, 2.5f, 304f), Lawn, collider: false, art: "HauntZooGround");
                HauntLook.Wear(look, HauntLook.Ground("HauntZooGround", center, 1f, 0.6f));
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

                // water is opaque: surface 6 cm under the bank's lip
                Vector3 lakeSize = new(77.2f, 1.815f, 77.2f);
                Look("Lake", 0f, 0f, WaterLevel - 0.01f, lakeSize, WaterColour, "HauntZooLake");
                keepRound.Add((Vector2.zero, 68f));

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
                        // wound so faces look up
                        triangles.Add(inner0);
                        triangles.Add(outer1);
                        triangles.Add(outer0);
                        if (r == 0) continue;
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
                    Stop("ZooShell", center + normal * (Apothem + 1.2f) + Vector3.up * 20f, new Vector3(2.4f, 40f, 128f), along);
                }
            }

            void Spots()
            {
                // hiders round the edge, ordered to spread the first few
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

                // the mode faces hunters south; a car's length between rows
                foreach (var (x, z) in new[] { (-4.5f, -3f), (4.5f, -3f), (-4.5f, 3f), (4.5f, 3f) })
                    hunterSpots.Add(At(x0 + x, z0 + z));

                var warm = ArenaKit.Glow(new Color(1f, 0.82f, 0.5f, 0.9f), 1.25f);
                rig.Own(warm);
                foreach (float s in new[] { -1f, 1f })
                    Pane("OfficeWindow", At(s * 7.85f, z0 - 7.87f, 2.3f), new Vector3(3.7f, 2.2f, 0.03f), warm);
                PointLight(At(0f, z0, 4.4f), LampWarm, 13f, 6f);
                PointLight(At(0f, z0 - 10f, 3.5f), LampWarm, 12f, 4f);

                Hide(17f, z0 - 2f);
                Hide(-17f, z0 + 2f);
                patrol.Add(At(0f, z0 - 14f));
            }


            void Aquarium()
            {
                const float x0 = 108f;
                Look("Aquarium", x0, 0f, 0f, new Vector3(30f, 8f, 20f), new Color(0.2f, 0.34f, 0.5f), "HauntZooAquarium");
                Stop("AquariumNorth", At(x0, 7.25f, 4f), new Vector3(30f, 8f, 5.5f));
                Stop("AquariumSouth", At(x0, -7.25f, 4f), new Vector3(30f, 8f, 5.5f));
                Stop("AquariumOver", At(x0, 0f, 6.6f), new Vector3(30f, 2.8f, 9f));
                KeepOut(x0 - 17f, -12f, x0 + 17f, 12f);
                KeepOut(64f, -7f, 148f, 7f);

                // glass stands clear of model faces: 6 cm behind the edge, 6 cm under the lintels
                var glass = ArenaKit.Fade(new Color(0.28f, 0.62f, 0.95f, 0.2f));
                rig.Own(glass);
                foreach (float s in new[] { -1f, 1f })
                    Pane("TunnelGlass", At(x0, s * 4.56f, 2.6f), new Vector3(28.3f, 5.2f, 0.03f), glass);
                Pane("TunnelGlassOver", At(x0, 0f, 5.14f), new Vector3(28.3f, 0.03f, 9f), glass);

                // 8 cm out of the plates, between pilasters
                var pane = ArenaKit.Glow(new Color(AquariumBlue.r, AquariumBlue.g, AquariumBlue.b, 0.85f), 1.2f);
                rig.Own(pane);
                rig.AddPulsing(pane, AquariumBlue, 1.2f, 0.85f);
                foreach (float s in new[] { -1f, 1f })
                    for (int k = 0; k < 6; k++)
                        Pane("AquariumWindow", At(x0 - 14.2f + (k + 0.5f) * 4.8f, s * 9.8f, 3.9f), new Vector3(3.9f, 5.2f, 0.03f), pane);

                // the glow gives a car away
                foreach (var (x, z, y, range, intensity) in new[]
                         {
                             (-8f, 0f, 4.4f, 15f, 11f), (8f, 0f, 4.4f, 15f, 11f),
                             (-16.5f, 0f, 3.5f, 18f, 12f), (16.5f, 0f, 3.5f, 18f, 12f),
                             (0f, 13f, 4f, 18f, 12f), (0f, -13f, 4f, 18f, 12f),
                         })
                    rig.AddPulsing(PointLight(At(x0 + x, z, y), AquariumBlue, range, intensity), intensity);

                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < 8; i++)
                    {
                        var go = Look("Fish", x0, s * 6.7f, 0f, new Vector3(1.4f, 0.7f, 0.34f), new Color(0.95f, 0.55f, 0.15f), "HauntZooFish");
                        rig.AddSwimmer(go.transform, At(x0, s * R(5.7f, 8.4f), R(1.2f, 4.9f)), R(6f, 12.5f), R(0.25f, 0.6f), R(0f, 6.28f), R(0.2f, 0.6f));
                    }
                var shark = Look("Shark", x0, 0f, 0f, new Vector3(6f, 2f, 2.8f), new Color(0.44f, 0.52f, 0.59f), "HauntZooShark");
                rig.AddSwimmer(shark.transform, At(x0, 0f, 6.42f), 10.5f, 0.16f, 0f, 0.3f);

                Hide(x0, 2.2f);
                Hide(x0 + 6f, 16.5f);
                Hide(x0 - 6f, -16.5f);
                Hide(x0 + 20f, -4f);
                patrol.Add(At(x0, 0f));
                patrol.Add(At(x0 + 22f, 0f));
            }


            void Aviary()
            {
                const float x0 = -104f;
                const int segments = 24;
                const float radius = 11.85f;
                Look("Aviary", x0, 0f, 0f, new Vector3(24.16f, 16f, 24.16f), Iron, "HauntZooAviary");
                // 24 straight stops but the eight at the two doors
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

                for (int i = 0; i < 7; i++)
                {
                    var go = Look("Bird", x0, 0f, 0f, new Vector3(1f, 0.55f, 1.6f), Color.white, "HauntZooBird");
                    rig.AddFlyer(go.transform, At(x0, 0f, R(5.5f, 10.5f)), R(3.5f, 7.5f), R(0.4f, 0.8f) * (i % 2 == 0 ? 1f : -1f), R(0f, 6.28f));
                }
                PointLight(At(x0, 0f, 9f), new Color(0.75f, 0.8f, 1f), 18f, 7f);

                Hide(x0 + 1f, 7.5f);
                Hide(x0 - 1f, -7.5f);
                Hide(x0 - 19f, 8f);
                patrol.Add(At(x0 + 20f, 0f));
                patrol.Add(At(x0 - 22f, 0f));
            }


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

                // low, but they stop a car
                foreach (var (x, z, turn) in new[] { (57f, -84f, 35f), (97f, -64f, 200f), (95f, -84f, 120f) })
                {
                    Whole("Croc", x, z, -0.01f, new Vector3(5.5f, 0.8f, 1.66f), new Color(0.3f, 0.35f, 0.23f), "HauntZooCroc", turn);
                    keepRound.Add((new Vector2(x, z), 4f));
                }
                Hide(x0, z0 - 11f);
                Hide(x0 + 16f, z0 - 3f);
                patrol.Add(At(x0, z0 + 12f));
            }


            void Cages()
            {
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
                Hide(72f, 101f);
                Hide(100f, 74f);
                Hide(89f, 89f + 12f);
                patrol.Add(At(72f, 72f));
            }


            void Elephants()
            {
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
                PointLight(At(-82f, 80f, 7f), new Color(0.75f, 0.82f, 1f), 18f, 3f);
                Hide(-91f, 76f);
                Hide(-104f, 82f);
                patrol.Add(At(-82f, 62f));
            }


            void Savanna()
            {
                Vector2 a = new(-70f, -66f), b = new(-118f, -66f), c = new(-118f, -90f), d = new(-90f, -118f), e = new(-70f, -118f);
                Fence(a, new Vector2(-74f, -66f));
                Fence(new Vector2(-86f, -66f), new Vector2(-100f, -66f));
                Fence(new Vector2(-112f, -66f), b);
                Fence(b, c);
                Fence(c, d);
                Fence(d, e);
                Fence(e, new Vector2(-70f, -98f));
                Fence(new Vector2(-70f, -86f), a);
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
                PointLight(At(-92f, -92f, 8f), new Color(0.85f, 0.8f, 0.7f), 20f, 3f);
                Hide(-82f, -97f);
                Hide(-107f, -93f);
                Hide(-103f, -75f);
                patrol.Add(At(-80f, -60f));
            }


            void MainGate()
            {
                Whole("MainGate", 0f, -147.5f, 0f, new Vector3(24f, 9f, 3f), new Color(0.71f, 0.68f, 0.6f), "HauntZooGate");
                KeepOut(-14f, -150f, 14f, -143f);
                KeepOut(-9f, -143f, 9f, -66f);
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
                    Vector2 behind = new Vector2(x, z).normalized * (new Vector2(x, z).magnitude + 6f);
                    Hide(behind.x, behind.y);
                }
            }

            // what a visitor would stop at, and a hider behind
            void Attractions()
            {
                const float cx = -38f, cz = 100f;
                Look("Carousel", cx, cz, -0.01f, new Vector3(12.64f, 8.4f, 12.64f), new Color(0.72f, 0.23f, 0.23f), "HauntZooCarousel");
                for (int i = 0; i < 3; i++) Stop("CarouselSolid", At(cx, cz, 2.5f), new Vector3(11.7f, 5f, 5.2f), Quaternion.Euler(0f, i * 60f, 0f));
                keepRound.Add((new Vector2(cx, cz), 9f));
                PointLight(At(cx, cz, 3.4f), LampWarm, 13f, 3f);
                Hide(cx - 10f, cz + 3f);
                patrol.Add(At(cx + 2f, cz - 14f));

                const float px = 38f, pz = -104f;
                Look("Penguins", px, pz, -0.01f, new Vector3(9.91f, 3.25f, 9.67f), Rock, "HauntZooPenguins", 140f);
                for (int i = 0; i < 3; i++) Stop("PenguinsSolid", At(px, pz, 0.7f), new Vector3(9f, 1.4f, 4.6f), Quaternion.Euler(0f, i * 60f, 0f));
                keepRound.Add((new Vector2(px, pz), 7.5f));
                PointLight(At(px, pz, 4f), new Color(0.7f, 0.88f, 1f), 12f, 2.6f);
                Hide(px + 9f, pz + 2f);

                foreach (var (x, z, turn) in new[] { (12f, 78f, 200f), (-78f, 12f, 110f), (-12f, -80f, 20f), (78f, -14f, 290f) })
                {
                    if (!Clear(x, z, 1f)) continue;
                    Whole("ZooBoard", x, z, -0.01f, new Vector3(3.9f, 3.1f, 1.2f), Wood, "HauntZooBoard", turn);
                    keepRound.Add((new Vector2(x, z), 3.5f));
                }
                foreach (var (x, z) in new[] { (-13f, 88f), (13f, -92f), (-86f, -14f), (84f, 16f), (58f, 58f), (-56f, 60f), (-56f, -58f), (56f, -56f), (24f, -124f), (-24f, -118f), (-24f, 124f), (30f, 112f) })
                {
                    if (!Clear(x, z, 2f)) continue;
                    Whole("ZooPlanter", x, z, -0.01f, new Vector3(4.4f, 1.97f, 4.4f), Leaf, "HauntZooPlanter", x * 7f);
                    keepRound.Add((new Vector2(x, z), 4.5f));
                }
                foreach (var (x, z, turn) in new[] { (-22f, 88f, 40f), (22f, -86f, 215f), (88f, 26f, 120f), (-84f, 30f, 300f) })
                {
                    if (!Clear(x, z, 1.5f)) continue;
                    Whole("ZooCart", x, z, -0.01f, new Vector3(3.26f, 2.95f, 1.9f), new Color(0.72f, 0.23f, 0.23f), "HauntZooCart", turn);
                    keepRound.Add((new Vector2(x, z), 4f));
                }
            }

            // between the lamps of the ring path, looking at the lake; none where a kiosk or a spoke is
            void Benches()
            {
                foreach (float degrees in new[] { 45f, 67.5f, 135f, 157.5f, 225f, 247.5f, 315f, 337.5f })
                {
                    float a = degrees * Mathf.Deg2Rad;
                    float x = Mathf.Cos(a) * 67.6f, z = Mathf.Sin(a) * 67.6f;
                    Whole("ZooBench", x, z, -0.01f, new Vector3(3.6f, 1.26f, 0.9f), Wood, "HauntZooBench", Quaternion.LookRotation(new Vector3(-x, 0f, -z)).eulerAngles.y);
                }
            }

            // looks only: a car drives through
            void Undergrowth()
            {
                Vector3 bush = new(3.5f, 1.7f, 3.5f), grass = new(6f, 1.8f, 6f), reeds = new(3.5f, 2.32f, 2.19f);
                for (int k = 0; k < 22; k++)
                {
                    float a = (k * 360f / 22f + R(-6f, 6f)) * Mathf.Deg2Rad, r = R(35.5f, 38.5f);
                    Look("Reeds", Mathf.Cos(a) * r, Mathf.Sin(a) * r, HeightAt(r) - 0.05f, reeds, Leaf, "HauntZooReeds", 90f - a * Mathf.Rad2Deg);
                }
                int placed = 0;
                for (int i = 0; i < 300 && placed < 54; i++)
                {
                    float x = R(-144f, 144f), z = R(-144f, 144f);
                    if (Mathf.Abs(x) + Mathf.Abs(z) > 200f || !Clear(x, z, -3.6f) || new Vector2(x, z).magnitude < 74f) continue;
                    foreach (var rect in keepOut)
                        if (rect.Contains(new Vector2(x, z))) goto next;
                    bool tall = placed % 5 < 2;
                    Look(tall ? "TallGrass" : "Bush", x, z, -0.01f, tall ? grass : bush, Leaf, tall ? "HauntTallGrass" : "HauntBush", R(0f, 360f));
                    placed++;
                    next: ;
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
                // outer edge every 22.5 deg off the spokes, inner every 45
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
                // farther out, a broken second row
                for (int k = 0; k < 24; k++)
                {
                    float a = (k * 15f + 7f + R(-3f, 3f)) * Mathf.Deg2Rad, r = R(104f, 134f);
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    if (!Clear(x, z, 5.5f)) continue;
                    Whole("Hedge", x, z, -0.01f, size, Leaf, "HauntZooHedge", 90f - a * Mathf.Rad2Deg + R(-20f, 20f));
                    keepRound.Add((new Vector2(x, z), 6f));
                }
            }

            void Trees()
            {
                Vector3 look = new(4.87f, 7.5f, 4.7f);
                for (int k = 0; k < 14; k++)
                {
                    float a = (k * 360f / 14f + 12f + R(-6f, 6f)) * Mathf.Deg2Rad, r = R(43.5f, 48f);
                    Thin("ZooTree", Mathf.Cos(a) * r, Mathf.Sin(a) * r, -0.01f, look, new Vector2(0.8f, 0.8f), Leaf, "HauntZooTree", R(0f, 360f));
                }
                int placed = 0;
                for (int i = 0; i < 400 && placed < 84; i++)
                {
                    float x = R(-145f, 145f), z = R(-145f, 145f);
                    if (Mathf.Abs(x) + Mathf.Abs(z) > 202f) continue;
                    if (!Clear(x, z, 3.5f)) continue;
                    Thin("ZooTree", x, z, -0.01f, look, new Vector2(0.8f, 0.8f), Leaf, "HauntZooTree", R(0f, 360f));
                    keepRound.Add((new Vector2(x, z), 7f));
                    placed++;
                }
            }


            void Validate()
            {
                if (!root) return;
                Physics.SyncTransforms();
                int bad = 0;
                void Check(string what, Vector3 p, Vector3 half)
                {
                    bool ground = false;
                    foreach (var hit in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.attachedRigidbody && Mathf.Abs(hit.point.y - p.y) < 0.6f) ground = true;
                    Vector3 middle = p + Vector3.up * (half.y + 0.45f);
                    bool free = true;
                    foreach (var other in Physics.OverlapBox(middle, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                        if (!other.attachedRigidbody) free = false;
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
