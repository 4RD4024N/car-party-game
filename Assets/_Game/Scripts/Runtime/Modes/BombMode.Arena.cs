using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's arena, built in code on every machine alike (nothing of it networked, no loose props): the bomb
    /// factory, a walled yard 140 m across in the sky. A raised plaza in the middle with a giant bomb on it and a ramp up
    /// each side; four avenues out from it - a fuel tanker and barrels to the north, a crane and a slalom of concrete
    /// barriers to the south, a bridge to the east (over it, or under it across), two kickers to the west; in the
    /// corners between them a container yard each side (lanes to weave through, some stacked two high) and two open
    /// sheds (a depot with racks, a factory with its conveyor lines); a lane round the outside, along the walls. Bots
    /// find their way round it on a road graph (<see cref="Navigation"/>).
    /// </summary>
    public partial class BombMode
    {
        [Header("Arena (the bomb factory)")]
        [UnityEngine.Serialization.FormerlySerializedAs("center")]
        [SerializeField] Vector3 factoryCenter = new(1800f, 300f, 2400f);
        // The metro stands at its own spot (BombMode.Arena.Metro.cs); the yards share the factory's.
        Vector3 center => Arena == MetroArena ? MetroCenter : factoryCenter;

        const float Half = 70f;            // the walls' inside, from the middle
        const float PlazaHalf = 12f, PlazaHeight = 1.2f;

        // ART_BIBLE §3: graphite asphalt (never near-black), yellow only where the game asks to be read.
        static readonly Color Asphalt = new Color32(0x55, 0x55, 0x5E, 0xFF); // the worn-asphalt surface (Art/Surfaces/surfaces.json)
        static readonly Color Concrete = new(0.56f, 0.55f, 0.52f);
        static readonly Color DarkConcrete = new(0.36f, 0.36f, 0.35f);
        static readonly Color Hazard = new(1f, 0.78f, 0.08f);
        static readonly Color HazardDark = new(0.1f, 0.1f, 0.1f);
        static readonly Color Line = new(0.9f, 0.9f, 0.86f);
        static readonly Color Steel = new(0.42f, 0.45f, 0.5f);
        static readonly Color Roof = new(0.26f, 0.3f, 0.36f);
        static readonly Color Rust = new(0.55f, 0.24f, 0.14f);
        static readonly Color[] ContainerColors =
        {
            new(0.62f, 0.18f, 0.14f), new(0.14f, 0.34f, 0.6f), new(0.2f, 0.45f, 0.26f), new(0.85f, 0.45f, 0.1f),
            new(0.5f, 0.52f, 0.55f), new(0.75f, 0.7f, 0.2f),
        };

        Transform arenaRoot;
        Transform statueSpark;
        Light statueGlow;
        BotNavGraph navigation;

        protected override bool BuildsMap => true;

        // The arenas: the factory, the scrapyard, the quarry, the metro - this round's from the map choice (every machine alike).
        const int Arenas = 4;
        const int FactoryArena = 0, ScrapyardArena = 1, QuarryArena = 2, MetroArena = 3;
        static readonly string[] ArenaNames = { "Bomba Fabrikası", "Hurdalık", "Taş Ocağı", "Metro İstasyonu" };
        protected override int CodeMapCount => Arenas;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        string ArenaName => ArenaNames[Arena];
        int lastArena = -1;
        [Tooltip("Always this arena (0 factory, 1 scrapyard, 2 quarry, 3 metro), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

        /// <summary>Host, before a round: another arena than last time.</summary>
        public override int PickMapChoice()
        {
            if (onlyArena >= 0) return onlyArena % Arenas;
            int pick = Random.Range(0, lastArena >= 0 ? Arenas - 1 : Arenas);
            if (lastArena >= 0 && pick >= lastArena) pick++;
            lastArena = pick;
            return pick;
        }

        protected override void BuildMap()
        {
            switch (Arena)
            {
                case ScrapyardArena: BuildScrapyard(); break;
                case QuarryArena: BuildQuarry(); break;
                case MetroArena: BuildMetro(); break;
                default: BuildFactory(); break;
            }
        }

        protected override void ClearMap()
        {
            if (arenaRoot) Destroy(arenaRoot.gameObject);
            arenaRoot = null;
            statueSpark = null;
            statueGlow = null;
            navigation = null;
            metroRig = null;
        }

        /// <summary>Below this a car has left the arena (over a wall, say) and is out.</summary>
        float FallY => MapShown ? center.y - 8f : fallHeight;

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        // Two rings round the plaza, twelve a ring, each car facing along it (no one starts nose to nose with the bomb).
        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == MetroArena) return MetroSpawnPose(slot);
            int i = Mathf.Abs(slot);
            int ring = i / 12;
            float angle = (i % 12) * 30f + ring * 15f;
            float radius = 26f + ring * 8f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            Vector3 along = Quaternion.Euler(0f, angle + 90f, 0f) * Vector3.forward;
            return new Pose(center + offset + Vector3.up * 0.6f, Quaternion.LookRotation(along));
        }

        // ================= Building it (every machine) =================

        void BuildFactory()
        {
            arenaRoot = ArenaKit.Root("BombFactory");
            var marks = new FlatMarks();

            ArenaKit.Box(arenaRoot, "Floor", At(0f, 0f, -0.5f), new Vector3(Half * 2f + 4f, 1f, Half * 2f + 4f), Asphalt, art: "BombFloor");
            OuterWalls(marks);
            Plaza(marks);
            Markings(marks);
            ContainerYard(1f);
            ContainerYard(-1f);
            Depot();
            Factory();
            FuelDepot();
            Crane();
            Bridge();
            Kickers();
            Floodlights();
            FactoryBackdrop();
            marks.Build(arenaRoot);
            // The shared daylight (docs/MapRevision/ART_BIBLE.md §1), leaning a hair to the brick and rust round it.
            var air = new GameObject("Atmosphere").transform;
            air.SetParent(arenaRoot, false);
            air.position = center;
            air.gameObject.AddComponent<CarParty.Fx.DriftAtmosphere>().Within(600f)
                .UsePreset(CarParty.Fx.MapLookPreset.Day, new CarParty.Fx.MapLookTweak { Tint = new Color(0.86f, 0.62f, 0.45f), TintAmount = 0.05f });

            foreach (var r in arenaRoot.GetComponentsInChildren<Renderer>())
                if (r.bounds.size.y < 0.2f) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OuterWalls(FlatMarks marks)
        {
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 outward = turn * Vector3.forward;
                Vector3 middle = center + outward * (Half + 0.75f);
                // Built along its own Z (the wall model's length), turned a quarter to run along the side.
                var along = turn * Quaternion.Euler(0f, 90f, 0f);
                // Two sides run through the corners, the other two stop at their inner faces: no shared faces there.
                float length = side % 2 == 0 ? Half * 2f + 3f : Half * 2f;
                ArenaKit.Box(arenaRoot, "Wall", middle + Vector3.up * 1.6f, new Vector3(1.5f, 3.2f, length), DarkConcrete, along, art: "BombWall");
                if (!ArenaKit.HasModel("BombWall"))
                    ArenaKit.Box(arenaRoot, "WallCap", middle + Vector3.up * 3.3f, new Vector3(1.7f, 0.2f, length), Hazard, along, collider: false);
                // West, by the kickers: an unseen guard on top takes the wall to 4.5 m, so no boosted jump clears it.
                if (side == 3)
                {
                    var guard = ArenaKit.Box(arenaRoot, "WallGuard", middle + Vector3.up * 3.85f, new Vector3(1.5f, 1.3f, length), DarkConcrete, along);
                    guard.GetComponent<Renderer>().enabled = false;
                }
                // An edge line along the foot of the wall (the wall is no hazard: no yellow here). Two sides stop short
                // of the corners, so no two lines lie in one another.
                float yaw = side * 90f + 90f;
                float run = side % 2 == 0 ? Half * 2f - 2f : Half * 2f - 3.2f;
                marks.Add(Line, center + outward * (Half - 1.2f) + Vector3.up * 0.02f, 0.3f, run, yaw);
            }
        }

        // The plaza in the middle: raised, a ramp up each side, the giant bomb on a pedestal.
        void Plaza(FlatMarks marks)
        {
            ArenaKit.Box(arenaRoot, "Plaza", At(0f, 0f, PlazaHeight * 0.5f), new Vector3(PlazaHalf * 2f, PlazaHeight, PlazaHalf * 2f), Concrete,
                art: "BombPlaza");
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 out1 = turn * Vector3.forward;
                Ramp(center + out1 * (PlazaHalf + 8.5f), center + out1 * PlazaHalf + Vector3.up * PlazaHeight, 8f, DarkConcrete, "BombRamp");
                // Yellow edges where the plaza drops, either side of the ramp.
                Vector3 right = turn * Vector3.right;
                foreach (float s in new[] { -1f, 1f })
                    marks.Add(Hazard, center + out1 * (PlazaHalf - 0.3f) + right * s * 8f + Vector3.up * (PlazaHeight + 0.02f), 0.5f, 8f, side * 90f + 90f);
            }

            float top = PlazaHeight;
            ArenaKit.Box(arenaRoot, "Pedestal", At(0f, 0f, top + 0.75f), new Vector3(6f, 1.5f, 6f), DarkConcrete, art: "BombPedestal");
            if (!ArenaKit.HasModel("BombPedestal"))
                ArenaKit.Box(arenaRoot, "PedestalBand", At(0f, 0f, top + 1.4f), new Vector3(6.2f, 0.25f, 6.2f), Hazard, collider: false);
            var bomb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bomb.name = "GiantBomb";
            bomb.transform.SetParent(arenaRoot, false);
            bomb.transform.position = At(0f, 0f, top + 1.5f + 3f);
            bomb.transform.localScale = Vector3.one * 6f;
            bomb.GetComponent<Renderer>().sharedMaterial = ArenaKit.Lit(BombBlack);
            ArenaKit.Dress(bomb, "BombGiant");
            ArenaKit.Cylinder(arenaRoot, "GiantBombCap", At(0f, 0f, top + 1.5f + 6.1f), 2f, 0.8f, Steel);
            var fuseBase = new GameObject("GiantFuse").transform;
            fuseBase.SetParent(arenaRoot, false);
            fuseBase.position = At(0f, 0f, top + 1.5f + 6.4f);
            fuseBase.rotation = Quaternion.Euler(0f, 0f, -25f);
            var rope = ArenaKit.Cylinder(fuseBase, "Rope", fuseBase.position, 0.35f, 3f, FuseColor).transform;
            rope.localPosition = Vector3.up * 1.5f;
            var spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "GiantSpark";
            Destroy(spark.GetComponent<Collider>());
            spark.transform.SetParent(fuseBase, false);
            spark.transform.localPosition = Vector3.up * 3.1f;
            spark.GetComponent<Renderer>().sharedMaterial = ArenaKit.Glow(SparkColor, 3f);
            statueSpark = spark.transform;
            statueGlow = spark.AddComponent<Light>();
            statueGlow.type = LightType.Point;
            statueGlow.color = SparkColor;
            statueGlow.range = 14f;
            statueGlow.shadows = LightShadows.None;
            if (CarParty.Fx.FxEmitters.Fuse(spark.transform, 4f)) spark.GetComponent<Renderer>().enabled = false;
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
            {
                var facing = Quaternion.Euler(0f, yaw, 0f);
                ArenaKit.Label(arenaRoot, "BombaSign", At(0f, 0f, top + 0.8f) - facing * Vector3.forward * 3.05f, facing, "BOMBA", 0.45f, Line);
            }
        }

        // A slab from low (on the ground) to high (its top edge there), the box's top along the line between.
        void Ramp(Vector3 low, Vector3 high, float width, Color color, string art)
        {
            Vector3 along = high - low;
            var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
            Vector3 middle = (low + high) * 0.5f - turn * Vector3.up * 0.25f;
            ArenaKit.Box(arenaRoot, "Ramp", middle, new Vector3(width, 0.5f, along.magnitude + 1f), color, turn, art: art);
        }

        void Markings(FlatMarks marks)
        {
            // The lane round the outside: a dashed middle line.
            const float lane = 65f;
            for (float s = -lane; s < lane; s += 6f)
            {
                marks.Add(Line, At(s + 1.5f, lane, 0.02f), 3f, 0.3f);
                marks.Add(Line, At(s + 1.5f, -lane, 0.02f), 3f, 0.3f);
                marks.Add(Line, At(lane, s + 1.5f, 0.02f), 0.3f, 3f);
                marks.Add(Line, At(-lane, s + 1.5f, 0.02f), 0.3f, 3f);
            }
            // Two rings of dashes round the plaza: the start rings.
            foreach (var (radius, color) in new[] { (22f, Hazard), (30f, Line) })
            {
                int dashes = Mathf.RoundToInt(radius * 2f * Mathf.PI / 4f);
                for (int k = 0; k < dashes; k++)
                {
                    float a = k * 360f / dashes;
                    Vector3 p = Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
                    marks.Add(color, center + p + Vector3.up * 0.02f, 0.35f, 2f, a + 90f);
                }
            }
            // The avenues: a dashed line out along each from the rings to the outside lane.
            for (float r = 34f; r < 60f; r += 5f)
            {
                marks.Add(Line, At(0f, r, 0.02f), 0.3f, 2.5f);
                marks.Add(Line, At(0f, -r, 0.02f), 0.3f, 2.5f);
                marks.Add(Line, At(r, 0f, 0.02f), 2.5f, 0.3f);
                marks.Add(Line, At(-r, 0f, 0.02f), 2.5f, 0.3f);
            }
        }

        // ---------- The corners ----------

        // Rows of containers with lanes between and gaps through, some two high: NE (side 1) and SW (side -1).
        void ContainerYard(float side)
        {
            var random = new System.Random(side > 0f ? 31 : 47);
            float[] rows = { 38f, 46f, 54f };
            float[] spots = { 39.5f, 55.5f };
            // Which of the six are there and stacked: a full row, a row with a gap, a row stacked.
            bool[,] present = { { true, true }, { true, false }, { true, true } };
            bool[,] stacked = { { false, true }, { false, false }, { true, false } };
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < spots.Length; c++)
            {
                if (!present[r, c]) continue;
                // NE: rows across z, the containers along x; SW: the same turned a quarter.
                float x = side > 0f ? spots[c] : -rows[r];
                float z = side > 0f ? rows[r] : -spots[c];
                bool alongX = side > 0f;
                Container(x, z, alongX, 0, random);
                if (stacked[r, c]) Container(x, z, alongX, 1, random);
            }
            // A forklift's pallets of crates at the yard's mouth (fixed: no props here).
            float px = side * 33f, pz = side * 33f;
            ArenaKit.Box(arenaRoot, "Pallet", At(px, pz, 0.6f), new Vector3(2.2f, 1.2f, 2.2f), new Color(0.6f, 0.44f, 0.25f), art: "BombPallet");
        }

        /// <summary>The container models, one a colour (as <see cref="ContainerColors"/>), doors at their +Z end.</summary>
        public static readonly string[] ContainerKeys =
        {
            "BombContainerRed", "BombContainerBlue", "BombContainerGreen", "BombContainerOrange", "BombContainerGrey", "BombContainerYellow",
        };

        void Container(float x, float z, bool alongX, int level, System.Random random)
        {
            int pick = random.Next(ContainerColors.Length);
            var color = ContainerColors[pick];
            var turn = alongX ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity;
            float y = 1.3f + level * 2.62f;
            ArenaKit.Box(arenaRoot, "Container", At(x, z, y), new Vector3(2.45f, 2.6f, 12.2f), color, turn, art: ContainerKeys[pick]);
            if (ArenaKit.HasModel(ContainerKeys[pick])) return;
            // Ribs down its sides and the doors' frame at one end: darker strips just proud of the box.
            var dark = color * 0.7f;
            dark.a = 1f;
            for (int k = -2; k <= 2; k++)
            {
                Vector3 along = turn * Vector3.forward * (k * 2.4f);
                ArenaKit.Box(arenaRoot, "Rib", At(x, z, y) + along, new Vector3(2.55f, 2.4f, 0.18f), dark, turn, collider: false);
            }
            ArenaKit.Box(arenaRoot, "Doors", At(x, z, y) + turn * Vector3.forward * 6.12f, new Vector3(2.3f, 2.4f, 0.06f), dark, turn, collider: false);
        }

        // An open shed on pillars (NW): its back walls along the outside lane with a door each, racks inside.
        void Depot()
        {
            Shed(-46f, 46f, "DEPO");
            foreach (float x in new[] { -51f, -41f })
            {
                ArenaKit.Box(arenaRoot, "Rack", At(x, 44f, 1.75f), new Vector3(1.6f, 3.5f, 12f), Rust, art: "BombRack");
                if (ArenaKit.HasModel("BombRack")) continue;
                for (int k = 0; k < 3; k++)
                    ArenaKit.Box(arenaRoot, "Boxes", At(x, 40f + k * 4f, 3.9f), new Vector3(1.4f, 0.8f, 2.6f), new Color(0.62f, 0.48f, 0.3f), collider: false);
            }
            Barrels(-34f, 56f, 4);
        }

        // The factory (SE): the same shed, conveyor lines across it with gaps to drive through, a boiler in a corner.
        void Factory()
        {
            Shed(46f, -46f, "FABRİKA");
            bool modelled = ArenaKit.HasModel("BombConveyor");
            foreach (float z in new[] { -41f, -51f })
            {
                ArenaKit.LongBox(arenaRoot, "Conveyor", At(42f, z, 0.5f), new Vector3(8f, 1f, 1.8f), Steel, "BombConveyor");
                if (!modelled) ArenaKit.Box(arenaRoot, "Belt", At(42f, z, 1.03f), new Vector3(8f, 0.06f, 1.5f), HazardDark, collider: false);
            }
            ArenaKit.LongBox(arenaRoot, "Conveyor", At(52f, -46f, 0.5f), new Vector3(6f, 1f, 1.8f), Steel, "BombConveyor");
            ArenaKit.Cylinder(arenaRoot, "Boiler", At(55f, -55f, 3f), 4f, 6f, Rust, collider: true, art: "BombBoiler");
            ArenaKit.Cylinder(arenaRoot, "Chimney", At(55f, -55f, 9f), 1f, 6f, DarkConcrete, art: "BombChimney");
        }

        // 26 x 24 m under a roof 7 m up, on six pillars; the two sides along the outside lane walled, a door in each.
        void Shed(float x, float z, string name)
        {
            float sx = Mathf.Sign(x), sz = Mathf.Sign(z);
            const float halfX = 13f, halfZ = 12f, height = 7f;
            ArenaKit.Box(arenaRoot, "ShedRoof", At(x, z, height + 0.2f), new Vector3(halfX * 2f + 1f, 0.4f, halfZ * 2f + 1f), Roof,
                collider: false, art: "BombShedRoof");
            foreach (float px in new[] { -halfX, 0f, halfX })
            foreach (float pz in new[] { -halfZ, halfZ })
                ArenaKit.Box(arenaRoot, "Pillar", At(x + px, z + pz, height * 0.5f + 0.1f), new Vector3(0.8f, height + 0.2f, 0.8f), Steel, art: "BombShedPillar"); // into the roof, not level with the walls' tops
            // The outer walls: along x at the far z, along z at the far x, each with an 8 m door in the middle.
            foreach (float d in new[] { -1f, 1f })
            {
                float zWall = z + sz * halfZ, xWall = x + sx * halfX;
                ArenaKit.LongBox(arenaRoot, "ShedWall", At(x + d * (halfX * 0.5f + 2f), zWall, height * 0.5f), new Vector3(halfX - 4f, height, 0.6f),
                    DarkConcrete, "BombShedWall");
                ArenaKit.LongBox(arenaRoot, "ShedWall", At(xWall, z + d * (halfZ * 0.5f + 2f), height * 0.5f), new Vector3(0.6f, height, halfZ - 4f),
                    DarkConcrete, "BombShedWall");
            }
            // Its name on the roof's edge, read from the plaza.
            Vector3 sign = At(x - sx * halfX * 0.6f, z - sz * (halfZ + 0.6f), height - 1f);
            ArenaKit.Label(arenaRoot, "ShedSign", sign, ArenaKit.Flat(new Vector3(0f, 0f, sz)), name, 0.6f, Line);
        }

        void Barrels(float x, float z, int count)
        {
            for (int k = 0; k < count; k++)
            {
                float a = k * 2.4f;
                bool red = k % 2 == 0;
                ArenaKit.Cylinder(arenaRoot, "Barrel", At(x + Mathf.Cos(a) * 1.4f, z + Mathf.Sin(a) * 1.4f, 0.8f), 1.1f, 1.6f,
                    red ? new Color(0.75f, 0.15f, 0.1f) : new Color(0.16f, 0.37f, 0.66f), collider: true, art: red ? "BombBarrelRed" : "BombBarrelYellow");
            }
        }

        // ---------- The avenues ----------

        // North: a fuel tanker parked across the avenue's middle, barrels at its ends.
        void FuelDepot()
        {
            var chassis = ArenaKit.Box(arenaRoot, "TankerChassis", At(0f, 48f, 0.9f), new Vector3(14f, 0.8f, 2.6f), HazardDark);
            var tank = ArenaKit.Cylinder(arenaRoot, "Tank", At(0f, 48f, 2.9f), 3f, 13f, new Color(0.8f, 0.8f, 0.82f), collider: true);
            tank.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            // The whole tanker as one model at its own size (14 x 3.1 x 4.4, its middle 2.2 m up); the plain shapes
            // stay for their colliders, out of sight.
            var tanker = ArenaKit.Model(arenaRoot, "BombTanker");
            if (tanker)
            {
                tanker.transform.position = At(0f, 48f, 2.2f);
                chassis.GetComponent<Renderer>().enabled = false;
                tank.GetComponent<Renderer>().enabled = false;
            }
            else ArenaKit.Box(arenaRoot, "TankStripe", At(0f, 48f, 2.9f), new Vector3(13.1f, 0.6f, 3.08f), new Color(0.8f, 0.15f, 0.1f), collider: false);
            ArenaKit.Label(arenaRoot, "TankSign", At(0f, 46.4f, 3.1f), Quaternion.identity, "YANICI", 0.5f, Color.white);
            Barrels(-14f, 42f, 5);
            Barrels(15f, 56f, 5);
            Barrels(20f, 38f, 3);
        }

        // South: concrete barriers in a slalom, and a tower crane standing over it.
        void Crane()
        {
            bool striped = !ArenaKit.HasModel("BombJersey");
            foreach (var (x, z, yaw) in new[] { (-16f, -38f, 30f), (0f, -40f, -30f), (16f, -38f, 30f), (-8f, -50f, -30f), (8f, -50f, 30f) })
            {
                // Along its own Z, the barrier model's length.
                var turn = Quaternion.Euler(0f, yaw + 90f, 0f);
                ArenaKit.Box(arenaRoot, "Barrier", At(x, z, 0.5f), new Vector3(0.8f, 1f, 6f), Concrete, turn, art: "BombJersey");
                if (striped)
                    ArenaKit.Box(arenaRoot, "BarrierStripe", At(x, z, 0.75f), new Vector3(0.82f, 0.2f, 6.02f), new Color(0.8f, 0.15f, 0.1f), turn, collider: false);
            }
            // The tower crane: tower at x 24, its jib reaching 25 m out over the slalom (to x -1) and 9 m back to the
            // counterweight; 23.2 m to the top of the jib.
            const float height = 22f, tower = 24f;
            var craneBase = ArenaKit.Box(arenaRoot, "CraneBase", At(tower, -58f, 0.5f), new Vector3(4f, 1f, 4f), DarkConcrete);
            var craneTower = ArenaKit.Box(arenaRoot, "CraneTower", At(tower, -58f, height * 0.5f), new Vector3(1.8f, height, 1.8f), Hazard);
            var crane = ArenaKit.Model(arenaRoot, "BombCrane");
            if (crane)
            {
                // Its model's middle: 8 m from the tower toward the jib's end, half its height up.
                crane.transform.position = At(tower - 8f, -58f, 11.6f);
                craneBase.GetComponent<Renderer>().enabled = false;
                craneTower.GetComponent<Renderer>().enabled = false;
            }
            else
            {
                ArenaKit.Box(arenaRoot, "CraneJib", At(tower - 8f, -58f, height + 0.6f), new Vector3(34f, 1.2f, 1.2f), Hazard, collider: false);
                ArenaKit.Box(arenaRoot, "CraneWeight", At(tower + 7.5f, -58f, height - 0.4f), new Vector3(3f, 2f, 2f), DarkConcrete, collider: false);
                ArenaKit.Box(arenaRoot, "CraneCab", At(tower + 1.6f, -58f, height - 1.2f), new Vector3(1.6f, 1.6f, 1.6f), Steel, collider: false);
            }
            // A load hangs over the slalom: a container on a cable, high enough to drive under.
            ArenaKit.Box(arenaRoot, "Cable", At(4f, -58f, height - 4f), new Vector3(0.08f, 8f, 0.08f), HazardDark, collider: false);
            ArenaKit.Box(arenaRoot, "HungLoad", At(4f, -58f, height - 9.3f), new Vector3(2.45f, 2.6f, 12.2f), ContainerColors[1],
                Quaternion.Euler(0f, 90f, 0f), collider: false, art: ContainerKeys[1]);
        }

        // East: a bridge along the avenue - up a ramp, over, down the other; under it the way across stays open.
        void Bridge()
        {
            const float x = 48f, deck = 4.2f, halfDeck = 10f, width = 9f;
            ArenaKit.Box(arenaRoot, "BridgeDeck", At(x, 0f, deck - 0.25f), new Vector3(width, 0.5f, halfDeck * 2f), Concrete, art: "BombBridgeDeck");
            // A few centimetres narrower than the deck: their sides not in the deck's.
            Ramp(At(x, 26f), At(x, halfDeck, deck), width - 0.06f, DarkConcrete, "BombRamp");
            Ramp(At(x, -26f), At(x, -halfDeck, deck), width - 0.06f, DarkConcrete, "BombRamp");
            foreach (float px in new[] { -width * 0.5f + 0.5f, width * 0.5f - 0.5f })
            {
                foreach (float pz in new[] { -halfDeck + 0.6f, halfDeck - 0.6f })
                    ArenaKit.Box(arenaRoot, "BridgePillar", At(x + px, pz, (deck - 0.5f) * 0.5f), new Vector3(0.9f, deck - 0.5f, 0.9f), Steel,
                        art: "BombBridgePillar");
                ArenaKit.Box(arenaRoot, "BridgeRail", At(x + px * 1.02f, 0f, deck + 0.45f), new Vector3(0.25f, 0.9f, halfDeck * 2f), Hazard,
                    art: "BombBridgeRail");
            }
            // The clearance under it, marked on the deck's face (the deck model has its own).
            if (!ArenaKit.HasModel("BombBridgeDeck"))
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(arenaRoot, "BridgeEdge", At(x, s * (halfDeck - 0.05f), deck - 0.25f), new Vector3(width, 0.5f, 0.12f), Hazard, collider: false);
        }

        // West: two kickers, one each way, and a tyre stack between to aim past.
        void Kickers()
        {
            Ramp(At(-48f, -24f), At(-48f, -15f, 1.6f), 6f, Hazard, "BombKicker");
            Ramp(At(-40f, 24f), At(-40f, 15f, 1.6f), 6f, Hazard, "BombKicker");
            for (int k = 0; k < 4; k++)
                ArenaKit.Cylinder(arenaRoot, "Tyres", At(-44f, 0f, 0.3f + k * 0.6f), 2.2f, 0.6f, HazardDark, collider: true, art: "BombTyre");
        }

        // The world round the yard (ART_BIBLE §7.8, no void): an industrial estate 40 m below - ground, sheds, tanks,
        // two striped chimneys as the far landmark - looks only, no colliders, no shadows, softened by the fog.
        void FactoryBackdrop()
        {
            const float drop = 40f;
            var backdrop = new GameObject("Backdrop").transform;
            backdrop.SetParent(arenaRoot, false);
            Vector3 Low(float x, float z, float y) => center + new Vector3(x, y - drop, z);
            var ground = new Color(0.52f, 0.53f, 0.48f);
            var concrete = new Color(0.66f, 0.64f, 0.6f);
            var brick = new Color(0.56f, 0.34f, 0.26f);
            var steelBlue = new Color(0.43f, 0.5f, 0.57f);
            var roof = new Color(0.33f, 0.37f, 0.42f);
            ArenaKit.Box(backdrop, "Ground", Low(0f, 0f, -0.5f), new Vector3(1800f, 1f, 1800f), ground, collider: false);
            // Roads out from under the yard.
            foreach (float yaw in new[] { 0f, 90f })
                ArenaKit.Box(backdrop, "Road", Low(0f, 0f, 0.02f), new Vector3(16f, 0.04f, 1800f), Asphalt, Quaternion.Euler(0f, yaw, 0f), collider: false);

            // Halls in clusters round the yard, a few of them tall enough to show over its walls.
            var random = new System.Random(1907);
            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            for (int cluster = 0; cluster < 9; cluster++)
            {
                float angle = cluster * 40f + R(-12f, 12f);
                float radius = R(115f, 230f);
                Vector3 hub = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
                int halls = random.Next(2, 5);
                for (int h = 0; h < halls; h++)
                {
                    float x = hub.x + R(-35f, 35f), z = hub.z + R(-35f, 35f);
                    float w = R(24f, 48f), d = R(18f, 36f), height = R(52f, 88f);
                    var face = Quaternion.Euler(0f, angle + (h % 2 == 0 ? 0f : 90f) + R(-6f, 6f), 0f);
                    var color = (cluster + h) % 3 == 0 ? brick : (cluster + h) % 3 == 1 ? concrete : steelBlue;
                    ArenaKit.Box(backdrop, "Hall", Low(x, z, height * 0.5f), new Vector3(w, height, d), color, face, collider: false);
                    // A saw-tooth roof read as two darker ridges.
                    for (int k = -1; k <= 1; k += 2)
                        ArenaKit.Box(backdrop, "Ridge", Low(x, z, height + 1.6f) + face * Vector3.right * (k * w * 0.22f),
                            new Vector3(w * 0.4f, 3.2f, d * 0.98f), roof, face * Quaternion.Euler(0f, 0f, k * 8f), collider: false);
                }
                // Now and then a pair of round tanks by the halls.
                if (cluster % 3 == 1)
                    for (int t = 0; t < 2; t++)
                        ArenaKit.Cylinder(backdrop, "Tank", Low(hub.x + 40f + t * 18f, hub.z - 20f, 30f), 15f, 60f, concrete);
            }
            // The landmark: two tall chimneys, red and chalk bands, standing off one corner.
            foreach (var (x, z, h) in new[] { (-170f, 150f, 125f), (-148f, 178f, 110f) })
            {
                const int bands = 6;
                for (int b = 0; b < bands; b++)
                {
                    float y0 = h * b / bands, y1 = h * (b + 1) / bands;
                    ArenaKit.Cylinder(backdrop, "Chimney", Low(x, z, (y0 + y1) * 0.5f), 7f - b * 0.5f, y1 - y0,
                        b % 2 == 0 ? brick : new Color(0.94f, 0.91f, 0.85f));
                }
            }
            foreach (var r in backdrop.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // A light tower in each corner of the outside lane (looks only: the sky lights the arena).
        void Floodlights()
        {
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var foot = At(sx * 67.5f, sz * 67.5f);
                ArenaKit.Box(arenaRoot, "LightMast", foot + Vector3.up * 8f, new Vector3(0.7f, 16f, 0.7f), Steel, art: "BombLightMast");
                // Its lamps (the model's +Z front) facing the middle.
                var face = Quaternion.LookRotation(new Vector3(-sx, 0f, -sz));
                var head = ArenaKit.Box(arenaRoot, "LightHead", foot + Vector3.up * 16.5f, new Vector3(4f, 1.6f, 0.6f), new Color(1f, 0.95f, 0.75f), face,
                    collider: false, art: "BombLightHead");
                foreach (var r in head.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ================= The crane's drops (host) =================

        // Every 20-30 s the crane drops a container on an open spot - three seconds' warning, a red ring where - and
        // there it stays, a new wall to dodge round, until the next drop takes its place. Under it when it lands: thrown.
        readonly HazardClock crane = new(new Vector2(20f, 30f));
        static readonly Vector2[] DropSpots =
        {
            new(0f, 26f), new(18f, 18f), new(26f, 0f), new(18f, -18f), new(0f, -26f), new(-18f, -18f), new(-26f, 0f), new(-18f, 18f),
            new(0f, 38f), new(-20f, 36f), new(0f, -34f), new(-24f, -30f), new(36f, 24f), new(-34f, 6f), new(-34f, -16f),
            new(30f, 65f), new(-30f, 65f), new(30f, -65f), new(-30f, -65f), new(65f, 32f), new(-65f, 30f), new(65f, -30f), new(-65f, -30f),
        };
        const float DropWarn = 3f, DropFall = 0.9f, DropRadius = 6.5f;
        int lastSpot = -1;
        double landsAt = double.MaxValue;
        Vector3 landsOn;

        void StartHazards()
        {
            crane.Reset(first: 15f);
            boulders.Reset(first: 12f);
            StartMetroHazards();
        }

        void StopHazards()
        {
            HazardClock.Stop();
            landsAt = double.MaxValue;
        }

        void TickHazards()
        {
            var net = PartyModeNet.Instance;
            if (!net || !MapShown) return;
            // The trains use the hazard slot the crane's drops would.
            if (Arena == MetroArena)
            {
                TickMetroHazards();
                return;
            }
            if (Arena == QuarryArena)
            {
                TickQuarryHazards();
                return;
            }
            if (net.ServerNow >= landsAt)
            {
                landsAt = double.MaxValue;
                // Whoever is under it is thrown clear, from where it hit them.
                foreach (var p in alive)
                {
                    if (!p || !p.IsInWorld) continue;
                    // Any part of its body under the container (a long car's nose too).
                    Vector3 off = Blasts.HullPoint(p, landsOn) - landsOn;
                    off.y = 0f;
                    if (off.magnitude < DropRadius - 1f) Blasts.Strike(p, landsOn, 9f, 6f, 0.4f);
                }
            }
            if (!crane.Due) return;
            var spots = Arena == ScrapyardArena ? ScrapDropSpots : DropSpots;
            int spot = Random.Range(0, spots.Length - 1);
            if (spot >= lastSpot && lastSpot >= 0) spot++; // never twice on the same spot
            lastSpot = Mathf.Min(spot, spots.Length - 1);
            var local = spots[lastSpot];
            Vector3 at = At(local.x, local.y);
            // On the outside lane it lands along the lane (a block in it, not a wall across into the yard); elsewhere
            // any way round.
            float yaw = Mathf.Abs(local.x) >= 60f ? 0f : Mathf.Abs(local.y) >= 60f ? 90f : Random.Range(0, 4) * 90f;
            var hazard = crane.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Drop, Warn = DropWarn, Duration = DropFall, B = at, Size = DropRadius,
                Yaw = yaw + Random.Range(-15f, 15f),
            });
            landsAt = hazard.StartsAt + hazard.Duration;
            landsOn = at;
        }

        // The giant bomb's spark, every machine.
        void AnimateStatue()
        {
            if (!statueSpark) return;
            float flicker = Mathf.PerlinNoise(Time.time * 14f, 0.7f);
            statueSpark.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.4f, flicker);
            if (statueGlow) statueGlow.intensity = Mathf.Lerp(2f, 6f, flicker);
        }

        // ================= Bots: the roads round it =================

        // Points on the open ground: round the plaza, along the outside lane, the avenues, the container lanes, in and
        // out of the sheds, beside and under the bridge. Built once the arena stands.
        public override BotNavGraph Navigation
        {
            get
            {
                if (navigation != null || !arenaRoot) return navigation;
                Physics.SyncTransforms();
                if (Arena == MetroArena) return navigation = MetroNavigation();
                if (Arena != FactoryArena) return navigation = new BotNavGraph(Arena == ScrapyardArena ? ScrapyardNav() : QuarryNav());
                var points = new List<Vector3>();
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward * 26f;
                    points.Add(At(p.x, p.z, 0.5f));
                }
                foreach (var (x, z) in new[]
                         {
                             // The outside lane.
                             (65f, 65f), (65f, -65f), (-65f, 65f), (-65f, -65f), (65f, 0f), (-65f, 0f), (0f, 65f), (0f, -65f),
                             (65f, 30f), (65f, -30f), (-65f, 30f), (-65f, -30f), (30f, 65f), (-30f, 65f), (30f, -65f), (-30f, -65f),
                             // The avenues.
                             (0f, 36f), (-18f, 47f), (18f, 47f), (0f, 59f), (0f, -32f), (-24f, -44f), (24f, -44f), (0f, -58f),
                             (48f, 0f), (37f, 18f), (59f, 18f), (37f, -18f), (59f, -18f), (-36f, 0f), (-56f, 0f), (-54f, 18f), (-34f, -18f),
                             // The container yards' lanes.
                             (36f, 42f), (58f, 42f), (36f, 50f), (58f, 50f), (47.5f, 46f),
                             (-42f, -36f), (-42f, -58f), (-50f, -36f), (-50f, -58f), (-46f, -47.5f),
                             // The sheds, inside and at their doors.
                             (-46f, 38f), (-46f, 52f), (-36f, 46f), (-59f, 46f), (-46f, 58f),
                             (46f, -36f), (38f, -46f), (46f, -46f), (59f, -46f), (46f, -58f),
                         })
                    points.Add(At(x, z, 0.5f));
                return navigation = new BotNavGraph(points);
            }
        }
    }
}
