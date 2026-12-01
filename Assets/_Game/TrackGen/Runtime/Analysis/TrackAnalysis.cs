using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    [Serializable]
    public class TrackAnalysisSettings
    {
        [Header("Curvature")]
        [Tooltip("Curvature is averaged over about this much road (m). Catmull-Rom's curvature jumps at every control point; this irons that out.")]
        [Range(0f, 60f)] public float curvatureSmoothing = 12f;

        [Header("Corners")]
        [Tooltip("Road bending tighter than this radius counts as a corner (m).")]
        [Range(50f, 2000f)] public float cornerMaxRadius = 300f;

        [Tooltip("A corner must turn at least this much in all (degrees); less is a kink in a straight.")]
        [Range(1f, 60f)] public float cornerMinTurn = 12f;

        [Tooltip("Two bends the same way closer than this are one corner (a double apex) (m).")]
        [Range(0f, 100f)] public float cornerMergeGap = 15f;

        [Tooltip("Opposite bends closer than this make a chicane (m).")]
        [Range(0f, 150f)] public float chicaneMaxGap = 40f;

        [Tooltip("A corner turning at least this much is a hairpin (degrees).")]
        [Range(90f, 200f)] public float hairpinTurn = 150f;

        [Header("Speed (rough, to calibrate against the game's cars)")]
        [Tooltip("Sideways grip as a share of the car's weight.")]
        [Range(0.3f, 2.5f)] public float grip = 1.0f;

        [Range(10f, 120f)] public float topSpeed = 60f;      // m/s
        [Range(1f, 20f)] public float acceleration = 5f;     // m/s², from standstill (it fades to 0 at top speed)
        [Range(2f, 30f)] public float braking = 9f;          // m/s²

        [Tooltip("Braking that takes off less than this is not a braking zone (m/s).")]
        [Range(0f, 20f)] public float minBrakeDrop = 3f;

        [Header("Racing line")]
        [Tooltip("The line keeps this far inside the road's edges (m), about half a car.")]
        [Range(0f, 4f)] public float racingLineEdgeMargin = 1.2f;

        [Tooltip("Station spacing of the finest optimisation pass (m).")]
        [Range(1f, 10f)] public float racingLineSpacing = 3f;

        [Tooltip("Relaxation passes per level (the optimiser runs coarse to fine over several levels).")]
        [Range(10f, 2000f)] public int racingLineIterations = 250;

        [Header("Crossings")]
        [Tooltip("Where the road passes over itself, the two levels must be at least this far apart (m).")]
        [Range(2f, 20f)] public float bridgeClearance = 6f;
    }

    /// <summary>A corner found on the centre line, in driving order (T1 is the first after the start line).</summary>
    public class CornerInfo
    {
        public int number;
        /// <summary>Samples where it starts bending, bends most and stops bending.</summary>
        public int entry, apex, exit;
        /// <summary>+1 right, -1 left.</summary>
        public int direction;
        public float turnDegrees;
        public float minRadius;
        public float length;
        public bool chicane, hairpin;
        /// <summary>Estimated speed at the apex, and the highest speed on the way in (m/s).</summary>
        public float apexSpeed, approachSpeed;

        public string Label => $"T{number}";
        public string Kind => hairpin ? "hairpin" : chicane ? "chicane" : turnDegrees >= 60f ? "corner" : "kink";
    }

    /// <summary>A stretch where the estimated driver brakes: from <c>from</c> to <c>to</c> (sample indices).</summary>
    public struct BrakeZone
    {
        public int from, to;
        public float startSpeed, endSpeed;
        public float length;
        /// <summary>The corner it brakes for (index into <see cref="TrackAnalysis.corners"/>), or -1.</summary>
        public int corner;
    }

    /// <summary>The road passing over itself: <c>upper</c> above <c>lower</c> by <c>clearance</c> metres.</summary>
    public struct TrackCrossing
    {
        public int upper, lower;
        public float clearance;
        public Vector3 point;
    }

    /// <summary>Everything worked out about a sampled track; arrays are per sample.</summary>
    public class TrackAnalysis
    {
        public float[] smoothedCurvature;
        public List<CornerInfo> corners = new();

        /// <summary>Racing line: sideways offset from the centre (m, + right), its points, its smoothed curvature.</summary>
        public float[] racingLineOffset;
        public Vector3[] racingLinePoints;
        public float[] racingLineCurvature;

        /// <summary>Speed limit from grip alone, and the estimated speed with acceleration and braking (m/s).</summary>
        public float[] speedLimit;
        public float[] speed;
        public List<BrakeZone> brakeZones = new();

        public List<TrackCrossing> crossings = new();

        public float lapTime;
        public float maxSpeed, minSpeed;
    }
}
