using System.Collections.Generic;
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

        /// <summary>The corners (x, z, radius), for <see cref="DriftCourses.Port"/>.</summary>
        internal static Vector3[] CornerList => Corners;

        /// <summary>The corners and their radii, as numbers: the builder rebuilds the map when this changes.</summary>
        public static string Signature => DriftCourse.Sign(Width, Corners);

        /// <summary>The middle line, closed, about <paramref name="step"/> metres between samples (see <see cref="DriftCourse.Line(float)"/>).</summary>
        public static List<Vector2> Line(float step = 3f) => DriftCourse.Line(Corners, step);
    }
}
