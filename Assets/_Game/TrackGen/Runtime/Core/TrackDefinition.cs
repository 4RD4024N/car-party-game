using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    [Serializable]
    public class TrackControlPoint
    {
        [Tooltip("Where the centre line passes (local to the generator).")]
        public Vector3 position;

        [Tooltip("Roll of the road surface, degrees. Positive tilts it down to the right (banked for a right-hand bend).")]
        [Range(-30f, 30f)] public float bank;

        [Tooltip("Road surface left of the centre line (m).")]
        [Min(TrackDefinition.MinHalfWidth)] public float widthLeft = 6f;

        [Tooltip("Road surface right of the centre line (m).")]
        [Min(TrackDefinition.MinHalfWidth)] public float widthRight = 6f;

        public TrackControlPoint() { }

        public TrackControlPoint(Vector3 position, float halfWidth = 6f, float bank = 0f)
        {
            this.position = position;
            widthLeft = widthRight = halfWidth;
            this.bank = bank;
        }

        public TrackControlPoint Clone() => (TrackControlPoint)MemberwiseClone();
    }

    public enum FrameMode
    {
        /// <summary>Sideways is world up × tangent: level at zero bank, undefined only on vertical road. For race tracks.</summary>
        Level,

        /// <summary>Rotation-minimizing frame (double reflection, Wang et al. 2008); survives loops but rolls on hilly bends. For stunt tracks.</summary>
        RotationMinimizing
    }

    [Serializable]
    public class TrackSamplingSettings
    {
        [Tooltip("Distance between samples on straight road (m).")]
        [Range(0.5f, 20f)] public float spacing = 4f;

        [Tooltip("Samples are added in bends until the road turns at most this much between two (degrees).")]
        [Range(0.5f, 15f)] public float maxAngleStep = 3f;

        [Tooltip("Never closer than this, however tight the bend (m).")]
        [Range(0.1f, 5f)] public float minSpacing = 0.5f;

        public FrameMode frameMode = FrameMode.Level;

        [Tooltip("0 uniform, 0.5 centripetal (no cusps or loops), 1 chordal.")]
        [Range(0f, 1f)] public float alpha = 0.5f;
    }

    [Serializable]
    public class RoadMeshSettings
    {
        [Tooltip("Vertex columns across the road minus one. More keeps a banked or curved surface smooth and gives later bands room.")]
        [Range(1, 16)] public int lateralSegments = 4;

        [Tooltip("The road is cut into pieces about this long so each can be culled on its own (m).")]
        [Range(25f, 500f)] public float chunkLength = 100f;

        public bool generateColliders = true;
    }

    /// <summary>A track's source data: control points and build settings. The same definition always builds the same track.</summary>
    [CreateAssetMenu(menuName = "Car Party/Track Generator/Track Definition", fileName = "TrackDefinition")]
    public class TrackDefinition : ScriptableObject
    {
        public const float MinHalfWidth = 1f;

        [Tooltip("A race track is closed: the last point leads back to the first.")]
        public bool closed = true;

        public List<TrackControlPoint> controlPoints = new();
        public TrackSamplingSettings sampling = new();
        public TrackAnalysisSettings analysis = new();
        public TrackBandSettings bands = new();
        public TrackBarrierSettings barriers = new();
        public RaceLayoutSettings race = new();
        public TrackTerrainSettings terrain = new();
        [Tooltip("What grows around the track. Empty: bare land.")]
        public TrackBiome biome;
        [Tooltip("Pit buildings and grandstands from this kit's venue, for a biome that has no venue of its own " +
                 "(countryside): only what the kit switches on is built.")]
        public TrackBiome circuit;
        public TracksideSettings trackside = new();
        [Tooltip("A pit lane beside the track, with garages when the biome's venue has them.")]
        public TrackPitSettings pit = new();
        public TrackDebrisSettings debris = new();
        public RoadMeshSettings road = new();

        public int MinimumPoints => closed ? 3 : 2;
        public bool HasEnoughPoints => controlPoints != null && controlPoints.Count >= MinimumPoints;

        /// <summary>A starting layout, about 1.7 km clockwise, with a chicane, a banked right, a hairpin and an S.</summary>
        public void ResetToDefaultLayout()
        {
            closed = true;
            // the start line is halfway down the main straight, so the grid is on the straight too
            controlPoints = new TrackSketch(new Vector3(0f, 0f, 0f), 0f, 6f)
                .Straight(180f)
                .Arc(30f, 90f, rise: 1f)
                .Straight(90f, rise: 1f)
                .Arc(45f, -35f).Straight(12f).Arc(45f, 35f, rise: 1f)
                .Straight(110f, rise: 2f)
                .Arc(85f, 90f, rise: 2f, bank: 5f)
                .Straight(90f)
                .Arc(24f, 180f)
                .Straight(40f, rise: -1f)
                .Arc(40f, -90f, rise: -1f)
                .Straight(100f, rise: -2f)
                .Arc(40f, -90f)
                .Straight(230f, rise: -3f)
                .Arc(45f, 45f).Straight(50f).Arc(45f, 45f, rise: -1f)
                .Straight(38f)
                .Arc(30f, 90f)
                .Straight(150f) // the spline closes the last 32 m
                .Build(closed: true);
        }
    }
}
