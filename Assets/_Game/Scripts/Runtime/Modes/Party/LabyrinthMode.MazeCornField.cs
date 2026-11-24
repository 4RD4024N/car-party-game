using System.Collections.Generic;
using System.Linq;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// "Mısır Tarlası": the field's own kind of maze. Grown as one walk that nearly always keeps straight on (long corridors
    /// between walls of corn), with two 3 x 3 clearings per region where the corn lies pressed into a crop circle. In each a
    /// scarecrow stands by the door that leads on toward the exit and looks at it: learn that and a clearing is a place to
    /// get your bearings. Everything comes from the template, so the eight regions stay alike (the race stays fair) and
    /// every cell stays connected (clearings and loops only ever open walls).
    /// </summary>
    public partial class LabyrinthMode
    {
        // How often the walk keeps its heading before a corridor's end (the other maps' "straight" kind: 0.75), a
        // corridor's length in cells, how many dead ends open into loops, and what a maze must have to be kept.
        const double CornFieldKeepStraight = 0.95;
        const int CornFieldRunMin = 4, CornFieldRunMax = 8;
        const float CornFieldLoopShare = 0.1f;
        const int CornFieldAttempts = 12, CornFieldMinPath = 32, CornFieldMinTurns = 6;
        const int ClearingCells = 3;

        // The lower corners of this maze's clearings (template cells), the one nearer the middle first.
        readonly List<Vector2Int> cornFieldClearings = new();

        /// <summary>A line for the mode's instructions on this map.</summary>
        string CornFieldTip => Arena == CornArena ? " Meydandaki korkuluk doğru çıkışa bakar." : string.Empty;

        /// <summary>
        /// In <see cref="GenerateTemplate"/>: on this map grows the field's maze (true: nothing more to do). A maze grown for
        /// another look is grown again in <see cref="BuildMap"/>, see <see cref="MazeTempleDoorEnsureGrown"/>.
        /// </summary>
        bool CornFieldTemplate(int seed)
        {
            if (Arena != CornArena) return false;
            GrowCornField(seed);
            return true;
        }

        void GrowCornField(int seed)
        {
            // A dull one (the odd walk that goes straight along two sides to the exit) is grown again, from the same random
            // numbers going on, so every machine ends on the same maze.
            var random = new System.Random(seed);
            for (int attempt = 0; attempt < CornFieldAttempts; attempt++)
            {
                GrowCornFieldOnce(random);
                if (templatePath.Count >= CornFieldMinPath && Turns(templatePath) >= CornFieldMinTurns) break;
            }
        }

        static int Turns(List<Vector2Int> path)
        {
            int turns = 0;
            for (int i = 2; i < path.Count; i++)
                if (path[i] - path[i - 1] != path[i - 1] - path[i - 2]) turns++;
            return turns;
        }

        void GrowCornFieldOnce(System.Random random)
        {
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

            Style = MazeStyle.Straight;
            LoopShare = CornFieldLoopShare;
            RoomCount = 2;

            PickClearings(random);
            var clearingOf = new Dictionary<Vector2Int, Vector2Int>();
            foreach (var corner in cornFieldClearings)
                foreach (var c in ClearingCellsOf(corner))
                    clearingOf[c] = corner;
            int NewRun() => CornFieldRunMin + random.Next(CornFieldRunMax - CornFieldRunMin + 1);

            // The long corridors: one walk over every cell of the region, backing up at dead ends; a corridor runs on for
            // some cells (it would otherwise run along two sides to the exit), then turns where it can. A clearing the walk
            // walks into is one step of it: opened whole, and the walk goes on from any side of it. That way a clearing joins
            // the maze's branches like any fork and never makes a short cut past the long way round.
            var visited = new HashSet<Vector2Int> { start };
            var stack = new Stack<(Vector2Int cell, Vector2Int heading, int run, int runEnd)>();
            stack.Push((start, Vector2Int.right, 1, NewRun()));
            while (stack.Count > 0)
            {
                var (cell, heading, run, runEnd) = stack.Peek();
                var options = steps.Where(s => InRegion(cell + s) && !visited.Contains(cell + s)).ToList();
                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }
                var turns = options.Where(s => s != heading).ToList();
                bool straight = options.Contains(heading) && (run < runEnd || turns.Count == 0)
                                && (turns.Count == 0 || random.NextDouble() < CornFieldKeepStraight);
                var step = straight ? heading : turns[random.Next(turns.Count)];
                var next = cell + step;
                Connect(cell, next);
                if (clearingOf.TryGetValue(next, out var entered))
                {
                    var cells = ClearingCellsOf(entered).ToList();
                    foreach (var c in cells)
                    {
                        visited.Add(c);
                        if (cells.Contains(c + Vector2Int.right)) Connect(c, c + Vector2Int.right);
                        if (cells.Contains(c + Vector2Int.up)) Connect(c, c + Vector2Int.up);
                    }
                    // The walk goes on from where it came in, then backs up through the others in a random order.
                    cells.Remove(next);
                    for (int i = cells.Count - 1; i > 0; i--)
                    {
                        int k = random.Next(i + 1);
                        (cells[i], cells[k]) = (cells[k], cells[i]);
                    }
                    foreach (var c in cells) stack.Push((c, step, 1, NewRun()));
                    stack.Push((next, step, 1, NewRun()));
                    continue;
                }
                visited.Add(next);
                stack.Push(step == heading ? (next, step, run + 1, runEnd) : (next, step, 1, NewRun()));
            }

            // A few loops.
            foreach (var cell in links.Keys.ToList())
            {
                if (links[cell].Count != 1 || random.NextDouble() >= LoopShare) continue;
                var others = steps.Select(s => cell + s).Where(n => InRegion(n) && !links[cell].Contains(n)).ToList();
                if (others.Count > 0) Connect(cell, others[random.Next(others.Count)]);
            }

            // The exit, as on every map: the cell on the outer side furthest from the start along the maze.
            var fromStart = Distances(start);
            templateExit = Enumerable.Range(0, Q - 1).Select(j => new Vector2Int(Q - 1, j))
                .OrderByDescending(c => fromStart.GetValueOrDefault(c, -1)).First();
            templatePath = new List<Vector2Int>();
            for (var c = templateExit; ; c = StepDown(c, fromStart))
            {
                templatePath.Add(c);
                if (c == start) break;
            }
            templatePath.Reverse();
            templateToExit = Distances(templateExit);
        }

        static IEnumerable<Vector2Int> ClearingCellsOf(Vector2Int corner)
        {
            for (int dx = 0; dx < ClearingCells; dx++)
                for (int dy = 0; dy < ClearingCells; dy++)
                    yield return corner + new Vector2Int(dx, dy);
        }

        // One clearing in the inner half of the region, one in the outer, at least two cells between them. Never in the
        // outermost column (the exit's cell and its mark stay out of them), nor at the start.
        void PickClearings(System.Random random)
        {
            cornFieldClearings.Clear();
            Vector2Int Pick(int fromX, int toX)
            {
                int x = fromX + random.Next(toX - fromX + 1);
                return new Vector2Int(x, random.Next(x - ClearingCells + 1)); // y + 2 < x: all three rows in the region
            }
            int spareCells = Q - 15; // larger mazes spread them further
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var inner = Pick(3, 6);
                var outer = Pick(8 + spareCells, 11 + spareCells);
                if (outer.x - inner.x - ClearingCells < 2 && Mathf.Abs(outer.y - inner.y) - ClearingCells < 2) continue;
                cornFieldClearings.Add(inner);
                cornFieldClearings.Add(outer);
                return;
            }
            cornFieldClearings.Add(new Vector2Int(3, 0));
            cornFieldClearings.Add(new Vector2Int(9 + spareCells, 4));
        }

        // A point of the template (in cell units, as MapPoint takes it) in the world, on the floor.
        Vector3 TemplateWorld(Vector2 point, int region)
        {
            Vector2 p = MapPoint(point, region);
            return center + new Vector3(p.x, 0f, p.y) * cellSize;
        }

        // The cell of a clearing nearest the exit along the maze, and the point of the door out of it (template units).
        Vector2 ClearingDoor(Vector2Int corner)
        {
            var best = corner;
            int bestDistance = int.MaxValue;
            foreach (var c in ClearingCellsOf(corner))
            {
                int d = templateToExit.GetValueOrDefault(c, int.MaxValue);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            var next = StepDown(best, templateToExit);
            return new Vector2(best.x + next.x + 1f, best.y + next.y + 1f) * 0.5f;
        }

        /// <summary>This map's dressing (<see cref="ThemeDecor"/>): bales and crates in dead ends, the clearings, its light.</summary>
        void CornFieldDecor()
        {
            var onPath = new HashSet<Vector2Int>(templatePath ?? new List<Vector2Int>());
            var deadEnds = templateLinks.Where(kv => kv.Value.Count == 1 && !onPath.Contains(kv.Key) && kv.Key.x >= 2)
                .Select(kv => kv.Key).OrderBy(c => c.x * 97 + c.y).ToList();
            for (int k = 0; k < deadEnds.Count; k += 2)
            {
                var cell = deadEnds[k];
                var open = templateLinks[cell][0] - cell;
                for (int region = 0; region < Regions; region++)
                {
                    Vector3 world = CellWorld(MapCell(cell, region));
                    var openWorld = CellWorld(MapCell(cell + open, region)) - world;
                    Vector3 back = -openWorld.normalized * (cellSize * 0.22f);
                    var facing = Quaternion.LookRotation(openWorld.normalized);
                    if (k % 4 == 0)
                        ArenaKit.Box(wallRoot, "HayBale", world + back + Vector3.up * 1.3f, new Vector3(2.2f, 2.6f, 2.2f), new Color(0.86f, 0.72f, 0.36f),
                            facing * Quaternion.Euler(90f, 0f, 0f), art: "RedLightHayBale");
                    else
                        ArenaKit.Box(wallRoot, "CobCrate", world + back + Vector3.up * 0.81f, new Vector3(2.4f, 1.64f, 2.4f), new Color(0.6f, 0.44f, 0.25f),
                            facing, art: "MazeCornFieldCrate");
                }
            }

            var rig = new GameObject("CornFieldRig").AddComponent<MazeCornFieldRig>();
            rig.transform.SetParent(wallRoot, false);
            for (int c = 0; c < cornFieldClearings.Count; c++)
                BuildClearing(cornFieldClearings[c], c, rig);

            var air = new GameObject("Atmosphere");
            air.transform.SetParent(wallRoot, false);
            air.transform.position = center;
            // The shared golden hour (docs/MapRevision/ART_BIBLE.md §1), the sun kept low in the west over the corn. The
            // maze's own close fog (ThemeFog, linear) is the labyrinth's game and stays as the mode sets it.
            air.AddComponent<DriftAtmosphere>().Within(HalfSpan * 2.5f).ClearToSky().UsePreset(MapLookPreset.GoldenHour, new MapLookTweak
            {
                OverrideSunYaw = true, SunYaw = -60f, Tint = ThemeFog.colour, TintAmount = 0.15f,
            });
        }

        // The crop circle's size, its height over the floor; the scarecrow's; the post a car can hit (the model has no
        // collider: its arms and hat are overhead). The post stands where four cells meet, off every line between cell
        // centres, so a bot crossing the clearing passes it.
        static readonly Vector3 CircleSize = new(19.6f, 0.12f, 19.6f);
        const float CircleLift = 0.03f;
        static readonly Vector3 ScarecrowSize = new(5.4f, 6.2f, 2f);
        static readonly Vector3 ScarecrowPost = new(0.7f, 5f, 0.7f);
        // Crows: over the head of the scarecrow, under the camera, and inside the clearing's walls.
        const float CrowHeight = 6.6f, CrowOrbit = 7.4f, CrowSpeed = 0.55f;
        const int CrowsPerClearing = 3;

        void BuildClearing(Vector2Int corner, int which, MazeCornFieldRig rig)
        {
            string circleArt = which == 0 ? "MazeCornFieldCircle" : "MazeCornFieldCircleB";
            string scarecrowArt = which == 0 ? "MazeCornFieldScarecrow" : "MazeCornFieldScarecrowBlue";
            Vector2 middle = new(corner.x + ClearingCells * 0.5f, corner.y + ClearingCells * 0.5f);
            Vector2 door = ClearingDoor(corner);
            Vector2 toDoor = door - middle;
            // On the door's side of the middle: half a cell off both ways.
            Vector2 stand = middle + new Vector2(toDoor.x >= 0f ? 0.5f : -0.5f, toDoor.y >= 0f ? 0.5f : -0.5f);

            for (int region = 0; region < Regions; region++)
            {
                Vector3 mid = TemplateWorld(middle, region);
                ArenaKit.Box(wallRoot, "CropCircle", mid + Vector3.up * (CircleLift + CircleSize.y * 0.5f), CircleSize, new Color(0.86f, 0.74f, 0.42f),
                    collider: false, art: circleArt);

                Vector3 foot = TemplateWorld(stand, region);
                var look = ArenaKit.Flat(TemplateWorld(door, region) - foot);
                var pivot = new GameObject("Scarecrow").transform;
                pivot.SetParent(wallRoot, false);
                pivot.position = foot + Vector3.down * 0.01f;
                ArenaKit.Box(pivot, "ScarecrowModel", pivot.position + Vector3.up * ScarecrowSize.y * 0.5f, ScarecrowSize, new Color(0.45f, 0.35f, 0.2f),
                    look, collider: false, art: scarecrowArt);
                rig.AddSway(pivot);

                var post = new GameObject("ScarecrowPost").AddComponent<BoxCollider>();
                post.transform.SetParent(wallRoot, false);
                post.transform.position = foot + Vector3.up * ScarecrowPost.y * 0.5f;
                post.size = ScarecrowPost;

                // The flock: each region's own direction is only looks, nothing touches them.
                float direction = region % 2 == 0 ? 1f : -1f;
                for (int i = 0; i < CrowsPerClearing; i++)
                    rig.AddCrow(BuildCrow(mid), mid, CrowHeight + i * 0.2f, CrowOrbit - i * 0.5f, direction * CrowSpeed, i * 2.1f + region);
            }
        }

        // A crow: the body and the wings under one root, the root turned as it flies.
        (Transform root, Transform wings) BuildCrow(Vector3 at)
        {
            var root = new GameObject("Crow").transform;
            root.SetParent(wallRoot, false);
            root.position = at;
            var black = new Color(0.12f, 0.12f, 0.14f);
            ArenaKit.Box(root, "Body", at, MazeCornFieldRig.CrowBody, black, collider: false, art: "MazeCornFieldCrow");
            var wings = ArenaKit.Box(root, "Wings", at, MazeCornFieldRig.CrowWings, black, collider: false, art: "MazeCornFieldCrowWing");
            return (root, wings.transform);
        }
    }
}
