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
    /// anyone, and every way out is exactly as long. First out scores; the round ends when all are out or time is up
    /// (then the car nearest its exit along the maze scores). As time goes on the HUD helps: first which way the exit
    /// lies, later the right way at every turn.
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

        [Header("Hints")]
        [Tooltip("Share of the round's time after which the HUD shows which way your exit lies.")]
        [SerializeField, Range(0f, 1f)] float exitHintAt = 0.35f;
        [Tooltip("Share of the round's time after which the HUD shows the right way at every turn.")]
        [SerializeField, Range(0f, 1f)] float wayHintAt = 0.65f;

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
        Dictionary<Vector2Int, List<Vector2Int>> templateLinks; // the passages, both ways
        Dictionary<Vector2Int, int> templateToExit; // every cell's distance along the maze to the exit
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
        public override string Instructions => "Sisli labirentten çık! Herkesin kendi yolu var, ilk çıkan kazanır. Süre ilerledikçe ipucu gelir; kimse çıkamazsa çıkışa en yakın kazanır.";
        public override bool ShowNameTags => false;
        public override bool IsRoundOver => TimeRemaining <= 0f || (roundStarted && racing.Count == 0);
        public override string Status => $"{StyleName}   ·   Çıkan: {finished.Count}/{finished.Count + racing.Count}   ·   {Seconds(TimeRemaining)} sn";

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("Labirent Faresi", "çıkış", p, 1f);
        }

        // This round's kind of maze, in a few words (and whether it has more than one way out).
        string StyleName => (Style switch
        {
            MazeStyle.Straight => "Uzun düzlükler",
            MazeStyle.Branching => "Bol çatallı",
            _ => "Dolambaçlı",
        }) + (LoopShare >= 0.3f ? ", çok yollu" : LoopShare > 0f ? ", döngülü" : string.Empty)
           + (RoomCount > 0 ? ", meydanlı" : string.Empty);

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

        /// <summary>How this round's maze is grown (from its seed, the same on every machine; see <see cref="GenerateTemplate"/>).</summary>
        public enum MazeStyle { Winding, Straight, Branching }

        /// <summary>This round's maze: how it was grown, how many loops were opened in it, how many open rooms it has.</summary>
        public MazeStyle Style { get; private set; }
        public float LoopShare { get; private set; }
        public int RoomCount { get; private set; }

        /// <summary>
        /// One region's maze from <paramref name="seed"/>. Not only the corridors differ from round to round but the kind
        /// of maze: grown <see cref="MazeStyle.Winding"/> (long single corridors curling about), <see cref="MazeStyle.Straight"/>
        /// (long straight runs and sharp turns) or <see cref="MazeStyle.Branching"/> (short dead ends and forks
        /// everywhere); then none, some or many of its dead ends opened into loops (more than one way out), and up to two
        /// open rooms where corridors meet. The eight regions stay alike, so it stays fair.
        /// </summary>
        void GenerateTemplate(int seed)
        {
            var random = new System.Random(seed);
            bool InRegion(Vector2Int c) => c.y >= 0 && c.x > c.y && c.x < Q;
            var start = new Vector2Int(1, 0);
            templatePassages = new List<(Vector2Int, Vector2Int)>();
            var links = templateLinks = new Dictionary<Vector2Int, List<Vector2Int>>();
            Vector2Int[] steps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            void Connect(Vector2Int a, Vector2Int b)
            {
                if (links.TryGetValue(a, out var known) && known.Contains(b)) return;
                templatePassages.Add((a, b));
                Link(links, a, b);
                Link(links, b, a);
            }

            Style = (MazeStyle)random.Next(3);
            LoopShare = new[] { 0f, 0.15f, 0.35f }[random.Next(3)];
            RoomCount = random.Next(3);

            var visited = new HashSet<Vector2Int> { start };
            if (Style == MazeStyle.Branching)
            {
                // Grown from everywhere at once (a random open edge each time): many short side passages.
                var frontier = new List<(Vector2Int from, Vector2Int to)>();
                void AddFrontier(Vector2Int c)
                {
                    foreach (var s in steps)
                        if (InRegion(c + s) && !visited.Contains(c + s)) frontier.Add((c, c + s));
                }
                AddFrontier(start);
                while (frontier.Count > 0)
                {
                    int k = random.Next(frontier.Count);
                    var (from, to) = frontier[k];
                    frontier[k] = frontier[frontier.Count - 1];
                    frontier.RemoveAt(frontier.Count - 1);
                    if (visited.Contains(to)) continue;
                    visited.Add(to);
                    Connect(from, to);
                    AddFrontier(to);
                }
            }
            else
            {
                // Grown as one walk that backs up at dead ends; the straight kind keeps on in the same direction when
                // it can, most of the time.
                var stack = new Stack<(Vector2Int cell, Vector2Int heading)>();
                stack.Push((start, Vector2Int.right));
                while (stack.Count > 0)
                {
                    var (cell, heading) = stack.Peek();
                    var options = steps.Where(s => InRegion(cell + s) && !visited.Contains(cell + s)).ToList();
                    if (options.Count == 0)
                    {
                        stack.Pop();
                        continue;
                    }
                    var step = Style == MazeStyle.Straight && options.Contains(heading) && random.NextDouble() < 0.75
                        ? heading : options[random.Next(options.Count)];
                    var next = cell + step;
                    visited.Add(next);
                    Connect(cell, next);
                    stack.Push((next, step));
                }
            }

            // Open rooms: a block of 2x2 or 3x3 cells with every wall inside it gone.
            for (int r = 0; r < RoomCount; r++)
            {
                int size = 2 + random.Next(2);
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var corner = new Vector2Int(2 + random.Next(Mathf.Max(1, Q - 3)), random.Next(Mathf.Max(1, Q - 3)));
                    bool fits = true;
                    for (int dx = 0; dx < size && fits; dx++)
                        for (int dy = 0; dy < size && fits; dy++)
                            fits = InRegion(corner + new Vector2Int(dx, dy));
                    if (!fits) continue;
                    for (int dx = 0; dx < size; dx++)
                        for (int dy = 0; dy < size; dy++)
                        {
                            var c = corner + new Vector2Int(dx, dy);
                            if (dx + 1 < size) Connect(c, c + Vector2Int.right);
                            if (dy + 1 < size) Connect(c, c + Vector2Int.up);
                        }
                    break;
                }
            }

            // Loops: some dead ends opened into a neighbour, so there is more than one way through.
            if (LoopShare > 0f)
                foreach (var cell in links.Keys.ToList())
                {
                    if (links[cell].Count != 1 || random.NextDouble() >= LoopShare) continue;
                    var others = steps.Select(s => cell + s).Where(n => InRegion(n) && !links[cell].Contains(n)).ToList();
                    if (others.Count > 0) Connect(cell, others[random.Next(others.Count)]);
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
            templateToExit = Distances(templateExit);
        }

        /// <summary>Every template cell's distance along the maze to <paramref name="from"/> (in cells).</summary>
        Dictionary<Vector2Int, int> Distances(Vector2Int from)
        {
            var distance = new Dictionary<Vector2Int, int> { [from] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (!templateLinks.TryGetValue(cell, out var next)) continue;
                foreach (var n in next)
                {
                    if (distance.ContainsKey(n)) continue;
                    distance[n] = distance[cell] + 1;
                    queue.Enqueue(n);
                }
            }
            return distance;
        }

        /// <summary>
        /// Any machine: the template cell a point is in, and whose region that is (every region is the template turned
        /// and mirrored, so the same cell means the same place on the way out); false outside every region.
        /// </summary>
        bool TemplateCell(Vector3 position, out Vector2Int cell, out int region)
        {
            Vector3 local = (position - center) / cellSize;
            for (region = 0; region < 8; region++)
            {
                // MapPoint undone: the quarter turns back, then the mirror.
                Vector2 p = new(local.x, local.z);
                for (int k = 0; k < region / 2; k++) p = new Vector2(p.y, -p.x);
                if (region % 2 == 1) p = new Vector2(p.y, p.x);
                cell = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
                if (cell.y >= 0 && cell.x > cell.y && cell.x < Q) return true;
            }
            cell = default;
            region = -1;
            return false;
        }

        /// <summary>The neighbour of <paramref name="cell"/> one step closer by <paramref name="distance"/> (itself at the end).</summary>
        Vector2Int StepDown(Vector2Int cell, Dictionary<Vector2Int, int> distance)
        {
            var best = cell;
            int bestDistance = distance.GetValueOrDefault(cell, int.MaxValue);
            if (templateLinks.TryGetValue(cell, out var next))
                foreach (var n in next)
                {
                    int d = distance.GetValueOrDefault(n, int.MaxValue);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        best = n;
                    }
                }
            return best;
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

        /// <summary>
        /// Cells along the maze to its exit from <paramref name="position"/>: -1 in an exit's mouth (past the grid's edge
        /// but not yet out - only a gate leads there, so it is further on than the exit cell), int.MaxValue off the maze.
        /// </summary>
        int ToExit(Vector3 position)
        {
            if (TemplateCell(position, out var cell, out _)) return templateToExit.GetValueOrDefault(cell, int.MaxValue);
            Vector3 local = position - center;
            return Mathf.Max(Mathf.Abs(local.x), Mathf.Abs(local.z)) >= HalfSpan && !OutOfMaze(position) ? -1 : int.MaxValue;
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
            botDetour.Clear();
            botDetourWay.Clear();
            botForks.Clear();
            botLastCell.Clear();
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
            botDetour.Remove(player);
            botDetourWay.Remove(player);
            botForks.Remove(player);
            botLastCell.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            roundStarted = false;
            foreach (var p in finished.Concat(racing))
                if (p) p.SetBadge(string.Empty);
            var winners = finished.Where(p => p).Take(1).ToList();
            // Nobody out when the time is up: every way out is as long, so the car nearest its exit along the maze
            // scores (all of them on a tie) - but only one that got anywhere at all.
            if (winners.Count == 0 && templateToExit != null && templatePath != null)
            {
                int startDistance = templateToExit.GetValueOrDefault(templatePath[0]);
                var left = racing.Where(p => p && p.IsInWorld)
                    .Select(p => (player: p, cells: ToExit(p.transform.position)))
                    .Where(r => r.cells < startDistance).ToList();
                if (left.Count > 0)
                {
                    int closest = left.Min(r => r.cells);
                    winners = left.Where(r => r.cells == closest).Select(r => r.player).ToList();
                }
            }
            racing.Clear();
            return winners;
        }

        // Host, for bots: a wrong turn being tried (the cell it leads to), and the forks already decided.
        readonly Dictionary<NetworkPlayer, Vector2Int?> botDetour = new();
        readonly Dictionary<NetworkPlayer, Dictionary<Vector2Int, int>> botDetourWay = new();
        readonly Dictionary<NetworkPlayer, HashSet<Vector2Int>> botForks = new();
        readonly Dictionary<NetworkPlayer, Vector2Int> botLastCell = new();

        // Bots find the way out from the cell they are in, along the maze (never at a cell across a wall, which is
        // where a bot knocked off the way used to drive into the wall). They are not all-knowing: at a fork, now and
        // then (the reckless ones more often), one tries a wrong turn a few cells deep, finds nothing and comes back.
        public override BotGoal GetBotGoal(NetworkPlayer bot)
        {
            if (!racing.Contains(bot) || templatePath == null || templateToExit == null) return BotGoal.None;
            Vector3 position = bot.transform.position;
            if (!TemplateCell(position, out var cell, out int region)) return GuessGoal(RegionForSlot(bot), position);
            Vector2 outward = MapPoint(Vector2.right, region);
            if (cell == templateExit)
            {
                botDetour.Remove(bot);
                return BotGoal.DriveTo(CellWorld(MapCell(templateExit, region)) + new Vector3(outward.x, 0f, outward.y) * cellSize * 2f, 10f);
            }

            if (!botForks.TryGetValue(bot, out var forks)) botForks[bot] = forks = new HashSet<Vector2Int>();
            // The cell it was in last time asked: on its first moment in a fork, the one it came from (never taken for a
            // wrong turn to try).
            if (!botLastCell.TryGetValue(bot, out var cameFrom)) cameFrom = cell;
            botLastCell[bot] = cell;
            botDetour.TryGetValue(bot, out var detour);
            if (detour == cell) detour = null; // a dead end: back the way it came
            if (detour == null && forks.Add(cell) && templateLinks.TryGetValue(cell, out var ways) && ways.Count >= 3
                && Random.value < WrongTurnChance(bot))
            {
                // Down a branch that leads away from the exit (not back the way it came), a few cells in.
                int here = templateToExit[cell];
                var wrong = ways.Where(n => templateToExit.GetValueOrDefault(n) > here && n != cameFrom).ToList();
                if (wrong.Count > 0)
                {
                    var end = wrong[Random.Range(0, wrong.Count)];
                    for (int depth = 0; depth < 4; depth++)
                    {
                        var deeper = templateLinks[end].Where(n => templateToExit.GetValueOrDefault(n) > templateToExit[end]).ToList();
                        if (deeper.Count == 0) break;
                        end = deeper[Random.Range(0, deeper.Count)];
                    }
                    detour = end;
                    botDetourWay[bot] = Distances(end);
                }
            }
            botDetour[bot] = detour;

            var way = detour != null && botDetourWay.TryGetValue(bot, out var toDetour) ? toDetour : templateToExit;
            var next = StepDown(cell, way);
            if (next == cell) return BotGoal.DriveTo(CellWorld(MapCell(cell, region)), 4f);
            // Straight on through the next cell: aim past it and keep the pace; a bend coming: aim at it, slower.
            var after = StepDown(next, way);
            bool straight = after != next && after - next == next - cell;
            var aim = straight ? after : next;
            // Down a long corridor it picks up speed; the bold ones a little more.
            int run = 0;
            for (Vector2Int c = next, prev = cell; run < 4; run++)
            {
                var n = StepDown(c, way);
                if (n == c || n - c != c - prev) break;
                prev = c;
                c = n;
            }
            float pace = straight ? Mathf.Lerp(9f, 16f, run / 4f) : 6.5f;
            return BotGoal.DriveTo(CellWorld(MapCell(aim, region)), pace + (Aggression(bot) > 0.6f ? 2f : 0f));
        }

        // How likely a bot takes a wrong branch at a fork: less once the hints show the way (the players get them too),
        // and boldness is pace here, not getting lost.
        float WrongTurnChance(NetworkPlayer bot)
        {
            int level = HintLevel(out _);
            if (level >= 2) return 0f;
            float chance = Mathf.Lerp(0.3f, 0.15f, Aggression(bot));
            return level == 1 ? chance * 0.4f : chance;
        }

        // Off the maze's grid (in an exit's doorway, or on a diagonal's edge): the old way, to the nearest cell of the
        // way out or through the exit.
        BotGoal GuessGoal(int region, Vector3 position)
        {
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

        // ================= Hints (every machine) =================

        // How much help the HUD gives now: none, then the direction of your exit, then the right way at every turn - so
        // a lost car is never lost for the whole round. From the round's clock and the maze every machine grows alike.
        int HintLevel(out float sinceUnlocked)
        {
            sinceUnlocked = float.MaxValue;
            var gm = GameManager.Instance;
            if (!gm || gm.Mode != this || gm.State != GameState.Playing || roundTimeLimit <= 0f) return 0;
            float elapsed = roundTimeLimit - gm.RoundTimeRemaining;
            float wayAt = roundTimeLimit * wayHintAt, exitAt = roundTimeLimit * exitHintAt;
            if (elapsed >= wayAt)
            {
                sinceUnlocked = elapsed - wayAt;
                return 2;
            }
            if (elapsed < exitAt) return 0;
            sinceUnlocked = elapsed - exitAt;
            return 1;
        }

        // A direction on the screen (the camera looks straight down, north up), eight ways or four.
        static string ScreenDirection(Vector3 offset, bool eightWays)
        {
            float angle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            if (!eightWays) return new[] { "yukarı", "sağa", "aşağı", "sola" }[(Mathf.RoundToInt(angle / 90f) % 4 + 4) % 4];
            return new[] { "yukarıda", "sağ üstte", "sağda", "sağ altta", "aşağıda", "sol altta", "solda", "sol üstte" }
                [(Mathf.RoundToInt(angle / 45f) % 8 + 8) % 8];
        }

        public override string DescribeForPlayer(NetworkPlayer player)
        {
            if (player.ModeValue > 0) return $"Çıktın! {player.ModeValue}. sıradasın.";
            const string Plain = "Yeşil işaretli çıkışı bul!   ·   Takılırsan Backspace: başa dön";
            int level = HintLevel(out _);
            if (level == 0 || templateToExit == null || !TemplateCell(player.transform.position, out var cell, out int region)) return Plain;
            if (cell == templateExit) return "Çıkış hemen burada, dışarı sür!";
            Vector3 here = CellWorld(MapCell(cell, region));
            if (level == 2)
                return $"İpucu: doğru yol {ScreenDirection(CellWorld(MapCell(StepDown(cell, templateToExit), region)) - here, false)}";
            return $"İpucu: çıkışın {ScreenDirection(CellWorld(MapCell(templateExit, region)) - player.transform.position, true)}";
        }

        public override (string main, string sub) CenterText(NetworkPlayer local)
        {
            if (!local || local.ModeValue > 0 || !local.IsInWorld) return base.CenterText(local);
            int level = HintLevel(out float since);
            if (level == 0 || since > 2.5f) return base.CenterText(local);
            return level == 1 ? ("İPUCU!", "Çıkışının yönü artık alttaki satırda") : ("İPUCU!", "Doğru yol artık alttaki satırda");
        }
    }
}
