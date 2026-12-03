using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Map_Drift_Port's course, shared by the drift mode and DriftPortBuilder (which rebuilds the map when it changes).</summary>
    public static class DriftPortTrack
    {
        // tarmac between the barriers, m
        public const float Width = 16.7f;

        // m along the line from its first sample, on the main straight
        public const float StartDistance = 145f;

        // x, z, radius; the first two end the main straight, east sweeps over the sea (60° to a 139° hairpin), west steps through the terminal in right angles
        static readonly Vector3[] Corners =
        {
            new(-170f, -115f, 16f), new(140f, -115f, 24f), new(185f, -35f, 20f), new(105f, 10f, 20f),
            new(160f, 105f, 16f), new(50f, 115f, 22f), new(5f, -20f, 16f), new(-50f, 110f, 22f),
            new(-150f, 110f, 15f), new(-150f, 55f, 15f), new(-90f, 55f, 15f), new(-90f, 0f, 15f), new(-170f, 0f, 15f),
        };

        internal static Vector3[] CornerList => Corners;

        public static string Signature => DriftCourse.Sign(Width, Corners);

        public static List<Vector2> Line(float step = 3f) => DriftCourse.Line(Corners, step);
    }
}
