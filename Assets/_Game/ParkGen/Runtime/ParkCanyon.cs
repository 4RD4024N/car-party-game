using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.ParkGen
{
    /// <summary>
    /// Desert land round a fan-shaped car park (PARK USTASI's drive-in): level about the lot and stepping up with its rows, then open flats with red mesas
    /// stood where the map wants them, cliffs in two steps over their scree. Sits beside the Track Generator, which runs it on every build. Local metres.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ParkCanyon : MonoBehaviour, ITerrainShaper
    {
        [Serializable]
        public struct Mesa
        {
            public Vector2 at, half;
            public float high, yaw;
        }

        [Tooltip("The lot's outline, without hollows, any way round (x, z).")]
        [SerializeField] Vector2[] lot = Array.Empty<Vector2>();
        [Tooltip("Where each step up starts, measured from the lot's middle (m), how long it is and how high.")]
        [SerializeField] float[] steps = Array.Empty<float>();
        [SerializeField] float stepLong = 4.5f, stepHigh = 0.6f;
        [Tooltip("Level ground round the lot (m), then the steepest bank (rise over run).")]
        [SerializeField] float level = 9f, bank = 0.1f;
        [SerializeField] Mesa[] mesas = Array.Empty<Mesa>();
        [Tooltip("The land's own edge is lifted by this much, so it ends against the sky as hills (m).")]
        [SerializeField] float rim = 20f;

        public void Set(Vector2[] lot, float[] steps, Mesa[] mesas) => (this.lot, this.steps, this.mesas) = (lot, steps, mesas);

        /// <summary>The lot's floor at a distance from its middle.</summary>
        public float Floor(float r)
        {
            float h = 0f;
            foreach (float s in steps) h += stepHigh * Mathf.Clamp01((r - s) / stepLong);
            return h;
        }

        float Outside(Vector2 p)
        {
            float best = float.MaxValue;
            bool inside = true;
            for (int i = 0; i < lot.Length; i++)
            {
                Vector2 a = lot[i], b = lot[(i + 1) % lot.Length], d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude);
                best = Mathf.Min(best, (p - a - d * t).sqrMagnitude);
                if (d.x * (p.y - a.y) - d.y * (p.x - a.x) < 0f) inside = false;
            }
            return inside ? -Mathf.Sqrt(best) : Mathf.Sqrt(best);
        }

        static float Noise(Vector2 p, float size, float shift) => Mathf.PerlinNoise(p.x / size + shift, p.y / size + shift * 0.37f);

        static float Raised(in Mesa m, Vector2 p)
        {
            float a = m.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            var d = p - m.at;
            var q = new Vector2(Mathf.Abs(d.x * c - d.y * s) / m.half.x, Mathf.Abs(d.x * s + d.y * c) / m.half.y);
            float size = Mathf.Min(m.half.x, m.half.y), about = Mathf.Pow(Mathf.Pow(q.x, 2.6f) + Mathf.Pow(q.y, 2.6f), 1f / 2.6f);
            if (about > 4f) return 0f;
            // metres in from the cliff's line, its outline nicked by gullies
            float nick = Mathf.Min(16f, size * 0.42f), inward = (1f - about) * size + (Noise(p, 34f, 11.3f) - 0.5f) * nick * 1.5f + (Noise(p, 11f, 47.1f) - 0.5f) * nick * 0.6f;
            float apron = m.high * 1.05f;
            float scree = Mathf.Clamp01((inward + apron) / apron);
            float lower = Mathf.SmoothStep(0f, 1f, inward / 3.2f), upper = Mathf.SmoothStep(0f, 1f, (inward - size * 0.13f - 3f) / 3.4f);
            return m.high * (0.3f * scree * scree + 0.3f * lower + 0.4f * upper) + 2.2f * upper * (Noise(p, 17f, 5.9f) - 0.5f);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            Vector2 middle = field.origin + field.size * 0.5f, half = field.size * 0.5f;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    var p = field.PointOf(x, z);
                    ref var cell = ref field.At(x, z);
                    if (cell.segment >= 0 && cell.beyond < 3f) continue;
                    float h = heights[z, x], clear = cell.segment >= 0 ? Mathf.SmoothStep(0f, 1f, (cell.beyond - 14f) / 40f) : 1f;
                    float outside = p.sqrMagnitude < 210f * 210f ? Outside(p) : 999f;
                    if (clear > 0f && outside > 20f)
                    {
                        float over = 0f;
                        foreach (var m in mesas) over = Mathf.Max(over, Raised(m, p));
                        var edge = new Vector2(Mathf.Abs(p.x - middle.x) / half.x, Mathf.Abs(p.y - middle.y) / half.y);
                        over += rim * Mathf.SmoothStep(0f, 1f, (Mathf.Max(edge.x, edge.y) - 0.74f) / 0.24f) * (0.55f + 0.9f * Noise(p, 90f, 23.7f));
                        h += over * clear;
                    }
                    if (outside < 200f)
                    {
                        float foot = Floor(p.magnitude) * Mathf.SmoothStep(0f, 1f, (p.y - 4f) / 14f), reach = Mathf.Max(0f, outside - level) * bank;
                        h = Mathf.Clamp(h, foot - reach, foot + reach * 1.6f + Mathf.Max(0f, outside - 60f) * 0.8f);
                        // under the lot well below it: from afar the land is drawn coarser and would come through
                        if (outside < level) h = outside < -1.5f ? foot - Mathf.Lerp(0.7f, 3.5f, (-1.5f - outside) / 5f) : foot - 0.05f;
                    }
                    heights[z, x] = h;
                }
            });
        }
    }
}
