using CarParty.Localization;
using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes.Hud;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Get out of the labyrinth: eight sealed regions, each the same random maze turned and mirrored, each with its own start by the centre and exit outside, so the race is fair.
    /// A fixed-height top-down camera hangs lower than the walls. First out scores; at time up the car nearest its exit along the maze scores. The HUD hints the exit's direction first, the right way at every turn later.
    /// The host picks the seed (<see cref="PartyModeNet.MazeSeed"/>) and every machine grows the same maze. Once a round a player may smash the inner wall ahead with the horn:
    /// the same wall opens in all eight regions, replicated through <see cref="PartyModeNet"/>'s cells.</summary>
    public partial class LabyrinthMode : GameMode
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
        [Tooltip("Degrees below the horizon the camera looks (90: straight down).")]
        [SerializeField] float cameraPitch = 78f;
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
        const int Regions = 8;

        // one-use wall break (horn): how far ahead of the nose a wall may be, where the nose is, and the smash recoil (a push back, most speed gone)
        const float BreakReach = 4f;
        const float NoseAhead = 2f;
        const float BreakRecoil = 5f;
        const float BreakKeepSpeed = 0.35f;
        const float BreakSplashSize = 4f;
        const float BreakHitImpact = 12f;
        // Bots: in one cell this long, facing a closed wall that leads toward the exit, they smash it.
        const float BotStuckTime = 4f;
        /// <summary>Replicated cell value of an inner wall that is smashed, and of a region whose player used its break.</summary>
        const byte Broken = 1;

        int Q => quadrantCells;
        int N => quadrantCells * 2;
        // replicated cells: one per inner wall of the template (east walls, then north; index (x * Q + z) [+ Q*Q for north], see WallIndex),
        // then one per region (its player's break used or not)
        int WallCellCount => 2 * Q * Q;
        int CellCount => WallCellCount + Regions;
        /// <summary>The maze's middle and half its width: out past that is out of the maze.</summary>
        public Vector3 Center => center;
        public float HalfSpan => quadrantCells * cellSize;

        // The template: one region's maze in quadrant-local cells (i, j), 0 <= j < i < Q.
        List<(Vector2Int a, Vector2Int b)> templatePassages;
        List<Vector2Int> templatePath;
        Vector2Int templateExit;
        Dictionary<Vector2Int, List<Vector2Int>> templateLinks;
        Dictionary<Vector2Int, int> templateToExit;
        int builtSeed;

        Transform floorRoot, wallRoot;
        // every machine: pieces of every inner wall by template index (one per region), and the walls smashed so far
        readonly Dictionary<int, List<GameObject>> wallPieces = new();
        readonly HashSet<int> brokenWalls = new();
        // host: the horn as last seen (rising edge smashes), and who has used the break
        readonly Dictionary<NetworkPlayer, bool> hornHeld = new();
        readonly HashSet<NetworkPlayer> breakUsed = new();
        readonly Dictionary<NetworkPlayer, int> regionOf = new();
        readonly List<NetworkPlayer> finished = new();
        readonly List<NetworkPlayer> racing = new();

        bool fogOn, savedFog;
        FogMode savedFogMode;
        Color savedFogColor;
        float savedFogStart, savedFogEnd, savedFogDensity;

        public override string DisplayName => Loc.T("mode.maze.name");
        public override string Instructions => Loc.T("mode.maze.rules")
            + CornFieldTip + (Arena == TempleArena ? " " + Loc.T("mode.maze.tip.temple") : string.Empty) + MazeLibraryInstructions;
        public override bool ShowNameTags => false;
        public override bool IsRoundOver => TimeRemaining <= 0f || (roundStarted && racing.Count == 0);

        public override IEnumerable<(string title, string unit, NetworkPlayer player, float value)> RoundFeats()
        {
            foreach (var p in finished)
                if (p) yield return ("feat.maze.escape", "featunit.maze.escape", p, 1f);
        }

        bool roundStarted;

        protected override bool BuildsMap => true;

        protected override void BuildMap()
        {
            ApplyMazeLibraryProfile();
            BuildFloor();
            // maze shape depends on the look: a seed heard before the map's change was grown for the old one
            MazeTempleDoorEnsureGrown();
            if (templatePassages != null) BuildWalls();
        }

        protected override void ClearMap()
        {
            SetFog(false);
            if (floorRoot) Destroy(floorRoot.gameObject);
            if (wallRoot) Destroy(wallRoot.gameObject);
            floorRoot = wallRoot = null;
            wallPieces.Clear();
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

        void BuildFloor()
        {
            floorRoot = ArenaKit.Root("LabyrinthArena");
            float span = HalfSpan * 2f + cellSize * 8f;
            ArenaKit.Box(floorRoot, "Floor", center - Vector3.up * 0.5f, new Vector3(span, 1f, span), ThemeFloorColor, art: FloorArt);
            // 5 m rim far outside: out of the maze is out of the round, but nobody drops off the world
            float rim = span * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                ArenaKit.LongBox(floorRoot, "Rim", center + normal * rim + Vector3.up * 2.5f,
                    Abs(along * span + normal * 1f + Vector3.up * 5f), ThemeWallColor, WallArt);
            }
        }

        static Vector3 Abs(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        void Grow(int seed)
        {
            if (seed == 0 || seed == builtSeed) return;
            builtSeed = seed;
            GenerateTemplate(seed);
            brokenWalls.Clear();
            if (MapShown) BuildWalls();
        }

        /// <summary>How this round's maze is grown (from its seed, the same on every machine; see <see cref="GenerateTemplate"/>).</summary>
        public enum MazeStyle { Winding, Straight, Branching }

        public MazeStyle Style { get; private set; }
        public float LoopShare { get; private set; }
        public int RoomCount { get; private set; }

        /// <summary>One region's maze from <paramref name="seed"/>; the kind varies per round (Winding, Straight, Branching), with none to many dead ends opened into loops and up to two open rooms. The eight regions stay alike.</summary>
        void GenerateTemplate(int seed)
        {
            // looks with a profile of their own; the temple's call comes first: it notes the look the template is for, on every look
            if (MazeTempleDoorGenerate(seed)) return;
            if (CornFieldTemplate(seed)) return;
            var random = new System.Random(seed);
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
                // one walk that backs up at dead ends; the straight kind keeps its direction most of the time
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

            if (LoopShare > 0f)
                foreach (var cell in links.Keys.ToList())
                {
                    if (links[cell].Count != 1 || random.NextDouble() >= LoopShare) continue;
                    var others = steps.Select(s => cell + s).Where(n => InRegion(n) && !links[cell].Contains(n)).ToList();
                    if (others.Count > 0) Connect(cell, others[random.Next(others.Count)]);
                }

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

        /// <summary>A template cell: in the region (the octant between the +x axis and the diagonal, the diagonal itself out).</summary>
        bool InRegion(Vector2Int c) => c.y >= 0 && c.x > c.y && c.x < Q;

        /// <summary>Any machine: the template cell a point is in and whose region that is (regions are the template turned and mirrored); false outside every region.</summary>
        bool TemplateCell(Vector3 position, out Vector2Int cell, out int region) => TemplateCell(position, out cell, out region, out _);

        /// <summary>As above, with the point itself in template cell units (<paramref name="local"/>, the cell's corner at whole numbers).</summary>
        bool TemplateCell(Vector3 position, out Vector2Int cell, out int region, out Vector2 local)
        {
            Vector3 l = (position - center) / cellSize;
            for (region = 0; region < Regions; region++)
            {
                local = UnmapPoint(new Vector2(l.x, l.z), region);
                cell = new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
                if (InRegion(cell)) return true;
            }
            cell = default;
            local = default;
            region = -1;
            return false;
        }

        /// <summary><see cref="MapPoint"/> undone: the quarter turns back, then the mirror.</summary>
        static Vector2 UnmapPoint(Vector2 p, int region)
        {
            for (int k = 0; k < region / 2; k++) p = new Vector2(p.y, -p.x);
            if (region % 2 == 1) p = new Vector2(p.y, p.x);
            return p;
        }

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
            ApplyMazeLibraryProfile();
            if (wallRoot) Destroy(wallRoot.gameObject);
            wallRoot = ArenaKit.Root("LabyrinthWalls");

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
                var exit = MapCell(templateExit, region);
                Vector2 outward = MapPoint(Vector2.right, region);
                if (Mathf.Abs(outward.x) > 0.5f) east[outward.x > 0f ? exit.x + 1 : exit.x, exit.y] = true;
                else north[exit.x, outward.y > 0f ? exit.y + 1 : exit.y] = true;
                var mark = CellWorld(exit) + new Vector3(outward.x, 0f, outward.y) * (cellSize * 0.5f);
                ArenaKit.Box(wallRoot, "ExitMark", mark + Vector3.up * 0.03f, new Vector3(cellSize * 0.9f, 0.06f, cellSize * 0.9f), ExitColor,
                    Quaternion.LookRotation(new Vector3(outward.x, 0f, outward.y)), collider: false, art: "MazeExit");
            }

            // inner walls (between two cells of a region) are one piece per cell so one can be smashed; the same template wall is one piece in every region, kept by its index (see WallIndex);
            // grid edges: east[x, z] as (true, x, z), north[x, z] as (false, x, z)
            wallPieces.Clear();
            brokenWalls.Clear();
            var innerEdges = new Dictionary<(bool east, int x, int z), int>();
            foreach (var (a, b, index) in InnerWalls())
                for (int region = 0; region < Regions; region++)
                {
                    var ga = MapCell(a, region);
                    var gb = MapCell(b, region);
                    innerEdges[ga.x != gb.x ? (true, Mathf.Min(ga.x, gb.x) + 1, ga.y) : (false, ga.x, Mathf.Min(ga.y, gb.y) + 1)] = index;
                }
            foreach (var kv in innerEdges)
            {
                var edge = kv.Key;
                int index = kv.Value;
                // walls that cross or meet end to end must not share a plane (they would flicker): breakable inner walls a little slimmer than the runs,
                // each direction's tops a little apart, and every other inner wall in a line a hair slimmer and lower again
                float odd = ((edge.east ? edge.z : edge.x) & 1) * 0.01f;
                var piece = edge.east
                    ? Wall(new Vector3((edge.x - Q) * cellSize, 0f, (edge.z + 0.5f - Q) * cellSize), new Vector3(wallThickness - Slim - odd * 2f, wallHeight + TopStep * 0.5f - odd, cellSize + wallThickness))
                    : Wall(new Vector3((edge.x + 0.5f - Q) * cellSize, 0f, (edge.z - Q) * cellSize), new Vector3(cellSize + wallThickness, wallHeight - TopStep * 0.5f - odd, wallThickness - Slim - odd * 2f));
                if (!wallPieces.TryGetValue(index, out var pieces)) wallPieces[index] = pieces = new List<GameObject>();
                pieces.Add(piece);
            }

            // other walls (outer boundary, between regions) on every closed edge in long runs, grown half a thickness at both ends: no gaps at corners
            for (int x = 0; x <= N; x++)
                Runs(z => !east[x, z] && !innerEdges.ContainsKey((true, x, z)), N, (from, to) => Wall(new Vector3((x - Q) * cellSize, 0f, ((from + to) * 0.5f - Q) * cellSize),
                    new Vector3(wallThickness, wallHeight + TopStep, (to - from) * cellSize + wallThickness)));
            for (int z = 0; z <= N; z++)
                Runs(x => !north[x, z] && !innerEdges.ContainsKey((false, x, z)), N, (from, to) => Wall(new Vector3(((from + to) * 0.5f - Q) * cellSize, 0f, (z - Q) * cellSize),
                    new Vector3((to - from) * cellSize + wallThickness, wallHeight, wallThickness)));

            for (int region = 0; region < 8; region += 2)
                for (int i = 0; i < Q; i++)
                {
                    var g = MapCell(new Vector2Int(i, i), region);
                    ArenaKit.Box(wallRoot, "Block", CellWorld(g) + Vector3.up * (wallHeight - TopStep) * 0.5f,
                        new Vector3(cellSize, wallHeight - TopStep, cellSize), ThemeWallColor, art: BlockArt);
                }
            ThemeDecor();
            // The temple and the library build their own shell.
            if (Arena is GardenArena or CornArena) MazeTempleShell();
        }

        const float Slim = 0.04f, TopStep = 0.03f;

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

        // a wall: one piece in the garden maze (model stretched to the run), pieces a cell long in the themed ones (their models would smear on a long run); returns the first piece
        GameObject Wall(Vector3 offset, Vector3 size)
        {
            float longSide = Mathf.Max(size.x, size.z);
            float piece = cellSize + wallThickness;
            if (Arena == 0 || longSide <= piece * 1.2f)
                return ArenaKit.LongBox(wallRoot, "Wall", center + offset + Vector3.up * size.y * 0.5f, size, ThemeWallColor, WallArt);
            int pieces = Mathf.CeilToInt(longSide / piece);
            float each = longSide / pieces;
            Vector3 along = size.x > size.z ? Vector3.right : Vector3.forward;
            GameObject first = null;
            for (int i = 0; i < pieces; i++)
            {
                Vector3 at = offset + along * ((i + 0.5f) * each - longSide * 0.5f);
                // neighbours overlap by a centimetre: every other piece a hair slimmer and lower, so the overlap shows one face, not two fighting
                float slim = i % 2 == 1 ? 0.02f : 0f;
                Vector3 one = size.x > size.z ? new Vector3(each + 0.01f, size.y - slim, size.z - slim) : new Vector3(size.x - slim, size.y - slim, each + 0.01f);
                var go = ArenaKit.LongBox(wallRoot, "Wall", center + at + Vector3.up * one.y * 0.5f, one, ThemeWallColor, WallArt);
                first ??= go;
            }
            return first;
        }

        /// <summary>The replicated index of the inner wall between <paramref name="a"/> and its right or upper neighbour <paramref name="b"/>: east walls first, then north (see WallCellCount).</summary>
        int WallIndex(Vector2Int a, Vector2Int b) => (a.x != b.x ? 0 : Q * Q) + a.x * Q + a.y;

        /// <summary>The two template cells an index stands between (see <see cref="WallIndex"/>).</summary>
        (Vector2Int a, Vector2Int b) WallCells(int index)
        {
            bool east = index < Q * Q;
            int rest = east ? index : index - Q * Q;
            var a = new Vector2Int(rest / Q, rest % Q);
            return (a, a + (east ? Vector2Int.right : Vector2Int.up));
        }

        /// <summary>The template's inner walls as grown (not the boundary or exit wall), each with its index; from the passages, not the links a smashed wall has joined, so rebuilt walls come back the same.</summary>
        IEnumerable<(Vector2Int a, Vector2Int b, int index)> InnerWalls()
        {
            var passages = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (var (a, b) in templatePassages)
            {
                passages.Add((a, b));
                passages.Add((b, a));
            }
            for (int i = 1; i < Q; i++)
                for (int j = 0; j < i; j++)
                {
                    var a = new Vector2Int(i, j);
                    foreach (var b in new[] { a + Vector2Int.right, a + Vector2Int.up })
                        if (InRegion(b) && !passages.Contains((a, b))) yield return (a, b, WallIndex(a, b));
                }
        }

        bool Linked(Vector2Int a, Vector2Int b) => templateLinks != null && templateLinks.TryGetValue(a, out var ways) && ways.Contains(b);

        /// <summary>Every machine: inner wall <paramref name="index"/> is smashed; its piece goes in every region and the maze gains a passage (hints, bots and distances follow).</summary>
        void ApplyBreak(int index)
        {
            if (index < 0 || index >= WallCellCount || templateLinks == null || !brokenWalls.Add(index)) return;
            var (a, b) = WallCells(index);
            if (!Linked(a, b))
            {
                Link(templateLinks, a, b);
                Link(templateLinks, b, a);
                templateToExit = Distances(templateExit);
            }
            if (wallPieces.TryGetValue(index, out var pieces))
            {
                foreach (var piece in pieces)
                    if (piece) Destroy(piece);
                wallPieces.Remove(index);
            }
        }

        /// <summary>Every machine: the walls the host marked smashed (the replicated cells) come down here too.</summary>
        void SyncBrokenWalls()
        {
            var net = PartyModeNet.Instance;
            var gm = GameManager.Instance;
            if (!net || !gm || !gm.IsSpawned || gm.Mode != this || net.CellCount != CellCount || templateLinks == null) return;
            if (gm.State is not (GameState.Countdown or GameState.Playing or GameState.RoundEnd)) return;
            for (int i = 0; i < WallCellCount; i++)
                if (net.Cell(i) == Broken && !brokenWalls.Contains(i)) ApplyBreak(i);
        }

        /// <summary>Any machine: whether the player of <paramref name="region"/> has used its break (replicated).</summary>
        bool BreakUsedIn(int region)
        {
            var net = PartyModeNet.Instance;
            return net && region >= 0 && net.CellCount == CellCount && net.Cell(WallCellCount + region) == Broken;
        }

        /// <summary>The closed inner wall straight ahead of <paramref name="player"/> within reach of its nose (cells either side, region); false if there is nothing to smash.</summary>
        bool WallAhead(NetworkPlayer player, out Vector2Int cell, out Vector2Int across, out int region)
        {
            across = default;
            if (!TemplateCell(player.transform.position, out cell, out region, out var local)) return false;
            Vector3 forward = player.transform.forward;
            Vector2 facing = UnmapPoint(new Vector2(forward.x, forward.z), region);
            var step = Mathf.Abs(facing.x) >= Mathf.Abs(facing.y)
                ? (facing.x > 0f ? Vector2Int.right : Vector2Int.left)
                : (facing.y > 0f ? Vector2Int.up : Vector2Int.down);
            across = cell + step;
            if (!InRegion(across) || Linked(cell, across)) return false;
            float toWall = step == Vector2Int.right ? cell.x + 1 - local.x
                : step == Vector2Int.left ? local.x - cell.x
                : step == Vector2Int.up ? cell.y + 1 - local.y
                : local.y - cell.y;
            return toWall * cellSize - NoseAhead <= BreakReach;
        }

        /// <summary>The world point in the middle of the wall between two template cells, in <paramref name="region"/>.</summary>
        Vector3 WallWorld(Vector2Int a, Vector2Int b, int region) =>
            (CellWorld(MapCell(a, region)) + CellWorld(MapCell(b, region))) * 0.5f + Vector3.up * wallHeight * 0.25f;

        /// <summary>Host: <paramref name="player"/> smashes the wall ahead if it has its break left: marked in the cells, a zap at the wall, a recoil.</summary>
        bool TryBreakWall(NetworkPlayer player)
        {
            if (!player || breakUsed.Contains(player) || !racing.Contains(player) || !player.IsInWorld) return false;
            if (!WallAhead(player, out var cell, out var across, out int region)) return false;
            var a = cell.x < across.x || cell.y < across.y ? cell : across;
            var b = a == cell ? across : cell;
            int index = WallIndex(a, b);
            if (brokenWalls.Contains(index)) return false;
            breakUsed.Add(player);
            var net = PartyModeNet.Instance;
            Vector3 point = WallWorld(a, b, region);
            if (net)
            {
                net.SetCell(index, Broken);
                net.SetCell(WallCellCount + region, Broken);
                net.Splash(PartyModeNet.SplashZap, point, BreakSplashSize);
            }
            ApplyBreak(index);
            player.PlayHitEverywhere(point, BreakHitImpact);
            player.Knock(-player.transform.forward * BreakRecoil, 0f, BreakKeepSpeed);
            Debug.Log($"[CarParty] Labyrinth: {player.DisplayName} smashed wall {index} (region {region})");
            return true;
        }

        bool InMazeArea(Vector3 position)
        {
            Vector3 local = position - center;
            float reach = HalfSpan + cellSize * 4f;
            return Mathf.Abs(local.x) < reach && Mathf.Abs(local.z) < reach && local.y > -20f && local.y < wallHeight + 20f;
        }

        /// <summary>Cells along the maze to its exit from <paramref name="position"/>: -1 in an exit's mouth (only a gate leads there, so it is further on than the exit cell), int.MaxValue off the maze.</summary>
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

        void Update()
        {
            var gm = GameManager.Instance;
            bool active = gm && gm.IsSpawned && gm.Mode == this && gm.State is GameState.Countdown or GameState.Playing
                          && NetworkPlayer.Local && (InMazeArea(NetworkPlayer.Local.transform.position) || !NetworkPlayer.Local.IsInWorld);
            SetFog(active);
            SyncBrokenWalls();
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
                RenderSettings.fogColor = ThemeFog.colour;
                RenderSettings.fogStartDistance = ThemeFog.start;
                RenderSettings.fogEndDistance = ThemeFog.end;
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

        // one camera only: fixed height right over the car (moved back it would end up inside a wall), tipped a little off straight down, north up
        public override bool CameraPose(Transform target, out Vector3 position, out Quaternion rotation, out float fieldOfView)
        {
            if (!target || !InMazeArea(target.position)) return base.CameraPose(target, out position, out rotation, out fieldOfView);
            position = new Vector3(target.position.x, center.y + cameraHeight, target.position.z);
            rotation = Quaternion.Euler(cameraPitch, 0f, 0f);
            fieldOfView = cameraFieldOfView;
            return true;
        }

        public override void PrepareRound()
        {
            var net = PartyModeNet.Instance;
            int seed;
            do seed = Random.Range(1, int.MaxValue);
            while (seed == builtSeed);
            if (net) net.SetMazeSeed(seed);
            Grow(seed);
            // walls' cells go out with the seed: no wall of the new maze falls to a break of the old one
            if (net) net.ResetCells(CellCount);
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
            botCellSince.Clear();
            hornHeld.Clear();
            breakUsed.Clear();
            var net = PartyModeNet.Instance;
            if (net && net.CellCount != CellCount) net.ResetCells(CellCount);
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
                bool horn = p.InputState.Horn;
                if (horn && !hornHeld.GetValueOrDefault(p) && roundStarted && !p.IsBot) TryBreakWall(p);
                hornHeld[p] = horn;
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
            botCellSince.Remove(player);
            hornHeld.Remove(player);
            breakUsed.Remove(player);
        }

        public override List<NetworkPlayer> EndRound()
        {
            roundStarted = false;
            foreach (var p in finished.Concat(racing))
                if (p) p.SetBadge(string.Empty);
            var winners = finished.Where(p => p).Take(1).ToList();
            // nobody out at time up: every way out is equally long, so the car nearest its exit along the maze scores (all on a tie), if it got anywhere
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

        // places behind the winner: those out in order, then the rest by how much nearer their exit they got than they started (no nearer: nowhere)
        public override float Placing(NetworkPlayer player)
        {
            int through = finished.IndexOf(player);
            if (through >= 0) return 1000f - through;
            if (!player || !player.IsInWorld || templateToExit == null || templatePath == null || templatePath.Count == 0) return 0f;
            int cells = ToExit(player.transform.position);
            if (cells == int.MaxValue) return 0f;
            return Mathf.Max(0, templateToExit.GetValueOrDefault(templatePath[0]) - cells);
        }

        // Host, for bots: a wrong turn being tried (the cell it leads to), and the forks already decided.
        readonly Dictionary<NetworkPlayer, Vector2Int?> botDetour = new();
        readonly Dictionary<NetworkPlayer, Dictionary<Vector2Int, int>> botDetourWay = new();
        readonly Dictionary<NetworkPlayer, HashSet<Vector2Int>> botForks = new();
        readonly Dictionary<NetworkPlayer, Vector2Int> botLastCell = new();
        // Host, for bots: when it came into the cell it is in (long in one: stuck, maybe worth a wall).
        readonly Dictionary<NetworkPlayer, float> botCellSince = new();

        // bots find the way out from the cell they are in, along the maze (never a cell across a wall); at a fork they now and then try a wrong turn a few cells deep and come back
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
            // the cell it was in last time asked: on its first moment in a fork, the one it came from (never taken for a wrong turn)
            if (!botLastCell.TryGetValue(bot, out var cameFrom)) cameFrom = cell;
            botLastCell[bot] = cell;
            botDetour.TryGetValue(bot, out var detour);
            if (cameFrom != cell || !botCellSince.ContainsKey(bot)) botCellSince[bot] = Time.time;
            else if (roundStarted && Time.time - botCellSince[bot] >= BotStuckTime && !breakUsed.Contains(bot)
                     && WallAhead(bot, out _, out var beyond, out _)
                     && templateToExit.GetValueOrDefault(beyond, int.MaxValue) < templateToExit.GetValueOrDefault(cell, int.MaxValue)
                     && TryBreakWall(bot))
            {
                botCellSince[bot] = Time.time;
                detour = null;
            }
            if (detour == cell) detour = null;
            if (detour == null && forks.Add(cell) && templateLinks.TryGetValue(cell, out var ways) && ways.Count >= 3
                && Random.value < WrongTurnChance(bot))
            {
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

            if (detour == null && MazeLibraryBotDoor(bot, cell, region, out var doorGoal)) return doorGoal;

            var way = detour != null && botDetourWay.TryGetValue(bot, out var toDetour) ? toDetour : templateToExit;
            var next = StepDown(cell, way);
            if (next == cell) return BotGoal.DriveTo(CellWorld(MapCell(cell, region)), 4f);
            if (MazeTempleDoorShut(cell, next)) return BotGoal.DriveTo(CellWorld(MapCell(cell, region)), 4f);
            var after = StepDown(next, way);
            bool straight = after != next && after - next == next - cell;
            var aim = straight ? after : next;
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

        // how likely a bot takes a wrong branch at a fork: less once the hints show the way; boldness is pace, not getting lost
        float WrongTurnChance(NetworkPlayer bot)
        {
            int level = HintLevel(out _);
            if (level >= 2) return 0f;
            float chance = Mathf.Lerp(0.3f, 0.15f, Aggression(bot));
            return level == 1 ? chance * 0.4f : chance;
        }

        // off the grid (in an exit's doorway or on a diagonal's edge): the old way, to the nearest cell of the way out or through the exit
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

        // how much help the HUD gives now: none, then the direction of your exit, then the right way at every turn (from the round's clock and the maze)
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

        // HUD as data, replicated state only (task M-01); a car out has its place as ModeValue (1, 2...)
        // how far into the maze a car is stays hidden (it would give the way away): no progress strip, only in / out

        readonly RaceHudKit hud = new();
        int hudHintLevel;

        public override HudArchetype HudLayout => HudArchetype.Race;

        static bool Out(NetworkPlayer p) => p && p.ModeValue > 0 && !p.IsInWorld;

        void ObserveHud()
        {
            if (!hud.Begin(this)) return;
            bool quiet = hud.FreshRound;
            var local = NetworkPlayer.Local;
            int level = HintLevel(out _);
            if (!quiet && level > hudHintLevel && local && !Out(local))
                HudEvents.Raise(HudEvent.Center(new HudText("hud.maze.hint"),
                    new HudText(level == 1 ? "hud.maze.hint.exit.sub" : "hud.maze.hint.way.sub")));
            hudHintLevel = level;
            foreach (var p in NetworkPlayer.All)
            {
                if (!p) continue;
                bool newlyOut = Out(p) && hud.DoneAt(p) < 0f;
                hud.MarkDone(p, Out(p));
                if (!newlyOut || quiet) continue;
                HudEvents.Raise(HudEvent.Feed(HudIcon.Finish, p));
                if (p != local) HudEvents.Raise(HudEvent.Center(new HudText("hud.maze.someoneout", player: p)));
            }
        }

        public override HudRankEntry HudRank(NetworkPlayer player, IReadOnlyList<NetworkPlayer> players)
        {
            var entry = HudRankEntry.For(player);
            if (!player) return entry;
            if (Out(player))
            {
                entry.Rank = player.ModeValue;
                entry.State = HudRankState.Finished;
                float at = hud.DoneAt(player);
                if (at >= 0f)
                {
                    entry.Kind = HudValueKind.Seconds;
                    entry.Value = at;
                }
                else entry.ValueKey = "hud.maze.out";
                return entry;
            }
            if (!player.IsInWorld)
            {
                entry.State = HudRankState.Watching;
                return entry;
            }
            entry.ValueKey = "hud.maze.in";
            return entry;
        }

        public override void FillHudObjective(HudObjective into)
        {
            ObserveHud();
            into.MapKey = "map.maze." + Arena;
            int outCount = 0, inCount = 0;
            foreach (var p in NetworkPlayer.All)
            {
                if (Out(p)) outCount++;
                else if (p && p.IsInWorld) inCount++;
            }
            into.Counters.Add(new HudCounter { Icon = HudIcon.Finish, Key = "hud.maze.outcount", Value = outCount, Max = outCount + inCount, Team = -1 });
            if (hudHintLevel > 0)
                into.Chips.Add(new HudChip(HudChipKind.Event, hudHintLevel == 1 ? "hud.maze.hint.exit" : "hud.maze.hint.way"));
        }

        public override void FillHudPersonal(NetworkPlayer local, HudPersonal into)
        {
            if (!local) return;
            if (Out(local))
            {
                into.Main = local.ModeValue == 1 ? new HudText("hud.race.won") : new HudText("hud.maze.youout", local.ModeValue);
                into.Done = true;
                into.Sub = new HudText("hud.race.watch");
                return;
            }
            into.Main = new HudText("hud.maze.find");
            if (templateToExit != null && TemplateCell(local.transform.position, out var cell, out _) && cell == templateExit)
                into.Sub = new HudText("hud.maze.exit.here");
            else if (hudHintLevel > 0)
                into.Sub = new HudText(hudHintLevel == 1 ? "hud.maze.hint.exit.sub" : "hud.maze.hint.way.sub");
        }

        // The one-use wall break (the horn): left or used by the region the car is in; lit with a wall to smash ahead.
        public override void FillHudSlots(NetworkPlayer local, List<HudSlot> into)
        {
            if (!local || Out(local) || !local.IsInWorld || templateLinks == null) return;
            if (!TemplateCell(local.transform.position, out _, out int region)) return;
            bool used = BreakUsedIn(region);
            var slot = HudSlot.Make(HudIcon.Wall, "Horn", "hud.maze.break");
            slot.Count = used ? 0 : 1;
            slot.Lit = !used && WallAhead(local, out _, out _, out _);
            into.Add(slot);
        }

        public override void FillHudArrows(NetworkPlayer local, List<HudArrow> into)
        {
            if (!local || Out(local) || hudHintLevel == 0 || templateToExit == null) return;
            if (!TemplateCell(local.transform.position, out var cell, out int region)) return;
            into.Add(new HudArrow
            {
                Icon = HudIcon.Finish,
                Position = CellWorld(MapCell(templateExit, region)),
                Team = -1,
                Primary = hudHintLevel == 1,
                OnScreen = true,
            });
            if (hudHintLevel < 2 || cell == templateExit) return;
            into.Add(new HudArrow
            {
                Icon = HudIcon.Gate,
                Position = CellWorld(MapCell(StepDown(cell, templateToExit), region)),
                Team = -1,
                Primary = true,
                OnScreen = true,
            });
        }
    }
}
