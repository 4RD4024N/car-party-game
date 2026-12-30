using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The climb's lava as the host last told it: this high at a moment, rising this fast since.</summary>
    public struct LavaTide : IEquatable<LavaTide>, INetworkSerializeByMemcpy
    {
        public float Height, Speed;
        public double Since;

        public float At(double now) => Height + Speed * Mathf.Max(0f, (float)(now - Since));

        public bool Equals(LavaTide o) => Height.Equals(o.Height) && Speed.Equals(o.Speed) && Since.Equals(o.Since);
        public override bool Equals(object obj) => obj is LavaTide other && Equals(other);
        public override int GetHashCode() => Height.GetHashCode() ^ Since.GetHashCode();
    }

    /// <summary>Something that comes down on the climb: what, where on the road (metres along it, out from its middle, turned by so many degrees) and when.
    /// It stays where it lands unless it <see cref="Breaks"/>.</summary>
    public struct ClimbFall : IEquatable<ClimbFall>, INetworkSerializeByMemcpy
    {
        public int Id;
        /// <summary>0 and 1 a wrecked car, 2 and 3 a rock.</summary>
        public byte Kind;
        public bool Breaks;
        public float S, Out, Turn;
        /// <summary>A rock's width (m).</summary>
        public float Size;
        public double Lands;

        public bool IsRock => Kind >= 2;

        public bool Equals(ClimbFall o) => Id == o.Id && Kind == o.Kind && Breaks == o.Breaks && S.Equals(o.S) && Out.Equals(o.Out) && Turn.Equals(o.Turn)
                                           && Size.Equals(o.Size) && Lands.Equals(o.Lands);
        public override bool Equals(object obj) => obj is ClimbFall other && Equals(other);
        public override int GetHashCode() => Id;
    }

    /// <summary>Where wrecks and rocks may come down so that there is always a way past, and which way that is. The host draws them at random as the cars go
    /// (<see cref="LavaMode"/>), every machine shows them from <see cref="PartyModeNet"/>'s list (<see cref="LavaClimbFalls"/>).</summary>
    public static class LavaClimbHazards
    {
        /// <summary>However much has come down, a way this wide is left (m).</summary>
        public const float Gap = 3.8f;
        public const float WreckWide = 2f, WreckLong = 4.4f;
        // what lies this close along the road (beyond its own length) is passed in one go, and no more than so many lie within Crowd metres
        const float Together = 5f, Crowd = 30f;
        const int CrowdMost = 5;

        /// <summary>Half the road across that it takes up, and half along it.</summary>
        public static float HalfAcross(in ClimbFall fall) => Half(fall, 0f);

        public static float HalfAlong(in ClimbFall fall) => Half(fall, 90f);

        static float Half(in ClimbFall fall, float from)
        {
            if (fall.IsRock) return fall.Size * 0.5f;
            float turn = (fall.Turn + from) * Mathf.Deg2Rad;
            return (WreckWide * Mathf.Abs(Mathf.Cos(turn)) + WreckLong * Mathf.Abs(Mathf.Sin(turn))) * 0.5f;
        }

        /// <summary>May it come down here with these already on the road or on their way.</summary>
        public static bool MayFall(int seed, in ClimbFall fall, List<ClimbFall> others) => MayFall(LavaClimbRoute.For(seed), fall, others);

        public static bool MayFall(LavaRoute route, in ClimbFall fall, List<ClimbFall> others)
        {
            if (!route.MayLand(fall.S)) return false;
            int near = 0;
            foreach (var other in others)
            {
                float off = Mathf.Abs(other.S - fall.S);
                if (off < HalfAlong(other) + HalfAlong(fall) + 0.5f && Mathf.Abs(other.Out - fall.Out) < HalfAcross(other) + HalfAcross(fall) + 0.3f) return false;
                if (!other.Breaks && off < Crowd) near++;
            }
            if (fall.Breaks) return true;
            if (near >= CrowdMost || route.Slim(fall.S) > 0f) return false;
            // a car's length either side of it, and by everything it then lies next to
            if (Widest(route, fall.S, HalfAlong(fall), others, fall, out _) < Gap) return false;
            foreach (var other in others)
                if (!other.Breaks && Mathf.Abs(other.S - fall.S) < HalfAlong(other) + HalfAlong(fall) + Together
                    && Widest(route, other.S, HalfAlong(other), others, fall, out _) < Gap) return false;
            return true;
        }

        static readonly List<(float from, float to)> taken = new();

        // the widest free way across the road at a place, counting what lies near it (and one more), and its middle
        static float Widest(LavaRoute route, float s, float along, List<ClimbFall> lying, ClimbFall? more, out float outBy)
        {
            taken.Clear();
            void Take(in ClimbFall fall)
            {
                if (fall.Breaks || Mathf.Abs(fall.S - s) > along + HalfAlong(fall) + Together) return;
                taken.Add((fall.Out - HalfAcross(fall), fall.Out + HalfAcross(fall)));
            }
            foreach (var fall in lying) Take(fall);
            if (more is { } one) Take(one);
            taken.Sort((a, b) => a.from.CompareTo(b.from));
            float half = route.HalfWidth(s), free = -half, widest = -1f;
            outBy = 0f;
            for (int i = 0; i <= taken.Count; i++)
            {
                float to = i < taken.Count ? Mathf.Min(taken[i].from, half) : half;
                if (to - free > widest)
                {
                    widest = to - free;
                    outBy = (to + free) * 0.5f;
                }
                if (i < taken.Count) free = Mathf.Max(free, taken[i].to);
            }
            return widest;
        }

        /// <summary>Lies at this place on the road, or is about to.</summary>
        public static bool InTheWay(List<ClimbFall> lying, float s, float outBy)
        {
            foreach (var fall in lying)
                if (!fall.Breaks && Mathf.Abs(fall.S - s) < HalfAlong(fall) + 3f && Mathf.Abs(fall.Out - outBy) < HalfAcross(fall) + 1.2f) return true;
            return false;
        }

        /// <summary>The middle of the way past the nearest thing in the next <paramref name="look"/> metres; false when the road is clear.
        /// <paramref name="wait"/>: a rock is about to burst on the one-car road there, better let it.</summary>
        public static bool WayPast(int seed, List<ClimbFall> lying, float s, float look, double now, float pace, out float outBy, out bool wait) =>
            WayPast(LavaClimbRoute.For(seed), lying, s, look, now, pace, out outBy, out wait);

        public static bool WayPast(LavaRoute route, List<ClimbFall> lying, float s, float look, double now, float pace, out float outBy, out bool wait)
        {
            float nearest = look;
            ClimbFall? found = null;
            outBy = 0f;
            wait = false;
            foreach (var fall in lying)
            {
                float ahead = fall.S - s;
                if (ahead < -HalfAlong(fall) - 2f || ahead >= nearest) continue;
                if (fall.Breaks)
                {
                    float left = (float)(fall.Lands - now), there = ahead / Mathf.Max(pace, 5f);
                    // burst already, or over with (or not here yet) when the car goes by
                    if (left < 0f || left < there - 0.6f || left > there + 0.8f) continue;
                }
                nearest = ahead;
                found = fall;
            }
            if (found is not { } it) return false;
            if (it.Breaks)
            {
                float half = route.HalfWidth(it.S), over = HalfAcross(it);
                wait = half < 3f;
                outBy = wait ? 0f : it.Out > 0f ? (it.Out - over - half) * 0.5f : (it.Out + over + half) * 0.5f;
                return true;
            }
            Widest(route, it.S, HalfAlong(it), lying, null, out outBy);
            return true;
        }
    }
}
