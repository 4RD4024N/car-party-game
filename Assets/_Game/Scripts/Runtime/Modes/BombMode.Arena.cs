using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The bomb's factory arena, built in code on every machine (nothing networked): a walled yard 140 m across in the sky
    /// with a raised plaza and giant bomb in the middle, four avenues (tanker, crane and slalom, bridge, kickers), container
    /// yards and two open sheds in the corners. Bots follow a road graph (<see cref="Navigation"/>).
    /// </summary>
    public partial class BombMode
    {
        [Header("Arena (the bomb factory)")]
        [UnityEngine.Serialization.FormerlySerializedAs("center")]
        [SerializeField] Vector3 factoryCenter = new(1800f, 300f, 2400f);
        Vector3 center => Arena == MetroArena ? MetroCenter : Modelled ? FisekhaneCenter : factoryCenter;

        const float Half = 70f;
        const float PlazaHalf = 12f, PlazaHeight = 1.2f;

        static readonly Color Asphalt = new(0.17f, 0.17f, 0.19f);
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

        // the four built in code, then one more for each of mapScenes (modelled scenes, BombMode.Arena.Fisekhane.cs)
        const int CodeArenas = 4;
        const int FactoryArena = 0, ScrapyardArena = 1, QuarryArena = 2, MetroArena = 3;
        int Arenas => CodeArenas + MapSceneCount;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.bomb." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        /// <summary>This round's arena is a modelled scene (one of mapScenes) rather than one built in code.</summary>
        bool Modelled => Arena >= CodeArenas;
        protected override bool BuildsOverSceneFor(int choice) => Mathf.Abs(choice) % Arenas >= CodeArenas;
        protected override int SceneIndexFor(int choice) => Mathf.Max(0, Mathf.Abs(choice) % Arenas - CodeArenas);
        int lastArena = -1;
        [Tooltip("Always this arena (0 factory, 1 scrapyard, 2 quarry, 3 metro, 4+ the modelled scenes in mapScenes order: 4 Fişekhane), to try one out; -1: another each time.")]
        [SerializeField] int onlyArena = -1;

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
            if (Modelled)
            {
                BuildModelled();
                return;
            }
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
            marks.Build(arenaRoot);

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
                var along = turn * Quaternion.Euler(0f, 90f, 0f);
                // two sides run through the corners, the others stop at their inner faces: no shared faces
                float length = side % 2 == 0 ? Half * 2f + 3f : Half * 2f;
                ArenaKit.Box(arenaRoot, "Wall", middle + Vector3.up * 1.6f, new Vector3(1.5f, 3.2f, length), DarkConcrete, along, art: "BombWall");
                if (!ArenaKit.HasModel("BombWall"))
                    ArenaKit.Box(arenaRoot, "WallCap", middle + Vector3.up * 3.3f, new Vector3(1.7f, 0.2f, length), Hazard, along, collider: false);
                // an unseen guard on top takes the west wall to 4.5 m so no boosted jump clears it
                if (side == 3)
                {
                    var guard = ArenaKit.Box(arenaRoot, "WallGuard", middle + Vector3.up * 3.85f, new Vector3(1.5f, 1.3f, length), DarkConcrete, along);
                    guard.GetComponent<Renderer>().enabled = false;
                }
                float yaw = side * 90f + 90f;
                for (float s = -Half + 1f; s < Half; s += 2f)
                {
                    Vector3 sideways = turn * Vector3.right * s;
                    marks.Add(((int)((s + Half) / 2f)) % 2 == 0 ? Hazard : HazardDark,
                        // two sides' bands sit 0.5 cm higher so one shows where they cross at a corner
                        center + outward * (Half - 1f) + sideways + Vector3.up * (side % 2 == 0 ? 0.02f : 0.025f), 1.6f, 2f, yaw);
                }
            }
        }

        void Plaza(FlatMarks marks)
        {
            ArenaKit.Box(arenaRoot, "Plaza", At(0f, 0f, PlazaHeight * 0.5f), new Vector3(PlazaHalf * 2f, PlazaHeight, PlazaHalf * 2f), Concrete,
                art: "BombPlaza");
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 out1 = turn * Vector3.forward;
                Ramp(center + out1 * (PlazaHalf + 8.5f), center + out1 * PlazaHalf + Vector3.up * PlazaHeight, 8f, DarkConcrete, "BombRamp");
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
            // no lettering: a TextMesh font draws over everything, walls and cars included
        }

        void Ramp(Vector3 low, Vector3 high, float width, Color color, string art)
        {
            Vector3 along = high - low;
            var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
            Vector3 middle = (low + high) * 0.5f - turn * Vector3.up * 0.25f;
            ArenaKit.Box(arenaRoot, "Ramp", middle, new Vector3(width, 0.5f, along.magnitude + 1f), color, turn, art: art);
        }

        void Markings(FlatMarks marks)
        {
            const float lane = 65f;
            for (float s = -lane; s < lane; s += 6f)
            {
                marks.Add(Line, At(s + 1.5f, lane, 0.02f), 3f, 0.3f);
                marks.Add(Line, At(s + 1.5f, -lane, 0.02f), 3f, 0.3f);
                marks.Add(Line, At(lane, s + 1.5f, 0.02f), 0.3f, 3f);
                marks.Add(Line, At(-lane, s + 1.5f, 0.02f), 0.3f, 3f);
            }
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
            for (float r = 34f; r < 60f; r += 5f)
            {
                marks.Add(Line, At(0f, r, 0.02f), 0.3f, 2.5f);
                marks.Add(Line, At(0f, -r, 0.02f), 0.3f, 2.5f);
                marks.Add(Line, At(r, 0f, 0.02f), 2.5f, 0.3f);
                marks.Add(Line, At(-r, 0f, 0.02f), 2.5f, 0.3f);
            }
        }

        void ContainerYard(float side)
        {
            var random = new System.Random(side > 0f ? 31 : 47);
            float[] rows = { 38f, 46f, 54f };
            float[] spots = { 39.5f, 55.5f };
            bool[,] present = { { true, true }, { true, false }, { true, true } };
            bool[,] stacked = { { false, true }, { false, false }, { true, false } };
            for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < spots.Length; c++)
            {
                if (!present[r, c]) continue;
                float x = side > 0f ? spots[c] : -rows[r];
                float z = side > 0f ? rows[r] : -spots[c];
                bool alongX = side > 0f;
                Container(x, z, alongX, 0, random);
                if (stacked[r, c]) Container(x, z, alongX, 1, random);
            }
            float px = side * 33f, pz = side * 33f;
            ArenaKit.Box(arenaRoot, "Pallet", At(px, pz, 0.6f), new Vector3(2.2f, 1.2f, 2.2f), new Color(0.6f, 0.44f, 0.25f), art: "BombPallet");
        }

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
            var dark = color * 0.7f;
            dark.a = 1f;
            for (int k = -2; k <= 2; k++)
            {
                Vector3 along = turn * Vector3.forward * (k * 2.4f);
                ArenaKit.Box(arenaRoot, "Rib", At(x, z, y) + along, new Vector3(2.55f, 2.4f, 0.18f), dark, turn, collider: false);
            }
            ArenaKit.Box(arenaRoot, "Doors", At(x, z, y) + turn * Vector3.forward * 6.12f, new Vector3(2.3f, 2.4f, 0.06f), dark, turn, collider: false);
        }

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
                ArenaKit.Box(arenaRoot, "Pillar", At(x + px, z + pz, height * 0.5f + 0.1f), new Vector3(0.8f, height + 0.2f, 0.8f), Steel, art: "BombShedPillar");
            foreach (float d in new[] { -1f, 1f })
            {
                float zWall = z + sz * halfZ, xWall = x + sx * halfX;
                ArenaKit.LongBox(arenaRoot, "ShedWall", At(x + d * (halfX * 0.5f + 2f), zWall, height * 0.5f), new Vector3(halfX - 4f, height, 0.6f),
                    DarkConcrete, "BombShedWall");
                ArenaKit.LongBox(arenaRoot, "ShedWall", At(xWall, z + d * (halfZ * 0.5f + 2f), height * 0.5f), new Vector3(0.6f, height, halfZ - 4f),
                    DarkConcrete, "BombShedWall");
            }
        }

        void Barrels(float x, float z, int count)
        {
            for (int k = 0; k < count; k++)
            {
                float a = k * 2.4f;
                bool red = k % 2 == 0;
                ArenaKit.Cylinder(arenaRoot, "Barrel", At(x + Mathf.Cos(a) * 1.4f, z + Mathf.Sin(a) * 1.4f, 0.8f), 1.1f, 1.6f,
                    red ? new Color(0.75f, 0.15f, 0.1f) : Hazard, collider: true, art: red ? "BombBarrelRed" : "BombBarrelYellow");
            }
        }

        void FuelDepot()
        {
            var chassis = ArenaKit.Box(arenaRoot, "TankerChassis", At(0f, 48f, 0.9f), new Vector3(14f, 0.8f, 2.6f), HazardDark);
            var tank = ArenaKit.Cylinder(arenaRoot, "Tank", At(0f, 48f, 2.9f), 3f, 13f, new Color(0.8f, 0.8f, 0.82f), collider: true);
            tank.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            // plain shapes stay for the colliders, out of sight
            var tanker = ArenaKit.Model(arenaRoot, "BombTanker");
            if (tanker)
            {
                tanker.transform.position = At(0f, 48f, 2.2f);
                chassis.GetComponent<Renderer>().enabled = false;
                tank.GetComponent<Renderer>().enabled = false;
            }
            else ArenaKit.Box(arenaRoot, "TankStripe", At(0f, 48f, 2.9f), new Vector3(13.1f, 0.6f, 3.08f), new Color(0.8f, 0.15f, 0.1f), collider: false);
            Barrels(-14f, 42f, 5);
            Barrels(15f, 56f, 5);
            Barrels(20f, 38f, 3);
        }

        void Crane()
        {
            bool striped = !ArenaKit.HasModel("BombJersey");
            foreach (var (x, z, yaw) in new[] { (-16f, -38f, 30f), (0f, -40f, -30f), (16f, -38f, 30f), (-8f, -50f, -30f), (8f, -50f, 30f) })
            {
                var turn = Quaternion.Euler(0f, yaw + 90f, 0f);
                ArenaKit.Box(arenaRoot, "Barrier", At(x, z, 0.5f), new Vector3(0.8f, 1f, 6f), Concrete, turn, art: "BombJersey");
                if (striped)
                    ArenaKit.Box(arenaRoot, "BarrierStripe", At(x, z, 0.75f), new Vector3(0.82f, 0.2f, 6.02f), new Color(0.8f, 0.15f, 0.1f), turn, collider: false);
            }
            // tower at x 24, jib 25 m out over the slalom (to x -1) and 9 m back; 23.2 m to the jib top
            const float height = 22f, tower = 24f;
            var craneBase = ArenaKit.Box(arenaRoot, "CraneBase", At(tower, -58f, 0.5f), new Vector3(4f, 1f, 4f), DarkConcrete);
            var craneTower = ArenaKit.Box(arenaRoot, "CraneTower", At(tower, -58f, height * 0.5f), new Vector3(1.8f, height, 1.8f), Hazard);
            var crane = ArenaKit.Model(arenaRoot, "BombCrane");
            if (crane)
            {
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
            ArenaKit.Box(arenaRoot, "Cable", At(4f, -58f, height - 4f), new Vector3(0.08f, 8f, 0.08f), HazardDark, collider: false);
            ArenaKit.Box(arenaRoot, "HungLoad", At(4f, -58f, height - 9.3f), new Vector3(2.45f, 2.6f, 12.2f), ContainerColors[1],
                Quaternion.Euler(0f, 90f, 0f), collider: false, art: ContainerKeys[1]);
        }

        void Bridge()
        {
            const float x = 48f, deck = 4.2f, halfDeck = 10f, width = 9f;
            ArenaKit.Box(arenaRoot, "BridgeDeck", At(x, 0f, deck - 0.25f), new Vector3(width, 0.5f, halfDeck * 2f), Concrete, art: "BombBridgeDeck");
            // slightly narrower than the deck so their sides are not in its faces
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
            if (!ArenaKit.HasModel("BombBridgeDeck"))
                foreach (float s in new[] { -1f, 1f })
                    ArenaKit.Box(arenaRoot, "BridgeEdge", At(x, s * (halfDeck - 0.05f), deck - 0.25f), new Vector3(width, 0.5f, 0.12f), Hazard, collider: false);
        }

        void Kickers()
        {
            Ramp(At(-48f, -24f), At(-48f, -15f, 1.6f), 6f, Hazard, "BombKicker");
            Ramp(At(-40f, 24f), At(-40f, 15f, 1.6f), 6f, Hazard, "BombKicker");
            for (int k = 0; k < 4; k++)
                ArenaKit.Cylinder(arenaRoot, "Tyres", At(-44f, 0f, 0.3f + k * 0.6f), 2.2f, 0.6f, HazardDark, collider: true, art: "BombTyre");
        }

        void Floodlights()
        {
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var foot = At(sx * 67.5f, sz * 67.5f);
                ArenaKit.Box(arenaRoot, "LightMast", foot + Vector3.up * 8f, new Vector3(0.7f, 16f, 0.7f), Steel, art: "BombLightMast");
                var face = Quaternion.LookRotation(new Vector3(-sx, 0f, -sz));
                var head = ArenaKit.Box(arenaRoot, "LightHead", foot + Vector3.up * 16.5f, new Vector3(4f, 1.6f, 0.6f), new Color(1f, 0.95f, 0.75f), face,
                    collider: false, art: "BombLightHead");
                foreach (var r in head.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // every 20-30 s a container drops on an open spot (3 s warning, red ring) and stays as a wall until the next
        // drop; whoever is under it when it lands is thrown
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
            shells.Reset(first: 12f);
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
            if (Modelled)
            {
                TickModelledHazards(net);
                return;
            }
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
                foreach (var p in alive)
                {
                    if (!p || !p.IsInWorld) continue;
                    Vector3 off = Blasts.HullPoint(p, landsOn) - landsOn;
                    off.y = 0f;
                    if (off.magnitude < DropRadius - 1f) Blasts.Strike(p, landsOn, 9f, 6f, 0.4f);
                }
            }
            if (!crane.Due) return;
            var spots = Arena == ScrapyardArena ? ScrapDropSpots : DropSpots;
            int spot = Random.Range(0, spots.Length - 1);
            if (spot >= lastSpot && lastSpot >= 0) spot++;
            lastSpot = Mathf.Min(spot, spots.Length - 1);
            var local = spots[lastSpot];
            Vector3 at = At(local.x, local.y);
            // on the outside lane it lands along the lane, elsewhere any way round
            float yaw = Mathf.Abs(local.x) >= 60f ? 0f : Mathf.Abs(local.y) >= 60f ? 90f : Random.Range(0, 4) * 90f;
            var hazard = crane.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Drop, Warn = DropWarn, Duration = DropFall, B = at, Size = DropRadius,
                Yaw = yaw + Random.Range(-15f, 15f),
            });
            landsAt = hazard.StartsAt + hazard.Duration;
            landsOn = at;
        }

        void AnimateStatue()
        {
            if (!statueSpark) return;
            float flicker = Mathf.PerlinNoise(Time.time * 14f, 0.7f);
            statueSpark.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.4f, flicker);
            if (statueGlow) statueGlow.intensity = Mathf.Lerp(2f, 6f, flicker);
        }

        public override BotNavGraph Navigation
        {
            get
            {
                if (navigation != null || !arenaRoot) return navigation;
                Physics.SyncTransforms();
                if (Arena == MetroArena) return navigation = MetroNavigation();
                if (Modelled) return navigation = ModelledNavigation();
                if (Arena != FactoryArena) return navigation = new BotNavGraph(Arena == ScrapyardArena ? ScrapyardNav() : QuarryNav());
                var points = new List<Vector3>();
                for (int k = 0; k < 8; k++)
                {
                    Vector3 p = Quaternion.Euler(0f, k * 45f + 22.5f, 0f) * Vector3.forward * 26f;
                    points.Add(At(p.x, p.z, 0.5f));
                }
                foreach (var (x, z) in new[]
                         {
                             (65f, 65f), (65f, -65f), (-65f, 65f), (-65f, -65f), (65f, 0f), (-65f, 0f), (0f, 65f), (0f, -65f),
                             (65f, 30f), (65f, -30f), (-65f, 30f), (-65f, -30f), (30f, 65f), (-30f, 65f), (30f, -65f), (-30f, -65f),
                             (0f, 36f), (-18f, 47f), (18f, 47f), (0f, 59f), (0f, -32f), (-24f, -44f), (24f, -44f), (0f, -58f),
                             (48f, 0f), (37f, 18f), (59f, 18f), (37f, -18f), (59f, -18f), (-36f, 0f), (-56f, 0f), (-54f, 18f), (-34f, -18f),
                             (36f, 42f), (58f, 42f), (36f, 50f), (58f, 50f), (47.5f, 46f),
                             (-42f, -36f), (-42f, -58f), (-50f, -36f), (-50f, -58f), (-46f, -47.5f),
                             (-46f, 38f), (-46f, 52f), (-36f, 46f), (-59f, 46f), (-46f, 58f),
                             (46f, -36f), (38f, -46f), (46f, -46f), (59f, -46f), (46f, -58f),
                         })
                    points.Add(At(x, z, 0.5f));
                return navigation = new BotNavGraph(points);
            }
        }
    }
}
