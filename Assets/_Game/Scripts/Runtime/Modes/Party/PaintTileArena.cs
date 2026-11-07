using System.Collections.Generic;
using CarParty.Cameras;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's "Çini Avlusu": an Ottoman han's courtyard at dusk (docs/MapPlan.md 3.16.4). The floor is an octagon
    /// inside the paint grid's square, İznik tile where it is still bare, with a solid şadırvan in the middle and a ring
    /// of eight lantern columns round it. It knows the map's shape (which cells can take paint, where bombs and bots may
    /// go, the starts) and builds the courtyard; <see cref="PaintMode"/> keeps the rules. Everything scales with the
    /// floor: the 32-cell floor (apothem 48 m) is the size the models are made at, k = apothem / 48.
    /// Edge: a low tiled rim, its collider 2.4 m high, a 26 m shell at the arcade's face and a ceiling at 25 m.
    /// </summary>
    public sealed class PaintTileArena
    {
        /// <summary>The courtyard's own place in the sky (its own, so the bots' cached grid is never another map's).</summary>
        public static readonly Vector3 Centre = new(-3800f, 300f, -1400f);
        public const string MapName = "Çini Avlusu";

        const float Sqrt1_2 = 0.70710678f, Tan225 = 0.41421356f, Cos225 = 0.92387953f;

        // The layout at k = 1 (metres, see ArtSource/Maps/_build/PaintTile.py).
        const float BaseApothem = 48f, RimThick = 1.2f, RimArtHeight = 1.4f, RimColliderHeight = 2.4f, ShellHeight = 26f, CeilingAt = 25f;
        const float FountainApothem = 5f, FountainHeight = 4f, WaterAt = 0.88f, TapRadius = 1.92f, TapAt = 1.32f;
        const float ColumnRing = 0.62f, ColumnApothem = 1.2f, ColumnHeight = 9.5f, ColumnWide = 3.2f, ArmReach = 1.5f, ArmAt = 5.32f;
        const float ArcadeDepth = 8f, ArcadeLength = 47.39f, ArcadeHeight = 15.15f, FrontApothem = 49.2f, RimLength = 40.76f;
        const float ArchLampApothem = 50f, ArchLampAt = 5.9f, LanternSize = 1.4f;
        const float GarlandLength = 22.79f, GarlandHeight = 2.06f, GarlandWidth = 0.36f, GarlandTopAt = 8.2f;
        const float SkylineWidth = 119.18f, SkylineHeight = 120f, SkylineScale = 1.3f, SkylineAway = 270f, GroundBelow = 25f;
        const float SpawnRing = 0.35f;

        static readonly Vector3 SunAngles = new(18f, 235f, 0f);

        static readonly Color Cream = new(0.941f, 0.902f, 0.816f);       // #F0E6D0
        static readonly Color Marble = new(0.847f, 0.82f, 0.745f);       // #D8D1BE
        static readonly Color Cobalt = new(0.122f, 0.278f, 0.722f);      // #1F47B8
        static readonly Color Lead = new(0.486f, 0.51f, 0.541f);         // #7C828A
        static readonly Color Plum = new(0.141f, 0.125f, 0.31f);         // #24204F
        static readonly Color LampLight = new(1f, 0.74f, 0.42f);

        // The bare floor's tile: pale, so that every car's paint stands out on it.
        static readonly Color32 TileA = new(232, 224, 205, 255), TileB = new(222, 214, 196, 255);
        static readonly Color32 TileTeal = new(142, 182, 180, 255), TileBlue = new(132, 155, 198, 255), TileCoral = new(208, 158, 140, 255);
        static readonly Color32 BandTeal = new(166, 198, 192, 255), BandBlue = new(160, 176, 208, 255);

        readonly Vector3 centre;
        readonly int side;
        readonly float cell, half, k;
        readonly bool[] paintable, goodSpot;
        readonly Vector3[] columns = new Vector3[8];

        public int Side => side;
        public int PaintableCount { get; }
        /// <summary>The octagon floor with the paint on it, once <see cref="Build"/> has run.</summary>
        public Mesh FloorMesh { get; private set; }

        public PaintTileArena(Vector3 centre, int side, float cellSize)
        {
            this.centre = centre;
            this.side = side;
            cell = cellSize;
            half = side * cellSize * 0.5f;
            k = half / BaseApothem;
            for (int i = 0; i < 8; i++) columns[i] = Bearing(22.5f + i * 45f) * (half * ColumnRing);

            paintable = new bool[side * side];
            goodSpot = new bool[side * side];
            int count = 0;
            for (int i = 0; i < paintable.Length; i++)
            {
                Vector3 local = CellLocal(i);
                bool can = OctagonEdgeDistance(local) >= -0.8f && local.magnitude >= (FountainApothem + 0.2f) * k;
                float nearestColumn = float.MaxValue;
                foreach (var c in columns) nearestColumn = Mathf.Min(nearestColumn, (local - c).magnitude);
                if (nearestColumn < (ColumnApothem + 0.1f) * k) can = false;
                paintable[i] = can;
                if (can) count++;
                goodSpot[i] = can && OctagonEdgeDistance(local) >= 5f && local.magnitude >= FountainApothem * k / Cos225 + 4f
                    && nearestColumn >= ColumnApothem * k + 3.5f;
            }
            PaintableCount = count;
        }

        // ================= The shape =================

        static Vector3 Bearing(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

        Vector3 CellLocal(int index) => new((index % side + 0.5f) * cell - half, 0f, (index / side + 0.5f) * cell - half);

        // How far inside the octagon (its walls at the apothem; negative: outside).
        float OctagonEdgeDistance(Vector3 local)
        {
            float x = Mathf.Abs(local.x), z = Mathf.Abs(local.z);
            return half - Mathf.Max(Mathf.Max(x, z), (x + z) * Sqrt1_2);
        }

        /// <summary>This cell takes paint (inside the rim, not under the şadırvan or a column).</summary>
        public bool Paintable(int index) => index >= 0 && index < paintable.Length && paintable[index];

        /// <summary>Open floor a car can drive through: fit for a bomb or a bot's next patch.</summary>
        public bool GoodSpot(int index) => index >= 0 && index < goodSpot.Length && goodSpot[index];

        /// <summary>The starts: a ring between the şadırvan and the columns, nose to the middle.</summary>
        public Pose SpawnPose(int rank, int count)
        {
            float angle = rank / (float)Mathf.Max(1, count) * Mathf.PI * 2f + Mathf.PI * 0.25f;
            Vector3 position = centre + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * (half * SpawnRing) + Vector3.up * 0.6f;
            return new Pose(position, ArenaKit.Flat(centre - position));
        }

        /// <summary>A place for a bot with nowhere better to go: on the start ring, further round from where it is.</summary>
        public Vector3 RingPoint(Vector3 from)
        {
            Vector3 away = from - centre;
            away.y = 0f;
            if (away.sqrMagnitude < 1f) away = Vector3.forward;
            return centre + Quaternion.Euler(0f, 40f, 0f) * away.normalized * (half * SpawnRing);
        }

        /// <summary>
        /// A texel (<paramref name="tx"/>, <paramref name="ty"/> of 0-3) of a bare cell: İznik tile, four-petalled on
        /// every other cell, with a teal medallion round the şadırvan and blue bands round the columns and along the rim.
        /// </summary>
        public Color32 BareTexel(int x, int z, int tx, int ty)
        {
            Vector3 local = CellLocal(z * side + x);
            float radius = local.magnitude / k;
            float edge = OctagonEdgeDistance(local) / k;
            bool even = (x + z) % 2 == 0;
            bool middle = tx is 1 or 2 && ty is 1 or 2;
            bool corner = tx is 0 or 3 && ty is 0 or 3;
            if (radius < 12f) return middle ? (even ? TileTeal : TileA) : even ? BandTeal : TileB;
            if (Mathf.Abs(radius - BaseApothem * ColumnRing) < 2.2f) return middle ? TileCoral : BandBlue;
            if (edge < 5f) return middle ? (even ? TileBlue : TileA) : BandBlue;
            if (even) return middle ? TileTeal : TileA;
            return corner ? TileCoral : middle ? TileBlue : TileB;
        }

        // ================= The courtyard (every machine) =================

        /// <summary>Everything but the paint layer, under <paramref name="root"/>; <see cref="FloorMesh"/> is ready after it.</summary>
        public void Build(Transform root)
        {
            var owned = new List<Object>();
            var motionHost = new GameObject("PaintTileMotion");
            motionHost.transform.SetParent(root, false);
            motionHost.transform.position = centre;
            var motion = motionHost.AddComponent<PaintTileMotion>();

            FloorMesh = OctagonFloor(half + 0.3f * k);
            owned.Add(FloorMesh);

            BuildEdge(root);

            var prism = OctagonPrism();
            owned.Add(prism);
            var lampGlow = ArenaKit.Glow(new Color(1f, 0.78f, 0.42f), 2.6f);
            owned.Add(lampGlow);
            var lanterns = new List<Transform>();
            var lights = new List<Light>();

            BuildFountain(root, prism, owned, motion, lights);
            BuildColumns(root, prism, lampGlow, lanterns, lights);
            for (int i = 0; i < 8; i++)
            {
                // One lantern under the middle arch of every side.
                Lantern(root, centre + Bearing(i * 45f) * (ArchLampApothem * k) + Vector3.up * (ArchLampAt * k), lampGlow, lanterns);
            }
            BuildWorld(root, owned);
            var pigeons = BuildPigeons(root);

            motion.Set(lanterns, lights, lampGlow, pigeons, half * ColumnRing, owned);
            Air(root);
        }

        void BuildEdge(Transform root)
        {
            float outer = FrontApothem * k;
            // The ground: a collider only, the floor one sees is the paint layer.
            Solid(root, "Floor", centre + Vector3.down * 0.5f, new Vector3((outer + 3f) * 2f, 1f, (outer + 3f) * 2f), Quaternion.identity, false);
            for (int i = 0; i < 8; i++)
            {
                float bearing = i * 45f;
                Vector3 normal = Bearing(bearing);
                // Local +x (the models' finished face, Blender's +X) to the courtyard, length along local z.
                var facing = Quaternion.Euler(0f, bearing + 90f, 0f);
                Vector3 rimAt = centre + normal * (half + RimThick * 0.5f * k);
                ArenaKit.Box(root, "Rim", rimAt + Vector3.up * (RimArtHeight * 0.5f - 0.01f), new Vector3(RimThick * k, RimArtHeight, RimLength * k),
                    Cream, facing, collider: false, art: "PaintTileRim");
                Solid(root, "RimCollider", rimAt + Vector3.up * (RimColliderHeight * 0.5f), new Vector3(RimThick * k, RimColliderHeight, RimLength * k), facing, true);
                ArenaKit.Box(root, "Arcade", centre + normal * ((FrontApothem + ArcadeDepth * 0.5f) * k) + Vector3.up * (ArcadeHeight * k * 0.5f - 0.01f),
                    new Vector3(ArcadeDepth, ArcadeHeight, ArcadeLength) * k, Cream, facing, collider: false, art: "PaintTileArcade");
                // The shell stands at the arcade's face: the chase camera stays in the courtyard rather than in a wall.
                Solid(root, "Shell", centre + normal * (outer + 1f) + Vector3.up * (ShellHeight * 0.5f),
                    new Vector3(2f, ShellHeight, (outer + 2f) * 2f * Tan225 + 0.2f), facing, false);
            }
            Solid(root, "Ceiling", centre + Vector3.up * (CeilingAt + 0.5f), new Vector3((outer + 3f) * 2f, 1f, (outer + 3f) * 2f), Quaternion.identity, true);
        }

        void BuildFountain(Transform root, Mesh prism, List<Object> owned, PaintTileMotion motion, List<Light> lights)
        {
            float width = FountainApothem * 2f * k, height = FountainHeight * k;
            ArenaKit.Box(root, "Fountain", centre + Vector3.up * (height * 0.5f - 0.01f), new Vector3(width, height, width), Marble, collider: false, art: "PaintTileFountain");
            Prism(root, "FountainCollider", centre, FountainApothem * k, height, prism);

            // The water's shimmer, a hair over the model's water, and the eight taps running into it.
            var water = ArenaKit.Fade(new Color(0.75f, 0.92f, 1f, 0.3f));
            owned.Add(water);
            var sheet = ArenaKit.Cylinder(root, "WaterShimmer", centre + Vector3.up * (WaterAt * k), 8.3f * k, 0.02f, Color.white);
            sheet.GetComponent<Renderer>().sharedMaterial = water;
            sheet.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fall = ArenaKit.Fade(new Color(0.92f, 0.98f, 1f, 0.8f));
            owned.Add(fall);
            var taps = new List<Transform>();
            float drop = (TapAt - WaterAt) * k;
            for (int i = 0; i < 8; i++)
            {
                var stream = ArenaKit.Cylinder(root, "TapStream", centre + Bearing(90f - i * 45f) * (TapRadius * k) + Vector3.up * ((WaterAt * k) + drop * 0.5f),
                    0.09f * k, drop, Color.white);
                var look = stream.GetComponent<Renderer>();
                look.sharedMaterial = fall;
                look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                taps.Add(stream.transform);
            }
            motion.SetWater(water, taps);
            lights.Add(Lamp(root, centre + Vector3.up * (2.2f * k), 18f * k));
        }

        void BuildColumns(Transform root, Mesh prism, Material glow, List<Transform> lanterns, List<Light> lights)
        {
            for (int i = 0; i < 8; i++)
            {
                float bearing = 22.5f + i * 45f;
                Vector3 at = centre + columns[i];
                Prism(root, "ColumnCollider", at, ColumnApothem * k, ColumnHeight * k, prism);
                // One iron arm points at the şadırvan, the lantern on its end.
                ArenaKit.Box(root, "Column", at + Vector3.up * (ColumnHeight * k * 0.5f - 0.01f), new Vector3(ColumnWide, ColumnHeight, ColumnWide) * k, Marble,
                    Quaternion.Euler(0f, bearing + 90f, 0f), collider: false, art: "PaintTileColumn");
                Vector3 hang = at - Bearing(bearing) * (ArmReach * k) + Vector3.up * (ArmAt * k);
                Lantern(root, hang, glow, lanterns);
                lights.Add(Lamp(root, hang + Vector3.down * (1.05f * LanternSize * k), 25f * k));

                // A string of lamps across to the next column, high over the cars.
                Vector3 next = centre + columns[(i + 1) % 8];
                Vector3 mid = (at + next) * 0.5f + Vector3.up * ((GarlandTopAt - GarlandHeight * 0.5f) * k);
                var garland = ArenaKit.Box(root, "Garland", mid, new Vector3(GarlandWidth, GarlandHeight, GarlandLength) * k, Cream,
                    Quaternion.LookRotation(next - at), collider: false, art: "PaintTileGarland");
                if (!ArenaKit.HasModel("PaintTileGarland")) garland.SetActive(false);
            }
        }

        void Lantern(Transform root, Vector3 hang, Material glow, List<Transform> lanterns)
        {
            float s = LanternSize * k;
            var pivot = new GameObject("LanternPivot").transform;
            pivot.SetParent(root, false);
            pivot.position = hang;
            var body = ArenaKit.Box(pivot, "Lantern", hang + Vector3.down * (0.8f * s), new Vector3(0.9f, 1.6f, 0.9f) * s, Cobalt, collider: false, art: "PaintTileLantern");
            if (!ArenaKit.HasModel("PaintTileLantern")) body.SetActive(false);
            var light = ArenaKit.Cylinder(pivot, "LanternGlow", hang + Vector3.down * (1.05f * s), 0.52f * s, 0.76f * s, Color.white);
            var look = light.GetComponent<Renderer>();
            look.sharedMaterial = glow;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lanterns.Add(pivot);
        }

        static Light Lamp(Transform root, Vector3 at, float range)
        {
            var lamp = new GameObject("TileLamp").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.color = LampLight;
            lamp.range = range;
            lamp.intensity = 2.6f;
            lamp.shadows = LightShadows.None;
            return lamp;
        }

        // Far props, no colliders: a dark city floor under the han, mosques round it, the low sun and the dusk's colours.
        void BuildWorld(Transform root, List<Object> owned)
        {
            ArenaKit.Box(root, "Ground", centre + Vector3.down * (GroundBelow + 0.5f), new Vector3(1800f, 1f, 1800f), Plum, collider: false);
            float width = SkylineWidth * SkylineScale, height = SkylineHeight * SkylineScale;
            foreach (float bearing in new[] { 100f, 190f, 280f, 350f })
            {
                var mosque = ArenaKit.Box(root, "Mosque", centre + Bearing(bearing) * SkylineAway + Vector3.up * (height * 0.5f - GroundBelow),
                    new Vector3(width, height, width), Plum, Quaternion.Euler(0f, bearing, 0f), collider: false, art: "PaintTileSkyline");
                if (!ArenaKit.HasModel("PaintTileSkyline")) mosque.SetActive(false);
            }

            // The sun's disc where the light comes from.
            var sunDisc = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(sunDisc.GetComponent<Collider>());
            sunDisc.name = "DuskSun";
            sunDisc.transform.SetParent(root, false);
            sunDisc.transform.position = centre - Quaternion.Euler(SunAngles) * Vector3.forward * 620f;
            sunDisc.transform.localScale = Vector3.one * 56f;
            var sunMaterial = ArenaKit.Glow(new Color(1f, 0.62f, 0.32f), 2.2f);
            owned.Add(sunMaterial);
            var sunLook = sunDisc.GetComponent<Renderer>();
            sunLook.sharedMaterial = sunMaterial;
            sunLook.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // The sky's own gradient, a tube round everything, fading out into the clear colour at the top.
            var tube = new GameObject("DuskSky");
            tube.transform.SetParent(root, false);
            tube.transform.position = centre;
            var mesh = SkyTube(700f, -100f, 420f);
            owned.Add(mesh);
            tube.AddComponent<MeshFilter>().sharedMesh = mesh;
            var gradient = SkyGradient();
            owned.Add(gradient);
            var skyMaterial = ArenaKit.Fade(Color.white);
            skyMaterial.SetTexture("_BaseMap", gradient);
            owned.Add(skyMaterial);
            var tubeLook = tube.AddComponent<MeshRenderer>();
            tubeLook.sharedMaterial = skyMaterial;
            tubeLook.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tubeLook.receiveShadows = false;
        }

        List<Transform> BuildPigeons(Transform root)
        {
            var birds = new List<Transform>();
            if (!ArenaKit.HasModel("PaintTilePigeon")) return birds;
            for (int i = 0; i < 7; i++)
                birds.Add(ArenaKit.Box(root, "Pigeon", centre + Vector3.up * 20f, new Vector3(1.1f, 0.17f, 0.5f) * 2.4f, Lead, collider: false, art: "PaintTilePigeon").transform);
            return birds;
        }

        void Air(Transform root)
        {
            var at = new GameObject("Atmosphere");
            at.transform.SetParent(root, false);
            at.transform.position = centre;
            var air = at.AddComponent<DriftAtmosphere>();
            // Dusk: a low orange sun, violet shade, rose haze; the ambient kept up so the paint still reads.
            air.Configure(SunAngles, new Color(1f, 0.62f, 0.38f), 1.15f, new Color(0.5f, 0.36f, 0.44f), 0.0011f, new Color(0.2f, 0.19f, 0.38f),
                new Color(0.42f, 0.42f, 0.72f), new Color(0.85f, 0.56f, 0.5f), new Color(0.28f, 0.22f, 0.34f), 1.05f);
            air.Within(600f).ClearToSky();
        }

        // ================= Pieces =================

        // A collider nobody sees; passThrough: the chase camera does not pull in for it.
        static void Solid(Transform root, string name, Vector3 at, Vector3 size, Quaternion rotation, bool passThrough)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(at, rotation);
            go.AddComponent<BoxCollider>().size = size;
            if (passThrough) go.AddComponent<CameraPassThrough>();
        }

        // An upright octagon collider on the floor; the Cylinder primitive's capsule would be a ball on anything this wide.
        static void Prism(Transform root, string name, Vector3 at, float apothem, float height, Mesh prism)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.transform.localScale = new Vector3(apothem / Cos225, height, apothem / Cos225);
            var shape = go.AddComponent<MeshCollider>();
            shape.convex = true;
            shape.sharedMesh = prism;
        }

        // Radius 1 at the corners, y 0 to 1, the corners at 22.5 + 45 i degrees: flats on the axes and the diagonals.
        static Mesh OctagonPrism()
        {
            var vertices = new Vector3[16];
            var triangles = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                vertices[i] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i + 8] = vertices[i] + Vector3.up;
                int j = (i + 1) % 8;
                triangles.AddRange(new[] { i, i + 8, j + 8, i, j + 8, j });
            }
            for (int i = 1; i < 7; i++)
            {
                triangles.AddRange(new[] { 8, 8 + i + 1, 8 + i });
                triangles.AddRange(new[] { 0, i, i + 1 });
            }
            var mesh = new Mesh { name = "PaintTilePrism", vertices = vertices };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // The paint layer: an octagon whose UVs are the paint grid's own, so the cells land where CellAt says.
        Mesh OctagonFloor(float apothem)
        {
            var vertices = new Vector3[9];
            var uvs = new Vector2[9];
            var normals = new Vector3[9];
            var triangles = new int[24];
            float radius = apothem / Cos225;
            for (int i = 0; i < 9; i++)
            {
                Vector3 p = Vector3.zero;
                if (i < 8)
                {
                    float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                    p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                }
                vertices[i] = p;
                uvs[i] = new Vector2((p.x + half) / (half * 2f), (p.z + half) / (half * 2f));
                normals[i] = Vector3.up;
            }
            for (int i = 0; i < 8; i++)
            {
                // Clockwise seen from above.
                triangles[i * 3] = 8;
                triangles[i * 3 + 1] = (i + 1) % 8;
                triangles[i * 3 + 2] = i;
            }
            var mesh = new Mesh { name = "PaintTileFloor" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // Seen from inside only.
        static Mesh SkyTube(float radius, float bottom, float top)
        {
            const int Sides = 24;
            var vertices = new Vector3[(Sides + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[Sides * 6];
            for (int i = 0; i <= Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                Vector3 p = new(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                vertices[i * 2] = p + Vector3.up * bottom;
                vertices[i * 2 + 1] = p + Vector3.up * top;
                uvs[i * 2] = new Vector2(i / (float)Sides, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)Sides, 1f);
            }
            for (int i = 0; i < Sides; i++)
            {
                int t = i * 6, v = i * 2;
                // Wound to face the axis.
                triangles[t] = v;
                triangles[t + 1] = v + 2;
                triangles[t + 2] = v + 1;
                triangles[t + 3] = v + 1;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "PaintTileSky" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D SkyGradient()
        {
            const int Height = 64;
            var texture = new Texture2D(1, Height, TextureFormat.RGBA32, false) { name = "PaintTileSkyGradient", wrapMode = TextureWrapMode.Clamp };
            var low = new Color(0.98f, 0.55f, 0.28f, 1f);
            var rose = new Color(0.78f, 0.4f, 0.42f, 1f);
            var mauve = new Color(0.42f, 0.28f, 0.46f, 0.85f);
            var high = new Color(0.2f, 0.19f, 0.38f, 0f);
            for (int y = 0; y < Height; y++)
            {
                float v = y / (Height - 1f);
                Color c = v < 0.22f ? low : v < 0.34f ? Color.Lerp(low, rose, (v - 0.22f) / 0.12f)
                    : v < 0.5f ? Color.Lerp(rose, mauve, (v - 0.34f) / 0.16f) : Color.Lerp(mauve, high, Mathf.Clamp01((v - 0.5f) / 0.3f));
                texture.SetPixel(0, y, c);
            }
            texture.Apply(false);
            return texture;
        }
    }
}
