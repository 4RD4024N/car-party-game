using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Dev Kütüphane", the labyrinth's fourth look: a grand old library at night. Bookcase walls 4 m high (the camera
    /// hangs just under their tops, so nobody sees over one), parquet, green reading lamps, rolling ladders, floating dust.
    /// Its profile is "rotating shelves": two one-way pivot bookcases per region, the same two walls in all eight.
    /// A pivot stands on a wall the grown maze has closed, so it only ever adds a way: the maze's own passages all stay
    /// two-way, every cell still reaches the exit without a pivot, and no pivot can leave a region unsolvable. One is a
    /// shortcut from the way out to further along; the other leads off the way out, to a longer way home. The push side
    /// says so (brass, lit lamps, chevrons on the floor); the back is just another shelf. The hints and the end-of-round
    /// distances keep to the grown maze. A pivot sits in the mode's wall pieces, so the horn can smash one like any wall.
    /// </summary>
    public partial class LabyrinthMode
    {
        const int LibraryArena = 3;
        const float LibraryWallHeight = 4f, LibraryCameraHeight = 3.85f, LibraryCameraFov = 118f;
        // The maze's numbers in metres: the clear width between two walls, and a wall's face from a cell's middle.
        const float LibraryFace = 3f;
        const float SlabWidth = 5.9f, SlabHeight = 3.9f, SlabThick = 0.5f, HingeInset = 2.65f;

        struct LibraryDoor
        {
            public Vector2Int from, to;
            public int index, hingeSide;
            public bool shortcut;
        }

        readonly List<LibraryDoor> libraryDoors = new();
        readonly Dictionary<NetworkPlayer, HashSet<int>> libraryBotSkips = new(), libraryBotTakes = new();
        int libraryDoorsSeed;
        bool libraryKept;
        float keptWallHeight, keptCameraHeight, keptCameraFov;

        bool IsLibrary => Arena == LibraryArena;

        /// <summary>The lines the mode's text can carry on this map (empty on the others).</summary>
        string MazeLibraryInstructions => IsLibrary ? " Pirinç çerçeveli raflar itince döner, ama tek yönlü: kimi kısa yol, kimi tuzak!" : string.Empty;
        string MazeLibraryStyleSuffix => IsLibrary ? ", döner raflı" : string.Empty;

        static Color MazeLibraryWallColor => new(0.3f, 0.2f, 0.13f);
        static Color MazeLibraryFloorColor => new(0.55f, 0.38f, 0.22f);
        (Color colour, float start, float end) MazeLibraryFog => (new Color(0.07f, 0.06f, 0.1f), fogStart - 1f, fogEnd - 3f);

        /// <summary>The numbers that differ on this map (walls 4 m, the camera just under them): on it, or back to the mode's own.</summary>
        void ApplyMazeLibraryProfile()
        {
            if (!libraryKept)
            {
                libraryKept = true;
                keptWallHeight = wallHeight;
                keptCameraHeight = cameraHeight;
                keptCameraFov = cameraFieldOfView;
            }
            wallHeight = IsLibrary ? LibraryWallHeight : keptWallHeight;
            cameraHeight = IsLibrary ? LibraryCameraHeight : keptCameraHeight;
            cameraFieldOfView = IsLibrary ? LibraryCameraFov : keptCameraFov;
        }

        // ================= Where the pivots go (every machine, from the seed) =================

        /// <summary>The grown maze's own passages, both ways: never the links, which a smashed wall has joined.</summary>
        Dictionary<Vector2Int, List<Vector2Int>> LibraryLinks()
        {
            var links = new Dictionary<Vector2Int, List<Vector2Int>>();
            foreach (var (a, b) in templatePassages)
            {
                Link(links, a, b);
                Link(links, b, a);
            }
            return links;
        }

        static Dictionary<Vector2Int, int> LibraryDistances(Dictionary<Vector2Int, List<Vector2Int>> links, Vector2Int from)
        {
            var distance = new Dictionary<Vector2Int, int> { [from] = 0 };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                if (!links.TryGetValue(cell, out var next)) continue;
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
        /// This seed's two pivots, each a closed inner wall and a direction, chosen from what every machine grew alike
        /// (so they are the same everywhere and after a rebuild). Taking a wall out of the closed ones and making it
        /// one-way changes no passage: whatever a car does, the way out it had is still there.
        /// </summary>
        void PickLibraryDoors()
        {
            if (libraryDoorsSeed == builtSeed && libraryDoors.Count > 0) return;
            libraryDoorsSeed = builtSeed;
            libraryDoors.Clear();
            libraryBotSkips.Clear();
            libraryBotTakes.Clear();
            var random = new System.Random(builtSeed ^ 0x51BF7);
            var links = LibraryLinks();
            var toExit = LibraryDistances(links, templateExit);
            var path = new HashSet<Vector2Int>(templatePath);
            var start = templatePath[0];

            var walls = new List<(Vector2Int from, Vector2Int to, int index)>();
            foreach (var (a, b, index) in InnerWalls())
            {
                if (a == start || b == start || a == templateExit || b == templateExit) continue;
                if (!toExit.ContainsKey(a) || !toExit.ContainsKey(b)) continue;
                walls.Add((a, b, index));
                walls.Add((b, a, index));
            }

            int pathCells = templatePath.Count;
            // A run-up: the passage straight behind the entry, so a car meets the pivot nose first.
            bool RunUp(Vector2Int from, Vector2Int to) => links.TryGetValue(from, out var ways) && ways.Contains(from - (to - from));
            bool OnOrBeside(Vector2Int c) => path.Contains(c) || (links.TryGetValue(c, out var ways) && ways.Any(path.Contains));

            (Vector2Int from, Vector2Int to, int index)? Best(System.Func<(Vector2Int from, Vector2Int to, int index), int> gain, int least, int aim, bool onPathOnly)
            {
                (Vector2Int, Vector2Int, int)? best = null;
                double bestScore = double.MaxValue;
                foreach (var w in walls)
                {
                    int g = gain(w);
                    if (g < least || (onPathOnly && !OnOrBeside(w.from))) continue;
                    if (libraryDoors.Any(d => Far(d.from, w.from) < 3 || Far(d.from, w.to) < 3 || Far(d.to, w.from) < 3 || Far(d.to, w.to) < 3)) continue;
                    double score = Mathf.Abs(g - aim) + (path.Contains(w.from) ? 0.0 : 2.0) - (RunUp(w.from, w.to) ? 1.5 : 0.0) + random.NextDouble() * 0.5;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = (w.from, w.to, w.index);
                    }
                }
                return best;
            }

            void Add((Vector2Int from, Vector2Int to, int index)? pick, bool shortcut)
            {
                if (pick is not { } w) return;
                libraryDoors.Add(new LibraryDoor { from = w.from, to = w.to, index = w.index, shortcut = shortcut, hingeSide = random.Next(2) * 2 - 1 });
                walls.RemoveAll(o => o.index == w.index);
            }

            // The shortcut: nearer the exit by about a third of the way, from the way out if it can be.
            int Gain((Vector2Int from, Vector2Int to, int index) w) => toExit[w.from] - toExit[w.to];
            int shortAim = Mathf.Clamp(pathCells / 3, 5, 20);
            Add(Best(Gain, 3, shortAim, true) ?? Best(Gain, 1, shortAim, false), true);
            // The other: off the way out, further from the exit than it began, but never hopelessly.
            int Loss((Vector2Int from, Vector2Int to, int index) w) => toExit[w.to] - toExit[w.from];
            int lossAim = Mathf.Clamp(pathCells / 3, 6, 16);
            Add(Best(Loss, 4, lossAim, true) ?? Best(Loss, 1, lossAim, false), false);
        }

        static int Far(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);

        // ================= Building it (every machine) =================

        // A point in template cell units, a direction in template axes (MapPoint is linear), into the world of a region.
        Vector3 LibraryWorld(Vector2 point, int region, float y)
        {
            Vector2 p = MapPoint(point, region) * cellSize;
            return center + new Vector3(p.x, y, p.y);
        }

        static Vector3 LibraryDir(Vector2 direction, int region)
        {
            Vector2 p = MapPoint(direction, region);
            return new Vector3(p.x, 0f, p.y);
        }

        static Vector2 CellMiddle(Vector2Int cell) => new(cell.x + 0.5f, cell.y + 0.5f);

        /// <summary>The end of <see cref="BuildWalls"/> on this map: pivots in place of two walls, then the dressing, the light and the safety stops.</summary>
        void BuildMazeLibrary()
        {
            PickLibraryDoors();
            var rig = wallRoot.gameObject.AddComponent<MazeLibraryRig>();
            var links = LibraryLinks();

            var seenPosts = new HashSet<Vector3Int>();
            foreach (var door in libraryDoors)
            {
                if (!wallPieces.TryGetValue(door.index, out var pieces)) pieces = wallPieces[door.index] = new List<GameObject>();
                foreach (var old in pieces)
                {
                    if (!old) continue;
                    old.SetActive(false);
                    if (Application.isPlaying) Destroy(old);
                    else DestroyImmediate(old);
                }
                pieces.Clear();
                for (int region = 0; region < Regions; region++)
                    pieces.Add(BuildPivot(door, region, rig, seenPosts));
            }

            BuildLibraryDressing(links, rig);
            BuildLibraryStops();
            rig.Finish(center);

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(wallRoot, false);
            air.transform.position = center;
            var fog = MazeLibraryFog.colour;
            air.AddComponent<DriftAtmosphere>().Within(HalfSpan * 2.5f).ClearToSky()
                .Configure(new Vector3(58f, -30f, 0f), new Color(0.6f, 0.68f, 1f), 0.38f, fog, 0.002f, fog,
                    new Color(0.26f, 0.28f, 0.42f), new Color(0.38f, 0.3f, 0.22f), new Color(0.18f, 0.13f, 0.1f), 1f);
        }

        // One pivot in one region: a holder at the wall's middle looking the way it opens, the hinge inside it, the slab on
        // the hinge; the stop is the holder's, standing in the doorway while the pivot is shut (the slab swings free of it).
        GameObject BuildPivot(LibraryDoor door, int region, MazeLibraryRig rig, HashSet<Vector3Int> seenPosts)
        {
            Vector2 middle = ((Vector2)door.from + door.to) * 0.5f + Vector2.one * 0.5f;
            Vector2 way = door.to - door.from;
            Vector2 across = new Vector2(-way.y, way.x) * door.hingeSide;
            Vector3 mid = LibraryWorld(middle, region, 0f);
            Vector3 push = LibraryDir(way, region);
            Vector3 side = LibraryDir(across, region);
            var closed = Quaternion.LookRotation(push);

            var holder = new GameObject("LibraryPivot");
            holder.transform.SetParent(wallRoot, false);
            holder.transform.SetPositionAndRotation(mid, closed);
            float hingeX = Vector3.Dot(side, holder.transform.right) >= 0f ? 1f : -1f;

            var hinge = new GameObject("Hinge").transform;
            hinge.SetParent(holder.transform, false);
            hinge.localPosition = new Vector3(hingeX * HingeInset, 0f, 0f);
            ArenaKit.Box(hinge, "Slab", mid + Vector3.up * (SlabHeight * 0.5f + 0.01f), new Vector3(SlabWidth, SlabHeight, SlabThick),
                MazeLibraryWallColor, closed, collider: false, art: "MazeLibraryPivot");

            var stop = new GameObject("Stop");
            stop.transform.SetParent(holder.transform, false);
            stop.transform.SetPositionAndRotation(mid + Vector3.up * 2f, closed);
            var blocker = stop.AddComponent<BoxCollider>();
            blocker.size = new Vector3(cellSize, LibraryWallHeight, 0.6f);

            // The posts at both ends (a wall may end there or not): two regions' pivots can share one on their border.
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 at = mid + side * (s * cellSize * 0.5f);
                if (seenPosts.Add(Vector3Int.RoundToInt(at * 2f)))
                    ArenaKit.Box(holder.transform, "Post", at + Vector3.up * (1.96f - 0.01f), new Vector3(0.88f, 3.92f, 0.88f), MazeLibraryWallColor, closed, art: "MazeLibraryPost");
            }

            // The chevrons before the push side, on the decal rung of the floor.
            ArenaKit.Box(holder.transform, "Mark", mid - push * 2f + Vector3.up * 0.04f, new Vector3(4.6f, 0.02f, 2.6f), new Color(0.88f, 0.69f, 0.19f), closed,
                collider: false, art: "MazeLibraryPivotMark");

            rig.AddDoor(holder, hinge, blocker, mid, push, side, hingeX);
            rig.AddLamp(mid - push * 0.9f + Vector3.up * 3.1f);
            return holder;
        }

        // The lamps, ladders, rugs and dead-end props: chosen in the template (the same places in every region), from the
        // grown maze and the seed only, so a rebuild after a smashed wall comes back the same.
        void BuildLibraryDressing(Dictionary<Vector2Int, List<Vector2Int>> links, MazeLibraryRig rig)
        {
            var random = new System.Random(builtSeed ^ 0x2B1E5);
            var onPath = new HashSet<Vector2Int>(templatePath);
            var doorCells = new HashSet<Vector2Int>();
            var doorEdges = new HashSet<(Vector2Int, Vector2Int)>();
            foreach (var d in libraryDoors)
            {
                doorCells.Add(d.from);
                doorCells.Add(d.to);
                doorEdges.Add((d.from, d.to));
                doorEdges.Add((d.to, d.from));
            }
            var start = templatePath[0];
            Vector2Int[] steps = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

            for (int i = 1; i < Q; i++)
                for (int j = 0; j < i; j++)
                {
                    var cell = new Vector2Int(i, j);
                    if (!links.TryGetValue(cell, out var ways)) continue;

                    // The closed walls of this cell (never a pivot, never the exit's gap).
                    var closedWalls = new List<Vector2Int>();
                    foreach (var s in steps)
                    {
                        if (ways.Contains(cell + s) || doorEdges.Contains((cell, cell + s))) continue;
                        if (cell == templateExit && s == Vector2Int.right) continue;
                        closedWalls.Add(s);
                    }

                    // One thing on a wall at most.
                    if (closedWalls.Count > 0)
                    {
                        var wall = closedWalls[random.Next(closedWalls.Count)];
                        double roll = random.NextDouble();
                        float along = (float)(random.NextDouble() * 2.0 - 1.0);
                        float period = 14f + (float)random.NextDouble() * 12f, phase = (float)random.NextDouble() * Mathf.PI * 2f;
                        if (roll < 0.1) PlaceLadders(cell, wall, period, phase, rig);
                        else if (roll < 0.42) PlaceLamps(cell, wall, along, rig);
                    }

                    // A runner down the middle of some straight corridors.
                    bool straight = ways.Count == 2 && ways[0] - cell == -(ways[1] - cell);
                    bool rugHere = random.NextDouble() < 0.16;
                    if (straight && rugHere && !doorCells.Contains(cell) && cell != start && cell != templateExit)
                    {
                        Vector2 run = ways[0] - cell;
                        for (int region = 0; region < Regions; region++)
                        {
                            Vector3 world = LibraryWorld(CellMiddle(cell), region, 0.025f);
                            Vector3 runWorld = LibraryDir(run, region);
                            // The rug's long side (its X) along the corridor.
                            ArenaKit.Box(wallRoot, "Rug", world, new Vector3(5.4f, 0.02f, 3.2f), new Color(0.48f, 0.13f, 0.14f),
                                Quaternion.LookRotation(Vector3.Cross(runWorld, Vector3.up)), collider: false, art: "MazeLibraryRug");
                        }
                    }
                }

            // Dead ends off the way out: a reading nook, a globe, a giant's pile of books, or just shelves.
            var deadEnds = links.Where(kv => kv.Value.Count == 1 && !onPath.Contains(kv.Key) && kv.Key.x >= 2 && !doorCells.Contains(kv.Key))
                .Select(kv => kv.Key).OrderBy(c => c.x * 97 + c.y).ToList();
            for (int k = 0; k < deadEnds.Count; k++)
            {
                if (k % 4 == 3) continue;
                var cell = deadEnds[k];
                Vector2 open = links[cell][0] - cell;
                for (int region = 0; region < Regions; region++)
                {
                    Vector3 world = LibraryWorld(CellMiddle(cell), region, 0f);
                    Vector3 openWorld = LibraryDir(open, region);
                    var facing = Quaternion.LookRotation(openWorld);
                    if (k % 4 == 0)
                    {
                        Vector3 at = world - openWorld * (LibraryFace - 0.65f);
                        ArenaKit.Box(wallRoot, "Desk", at + Vector3.up * (0.7f - 0.01f), new Vector3(3f, 1.4f, 1.2f), new Color(0.43f, 0.26f, 0.19f), facing, art: "MazeLibraryDesk");
                        rig.AddLamp(at + openWorld * 0.2f + Vector3.up * 1.5f);
                    }
                    else if (k % 4 == 1)
                    {
                        Vector3 at = world - openWorld * 1.6f;
                        ArenaKit.Box(wallRoot, "Globe", at + Vector3.up * (1.08f - 0.01f), new Vector3(1.66f, 2.16f, 1.66f), new Color(0.37f, 0.2f, 0.1f), facing, art: "MazeLibraryGlobeStand");
                        var ball = ArenaKit.Box(wallRoot, "GlobeBall", at + Vector3.up * (1.45f - 0.01f), Vector3.one * 1.2f, new Color(0.18f, 0.27f, 0.41f), facing, collider: false, art: "MazeLibraryGlobeBall");
                        rig.AddBall(ball.transform);
                    }
                    else
                    {
                        ArenaKit.Box(wallRoot, "BookPile", world - openWorld * 1.9f + Vector3.up * (0.6f - 0.01f), new Vector3(1.8f, 1.2f, 1.4f), new Color(0.43f, 0.14f, 0.19f), facing, art: "MazeLibraryBookPile");
                    }
                }
            }
        }

        void PlaceLadders(Vector2Int cell, Vector2Int wall, float period, float phase, MazeLibraryRig rig)
        {
            Vector2 along = new(-wall.y, wall.x);
            for (int region = 0; region < Regions; region++)
            {
                Vector3 inward = LibraryDir(wall, region);
                Vector3 at = LibraryWorld(CellMiddle(cell), region, 0f) + inward * (LibraryFace - 0.275f - 0.02f) + Vector3.up * (1.85f - 0.01f);
                var ladder = ArenaKit.Box(wallRoot, "Ladder", at, new Vector3(1.2f, 3.7f, 0.55f), new Color(0.54f, 0.29f, 0.13f),
                    Quaternion.LookRotation(-inward), collider: false, art: "MazeLibraryLadder");
                rig.AddLadder(ladder.transform, LibraryDir(along, region), period, phase);
            }
        }

        void PlaceLamps(Vector2Int cell, Vector2Int wall, float along, MazeLibraryRig rig)
        {
            Vector2 tangent = new(-wall.y, wall.x);
            for (int region = 0; region < Regions; region++)
            {
                Vector3 inward = LibraryDir(wall, region);
                Vector3 at = LibraryWorld(CellMiddle(cell), region, 0f) + inward * (LibraryFace - 0.275f - 0.02f)
                             + LibraryDir(tangent, region) * along + Vector3.up * 2.725f;
                ArenaKit.Box(wallRoot, "Lamp", at, new Vector3(0.9f, 0.75f, 0.55f), new Color(0.24f, 0.54f, 0.28f),
                    Quaternion.LookRotation(-inward), collider: false, art: "MazeLibraryLamp");
                rig.AddLamp(at - inward * 0.5f - Vector3.up * 0.4f);
            }
        }

        // The 5 m wall round the whole hall beyond the exits (no ramp here, nothing launches), the invisible shell outside
        // the mode's rim, and a lid at the walls' tops: with walls this low, nothing may ever get over one into another
        // region. The camera is not stopped by a collider, it hangs under the lid anyway.
        void BuildLibraryStops()
        {
            float half = HalfSpan + cellSize * 2f;
            int count = Mathf.CeilToInt(half * 2f / 8f);
            float each = half * 2f / count;
            for (int side = 0; side < 4; side++)
            {
                var turn = Quaternion.Euler(0f, side * 90f, 0f);
                Vector3 normal = turn * Vector3.forward;
                Vector3 along = turn * Vector3.right;
                var look = Quaternion.LookRotation(along);
                for (int i = 0; i < count; i++)
                    ArenaKit.Box(wallRoot, "OuterWall", center + normal * half + along * ((i + 0.5f) * each - half) + Vector3.up * (2.5f - 0.01f),
                        new Vector3(1f, 5f, each), MazeLibraryWallColor, look, art: "MazeLibraryOuter");
            }

            float rim = HalfSpan + cellSize * 4f + 1.5f;
            void Stop(string name, Vector3 offset, Vector3 size)
            {
                var go = new GameObject(name);
                go.transform.SetParent(wallRoot, false);
                go.transform.position = center + offset;
                go.AddComponent<BoxCollider>().size = size;
            }
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                Vector3 size = Abs(Vector3.Cross(Vector3.up, normal) * (rim * 2f + 2f) + normal * 2f + Vector3.up * 13f);
                Stop("Shell", normal * (rim + 1f) + Vector3.up * 6.5f, size);
            }
            Stop("Ceiling", Vector3.up * 25.5f, new Vector3(rim * 2f + 4f, 1f, rim * 2f + 4f));
            Stop("Lid", Vector3.up * (LibraryWallHeight + 0.15f + 0.5f), new Vector3(HalfSpan * 2f + 1f, 1f, HalfSpan * 2f + 1f));
        }

        // ================= Bots =================

        /// <summary>
        /// Host: a bot at a shortcut's entry takes it, most of the time (the other pivot leads away, they leave it). Lines
        /// up on the push side first, then drives through. Stuck there too long: it gives that pivot up for the round.
        /// </summary>
        bool MazeLibraryBotDoor(NetworkPlayer bot, Vector2Int cell, int region, out BotGoal goal)
        {
            goal = default;
            if (!IsLibrary || libraryDoors.Count == 0) return false;
            foreach (var door in libraryDoors)
            {
                if (!door.shortcut || door.from != cell || brokenWalls.Contains(door.index)) continue;
                if (!libraryBotSkips.TryGetValue(bot, out var skips)) libraryBotSkips[bot] = skips = new HashSet<int>();
                if (!libraryBotTakes.TryGetValue(bot, out var takes)) libraryBotTakes[bot] = takes = new HashSet<int>();
                if (skips.Contains(door.index)) return false;
                if (!takes.Contains(door.index))
                {
                    if (Random.value < 0.35f)
                    {
                        skips.Add(door.index);
                        return false;
                    }
                    takes.Add(door.index);
                }
                if (Time.time - botCellSince.GetValueOrDefault(bot, Time.time) > 7f)
                {
                    skips.Add(door.index);
                    return false;
                }
                Vector2 middle = ((Vector2)door.from + door.to) * 0.5f + Vector2.one * 0.5f;
                Vector3 mid = LibraryWorld(middle, region, 0f);
                Vector3 push = LibraryDir(door.to - door.from, region);
                Vector3 rel = bot.transform.position - mid;
                Vector3 lineUp = mid - push * 2.8f;
                bool lined = Mathf.Abs(Vector3.Dot(rel, Vector3.Cross(Vector3.up, push))) < 1.8f && Vector3.Dot(bot.transform.forward, push) > 0.55f;
                bool nearLineUp = Vector3.Distance(bot.transform.position, lineUp) < 1.6f;
                goal = lined || nearLineUp
                    ? BotGoal.DriveTo(mid + push * cellSize * 0.5f, lined ? 9f : 5f)
                    : BotGoal.DriveTo(lineUp, 5.5f);
                return true;
            }
            return false;
        }
    }
}
