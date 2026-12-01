using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// One Catmull-Rom segment between p1 and p2 (p0 and p3 shape it), knots spaced by distance^alpha
    /// (Barry-Goldman pyramid). alpha 0 is the uniform curve, 0.5 the centripetal one and 1 the chordal one.
    /// <para>
    /// Why centripetal: with uniform knots, control points that sit close together next to points far apart make the
    /// curve overshoot, cusp or loop on itself. Knots spaced by the square root of the distance provably give neither cusps
    /// nor self-intersections inside a segment (Yuksel et al. 2011), which matters for a road whose edges are offset from it.
    /// </para>
    /// </summary>
    public static class CentripetalCatmullRom
    {
        const float MinKnotGap = 1e-4f;

        /// <summary>Position and derivative (per unit of <paramref name="u"/>, 0..1 across the segment).</summary>
        public static Vector3 Evaluate(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float u, float alpha,
            out Vector3 derivative)
        {
            float t0 = 0f;
            float t1 = t0 + KnotGap(p0, p1, alpha);
            float t2 = t1 + KnotGap(p1, p2, alpha);
            float t3 = t2 + KnotGap(p2, p3, alpha);
            float t = Mathf.LerpUnclamped(t1, t2, u);

            // Level 1: the three chords, and their derivatives (constant along each).
            Vector3 a1 = Lerp(p0, p1, t0, t1, t), da1 = (p1 - p0) / (t1 - t0);
            Vector3 a2 = Lerp(p1, p2, t1, t2, t), da2 = (p2 - p1) / (t2 - t1);
            Vector3 a3 = Lerp(p2, p3, t2, t3, t), da3 = (p3 - p2) / (t3 - t2);

            // Level 2.
            Vector3 b1 = Lerp(a1, a2, t0, t2, t);
            Vector3 db1 = (a2 - a1) / (t2 - t0) + Weight(t2, t, t0, t2) * da1 + Weight(t, t0, t0, t2) * da2;
            Vector3 b2 = Lerp(a2, a3, t1, t3, t);
            Vector3 db2 = (a3 - a2) / (t3 - t1) + Weight(t3, t, t1, t3) * da2 + Weight(t, t1, t1, t3) * da3;

            // Level 3: the point.
            Vector3 c = Lerp(b1, b2, t1, t2, t);
            Vector3 dc = (b2 - b1) / (t2 - t1) + Weight(t2, t, t1, t2) * db1 + Weight(t, t1, t1, t2) * db2;

            derivative = dc * (t2 - t1); // d/dt to d/du
            return c;
        }

        /// <summary>A scalar carried along the curve (width, bank): uniform Catmull-Rom, smooth through every value.</summary>
        public static float EvaluateScalar(float v0, float v1, float v2, float v3, float u)
        {
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * v1 + (-v0 + v2) * u + (2f * v0 - 5f * v1 + 4f * v2 - v3) * u2 +
                           (-v0 + 3f * v1 - 3f * v2 + v3) * u3);
        }

        static float KnotGap(Vector3 a, Vector3 b, float alpha) =>
            Mathf.Max(MinKnotGap, Mathf.Pow((b - a).sqrMagnitude, alpha * 0.5f));

        static Vector3 Lerp(Vector3 a, Vector3 b, float ta, float tb, float t) =>
            (tb - t) / (tb - ta) * a + (t - ta) / (tb - ta) * b;

        static float Weight(float num0, float num1, float den0, float den1) => (num0 - num1) / (den1 - den0);
    }
}
