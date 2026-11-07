using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// GECE AVI "Dev Mantar Ormanı": where everything stands, in metres from the arena's middle (x, z). The block between
    /// the LAYOUT marks is also read by ArtSource/Maps/_build/HauntShroom.py (the floor model paints these trails) and by
    /// its checker: change it and run that script again.
    /// </summary>
    public static class HauntShroomLayout
    {
        public const float Half = 120f;             // the walls' inner line
        public const float RoadHalf = 4f;           // half a trail's width
        public const float BlockPitch = 4f;         // the thicket's grid
        public const float BlockRadius = 3f;        // the round solid of one thicket cell
        public const float BlockClear = 3.4f;       // a cell stands this far from the trail's edge at least

        // LAYOUT-BEGIN
        /// <summary>Closed loops, then open trails: x, z, x, z...</summary>
        public const int ClosedRoads = 2;
        public static readonly float[][] Roads =
        {
            new float[] { -100,-100, -60,-84, -30,-108, 0,-84, 30,-110, 64,-84, 100,-100, 84,-64, 110,-30, 84,0, 110,30, 84,62, 100,100, 64,84, 30,110, 0,84, -30,110, -62,84, -100,100, -84,62, -110,30, -84,0, -110,-30, -84,-64 },
            new float[] { 0,-44, 20,-28, 36,-36, 54,-22, 76,-20, 56,8, 76,34, 50,60, 26,40, 0,60, -22,44, -30,46, -50,22, -74,18, -54,-8, -76,-30, -50,-58, -24,-34 },
            new float[] { 0,-18, 0,-44, 14,-58, -12,-70, 0,-84 },
            new float[] { 0,18, -12,38, 0,60, 14,72, 0,84 },
            new float[] { 18,0, 40,-12, 56,8, 70,-10, 84,0 },
            new float[] { -18,0, -38,12, -54,-8, -72,8, -84,0 },
            new float[] { -58,50, -72,60, -56,72, -62,84 },
            new float[] { 60,-52, 74,-60, 56,-72, 64,-84 },
            new float[] { -60,-84, -56,-96, -64,-106 },
            new float[] { 64,-84, 60,-96, 68,-106 },
            new float[] { 84,-64, 96,-60, 106,-68 },
            new float[] { 84,62, 96,58, 106,66 },
            new float[] { 64,84, 60,96, 68,106 },
            new float[] { -62,84, -58,96, -66,106 },
            new float[] { -84,62, -96,58, -106,66 },
            new float[] { -84,-64, -96,-60, -106,-68 },
        };
        /// <summary>Clearings: x, z, radius. First the den, then the two ramped giants, then the glades at the trails' ends.</summary>
        public static readonly float[] Clearings =
        {
            0,0,20,  -52,46,22,  54,-46,22,
            -64,-106,7,  68,-106,7,  106,-68,7,  106,66,7,  68,106,7,  -66,106,7,  -106,66,7,  -106,-68,7,
        };
        // LAYOUT-END

        /// <summary>The trails' centre lines, each rounded off twice (corners cut, as the floor model has them).</summary>
        public static readonly List<Vector2[]> Lines = BuildLines();

        static List<Vector2[]> BuildLines()
        {
            var lines = new List<Vector2[]>();
            for (int i = 0; i < Roads.Length; i++)
            {
                var raw = Roads[i];
                var points = new Vector2[raw.Length / 2];
                for (int k = 0; k < points.Length; k++) points[k] = new Vector2(raw[k * 2], raw[k * 2 + 1]);
                bool closed = i < ClosedRoads;
                points = Round(Round(points, closed), closed);
                if (closed)
                {
                    System.Array.Resize(ref points, points.Length + 1);
                    points[^1] = points[0];
                }
                lines.Add(points);
            }
            return lines;
        }

        // Chaikin's corner cutting. An open line keeps its two ends.
        static Vector2[] Round(Vector2[] p, bool closed)
        {
            var result = new List<Vector2>();
            int count = closed ? p.Length : p.Length - 1;
            if (!closed) result.Add(p[0]);
            for (int i = 0; i < count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Length];
                result.Add(Vector2.Lerp(a, b, 0.25f));
                result.Add(Vector2.Lerp(a, b, 0.75f));
            }
            if (!closed) result.Add(p[^1]);
            return result.ToArray();
        }

        /// <summary>How far (x, z) is from open ground, 0 or less on a trail or in a clearing.</summary>
        public static float Distance(float x, float z)
        {
            var at = new Vector2(x, z);
            float best = float.MaxValue;
            foreach (var line in Lines)
                for (int i = 0; i + 1 < line.Length; i++)
                    best = Mathf.Min(best, Segment(at, line[i], line[i + 1]) - RoadHalf);
            for (int i = 0; i + 2 < Clearings.Length; i += 3)
                best = Mathf.Min(best, Vector2.Distance(at, new Vector2(Clearings[i], Clearings[i + 1])) - Clearings[i + 2]);
            return best;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>The nearest point on a trail's centre line to (x, z), and the way the trail runs there.</summary>
        public static (Vector2 point, Vector2 along) NearestOnRoad(float x, float z)
        {
            var at = new Vector2(x, z);
            float best = float.MaxValue;
            Vector2 point = at, along = Vector2.up;
            foreach (var line in Lines)
                for (int i = 0; i + 1 < line.Length; i++)
                {
                    Vector2 a = line[i], ab = line[i + 1] - a;
                    if (ab.sqrMagnitude < 1e-6f) continue;
                    Vector2 q = a + ab * Mathf.Clamp01(Vector2.Dot(at - a, ab) / ab.sqrMagnitude);
                    float d = Vector2.Distance(at, q);
                    if (d >= best) continue;
                    best = d;
                    point = q;
                    along = ab.normalized;
                }
            return (point, along);
        }
    }
}
