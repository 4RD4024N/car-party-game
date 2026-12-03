using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>One cross-section of the road: centre point, frame, widths, bank, curvature, grade.</summary>
    public struct TrackSample
    {
        public Vector3 position; // local to the generator
        public Vector3 tangent;
        public Vector3 right;    // bank applied
        public Vector3 up;       // surface normal, bank applied
        public float distance;   // from the start along the centre line (m)
        public float u;          // spline parameter

        public float widthLeft;
        public float widthRight;

        public float bank;       // degrees; positive tilts the surface down to the right

        public float curvature;  // signed horizontal, 1/m: positive turns right

        public float grade;      // rise over run (0.1 = 10% uphill)

        public float Radius => Mathf.Abs(curvature) > 1e-6f ? 1f / Mathf.Abs(curvature) : float.PositiveInfinity;

        public float InsideWidth => curvature >= 0f ? widthRight : widthLeft;

        public Vector3 LeftEdge => position - right * widthLeft;
        public Vector3 RightEdge => position + right * widthRight;

        public Vector3 PointAt(float lateral) => position + right * lateral;
    }
}
