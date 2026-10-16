using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Get out of the labyrinth. A new maze every round, in fog, seen from a fixed-height top-down camera that hangs
    /// lower than the walls: you see your own corridor and nothing over the walls, even hugging one.
    /// Fair by construction: the maze is eight sealed regions meeting in the middle, every one the same randomly
    /// grown maze turned and mirrored (the eight symmetries of a square), each with its own start beside the centre
    /// and its own exit on the outside (eight exits). Every player gets a region of their own, so nobody can follow
    /// anyone, and every way out is exactly as long. First out scores; the round ends when all are out or time is up.
    /// The host picks the seed (<see cref="PartyModeNet.MazeSeed"/>); every machine grows the same maze from it.
    /// </summary>
    public class LabyrinthMode : GameMode
    {
        [Header("Maze")]
        [SerializeField] Vector3 center = new(-500f, 300f, -600f);
        [Tooltip("Cells along a quadrant's side: the maze is twice this across.")]
        [SerializeField] int quadrantCells = 15;
        [SerializeField] float cellSize = 7f;
        [Tooltip("Taller than the camera: nobody sees over a wall.")]
        [SerializeField] float wallHeight = 14f;
        [SerializeField] float wallThickness = 1f;

        [Header("View")]
        [SerializeField] float cameraHeight = 10f;
        [SerializeField] float cameraFieldOfView = 72f;
        [SerializeField] Color fogColor = new(0.52f, 0.55f, 0.6f);
        [SerializeField] float fogStart = 6f;
        [SerializeField] float fogEnd = 24f;

        static readonly Color WallColor = new(0.32f, 0.36f, 0.3f);
        static readonly Color FloorColor = new(0.55f, 0.5f, 0.42f);
        static readonly Color ExitColor = new(0.3f, 0.95f, 0.4f);

        /// <summary>Region order for players: one in every quadrant first, then the mirrored halves.</summary>
        static readonly int[] RegionOrder = { 0, 2, 4, 6, 1, 3, 5, 7 };

        int Q => quadrantCells;
        int N => quadrantCells * 2;
        /// <summary>The maze's middle and half its width: out past that is out of the maze.</summary>
        public Vector3 Center => center;
        public float HalfSpan => quadrantCells * cellSize;

        // The template: one region's maze in quadrant-local cells (i, j), 0 <= j < i < Q.
        List<(Vector2Int a, Vector2Int b)> templatePassages;
        List<Vector2Int> templatePath; // start .. exit
        Vector2Int templateExit;
        int builtSeed;

        Transform floorRoot, wallRoot;
        readonly Dictionary<NetworkPlayer, int> regionOf = new();
        readonly List<NetworkPlayer> finished = new();
        readonly List<NetworkPlayer> racing = new();

        bool fogOn, savedFog;
        FogMode savedFogMode;
        Color savedFogColor;
        float savedFogStart, savedFogEnd, savedFogDensity;

        public override string DisplayName => "LABİRENT";
        public override string Instructions => "Sisli labirentten çık! Herkesin kendi yolu var, ilk çıkan kazanır.";
        public override bool ShowNameTags => false;
        public override bool IsRoundOver => TimeRemaining <= 0f || (roundStarted && racing.Count == 0);
        public override string Status => $"Çıkan: {finished.Count}/{finished.Count + racing.Count}   ·   {Seconds(TimeRemaining)} sn";

        bool roundStarted;

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            BuildFloor();
            if (templatePassages != null) BuildWalls();
        }

        protected override void ClearMap()
        {
            SetFog(false);
            if (floorRoot) Destroy(floorRoot.gameObject);
            if (wallRoot) Destroy(wallRoot.gameObject);
            floorRoot = wallRoot = null;
        }

        void Start()
        {
            var net = PartyModeNet.Instance;
            if (net)
            {
                net.MazeSeedChanged += Grow;
                if (net.MazeSeed != 0) Grow(net.MazeSeed);
            }
        }

        void OnDestroy()
        {
            var net = PartyModeNet.Instance;
            if (net) net.MazeSeedChanged -= Grow;
            SetFog(false);
        }

        // ================= Maze (every machine) =================

        void BuildFloor()
        {
            floorRoot = ArenaKit.Root("LabyrinthArena");
            float span = HalfSpan * 2f + cellSize * 8f;
            ArenaKit.Box(floorRoot, "Floor", center - Vector3.up * 0.5f, new Vector3(span, 1f, span), FloorColor, art: "MazeFloor");
            // A low rim far outside: out of the maze is out of the round, but nobody drops off the world meanwhile.
            float rim = span * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                ArenaKit.LongBox(floorRoot, "Rim", center + normal * rim + Vector3.up * 1.5f,
                    Abs(along * span + normal * 1f + Vector3.up * 3f), WallColor, "MazeWall");
            }
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        void Grow(int seed)
        {
            if (seed == 0 || seed == builtSeed) return;
            builtSeed = seed;
            GenerateTemplate(seed);
            if (MapShown) BuildWalls();
        }

        void GenerateTemplate(int seed)
        {
            var random = new System.Random(seed);
            bool InRegion(Vector2Int c) => c.y >= 0 && c.x > c.y && c.x < Q;
            var start = new Vector2Int(1, 0);
            var visited = new HashSet<Vector2Int> { start };
            var stack = new Stack<Vector2Int>();
            stack.Push(start);
            templatePassages = new List<(Vector2Int, Vector2Int)>();
            var links = new Dictionary<Vector2Int, List<Vector2Int>>();
            Vector2Int[] steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            while (stack.Count > 0)
            {
                var cell = stack.Peek();
                var options = steps.Select(s => cell + s).Where(n => InRegion(n) && !visited.Contains(n)).ToList();
                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }
                var next = options[random.Next(options.Count)];
                visited.Add(next);
                templatePassages.Add((cell, next));
                Link(links, cell, next);
                Link(links, next, cell);
                stack.Push(next);
            }

            // The exit: the cell on the outer side that is furthest from the start along the maze.
            var parent = new Dictionary<Vector2Int, Vector2Int>();
            var distance = new Dictionary<Vector2Int, int> { [start] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (!links.TryGetValue(cell, out var next)) continue;
                foreach (var n in next)
                {
                    if (distance.ContainsKey(n)) continue;
                    distance[n] = distance[cell] + 1;
                    parent[n] = cell;
                    queue.Enqueue(n);
                }
            }
            templateExit = Enumerable.Range(0, Q - 1).Select(j => new Vector2Int(Q - 1, j))
                .OrderByDescending(c => distance.GetValueOrDefault(c, -1)).First();
            templatePath = new List<Vector2Int>();
            for (var c = templateExit; ; c = parent[c])
            {
                templatePath.Add(c);
                if (c == start) break;
            }
            templatePath.Reverse();
        }

        static void Link(Dictionary<Vector2Int, List<Vector2Int>> links, Vector2Int a, Vector2Int b)
        {
            if (!links.TryGetValue(a, out var list)) links[a] = list = new List<Vector2Int>();
            list.Add(b);
        }

        /// <summary>A template cell (or a point in cell units, centre-relative) in region <paramref name="region"/>.</summary>
        static Vector2 MapPoint(Vector2 p, int region)
        {
            if (region % 2 == 1) p = new Vector2(p.y, p.x);
            for (int k = 0; k < region / 2; k++) p = new Vector2(-p.y, p.x);
            return p;
        }

        Vector2Int MapCell(Vector2Int c, int region)
        {
            Vector2 p = MapPoint(new Vector2(c.x + 0.5f, c.y + 0.5f), region);
            return new Vector2Int(Mathf.FloorToInt(p.x + Q), Mathf.FloorToInt(p.y + Q));
        }

        Vector3 CellWorld(Vector2Int g) =>
            center + new Vector3((g.x - Q + 0.5f) * cellSize, 0f, (g.y - Q + 0.5f) * cellSize);

        void BuildWalls()
        {
            if (wallRoot) Destroy(wallRoot.gameObject);
            wallRoot = ArenaKit.Root("LabyrinthWalls");

            // Open edges of the whole grid: east[x, z] between (x,z) and (x+1,z); north[x, z] between (x,z) and (x,z+1).
            var east = new bool[N + 1, N];
            var north = new bool[N, N + 1];
            void Open(Vector2Int a, Vector2Int b)
            {
                if (a.x != b.x) east[Mathf.Min(a.x, b.x) + 1, a.y] = true;
                else north[a.x, Mathf.Min(a.y, b.y) + 1] = true;
            }
            for (int region = 0; region < 8; region++)
            {
                foreach (var (a, b) in templatePassages) Open(MapCell(a, region), MapCell(b, region));
                // The way out: through the outer wall beside the exit cell.
                var exit = MapCell(templateExit, region);
                Vector2 outward = MapPoint(Vector2.right, region);
                if (Mathf.Abs(outward.x) > 0.5f) east[outward.x > 0f ? exit.x + 1 : exit.x, exit.y] = true;
                else north[exit.x, outward.y > 0f ? exit.y + 1 : exit.y] = true;
                var mark = CellWorld(exit) + new Vector3(outward.x, 0f, outward.y) * (cellSize * 0.5f);
                // The mark's arrow (its +Z) points out of the maze.
                ArenaKit.Box(wallRoot, "ExitMark", mark + Vector3.up * 0.03f, new Vector3(cellSize * 0.9f, 0.06f, cellSize * 0.9f), ExitColor,
                    Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.y)), collider: false, art: "MazeExit");
            }

            // Walls on every closed edge, in long runs (each grown by half a thickness at both ends: no gaps at corners).
            for (int x = 0; x <= N; x++)
                Runs(z => !east[x, z], N, (from, to) => Wall(new Vector3((x - Q) * cellSize, 0f, ((from + to) * 0.5f - Q) * cellSize),
                    new Vector3(wallThickness, wallHeight, (to - from) * cellSize + wallThickness)));
            for (int z = 0; z <= N; z++)
                Runs(x => !north[x, z], N, (from, to) => Wall(new Vector3(((from + to) * 0.5f - Q) * cellSize, 0f, (z - Q) * cellSize),
                    new Vector3((to - from) * cellSize + wallThickness, wallHeight, wallThickness)));

            // The diagonals between the regions are solid.
            for (int region = 0; region < 8; region += 2)
                for (int i = 0; i < Q; i++)
                {
                    var g = MapCell(new Vector2Int(i, i), region);
                    ArenaKit.Box(wallRoot, "Block", CellWorld(g) + Vector3.up * wallHeight * 0.5f,
                        new Vector3(cellSize, wallHeight, cellSize), WallColor, art: "MazeBlock");
                }
        }

        static void Runs(System.Func<int, bool> closed, int count, System.Action<int, int> run)
        {
            int start = -1;
            for (int i = 0; i <= count; i++)
            {
                bool wall = i < count && closed(i);
                if (wall && start < 0) start = i;
                else if (!wall && start >= 0)
                {
                    run(start, i);
                    start = -1;
                }
            }
        }

        void Wall(Vector3 offset, Vector3 size) =>
            ArenaKit.LongBox(wallRoot, "Wall", center + offset + Vector3.up * size.y * 0.5f, size, WallColor, "MazeWall");

        bool InMazeArea(Vector3 position)
        {
            Vector3 local = position - center;
            float reach = HalfSpan + cellSize * 4f;
            return Mathf.Abs(local.x) < reach && Mathf.Abs(local.z) < reach && local.y > -20f && local.y < wallHeight + 20f;
        }

        bool OutOfMaze(Vector3 position)
        {
            Vector3 local = position - center;
            return Mathf.Abs(local.x) > HalfSpan + 1.5f || Mathf.Abs(local.z) > HalfSpan + 1.5f;
        }

        // ================= View (every machine) =================

        void Update()
        {
            var gm = GameManager.Instance;
            bool active = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing
                          && NetworkPlayer.Local && (InMazeArea(NetworkPlayer.Local.transform.position) || !NetworkPlayer.Local.IsInWorld);
            SetFog(active);
        }

        void SetFog(bool on)
        {
            if (on == fogOn) return;
            fogOn = on;
            if (on)
            {
                savedFog = RenderSettings.fog;
                savedFogMode = RenderSettings.fogMode;
                savedFogColor = RenderSettings.fogColor;
                savedFogStart = RenderSettings.fogStartDistance;
                savedFogEnd = RenderSettings.fogEndDistance;
                savedFogDensity = RenderSettings.fogDensity;
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }
            else
            {
                RenderSettings.fog = savedFog;
                RenderSettings.fogMode = savedFogMode;
                RenderSettings.fogColor = savedFogColor;
                RenderSettings.fogStartDistance = savedFogStart;
                RenderSettings.fogEndDistance = savedFogEnd;
                RenderSettings.fogDensity = savedFogDensity;
            }
        }

        // One camera only: straight down from a fixed height over the floor, north up.
        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            if (!target || !InMazeArea(target.position)) return base.CameraPose(target, out position, out rotation, out fieldOfView);
            position = new Vector3(target.position.x, center.y + cameraHeight, target.position.z);
            rotation = Quaternion.Euler(90f, 0f, 0f);
            fieldOfView = cameraFieldOfView;
            return true;
        }

        // ================= Round (host) =================

        public override void PrepareRound()
        {
            var net = PartyModeNet.Instance;
            // A new maze every round: never the one just played.
            int seed;
            do seed = Random.Range(1, int.MaxValue);
            while (seed == builtSeed);
            if (net) net.SetMazeSeed(seed);
            Grow(seed);
        }

        int RegionForSlot(NetworkPlayer player)
        {
            if (regionOf.TryGetValue(player, out int region)) return region;
            var ordered = NetworkPlayer.All.ToList();
            int index = Mathf.Max(0, ordered.IndexOf(player));
            return RegionOrder[index % RegionOrder.Length];
        }

        public override Pose GetSpawnPose(int slot)
        {
            if (templatePath == null) return new Pose(center + Vector3.up * 0.6f, Quaternion.identity);
            var player = NetworkPlayer.All.FirstOrDefault(p => p.Slot == slot);
            int region = player ? RegionForSlot(player) : RegionOrder[Mathf.Abs(slot) % 8];
            var start = MapCell(templatePath[0], region);
            var next = MapCell(templatePath.Count > 1 ? templatePath[1] : templatePath[0], region);
            Vector3 position = CellWorld(start) + Vector3.up * 0.6f;
            Vector3 facing = CellWorld(next) - CellWorld(start);
            return new Pose(position, facing.sqrMagnitude > 0.01f ? ArenaKit.Flat(facing) : Quaternion.identity);
        }

        public override void BeginRound(IReadOnlyList<NetworkPlayer> players)
        {
            base.BeginRound(players);
            roundStarted = false;
            regionOf.Clear();
            finished.Clear();
            racing.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                regionOf[players[i]] = RegionOrder[i % RegionOrder.Length];
                racing.Add(players[i]);
                PlaceAtSpawn(players[i]);
            }
        }

        public override void OnPlayingStarted() => roundStarted = true;

        public override void Tick(float deltaTime)
        {
            base.Tick(deltaTime);
            racing.RemoveAll(p => !p);
            foreach (var p in racing.ToList())
            {
                if (!p.IsInWorld || p.TeleportPending) continue;
                if (p.transform.position.y < center.y - 10f)
                {
                    PlaceAtSpawn(p);
                    continue;
                }
                if (!OutOfMaze(p.transform.position)) continue;
                finished.Add(p);
                racing.Remove(p);
                p.SetModeValue(finished.Count);
                p.SetBadge(finished.Count == 1 ? "1." : $"{finished.Count}.");
                p.SetInWorld(false);
                if (finished.Count == 1 && GameManager.Instance) GameManager.Instance.Celebrate(p.transform.position);
            }
        }

        public override void OnRespawnRequested(NetworkPlayer player)
        {
            if (racing.Contains(player)) PlaceAtSpawn(player);
        }

        public override void OnPlayerLeft(NetworkPlayer player)
        {
            racing.Remove(player);
            finished.Remove(player);
            regionOf.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            roundStarted = false;
            foreach (var p in finished.Concat(racing))
                if (p) p.SetBadge(string.Empty);
            var winners = finished.Where(p => p).Take(1).ToList();
            racing.Clear();
            return winners;
        }

        // Bots follow their region's way out, a couple of cells ahead of where they are.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!racing.Contains(bot) || templatePath == null) return BotGoal.None;
            int region = RegionForSlot(bot);
            Vector3 position = bot.transform.position;
            int nearest = 0;
            float best = float.MaxValue;
            for (int i = 0; i < templatePath.Count; i++)
            {
                float d = Vector3.Distance(CellWorld(MapCell(templatePath[i], region)), position);
                if (d < best)
                {
                    best = d;
                    nearest = i;
                }
            }
            if (nearest >= templatePath.Count - 1)
            {
                Vector2 outward = MapPoint(Vector2.right, region);
                return BotGoal.DriveTo(CellWorld(MapCell(templateExit, region)) + new Vector3(outward.x, 0f, outward.y) * cellSize * 2f, 10f);
            }
            return BotGoal.DriveTo(CellWorld(MapCell(templatePath[nearest + 1], region)), 7f);
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (player.ModeValue > 0) return $"Çıktın! {player.ModeValue}. sıradasın.";
            return "Yeşil işaretli çıkışı bul!   ·   Takılırsan Backspace: başa dön";
        }
    }
}
