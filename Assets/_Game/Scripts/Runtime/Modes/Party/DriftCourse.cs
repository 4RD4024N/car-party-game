using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// One drift map's course: the line shared by the drift mode (scoring, spawns, bots, on every machine) and the
    /// editor's builder of its map, which lays the road, its barriers and the land round this same line. Corners in the
    /// scene's own metres (x, z), driven in order, each rounded off with its radius (y).
    /// </summary>
    public sealed class DriftCourse
    {
        /// <summary>The map scene (Scenes/Maps) built round this course.</summary>
        public readonly string Scene;
        /// <summary>Tarmac between the barriers (m).</summary>
        public readonly float Width;
        /// <summary>Metres along the line (from its first sample) to the start line.</summary>
        public readonly float StartDistance;
        /// <summary>The drift zones' radius (m).</summary>
        public readonly float ZoneRadius;
        /// <summary>How far apart the cars stand on the grid (1: the park's spacing).</summary>
        public readonly float GridSpacing;
        /// <summary>The map has a night look (the port's): the mode tosses for it.</summary>
        public readonly bool HasNight;
        readonly Vector3[] corners;
        // The road's height (m) at each corner (null: flat): eased between them along the line, level through the
        // corners, climbing and falling along the straights.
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

        /// <summary>The width and corners as numbers: the builder rebuilds the map when this changes.</summary>
        public string Signature => Sign(Width, corners) + (elevations == null ? "" : "|h" + string.Join(",", elevations));

        /// <summary>The course rises and falls (the pass): <see cref="Line3"/> has heights.</summary>
        public bool HasElevation => elevations != null;

        /// <summary>The middle line on the flat (x, z), see <see cref="Line3"/> for its heights.</summary>
        public List<Vector2> Line(float step = 3f) => Line(corners, step);

        /// <summary>
        /// The middle line with its heights (x, height, z): the corners' heights eased one into the next along the
        /// line (smoothstep: level through each corner, steepest midway along the straight).
        /// </summary>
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
                // The keys either side of this sample (the corners' middles, in order round the line).
                int next = 0;
                while (next < k && keys[next] <= i) next++;
                int a = (next - 1 + k) % k, b = next % k;
                float from = along[keys[a]], to = along[keys[b]], at = along[i];
                if (to <= from) to += length;
                if (at < from) at += length;
                float u = Mathf.Clamp01((at - from) / Mathf.Max(0.01f, to - from));
                // Half straight, half eased: level-ish through the corners, never steeper than 1.25 times the mean grade.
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

        /// <summary>
        /// The middle line, closed (the last sample runs on to the first), about <paramref name="step"/> metres between
        /// samples: each corner an arc of its radius (smaller where the straights either side are too short for it),
        /// straight lines between.
        /// </summary>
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
                float side = a.x * b.y - a.y * b.x > 0f ? 1f : -1f; // left turn: the centre on the left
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
                keys?.Add(line.Count + arc.Count / 2); // the corner's middle
                line.AddRange(arc);
                Vector2 end = arc[arc.Count - 1], next = arcs[(i + 1) % n][0];
                int steps = Mathf.CeilToInt(Vector2.Distance(end, next) / step);
                for (int k = 1; k < steps; k++) line.Add(Vector2.Lerp(end, next, k / (float)steps));
            }
            return line;
        }
    }

    /// <summary>The drift maps' courses, one per map scene.</summary>
    public static class DriftCourses
    {
        public const string PortScene = "Map_Drift_Port", PassScene = "Map_Drift_Pass", CanyonScene = "Map_Drift_Canyon";

        /// <summary>The harbour: a raised road round the port (see <see cref="DriftPortTrack"/>), by day or by night.</summary>
        public static readonly DriftCourse Port = new(PortScene, DriftPortTrack.Width, DriftPortTrack.StartDistance, 7.2f, 1.44f, true,
            DriftPortTrack.CornerList);

        /// <summary>
        /// Rize's tea gardens (the scene keeps the old pass's name, see DriftTeaBuilder): a tight, technical road through
        /// the terraces, moss-grown walls either side - climbing to a crest in the north-west, falling through esses down
        /// its west side, a long level straight under the start.
        /// </summary>
        public static readonly DriftCourse Pass = new(PassScene, 15.6f, 140f, 7f, 1.36f, false, new Vector3[]
        {
            new(-170f, -130f, 24f), new(110f, -140f, 34f), new(185f, -95f, 18f), new(150f, -30f, 16f), new(70f, -40f, 20f),
            new(40f, 30f, 22f), new(120f, 60f, 26f), new(165f, 135f, 16f), new(60f, 160f, 20f), new(-30f, 110f, 18f),
            new(-60f, 160f, 16f), new(-150f, 150f, 20f), new(-120f, 70f, 24f), new(-185f, 20f, 18f), new(-120f, -40f, 20f),
        }, new[]
        {
            // The start straight level; up through the hairpins round the lake's shoulder (kept low by the water),
            // climbing to the crest in the north-west, then a long fall through the west's esses back to the start.
            0f, 0f, 2f, 5f, 9f, 13f, 10f, 6f, 12f, 18f, 23f, 20f, 14f, 8f, 3f,
        });

        /// <summary>
        /// The red canyon: a fast course over a dry lakebed walled in by red cliffs and buttes - long straights, wide
        /// high-speed sweepers and two tight hairpins at its ends, tyre walls at the corners.
        /// </summary>
        public static readonly DriftCourse Canyon = new(CanyonScene, 18f, 120f, 8.5f, 1.5f, false, new Vector3[]
        {
            new(-200f, -100f, 34f), new(40f, -150f, 48f), new(200f, -120f, 26f), new(215f, 10f, 30f), new(120f, 45f, 16f),
            new(170f, 125f, 22f), new(60f, 170f, 38f), new(-30f, 95f, 24f), new(-120f, 165f, 22f), new(-215f, 120f, 22f),
            new(-170f, 20f, 30f), new(-230f, -30f, 24f),
        });

        public static readonly DriftCourse[] All = { Port, Pass, Canyon, DriftAirCourse.Course };

        /// <summary>The course of a map scene (by its name or path), or null for another scene.</summary>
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
