using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A moving obstacle of a stunt course as plain maths of the server clock: where it is, what it blocks, when it warns. What is seen
    /// (<see cref="StuntHazardMover"/>), what bots steer round and what the tests check all come from here. Places are metres along the piece (u)
    /// and to the right of its middle (x), on flat straight road.
    /// </summary>
    public sealed class StuntHazard
    {
        public enum Sort { Arm, Ram, Ball, Door, Swing, Press, Rotor, Jet, Disc, Gate }

        /// <summary>A sweeper's arms reach this far, on road widened for them.</summary>
        public const float ArmLong = 8.2f, ArmThick = 0.52f, HubWide = 1.2f;
        public const float RamHalf = 1.2f, RamDeep = 1.9f, RamStroke = 3.9f;
        public const float DoorFall = 80f;
        /// <summary>A mallet's pivot over the road, its reach down to the head's middle, and how far it swings (degrees).</summary>
        public const float SwingHigh = 9.6f, SwingLong = 8.1f, SwingWide = 35f;
        /// <summary>A press: over the road at rest and down, the middle of each side's head, and the head's halves.</summary>
        public const float PressUp = 3.6f, PressDown = 0.12f, PressAt = 2.9f, PressWide = 2.55f, PressHalf = 1.6f;
        public const float RotorHigh = 5.3f, RotorAt = 3.9f, RotorLong = 4.7f;
        public const int Blades = 4;
        /// <summary>A jet: how far off the middle, how thick, how high.</summary>
        public const float JetAt = 2.7f, JetWide = 1.2f, JetHigh = 7.5f;
        public const float DiscWide = 4.3f;
        /// <summary>Twin gates: how far from the middle a leaf stands when open (behind the rail: nothing to run into), half as thick as it is, and the post between the doorways, half across and along.</summary>
        public const float GateWide = 6.25f, GateHalf = 0.32f, PostWide = 0.45f, PostHalf = 1.1f;
        // what stands over this is no matter to a car
        const float CarHigh = 1.4f;

        public Sort Kind;
        public float U;
        /// <summary>The side it comes from (-1 left, 1 right); of what turns: the way it does.</summary>
        public float Side = 1f;
        /// <summary>Seconds a round takes, and the share of one it is ahead.</summary>
        public float Period = 4f, Phase;
        /// <summary>A ball's radius, a door's half length along the road (m).</summary>
        public float Size = 1.5f;
        /// <summary>Which of its two heads it has (a glove or a block, a mallet or a ball).</summary>
        public int Look;
        /// <summary>What twin gates draw their open side from.</summary>
        public int Seed;
        /// <summary>A ram or a jet at each side, by turns.</summary>
        public bool Both;
        /// <summary>A sweeper's arms.</summary>
        public int Arms = 2;

        /// <summary>Its bodies that move: two for what has one at each side, or two balls.</summary>
        public int Bodies => Both || Kind is Sort.Door or Sort.Press or Sort.Ball or Sort.Gate ? 2 : 1;

        float Turn(double time, float side = 0f)
        {
            double t = time / Period + Phase + (side * Side < 0f ? 0.5 : 0.0);
            return (float)(t - Math.Floor(t));
        }

        static float Between(float t, float from, float to) => StuntCurve.Smooth((t - from) / (to - from));

        /// <summary>Degrees it has turned: a sweeper's from straight ahead, clockwise from above; a propeller's first blade from straight down.</summary>
        public float Angle(double time) => Side * Turn(time) * 360f;

        /// <summary>How far a mallet hangs to the right (degrees).</summary>
        public float SwingAngle(double time) => Side * SwingWide * Mathf.Sin(Turn(time) * 2f * Mathf.PI);

        /// <summary>How far out a ram is (0..1): a shiver, a punch, a hold, a slow way back.</summary>
        public float RamOut(double time, float side)
        {
            float t = Turn(time, side);
            if (t < 0.18f) return 0.05f * Between(t, 0f, 0.05f);
            return t < 0.5f ? Mathf.Lerp(0.05f, 1f, Between(t, 0.18f, 0.33f)) : 1f - Between(t, 0.5f, 0.86f);
        }

        /// <summary>How high the press of a side is over the road: never both down.</summary>
        public float PressLow(double time, float side)
        {
            float t = Turn(time, side);
            float down = t < 0.42f ? Mathf.Max(0.06f * Between(t, 0f, 0.05f), Between(t, 0.14f, 0.22f)) : 1f - Between(t, 0.42f, 0.56f);
            return Mathf.Lerp(PressUp, PressDown, down);
        }

        /// <summary>How high a jet stands (0..1): it gurgles, bursts, stands and sinks.</summary>
        public float JetOut(double time, float side)
        {
            float t = Turn(time, side);
            if (t < 0.18f) return 0.035f + 0.03f * Mathf.Sin(t * 260f);
            return t < 0.5f ? Mathf.Max(0.06f, Between(t, 0.18f, 0.25f)) : 1f - Between(t, 0.5f, 0.62f);
        }

        // a ball's way: down the chute, off its lip, a hop in the middle of the road, over the far rail and into the sea
        const float Gravity = 9.81f, ChuteTime = 1.6f, BallPace = 4.3f, ChuteLow = 4.88f, Hop = 0.95f, LastHop = 7f;
        static readonly Vector2[] Chute = { new(13.2f, 9.1f), new(11.8f, 8.65f), new(10.2f, 7.6f), new(8.8f, 6.4f), new(7.6f, 5.45f), new(6.7f, 5f), new(6.1f, ChuteLow) };
        static readonly float Fall = Mathf.Sqrt(2f * ChuteLow / Gravity);

        /// <summary>Where one of its two balls (side -1, 1) is: across the road and its middle's height over it.</summary>
        public Vector2 BallAt(double time, float side)
        {
            float t = Turn(time, side) * Period;
            float x, low;
            if (t < ChuteTime)
            {
                x = Mathf.Lerp(Chute[0].x, Chute[^1].x, t / ChuteTime);
                int i = 0;
                while (i < Chute.Length - 2 && Chute[i + 1].x > x) i++;
                low = Mathf.Lerp(Chute[i].y, Chute[i + 1].y, (Chute[i].x - x) / (Chute[i].x - Chute[i + 1].x));
            }
            else
            {
                t -= ChuteTime;
                x = Chute[^1].x - BallPace * t;
                if (t < Fall) low = ChuteLow - 0.5f * Gravity * t * t;
                else if ((t -= Fall) < Hop) low = 0.5f * Gravity * t * (Hop - t);
                else low = Mathf.Max(-60f, LastHop * (t - Hop) - 0.5f * Gravity * (t - Hop) * (t - Hop));
            }
            return new Vector2(Side * x, low + Size);
        }

        // which of the two doorways stands open in a round: no telling before, but never the same three times
        int GateSide(long round)
        {
            long pair = round >> 1;
            ulong mixed = unchecked((ulong)(pair * 6364136223846793005L + Seed * 1442695040888963407L));
            mixed ^= mixed >> 29;
            mixed *= 0xBF58476D1CE4E5B9UL;
            int side = (mixed >> 40 & 1UL) == 0UL ? -1 : 1;
            return (round & 1) == 0 ? side : -side;
        }

        (long round, float t) Round(double time)
        {
            double t = time / Period + Phase;
            return ((long)Math.Floor(t), (float)(t - Math.Floor(t)));
        }

        /// <summary>How far open the doorway of a side is (0..1): one of the two always is; the other opens before it shuts.</summary>
        public float GateOpen(double time, float side)
        {
            var (round, t) = Round(time);
            int now = GateSide(round), mine = side < 0f ? -1 : 1;
            if (now == GateSide(round - 1)) return mine == now ? 1f : 0f;
            return mine == now ? Between(t, 0f, 0.16f) : 1f - Between(t, 0.1f, 0.28f);
        }

        /// <summary>How far from the middle that doorway's leaf is.</summary>
        public float GateGap(double time, float side) => GateWide * GateOpen(time, side);

        // shut, shutting, or blinking before it does
        bool GateStops(double time, float side)
        {
            var (round, t) = Round(time);
            int mine = side < 0f ? -1 : 1;
            if (GateSide(round) != mine) return true;
            return t > 0.8f && GateSide(round + 1) != mine && Mathf.Repeat(t, 0.05f) < 0.03f;
        }

        /// <summary>How far the door of a side hangs open (0..1): never both.</summary>
        public float DoorOpen(double time, float side)
        {
            float t = Turn(time, side);
            return t < 0.2f ? Between(t, 0.12f, 0.2f) : 1f - Between(t, 0.38f, 0.48f);
        }

        /// <summary>About to strike or striking: its lamps are on.</summary>
        public bool Warns(double time, float side = 0f)
        {
            float t = Turn(time, side);
            return Kind switch
            {
                Sort.Ram => t < 0.5f,
                Sort.Jet => t < 0.55f,
                Sort.Press => t < 0.16f ? Mathf.Repeat(t, 0.04f) < 0.024f : t < 0.44f,
                Sort.Gate => GateStops(time, side),
                // blinks before it falls
                Sort.Door => t < 0.12f ? Mathf.Repeat(t, 0.04f) < 0.024f || t > 0.1f : t < 0.4f,
                _ => false,
            };
        }

        /// <summary>How many times a body has struck by then: a blow is heard as this goes up.</summary>
        public long Strikes(double time, float side)
        {
            if (Kind == Sort.Gate)
            {
                // up by one only as this leaf slams
                var (round, share) = Round(time);
                bool slams = GateSide(round) != GateSide(round - 1) && GateSide(round) != (side < 0f ? -1 : 1);
                return round * 3 + (slams && share > 0.24f ? 1 : 0);
            }
            double t = time / Period + Phase + (side * Side < 0f ? 0.5 : 0.0);
            return (long)(Kind switch
            {
                Sort.Ram => Math.Floor(t - 0.24),
                Sort.Press => Math.Floor(t - 0.2),
                Sort.Jet => Math.Floor(t - 0.18),
                Sort.Door => Math.Floor(t - 0.14),
                Sort.Swing => Math.Floor(t * 2.0 + 0.1),
                Sort.Ball => Math.Floor(t - (ChuteTime + Fall) / Period) + Math.Floor(t - (ChuteTime + Fall + Hop) / Period),
                _ => 0.0,
            });
        }

        /// <summary>Whether something round of this radius at a place is hit, or has no floor, at a time.</summary>
        public bool Blocks(float u, float x, float room, double time)
        {
            float du = u - U, high = CarHigh + room * 0.5f;
            switch (Kind)
            {
                case Sort.Arm:
                    if (du * du + x * x > Sq(ArmLong + ArmThick + room)) return false;
                    if (du * du + x * x < Sq(HubWide + room)) return true;
                    for (int k = 0; k < Arms; k++)
                    {
                        float angle = (Angle(time) + k * 360f / Arms) * Mathf.Deg2Rad, ahead = Mathf.Cos(angle), across = Mathf.Sin(angle);
                        float on = Mathf.Clamp(du * ahead + x * across, 0f, ArmLong);
                        if (Sq(du - on * ahead) + Sq(x - on * across) < Sq(ArmThick + room)) return true;
                    }
                    return false;
                case Sort.Ram:
                    if (Mathf.Abs(du) >= RamHalf + room) return false;
                    for (int side = -1; side <= 1; side += 2)
                        if ((Both || side == (int)Side) && x * side > StuntPieceKit.Half - RamDeep - RamStroke * RamOut(time, side) - room) return true;
                    return false;
                case Sort.Ball:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var ball = BallAt(time, side);
                        // the ball where a car's roof is, if it is over it
                        float over = Mathf.Max(0f, ball.y - high), wide = Size * Size - over * over;
                        if (ball.y > 0f && wide > 0f && du * du + Sq(x - ball.x) < Sq(Mathf.Max(0f, Mathf.Sqrt(wide) + room))) return true;
                    }
                    return false;
                case Sort.Swing:
                    float hang = SwingAngle(time) * Mathf.Deg2Rad, sin = Mathf.Sin(hang), cos = Mathf.Cos(hang);
                    // a roll lying the way it swings (or a ball), against a car's height in steps
                    float headLong = Look == 0 ? 0.4f : 0f, headWide = (Look == 0 ? 1.1f : 1.32f) + room;
                    if (Mathf.Abs(du) >= headWide) return false;
                    for (int k = 0; k < 4; k++)
                    {
                        float dx = x - SwingLong * sin, dy = Mathf.Lerp(0.4f, high, k / 3f) - SwingHigh + SwingLong * cos;
                        float on = Mathf.Clamp(dx * cos + dy * sin, -headLong, headLong);
                        if (du * du + Sq(dx - on * cos) + Sq(dy - on * sin) < headWide * headWide) return true;
                    }
                    return false;
                case Sort.Press:
                    if (Mathf.Abs(du) > PressHalf + room) return false;
                    return Mathf.Abs(x - PressAt) < PressWide + room && PressLow(time, 1f) < high || Mathf.Abs(x + PressAt) < PressWide + room && PressLow(time, -1f) < high;
                case Sort.Rotor:
                    if (Mathf.Abs(du) > 0.3f + room) return false;
                    for (int k = 0; k < Blades; k++)
                    {
                        float angle = (Angle(time) + k * 360f / Blades) * Mathf.Deg2Rad, down = Mathf.Cos(angle), out_ = Mathf.Sin(angle);
                        if (RotorHigh - RotorLong * down > high) continue;
                        float from = Side * RotorAt + (RotorHigh - high) / down * out_, to = Side * RotorAt + RotorLong * out_;
                        if (x > Mathf.Min(from, to) - 0.5f - room && x < Mathf.Max(from, to) + 0.5f + room) return true;
                    }
                    return false;
                case Sort.Jet:
                    for (int side = -1; side <= 1; side += 2)
                        if ((Both || side == (int)Side) && JetOut(time, side) > 0.1f && du * du + Sq(x - side * JetAt) < Sq(JetWide + room)) return true;
                    return false;
                case Sort.Gate:
                    if (Mathf.Abs(du) < PostHalf + room && Mathf.Abs(x) < PostWide + room) return true;
                    return Mathf.Abs(du) < GateHalf + room && Mathf.Abs(x) > GateGap(time, x) - room;
                case Sort.Disc:
                    return false;
                default:
                    if (Mathf.Abs(du) > Size + room) return false;
                    return x > -room && DoorOpen(time, 1f) > 0.02f || x < room && DoorOpen(time, -1f) > 0.02f;
            }
        }

        static float Sq(float v) => v * v;
    }

    /// <summary>A piece's obstacles where they stand in the world, and the way through them.</summary>
    public sealed class StuntHazardRun
    {
        /// <summary>Half a car across with a little to spare, and where along the car that is looked at (m).</summary>
        const float CarRoom = 1.15f, CarEnd = 1.5f;
        const int Lanes = 23;
        // the outer ones only where the road widens
        const float LaneFrom = -9.9f, LaneWide = 0.9f, FromRail = 1.35f;
        // seconds between two looks ahead; a car moves over a lane at most in one
        const float Every = 0.14f;
        const int MaxSteps = 40;

        public readonly Vector3 Start, Forward, Right;
        public readonly float Length;
        public readonly IReadOnlyList<StuntHazard> Hazards;

        readonly bool[,] through = new bool[MaxSteps + 1, Lanes];

        public StuntHazardRun(Vector3 start, Vector3 forward, float length, IReadOnlyList<StuntHazard> hazards)
        {
            (Start, Forward, Length, Hazards) = (start, forward, length, hazards);
            Right = Vector3.Cross(Vector3.up, forward);
        }

        public static float Lane(int lane) => LaneFrom + LaneWide * lane;

        bool Free(float u, float x, double time)
        {
            if (Mathf.Abs(x) > StuntPieceKit.HalfAt(Hazards, u) - FromRail) return false;
            foreach (var hazard in Hazards)
            {
                if (Mathf.Abs(hazard.U - u) > 13f) continue;
                for (int end = -1; end <= 1; end++)
                    if (hazard.Blocks(u + end * CarEnd, x, CarRoom, time)) return false;
            }
            return true;
        }

        bool FreeBetween(float u, float x0, float x1, float speed, double time)
        {
            for (int k = 1; k <= 3; k++)
            {
                float share = k / 3f;
                if (!Free(u + speed * Every * share, Mathf.Lerp(x0, x1, share), time + Every * share)) return false;
            }
            return true;
        }

        /// <summary>
        /// A way past everything ahead at a steady speed from a place: the x to be at after a look or two, false where there is none.
        /// Of all ways the one that ends up least far over is taken.
        /// </summary>
        public bool Way(float u, float x, float speed, double time, out float to)
        {
            to = x;
            float last = 0f;
            foreach (var hazard in Hazards) if (hazard.Kind != StuntHazard.Sort.Disc) last = Mathf.Max(last, hazard.U + 11f);
            if (u > last) return true;
            float step = Mathf.Max(speed, 1f) * Every;
            int steps = Mathf.Clamp(Mathf.CeilToInt((last - u) / step), 1, MaxSteps);
            // from the far end back: the lanes from which there is a way out
            for (int lane = 0; lane < Lanes; lane++) through[steps, lane] = true;
            for (int i = steps - 1; i >= 1; i--)
                for (int lane = 0; lane < Lanes; lane++)
                {
                    through[i, lane] = false;
                    for (int next = Mathf.Max(0, lane - 1); next <= Mathf.Min(Lanes - 1, lane + 1) && !through[i, lane]; next++)
                        through[i, lane] = through[i + 1, next] && FreeBetween(u + step * i, Lane(lane), Lane(next), speed, time + Every * i);
                }
            float least = float.MaxValue;
            int first = -1;
            for (int lane = 0; lane < Lanes; lane++)
            {
                float over = Mathf.Abs(Lane(lane) - x);
                if (over > LaneWide * 1.5f || !through[1, lane] || over >= least || !FreeBetween(u, x, Lane(lane), speed, time)) continue;
                (least, first) = (over, lane);
            }
            if (first < 0) return false;
            // where that way is some looks on, to steer at: straight on where it can
            const int look = 5;
            for (int i = 1; i < Mathf.Min(steps, look); i++)
            {
                int best = -1;
                foreach (int turn in Turns)
                {
                    int next = first + turn;
                    if (next < 0 || next >= Lanes || !through[i + 1, next] || !FreeBetween(u + step * i, Lane(first), Lane(next), speed, time + Every * i)) continue;
                    best = next;
                    break;
                }
                if (best < 0) break;
                first = best;
            }
            to = Lane(first);
            return true;
        }

        static readonly int[] Turns = { 0, -1, 1 };

        /// <summary>What a bot here steers at and the most it drives; false where no obstacle is near.</summary>
        public bool Steer(Vector3 position, float speed, double time, out Vector3 target, out float most)
        {
            target = default;
            most = float.MaxValue;
            Vector3 from = position - Start;
            float u = Vector3.Dot(from, Forward), x = Vector3.Dot(from, Right);
            if (u < -30f || u > Length || Mathf.Abs(x) > StuntPieceKit.HalfAt(Hazards, u) + 2f || Mathf.Abs(from.y) > 5f || Hazards.Count == 0) return false;
            foreach (float pace in Paces)
            {
                float at = Mathf.Max(pace * Mathf.Max(speed, 9f), 7f);
                if (!Way(u, Mathf.Clamp(x, FromRail - StuntPieceKit.HalfAt(Hazards, u) + 0.05f, StuntPieceKit.HalfAt(Hazards, u) - FromRail - 0.05f), at, time, out float to)) continue;
                target = Start + Forward * (u + Mathf.Clamp(speed * 0.6f, 8f, 20f)) + Right * to;
                most = pace == 1f ? float.MaxValue : at;
                return true;
            }
            // nothing works out: slow, and look again
            target = Start + Forward * (u + 9f) + Right * x;
            most = 5f;
            return true;
        }

        static readonly float[] Paces = { 1f, 0.75f, 0.5f };
    }
}
