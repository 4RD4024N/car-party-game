using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>One drift map's course, shared by the drift mode and the map builder. Corners are (x, z, radius) in scene metres.</summary>
    public sealed class DriftCourse
    {
        public readonly string Scene;
        public readonly float Width;
        public readonly float StartDistance;
        public readonly float ZoneRadius;
        public readonly float GridSpacing;
        public readonly bool HasNight;
        readonly Vector3[] corners;
        // road height (m) per corner, null for flat
        readonly float[] elevations;

        public DriftCourse(string scene, float width, float startDistance, float zoneRadius, float gridSpacing, bool hasNight, Vector3[] corners,
            float[] elevations = null)
        {
            this.elevations = elevations;
            Scene = scene;
            Width = width;
            StartDistance = startDistance;
            ZoneRadius = zoneRadius;
            GridSpacing = gridSpacing;
            HasNight = hasNight;
            this.corners = corners;
        }

        // the builder rebuilds the map when this changes
        public string Signature => Sign(Width, corners) + (elevations == null ? "" : "|h" + string.Join(",", elevations));

        public bool HasElevation => elevations != null;

        public List<Vector2> Line(float step = 3f) => Line(corners, step);

        /// <summary>Middle line with heights (x, height, z), smoothstepped between corners.</summary>
        public List<Vector3> Line3(float step = 3f)
        {
            var keys = new List<int>();
            var flat = Line(corners, step, keys);
            var line = new List<Vector3>(flat.Count);
            if (elevations == null)
            {
                foreach (var p in flat) line.Add(new Vector3(p.x, 0f, p.y));
                return line;
            }
            int n = flat.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector2.Distance(flat[i - 1], flat[i]);
            float length = along[n - 1] + Vector2.Distance(flat[n - 1], flat[0]);
            int k = keys.Count;
            for (int i = 0; i < n; i++)
            {
                int next = 0;
                while (next < k && keys[next] <= i) next++;
                int a = (next - 1 + k) % k, b = next % k;
                float from = along[keys[a]], to = along[keys[b]], at = along[i];
                if (to <= from) to += length;
                if (at < from) at += length;
                float u = Mathf.Clamp01((at - from) / Mathf.Max(0.01f, to - from));
                // half straight, half eased: never steeper than 1.25 times the mean grade
                float eased = Mathf.Lerp(u, u * u * (3f - 2f * u), 0.5f);
                float h = Mathf.Lerp(elevations[a % elevations.Length], elevations[b % elevations.Length], eased);
                line.Add(new Vector3(flat[i].x, h, flat[i].y));
            }
            return line;
        }

        internal static string Sign(float width, Vector3[] corners)
        {
            var text = new StringBuilder(width.ToString(CultureInfo.InvariantCulture));
            foreach (var c in corners) text.Append(FormattableString.Invariant($"|{c.x},{c.y},{c.z}"));
            return text.ToString();
        }

        // closed line; a corner's arc shrinks where the straights either side are too short
        internal static List<Vector2> Line(Vector3[] corners, float step, List<int> keys = null)
        {
            int n = corners.Length;
            Vector2 At(int i)
            {
                var c = corners[(i % n + n) % n];
                return new Vector2(c.x, c.y);
            }

            var arcs = new List<Vector2>[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = At(i - 1), p1 = At(i), p2 = At(i + 1);
                Vector2 a = p1 - p0, b = p2 - p1;
                float la = a.magnitude, lb = b.magnitude;
                a /= la;
                b /= lb;
                float theta = Mathf.Acos(Mathf.Clamp(Vector2.Dot(a, b), -1f, 1f));
                var arc = new List<Vector2>();
                arcs[i] = arc;
                if (theta < 0.001f)
                {
                    arc.Add(p1);
                    continue;
                }
                float tangent = Mathf.Min(corners[i].z * Mathf.Tan(theta * 0.5f), 0.45f * la, 0.45f * lb);
                float radius = tangent / Mathf.Tan(theta * 0.5f);
                float side = a.x * b.y - a.y * b.x > 0f ? 1f : -1f;
                Vector2 start = p1 - a * tangent;
                Vector2 centre = start + new Vector2(-a.y, a.x) * side * radius;
                float from = Mathf.Atan2(start.y - centre.y, start.x - centre.x);
                int steps = Mathf.Max(2, Mathf.CeilToInt(radius * theta / step));
                for (int k = 0; k <= steps; k++)
                {
                    float angle = from + side * theta * k / steps;
                    arc.Add(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
                }
            }

            var line = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                var arc = arcs[i];
                keys?.Add(line.Count + arc.Count / 2);
                line.AddRange(arc);
                Vector2 end = arc[arc.Count - 1], next = arcs[(i + 1) % n][0];
                int steps = Mathf.CeilToInt(Vector2.Distance(end, next) / step);
                for (int k = 1; k < steps; k++) line.Add(Vector2.Lerp(end, next, k / (float)steps));
            }
            return line;
        }
    }

    public static class DriftCourses
    {
        public const string PortScene = "Map_Drift_Port", PassScene = "Map_Drift_Pass", CanyonScene = "Map_Drift_Canyon",
            DesertScene = "Map_Drift_Gen_Desert", RizeScene = "Map_Drift_Gen_Rize",
            HarbourScene = "Map_Drift_Gen_Port";

        public static readonly DriftCourse Port = new(PortScene, DriftPortTrack.Width, DriftPortTrack.StartDistance, 7.2f, 1.44f, true,
            DriftPortTrack.CornerList);

        // Rize's tea gardens; the scene keeps the old pass's name (see DriftTeaBuilder)
        public static readonly DriftCourse Pass = new(PassScene, 15.6f, 140f, 7f, 1.36f, false, new Vector3[]
        {
            new(-170f, -130f, 24f), new(110f, -140f, 34f), new(185f, -95f, 18f), new(150f, -30f, 16f), new(70f, -40f, 20f),
            new(40f, 30f, 22f), new(120f, 60f, 26f), new(165f, 135f, 16f), new(60f, 160f, 20f), new(-30f, 110f, 18f),
            new(-60f, 160f, 16f), new(-150f, 150f, 20f), new(-120f, 70f, 24f), new(-185f, 20f, 18f), new(-120f, -40f, 20f),
        }, new[]
        {
            // level start straight, climb to the north-west crest (kept low by the lake), fall back through the esses
            0f, 0f, 2f, 5f, 9f, 13f, 10f, 6f, 12f, 18f, 23f, 20f, 14f, 8f, 3f,
        });

        public static readonly DriftCourse Canyon = new(CanyonScene, 18f, 120f, 8.5f, 1.5f, false, new Vector3[]
        {
            new(-200f, -100f, 34f), new(40f, -150f, 48f), new(200f, -120f, 26f), new(215f, 10f, 30f), new(120f, 45f, 16f),
            new(170f, 125f, 22f), new(60f, 170f, 38f), new(-30f, 95f, 24f), new(-120f, 165f, 22f), new(-215f, 120f, 22f),
            new(-170f, 20f, 30f), new(-230f, -30f, 24f),
        });

        // the canyon's corners over a gentle rise, built by the track generator (DriftTracks, menu Car Party/Drift Generator)
        public static readonly DriftCourse Desert = new(DesertScene, 18f, 120f, 8.5f, 1.5f, false, new Vector3[]
        {
            new(-200f, -100f, 34f), new(40f, -150f, 48f), new(200f, -120f, 26f), new(215f, 10f, 30f), new(120f, 45f, 16f),
            new(170f, 125f, 22f), new(60f, 170f, 38f), new(-30f, 95f, 24f), new(-120f, 165f, 22f), new(-215f, 120f, 22f),
            new(-170f, 20f, 30f), new(-230f, -30f, 24f),
        }, new[] { 0f, 0f, 1.5f, 4.5f, 7f, 9f, 7.5f, 5f, 6.5f, 4.5f, 2f, 0.5f });

        // the pass's corners and climb, built by the track generator
        public static readonly DriftCourse Rize = new(RizeScene, 15.6f, 140f, 7f, 1.36f, false, new Vector3[]
        {
            new(-170f, -130f, 24f), new(110f, -140f, 34f), new(185f, -95f, 18f), new(150f, -30f, 16f), new(70f, -40f, 20f),
            new(40f, 30f, 22f), new(120f, 60f, 26f), new(165f, 135f, 16f), new(60f, 160f, 20f), new(-30f, 110f, 18f),
            new(-60f, 160f, 16f), new(-150f, 150f, 20f), new(-120f, 70f, 24f), new(-185f, 20f, 18f), new(-120f, -40f, 20f),
        }, new[] { 0f, 0f, 2f, 5f, 9f, 13f, 10f, 6f, 12f, 18f, 23f, 20f, 14f, 8f, 3f });

        // the port's corners, built by the track generator; day or night like the old one
        public static readonly DriftCourse Harbour = new(HarbourScene, DriftPortTrack.Width, DriftPortTrack.StartDistance, 7.2f, 1.44f, true,
            DriftPortTrack.CornerList);

        public static readonly DriftCourse[] All = { Port, Pass, Canyon, DriftAirCourse.Course, Desert, Rize, Harbour };

        public static DriftCourse ForScene(string scene)
        {
            if (string.IsNullOrEmpty(scene)) return null;
            string name = System.IO.Path.GetFileNameWithoutExtension(scene);
            foreach (var course in All)
                if (course.Scene == name) return course;
            return null;
        }
    }
}
