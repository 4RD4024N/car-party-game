using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>"Antik Tapınak" as a temple of chambers (docs/MapPlan.md 3.14): the octant is cut into 2 x 2 rooms and three-cell alcoves along the diagonal,
    /// joined by single-cell doorways. A few of them (<see cref="MazeTempleDoors"/>) have posts and a sliding stone door shut on the round's clock (<see cref="MazeTempleDoorRig"/>), two sets never shut together;
    /// the rest are plain gaps in the wall. Doors do not change the maze's links: hints and distances are the way through the doors.
    /// Rooms by a door hold floor clocks, the others braziers clear of the bots' lines, and pools; flat pieces lie on the height ladder</summary>
    public partial class LabyrinthMode
    {
        struct MazeTempleGate
        {
            public Vector2Int a, b;           // the doorway's two cells (a the lower)
            public Vector2Int pocketA, pocketB; // the same wall's solid cells: the door's pocket
            public bool door;
            public int set;
        }

        enum MazeTempleRoomKind { Clock, Brazier, Pool }

        const int MazeTempleLoops = 3;
        // stone doors of a region, and how many of them stand on the way out (owner, 2026-12-26: a quarter of the 17 or so there were)
        const int MazeTempleDoors = 4, MazeTempleDoorsOnWay = 2;
        const float MazeTempleSlabHeight = 13.5f, MazeTempleSlabThickness = 0.4f, MazeTemplePostWidth = 1.3f, MazeTemplePostHeight = 14.4f;
        const float MazeTempleFlatFoot = 0.015f;

        readonly List<MazeTempleGate> mazeTempleGates = new();
        readonly List<(Vector2 middle, MazeTempleRoomKind kind)> mazeTempleRooms = new();
        MazeTempleDoorRig mazeTempleRig;
        // the arena the template was last grown for: a client may hear the seed before the map's change (see EnsureGrown)
        int mazeGrownForArena = -1;

        static readonly Vector2Int[] MazeTempleSteps = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        /// <summary>First in <see cref="GenerateTemplate"/>: grows the chambers (true: done); other arenas only note which arena it is for (false)</summary>
        bool MazeTempleDoorGenerate(int seed)
        {
            mazeGrownForArena = Arena;
            mazeTempleGates.Clear();
            mazeTempleRooms.Clear();
            if (Arena != TempleArena || (Q - 1) % 2 != 0) return false;

            var random = new System.Random(seed);
            templatePassages = new List<(Vector2Int, Vector2Int)>();
            var links = templateLinks = new Dictionary<Vector2Int, List<Vector2Int>>();
            void Connect(Vector2Int a, Vector2Int b)
            {
                if (links.TryGetValue(a, out var known) && known.Contains(b)) return;
                templatePassages.Add((a, b));
                Link(links, a, b);
                Link(links, b, a);
            }

            // inside the blocks every wall is gone; block (u, v), u >= v, holds cells x = 2u + 1, 2u + 2 and y = 2v, 2v + 1
            // that are in the region (four in a room, u > v; three in an alcove, u == v)
            int blocks = (Q - 1) / 2;
            for (int u = 0; u < blocks; u++)
                for (int v = 0; v <= u; v++)
                    for (int x = 2 * u + 1; x <= 2 * u + 2; x++)
                        for (int y = 2 * v; y <= 2 * v + 1; y++)
                        {
                            var c = new Vector2Int(x, y);
                            if (!InRegion(c)) continue;
                            if (x < 2 * u + 2 && InRegion(c + Vector2Int.right)) Connect(c, c + Vector2Int.right);
                            if (y < 2 * v + 1 && InRegion(c + Vector2Int.up)) Connect(c, c + Vector2Int.up);
                        }

            bool IsBlock(Vector2Int b) => b.x >= 0 && b.x < blocks && b.y >= 0 && b.y <= b.x;

            // one cell of the wall between blocks, the other its pocket
            void Gate(Vector2Int from, Vector2Int to)
            {
                var low = from.x < to.x || from.y < to.y ? from : to;
                var east = from.x != to.x;
                var pairs = new (Vector2Int a, Vector2Int b)[2];
                for (int k = 0; k < 2; k++)
                    pairs[k] = east
                        ? (new Vector2Int(2 * low.x + 2, 2 * low.y + k), new Vector2Int(2 * low.x + 3, 2 * low.y + k))
                        : (new Vector2Int(2 * low.x + 1 + k, 2 * low.y + 1), new Vector2Int(2 * low.x + 1 + k, 2 * low.y + 2));
                int pick = random.Next(2);
                var (a, b) = pairs[pick];
                var (pa, pb) = pairs[1 - pick];
                Connect(a, b);
                mazeTempleGates.Add(new MazeTempleGate { a = a, b = b, pocketA = pa, pocketB = pb });
            }

            var start = new Vector2Int(1, 0);
            var seen = new HashSet<Vector2Int> { Vector2Int.zero };
            var joined = new HashSet<(Vector2Int, Vector2Int)>();
            var stack = new Stack<Vector2Int>();
            stack.Push(Vector2Int.zero);
            while (stack.Count > 0)
            {
                var block = stack.Peek();
                var options = MazeTempleSteps.Select(s => block + s).Where(n => IsBlock(n) && !seen.Contains(n)).ToList();
                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }
                var next = options[random.Next(options.Count)];
                seen.Add(next);
                joined.Add((block, next));
                joined.Add((next, block));
                Gate(block, next);
                stack.Push(next);
            }
            int treeGates = mazeTempleGates.Count;

            // loops, so a shut door can be gone round
            var spare = new List<(Vector2Int a, Vector2Int b)>();
            for (int u = 0; u < blocks; u++)
                for (int v = 0; v <= u; v++)
                {
                    var b = new Vector2Int(u, v);
                    foreach (var n in new[] { b + Vector2Int.right, b + Vector2Int.up })
                        if (IsBlock(n) && !joined.Contains((b, n))) spare.Add((b, n));
                }
            for (int i = 0; i < MazeTempleLoops && spare.Count > 0; i++)
            {
                int k = random.Next(spare.Count);
                Gate(spare[k].a, spare[k].b);
                spare.RemoveAt(k);
            }

            var rooms = new List<Vector2>();
            for (int u = 1; u < blocks; u++)
                for (int v = 0; v < u; v++)
                    rooms.Add(new Vector2(2 * u + 2, 2 * v + 1));
            for (int i = rooms.Count - 1; i > 0; i--)
            {
                int k = random.Next(i + 1);
                (rooms[i], rooms[k]) = (rooms[k], rooms[i]);
            }
            Style = MazeStyle.Winding;
            LoopShare = 0.15f;
            RoomCount = rooms.Count;

            var distance = Distances(start);
            templateExit = Enumerable.Range(0, Q - 1).Select(j => new Vector2Int(Q - 1, j))
                .OrderByDescending(c => distance.GetValueOrDefault(c, -1)).First();
            templateToExit = Distances(templateExit);
            templatePath = new List<Vector2Int> { start };
            for (var c = start; c != templateExit;)
            {
                var n = StepDown(c, templateToExit);
                if (n == c) break;
                templatePath.Add(n);
                c = n;
            }
            PickMazeTempleDoors(random, treeGates);

            // the clock tells when the doors shut: it lies beside them
            bool ByDoor(Vector2 room) => mazeTempleGates.Any(g => g.door && new[] { g.a, g.b }
                .Any(c => Mathf.Abs(c.x + 0.5f - room.x) < 1f && Mathf.Abs(c.y + 0.5f - room.y) < 1f));
            int others = 0;
            foreach (var room in rooms)
            {
                if (ByDoor(room)) mazeTempleRooms.Add((room, MazeTempleRoomKind.Clock));
                else if (++others % 3 != 0) mazeTempleRooms.Add((room, others % 3 == 1 ? MazeTempleRoomKind.Brazier : MazeTempleRoomKind.Pool));
            }
            return true;
        }

        // spread out: the ones on the way out as far apart as they come, the rest elsewhere; the two sets by turns
        void PickMazeTempleDoors(System.Random random, int treeGates)
        {
            bool OnWay(MazeTempleGate g)
            {
                for (int i = 1; i < templatePath.Count; i++)
                    if ((templatePath[i - 1], templatePath[i]) is var step && (step == (g.a, g.b) || step == (g.b, g.a))) return true;
                return false;
            }
            var all = Enumerable.Range(0, treeGates).ToList();
            var way = all.Where(i => OnWay(mazeTempleGates[i])).OrderBy(i => templatePath.IndexOf(mazeTempleGates[i].a)).ToList();
            var rest = all.Except(way).OrderBy(_ => random.Next()).ToList();
            var picked = new List<int>();
            for (int k = 1; k <= MazeTempleDoorsOnWay && way.Count > 0; k++)
            {
                int i = way[Mathf.Clamp(Mathf.RoundToInt(way.Count * k / (MazeTempleDoorsOnWay + 1f)), 0, way.Count - 1)];
                if (!picked.Contains(i)) picked.Add(i);
            }
            bool Near(int i, float apart) => picked.Any(p => Vector2Int.Distance(mazeTempleGates[p].a, mazeTempleGates[i].a) < apart);
            foreach (float apart in new[] { 5f, 3f, 0.5f })
                foreach (int i in rest)
                    if (picked.Count < MazeTempleDoors && !picked.Contains(i) && !Near(i, apart)) picked.Add(i);
            for (int k = 0; k < picked.Count; k++)
            {
                var gate = mazeTempleGates[picked[k]];
                gate.door = true;
                gate.set = k % 2;
                mazeTempleGates[picked[k]] = gate;
            }
        }

        /// <summary>In <see cref="BuildMap"/> before the walls: seed and map change reach a client separately, so the template is grown again here</summary>
        void MazeTempleDoorEnsureGrown()
        {
            if (builtSeed == 0 || mazeGrownForArena == Arena) return;
            GenerateTemplate(builtSeed);
            brokenWalls.Clear();
        }

        /// <summary>In <see cref="ThemeDecor"/>: dresses the chambers, builds doors and light; false when not a template of chambers</summary>
        bool MazeTempleDoorDecor()
        {
            if (Arena != TempleArena || mazeTempleGates.Count == 0) return false;

            var rigObject = new GameObject("TempleDoors");
            rigObject.transform.SetParent(wallRoot, false);
            mazeTempleRig = rigObject.AddComponent<MazeTempleDoorRig>();
            mazeTempleRig.Configure(this, brokenWalls, cellSize);

            var posts = new HashSet<Vector2Int>();
            foreach (var gate in mazeTempleGates.Where(g => g.door))
                for (int region = 0; region < Regions; region++)
                    MazeTempleGateParts(gate, region, posts);

            foreach (var (middle, kind) in mazeTempleRooms)
                for (int region = 0; region < Regions; region++)
                    MazeTempleRoomParts(middle, kind, region);

            MazeTempleDeadEnds();
            MazeTempleShell();

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(wallRoot, false);
            air.transform.position = center;
            var fog = ThemeFog;
            air.AddComponent<DriftAtmosphere>().Within(HalfSpan * 2.5f).ClearToSky()
                .Configure(new Vector3(66f, 32f, 0f), new Color(1f, 0.87f, 0.68f), 1.25f, fog, 0.002f, fog,
                    new Color(0.44f, 0.5f, 0.62f), new Color(0.56f, 0.5f, 0.42f), new Color(0.34f, 0.27f, 0.2f), 1f);
            return true;
        }

        Vector3 MazeTemplePoint(Vector2 template, int region)
        {
            Vector2 p = MapPoint(template, region) * cellSize;
            return center + new Vector3(p.x, 0f, p.y);
        }

        static Vector2 MazeTempleEdgeMiddle(Vector2Int a, Vector2Int b) => ((Vector2)a + b) * 0.5f + Vector2.one * 0.5f;

        // a doorway with a door, in one region: two posts (shared across regions and doorways), the threshold, the slab and two warning strips
        void MazeTempleGateParts(in MazeTempleGate gate, int region, HashSet<Vector2Int> posts)
        {
            Vector3 middle = MazeTemplePoint(MazeTempleEdgeMiddle(gate.a, gate.b), region);
            Vector3 pocket = MazeTemplePoint(MazeTempleEdgeMiddle(gate.pocketA, gate.pocketB), region);
            Vector3 toPocket = (pocket - middle).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, toPocket);
            var turn = Quaternion.LookRotation(toPocket);

            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 at = middle + toPocket * (end * cellSize * 0.5f);
                var key = new Vector2Int(Mathf.RoundToInt((at.x - center.x) * 2f), Mathf.RoundToInt((at.z - center.z) * 2f));
                if (!posts.Add(key)) continue;
                ArenaKit.Box(wallRoot, "DoorPost", at + Vector3.up * (MazeTemplePostHeight * 0.5f - 0.01f),
                    new Vector3(MazeTemplePostWidth, MazeTemplePostHeight, MazeTemplePostWidth), new Color(0.74f, 0.71f, 0.64f), art: Kit("DoorPost"));
            }

            // two doorways square to each other at one corner overlap thresholds' corners: one a little higher
            float lift = Mathf.Abs(toPocket.x) > 0.5f ? 0.012f : 0f;
            ArenaKit.Box(wallRoot, "DoorSill", middle + Vector3.up * (MazeTempleFlatFoot + lift + 0.025f), new Vector3(1.8f, 0.05f, 5.7f),
                new Color(0.66f, 0.62f, 0.55f), turn, collider: false, art: Kit("DoorSill"));

            float slabY = MazeTempleSlabHeight * 0.5f - 0.01f;
            float slabLength = cellSize + 0.2f;
            var slab = ArenaKit.Box(wallRoot, "DoorSlab", pocket + Vector3.up * slabY, new Vector3(MazeTempleSlabThickness, MazeTempleSlabHeight, slabLength),
                new Color(0.27f, 0.27f, 0.29f), turn, art: gate.set == 0 ? Kit("DoorSlabA") : Kit("DoorSlabB"));

            var glows = new Renderer[2];
            for (int side = 0; side < 2; side++)
            {
                // over the threshold's bronze strips (top at +0.065 + lift)
                Vector3 at = middle + across * (side == 0 ? 0.675f : -0.675f) + Vector3.up * (0.077f + lift);
                var strip = ArenaKit.Box(wallRoot, "DoorGlow", at, new Vector3(0.15f, 0.02f, 5.4f), Color.white, turn, collider: false);
                var renderer = strip.GetComponent<Renderer>();
                renderer.sharedMaterial = mazeTempleRig.GlowOf(gate.set);
                glows[side] = renderer;
            }
            mazeTempleRig.AddDoor(slab, middle + Vector3.up * slabY, toPocket, gate.set, WallIndex(gate.pocketA, gate.pocketB), glows);
        }

        void MazeTempleRoomParts(Vector2 middle, MazeTempleRoomKind kind, int region)
        {
            Vector3 at = MazeTemplePoint(middle, region);
            switch (kind)
            {
                case MazeTempleRoomKind.Clock:
                    ArenaKit.Box(wallRoot, "DoorClock", at + Vector3.up * (MazeTempleFlatFoot + 0.03f), new Vector3(6.4f, 0.06f, 6.4f),
                        new Color(0.27f, 0.27f, 0.29f), collider: false, art: Kit("Dial"));
                    var needle = ArenaKit.Box(wallRoot, "DoorClockNeedle", at + Vector3.up * (MazeTempleFlatFoot + 0.08f), new Vector3(0.7f, 0.03f, 5.6f),
                        new Color(0.85f, 0.7f, 0.15f), collider: false, art: Kit("Needle"));
                    mazeTempleRig.AddNeedle(needle.transform);
                    break;
                case MazeTempleRoomKind.Brazier:
                    // room's very middle: 2 m wide, bots' lines pass 3.5 m from it
                    ArenaKit.Box(wallRoot, "Brazier", at + Vector3.up * 1.19f, new Vector3(2f, 2.4f, 2f), new Color(0.54f, 0.42f, 0.18f), art: Kit("Brazier"));
                    Vector3 foot = at + Vector3.up * 2.3f;
                    var flame = ArenaKit.Box(wallRoot, "BrazierFlame", foot + Vector3.up * 0.7f, new Vector3(1f, 1.4f, 1f), new Color(1f, 0.45f, 0.1f),
                        collider: false, art: Kit("Flame"));
                    var lightObject = new GameObject("BrazierLight");
                    lightObject.transform.SetParent(wallRoot, false);
                    lightObject.transform.position = at + Vector3.up * 3.6f;
                    var light = lightObject.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 14f;
                    light.color = new Color(1f, 0.6f, 0.28f);
                    light.shadows = LightShadows.None;
                    light.enabled = false;
                    mazeTempleRig.AddFlame(flame.transform, foot, light);
                    break;
                default:
                    ArenaKit.Box(wallRoot, "Pool", at + Vector3.up * (MazeTempleFlatFoot + 0.04f), new Vector3(8f, 0.08f, 8f),
                        new Color(0.29f, 0.65f, 0.56f), collider: false, art: Kit("Pool"));
                    break;
            }
        }

        void MazeTempleDeadEnds()
        {
            var onPath = new HashSet<Vector2Int>(templatePath ?? new List<Vector2Int>());
            var count = new Dictionary<Vector2Int, Vector2Int>();
            var ways = new Dictionary<Vector2Int, int>();
            foreach (var (a, b) in templatePassages)
            {
                ways[a] = ways.GetValueOrDefault(a) + 1;
                ways[b] = ways.GetValueOrDefault(b) + 1;
                count[a] = b;
                count[b] = a;
            }
            var ends = ways.Where(kv => kv.Value == 1 && !onPath.Contains(kv.Key) && kv.Key.x >= 2).Select(kv => kv.Key)
                .OrderBy(c => c.x * 97 + c.y).ToList();
            for (int k = 0; k < ends.Count; k++)
            {
                var cell = ends[k];
                var open = count[cell];
                for (int region = 0; region < Regions; region++)
                {
                    Vector3 world = CellWorld(MapCell(cell, region));
                    Vector3 toOpen = (CellWorld(MapCell(open, region)) - world).normalized;
                    Vector3 back = -toOpen * (cellSize * 0.22f);
                    var facing = Quaternion.LookRotation(toOpen);
                    switch (k % 3)
                    {
                        case 0:
                            ArenaKit.Box(wallRoot, "Treasure", world + back + Vector3.up * 0.59f, new Vector3(2.6f, 1.2f, 2.6f), new Color(0.85f, 0.7f, 0.15f),
                                facing, art: Kit("Treasure"));
                            break;
                        case 1:
                            ArenaKit.Box(wallRoot, "Statue", world + back + Vector3.up * 2f, new Vector3(2f, 4f, 2f), new Color(0.27f, 0.27f, 0.29f),
                                facing, art: Kit("Statue"));
                            break;
                        default:
                            ArenaKit.Box(wallRoot, "Urn", world + back + Vector3.up * 0.8f, new Vector3(1.2f, 1.6f, 1.2f), new Color(0.77f, 0.42f, 0.27f),
                                facing, art: Kit("Urn"));
                            break;
                    }
                }
            }
        }

        // invisible shell behind the low rim
        void MazeTempleShell()
        {
            float rim = HalfSpan + cellSize * 4f;
            float span = rim * 2f + 4f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                bool alongX = Mathf.Abs(normal.z) > 0.5f;
                var box = ArenaKit.Box(wallRoot, "Shell", center + normal * (rim + 1f) + Vector3.up * 6f,
                    alongX ? new Vector3(span, 12f, 1f) : new Vector3(1f, 12f, span), Color.black);
                box.GetComponent<Renderer>().enabled = false;
            }
        }

        /// <summary>Round's clock for the doors; false when no round runs: all open</summary>
        internal bool MazeTempleDoorClock(out float elapsed)
        {
            elapsed = 0f;
            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || gm.Mode != this || gm.State != GameState.Playing || roundTimeLimit <= 0f) return false;
            float left = gm.RoundTimeRemaining;
            if (left <= 0f) return false;
            elapsed = Mathf.Max(0f, roundTimeLimit - left);
            return true;
        }

        /// <summary>For bots (<see cref="GetBotGoal"/>): the way a to neighbour b goes through a shut or closing door: wait</summary>
        bool MazeTempleDoorShut(Vector2Int a, Vector2Int b)
        {
            if (Arena != TempleArena || !mazeTempleRig) return false;
            foreach (var gate in mazeTempleGates)
            {
                if (!gate.door || !((gate.a == a && gate.b == b) || (gate.a == b && gate.b == a))) continue;
                return !brokenWalls.Contains(WallIndex(gate.pocketA, gate.pocketB)) && mazeTempleRig.SetBlocks(gate.set);
            }
            return false;
        }
    }
}
