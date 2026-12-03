using System;
using System.Collections.Generic;

namespace CarParty.Modes
{
    /// <summary>Savana's shape and mines as pure numbers: one 40 m lane splits round the kopje, right short and mined, left long and sparse
    /// metres from the field's middle, x across, z towards the finish; Columns x Rows squares of Cell m
    /// <code>
    /// z  180 +  stem  x 5..45                     row 71
    ///     70 +  the left lane comes back
    ///     20 |  left lane x -45..-25 | kopje | right lane x 25..45
    ///    -60 |
    ///   -110 +  the left lane swings out          row 14
    ///   -180 +  stem  x 5..45                     row 0
    /// </code>
    /// </summary>
    public static class MineSavannaLayout
    {
        public const int Columns = 18, Rows = 72;
        public const float Cell = 5f;
        public const float HalfWidth = Columns * Cell * 0.5f, HalfLength = Rows * Cell * 0.5f;

        public const float StemLeft = 5f, StemRight = 45f, RiskLeft = 25f, SafeLeft = -45f, SafeRight = -25f;
        const float ForkZ = -110f, OutZ = -60f, BackZ = 20f, MergeZ = 70f;
        const float IslandSouth = -105f, IslandOutZ = -55f, IslandBackZ = 15f, IslandNorth = 65f;

        public enum Lane : byte { None, Stem, Safe, Risk }

        const float StemShare = 0.4f, SafeShare = 0.3f, RiskShare = 0.75f;
        const int BandRows = 8; // Quotas per band, so a lane's mines do not bunch up by chance.

        public static float OuterLeft(float z)
        {
            if (z <= ForkZ || z >= MergeZ) return StemLeft;
            if (z < OutZ) return StemLeft - (z - ForkZ);
            if (z <= BackZ) return SafeLeft;
            return SafeLeft + (z - BackZ);
        }

        public static float InnerLeft(float z)
        {
            if (z < IslandOutZ) return RiskLeft - (z - IslandSouth);
            if (z <= IslandBackZ) return SafeRight;
            return SafeRight + (z - IslandBackZ);
        }

        static bool OnIsland(float z) => z > IslandSouth && z < IslandNorth;

        public static bool Inside(float x, float z)
        {
            if (z < -HalfLength || z > HalfLength || x > StemRight || x < OuterLeft(z)) return false;
            if (!OnIsland(z)) return true;
            return x <= InnerLeft(z) || x >= RiskLeft;
        }

        /// <summary>Whether a 1 m sand quad is laid: driving surface plus just under the fences, whose plinths hide the stepped edge</summary>
        public static bool SandAt(float x, float z)
        {
            const float m = 0.45f;
            return Inside(x - m, z - m) || Inside(x + m, z - m) || Inside(x - m, z + m) || Inside(x + m, z + m);
        }

        static Lane[] lanes;

        public static Lane LaneOf(int column, int row)
        {
            if (column < 0 || row < 0 || column >= Columns || row >= Rows) return Lane.None;
            lanes ??= BuildLanes();
            return lanes[row * Columns + column];
        }

        public static bool InMask(int column, int row) => LaneOf(column, row) != Lane.None;

        public static bool InMask(int index) => index >= 0 && index < Columns * Rows && InMask(index % Columns, index / Columns);

        static Lane[] BuildLanes()
        {
            var result = new Lane[Columns * Rows];
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    float x0 = c * Cell - HalfWidth, x1 = x0 + Cell, z0 = r * Cell - HalfLength, z1 = z0 + Cell;
                    if (!(Inside(x0, z0) && Inside(x1, z0) && Inside(x0, z1) && Inside(x1, z1))) continue;
                    float zMid = (z0 + z1) * 0.5f;
                    if (OnIsland(z0) || OnIsland(z1) || OnIsland(zMid))
                    {
                        if (x0 >= RiskLeft) { result[r * Columns + c] = Lane.Risk; continue; }
                        if (x1 > RiskLeft) continue;
                        if (x1 > InnerLeft(z0) + 0.001f || x1 > InnerLeft(z1) + 0.001f) continue;
                        result[r * Columns + c] = Lane.Safe;
                    }
                    else result[r * Columns + c] = Lane.Stem;
                }
            return result;
        }

        static bool[] WaysThrough(Lane lane)
        {
            var can = new bool[Columns * Rows];
            for (int r = Rows - 1; r >= 0; r--)
                for (int c = 0; c < Columns; c++)
                {
                    var here = LaneOf(c, r);
                    if (here != Lane.Stem && here != lane) continue;
                    if (r == Rows - 1) { can[r * Columns + c] = true; continue; }
                    for (int n = Math.Max(0, c - 1); n <= Math.Min(Columns - 1, c + 1); n++)
                        if (can[(r + 1) * Columns + n]) { can[r * Columns + c] = true; break; }
                }
            return can;
        }

        static void WalkWay(Lane lane, bool[] safe, Random random)
        {
            var can = WaysThrough(lane);
            var starts = new List<int>();
            for (int c = 0; c < Columns; c++) if (can[c]) starts.Add(c);
            int column = starts[random.Next(starts.Count)];
            var next = new List<int>(3);
            for (int r = 0; r < Rows; r++)
            {
                safe[r * Columns + column] = true;
                if (r == Rows - 1) break;
                next.Clear();
                for (int n = Math.Max(0, column - 1); n <= Math.Min(Columns - 1, column + 1); n++)
                    if (can[(r + 1) * Columns + n]) next.Add(n);
                int pick = next.Contains(column) && random.NextDouble() < 0.5 ? column : next[random.Next(next.Count)];
                if (pick != column)
                {
                    // a step to the side passes the corner: both squares beside it stay clear (one may be behind the fence)
                    safe[r * Columns + pick] = true;
                    safe[(r + 1) * Columns + column] = true;
                }
                column = pick;
            }
        }

        /// <summary>Lays the mines: safe ways through both lanes, then per lane and band a quota; none outside the mask or in the first two and last rows; scale scales every share</summary>
        public static void LayMines(bool[] mines, Random random, float scale = 1f)
        {
            Array.Clear(mines, 0, mines.Length);
            var safe = new bool[Columns * Rows];
            WalkWay(Lane.Safe, safe, random);
            WalkWay(Lane.Risk, safe, random);
            WalkWay(Lane.Safe, safe, random);
            LayLane(Lane.Stem, StemShare * scale, mines, safe, random);
            LayLane(Lane.Safe, SafeShare * scale, mines, safe, random);
            LayLane(Lane.Risk, RiskShare * scale, mines, safe, random);
        }

        static void LayLane(Lane lane, float share, bool[] mines, bool[] safe, Random random)
        {
            for (int band = 0; band * BandRows < Rows; band++)
            {
                var free = new List<int>();
                for (int r = band * BandRows; r < Math.Min(Rows, (band + 1) * BandRows); r++)
                {
                    if (r < 2 || r >= Rows - 1) continue;
                    for (int c = 0; c < Columns; c++)
                        if (LaneOf(c, r) == lane && !safe[r * Columns + c]) free.Add(r * Columns + c);
                }
                for (int i = free.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (free[i], free[j]) = (free[j], free[i]);
                }
                int quota = (int)Math.Round(free.Count * Math.Min(1f, share));
                for (int i = 0; i < quota; i++) mines[free[i]] = true;
            }
        }

        public static bool BotPrefersRisk(float aggression, int slot)
        {
            double v = aggression * 0.6 + Math.Abs(slot) * 0.381966;
            return v - Math.Floor(v) > 0.5;
        }

        /// <summary>What a bot's plan adds to a square: nearly forbidden off the mask (a blown-off bot still finds its way back), a price on the lane not chosen</summary>
        public static float BotExtraCost(int column, int row, bool prefersRisk)
        {
            var lane = LaneOf(column, row);
            if (lane == Lane.None) return 1000f;
            if (lane == Lane.Safe && prefersRisk || lane == Lane.Risk && !prefersRisk) return 30f;
            return 0f;
        }

        public const float StemMiddle = (StemLeft + StemRight) * 0.5f;
        const int StemColumns = (int)((StemRight - StemLeft) / Cell);

        public static (float x, float z) Spawn(int slot)
        {
            int i = Math.Abs(slot);
            return (StemLeft + (i % StemColumns + 0.5f) * Cell, -HalfLength - 8f - i / StemColumns * 7f);
        }

        public static (float x, float z) Parking(int slot) => (StemLeft + (Math.Abs(slot) % StemColumns + 0.5f) * Cell, HalfLength + 28f);

        /// <summary>The fence lines (polylines, x then z), walked once each. Start and finish are closed behind.</summary>
        public static readonly (float x, float z)[][] FenceLines =
        {
            new[] { (StemLeft, -HalfLength - 30f), (StemLeft, ForkZ), (SafeLeft, OutZ), (SafeLeft, BackZ), (StemLeft, MergeZ), (StemLeft, HalfLength + 40f) },
            new[] { (StemRight, -HalfLength - 30f), (StemRight, HalfLength + 40f) },
            new[] { (RiskLeft, IslandSouth), (SafeRight, IslandOutZ), (SafeRight, IslandBackZ), (RiskLeft, IslandNorth), (RiskLeft, IslandSouth) },
            new[] { (StemLeft, -HalfLength - 30f), (StemRight, -HalfLength - 30f) },
            new[] { (StemLeft, HalfLength + 40f), (StemRight, HalfLength + 40f) },
        };

        // Everything below stands outside the fences; MineSavannaTest checks that it does.

        /// <summary>The acacias: x, z, turn (degrees), size. The first four are on the island.</summary>
        public static readonly (float x, float z, float yaw, float size)[] Acacias =
        {
            (-17f, 12f, 40f, 1f), (-19f, -48f, 200f, 1.1f), (21f, 10f, 110f, 0.8f), (21f, -52f, 300f, 0.85f),
            (-38f, -150f, 15f, 1.15f), (-36f, -122f, 160f, 0.9f), (-8f, -170f, 260f, 0.8f),
            (-14f, 110f, 90f, 1.1f), (-34f, 142f, 220f, 1f), (-6f, 162f, 310f, 0.85f),
            (60f, -150f, 30f, 1.1f), (63f, -72f, 145f, 1f), (58f, 2f, 280f, 1.2f), (66f, 62f, 75f, 0.9f), (60f, 132f, 190f, 1.05f),
            (-62f, -20f, 120f, 1.15f), (-76f, -62f, 10f, 0.9f), (-66f, 42f, 240f, 1f), (-78f, 100f, 60f, 1.1f), (84f, -24f, 330f, 1f),
        };

        /// <summary>The kopjes: x, z, turn, how much bigger than the model's 20 x 40 x 8. The first is the great one.</summary>
        public static readonly (float x, float z, float yaw, float scale)[] Kopjes =
        {
            (0f, -20f, 0f, 1.6f), (17f, -75f, 180f, 0.7f), (17f, 35f, 0f, 0.7f),
        };

        /// <summary>Walks that go back and forth, outside the fence: from, to, metres a second, how many in the herd.</summary>
        public static readonly (float x0, float z0, float x1, float z1, float speed, int count)[] GiraffeWalks =
        {
            (54f, -170f, 54f, 165f, 1.5f, 3),
            (-54f, -110f, -54f, 110f, 1.2f, 2),
        };

        public static readonly (float x0, float z0, float x1, float z1, float speed, int count)[] ZebraWalks =
        {
            (-30f, -172f, -12f, -118f, 1.9f, 5),
            (-26f, 90f, -10f, 172f, 2.2f, 4),
            (78f, -130f, 78f, 110f, 2.6f, 6),
        };
    }
}
