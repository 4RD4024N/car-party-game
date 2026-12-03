using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>Turns the spline into cross-sections, evenly spaced on straights and closer in bends.</summary>
    public static class TrackSampler
    {
        public static TrackSample[] Sample(TrackSpline spline, TrackSamplingSettings settings) =>
            Sample(spline, new ArcLengthTable(spline), settings);

        public static TrackSample[] Sample(TrackSpline spline, ArcLengthTable table, TrackSamplingSettings settings)
        {
            var distances = PickDistances(spline, table, settings);
            var samples = new TrackSample[distances.Count];
            for (int i = 0; i < samples.Length; i++)
            {
                float d = distances[i];
                float u = table.ParameterAt(d);
                Vector3 position = spline.Evaluate(u, out Vector3 derivative);
                samples[i] = new TrackSample
                {
                    position = position,
                    tangent = SafeNormalize(derivative, i > 0 ? samples[i - 1].tangent : Vector3.forward),
                    distance = d,
                    u = u,
                    widthLeft = spline.WidthLeftAt(u),
                    widthRight = spline.WidthRightAt(u),
                    bank = spline.BankAt(u),
                };
            }

            if (settings.frameMode == FrameMode.RotationMinimizing) BuildRotationMinimizingFrames(samples, spline.Closed);
            else BuildLevelFrames(samples);
            ApplyBank(samples);
            ComputeCurvatureAndGrade(samples, spline.Closed, table.TotalLength);
            return samples;
        }

        /// <summary>Steps <c>spacing</c> ahead, halving while the turn exceeds <c>maxAngleStep</c>; a closed line stops short of the seam.</summary>
        static List<float> PickDistances(TrackSpline spline, ArcLengthTable table, TrackSamplingSettings settings)
        {
            float length = table.TotalLength;
            float spacing = Mathf.Max(0.01f, settings.spacing);
            float minSpacing = Mathf.Clamp(settings.minSpacing, 0.01f, spacing);
            var result = new List<float>();
            if (length <= 0f)
            {
                result.Add(0f);
                return result;
            }

            float d = 0f;
            Vector3 tangent = TangentAt(spline, table, 0f);
            for (int guard = 0; guard < 1_000_000; guard++)
            {
                result.Add(d);
                float step = spacing;
                Vector3 next = TangentAt(spline, table, d + step);
                while (step > minSpacing && Vector3.Angle(tangent, next) > settings.maxAngleStep)
                {
                    step = Mathf.Max(minSpacing, step * 0.5f);
                    next = TangentAt(spline, table, d + step);
                }

                if (spline.Closed)
                {
                    // at least a quarter step before the seam, so the last section isn't a sliver
                    if (d + step > length - step * 0.25f) break;
                }
                else if (d + step >= length - minSpacing * 0.5f)
                {
                    result.Add(length);
                    break;
                }
                d += step;
                tangent = next;
            }
            return result;
        }

        static Vector3 TangentAt(TrackSpline spline, ArcLengthTable table, float distance)
        {
            spline.Evaluate(table.ParameterAt(distance), out Vector3 derivative);
            return SafeNormalize(derivative, Vector3.forward);
        }

        /// <summary>Right is world up × tangent; on vertical road keeps the previous right.</summary>
        static void BuildLevelFrames(TrackSample[] samples)
        {
            Vector3 lastRight = Vector3.right;
            for (int i = 0; i < samples.Length; i++)
            {
                Vector3 t = samples[i].tangent;
                Vector3 right = Vector3.Cross(Vector3.up, t);
                right = right.sqrMagnitude > 1e-6f ? right.normalized : lastRight;
                samples[i].right = right;
                samples[i].up = Vector3.Cross(t, right).normalized;
                lastRight = right;
            }
        }

        /// <summary>Double reflection (Wang, Jüttler, Zheng and Liu 2008); drifts far less than projecting the previous right.</summary>
        static void BuildRotationMinimizingFrames(TrackSample[] samples, bool closed)
        {
            if (samples.Length == 0) return;
            Vector3 t0 = samples[0].tangent;
            Vector3 r0 = Vector3.Cross(Vector3.up, t0);
            if (r0.sqrMagnitude < 1e-6f) r0 = Vector3.Cross(Vector3.forward, t0);
            samples[0].right = r0.normalized;

            for (int i = 0; i < samples.Length - 1; i++)
                samples[i + 1].right = Transport(samples[i].position, samples[i].tangent, samples[i].right,
                    samples[i + 1].position, samples[i + 1].tangent);

            if (closed && samples.Length > 2)
            {
                // carry the last frame to the first sample; the leftover angle is twist, unwound evenly over the lap
                var last = samples[^1];
                Vector3 back = Transport(last.position, last.tangent, last.right, samples[0].position, t0);
                float twist = Vector3.SignedAngle(back, samples[0].right, t0);
                float total = last.distance + Vector3.Distance(last.position, samples[0].position);
                for (int i = 1; i < samples.Length; i++)
                {
                    float share = twist * samples[i].distance / total;
                    samples[i].right = Quaternion.AngleAxis(share, samples[i].tangent) * samples[i].right;
                }
            }

            for (int i = 0; i < samples.Length; i++)
            {
                Vector3 t = samples[i].tangent;
                Vector3 right = Vector3.ProjectOnPlane(samples[i].right, t).normalized;
                samples[i].right = right;
                samples[i].up = Vector3.Cross(t, right).normalized;
            }
        }

        static Vector3 Transport(Vector3 x0, Vector3 t0, Vector3 r0, Vector3 x1, Vector3 t1)
        {
            Vector3 v1 = x1 - x0;
            float c1 = Vector3.Dot(v1, v1);
            if (c1 < 1e-10f) return r0;
            Vector3 rL = r0 - 2f / c1 * Vector3.Dot(v1, r0) * v1;
            Vector3 tL = t0 - 2f / c1 * Vector3.Dot(v1, t0) * v1;
            Vector3 v2 = t1 - tL;
            float c2 = Vector3.Dot(v2, v2);
            return c2 < 1e-10f ? rL : rL - 2f / c2 * Vector3.Dot(v2, rL) * v2;
        }

        static void ApplyBank(TrackSample[] samples)
        {
            for (int i = 0; i < samples.Length; i++)
            {
                if (Mathf.Abs(samples[i].bank) < 1e-4f) continue;
                var roll = Quaternion.AngleAxis(-samples[i].bank, samples[i].tangent);
                samples[i].right = roll * samples[i].right;
                samples[i].up = roll * samples[i].up;
            }
        }

        /// <summary>Central-difference curvature of the horizontal tangent; horizontal on purpose, crests and dips aren't bends.</summary>
        static void ComputeCurvatureAndGrade(TrackSample[] samples, bool closed, float length)
        {
            int n = samples.Length;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = samples[i].tangent;
                float run = new Vector2(t.x, t.z).magnitude;
                samples[i].grade = run > 1e-4f ? t.y / run : 0f;

                int a = i - 1, b = i + 1;
                if (!closed)
                {
                    a = Mathf.Max(a, 0);
                    b = Mathf.Min(b, n - 1);
                }
                if (a == b || n < 3)
                {
                    samples[i].curvature = 0f;
                    continue;
                }
                var sa = samples[(a + n) % n];
                var sb = samples[b % n];
                float ds = sb.distance - sa.distance;
                if (ds <= 0f) ds += length; // seam
                Vector3 ta = Vector3.ProjectOnPlane(sa.tangent, Vector3.up);
                Vector3 tb = Vector3.ProjectOnPlane(sb.tangent, Vector3.up);
                samples[i].curvature = ds > 1e-5f && ta.sqrMagnitude > 1e-8f && tb.sqrMagnitude > 1e-8f
                    ? Vector3.SignedAngle(ta, tb, Vector3.up) * Mathf.Deg2Rad / ds
                    : 0f;
            }
        }

        static Vector3 SafeNormalize(Vector3 v, Vector3 fallback) => v.sqrMagnitude > 1e-12f ? v.normalized : fallback;
    }
}
