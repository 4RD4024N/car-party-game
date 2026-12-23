using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The one floor of cells every arena is laid with (Spleef, the number floor): where each cell lies, which one is under a point, which share
    /// a side, and the cell itself with its collider. An arena only picks the shape and the size: <see cref="SquareFloor"/>, <see cref="HexFloor"/>
    /// (a six-sided floor) <see cref="HexRowFloor"/> (hexagons in a square block) or <see cref="HexDiscFloor"/> (a round of them). Points are metres from the floor's middle.
    /// </summary>
    public abstract class CellFloor
    {
        /// <summary>Slot left between two cells unless the arena asks for another (m)</summary>
        public const float Seam = 0.08f;
        // a wider slot is part of the look: the wheel's bed lies this far under the top there, not flush
        const float WideSeam = 0.1f, BedDip = 0.02f, BedThick = 0.1f;

        /// <summary>Cells through the middle, or along a side</summary>
        public readonly int Across;
        /// <summary>One cell to the next (m)</summary>
        public readonly float Pitch;
        /// <summary>The slot between two cells (m)</summary>
        public readonly float Gap;

        int[][] beside;

        protected CellFloor(int across, float pitch, float gap)
        {
            Across = across;
            Pitch = pitch;
            Gap = gap;
        }

        /// <summary>A cell's own width, flat side to flat side</summary>
        public float Flat => Pitch - Gap;
        public abstract int Count { get; }
        public abstract int Sides { get; }
        public bool Hex => Sides == 6;
        /// <summary>From the middle to the floor's edge</summary>
        public virtual float Half => Across * Pitch * 0.5f;

        public abstract Vector3 Middle(int index);
        /// <summary>The cell under a point, or -1 past the edge</summary>
        public abstract int At(Vector3 local);
        /// <summary>The cell under a point, or the closest one past the edge</summary>
        public abstract int Nearest(Vector3 local);
        /// <summary>Over the floor's outline, the holes in it too</summary>
        public abstract bool Contains(Vector3 local);
        /// <summary>A cell's place on the grid, from 0: for its colour, its turn and what lies on it</summary>
        public abstract (int x, int z) Spot(int index);
        /// <summary>Rings from the edge in: 0 is the outermost</summary>
        public abstract int RingOf(int index);
        /// <summary>Cells to step over from one to the other</summary>
        public abstract int Steps(int a, int b);
        protected abstract int[] FindBeside(int index);

        /// <summary>The cells sharing a side with this one; fewer than <see cref="Sides"/> at the floor's edge</summary>
        public int[] Beside(int index)
        {
            beside ??= new int[Count][];
            return beside[index] ??= FindBeside(index);
        }

        static PhysicsMaterial slide;

        /// <summary>
        /// Unseen walls right along the floor's outer sides, for an arena whose scenery fits the floor's edge: a car slides along them and only goes
        /// down where cells are gone. Hexagons only. Nothing aims at them (layer 2); <paramref name="down"/> and <paramref name="up"/> from the floor's middle
        /// </summary>
        public void Fence(Transform parent, Vector3 centre, float down, float up)
        {
            slide = slide ? slide : new PhysicsMaterial("FloorFence") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, hideFlags = HideFlags.DontSave };
            const float thick = 2f;
            var walls = new GameObject("FloorFence").transform;
            walls.SetParent(parent, false);
            for (int i = 0; i < Count; i++)
                for (int k = 0; k < 6; k++)
                {
                    Vector3 outward = Quaternion.Euler(0f, 90f - k * 60f, 0f) * Vector3.forward, middle = Middle(i);
                    if (At(middle + outward * Pitch) >= 0) continue;
                    var wall = new GameObject("PitWall") { layer = 2 };
                    wall.transform.SetParent(walls, false);
                    wall.transform.SetPositionAndRotation(centre + middle + outward * ((Pitch + thick) * 0.5f) + Vector3.up * ((up - down) * 0.5f), Quaternion.LookRotation(outward));
                    var box = wall.AddComponent<BoxCollider>();
                    box.size = new Vector3(Pitch * HexCells.Along * 0.5f, up + down, thick);
                    box.sharedMaterial = slide;
                }
        }

        public Vector3 Size(float thickness) => new(Flat, thickness, Hex ? Flat * HexCells.Along : Flat);

        /// <summary>
        /// Lays one cell, its middle at <paramref name="at"/> in the world: the model of the key fitted to it (null: a plain block, or the armoured
        /// panel on a hexagon) and a collider that reaches its neighbours', so no wheel drops into a slot
        /// </summary>
        public GameObject Lay(Transform root, string name, Vector3 at, float thickness, Color color, Quaternion? turn = null, string art = null)
        {
            var cell = ArenaKit.Box(root, name, at, Size(thickness), color, turn, collider: !Hex, art: art);
            if (Hex)
            {
                HexCells.Collide(cell, Flat, Pitch);
                if (art == null) cell.GetComponent<MeshFilter>().sharedMesh = HexCells.Deck(Flat);
            }
            else if (Gap <= WideSeam) ArenaKit.CloseSeam(cell, Gap);
            else
            {
                // a wheel is one ray, a deeper bed held it like a slot
                var bed = cell.AddComponent<BoxCollider>();
                float across = (Pitch + ArenaKit.SeamLap) / Flat;
                bed.center = new Vector3(0f, 0.5f - (BedDip + BedThick * 0.5f) / thickness, 0f);
                bed.size = new Vector3(across, BedThick / thickness, across);
            }
            return cell;
        }
    }

    /// <summary>Squares in rows, numbered along X; the whole floor may stand turned</summary>
    public class SquareFloor : CellFloor
    {
        readonly Quaternion turn, back;

        public SquareFloor(int across, float pitch, float gap = Seam, float yaw = 0f) : base(across, pitch, gap)
        {
            turn = Quaternion.Euler(0f, yaw, 0f);
            back = Quaternion.Inverse(turn);
        }

        public override int Count => Across * Across;
        public override int Sides => 4;

        public override Vector3 Middle(int index) =>
            turn * new Vector3((index % Across + 0.5f) * Pitch - Half, 0f, (index / Across + 0.5f) * Pitch - Half);

        public override int At(Vector3 local)
        {
            local = back * local;
            return Index(Mathf.FloorToInt((local.x + Half) / Pitch), Mathf.FloorToInt((local.z + Half) / Pitch));
        }

        public override int Nearest(Vector3 local)
        {
            local = back * local;
            return Index(Mathf.Clamp(Mathf.FloorToInt((local.x + Half) / Pitch), 0, Across - 1), Mathf.Clamp(Mathf.FloorToInt((local.z + Half) / Pitch), 0, Across - 1));
        }

        public override bool Contains(Vector3 local)
        {
            local = back * local;
            return Mathf.Abs(local.x) < Half && Mathf.Abs(local.z) < Half;
        }

        public override (int x, int z) Spot(int index) => (index % Across, index / Across);

        public override int RingOf(int index)
        {
            int x = index % Across, z = index / Across;
            return Mathf.Min(Mathf.Min(x, z), Mathf.Min(Across - 1 - x, Across - 1 - z));
        }

        public override int Steps(int a, int b) => Mathf.Max(Mathf.Abs(a % Across - b % Across), Mathf.Abs(a / Across - b / Across));

        /// <summary>The cell of a column and a row, or -1 past the edge</summary>
        public int Index(int x, int z) => x < 0 || z < 0 || x >= Across || z >= Across ? -1 : z * Across + x;

        protected override int[] FindBeside(int index)
        {
            int x = index % Across, z = index / Across;
            return System.Array.FindAll(new[] { Index(x + 1, z), Index(x - 1, z), Index(x, z + 1), Index(x, z - 1) }, n => n >= 0);
        }
    }

    /// <summary>Hexagons in rings round the middle one (0), flat sides to ±X (<see cref="HexCells"/>); Across is odd</summary>
    public sealed class HexFloor : CellFloor
    {
        public HexFloor(int across, float pitch, float gap = Seam) : base(across, pitch, gap) { }

        public override int Count => HexCells.Count(Across);
        public override int Sides => 6;
        public override Vector3 Middle(int index) => HexCells.Middle(index, Pitch);
        public override int At(Vector3 local) => HexCells.At(local, Pitch, Across);
        public override bool Contains(Vector3 local) => At(local) >= 0;

        public override int Nearest(Vector3 local)
        {
            int cell = At(local);
            if (cell >= 0) return cell;
            float best = float.MaxValue;
            // the outermost ring is numbered last
            for (int i = Mathf.Max(0, HexCells.Count(Across - 2)); i < Count; i++)
            {
                Vector3 to = Middle(i) - local;
                float d = to.x * to.x + to.z * to.z;
                if (d >= best) continue;
                best = d;
                cell = i;
            }
            return Mathf.Max(0, cell);
        }

        public override (int x, int z) Spot(int index)
        {
            var at = HexCells.Axial(index);
            return (at.x + Across / 2, at.y + Across / 2);
        }

        public override int RingOf(int index) => Across / 2 - HexCells.RingOf(index);
        public override int Steps(int a, int b) => HexCells.Distance(a, b);
        protected override int[] FindBeside(int index) => HexCells.Beside(index, Across);
    }

    /// <summary>As many hexagons in every row as there are rows, odd rows a quarter cell to +X and even rows to -X, so the block stays centred</summary>
    public sealed class HexRowFloor : CellFloor
    {
        readonly float row;

        public HexRowFloor(int across, float pitch, float gap = Seam) : base(across, pitch, gap) => row = pitch * 0.8660254f;

        public override int Count => Across * Across;
        public override int Sides => 6;
        public override float Half => (Across * 0.5f + 0.25f) * Pitch;

        float Shift(int z) => (z % 2 == 0 ? -0.25f : 0.25f) * Pitch;

        Vector3 Middle(int x, int z) => new((x - (Across - 1) * 0.5f) * Pitch + Shift(z), 0f, (z - (Across - 1) * 0.5f) * row);
        public override Vector3 Middle(int index) => Middle(index % Across, index / Across);

        public override int Nearest(Vector3 local)
        {
            float at = local.z / row + (Across - 1) * 0.5f;
            int low = Mathf.Clamp(Mathf.FloorToInt(at), 0, Across - 1), high = Mathf.Min(low + 1, Across - 1);
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int z = low; z <= high; z++)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt((local.x - Shift(z)) / Pitch + (Across - 1) * 0.5f), 0, Across - 1);
                Vector3 to = Middle(x, z) - local;
                float distance = to.x * to.x + to.z * to.z;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = z * Across + x;
            }
            return best;
        }

        public override int At(Vector3 local)
        {
            int cell = Nearest(local);
            Vector3 off = local - Middle(cell);
            float x = Mathf.Abs(off.x);
            return Mathf.Max(x, x * 0.5f + Mathf.Abs(off.z) * 0.8660254f) <= Pitch * 0.5f + 1e-3f ? cell : -1;
        }

        public override bool Contains(Vector3 local) => Mathf.Abs(local.x) < Half && Mathf.Abs(local.z) < Half;
        public override (int x, int z) Spot(int index) => (index % Across, index / Across);

        public override int RingOf(int index)
        {
            int x = index % Across, z = index / Across;
            return Mathf.Min(Mathf.Min(x, z), Mathf.Min(Across - 1 - x, Across - 1 - z));
        }

        public override int Steps(int a, int b)
        {
            int za = a / Across, zb = b / Across;
            int q = a % Across - za / 2 - (b % Across - zb / 2), r = za - zb;
            return Mathf.Max(Mathf.Abs(q), Mathf.Max(Mathf.Abs(r), Mathf.Abs(q + r)));
        }

        protected override int[] FindBeside(int index)
        {
            int x = index % Across, z = index / Across, left = z % 2 == 0 ? x - 1 : x;
            int Index(int cx, int cz) => cx < 0 || cz < 0 || cx >= Across || cz >= Across ? -1 : cz * Across + cx;
            return System.Array.FindAll(new[]
            {
                Index(x + 1, z), Index(x - 1, z), Index(left, z + 1), Index(left + 1, z + 1), Index(left, z - 1), Index(left + 1, z - 1),
            }, n => n >= 0);
        }
    }

    /// <summary>Hexagons (flat sides to ±X) filling a round: every one whose middle lies within the radius, numbered from the middle out</summary>
    public sealed class HexDiscFloor : CellFloor
    {
        const float RowStep = 0.8660254f;
        static readonly Vector2Int[] Ways = { new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1) };
        readonly System.Collections.Generic.List<Vector2Int> cells = new();
        readonly System.Collections.Generic.Dictionary<Vector2Int, int> numbers = new();
        readonly int reach;

        /// <param name="radius">In pitches, to the outermost middles</param>
        public HexDiscFloor(float radius, float pitch, float gap = Seam) : base(Mathf.FloorToInt(radius) * 2 + 1, pitch, gap)
        {
            reach = Mathf.CeilToInt(radius * 1.2f);
            for (int r = -reach; r <= reach; r++)
                for (int q = -reach; q <= reach; q++)
                    if (Far(new Vector2Int(q, r)) <= radius * radius + 1e-3f) cells.Add(new Vector2Int(q, r));
            cells.Sort((a, b) => Far(a) != Far(b) ? Far(a).CompareTo(Far(b)) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            for (int i = 0; i < cells.Count; i++) numbers[cells[i]] = i;
        }

        // squared steps from the middle, whole numbers
        static int Far(Vector2Int c) => c.x * c.x + c.x * c.y + c.y * c.y;

        public override int Count => cells.Count;
        public override int Sides => 6;
        public override Vector3 Middle(int index) => new((cells[index].x + cells[index].y * 0.5f) * Pitch, 0f, cells[index].y * RowStep * Pitch);

        public override int Nearest(Vector3 local)
        {
            int cell = At(local);
            if (cell >= 0) return cell;
            float best = float.MaxValue;
            for (int i = 0; i < cells.Count; i++)
            {
                Vector3 to = Middle(i) - local;
                float d = to.x * to.x + to.z * to.z;
                if (d >= best) continue;
                best = d;
                cell = i;
            }
            return cell;
        }

        public override int At(Vector3 local)
        {
            float r = local.z / (RowStep * Pitch), q = local.x / Pitch - r * 0.5f, s = -q - r;
            int qi = Mathf.RoundToInt(q), ri = Mathf.RoundToInt(r), si = Mathf.RoundToInt(s);
            float dq = Mathf.Abs(qi - q), dr = Mathf.Abs(ri - r), ds = Mathf.Abs(si - s);
            if (dq > dr && dq > ds) qi = -ri - si;
            else if (dr > ds) ri = -qi - si;
            return numbers.TryGetValue(new Vector2Int(qi, ri), out int cell) ? cell : -1;
        }

        public override bool Contains(Vector3 local) => At(local) >= 0;
        public override (int x, int z) Spot(int index) => (cells[index].x + reach, cells[index].y + reach);
        public override int RingOf(int index) => Across / 2 - Mathf.Min(Across / 2, Mathf.RoundToInt(Mathf.Sqrt(Far(cells[index]))));

        public override int Steps(int a, int b)
        {
            var d = cells[a] - cells[b];
            return Mathf.Max(Mathf.Abs(d.x), Mathf.Max(Mathf.Abs(d.y), Mathf.Abs(d.x + d.y)));
        }

        protected override int[] FindBeside(int index)
        {
            var found = new System.Collections.Generic.List<int>(6);
            foreach (var way in Ways)
                if (numbers.TryGetValue(cells[index] + way, out int n)) found.Add(n);
            return found.ToArray();
        }
    }

    /// <summary>What an arena says of a floor that grows with the room: its cells' shape and size, how many across for the players, and how many are left at the end</summary>
    public sealed class FloorPlan
    {
        public readonly bool Hex;
        public readonly float Pitch;
        /// <summary>Cells across the floor left when every ring has closed</summary>
        public readonly int Safe;
        // across for up to 4, 8, 12 and more players; odd numbers
        readonly int[] across;

        FloorPlan(bool hex, float pitch, int[] across, int safe)
        {
            Hex = hex;
            Pitch = pitch;
            Safe = safe;
            this.across = across;
        }

        public static FloorPlan Hexagons(float pitch, int four, int eight, int twelve, int more, int safe) => new(true, pitch, new[] { four, eight, twelve, more }, safe);
        public static FloorPlan Squares(float pitch, int four, int eight, int twelve, int more, int safe) => new(false, pitch, new[] { four, eight, twelve, more }, safe);

        public int AcrossFor(int players) => across[players <= 4 ? 0 : players <= 8 ? 1 : players <= 12 ? 2 : 3];
        public int AcrossForCells(int count) => Hex ? HexCells.AcrossFor(count) : Mathf.RoundToInt(Mathf.Sqrt(count));
        public CellFloor Lay(int cells) => Hex ? new HexFloor(cells, Pitch) : new SquareFloor(cells, Pitch);
        /// <summary>Already laid by this plan at this size</summary>
        public bool Fits(CellFloor floor, int cells) => floor != null && floor.Across == cells && floor.Hex == Hex && Mathf.Approximately(floor.Pitch, Pitch);
    }
}
