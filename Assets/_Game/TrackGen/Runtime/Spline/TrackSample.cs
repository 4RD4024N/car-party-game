using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>One cross-section of the road: where it is, which way it faces and how it is shaped there.</summary>
    public struct TrackSample
    {
        /// <summary>Centre line point (local to the generator).</summary>
        public Vector3 position;

        /// <summary>Direction of travel, unit length.</summary>
        public Vector3 tangent;

        /// <summary>Across the road to the right, unit length, with bank applied.</summary>
        public Vector3 right;

        /// <summary>The road surface's normal, unit length, with bank applied.</summary>
        public Vector3 up;

        /// <summary>Metres from the start along the centre line.</summary>
        public float distance;

        /// <summary>Spline parameter.</summary>
        public float u;

        public float widthLeft;
        public float widthRight;

        /// <summary>Degrees; positive tilts the surface down to the right.</summary>
        public float bank;

        /// <summary>Signed horizontal curvature (1/m): positive turning right, negative left, 0 straight.</summary>
        public float curvature;

        /// <summary>Rise over run of the centre line (0.1 = 10% uphill).</summary>
        public float grade;

        /// <summary>Radius of the bend (m), infinity on a straight.</summary>
        public float Radius => Mathf.Abs(curvature) > 1e-6f ? 1f / Mathf.Abs(curvature) : float.PositiveInfinity;

        /// <summary>Half-width on the inside of the bend (the side the road turns towards).</summary>
        public float InsideWidth => curvature >= 0f ? widthRight : widthLeft;

        public Vector3 LeftEdge => position - right * widthLeft;
        public Vector3 RightEdge => position + right * widthRight;

        /// <summary>The point <paramref name="lateral"/> metres right of the centre (negative: left), on the surface.</summary>
        public Vector3 PointAt(float lateral) => position + right * lateral;
    }
}
