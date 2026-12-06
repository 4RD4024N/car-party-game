using System;
using UnityEngine;

namespace CarParty.TrackGen
{
    public enum PitSide : byte { Inside, Outside, Left, Right }

    /// <summary>
    /// A pit lane beside the track: put anywhere along the lap, it leaves the road on a spline, runs behind a wall, and
    /// joins again on a spline. Where it meets the track there are no kerbs, only painted white lines.
    /// </summary>
    [Serializable]
    public class TrackPitSettings
    {
        public bool enabled;

        [Tooltip("The pit's middle, along the lap from the start line (m). 0: beside the start line.")]
        public float at;

        public PitSide side = PitSide.Inside;

        [Tooltip("Entry to exit (m); shorter where the track bends too hard for a lane beside it.")]
        [Range(120f, 1000f)] public float length = 340f;

        [Tooltip("Entry and exit: the lane grows out of the road's edge from nothing to its mouth's width over this much, " +
                 "a long thin point beside the road (m).")]
        [Range(10f, 150f)] public float nose = 50f;

        [Tooltip("Then over this much its spline swings out behind the wall (m).")]
        [Range(20f, 150f)] public float merge = 60f;

        [Tooltip("Between the pit wall and the fast lane: the engineers' stands (m).")]
        [Range(0f, 10f)] public float wallApron = 3.5f;

        [Tooltip("Fast lane and working lane together (m).")]
        [Range(6f, 24f)] public float laneWidth = 13f;

        [Tooltip("The lane's width where it leaves and joins the road (m).")]
        [Range(3f, 12f)] public float mouthWidth = 6f;

        [Tooltip("The lane follows bends no tighter than this radius (m); the pit ends before a tighter one.")]
        [Range(60f, 1000f)] public float minRadius = 150f;

        [Tooltip("White lines: along the lane's edge through the merges and down the fast lane (m wide).")]
        [Range(0.1f, 0.6f)] public float lineWidth = 0.3f;

        [Tooltip("The lane's asphalt. Empty: the road's.")]
        public Material laneMaterial;
    }
}
