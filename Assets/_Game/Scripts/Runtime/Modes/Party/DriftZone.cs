using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A double-points zone of the drift mode: a band along the outside edge of a bend, following the course's line from where
    /// the bend tightens to where it opens. Scoring (<see cref="Contains"/>) and paint (Fx.DriftZoneMark) read the same one.
    /// Across is metres from the band's inner edge out to the barrier, along is metres from its start.
    /// </summary>
    public sealed class DriftZone
    {
        const int Most = 5;
        const float MinTurn = 25f, Apart = 60f;         // degrees over 36 m of road; m between two zones
        const float EdgeInset = 0.3f;
        const float HeightTolerance = 6f;               // a road passing over or under is not in the zone
        const float Overlap = 1.2f;
        const float Shortest = 0.75f, Longest = 1.7f;   // shares of the plain half length a bend can make of it

        public readonly Vector3[] Line;                 // the course's middle line through the zone
        public readonly float[] Along;
        public readonly float Side;                     // which way of the line's right is outside
        public readonly float Width, Depth;             // the road's, the band's (m)
        public readonly Vector3 Middle, Outward;

        public float Length => Along[^1];
        /// <summary>The band's inner edge, from the middle line (m).</summary>
        public float Inner => Width * 0.5f - EdgeInset - Depth;

        DriftZone(Vector3[] line, float side, float width, float depth, Vector3 middle, Vector3 outward)
        {
            (Line, Side, Width, Depth, Middle, Outward) = (line, side, width, depth, middle, outward);
            Along = new float[line.Length];
            for (int i = 1; i < line.Length; i++) Along[i] = Along[i - 1] + Flat(line[i] - line[i - 1]).magnitude;
        }

        public static float DepthFor(float width, float radius) => Mathf.Min(radius * 0.85f, width * 0.42f);

        /// <summary>Zones on the tightest bends of a closed line, one per bend.</summary>
        public static List<DriftZone> Find(IReadOnlyList<Vector3> course, float width, float radius)
        {
            var zones = new List<DriftZone>();
            int n = course.Count;
            float length = 0f;
            for (int i = 0; i < n; i++) length += Vector3.Distance(course[i], course[(i + 1) % n]);
            float depth = DepthFor(width, radius);
            int half = Mathf.Max(2, Mathf.RoundToInt(radius * 1.5f / (length / n)));
            int least = Mathf.Max(2, Mathf.RoundToInt(half * Shortest)), most = Mathf.Max(least, Mathf.RoundToInt(half * Longest));
            foreach (var (index, turn) in Enumerable.Range(0, n).Select(i => (index: i, turn: Turn(course, i, 6))).OrderByDescending(b => b.turn))
            {
                if (zones.Count >= Most || turn < MinTurn) break;
                Vector3 outward = -Inward(course, index);
                Vector3 middle = course[index] + outward * (width * 0.5f - EdgeInset - depth * 0.5f);
                if (zones.Any(z => Vector3.Distance(z.Middle, middle) < Apart)) continue;
                float side = Outside(course, index);
                // on while the road still turns the same way about half as hard as at its tightest
                float tight = Turn(course, index, 2);
                int Reach(int step)
                {
                    int k = 1;
                    while (k < most)
                    {
                        int at = ((index + step * (k + 1)) % n + n) % n;
                        if (k >= least && (Turn(course, at, 2) < tight * 0.45f || Outside(course, at) != side)) break;
                        k++;
                    }
                    return k;
                }
                int back = Reach(-1), ahead = Reach(1);
                var line = Enumerable.Range(-back, back + ahead + 1).Select(k => course[((index + k) % n + n) % n]).ToArray();
                zones.Add(new DriftZone(line, side, width, depth, middle, outward));
            }
            return zones;
        }

        public bool Contains(Vector3 position, out float along)
        {
            along = 0f;
            for (int s = 0; s < Line.Length - 1; s++)
            {
                Vector3 a = Line[s];
                if (Mathf.Abs(position.y - a.y) > HeightTolerance) continue;
                Vector3 direction = Flat(Line[s + 1] - a);
                float length = direction.magnitude;
                if (length < 0.01f) continue;
                direction /= length;
                Vector3 offset = Flat(position - a);
                float at = Vector3.Dot(offset, direction);
                if (at < -Overlap || at > length + Overlap) continue;
                float lateral = Vector3.Dot(offset, Vector3.Cross(Vector3.up, direction)) * Side;
                if (lateral < Inner || lateral > Width * 0.5f + 1f) continue;
                along = Along[s] + Mathf.Clamp(at, 0f, length);
                return true;
            }
            return false;
        }

        /// <summary>The middle line at a distance into the zone, curved between the course's samples.</summary>
        public Vector3 At(float along, out Vector3 forward)
        {
            int i = 0;
            while (i < Line.Length - 2 && Along[i + 1] < along) i++;
            float t = Mathf.Clamp01((along - Along[i]) / Mathf.Max(0.01f, Along[i + 1] - Along[i]));
            Vector3 p1 = Line[i], p2 = Line[i + 1];
            Vector3 p0 = i > 0 ? Line[i - 1] : 2f * p1 - p2, p3 = i < Line.Length - 2 ? Line[i + 2] : 2f * p2 - p1;
            Vector3 c1 = p2 - p0, c2 = 2f * p0 - 5f * p1 + 4f * p2 - p3, c3 = 3f * p1 - p0 - 3f * p2 + p3;
            forward = Flat(c1 + 2f * t * c2 + 3f * t * t * c3).normalized;
            return 0.5f * (2f * p1 + c1 * t + c2 * t * t + c3 * t * t * t);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        // ---- the line's bends

        public static Vector3 Direction(IReadOnlyList<Vector3> course, int i) => (course[(i + 1) % course.Count] - course[i]).normalized;

        /// <summary>Degrees the line turns over `span` samples either side.</summary>
        public static float Turn(IReadOnlyList<Vector3> course, int i, int span)
        {
            int n = course.Count;
            return Vector3.Angle(course[i] - course[(i - span + n) % n], course[(i + span) % n] - course[i]);
        }

        public static Vector3 Inward(IReadOnlyList<Vector3> course, int i)
        {
            int n = course.Count;
            Vector3 a = Direction(course, (i - 4 + n) % n), b = Direction(course, (i + 4) % n);
            Vector3 right = Vector3.Cross(Vector3.up, Direction(course, i));
            return Vector3.Dot(b - a, right) >= 0f ? right : -right;
        }

        static float Outside(IReadOnlyList<Vector3> course, int i) =>
            Vector3.Dot(Inward(course, i), Vector3.Cross(Vector3.up, Direction(course, i))) >= 0f ? -1f : 1f;
    }
}
