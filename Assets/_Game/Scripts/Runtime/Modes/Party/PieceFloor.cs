using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The small pieces (about a tyre across) a floor of blocks (<see cref="CellFloor"/>) breaks into. Every block is cut the same way, along a grid of small
    /// hexagons (on square blocks a hair flatter or taller, so that the grid runs on from block to block): a piece is number k of its block, block * <see cref="Per"/> + k, so nothing has to be kept for each of the tens of thousands.
    /// A small hexagon on a block's edge is cut in two, but its parts share their middle and go, tremble and fall as one (<see cref="Place"/>, <see cref="Owner"/>): the blocks never show. Points are metres from the floor's middle.
    /// </summary>
    public sealed class PieceFloor
    {
        const float RowStep = 0.8660254f;

        public readonly CellFloor Blocks;
        /// <summary>Pieces along a block</summary>
        public readonly int Split;
        /// <summary>One piece to the next (m)</summary>
        public readonly float Pitch;
        /// <summary>One row of pieces to the next (m)</summary>
        public readonly float Row;
        /// <summary>Pieces in a block</summary>
        public readonly int Per;

        // of one block, from its middle: the pieces' outlines (going round), middles, and what lies past each of their sides (a piece of the same block, or -1: past the block's edge)
        readonly Vector2[][] outlines;
        readonly Vector2[] middles;
        readonly int[][] past;
        readonly Dictionary<Vector2Int, int> numbers = new();
        /// <summary>A block's own outline, going round, from its middle</summary>
        public readonly Vector2[] BlockOutline;

        readonly bool[] missing;
        readonly int[] lack;

        /// <param name="stands">The floor's own outline (points from its middle): pieces whose middle is not in it are never there. Null: all are</param>
        public PieceFloor(CellFloor blocks, int split, System.Func<Vector3, bool> stands = null)
        {
            Blocks = blocks;
            Split = split;
            Pitch = blocks.Pitch / split;
            float half = blocks.Pitch * 0.5f;
            BlockOutline = blocks.Hex ? Ring(blocks.Pitch) : new[] { new Vector2(half, half), new Vector2(-half, half), new Vector2(-half, -half), new Vector2(half, -half) };
            var found = new List<Vector2[]>();
            var centres = new List<Vector2>();
            // an even number of rows to a square block: every other row is shifted
            Row = blocks.Hex ? RowStep * Pitch : blocks.Pitch / (2 * Mathf.RoundToInt(split / RowStep * 0.5f));
            origin = blocks.Middle(0);
            var small = Ring(Pitch);
            for (int k = 0; k < 6; k++) small[k].y *= Row / (RowStep * Pitch);
            int sides = blocks.Hex ? 6 : 4;
            for (int r = -2 * split; r <= 2 * split; r++)
                for (int q = -3 * split; q <= 3 * split; q++)
                {
                    var middle = new Vector2((q + r * 0.5f) * Pitch, r * Row);
                    if (Mathf.Abs(middle.x) > blocks.Pitch || Mathf.Abs(middle.y) > blocks.Pitch) continue;
                    var ring = new List<Vector2>();
                    foreach (var p in small) ring.Add(p + middle);
                    for (int k = 0; k < sides && ring.Count > 0; k++) ring = Cut(ring, new Vector2(Mathf.Cos(k * 2f * Mathf.PI / sides), Mathf.Sin(k * 2f * Mathf.PI / sides)), half);
                    if (ring.Count < 3 || Area(ring) < 0.02f * Pitch * Pitch) continue;
                    numbers[new Vector2Int(q, r)] = found.Count;
                    found.Add(ring.ToArray());
                    centres.Add(middle);
                }
            outlines = found.ToArray();
            Per = outlines.Length;
            middles = centres.ToArray();
            past = new int[Per][];
            for (int k = 0; k < Per; k++)
            {
                var ring = outlines[k];
                past[k] = new int[ring.Length];
                for (int e = 0; e < ring.Length; e++)
                {
                    Vector2 beyond = Beyond(ring, e);
                    past[k][e] = InBlock(beyond) ? InBlockAt(beyond) : -1;
                }
            }
            owners = new int[Count];
            var first = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < owners.Length; i++)
            {
                var place = Place(i);
                if (!first.TryGetValue(place, out int block)) first[place] = block = BlockOf(i);
                owners[i] = block;
            }
            lack = new int[blocks.Count];
            missing = new bool[Count];
            if (stands == null) return;
            for (int i = 0; i < missing.Length; i++)
            {
                // by its whole centimetres: the parts of a cut one agree, and so do the machines
                var cm = Centimetres(i);
                if (stands(new Vector3(cm.x * 0.01f, 0f, cm.y * 0.01f))) continue;
                missing[i] = true;
                lack[BlockOf(i)]++;
            }
        }

        /// <summary>Not part of this floor: past its outline</summary>
        public bool Missing(int piece) => missing[piece];
        /// <summary>How many of a block's pieces the outline leaves out</summary>
        public int Lack(int block) => lack[block];

        readonly int[] owners;
        readonly Vector3 origin;

        /// <summary>The block a piece goes with when a whole one goes: the same for all parts of a cut one</summary>
        public int Owner(int piece) => owners[piece];

        /// <summary>A piece's place on the grid that runs through all blocks; the parts of a cut one share it</summary>
        public Vector2Int Place(int piece)
        {
            Vector3 m = Middle(piece) - origin;
            int r = Mathf.RoundToInt(m.z / Row);
            return new Vector2Int(Mathf.RoundToInt(m.x / Pitch - r * 0.5f), r);
        }

        /// <summary>Its middle in whole centimetres, worked out from its place: no rounding differs between the parts or the machines</summary>
        public Vector2Int Centimetres(int piece)
        {
            var p = Place(piece);
            return new Vector2Int(Mathf.RoundToInt((origin.x + (p.x + p.y * 0.5f) * Pitch) * 100f), Mathf.RoundToInt((origin.z + p.y * Row) * 100f));
        }

        static Vector2[] Ring(float pitch)
        {
            var ring = new Vector2[6];
            for (int k = 0; k < 6; k++) ring[k] = new Vector2(Mathf.Cos((30f + 60f * k) * Mathf.Deg2Rad), Mathf.Sin((30f + 60f * k) * Mathf.Deg2Rad)) * (pitch * 0.5773503f);
            return ring;
        }

        // what of a ring lies within "reach" along "way"
        static List<Vector2> Cut(List<Vector2> ring, Vector2 way, float reach)
        {
            const float close = 1e-4f;
            var kept = new List<Vector2>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                float da = Vector2.Dot(a, way) - reach, db = Vector2.Dot(b, way) - reach;
                if (da <= close) kept.Add(a);
                if (da < -close && db > close || da > close && db < -close) kept.Add(Vector2.Lerp(a, b, da / (da - db)));
            }
            return kept;
        }

        static float Area(List<Vector2> ring)
        {
            float sum = 0f;
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                sum += a.x * b.y - a.y * b.x;
            }
            return sum * 0.5f;
        }

        static Vector2 Beyond(Vector2[] ring, int side)
        {
            Vector2 a = ring[side], b = ring[(side + 1) % ring.Length];
            return (a + b) * 0.5f + new Vector2(b.y - a.y, a.x - b.x).normalized * 0.03f;
        }

        bool InBlock(Vector2 p)
        {
            float x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
            return (Blocks.Hex ? Mathf.Max(x, x * 0.5f + y * RowStep) : Mathf.Max(x, y)) <= Blocks.Pitch * 0.5f;
        }

        int InBlockAt(Vector2 p)
        {
            float r = p.y / Row, q = p.x / Pitch - r * 0.5f, s = -q - r;
            int qi = Mathf.RoundToInt(q), ri = Mathf.RoundToInt(r), si = Mathf.RoundToInt(s);
            float dq = Mathf.Abs(qi - q), dr = Mathf.Abs(ri - r), ds = Mathf.Abs(si - s);
            if (dq > dr && dq > ds) qi = -ri - si;
            else if (dr > ds) ri = -qi - si;
            if (numbers.TryGetValue(new Vector2Int(qi, ri), out int k)) return k;
            // right on the outline
            float best = float.MaxValue;
            for (int i = 0; i < Per; i++)
            {
                float d = (middles[i] - p).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                k = i;
            }
            return k;
        }

        public int Count => Blocks.Count * Per;
        public int BlockOf(int piece) => piece / Per;
        /// <summary>From the block's middle, going round</summary>
        public Vector2[] Outline(int piece) => outlines[piece % Per];
        /// <summary>From the block's middle; of a cut piece the whole one's</summary>
        public Vector2 Own(int piece) => middles[piece % Per];

        public Vector3 Middle(int piece)
        {
            Vector2 own = middles[piece % Per];
            return Blocks.Middle(piece / Per) + new Vector3(own.x, 0f, own.y);
        }

        /// <summary>The piece under a point, or -1 past the edge</summary>
        public int At(Vector3 local)
        {
            int block = Blocks.At(local);
            if (block < 0) return -1;
            Vector3 off = local - Blocks.Middle(block);
            return block * Per + InBlockAt(new Vector2(off.x, off.z));
        }

        /// <summary>The piece past one side of a piece, or -1: the floor's edge</summary>
        public int Past(int piece, int side)
        {
            int k = piece % Per, block = piece / Per, next = past[k][side];
            if (next >= 0) return block * Per + next;
            Vector2 beyond = Beyond(outlines[k], side);
            return At(Blocks.Middle(block) + new Vector3(beyond.x, 0f, beyond.y));
        }

        /// <summary>The same small number on every machine (0..1), and for all parts of a cut piece</summary>
        public float Own01(int piece)
        {
            var p = Place(piece);
            unchecked
            {
                uint h = (uint)(p.x * 73856093 ^ p.y * 19349663) * 2654435761u;
                h ^= h >> 15;
                return (h & 255) / 255f;
            }
        }
    }
}
