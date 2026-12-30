using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Rising lava's climb as plain maths: a road winding clockwise up a volcano, for ever. Distances run along the middle of the road from the
    /// middle of the first straight; places are metres from the mountain's axis, level with the start.
    /// The road is made of legs, each half a straight, a corner and half a straight, a quarter turn on from the last and nearer the axis
    /// (<see cref="Apart"/>): wide and fast at the foot, tight near the neck. They meet on flat straight road (no seam for a wheel).</summary>
    public static class LavaClimbPath
    {
        public const float Grade = 0.1f, Lean = 10f;
        // the mountain's outline: from the axis to a straight of the road at the start's height, what it narrows to, and how soon (m up)
        const float FootApart = 170f, NeckApart = 44f, Narrows = 150f;
        // of the distance to the axis, how much the corners round off
        const float Round = 0.6f;
        const float WideHalf = 6f, TightHalf = 4.75f, TightAt = 2500f;
        public const int LegsPerLap = 4;
        // legs worked out below the start (their flanks and the last grid rows need them) and in all: over 10 km
        const int Under = 6, Legs = 160;

        // the lava: how high it starts and how long it waits. It creeps at first and is at its full strength Wakes seconds after it set off
        public const float LavaStart = -8f, LavaWait = 12f, Wakes = 60f;
        // its own pace as it sets off and once awake, and what it still gains each second from GainFrom on
        const float LavaSlow = 0.45f, LavaFast = 1.5f, Gain = 0.0079f, GainFrom = 30f;
        // its top speed as it sets off and once awake (a car flat out climbs 3 m/s)
        const float MostSlow = 1.3f, LavaMost = 4.5f;
        // metres it leaves under the leading car and under the middle one, at first and RoomShrinks seconds on
        const float LeadRoom = 40f, LeadRoomLast = 6f, MiddleRoom = 28f, MiddleRoomLast = 4f, RoomShrinks = 180f;
        // the one-car road: half its width, how it narrows into it (m), the first straight it may start on, and one every so many straights
        public const float SlimHalf = 1.9f;
        const float SlimsIn = 16f;
        const int FirstSlim = 3, SlimEvery = 5;

        // by leg + Under: metres along the road where it starts, and how far its first straight is from the axis
        static readonly float[] starts = new float[Legs + 1], aparts = new float[Legs + 2];

        static LavaClimbPath()
        {
            aparts[Under] = FootApart;
            // up from the start, then down from it; a leg is about 1.66 times as long as it is far from the axis
            float s = 0f;
            for (int i = Under; i <= Legs; i++)
            {
                starts[i] = s;
                aparts[i + 1] = Outline((s + aparts[i] * 1.66f) * Grade);
                s += Long(aparts[i], aparts[i + 1]);
            }
            for (int i = Under - 1; i >= 0; i--)
            {
                aparts[i] = Outline((starts[i + 1] - aparts[i + 1] * 1.66f) * Grade);
                starts[i] = starts[i + 1] - Long(aparts[i], aparts[i + 1]);
            }
        }

        static float Outline(float height) => NeckApart + (FootApart - NeckApart) * Mathf.Exp(-height / Narrows);

        static float CornerOf(float from, float to) => Round * Mathf.Min(from, to);

        static float Long(float from, float to) => from + to + (Mathf.PI * 0.5f - 2f) * CornerOf(from, to);

        static int Index(int leg) => Mathf.Clamp(leg + Under, 0, Legs - 1);

        /// <summary>From the axis to the leg's first straight.</summary>
        public static float Apart(int leg) => aparts[Index(leg)];

        /// <summary>Metres along the road where a leg starts.</summary>
        public static float Start(int leg) => starts[Index(leg)];

        public static float Length(int leg) => starts[Index(leg) + 1] - starts[Index(leg)];

        /// <summary>The radius of the leg's corner.</summary>
        public static float Radius(int leg) => CornerOf(aparts[Index(leg)], aparts[Index(leg) + 1]);

        /// <summary>Where on the leg its corner starts and ends.</summary>
        public static (float from, float to) Corner(int leg)
        {
            float radius = Radius(leg), from = aparts[Index(leg) + 1] - radius;
            return (from, from + Mathf.PI * 0.5f * radius);
        }

        /// <summary>From the middle of the road to its edge: a little narrower the higher up, and one car wide on the slim stretches.</summary>
        public static float HalfWidth(int seed, float s) => Mathf.Lerp(Mathf.Lerp(WideHalf, TightHalf, s / TightAt), SlimHalf, Slim(seed, s));

        /// <summary>0 on wide road, 1 where it is one car wide: two straights and the corner between them, somewhere in every five straights.</summary>
        public static float Slim(int seed, float s)
        {
            int leg = LegAt(s);
            float slim = 0f;
            for (int n = Mathf.Max(FirstSlim, leg - 1); n <= leg + 1; n++)
            {
                if (!SlimFrom(seed, n)) continue;
                float from = Start(n - 1) + Corner(n - 1).to, to = Start(n + 1) + Corner(n + 1).from;
                slim = Mathf.Max(slim, Mathf.SmoothStep(0f, 1f, Mathf.Min(s - from, to - s) / SlimsIn));
            }
            return slim;
        }

        /// <summary>A slim stretch starts on this straight.</summary>
        public static bool SlimFrom(int seed, int straight)
        {
            if (straight < FirstSlim) return false;
            uint h = (uint)seed * 3266489917u ^ (uint)((straight - FirstSlim) / SlimEvery) * 2654435761u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return (straight - FirstSlim) % SlimEvery == h % 3u;
        }

        /// <summary>The road at a spot: its middle, the way up it, its own up (leaning in on corners) and the way out across it.</summary>
        public readonly struct Spot
        {
            public readonly Vector3 middle, forward, up, outward;

            public Spot(Vector3 middle, Vector3 forward, Vector3 up, Vector3 outward)
            {
                this.middle = middle;
                this.forward = forward;
                this.up = up;
                this.outward = outward;
            }

            /// <summary>The place this far out from the middle of the road (negative: in, toward the chimney) and this far over it.</summary>
            public Vector3 At(float out_, float over = 0f) => middle + outward * out_ + up * over;
        }

        public static int LegAt(float s)
        {
            int low = 0, high = Legs - 1;
            while (low < high)
            {
                int middle = (low + high + 1) / 2;
                if (starts[middle] <= s) low = middle;
                else high = middle - 1;
            }
            return low - Under;
        }

        static Quaternion Turn(int leg) => Quaternion.Euler(0f, (leg & 3) * 90f, 0f);

        public static Spot At(float s)
        {
            int leg = LegAt(s);
            return OnLeg(leg, s - Start(leg));
        }

        /// <summary>The road <paramref name="u"/> metres along a leg; a little past either end carries on straight.</summary>
        public static Spot OnLeg(int leg, float u)
        {
            float first = aparts[Index(leg)], second = aparts[Index(leg) + 1], radius = Radius(leg);
            var (from, to) = Corner(leg);
            Vector3 middle, flat, outward;
            if (u <= from)
            {
                middle = new Vector3(u, 0f, first);
                flat = Vector3.right;
                outward = Vector3.forward;
            }
            else if (u < to)
            {
                float a = (u - from) / radius;
                outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                middle = new Vector3(second - radius, 0f, first - radius) + outward * radius;
                flat = new Vector3(outward.z, 0f, -outward.x);
            }
            else
            {
                middle = new Vector3(second, 0f, first - radius - (u - to));
                flat = Vector3.back;
                outward = Vector3.right;
            }
            middle.y = (Start(leg) + u) * Grade;
            var turn = Turn(leg);
            var forward = (flat + Vector3.up * Grade).normalized;
            float lean = LeanAt(u, from, to) * Mathf.Deg2Rad;
            var level = Vector3.Cross(outward, forward).normalized;
            return new Spot(turn * middle, turn * forward, turn * (level * Mathf.Cos(lean) - outward * Mathf.Sin(lean)),
                turn * (outward * Mathf.Cos(lean) + level * Mathf.Sin(lean)));
        }

        // eases in before the corner and out after it
        static float LeanAt(float u, float from, float to)
        {
            const float before = 14f, into = 10f;
            return Lean * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-before, into, Mathf.Min(u - from, to - u)));
        }

        /// <summary>Metres to the next corner's start (0 in one), and that corner's radius.</summary>
        public static float ToCorner(float s, out float radius)
        {
            int leg = LegAt(s);
            float u = s - Start(leg);
            var (from, to) = Corner(leg);
            if (u > to)
            {
                u -= Length(leg);
                leg++;
                from = Corner(leg).from;
            }
            radius = Radius(leg);
            return Mathf.Max(0f, from - u);
        }

        /// <summary>How far along the road a place is, and how far out from its middle. Its height tells which time round it is.</summary>
        public static float Along(Vector3 place, out float outBy)
        {
            int quarter = 0;
            float x = place.x, z = place.z;
            while (quarter < 3 && !(x >= 0f && z >= 0f))
            {
                // a quarter turn back
                (x, z) = (-z, x);
                quarter++;
            }
            int near = LegAt(place.y / Grade);
            float best = float.MaxValue, found = 0f;
            outBy = 0f;
            for (int leg = near - 4; leg <= near + 4; leg++)
            {
                if ((leg & 3) != quarter || leg < -Under || leg >= Legs - Under) continue;
                float s = Start(leg) + OverLeg(leg, x, z, out float by), off = Mathf.Abs(place.y - s * Grade);
                if (off >= best) continue;
                best = off;
                found = s;
                outBy = by;
            }
            return found;
        }

        // a place in the leg's own quarter, from above
        static float OverLeg(int leg, float x, float z, out float outBy)
        {
            float first = aparts[Index(leg)], second = aparts[Index(leg) + 1], radius = Radius(leg);
            var (from, to) = Corner(leg);
            float px = x - (second - radius), pz = z - (first - radius);
            if (px <= 0f && pz >= px)
            {
                outBy = z - first;
                return x;
            }
            if (pz <= 0f)
            {
                outBy = x - second;
                return to + first - radius - z;
            }
            outBy = Mathf.Sqrt(px * px + pz * pz) - radius;
            return from + Mathf.Atan2(px, pz) * radius;
        }

        /// <summary>The outer side of straight <paramref name="straight"/> (0 at the start) has no rail: about one in three, none on the first lap, never two running.</summary>
        public static bool OpenEdge(int seed, int straight) =>
            straight >= LegsPerLap && Draw(seed, straight) && !(straight > LegsPerLap && OpenEdge(seed, straight - 1));

        // likelier than one in three, as every one after an open one is closed
        static bool Draw(int seed, int straight)
        {
            uint h = (uint)seed * 2654435761u ^ (uint)straight * 2246822519u;
            h ^= h >> 15;
            h *= 3266489917u;
            h ^= h >> 13;
            return h % 1000u < 480u;
        }

        /// <summary>A bridge of rock stands over the road where straight <paramref name="straight"/> is halfway: about once a lap, on wide road with a railing.</summary>
        public static bool Arch(int seed, int straight)
        {
            if (straight < 1) return false;
            for (int n = Mathf.Max(1, straight / LegsPerLap * LegsPerLap); n <= straight; n++)
                if (!OpenEdge(seed, n) && Slim(seed, Start(n)) <= 0f) return n == straight;
            return false;
        }

        /// <summary>So close to a bridge of rock that nothing can come down here.</summary>
        public static bool UnderArch(int seed, float s)
        {
            int leg = LegAt(s);
            for (int n = leg; n <= leg + 1; n++)
                if (Mathf.Abs(s - Start(n)) < 7f && Arch(seed, n)) return true;
            return false;
        }

        /// <summary>How fast the lava climbs (m/s) this many seconds in, being at <paramref name="level"/> with the leading car and the middle one of those left
        /// at these heights: never slower than its own pace, and after the cars when they get away. The room it leaves them shrinks all round.</summary>
        public static float LavaSpeed(float seconds, float level, float leader, float middle)
        {
            if (seconds < LavaWait) return 0f;
            float t = seconds - LavaWait, awake = Mathf.SmoothStep(0f, 1f, t / Wakes), tight = Mathf.Clamp01(t / RoomShrinks);
            float own = Mathf.Lerp(LavaSlow, LavaFast, awake) + Gain * Mathf.Max(0f, t - GainFrom), most = Mathf.Lerp(MostSlow, LavaMost, awake);
            float behind = Mathf.Max(leader - Mathf.Lerp(LeadRoom, LeadRoomLast, tight), middle - Mathf.Lerp(MiddleRoom, MiddleRoomLast, tight)) - level;
            return Mathf.Clamp(behind * 0.4f, own, Mathf.Max(own, most));
        }
    }
}
