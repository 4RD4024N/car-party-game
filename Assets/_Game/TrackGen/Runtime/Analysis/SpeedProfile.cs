using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Quasi-steady-state lap estimate of how fast each point can be taken; a measure of the track, not of the game's car.
    /// Grip limit v² = g·R·(μ + tan θ) / (1 − μ·tan θ), then a forward (acceleration) and a backward (braking) pass.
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
                // positive bank lowers the right edge: helps right bends (k > 0), hurts left ones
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

            // closed laps start at the slowest point, where the grip limit holds whatever came before
            int start = 0;
            if (line.closed)
                for (int i = 1; i < n; i++)
                    if (limit[i] < limit[start]) start = i;

            int steps = line.closed ? n : n - 1;
            for (int s = 0; s < steps; s++)
            {
                int i = line.closed ? (start + s) % n : s;
                int j = line.closed ? (i + 1) % n : i + 1;
                float a = settings.acceleration * Mathf.Max(0.05f, 1f - Sq(v[i] / settings.topSpeed));
                v[j] = Mathf.Min(v[j], Mathf.Sqrt(v[i] * v[i] + 2f * a * line.Gap(i)));
            }
            forwardOnly = (float[])v.Clone();

            for (int s = 0; s < steps; s++)
            {
                int j = line.closed ? ((start - s) % n + n) % n : n - 1 - s;
                int i = line.closed ? (j - 1 + n) % n : j - 1;
                v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[j] * v[j] + 2f * settings.braking * line.Gap(i)));
            }
            return v;
        }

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

        /// <summary>Stretches where braking held speed below the acceleration-only limit, each tied to its nearest corner.</summary>
        public static List<BrakeZone> BrakeZones(TrackLine line, float[] speed, float[] forwardOnly, List<CornerInfo> corners,
            TrackAnalysisSettings settings)
        {
            var zones = new List<BrakeZone>();
            int n = line.Count;
            if (n < 2) return zones;

            // start on a non-braking sample so the seam never cuts a zone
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
                    // last braking step runs to the next sample, where speed bottoms out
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
