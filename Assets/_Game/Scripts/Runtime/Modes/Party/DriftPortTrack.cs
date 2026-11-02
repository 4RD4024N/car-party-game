using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// Map_Drift_Port's course: one line shared by the drift mode (scoring, spawns, bots, on every machine) and the
    /// editor's builder of the map (DriftPortBuilder), which lays the causeway, its barriers and the sea around this
    /// same line. Corners in the scene's own metres (x, z), driven in order, each rounded off with its radius: right
    /// angles through the terminal, from a gentle 60° to a 139° hairpin over the sea. Change them and the editor builds
    /// the map again by itself.
    /// </summary>
    public static class DriftPortTrack
    {
        /// <summary>Tarmac between the barriers (m).</summary>
        public const float Width = 16.7f;

        /// <summary>Metres along the line (from its first sample) to the start line, on the main straight.</summary>
        public const float StartDistance = 145f;

        // x, z and the corner's radius. The first two are the ends of the main straight (start line on it); east of it
        // the course sweeps over the sea (60° to a 139° hairpin), west of it it steps through the cargo terminal in
        // right angles, as the port's old lanes did.
        static readonly Vector3[] Corners =
        {
            new(-170f, -115f, 16f), new(140f, -115f, 24f), new(185f, -35f, 20f), new(105f, 10f, 20f),
            new(160f, 105f, 16f), new(50f, 115f, 22f), new(5f, -20f, 16f), new(-50f, 110f, 22f),
            new(-150f, 110f, 15f), new(-150f, 55f, 15f), new(-90f, 55f, 15f), new(-90f, 0f, 15f), new(-170f, 0f, 15f),
        };

        /// <summary>The corners and their radii, as numbers: the builder rebuilds the map when this changes.</summary>
        public static string Signature
        {
            get
            {
                var text = new StringBuilder(Width.ToString(CultureInfo.InvariantCulture));
                foreach (var c in Corners) text.Append(FormattableString.Invariant($"|{c.x},{c.y},{c.z}"));
                return text.ToString();
            }
        }

        /// <summary>
        /// The middle line, closed (the last sample runs on to the first), about <paramref name="step"/> metres between
        /// samples: each corner an arc of its radius (smaller where the straights either side are too short for it),
        /// straight lines between.
        /// </summary>
        public static List<Vector2> Line(float step = 3f)
        {
            int n = Corners.Length;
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
                float tangent = Mathf.Min(Corners[i].z * Mathf.Tan(theta * 0.5f), 0.45f * la, 0.45f * lb);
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
                line.AddRange(arc);
                Vector2 end = arc[arc.Count - 1], next = arcs[(i + 1) % n][0];
                int steps = Mathf.CeilToInt(Vector2.Distance(end, next) / step);
                for (int k = 1; k < steps; k++) line.Add(Vector2.Lerp(end, next, k / (float)steps));
            }
            return line;
        }

        static Vector2 At(int i)
        {
            var c = Corners[(i % Corners.Length + Corners.Length) % Corners.Length];
            return new Vector2(c.x, c.y);
        }
    }
}
