using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Distance bookkeeping over the samples, the same for open and closed tracks: the road from a sample to the next, and
    /// forward distance between any two (round the seam on a closed lap).
    /// </summary>
    public readonly struct TrackLine
    {
        public readonly TrackSample[] samples;
        public readonly bool closed;
        public readonly float length;

        public TrackLine(TrackSample[] samples, bool closed, float length)
        {
            this.samples = samples;
            this.closed = closed;
            this.length = length;
        }

        public int Count => samples.Length;

        /// <summary>Index <paramref name="i"/> wrapped on a closed lap, clamped on an open line.</summary>
        public int Wrap(int i)
        {
            int n = samples.Length;
            return closed ? ((i % n) + n) % n : Mathf.Clamp(i, 0, n - 1);
        }

        /// <summary>Road from sample i to the next (0 after the last of an open line).</summary>
        public float Gap(int i)
        {
            int n = samples.Length;
            if (i < n - 1) return samples[i + 1].distance - samples[i].distance;
            return closed ? length - samples[n - 1].distance + samples[0].distance : 0f;
        }

        /// <summary>Forward distance from sample a to sample b (round the seam if b is behind a on a closed lap).</summary>
        public float Forward(int a, int b)
        {
            float d = samples[b].distance - samples[a].distance;
            return d < 0f && closed ? d + length : d;
        }

        /// <summary>Shortest distance along the road between two samples, either way round on a closed lap.</summary>
        public float Separation(int a, int b)
        {
            float d = Mathf.Abs(samples[b].distance - samples[a].distance);
            return closed ? Mathf.Min(d, length - d) : d;
        }

        /// <summary>
        /// Gaussian average of a per-sample value over distance (sigma = window / 2), weighted by each sample's share of road
        /// so the denser samples in bends do not outvote the straights.
        /// </summary>
        public float[] Smooth(float[] values, float window)
        {
            int n = values.Length;
            var result = new float[n];
            if (window <= 0f || n < 3)
            {
                System.Array.Copy(values, result, n);
                return result;
            }
            float sigma = window * 0.5f;
            float reach = sigma * 2.5f;
            float inv2s2 = 1f / (2f * sigma * sigma);

            // Each sample's share of road: half the gap on either side.
            var share = new float[n];
            for (int j = 0; j < n; j++)
                share[j] = Mathf.Max(1e-3f, 0.5f * (Gap(j) + (closed || j > 0 ? Gap(Wrap(j - 1)) : 0f)));

            for (int i = 0; i < n; i++)
            {
                float sum = values[i] * share[i], weight = share[i];
                float d = 0f;
                for (int k = 1; k <= n / 2; k++) // ahead
                {
                    int j = i + k;
                    if (!closed && j >= n) break;
                    d += Gap(Wrap(j - 1));
                    if (d > reach) break;
                    float w = Mathf.Exp(-d * d * inv2s2) * share[Wrap(j)];
                    sum += values[Wrap(j)] * w;
                    weight += w;
                }
                d = 0f;
                for (int k = 1; k <= (n - 1) / 2; k++) // behind
                {
                    int j = i - k;
                    if (!closed && j < 0) break;
                    d += Gap(Wrap(j));
                    if (d > reach) break;
                    float w = Mathf.Exp(-d * d * inv2s2) * share[Wrap(j)];
                    sum += values[Wrap(j)] * w;
                    weight += w;
                }
                result[i] = sum / weight;
            }
            return result;
        }
    }
}
