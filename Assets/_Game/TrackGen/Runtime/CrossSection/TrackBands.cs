using System;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>What a strip of the track is made of. The order is also the road mesh's submesh order.</summary>
    public enum BandType : byte
    {
        Asphalt = 0,
        EdgeLine = 1,
        Kerb = 2,
        Grass = 3,
        Gravel = 4,
        Runoff = 5,  // asphalt run-off
        None = 255,
    }

    /// <summary>One side of a cross-section, outward from the road edge: line, kerb, grass, outer band, then the barrier after <see cref="barrierGap"/>.</summary>
    [Serializable]
    public struct SideBands
    {
        public float line, kerb, grass, outer;
        public BandType outerType;
        public float barrierGap;

        public float Beyond => kerb + grass + outer;
    }

    [Serializable]
    public struct CrossSection
    {
        public SideBands left, right;

        public SideBands Side(bool right) => right ? this.right : left;
    }

    [Serializable]
    public class TrackBandSettings
    {
        [Header("Edge line")]
        [Range(0f, 0.6f)] public float edgeLineWidth = 0.25f;

        [Header("Kerbs")]
        [Range(0f, 3f)] public float kerbWidth = 1.2f;

        [Tooltip("Height of the kerb's rounded crown above the road, in its middle (m). Flat where it meets the road and the " +
                 "verge. Small: a car must be able to ride it.")]
        [Range(0f, 0.15f)] public float kerbCrown = 0.06f;

        [Tooltip("Corners turning less than this get no kerbs (degrees).")]
        [Range(0f, 90f)] public float kerbMinTurn = 20f;

        [Tooltip("The inside kerb runs this far either side of the apex, as a share of the corner's length (at least 10 m).")]
        [Range(0.1f, 1f)] public float insideKerbSpan = 0.35f;

        [Tooltip("The outside kerb runs from the apex to this far past the corner's exit (m).")]
        [Range(0f, 60f)] public float exitKerbExtra = 15f;

        [Header("Grass")]
        [Tooltip("Grass strip between kerb (or road) and whatever is beyond, everywhere (m).")]
        [Range(0f, 10f)] public float grassWidth = 2.5f;

        [Header("Run-off")]
        [Tooltip("Run-off depth per (entry speed)²: a car that leaves the road at speed v needs room about v²/(2·deceleration).")]
        [Range(0f, 0.05f)] public float runoffPerSpeedSquared = 0.018f;

        [Range(0f, 30f)] public float runoffMin = 8f;
        [Range(5f, 80f)] public float runoffMax = 35f;

        [Tooltip("Run-off starts this far before the middle of a corner's way in, and ends this far past its exit (m).")]
        [Range(0f, 80f)] public float runoffLead = 10f;
        [Range(0f, 120f)] public float runoffTrail = 20f;

        [Tooltip("Corners taken faster than this at the apex get asphalt run-off; slower ones a gravel trap (m/s).")]
        [Range(0f, 80f)] public float asphaltRunoffAboveSpeed = 33f;

        [Tooltip("Asphalt run-off at least this deep all the way round, not only at corners (m): a paved venue. 0: none.")]
        [Range(0f, 20f)] public float pavedApron;

        [Tooltip("Band widths are blended over about this much road so they never jump (m).")]
        [Range(0f, 60f)] public float blendLength = 20f;

        [Header("Barrier")]
        [Tooltip("Gap between the last band and the barrier (m).")]
        [Range(0f, 5f)] public float barrierGap = 1f;

        [Header("Inside of bends")]
        [Tooltip("Everything on the inside of a bend keeps within this share of the bend's radius, so no band folds over itself.")]
        [Range(0.3f, 0.95f)] public float insideRadiusShare = 0.85f;

        [Tooltip("Gravel sits this far below the grass (m).")]
        [Range(0f, 0.2f)] public float gravelDepth = 0.06f;
    }
}
