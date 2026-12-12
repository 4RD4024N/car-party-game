using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Cars
{
    /// <summary>
    /// How far apart two car bodies are as this machine shows them, and how much of a contact reported by the other car's
    /// machine counts at that distance. Each machine sees the other car a little off its place: a contact only the other
    /// one saw would push this car across a visible gap.
    /// </summary>
    public static class ContactGap
    {
        /// <summary>Metres between the bodies that still look like touching: reports count in full.</summary>
        public const float Touching = 0.1f;
        /// <summary>Metres at which even a hard crash reported by the other machine no longer counts.</summary>
        public const float HardReach = 0.5f;
        // m/s closing: up to the first a crash is a rub (reach Touching), from the second a hard one (HardReach)
        const float SoftImpact = 3f, HardImpact = 8f;

        /// <summary>Share (0..1) of a reported crash at <paramref name="impact"/> m/s that counts with the bodies <paramref name="gap"/> m apart here.</summary>
        public static float CrashShare(float gap, float impact)
        {
            if (gap <= Touching) return 1f;
            float reach = Mathf.Lerp(Touching, HardReach, Mathf.InverseLerp(SoftImpact, HardImpact, impact));
            return gap >= reach ? 0f : 1f - (gap - Touching) / (reach - Touching);
        }

        /// <summary>Whether a lasting push or rub reported by the other machine counts.</summary>
        public static bool PushCounts(float gap) => gap <= Touching;

        const int Directions = 16;
        const int Refinements = 9;

        /// <summary>
        /// Metres between the convex hulls of two point sets (world), 0 when they overlap: the widest separation along any flat
        /// direction, together with the height between them. <paramref name="facingA"/> and <paramref name="facingB"/> are the
        /// cars' flat forwards: their sides are where two cars alongside are parted, too narrow a direction to find by steps.
        /// </summary>
        public static float Between(List<Vector3> a, List<Vector3> b, Vector3 facingA, Vector3 facingB)
        {
            if (a.Count == 0 || b.Count == 0) return float.PositiveInfinity;
            float step = 2f * Mathf.PI / Directions;
            float bestAngle = 0f, best = float.NegativeInfinity;
            void Try(float angle)
            {
                float apart = Along(a, b, angle);
                if (apart <= best) return;
                best = apart;
                bestAngle = angle;
            }
            for (int i = 0; i < Directions; i++) Try(i * step);
            float headingA = Mathf.Atan2(facingA.z, facingA.x), headingB = Mathf.Atan2(facingB.z, facingB.x);
            for (int i = 0; i < 4; i++)
            {
                Try(headingA + i * Mathf.PI * 0.5f);
                Try(headingB + i * Mathf.PI * 0.5f);
            }
            for (int i = 0; i < Refinements; i++)
            {
                step *= 0.5f;
                float middle = bestAngle;
                Try(middle - step);
                Try(middle + step);
            }

            float flat = Mathf.Max(0f, best);
            Range(a, out float lowA, out float highA);
            Range(b, out float lowB, out float highB);
            float height = Mathf.Max(0f, Mathf.Max(lowA - highB, lowB - highA));
            return Mathf.Sqrt(flat * flat + height * height);
        }

        // how far b starts past where a ends, along a flat direction
        static float Along(List<Vector3> a, List<Vector3> b, float angle)
        {
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            float end = float.NegativeInfinity, start = float.PositiveInfinity;
            foreach (var p in a)
            {
                float reach = p.x * x + p.z * z;
                if (reach > end) end = reach;
            }
            foreach (var p in b)
            {
                float reach = p.x * x + p.z * z;
                if (reach < start) start = reach;
            }
            return start - end;
        }

        static void Range(List<Vector3> points, out float low, out float high)
        {
            low = float.PositiveInfinity;
            high = float.NegativeInfinity;
            for (int i = 0; i < points.Count; i++)
            {
                low = Mathf.Min(low, points[i].y);
                high = Mathf.Max(high, points[i].y);
            }
        }

        /// <summary>The gaps to one other car over the last moments: a report tells of a contact a trip ago, not of now.</summary>
        public sealed class Trail
        {
            const int Size = 32;
            readonly float[] times = new float[Size], gaps = new float[Size];
            int count, next;

            public void Add(float time, float gap)
            {
                times[next] = time;
                gaps[next] = gap;
                next = (next + 1) % Size;
                count = Mathf.Min(count + 1, Size);
            }

            /// <summary>The least gap since <paramref name="since"/>; infinity when the cars were nowhere near each other.</summary>
            public float Least(float since)
            {
                float least = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                    if (times[i] >= since) least = Mathf.Min(least, gaps[i]);
                return least;
            }
        }
    }
}
