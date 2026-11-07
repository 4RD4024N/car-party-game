using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A bot's map of an arena, made by looking at it: a grid of cells over the area, each one drivable when there is
    /// ground under it (near the arena's floor, not too steep) and room for a car above it - nothing fixed there, the
    /// cars and the props that get knocked about don't count. Neighbours are linked unless the ground steps too far
    /// between them (a drop, a ledge). Bots route over it (A*, kept off the walls where they can be) and drive
    /// straight between the furthest points they can see along the way.
    /// Built once per round on the host (<see cref="For"/>); the modes whose floor changes as they go leave it out
    /// (<see cref="GameMode.BotsUseGrid"/>).
    /// </summary>
    public sealed class BotGrid
    {
        const int MaxSide = 200;          // cells along a side at most (the cells grow on a bigger area)
        const float CarRadius = 0.95f;     // the room a car needs, sideways
        const float StepUp = 1.1f;         // m the ground may rise or fall between two neighbouring cells
        const float FloorBand = 6f;        // m above or below the arena's floor that still counts as its floor
        static readonly RaycastHit[] Hits = new RaycastHit[24];
        static readonly Collider[] Overlaps = new Collider[16];

        readonly Vector3 origin;           // the corner cell's centre (its height unused)
        readonly float cell;
        readonly int width, depth;
        readonly bool[] open;
        readonly float[] height;
        readonly byte[] clearance;         // cells to the nearest blocked one (capped)
        readonly byte[] walls;             // per cell, a bit for each neighbour with a wall in between (Neighbours order)

        // The eight neighbours, in the order of the walls' bits.
        static readonly (int dx, int dz)[] Neighbours = { (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1), (0, -1), (1, -1) };

        public int Width => width;
        public int Depth => depth;
        public float CellSize => cell;
        public int OpenCount { get; }

        // ================= Per round =================

        static GameMode cachedMode;
        static int cachedRound = -1;
        static Bounds cachedArea;
        static string cachedMapKey;
        static BotGrid cached;

        /// <summary>
        /// The grid of <paramref name="mode"/>'s arena for round <paramref name="round"/> (built the first time asked, and
        /// again for another arena - this round's starts elsewhere), or null where the mode does without one.
        /// </summary>
        public static BotGrid For(GameMode mode, int round)
        {
            if (!mode || !mode.BotsUseGrid || mode.Navigation != null) return null;
            // Several maps of a mode can share one area: another map is another grid, whatever its bounds.
            string mapKey = mode.MapKey;
            if (mode == cachedMode && round == cachedRound && mapKey == cachedMapKey) return cached;
            var area = mode.BotArea;
            if (mode == cachedMode && mapKey == cachedMapKey && (area.center - cachedArea.center).sqrMagnitude < 1f && area.size == cachedArea.size)
            {
                cachedRound = round;
                return cached;
            }
            cachedMode = mode;
            cachedRound = round;
            cachedArea = area;
            cachedMapKey = mapKey;
            cached = area.size.x > 1f ? new BotGrid(area) : null;
            if (cached != null)
                Debug.Log($"[CarParty] Bot map for {mode.DisplayName}: {cached.width}x{cached.depth} cells of {cached.cell:F1} m, {cached.OpenCount} drivable");
            return cached;
        }

        /// <summary>Forget the built grid (a test changing the arena).</summary>
        public static void Clear() => cachedMode = null;

        // ================= Floors on floors =================

        /// <summary>
        /// How many floors an arena has, for choosing its map: every spot's drivable surfaces (flat enough, room for a car
        /// above), linked where a car can drive from one to the next; <c>stacked</c> counts the spots with one drivable
        /// surface over another (more than <see cref="LevelGap"/> apart), <c>reachable</c> those upper ones a car can
        /// drive up to from <paramref name="starts"/>. A flat roof nobody can reach is stacked, not reachable.
        /// </summary>
        public static (int cells, int stacked, int reachable) Levels(Bounds area, IEnumerable<Vector3> starts)
        {
            const int MaxFloors = 4;
            float side = Mathf.Max(area.size.x, area.size.z);
            float size = Mathf.Max(2.5f, side / MaxSide);
            int w = Mathf.Clamp(Mathf.CeilToInt(area.size.x / size), 1, MaxSide), d = Mathf.Clamp(Mathf.CeilToInt(area.size.z / size), 1, MaxSide);
            Vector3 corner = new(area.min.x + size * 0.5f, 0f, area.min.z + size * 0.5f);
            float top = area.max.y + 10f, length = top - (area.min.y - FloorBand);
            var floors = new List<float>[w * d];
            Physics.SyncTransforms();
            int stacked = 0, cells = 0;
            for (int z = 0; z < d; z++)
            for (int x = 0; x < w; x++)
            {
                var here = new List<float>();
                int n = Physics.RaycastNonAlloc(new Vector3(corner.x + x * size, top, corner.z + z * size), Vector3.down, Hits, length, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    var hit = Hits[k];
                    if (hit.collider.attachedRigidbody || hit.normal.y < 0.7f || Fixed(hit.point)) continue;
                    if (here.Exists(y => Mathf.Abs(y - hit.point.y) < LevelGap)) continue;
                    here.Add(hit.point.y);
                }
                here.Sort();
                if (here.Count > MaxFloors) here.RemoveRange(MaxFloors, here.Count - MaxFloors);
                floors[x + z * w] = here;
                if (here.Count > 0) cells++;
                if (here.Count > 1) stacked++;
            }

            // Driven over from the starts: floor to floor between neighbouring spots, a step at most StepUp.
            var seen = new HashSet<(int cell, int floor)>();
            var queue = new Queue<(int cell, int floor)>();
            foreach (var s in starts)
            {
                int x = Mathf.RoundToInt((s.x - corner.x) / size), z = Mathf.RoundToInt((s.z - corner.z) / size);
                if (x < 0 || z < 0 || x >= w || z >= d) continue;
                var list = floors[x + z * w];
                int best = -1;
                for (int f = 0; f < list.Count; f++)
                    if (best < 0 || Mathf.Abs(list[f] - s.y) < Mathf.Abs(list[best] - s.y)) best = f;
                if (best >= 0 && seen.Add((x + z * w, best))) queue.Enqueue((x + z * w, best));
            }
            int reachable = 0;
            while (queue.Count > 0)
            {
                var (c, f) = queue.Dequeue();
                if (f > 0) reachable++; // an upper floor, driven to
                int cx = c % w, cz = c / w;
                float y = floors[c][f];
                foreach (var (dx, dz) in Neighbours)
                {
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= w || nz >= d) continue;
                    int nc = nx + nz * w;
                    var list = floors[nc];
                    for (int nf = 0; nf < list.Count; nf++)
                        if (Mathf.Abs(list[nf] - y) <= StepUp && seen.Add((nc, nf))) queue.Enqueue((nc, nf));
                }
            }
            return (cells, stacked, reachable);
        }

        /// <summary>Metres between two surfaces for them to be two floors (not one floor's bump).</summary>
        const float LevelGap = 2.5f;

        // ================= Building =================

        public BotGrid(Bounds area)
        {
            float side = Mathf.Max(area.size.x, area.size.z);
            cell = Mathf.Max(2.5f, side / MaxSide);
            width = Mathf.Clamp(Mathf.CeilToInt(area.size.x / cell), 1, MaxSide);
            depth = Mathf.Clamp(Mathf.CeilToInt(area.size.z / cell), 1, MaxSide);
            origin = new Vector3(area.min.x + cell * 0.5f, area.center.y, area.min.z + cell * 0.5f);
            open = new bool[width * depth];
            height = new float[width * depth];
            clearance = new byte[width * depth];
            walls = new byte[width * depth];
            float floor = area.center.y;
            float top = area.max.y + 10f;

            Physics.SyncTransforms();
            int count = 0;
            for (int z = 0; z < depth; z++)
            for (int x = 0; x < width; x++)
            {
                int i = x + z * width;
                Vector3 at = Centre(x, z);
                if (!FindFloor(new Vector3(at.x, top, at.z), top - (floor - FloorBand), floor, out float ground)) continue;
                height[i] = ground;
                if (Fixed(new Vector3(at.x, ground, at.z))) continue;
                open[i] = true;
                count++;
            }
            OpenCount = count;
            MarkWalls();
            ComputeClearance();
        }

        // The arena's floor under a point: of the surfaces a ray down meets, the flat enough one nearest the floor's height.
        static bool FindFloor(Vector3 from, float length, float floor, out float ground)
        {
            ground = 0f;
            int n = Physics.RaycastNonAlloc(from, Vector3.down, Hits, length, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int k = 0; k < n; k++)
            {
                var hit = Hits[k];
                if (hit.collider.attachedRigidbody || hit.normal.y < 0.7f) continue;
                float off = Mathf.Abs(hit.point.y - floor);
                if (off > FloorBand || off >= best) continue;
                best = off;
                ground = hit.point.y;
            }
            return best < float.MaxValue;
        }

        // Something fixed where a car would be (a wall, a post, a building), above a kerb's height.
        static bool Fixed(Vector3 ground)
        {
            Vector3 low = ground + Vector3.up * (0.35f + CarRadius);
            Vector3 high = ground + Vector3.up * 1.45f; // the capsule's top 2.4 m up: a car is 1.5 m tall
            int n = Physics.OverlapCapsuleNonAlloc(low, high, CarRadius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
                if (!Overlaps[k].attachedRigidbody) return true;
            return false;
        }

        /// <summary>
        /// A thin wall between two open cells (a maze's, a fence) that their own checks miss, each standing clear of it:
        /// a ray at bumper and at roof height from one middle to the other. The link between them is cut.
        /// </summary>
        void MarkWalls()
        {
            for (int i = 0; i < open.Length; i++)
            {
                if (!open[i]) continue;
                int x = i % width, z = i / width;
                for (int d = 0; d < 4; d++) // the other four are the same walls seen from the far side
                {
                    var (dx, dz) = Neighbours[d];
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= depth) continue;
                    int j = nx + nz * width;
                    if (!open[j] || !WallBetween(World(i), World(j))) continue;
                    walls[i] |= (byte)(1 << d);
                    walls[j] |= (byte)(1 << (d + 4));
                }
            }
        }

        static bool WallBetween(Vector3 a, Vector3 b)
        {
            foreach (float up in new[] { 0.6f, 1.4f })
            {
                Vector3 from = a + Vector3.up * up, delta = b + Vector3.up * up - from;
                float length = delta.magnitude;
                int n = Physics.RaycastNonAlloc(from, delta / length, Hits, length, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                    if (!Hits[k].collider.attachedRigidbody && Hits[k].normal.y < 0.6f) return true;
            }
            return false;
        }

        void ComputeClearance()
        {
            const byte Far = 4;
            var queue = new Queue<int>();
            for (int i = 0; i < open.Length; i++)
            {
                // Blocked: none. Open with a thin wall at a side: one, the same as next to a blocked cell.
                clearance[i] = !open[i] ? (byte)0 : walls[i] != 0 ? (byte)1 : Far;
                if (clearance[i] < Far) queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % width, z = i / width;
                byte next = (byte)(clearance[i] + 1);
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= depth) continue;
                    int j = nx + nz * width;
                    if (clearance[j] <= next) continue;
                    clearance[j] = next;
                    queue.Enqueue(j);
                }
            }
        }

        Vector3 Centre(int x, int z) => new(origin.x + x * cell, origin.y, origin.z + z * cell);

        Vector3 World(int i) => new(origin.x + i % width * cell, height[i], origin.z + i / width * cell);

        bool Cell(Vector3 p, out int x, out int z)
        {
            x = Mathf.RoundToInt((p.x - origin.x) / cell);
            z = Mathf.RoundToInt((p.z - origin.z) / cell);
            return x >= 0 && z >= 0 && x < width && z < depth;
        }

        /// <summary>The point is on a drivable cell.</summary>
        public bool IsOpen(Vector3 p) => Cell(p, out int x, out int z) && open[x + z * width];

        // The drivable cell nearest a point (within a few cells), or -1.
        int Nearest(Vector3 p, int reach = 5)
        {
            if (!Cell(p, out int cx, out int cz))
            {
                cx = Mathf.Clamp(cx, 0, width - 1);
                cz = Mathf.Clamp(cz, 0, depth - 1);
            }
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int r = 0; r <= reach && best < 0; r++)
                for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    int x = cx + dx, z = cz + dz;
                    if (x < 0 || z < 0 || x >= width || z >= depth || !open[x + z * width]) continue;
                    float d = (Centre(x, z) - new Vector3(p.x, origin.y, p.z)).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = x + z * width;
                }
            return best;
        }

        bool Linked(int a, int b)
        {
            if (!open[a] || !open[b] || Mathf.Abs(height[a] - height[b]) > StepUp) return false;
            int dx = b % width - a % width, dz = b / width - a / width;
            for (int d = 0; d < Neighbours.Length; d++)
                if (Neighbours[d].dx == dx && Neighbours[d].dz == dz) return (walls[a] & (1 << d)) == 0;
            return false;
        }

        // ================= Routing =================

        // Work arrays, reused (the host routes one bot at a time).
        float[] cost;
        int[] cameFrom, stamp;
        int search;
        readonly List<(int cell, float priority)> heap = new(); // a cell may be in it twice: the stale one is skipped

        /// <summary>
        /// The points to drive through from <paramref name="from"/> to <paramref name="to"/>, ending at <paramref name="to"/>
        /// (just <paramref name="to"/> when it is in plain sight, or off the map). With no way there: as close as it gets.
        /// </summary>
        public List<Vector3> Path(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            int start = Nearest(from), goal = Nearest(to);
            if (start < 0 || goal < 0 || start == goal || Sight(start, goal, from, to))
            {
                path.Add(to);
                return path;
            }

            int size = open.Length;
            if (cost == null)
            {
                cost = new float[size];
                cameFrom = new int[size];
                stamp = new int[size];
            }
            search++;
            heap.Clear();
            Visit(start, 0f, -1);
            Push(start, Heuristic(start, goal));
            int reached = start;
            float closest = Heuristic(start, goal);
            while (heap.Count > 0)
            {
                var (current, priority) = Pop();
                if (priority > cost[current] + Heuristic(current, goal) + 0.01f) continue; // found cheaper since
                if (current == goal)
                {
                    reached = goal;
                    break;
                }
                float h = Heuristic(current, goal);
                if (h < closest)
                {
                    closest = h;
                    reached = current;
                }
                int x = current % width, z = current / width;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = x + dx, nz = z + dz;
                    if (nx < 0 || nz < 0 || nx >= width || nz >= depth) continue;
                    int next = nx + nz * width;
                    if (!Linked(current, next)) continue;
                    // Diagonally only past two open sides (no squeezing through a wall's corner).
                    if (dx != 0 && dz != 0 && (!Linked(current, x + dx + z * width) || !Linked(current, x + (z + dz) * width))) continue;
                    float step = (dx != 0 && dz != 0 ? 1.414f : 1f) * cell;
                    // Close to a wall costs more: the route keeps to the middle where there is room.
                    step *= clearance[next] switch { 1 => 3.5f, 2 => 1.6f, _ => 1f };
                    float g = cost[current] + step;
                    if (stamp[next] == search && cost[next] <= g) continue;
                    Visit(next, g, current);
                    Push(next, g + Heuristic(next, goal));
                }
            }

            var chain = new List<int>();
            for (int c = reached; c >= 0; c = cameFrom[c]) chain.Add(c);
            chain.Reverse();
            // Straight on to the furthest cell in sight, every time (corners cut where nothing is in the way).
            int at = 0;
            Vector3 here = from;
            while (at < chain.Count - 1)
            {
                int far = at + 1;
                for (int k = chain.Count - 1; k > at + 1; k--)
                    if (Sight(chain[at], chain[k], here, World(chain[k])))
                    {
                        far = k;
                        break;
                    }
                here = World(chain[far]);
                path.Add(here);
                at = far;
            }
            if (reached == goal) path.Add(to);
            if (path.Count == 0) path.Add(to);
            return path;
        }

        void Visit(int i, float g, int parent)
        {
            stamp[i] = search;
            cost[i] = g;
            cameFrom[i] = parent;
        }

        float Heuristic(int a, int b)
        {
            int dx = Mathf.Abs(a % width - b % width), dz = Mathf.Abs(a / width - b / width);
            return (Mathf.Max(dx, dz) + 0.414f * Mathf.Min(dx, dz)) * cell;
        }

        // A straight drive from cell a to cell b crosses only open, linked cells, none right against a wall.
        bool Sight(int a, int b, Vector3 from, Vector3 to)
        {
            int ax = a % width, az = a / width, bx = b % width, bz = b / width;
            int steps = Mathf.Max(Mathf.Abs(bx - ax), Mathf.Abs(bz - az)) * 2;
            int previous = a;
            for (int s = 1; s <= steps; s++)
            {
                float t = s / (float)steps;
                int x = Mathf.RoundToInt(Mathf.Lerp(ax, bx, t)), z = Mathf.RoundToInt(Mathf.Lerp(az, bz, t));
                int i = x + z * width;
                if (i == previous) continue;
                if (!Linked(previous, i)) return false;
                if (clearance[i] < 2 && i != b) return false;
                previous = i;
            }
            return true;
        }

        void Push(int i, float priority)
        {
            heap.Add((i, priority));
            int c = heap.Count - 1;
            while (c > 0)
            {
                int parent = (c - 1) / 2;
                if (heap[parent].priority <= heap[c].priority) break;
                (heap[parent], heap[c]) = (heap[c], heap[parent]);
                c = parent;
            }
        }

        (int cell, float priority) Pop()
        {
            var top = heap[0];
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int c = 0;
            while (true)
            {
                int l = c * 2 + 1, r = l + 1, smallest = c;
                if (l < heap.Count && heap[l].priority < heap[smallest].priority) smallest = l;
                if (r < heap.Count && heap[r].priority < heap[smallest].priority) smallest = r;
                if (smallest == c) break;
                (heap[smallest], heap[c]) = (heap[c], heap[smallest]);
                c = smallest;
            }
            return top;
        }
    }
}
