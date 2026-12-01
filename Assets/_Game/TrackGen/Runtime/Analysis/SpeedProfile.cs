using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// A quasi-steady-state lap estimate: how fast a car could take each point, given grip, acceleration and braking.
    /// Not a simulation of the game's car; a measure of the track, for placing things (braking boards, run-off depth) and
    /// for the bots' target speeds.
    /// <list type="number">
    /// <item>Grip limit per sample: on a bend of radius R banked by θ (towards the inside),
    /// v² = g·R·(μ + tan θ) / (1 − μ·tan θ); capped at top speed.</item>
    /// <item>Forward pass: no faster than accelerating from the previous sample allows, v² ≤ v₀² + 2·a·ds, with a fading
    /// towards top speed (a · (1 − (v / v_top)²), so the car does not reach top speed in an instant).</item>
    /// <item>Backward pass: no faster than braking to the next sample allows, v² ≤ v₁² + 2·b·ds.</item>
    /// </list>
    /// On a closed lap both passes start at the slowest point (where the grip limit is the answer whatever came before),
    /// so one lap of each settles it.
    /// </summary>
    public static class SpeedProfile
    {
        const float Gravity = 9.81f;

        public static float[] GripLimit(TrackLine line, float[] curvature, TrackAnalysisSettings settings)
        {
            int n = line.Count;
            var limit = new float[n];
            for (int i = 0; i < n; i++)
            {
                float k = curvature[i];
                if (Mathf.Abs(k) < 1e-6f)
                {
                    limit[i] = settings.topSpeed;
                    continue;
                }
                // Positive bank lowers the right edge, which helps a right-hand bend (k > 0) and hurts a left one.
                float helpful = line.samples[i].bank * Mathf.Sign(k) * Mathf.Deg2Rad;
                float tan = Mathf.Tan(helpful);
                float mu = settings.grip;
                float denominator = 1f - mu * tan;
                float numerator = mu + tan;
                float radius = 1f / Mathf.Abs(k);
                limit[i] = denominator <= 1e-4f
                    ? settings.topSpeed
                    : Mathf.Min(settings.topSpeed, Mathf.Sqrt(Mathf.Max(0f, Gravity * radius * numerator / denominator)));
            }
            return limit;
        }

        public static float[] Solve(TrackLine line, float[] limit, TrackAnalysisSettings settings, out float[] forwardOnly)
        {
            int n = line.Count;
            var v = (float[])limit.Clone();

            int start = 0;
            if (line.closed)
                for (int i = 1; i < n; i++)
                    if (limit[i] < limit[start]) start = i;

            // Forward: acceleration.
            int steps = line.closed ? n : n - 1;
            for (int s = 0; s < steps; s++)
            {
                int i = line.closed ? (start + s) % n : s;
                int j = line.closed ? (i + 1) % n : i + 1;
                float a = settings.acceleration * Mathf.Max(0.05f, 1f - Sq(v[i] / settings.topSpeed));
                v[j] = Mathf.Min(v[j], Mathf.Sqrt(v[i] * v[i] + 2f * a * line.Gap(i)));
            }
            forwardOnly = (float[])v.Clone();

            // Backward: braking.
            for (int s = 0; s < steps; s++)
            {
                int j = line.closed ? ((start - s) % n + n) % n : n - 1 - s;
                int i = line.closed ? (j - 1 + n) % n : j - 1;
                v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[j] * v[j] + 2f * settings.braking * line.Gap(i)));
            }
            return v;
        }

        /// <summary>Seconds for a lap (or the whole line) at the given speeds.</summary>
        public static float LapTime(TrackLine line, float[] speed)
        {
            int n = line.Count;
            int steps = line.closed ? n : n - 1;
            float t = 0f;
            for (int i = 0; i < steps; i++)
            {
                int j = (i + 1) % n;
                float avg = 0.5f * (speed[i] + speed[j]);
                t += line.Gap(i) / Mathf.Max(0.5f, avg);
            }
            return t;
        }

        /// <summary>
        /// Stretches where braking held the speed below what acceleration alone would reach, each tied to the corner whose
        /// entry it ends nearest to.
        /// </summary>
        public static List<BrakeZone> BrakeZones(TrackLine line, float[] speed, float[] forwardOnly, List<CornerInfo> corners,
            TrackAnalysisSettings settings)
        {
            var zones = new List<BrakeZone>();
            int n = line.Count;
            if (n < 2) return zones;

            // Scan from a sample that is not braking, so a zone is never cut by the seam.
            int origin = 0;
            if (line.closed)
                for (int i = 0; i < n; i++)
                    if (!Braking(i))
                    {
                        origin = i;
                        break;
                    }

            int zoneStart = -1;
            for (int s = 0; s <= n; s++)
            {
                int i = line.closed ? (origin + s) % n : Mathf.Min(s, n - 1);
                bool braking = s < n && Braking(i);
                if (braking && zoneStart < 0) zoneStart = i;
                else if (!braking && zoneStart >= 0)
                {
                    int end = line.Wrap(i - 1);
                    // The zone's last braking step runs to the sample after it, where the speed bottoms out.
                    int bottom = line.closed ? (end + 1) % n : Mathf.Min(end + 1, n - 1);
                    float drop = speed[zoneStart] - speed[bottom];
                    if (drop >= settings.minBrakeDrop)
                        zones.Add(new BrakeZone
                        {
                            from = zoneStart,
                            to = bottom,
                            startSpeed = speed[zoneStart],
                            endSpeed = speed[bottom],
                            length = line.Forward(zoneStart, bottom),
                            corner = NearestCorner(line, corners, bottom),
                        });
                    zoneStart = -1;
                }
                if (!line.closed && s >= n - 1 && zoneStart < 0) break;
            }
            zones.Sort((a, b) => line.samples[a.from].distance.CompareTo(line.samples[b.from].distance));
            return zones;

            // Braking: the next sample is slower and slower than acceleration alone would make it.
            bool Braking(int i)
            {
                if (!line.closed && i >= n - 1) return false;
                int j = (i + 1) % n;
                return speed[j] < speed[i] - 1e-3f && speed[j] < forwardOnly[j] - 1e-3f;
            }
        }

        static int NearestCorner(TrackLine line, List<CornerInfo> corners, int sample)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int c = 0; c < corners.Count; c++)
            {
                // The braking ends at or just after the corner's entry, before its exit.
                float toApex = line.Forward(sample, corners[c].apex);
                float fromEntry = line.Forward(corners[c].entry, sample);
                float d = Mathf.Min(toApex, fromEntry);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            return bestDistance < 150f ? best : -1;
        }

        static float Sq(float x) => x * x;
    }
}
