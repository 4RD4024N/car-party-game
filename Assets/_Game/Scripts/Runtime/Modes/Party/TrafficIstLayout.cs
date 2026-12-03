using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Street plan of the Istanbul map, metres from the city's centre; streets are straight ramps in a bilinear ground</summary>
    public static partial class TrafficIstLayout
    {
        public const float RoadHalf = 6.5f, AvenueHalf = 11f;
        public const float LaneOffset = 3.2f, AvenueLaneOffset = 7.75f;
        /// <summary>Half the tramway strip; track middles from the avenue's line</summary>
        public const float MedianHalf = 4.5f, TrackOffset = 3f;
        public const float Sidewalk = 4.2f;
        public const float RoadLift = 0.07f, MarkLift = 0.11f;
        public const float WallInner = 230f;
        const float StopBackMin = 10f;

        public sealed class Street
        {
            public int index, a, b;
            public float half;
            public bool avenue;
            public Vector3 from, to;
            public Vector3 dir, left;
            public float length;
            /// <summary>Where the crossing's own paving ends, from each end.</summary>
            public float capA, capB;
            public float LaneOffsetHere => avenue ? AvenueLaneOffset : LaneOffset;
            public float StopA => Mathf.Max(StopBackMin, capA + 1.5f);
            public float StopB => Mathf.Max(StopBackMin, capB + 1.5f);
            public Vector3 At(float s, float lateral) => from + dir * s + left * lateral;
        }

        public struct LaneLine
        {
            public int from, to, street;
            public Vector3 start, end;
        }

        public const int NodeCount = 49;
        public static readonly List<Street> Streets = new();
        /// <summary>The streets at each crossing, anticlockwise.</summary>
        public static readonly List<int>[] AtNode = new List<int>[NodeCount];
        static bool ready;

        public static int NodeIndex(int i, int j) => (i - 1) * 7 + j - 1;

        public static void NodeOf(int node, out int i, out int j)
        {
            i = node / 7 + 1;
            j = node % 7 + 1;
        }

        public static Vector3 Lattice(int i, int j)
        {
            int k = j * Lines + i;
            return new Vector3(LatticeX[k], LatticeY[k], LatticeZ[k]);
        }

        public static Vector3 Node(int node)
        {
            NodeOf(node, out int i, out int j);
            return Lattice(i, j);
        }

        public static void Prepare()
        {
            if (ready) return;
            ready = true;
            for (int n = 0; n < NodeCount; n++) AtNode[n] = new List<int>();
            bool Missing((int i, int j)[] list, int i, int j)
            {
                foreach (var e in list) if (e.i == i && e.j == j) return true;
                return false;
            }
            for (int j = 1; j <= 7; j++)
                for (int i = 1; i <= 6; i++)
                    if (!Missing(MissingAlongX, i, j)) AddStreet(NodeIndex(i, j), NodeIndex(i + 1, j), false);
            for (int i = 1; i <= 7; i++)
                for (int j = 1; j <= 6; j++)
                    if (!Missing(MissingAlongZ, i, j)) AddStreet(NodeIndex(i, j), NodeIndex(i, j + 1), i == AvenueColumn);
            for (int n = 0; n < NodeCount; n++)
            {
                int node = n;
                float Angle(int s)
                {
                    Vector3 d = Away(Streets[s], node);
                    return Mathf.Atan2(d.z, d.x);
                }
                AtNode[n].Sort((x, y) => Angle(x).CompareTo(Angle(y)));
            }
            foreach (var s in Streets)
            {
                s.capA = Cap(s, s.a);
                s.capB = Cap(s, s.b);
            }
            BakeHeights();
        }

        static void AddStreet(int a, int b, bool avenue)
        {
            Vector3 from = Node(a), to = Node(b);
            Vector3 d = to - from;
            d.y = 0f;
            float length = d.magnitude;
            d /= length;
            var street = new Street
            {
                index = Streets.Count, a = a, b = b, avenue = avenue, half = avenue ? AvenueHalf : RoadHalf,
                from = from, to = to, dir = d, left = new Vector3(-d.z, 0f, d.x), length = length,
            };
            Streets.Add(street);
            AtNode[a].Add(street.index);
            AtNode[b].Add(street.index);
        }

        public static Vector3 Away(Street s, int node) => node == s.a ? s.dir : -s.dir;

        // far enough that the street's edges have parted from every other street's
        static float Cap(Street s, int node)
        {
            float cap = s.half * 0.6f;
            Vector3 d = Away(s, node);
            foreach (int other in AtNode[node])
            {
                if (other == s.index) continue;
                var o = Streets[other];
                float cos = Vector3.Dot(d, Away(o, node));
                float angle = Mathf.Acos(Mathf.Clamp(cos, -1f, 1f)) * Mathf.Rad2Deg;
                if (angle >= 150f) continue;
                cap = Mathf.Max(cap, (o.half + s.half * Mathf.Max(0f, cos)) / Mathf.Sin(angle * Mathf.Deg2Rad));
            }
            return cap + 0.8f;
        }

        /// <summary>Right-hand traffic, one lane each way (the avenue's outside the tramway)</summary>
        public static IEnumerable<LaneLine> Lanes()
        {
            Prepare();
            foreach (var s in Streets)
            {
                float offset = s.LaneOffsetHere;
                // driving a to b, right is -left
                Vector3 p0 = s.At(s.StopA, -offset), p1 = s.At(s.length - s.StopB, -offset);
                p0.y = RoadY(p0.x, p0.z);
                p1.y = RoadY(p1.x, p1.z);
                yield return new LaneLine { from = s.a, to = s.b, street = s.index, start = p0, end = p1 };
                Vector3 q0 = s.At(s.length - s.StopB, offset), q1 = s.At(s.StopA, offset);
                q0.y = RoadY(q0.x, q0.z);
                q1.y = RoadY(q1.x, q1.z);
                yield return new LaneLine { from = s.b, to = s.a, street = s.index, start = q0, end = q1 };
            }
        }

        // cell (i, j) a point lies in (south-west line numbers) and where in it (u along x, v along z)
        static bool Locate(float x, float z, int i, int j, out float u, out float v)
        {
            int k = j * Lines + i;
            float x0 = LatticeX[k], x1 = LatticeX[k + 1], x2 = LatticeX[k + Lines + 1], x3 = LatticeX[k + Lines];
            float z0 = LatticeZ[k], z1 = LatticeZ[k + 1], z2 = LatticeZ[k + Lines + 1], z3 = LatticeZ[k + Lines];
            u = 0.5f;
            v = 0.5f;
            // newton on the bilinear map; cells are near parallelograms so it settles fast
            for (int step = 0; step < 6; step++)
            {
                float a = (1 - u) * (1 - v), b = u * (1 - v), c = u * v, d = (1 - u) * v;
                float fx = a * x0 + b * x1 + c * x2 + d * x3 - x;
                float fz = a * z0 + b * z1 + c * z2 + d * z3 - z;
                float xu = (1 - v) * (x1 - x0) + v * (x2 - x3), xv = (1 - u) * (x3 - x0) + u * (x2 - x1);
                float zu = (1 - v) * (z1 - z0) + v * (z2 - z3), zv = (1 - u) * (z3 - z0) + u * (z2 - z1);
                float det = xu * zv - xv * zu;
                if (Mathf.Abs(det) < 1e-5f) return false;
                u -= (fx * zv - fz * xv) / det;
                v -= (fz * xu - fx * zu) / det;
            }
            return u >= -0.0006f && u <= 1.0006f && v >= -0.0006f && v <= 1.0006f;
        }

        static float Bilinear(int i, int j, float u, float v)
        {
            int k = j * Lines + i;
            return (1 - u) * (1 - v) * LatticeY[k] + u * (1 - v) * LatticeY[k + 1] + u * v * LatticeY[k + Lines + 1] + (1 - u) * v * LatticeY[k + Lines];
        }

        public static Vector3 CellPoint(int i, int j, float u, float v)
        {
            int k = j * Lines + i;
            float a = (1 - u) * (1 - v), b = u * (1 - v), c = u * v, d = (1 - u) * v;
            return new Vector3(
                a * LatticeX[k] + b * LatticeX[k + 1] + c * LatticeX[k + Lines + 1] + d * LatticeX[k + Lines],
                a * LatticeY[k] + b * LatticeY[k + 1] + c * LatticeY[k + Lines + 1] + d * LatticeY[k + Lines],
                a * LatticeZ[k] + b * LatticeZ[k + 1] + c * LatticeZ[k + Lines + 1] + d * LatticeZ[k + Lines]);
        }

        /// <summary>Exact ground height at (x, z) from the centre; past the border it is the border's</summary>
        public static float GroundY(float x, float z)
        {
            x = Mathf.Clamp(x, -Border, Border);
            z = Mathf.Clamp(z, -Border, Border);
            // every lattice line wanders a few metres at most: only cells round the plain guess can hold the point
            int gi = GuessLine(x), gj = GuessLine(z);
            for (int ring = 0; ring <= 2; ring++)
                for (int j = Mathf.Max(0, gj - ring); j <= Mathf.Min(Lines - 2, gj + ring); j++)
                    for (int i = Mathf.Max(0, gi - ring); i <= Mathf.Min(Lines - 2, gi + ring); i++)
                    {
                        if (Mathf.Max(Mathf.Abs(i - gi), Mathf.Abs(j - gj)) != ring) continue;
                        if (Locate(x, z, i, j, out float u, out float v)) return Bilinear(i, j, Mathf.Clamp01(u), Mathf.Clamp01(v));
                    }
            // on a seam, just past every cell's rounding: the guess's cell, held to its edge
            Locate(x, z, gi, gj, out float eu, out float ev);
            return Bilinear(gi, gj, Mathf.Clamp01(eu), Mathf.Clamp01(ev));
        }

        static int GuessLine(float value)
        {
            if (value < -210f) return 0;
            if (value >= 210f) return 7;
            return Mathf.Clamp(1 + Mathf.FloorToInt((value + 210f) / 70f), 1, 6);
        }

        public static float RoadY(float x, float z) => GroundY(x, z) + RoadLift;

        const int BakeSide = 233;
        const float BakeStep = 2f;
        static float[] baked;

        static void BakeHeights()
        {
            baked = new float[BakeSide * BakeSide];
            for (int b = 0; b < BakeSide; b++)
                for (int a = 0; a < BakeSide; a++)
                    baked[b * BakeSide + a] = GroundY(-232f + a * BakeStep, -232f + b * BakeStep);
        }

        /// <summary>Street car's height at (x, z): the road's, from a table of 2 m squares (cheap per car per step)</summary>
        public static float CarY(float x, float z)
        {
            Prepare();
            float fx = Mathf.Clamp((x + 232f) / BakeStep, 0f, BakeSide - 1.001f), fz = Mathf.Clamp((z + 232f) / BakeStep, 0f, BakeSide - 1.001f);
            int a = (int)fx, b = (int)fz;
            float s = fx - a, t = fz - b;
            int k = b * BakeSide + a;
            return RoadLift + (1 - s) * (1 - t) * baked[k] + s * (1 - t) * baked[k + 1] + s * t * baked[k + BakeSide + 1] + (1 - s) * t * baked[k + BakeSide];
        }

        /// <summary>What stands in a cell (ghost ring cells: R, the sea's row: P)</summary>
        public static char CellKind(int i, int j)
        {
            if (j == 0) return 'P';
            if (i == 0 || i == 7 || j == 7) return 'R';
            return CellPlan[j - 1][i - 1];
        }

        /// <summary>The street along one side of a cell, or null; sides 0 south, 1 east, 2 north, 3 west</summary>
        public static Street SideStreet(int i, int j, int side)
        {
            int ai, aj, bi, bj;
            switch (side)
            {
                case 0: (ai, aj, bi, bj) = (i, j, i + 1, j); break;
                case 1: (ai, aj, bi, bj) = (i + 1, j, i + 1, j + 1); break;
                case 2: (ai, aj, bi, bj) = (i, j + 1, i + 1, j + 1); break;
                default: (ai, aj, bi, bj) = (i, j, i, j + 1); break;
            }
            if (ai < 1 || ai > 7 || aj < 1 || aj > 7 || bi < 1 || bi > 7 || bj < 1 || bj > 7) return null;
            int a = NodeIndex(ai, aj), b = NodeIndex(bi, bj);
            foreach (int s in AtNode[a])
                if (Streets[s].b == b || Streets[s].a == b) return Streets[s];
            return null;
        }

        /// <summary>Cell shrunk inwards (level, y 0), corners anticlockwise from south-west: street sides by half width + fromStreet, others by plain, border sides to the wall + 1 m</summary>
        public static Vector3[] CellInner(int i, int j, float fromStreet, float plain)
        {
            Vector3[] c = { Lattice(i, j), Lattice(i + 1, j), Lattice(i + 1, j + 1), Lattice(i, j + 1) };
            var a = new Vector2[4];
            var d = new Vector2[4];
            for (int side = 0; side < 4; side++)
            {
                Vector2 p = new(c[side].x, c[side].z), q = new(c[(side + 1) % 4].x, c[(side + 1) % 4].z);
                Vector2 along = (q - p).normalized;
                Vector2 inward = new(-along.y, along.x);
                var street = SideStreet(i, j, side);
                bool border = (side == 0 && j == 0) || (side == 1 && i == Lines - 2) || (side == 2 && j == Lines - 2) || (side == 3 && i == 0);
                float inset = border ? Border - WallInner + 1f : street != null ? street.half + fromStreet : plain;
                a[side] = p + inward * inset;
                d[side] = along;
            }
            var inner = new Vector3[4];
            for (int k = 0; k < 4; k++)
            {
                int prev = (k + 3) % 4;
                float det = d[prev].x * d[k].y - d[prev].y * d[k].x;
                Vector2 w = a[k] - a[prev];
                float t = (w.x * d[k].y - w.y * d[k].x) / det;
                Vector2 p = a[prev] + d[prev] * t;
                inner[k] = new Vector3(p.x, 0f, p.y);
            }
            return inner;
        }

        /// <summary>At least fromKerb from the kerb of every street, crossing mouths too</summary>
        public static bool ClearOfStreets(Vector3 p, float fromKerb)
        {
            foreach (var s in Streets)
            {
                Vector3 r = p - s.from;
                r.y = 0f;
                float along = Mathf.Clamp(Vector3.Dot(r, s.dir), 0f, s.length);
                Vector3 c = s.dir * along - r;
                if (c.magnitude < s.half + fromKerb) return false;
            }
            return true;
        }

        public static bool RectClear(Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth, float fromKerb)
        {
            for (int a = -2; a <= 2; a++)
                for (int b = -2; b <= 2; b++)
                {
                    if (Mathf.Abs(a) != 2 && Mathf.Abs(b) != 2) continue;
                    Vector3 p = middle + right * (halfWidth * a * 0.5f) + forward * (halfDepth * b * 0.5f);
                    if (Mathf.Abs(p.x) > WallInner - 0.8f || Mathf.Abs(p.z) > WallInner - 0.8f) return false;
                    if (!ClearOfStreets(p, fromKerb)) return false;
                }
            return true;
        }

        /// <summary>One track from the avenue's sea end to its top, level offsets from the centre; side -1 west, +1 east</summary>
        public static List<Vector3> TrackLine(int side, float endMargin)
        {
            Prepare();
            var points = new List<Vector3>();
            var chain = new List<Street>();
            for (int j = 1; j <= 6; j++) chain.Add(SideStreet(AvenueColumn, j, 3));
            for (int k = 0; k < chain.Count; k++)
            {
                var s = chain[k];
                if (k == 0) points.Add(s.At(s.capA + endMargin, -side * TrackOffset));
                if (k > 0)
                {
                    // bend at the crossing: the two lines meet about half way between their offsets
                    var last = chain[k - 1];
                    Vector3 mean = (last.left + s.left).normalized;
                    float stretch = 1f / Mathf.Max(0.8f, Vector3.Dot(mean, s.left));
                    points.Add(s.from + mean * (-side * TrackOffset * stretch));
                }
                if (k == chain.Count - 1) points.Add(s.At(s.length - s.capB - endMargin, -side * TrackOffset));
            }
            return points;
        }

        /// <summary>Avenue stretches with a tram stop, numbered from the sea (the last is the top terminus)</summary>
        public static readonly int[] StopStretches = { 1, 3, 5 };
        public const int TerminusStretch = 5;
        /// <summary>How far from a crossing's mouth a tram stands at a terminus (its half length and a little)</summary>
        public const float TerminusBack = 8f;

        /// <summary>Where a stop's middle stands along its stretch, from the southern crossing</summary>
        public static float StopAlong(int stretch)
        {
            Prepare();
            var s = SideStreet(AvenueColumn, stretch + 1, 3);
            return stretch == TerminusStretch ? s.length - s.capB - TerminusBack : (s.capA + s.length - s.capB) * 0.5f;
        }
    }
}
