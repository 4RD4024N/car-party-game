using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A grid about two metres wide over a floor of blocks (<see cref="CellFloor"/>), what Spleef's bots find their way on (what breaks is <see cref="PieceFloor"/>): together they fill exactly the blocks' outline, so what is fitted
    /// round the floor (rims, fences) knows nothing of them. A square block is cut into split x split squares; a hexagon into hexagons a third as wide, whose corner
    /// ones are shared with the neighbours (one block owns such a piece; at the floor's edge only the part inside is left). Points are metres from the floor's middle.
    /// </summary>
    public sealed class ChipFloor
    {
        const float RowStep = 0.8660254f;
        // six ways round, then the six blocks' corners
        static readonly Vector2Int[] Ways = { new(1, 0), new(0, 1), new(-1, 1), new(-1, 0), new(0, -1), new(1, -1) };
        static readonly Vector2Int[] Corners = { new(1, 1), new(-1, 2), new(-2, 1), new(-1, -1), new(1, -2), new(2, -1) };

        public readonly CellFloor Blocks;
        /// <summary>One piece to the next (m)</summary>
        public readonly float Pitch;

        readonly int split;
        readonly List<Vector3> middles = new();
        readonly List<int> blockOf = new();
        // hexagons: which of the six thirds' ways are there, bit by bit; 0: whole
        readonly List<int> parts = new();
        readonly Dictionary<Vector2Int, int> numbers = new();
        readonly List<Vector2Int> places = new();
        readonly int[][] ofBlock;
        int[][] beside;

        public ChipFloor(CellFloor blocks, int split)
        {
            Blocks = blocks;
            this.split = blocks.Hex ? 3 : split;
            Pitch = blocks.Pitch / this.split;
            var own = new List<int>[blocks.Count];
            for (int b = 0; b < blocks.Count; b++) own[b] = new List<int>();
            for (int b = 0; b < blocks.Count; b++)
            {
                if (blocks.Hex)
                {
                    Vector3 m = blocks.Middle(b);
                    int r = Mathf.RoundToInt(m.z / (RowStep * Pitch)), q = Mathf.RoundToInt(m.x / Pitch - r * 0.5f);
                    var at = new Vector2Int(q, r);
                    own[b].Add(Add(at, b, 0));
                    foreach (var way in Ways) own[b].Add(Add(at + way, b, 0));
                    for (int k = 0; k < 6; k++)
                    {
                        // seen from the corner the block lies the opposite way
                        int way = 1 << (k + 3) % 6;
                        if (numbers.TryGetValue(at + Corners[k], out int known)) parts[known] |= way;
                        else own[b].Add(Add(at + Corners[k], b, way));
                    }
                }
                else
                {
                    var (x, z) = blocks.Spot(b);
                    for (int dz = 0; dz < this.split; dz++)
                        for (int dx = 0; dx < this.split; dx++)
                            own[b].Add(Add(new Vector2Int(x * this.split + dx, z * this.split + dz), b, 0));
                }
            }
            for (int i = 0; i < parts.Count; i++)
                if (Bits(parts[i]) >= 3) parts[i] = 0;
            ofBlock = new int[blocks.Count][];
            for (int b = 0; b < blocks.Count; b++) ofBlock[b] = own[b].ToArray();
        }

        static int Bits(int v)
        {
            int n = 0;
            for (; v != 0; v &= v - 1) n++;
            return n;
        }

        int Add(Vector2Int place, int block, int part)
        {
            int i = middles.Count;
            numbers[place] = i;
            places.Add(place);
            blockOf.Add(block);
            parts.Add(part);
            middles.Add(Blocks.Hex
                ? new Vector3((place.x + place.y * 0.5f) * Pitch, 0f, place.y * RowStep * Pitch)
                : new Vector3((place.x + 0.5f) * Pitch - Blocks.Half, 0f, (place.y + 0.5f) * Pitch - Blocks.Half));
            return i;
        }

        public int Count => middles.Count;
        public int Sides => Blocks.Sides;
        public Vector3 Middle(int chip) => middles[chip];
        /// <summary>The block a piece goes with</summary>
        public int BlockOf(int chip) => blockOf[chip];
        /// <summary>The pieces that go with a block</summary>
        public int[] Of(int block) => ofBlock[block];
        /// <summary>Pieces of the same shape have the same number (0: a whole one)</summary>
        public int Shape(int chip) => parts[chip];

        /// <summary>The piece under a point, or -1 past the edge</summary>
        public int At(Vector3 local)
        {
            Vector2Int place;
            if (Blocks.Hex)
            {
                float r = local.z / (RowStep * Pitch), q = local.x / Pitch - r * 0.5f, s = -q - r;
                int qi = Mathf.RoundToInt(q), ri = Mathf.RoundToInt(r), si = Mathf.RoundToInt(s);
                float dq = Mathf.Abs(qi - q), dr = Mathf.Abs(ri - r), ds = Mathf.Abs(si - s);
                if (dq > dr && dq > ds) qi = -ri - si;
                else if (dr > ds) ri = -qi - si;
                place = new Vector2Int(qi, ri);
            }
            else place = new Vector2Int(Mathf.FloorToInt((local.x + Blocks.Half) / Pitch), Mathf.FloorToInt((local.z + Blocks.Half) / Pitch));
            if (!numbers.TryGetValue(place, out int chip)) return -1;
            // of a cut one only the part inside the floor counts
            return parts[chip] == 0 || Blocks.At(local) >= 0 ? chip : -1;
        }

        /// <summary>The pieces sharing a side with this one</summary>
        public int[] Beside(int chip)
        {
            beside ??= new int[Count][];
            if (beside[chip] != null) return beside[chip];
            var found = new List<int>(6);
            var ways = Blocks.Hex ? Ways : new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
            foreach (var way in ways)
                if (numbers.TryGetValue(places[chip] + way, out int n)) found.Add(n);
            return beside[chip] = found.ToArray();
        }

        /// <summary>A piece's corners from its middle (m, x and z), going round; a cut one starts at its middle, which lies on its outline then</summary>
        public Vector2[] Outline(int chip)
        {
            if (!Blocks.Hex)
            {
                float h = Pitch * 0.5f;
                return new[] { new Vector2(h, h), new Vector2(-h, h), new Vector2(-h, -h), new Vector2(h, -h) };
            }
            float reach = Pitch * 0.5773503f;
            Vector2 Corner(int k) => new Vector2(Mathf.Cos((30f + 60f * k) * Mathf.Deg2Rad), Mathf.Sin((30f + 60f * k) * Mathf.Deg2Rad)) * reach;
            var ring = new List<Vector2>();
            int part = parts[chip];
            if (part == 0)
            {
                for (int k = 0; k < 6; k++) ring.Add(Corner(k));
                return ring.ToArray();
            }
            // each block in it brings a third, 60 degrees either side of the way to that block; two of them lie next to each other
            int first = 0;
            for (int k = 0; k < 6; k++)
                if ((part & 1 << k) != 0 && (part & 1 << (k + 4) % 6) == 0) first = k;
            ring.Add(Vector2.zero);
            for (int k = 0; k <= 2 * Bits(part); k++) ring.Add(Corner(first - 1 + k));
            return ring.ToArray();
        }
    }
}
