using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The paint war's floor as fine texels (0 bare, 1-8 a paint), with how many each paint holds. Positions are metres from the floor's low corner.
    /// The host's is the score; a client's is what it shows, painted from the cars it sees and put right by the host's rows (<see cref="Decode"/>).
    /// </summary>
    public sealed class PaintGrid
    {
        public const int MaxPaint = 8;

        /// <summary>Texels a side, and one texel's side in metres.</summary>
        public readonly int Side;
        public readonly float Texel;

        /// <summary>Texels held by each paint; [0] the bare ones that can take paint.</summary>
        public readonly int[] Counts = new int[MaxPaint + 1];

        /// <summary>Texels that can take paint (not under something solid).</summary>
        public int Paintable { get; private set; }

        /// <summary>A client's: remember when a texel was painted here, so the host's older rows leave it alone a while.</summary>
        public bool TrackStamps;

        readonly byte[] cells;
        readonly bool[] solid;
        readonly ushort[] stampedAt;
        ushort tick = 1;
        int dirtyX0, dirtyZ0, dirtyX1 = -1, dirtyZ1 = -1;

        public PaintGrid(int side, float texel)
        {
            Side = side;
            Texel = texel;
            cells = new byte[side * side];
            solid = new bool[side * side];
            stampedAt = new ushort[side * side];
            Paintable = side * side;
            Counts[0] = Paintable;
        }

        /// <summary>The solid texels from a coarser mask (<paramref name="factor"/> texels a cell, a cell solid where it has <paramref name="solidBit"/>); bares the floor.</summary>
        public void SetMask(byte[] coarse, int coarseSide, int factor, byte solidBit)
        {
            Paintable = 0;
            for (int z = 0; z < Side; z++)
            for (int x = 0; x < Side; x++)
            {
                int cx = Mathf.Min(x / factor, coarseSide - 1), cz = Mathf.Min(z / factor, coarseSide - 1);
                bool blocked = coarse != null && (coarse[cz * coarseSide + cx] & solidBit) != 0;
                solid[z * Side + x] = blocked;
                if (!blocked) Paintable++;
            }
            Clear();
        }

        /// <summary>Bare floor again.</summary>
        public void Clear()
        {
            System.Array.Clear(cells, 0, cells.Length);
            System.Array.Clear(stampedAt, 0, stampedAt.Length);
            System.Array.Clear(Counts, 0, Counts.Length);
            Counts[0] = Paintable;
            tick = 1;
            MarkAllDirty();
        }

        /// <summary>One more step of the clock the stamps are timed by.</summary>
        public void NextTick()
        {
            if (++tick == 0) tick = 1;
        }

        public bool IsSolid(int x, int z) => x < 0 || z < 0 || x >= Side || z >= Side || solid[z * Side + x];
        public byte At(int x, int z) => x < 0 || z < 0 || x >= Side || z >= Side ? (byte)0 : cells[z * Side + x];
        public byte AtPoint(float x, float z) => At(Mathf.FloorToInt(x / Texel), Mathf.FloorToInt(z / Texel));

        public void MarkAllDirty()
        {
            dirtyX0 = dirtyZ0 = 0;
            dirtyX1 = dirtyZ1 = Side - 1;
        }

        /// <summary>The texels changed since the last call, as a rectangle (inclusive); false: none.</summary>
        public bool TakeDirty(out int x0, out int z0, out int x1, out int z1)
        {
            x0 = dirtyX0;
            z0 = dirtyZ0;
            x1 = dirtyX1;
            z1 = dirtyZ1;
            if (dirtyX1 < dirtyX0) return false;
            dirtyX0 = dirtyZ0 = int.MaxValue;
            dirtyX1 = dirtyZ1 = -1;
            return true;
        }

        void Set(int x, int z, int index, byte paint)
        {
            byte old = cells[index];
            if (old == paint) return;
            cells[index] = paint;
            Counts[old]--;
            Counts[paint]++;
            if (x < dirtyX0) dirtyX0 = x;
            if (x > dirtyX1) dirtyX1 = x;
            if (z < dirtyZ0) dirtyZ0 = z;
            if (z > dirtyZ1) dirtyZ1 = z;
        }

        /// <summary>Paints the texels whose middles lie in a rectangle centred at (cx, cz), its long side along the unit heading (fx, fz).</summary>
        public void StampRect(float cx, float cz, float fx, float fz, float halfWidth, float halfLength, byte paint)
        {
            float inv = 1f / Texel;
            float ex = Mathf.Abs(fx) * halfLength + Mathf.Abs(fz) * halfWidth, ez = Mathf.Abs(fz) * halfLength + Mathf.Abs(fx) * halfWidth;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - ex) * inv)), x1 = Mathf.Min(Side - 1, Mathf.FloorToInt((cx + ex) * inv));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((cz - ez) * inv)), z1 = Mathf.Min(Side - 1, Mathf.FloorToInt((cz + ez) * inv));
            for (int z = z0; z <= z1; z++)
            {
                float pz = (z + 0.5f) * Texel - cz;
                int row = z * Side;
                for (int x = x0; x <= x1; x++)
                {
                    float px = (x + 0.5f) * Texel - cx;
                    float along = px * fx + pz * fz, across = px * fz - pz * fx;
                    // one side of each pair open: a texel middle right on an edge counts once, so a strip along the grid is always the footprint wide
                    if (along > halfLength || along <= -halfLength || across > halfWidth || across <= -halfWidth) continue;
                    int i = row + x;
                    if (solid[i]) continue;
                    if (TrackStamps) stampedAt[i] = tick;
                    Set(x, z, i, paint);
                }
            }
        }

        /// <summary>The rectangle of <see cref="StampRect"/> at the second pose and everywhere on the way there from the first (yaw in radians, 0 along +z).</summary>
        public void StampSweep(float ax, float az, float aYaw, float bx, float bz, float bYaw, float halfWidth, float halfLength, byte paint)
        {
            float dx = bx - ax, dz = bz - az;
            float turn = Mathf.Repeat(bYaw - aYaw + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
            float stride = Mathf.Max(Texel, Mathf.Min(halfWidth, halfLength));
            int steps = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(Mathf.Sqrt(dx * dx + dz * dz) / stride, Mathf.Abs(turn) / 0.17f)), 1, 32);
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, yaw = aYaw + turn * t;
                StampRect(ax + dx * t, az + dz * t, Mathf.Sin(yaw), Mathf.Cos(yaw), halfWidth, halfLength, paint);
            }
        }

        /// <summary>Paints the texels whose middles lie within <paramref name="radius"/> of (cx, cz).</summary>
        public void StampDisc(float cx, float cz, float radius, byte paint)
        {
            float inv = 1f / Texel, r2 = radius * radius;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - radius) * inv)), x1 = Mathf.Min(Side - 1, Mathf.FloorToInt((cx + radius) * inv));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((cz - radius) * inv)), z1 = Mathf.Min(Side - 1, Mathf.FloorToInt((cz + radius) * inv));
            for (int z = z0; z <= z1; z++)
            {
                float pz = (z + 0.5f) * Texel - cz;
                int row = z * Side;
                for (int x = x0; x <= x1; x++)
                {
                    float px = (x + 0.5f) * Texel - cx;
                    if (px * px + pz * pz > r2) continue;
                    int i = row + x;
                    if (solid[i]) continue;
                    if (TrackStamps) stampedAt[i] = tick;
                    Set(x, z, i, paint);
                }
            }
        }

        /// <summary>The most bytes <see cref="Encode"/> writes for this many rows.</summary>
        public int EncodedMax(int rows) => 1 + (rows * Side + 1) / 2;

        const byte Raw = 0, Runs = 1;

        /// <summary>
        /// Rows [firstRow, firstRow + rows) into <paramref name="buffer"/> (at least <see cref="EncodedMax"/> long); returns the length.
        /// Byte 0 says how: runs (paint, length 1-255) or, where that would be longer, two texels a byte.
        /// </summary>
        public int Encode(int firstRow, int rows, byte[] buffer)
        {
            int start = firstRow * Side, count = rows * Side, limit = EncodedMax(rows);
            buffer[0] = Runs;
            int at = 1, i = 0;
            while (i < count)
            {
                byte value = cells[start + i];
                int run = 1;
                while (run < 255 && i + run < count && cells[start + i + run] == value) run++;
                if (at + 2 > limit)
                {
                    at = -1;
                    break;
                }
                buffer[at++] = value;
                buffer[at++] = (byte)run;
                i += run;
            }
            if (at >= 0) return at;
            buffer[0] = Raw;
            at = 1;
            for (i = 0; i < count; i += 2)
                buffer[at++] = (byte)(cells[start + i] | (i + 1 < count ? cells[start + i + 1] << 4 : 0));
            return at;
        }

        /// <summary>
        /// Takes rows written by <see cref="Encode"/>. Texels stamped here in the last <paramref name="holdTicks"/> ticks keep their paint
        /// (the sender had not seen that car there yet; a later pass settles it). False: not such rows, nothing or only part taken.
        /// </summary>
        public bool Decode(int firstRow, int rows, byte[] data, int length, int holdTicks)
        {
            if (data == null || length < 1 || length > data.Length || firstRow < 0 || rows <= 0 || firstRow + rows > Side) return false;
            int start = firstRow * Side, count = rows * Side;
            if (data[0] == Raw)
            {
                if (length != 1 + (count + 1) / 2) return false;
                for (int i = 0; i < count; i++)
                {
                    int b = data[1 + i / 2];
                    if (!Correct(start + i, (i & 1) == 0 ? b & 0x0F : b >> 4, holdTicks)) return false;
                }
                return true;
            }
            if (data[0] != Runs || (length & 1) == 0) return false;
            int done = 0;
            for (int at = 1; at < length; at += 2)
            {
                int value = data[at], run = data[at + 1];
                if (run == 0 || done + run > count) return false;
                for (int k = 0; k < run; k++)
                    if (!Correct(start + done + k, value, holdTicks)) return false;
                done += run;
            }
            return done == count;
        }

        bool Correct(int index, int paint, int holdTicks)
        {
            if (paint > MaxPaint) return false;
            if (solid[index] || cells[index] == paint) return true;
            ushort stamped = stampedAt[index];
            if (holdTicks > 0 && stamped != 0 && (ushort)(tick - stamped) < holdTicks) return true;
            Set(index % Side, index / Side, index, (byte)paint);
            return true;
        }
    }
}
