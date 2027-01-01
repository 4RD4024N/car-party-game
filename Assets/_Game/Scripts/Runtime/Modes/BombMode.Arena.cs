using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The bomb's arenas (nothing networked): picking one, its hazards, its bots' roads. Three come from recipes (PartyMap, ArtSource/Maps/_build/PartyBomb.py).</summary>
    public partial class BombMode
    {
        [Header("Arena (the recipe maps)")]
        [UnityEngine.Serialization.FormerlySerializedAs("center")]
        [SerializeField] Vector3 factoryCenter = new(1800f, 300f, 2400f);
        Vector3 center => Arena == MetroArena ? MetroCenter : Modelled ? FisekhaneCenter : factoryCenter;

        // the modelled arenas' half side; the code-built ones have outlines of their own (InYard)
        const float Half = 70f;

        static readonly Color Asphalt = new(0.17f, 0.17f, 0.19f);
        /// <summary>The boxes a load can be, for the crane's drop.</summary>
        public static readonly string[] ContainerKeys =
        {
            "BombContainerRed", "BombContainerBlue", "BombContainerGreen", "BombContainerOrange", "BombContainerGrey", "BombContainerYellow",
        };

        Transform arenaRoot;
        PartyMap map;
        Vector3[] dropSpots = System.Array.Empty<Vector3>();
        Pose[] starts = System.Array.Empty<Pose>(), rolls = System.Array.Empty<Pose>();
        BotNavGraph navigation;

        protected override bool BuildsMap => true;

        // the three recipe maps and the metro, then one more for each of mapScenes (modelled scenes, BombMode.Arena.Fisekhane.cs)
        static readonly string[] Recipes = { "bomb_port", "bomb_depot", "bomb_marble" };
        const int CodeArenas = 4, MetroArena = 3;
        int Arenas => CodeArenas + MapSceneCount;
        protected override int CodeMapCount => Arenas;
        public override string MapOptionKey(int option) => "map.bomb." + option;
        int Arena => Mathf.Abs(MapChoice) % Arenas;
        bool Modelled => Arena >= CodeArenas;
        protected override bool BuildsOverSceneFor(int choice) => Mathf.Abs(choice) % Arenas >= CodeArenas;
        protected override int SceneIndexFor(int choice) => Mathf.Max(0, Mathf.Abs(choice) % Arenas - CodeArenas);
        int lastArena = -1;
        [Tooltip("Always this arena (0 port, 1 depot, 2 marble quarry, 3 metro, 4+ the modelled scenes in mapScenes order: 4 Fişekhane), to try one out; -1: another each time.")]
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
            if (Arena == MetroArena)
            {
                BuildMetro();
                return;
            }
            arenaRoot = ArenaKit.Root("BombArena");
            map = PartyMap.Load(Recipes[Arena], arenaRoot, center);
            if (!map) return;
            starts = map.Points("start").ToArray();
            rolls = map.Points("roll").ToArray();
            dropSpots = map.Points("drop").Select(p => p.position).ToArray();
        }

        protected override void ClearMap()
        {
            if (arenaRoot) Destroy(arenaRoot.gameObject);
            arenaRoot = null;
            map = null;
            dropSpots = System.Array.Empty<Vector3>();
            starts = rolls = System.Array.Empty<Pose>();
            navigation = null;
            metroRig = null;
        }

        /// <summary>Below this a car has left the arena and is out.</summary>
        float FallY => MapShown ? center.y - 8f : fallHeight;

        Vector3 At(float x, float z, float y = 0f) => center + new Vector3(x, y, z);

        public override Pose GetSpawnPose(int slot)
        {
            if (Arena == MetroArena) return MetroSpawnPose(slot);
            if (starts.Length > 0) return starts[Mathf.Abs(slot) % starts.Length];
            int i = Mathf.Abs(slot);
            int ring = i / 12;
            float angle = (i % 12) * 30f + ring * 15f;
            float radius = 26f + ring * 8f;
            Vector3 offset = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * radius;
            Vector3 along = Quaternion.Euler(0f, angle + 90f, 0f) * Vector3.forward;
            return new Pose(center + offset + Vector3.up * 0.6f, Quaternion.LookRotation(along));
        }

        // every 20-30 s a container drops on an open spot (3 s warning, red ring) and stays as a wall until the next;
        // whoever is under it when it lands is thrown
        readonly HazardClock crane = new(new Vector2(20f, 30f));
        // the depot's express, and the blocks that come down the quarry
        readonly HazardClock express = new(new Vector2(14f, 24f)), boulders = new(new Vector2(10f, 18f));
        const float BoulderSize = 3.2f, BoulderSpeed = 13f;
        const float DropWarn = 3f, DropFall = 0.9f, DropRadius = 6.5f;
        int lastSpot = -1;
        double landsAt = double.MaxValue;
        Vector3 landsOn;

        void StartHazards()
        {
            crane.Reset(first: 15f);
            shells.Reset(first: 12f);
            boulders.Reset(first: 12f);
            express.Reset(first: 14f);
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
            if (SumoStage.Here)
            {
                if (express.Due) express.Start(SumoStage.Here.Next(1f));
                return;
            }
            if (rolls.Length > 1)
            {
                if (!boulders.Due) return;
                int way = Random.Range(0, rolls.Length / 2) * 2, back = Random.Range(0, 2);
                Vector3 from = rolls[way + back].position, to = rolls[way + 1 - back].position;
                boulders.Start(new ArenaHazard
                {
                    Kind = ArenaHazard.Boulder, Warn = 2.5f, Duration = Vector3.Distance(from, to) / BoulderSpeed, A = from, B = to, Size = BoulderSize,
                });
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
            if (!crane.Due || dropSpots.Length < 2) return;
            int spot = Random.Range(0, dropSpots.Length - 1);
            if (spot >= lastSpot && lastSpot >= 0) spot++;
            lastSpot = Mathf.Min(spot, dropSpots.Length - 1);
            Vector3 at = dropSpots[lastSpot];
            var hazard = crane.Start(new ArenaHazard
            {
                Kind = ArenaHazard.Drop, Warn = DropWarn, Duration = DropFall, B = at, Size = DropRadius,
                Yaw = Random.Range(0, 2) * 90f + Random.Range(-12f, 12f),
            });
            landsAt = hazard.StartsAt + hazard.Duration;
            landsOn = at;
        }

        public override BotNavGraph Navigation
        {
            get
            {
                if (navigation != null || !arenaRoot) return navigation;
                Physics.SyncTransforms();
                if (Arena == MetroArena) return navigation = MetroNavigation();
                if (Modelled) return navigation = ModelledNavigation();
                return navigation = new BotNavGraph(map ? map.Points("nav").Select(p => p.position) : new[] { center + Vector3.up * 0.5f }, 15f);
            }
        }
    }
}
