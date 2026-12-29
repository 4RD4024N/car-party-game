using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The bomb's code-built arenas (nothing networked): picking one, its hazards, its bots' roads, and the things they share</summary>
    public partial class BombMode
    {
        [Header("Arena (the bomb factory)")]
        [UnityEngine.Serialization.FormerlySerializedAs("center")]
        [SerializeField] Vector3 factoryCenter = new(1800f, 300f, 2400f);
        Vector3 center => Arena == MetroArena ? MetroCenter : Modelled ? FisekhaneCenter : factoryCenter;

        // the modelled arenas' half side; the code-built ones have outlines of their own (InYard)
        const float Half = 70f;

        static readonly Color Asphalt = new(0.17f, 0.17f, 0.19f);
        static readonly Color Concrete = new(0.56f, 0.55f, 0.52f);
        static readonly Color DarkConcrete = new(0.36f, 0.36f, 0.35f);
        static readonly Color Hazard = new(1f, 0.78f, 0.08f);
        static readonly Color HazardDark = new(0.1f, 0.1f, 0.1f);
        static readonly Color Line = new(0.9f, 0.9f, 0.86f);
        static readonly Color Steel = new(0.42f, 0.45f, 0.5f);
        static readonly Color Roof = new(0.26f, 0.3f, 0.36f);
        // #D9731A: clean paint the surface table (Art/Surfaces/surfaces.json) knows as painted metal, so racks still ring like metal
        static readonly Color SafetyOrange = new(0.85f, 0.45f, 0.1f);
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

        /// <summary>Below this a car has left the arena and is out.</summary>
        float FallY => MapShown ? center.y - 8f : fallHeight;

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == MetroArena) return MetroSpawnPose(slot);
            if (Arena == ScrapyardArena) return ScrapSpawnPose(slot);
            int i = Mathf.Abs(slot);
            int ring = i / 12;
            float angle = (i % 12) * 30f + ring * 15f;
            float radius = 26f + ring * (Arena == QuarryArena ? -4.5f : 8f);
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            Vector3 along = Quaternion.Euler(0f, angle + 90f, 0f) * Vector3.forward;
            return new Pose(center + offset + Vector3.up * 0.6f, Quaternion.LookRotation(along));
        }

        void GiantBombStatue()
        {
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
            PartyProps.Wear(ArenaKit.Cylinder(arenaRoot, "GiantBombCap", At(0f, 0f, top + 1.5f + 6.1f), 2f, 0.8f, Steel), "BombCap");
            var fuseBase = new GameObject("GiantFuse").transform;
            fuseBase.SetParent(arenaRoot, false);
            fuseBase.position = At(0f, 0f, top + 1.5f + 6.4f);
            fuseBase.rotation = Quaternion.Euler(0f, 0f, -25f);
            var rope = ArenaKit.Cylinder(fuseBase, "Rope", fuseBase.position, 0.35f, 3f, FuseColor);
            rope.transform.localPosition = Vector3.up * 1.5f;
            PartyProps.Wear(rope, "Fuse");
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
            // no lettering: a TextMesh font draws over everything
        }

        void Ramp(Vector3 low, Vector3 high, float width, Color color, string art)
        {
            Vector3 along = high - low;
            var turn = Quaternion.LookRotation(along.normalized, Vector3.up);
            Vector3 middle = (low + high) * 0.5f - turn * Vector3.up * 0.25f;
            ArenaKit.Box(arenaRoot, "Ramp", middle, new Vector3(width, 0.5f, along.magnitude + 1f), color, turn, art: art);
        }

        public static readonly string[] ContainerKeys =
        {
            "BombContainerRed", "BombContainerBlue", "BombContainerGreen", "BombContainerOrange", "BombContainerGrey", "BombContainerYellow",
        };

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
            var chassis = ArenaKit.Box(arenaRoot, "TankerChassis", At(-7f, 47f, 0.9f), new Vector3(14f, 0.8f, 2.6f), HazardDark);
            var tank = ArenaKit.Cylinder(arenaRoot, "Tank", At(-7f, 47f, 2.9f), 3f, 13f, new Color(0.8f, 0.8f, 0.82f), collider: true);
            tank.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            // plain shapes stay for the colliders, out of sight
            var tanker = ArenaKit.Model(arenaRoot, "BombTanker");
            if (tanker)
            {
                tanker.transform.position = At(-7f, 47f, 2.2f);
                chassis.GetComponent<Renderer>().enabled = false;
                tank.GetComponent<Renderer>().enabled = false;
            }
            else ArenaKit.Box(arenaRoot, "TankStripe", At(-7f, 47f, 2.9f), new Vector3(13.1f, 0.6f, 3.08f), new Color(0.8f, 0.15f, 0.1f), collider: false);
            Barrels(-20f, 41f, 5);
            Barrels(7f, 53f, 5);
            Barrels(5f, 41f, 3);
        }

        // its foot is among the halls to the south, the jib reaches in over the ring road
        void Crane()
        {
            var crane = ArenaKit.Place(arenaRoot, "BombCrane", At(10f, -69f, 11.6f), Quaternion.Euler(0f, 90f, 0f));
            if (!crane) return;
            PartyProps.Hang(ArenaKit.Box(arenaRoot, "Cable", At(10f, -56.5f, 18f), new Vector3(0.14f, 8f, 0.14f), HazardDark, collider: false));
            ArenaKit.Box(arenaRoot, "HungLoad", At(10f, -56.5f, 12.7f), new Vector3(2.45f, 2.6f, 12.2f), ContainerColors[1],
                Quaternion.Euler(0f, 90f, 0f), collider: false, art: ContainerKeys[1]);
        }

        // every 20-30 s a container drops on an open spot (3 s warning, red ring) and stays as a wall until the next;
        // whoever is under it when it lands is thrown
        readonly HazardClock crane = new(new Vector2(20f, 30f));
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
            float yaw = Arena == FactoryArena && local.magnitude >= 58f ? Mathf.Atan2(local.x, local.y) * Mathf.Rad2Deg + 90f : Random.Range(0, 4) * 90f;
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
                return navigation = new BotNavGraph(Arena == ScrapyardArena ? ScrapyardNav() : Arena == QuarryArena ? QuarryNav() : FactoryNav(), 30f);
            }
        }
    }
}
