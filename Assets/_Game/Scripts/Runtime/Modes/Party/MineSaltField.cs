using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The layout of <b>Tuz Gölü</b>, the minefield's S-curve: which squares of the mode's grid are on the course, how far
    /// along it a point is, where the safe ways and the mines go, and how a bot plans its way. Plain numbers, the same on
    /// every machine; the art is <see cref="MineSaltArena"/>'s.
    /// <para>
    /// The middle line runs (local x, z, from <see cref="Center"/>): straight along +x at z = -2R up to x = 0, half a circle
    /// round (0, -R) through (R, -R) to (0, 0), half a circle round (0, R) through (-R, R) to (0, 2R), straight along +x to
    /// the finish. So the car heads east, north, west, north, east: rows of the grid say nothing about progress, the
    /// distance along the line (<see cref="Project"/>) does. The grid is the box round it.
    /// </para>
    /// </summary>
    public sealed class MineSaltField
    {
        public const int Columns = 32, Rows = 56;
        public const float CellSize = 5f;
        public static readonly Vector3 Center = new(-4400f, 300f, 0f);

        /// <summary>The bends' radius, the course's half width between the walls' faces.</summary>
        public const float Radius = 60f, HalfWidth = 20f;
        /// <summary>The straight field before the first bend and after the last one (the start line is at x = -RunIn, the finish at x = +RunIn).</summary>
        public const float RunIn = 30f;
        /// <summary>The solid ground behind the start line and past the finish.</summary>
        public const float StartApron = 30f, FinishApron = 40f;

        public static float ArcLength => Mathf.PI * Radius;
        /// <summary>The finish line, in metres along the middle line from the start line.</summary>
        public static float FinishAlong => 2f * RunIn + 2f * ArcLength;

        const float HalfW = Columns * CellSize * 0.5f, HalfL = Rows * CellSize * 0.5f;
        // Every point between the walls is in a field square: half a square's diagonal past the wall's face.
        const float FieldReach = HalfWidth + 3.6f;
        // The floor reaches this far from the middle line (past the wall and any crater beside it).
        const float FloorReach = 32f;
        // Where the safe ways and the bots stay, clear of the walls.
        const float WayReach = 13f, CleanReach = 15.5f, TightReach = 18f;
        const float MineFrom = 8f, MineBeforeFinish = 5f, SectionLength = 40f, PlanAhead = 45f;
        const byte Untouched = 0, Blown = 2;
        const float BlownCost = 0.3f, SideStepCost = 1.2f;

        readonly float[] along = new float[Columns * Rows];
        readonly float[] sideways = new float[Columns * Rows];
        readonly bool[] field = new bool[Columns * Rows];
        readonly bool[] floor = new bool[Columns * Rows];
        readonly int[] order; // the field squares, nearest the start first
        readonly float[] planCost = new float[Columns * Rows];
        readonly int[] planFrom = new int[Columns * Rows];
        readonly int[] planStamp = new int[Columns * Rows];
        int stamp;

        /// <summary>Square states (the mode's replicated cells): set by the arena.</summary>
        public Func<int, byte> CellState = _ => Untouched;

        public MineSaltField()
        {
            var list = new List<int>();
            for (int i = 0; i < along.Length; i++)
            {
                Project(LocalX(i), LocalZ(i), out along[i], out sideways[i]);
                float away = Mathf.Abs(sideways[i]);
                floor[i] = away <= FloorReach;
                field[i] = away <= FieldReach && along[i] >= MineFrom && along[i] <= FinishAlong - MineBeforeFinish;
                if (field[i]) list.Add(i);
            }
            list.Sort((a, b) => along[a].CompareTo(along[b]));
            order = list.ToArray();
        }

        public int FieldCells => order.Length;

        static float LocalX(int index) => (index % Columns + 0.5f) * CellSize - HalfW;
        static float LocalZ(int index) => (index / Columns + 0.5f) * CellSize - HalfL;

        static int LocalCell(float x, float z)
        {
            int c = Mathf.FloorToInt((x + HalfW) / CellSize), r = Mathf.FloorToInt((z + HalfL) / CellSize);
            return c < 0 || r < 0 || c >= Columns || r >= Rows ? -1 : r * Columns + c;
        }

        public bool IsField(int index) => index >= 0 && index < field.Length && field[index];
        public bool IsFloor(int index) => index >= 0 && index < floor.Length && floor[index];

        /// <summary>The floor mesh has this point's quad (the mode's sand strips skip the rest).</summary>
        public bool HasFloorAt(Vector3 world) => IsFloor(LocalCell(world.x - Center.x, world.z - Center.z));

        // ================= The middle line =================

        /// <summary>
        /// A local point onto the middle line: metres along it (negative before the start line, past
        /// <see cref="FinishAlong"/> after the finish) and metres off it, left of the way of travel positive.
        /// </summary>
        public static void Project(float x, float z, out float alongLine, out float off)
        {
            const float R = Radius, HalfPi = Mathf.PI * 0.5f;
            float arc = ArcLength;
            // The start straight (runs on behind the start line).
            float cx = Mathf.Min(x, 0f), bestSq = Sq(x - cx) + Sq(z + 2f * R);
            alongLine = RunIn + cx;
            off = z + 2f * R;
            // The first bend, round (0, -R), east side.
            float dz = z + R, phi = Mathf.Clamp(Mathf.Atan2(dz, x), -HalfPi, HalfPi);
            float d = Sq(x - R * Mathf.Cos(phi)) + Sq(dz - R * Mathf.Sin(phi));
            if (d < bestSq)
            {
                bestSq = d;
                alongLine = RunIn + (phi + HalfPi) * R;
                off = R - Mathf.Sqrt(x * x + dz * dz);
            }
            // The second bend, round (0, R), west side.
            dz = z - R;
            phi = Mathf.Clamp(Mathf.Atan2(dz, -x), -HalfPi, HalfPi);
            d = Sq(-x - R * Mathf.Cos(phi)) + Sq(dz - R * Mathf.Sin(phi));
            if (d < bestSq)
            {
                bestSq = d;
                alongLine = RunIn + arc + (phi + HalfPi) * R;
                off = Mathf.Sqrt(x * x + dz * dz) - R;
            }
            // The last straight (runs on past the finish).
            cx = Mathf.Max(x, 0f);
            d = Sq(x - cx) + Sq(z - 2f * R);
            if (d < bestSq)
            {
                alongLine = RunIn + 2f * arc + cx;
                off = z - 2f * R;
            }
        }

        static float Sq(float v) => v * v;

        /// <summary>The local point (x, z) <paramref name="alongLine"/> along the middle line, <paramref name="off"/> to its left.</summary>
        public static void PointAt(float alongLine, float off, out float x, out float z)
        {
            const float R = Radius, HalfPi = Mathf.PI * 0.5f;
            float arc = ArcLength;
            if (alongLine < RunIn)
            {
                x = alongLine - RunIn;
                z = -2f * R + off;
            }
            else if (alongLine < RunIn + arc)
            {
                float phi = (alongLine - RunIn) / R - HalfPi, r = R - off;
                x = r * Mathf.Cos(phi);
                z = r * Mathf.Sin(phi) - R;
            }
            else if (alongLine < RunIn + 2f * arc)
            {
                float phi = (alongLine - RunIn - arc) / R - HalfPi, r = R + off;
                x = -r * Mathf.Cos(phi);
                z = r * Mathf.Sin(phi) + R;
            }
            else
            {
                x = alongLine - RunIn - 2f * arc;
                z = 2f * R + off;
            }
        }

        /// <summary>The way of travel at <paramref name="alongLine"/>, flat.</summary>
        public static Vector3 Heading(float alongLine)
        {
            const float R = Radius, HalfPi = Mathf.PI * 0.5f;
            float arc = ArcLength;
            if (alongLine < RunIn || alongLine >= RunIn + 2f * arc) return new Vector3(1f, 0f, 0f);
            if (alongLine < RunIn + arc)
            {
                float phi = (alongLine - RunIn) / R - HalfPi;
                return new Vector3(-Mathf.Sin(phi), 0f, Mathf.Cos(phi));
            }
            else
            {
                float phi = (alongLine - RunIn - arc) / R - HalfPi;
                return new Vector3(Mathf.Sin(phi), 0f, Mathf.Cos(phi));
            }
        }

        public static Vector3 World(float x, float z, float y = 0f) => Center + new Vector3(x, y, z);

        static Vector3 WorldAt(float alongLine, float off)
        {
            PointAt(alongLine, off, out float x, out float z);
            return World(x, z);
        }

        public static void ProjectWorld(Vector3 world, out float alongLine, out float off) =>
            Project(world.x - Center.x, world.z - Center.z, out alongLine, out off);

        // ================= The round =================

        /// <summary>Over the finish line: in the last straight, past its x.</summary>
        public static bool PastFinish(Vector3 world) => world.x - Center.x >= RunIn && world.z - Center.z > Radius;

        /// <summary>A car thrown out over the wall (it can't drive back in): the mode puts it back.</summary>
        public static bool OffCourse(Vector3 world)
        {
            ProjectWorld(world, out _, out float off);
            return Mathf.Abs(off) > HalfWidth + 3f;
        }

        /// <summary>Progress for the board, 0..99.</summary>
        public static int Percent(Vector3 world)
        {
            ProjectWorld(world, out float alongLine, out _);
            return Mathf.Clamp(Mathf.FloorToInt(alongLine / FinishAlong * 100f), 0, 99);
        }

        /// <summary>The way of travel here (a car put back faces on along the course, not at the wall).</summary>
        public static Quaternion Facing(Vector3 world)
        {
            ProjectWorld(world, out float alongLine, out _);
            return Quaternion.LookRotation(Heading(alongLine));
        }

        /// <summary>A place on the start apron, eight abreast, facing the start line.</summary>
        public static Pose SpawnPose(int slot)
        {
            int i = Mathf.Abs(slot);
            float across = (i % 8 + 0.5f) * 5f - 20f, back = 6f + (i / 8) * 7f;
            return new Pose(World(-RunIn - back, -2f * Radius + across, 0.6f), Quaternion.LookRotation(Vector3.right));
        }

        /// <summary>Where a car that is through goes to wait: out of the way on the apron past the finish.</summary>
        public static Vector3 RestSpot(int slot)
        {
            int i = Mathf.Abs(slot);
            return World(RunIn + FinishApron - 8f - (i / 8) * 7f, 2f * Radius + (i % 8 + 0.5f) * 5f - 20f);
        }

        // ================= The mines (host) =================

        /// <summary>
        /// Two winding safe ways along the whole line, mines under a share of every other field square, by sections of
        /// the line (their share <paramref name="share"/> x the section's risk 1-3 / 3, as the strip's).
        /// </summary>
        public bool[] LayMines(float share, Func<int, int> riskLevel, System.Random random)
        {
            var mines = new bool[Columns * Rows];
            var safe = new bool[Columns * Rows];
            for (int way = 0; way < 2; way++)
            {
                float off = (float)(random.NextDouble() * 2.0 - 1.0) * WayReach, wanted = off;
                int last = -1;
                for (float s = 0f; s <= FinishAlong; s += 1f)
                {
                    if (Mathf.FloorToInt(s) % 5 == 0)
                    {
                        double roll = random.NextDouble();
                        if (roll < 0.25) wanted = Mathf.Max(-WayReach, wanted - CellSize);
                        else if (roll > 0.75) wanted = Mathf.Min(WayReach, wanted + CellSize);
                    }
                    off = Mathf.MoveTowards(off, wanted, 1f);
                    PointAt(s, off, out float x, out float z);
                    int cell = LocalCell(x, z);
                    if (cell < 0 || cell == last) continue;
                    safe[cell] = true;
                    // A corner cut from one square to the next: the square beside it is safe too.
                    if (last >= 0 && last % Columns != cell % Columns && last / Columns != cell / Columns)
                        safe[last / Columns * Columns + cell % Columns] = true;
                    last = cell;
                }
            }
            int sections = Mathf.CeilToInt(FinishAlong / SectionLength);
            for (int section = 0; section < sections; section++)
            {
                float from = section * SectionLength, to = from + SectionLength;
                var candidates = new List<int>();
                int count = 0;
                foreach (int i in order)
                {
                    if (along[i] < from || along[i] >= to) continue;
                    count++;
                    if (!safe[i]) candidates.Add(i);
                }
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }
                float density = share * riskLevel(section) / 3f;
                int quota = Mathf.Min(candidates.Count, Mathf.RoundToInt(count * density));
                for (int i = 0; i < quota; i++) mines[candidates[i]] = true;
            }
            return mines;
        }

        // ================= The bots (host) =================

        // What it costs to drive over one square. Squares by the wall cost more, whatever is under them.
        float SquareCost(int index, float untouchedCost)
        {
            byte state = CellState(index);
            float cost = state == Untouched ? untouchedCost : state == Blown ? BlownCost : 0f;
            float away = Mathf.Abs(sideways[index]);
            if (away > TightReach) cost += 30f;
            else if (away > CleanReach) cost += 2f;
            return cost;
        }

        /// <summary>
        /// A bot's next point: the way over the fewest untouched squares through the next stretch of the line, each step
        /// a square further along it, then that way's next square (the one after, while the way runs straight there).
        /// <paramref name="known"/>: the way to the aim is over squares known safe. <paramref name="straight"/>: and it
        /// runs straight on, room to boost.
        /// </summary>
        public void Plan(Vector3 position, float untouchedCost, out Vector3 aim, out bool known, out bool straight)
        {
            known = false;
            straight = false;
            ProjectWorld(position, out float s, out float off);
            if (s >= FinishAlong - MineBeforeFinish - CellSize)
            {
                aim = WorldAt(FinishAlong + 18f, Mathf.Clamp(off, -14f, 14f));
                known = true;
                return;
            }
            if (s < MineFrom)
            {
                aim = WorldAt(MineFrom + 6f, Mathf.Clamp(off, -WayReach, WayReach));
                known = true;
                return;
            }
            int here = LocalCell(position.x - Center.x, position.z - Center.z);
            if (!IsField(here))
            {
                aim = WorldAt(s + 10f, off * 0.5f);
                return;
            }

            // Forward over the squares in order of distance along the line (each step goes further: no cycles).
            stamp++;
            planStamp[here] = stamp;
            planCost[here] = 0f;
            planFrom[here] = -1;
            float start = along[here], horizon = start + PlanAhead, furthest = start;
            int first = LowerBound(start);
            ReachFrom(here, untouchedCost, horizon, ref furthest);
            for (int k = first; k < order.Length; k++)
            {
                int a = order[k];
                if (along[a] > horizon) break;
                if (a == here || planStamp[a] != stamp || along[a] <= start) continue;
                ReachFrom(a, untouchedCost, horizon, ref furthest);
            }

            // The cheapest of those that got to the far end of the stretch.
            int end = -1;
            float best = float.MaxValue;
            for (int k = first; k < order.Length; k++)
            {
                int a = order[k];
                if (along[a] > horizon) break;
                if (a == here || planStamp[a] != stamp || along[a] < furthest - CellSize) continue;
                float cost = planCost[a] + Mathf.Abs(sideways[a] - sideways[here]) * 0.01f; // ties: the way it already goes
                if (cost < best)
                {
                    best = cost;
                    end = a;
                }
            }
            if (end < 0)
            {
                aim = WorldAt(s + 10f, off * 0.5f);
                return;
            }

            // Back along the way to its first two squares.
            int one = end, two = -1;
            while (planFrom[one] != here && planFrom[one] >= 0)
            {
                two = one;
                one = planFrom[one];
            }
            int stepC = one % Columns - here % Columns, stepR = one / Columns - here / Columns;
            bool onward = two >= 0 && two % Columns - one % Columns == stepC && two / Columns - one / Columns == stepR;
            int target = onward ? two : one;
            known = CellState(one) != Untouched && (!onward || CellState(two) != Untouched);
            straight = onward;
            aim = World(LocalX(target), LocalZ(target));
        }

        void ReachFrom(int a, float untouchedCost, float horizon, ref float furthest)
        {
            int c = a % Columns, r = a / Columns;
            float cost = planCost[a];
            for (int dr = -1; dr <= 1; dr++)
            {
                for (int dc = -1; dc <= 1; dc++)
                {
                    if (dr == 0 && dc == 0) continue;
                    int nc = c + dc, nr = r + dr;
                    if (nc < 0 || nr < 0 || nc >= Columns || nr >= Rows) continue;
                    int b = nr * Columns + nc;
                    if (!field[b] || along[b] <= along[a] || along[b] > horizon) continue;
                    float step = SquareCost(b, untouchedCost);
                    // Diagonally: past a corner, over one of the two squares beside it, the safer one.
                    if (dr != 0 && dc != 0)
                    {
                        int sideA = r * Columns + nc, sideB = nr * Columns + c;
                        float aCost = field[sideA] ? SquareCost(sideA, untouchedCost) : 50f;
                        float bCost = field[sideB] ? SquareCost(sideB, untouchedCost) : 50f;
                        step += SideStepCost + Mathf.Min(aCost, bCost);
                    }
                    float total = cost + step;
                    if (planStamp[b] == stamp && planCost[b] <= total) continue;
                    planStamp[b] = stamp;
                    planCost[b] = total;
                    planFrom[b] = a;
                    if (along[b] > furthest) furthest = along[b];
                }
            }
        }

        int LowerBound(float s)
        {
            int lo = 0, hi = order.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (along[order[mid]] < s) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        // ================= For the art =================

        public static float CellMiddleX(int index) => LocalX(index);
        public static float CellMiddleZ(int index) => LocalZ(index);
    }
}
