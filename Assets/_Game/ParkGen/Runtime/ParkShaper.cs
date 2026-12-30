using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.ParkGen
{
    /// <summary>
    /// Fits the race tracks' land round a car park (PARK USTASI): level under the lot and a strip about it, then banks up or down to the hills, with
    /// earth heaped on the cut-and-cover tunnels its service road leaves by. Sits beside the Track Generator, which runs it on every build. Heights are
    /// local, the lot's surface at 0.
    /// </summary>
    [DisallowMultipleComponent]
    public class ParkShaper : MonoBehaviour, ITerrainShaper
    {
        /// <summary>A straight tunnel along local x: its mouth, its blind end and the line it runs on.</summary>
        [Serializable]
        public struct Tunnel
        {
            public float mouth, end, z;
        }

        /// <summary>Half a tunnel's width inside, how far to each side the land is dug out for its walls (they are thick enough to hide a height map's ramp),
        /// where the earth stands beside them, and how high its roof is (m).</summary>
        public const float Clear = 5.1f, Dug = 7.8f, Beside = 9.4f, Roof = 6.2f;

        [Tooltip("Half the lot (m) and how much its corners are cut.")]
        [SerializeField] Vector2 half = new(84.7f, 54.7f);
        [SerializeField] float corner = 12f;
        [Tooltip("Level ground round the lot (m), then the steepest bank (rise over run).")]
        [SerializeField] float level = 7f, bank = 0.42f;
        [Tooltip("The hills stand this much higher a good way off, clear of the road, so the lot lies in a valley (m).")]
        [SerializeField] float rise;
        [Tooltip("Over how far they rise, from where (m outside the lot, or outside the plain when there is one).")]
        [SerializeField] float riseFrom = 25f, riseOver = 170f;
        [Tooltip("Open country the hills keep off: x0, z0, x1, z1. Empty: the lot alone.")]
        [SerializeField] Vector4 plain;
        [Tooltip("The side they stand on (length: how much less the other side has), and how craggy they are, 0..1.")]
        [SerializeField] Vector2 toward;
        [SerializeField] float crag;
        [Tooltip("A lot in two terraces: the z its upper one starts at (it lies on the -z side), how high it is, and how much narrower on each side. Height 0: one level.")]
        [SerializeField] Vector3 terrace;
        [Tooltip("Where a road comes in from beyond the land: the hills keep off its end (x, z and how far, m). 0: nowhere.")]
        [SerializeField] Vector3 valley;
        [SerializeField] Tunnel[] tunnels = Array.Empty<Tunnel>();

        public void Set(Vector2 half, float corner, float level, float bank, Tunnel[] tunnels, float rise = 0f) =>
            (this.half, this.corner, this.level, this.bank, this.tunnels, this.rise) = (half, corner, level, bank, tunnels, rise);

        /// <summary>A mountain range beyond a plain.</summary>
        public void Range(Vector4 plain, float from, float over, Vector2 toward, float crag) =>
            (this.plain, riseFrom, riseOver, this.toward, this.crag) = (plain, from, over, toward, crag);

        public void Terrace(float z, float high, float inset) => terrace = new Vector3(z, high, inset);

        public void Valley(float x, float z, float over) => valley = new Vector3(x, z, over);

        // the hills' own share of the rise at a spot
        float Mountain(Vector2 p, float outside)
        {
            float far = outside;
            if (plain.z > plain.x) far = new Vector2(Mathf.Max(0f, Mathf.Max(plain.x - p.x, p.x - plain.z)), Mathf.Max(0f, Mathf.Max(plain.y - p.y, p.y - plain.w))).magnitude;
            float share = Mathf.SmoothStep(0f, 1f, (far - riseFrom) / riseOver);
            if (valley.z > 0f) share *= Mathf.SmoothStep(0f, 1f, (Vector2.Distance(p, valley) - 12f) / valley.z);
            if (share <= 0f) return 0f;
            float side = toward.magnitude;
            if (side > 0f) share *= Mathf.Lerp(1f - side, 1f, Mathf.SmoothStep(0f, 1f, Vector2.Dot(p.normalized, toward / side) * 0.75f + 0.5f));
            if (crag <= 0f) return share;
            float Ridge(float scale) => 1f - Mathf.Abs(2f * Mathf.PerlinNoise(p.x / scale + 31.7f, p.y / scale + 57.3f) - 1f);
            float ridge = Ridge(310f) * 0.62f + Ridge(140f) * 0.26f + Ridge(52f) * 0.12f;
            return share * Mathf.Lerp(1f, ridge * ridge * 1.6f, crag);
        }

        /// <summary>How far outside the lot's edge a point is (m; negative inside).</summary>
        public float Outside(Vector2 p)
        {
            Vector2 a = new(Mathf.Abs(p.x), Mathf.Abs(p.y));
            if (terrace.y > 0f && p.y < terrace.x) a.x += terrace.z;
            var d = a - half;
            float box = Mathf.Max(d.x, d.y) > 0f ? new Vector2(Mathf.Max(0f, d.x), Mathf.Max(0f, d.y)).magnitude : Mathf.Max(d.x, d.y);
            return Mathf.Max(box, (a.x + a.y - half.x - half.y + corner) * 0.70710678f);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    var p = field.PointOf(x, z);
                    float outside = Outside(p), h = heights[z, x];
                    ref var cell = ref field.At(x, z);
                    bool road = cell.segment >= 0 && cell.beyond < 3f;
                    if (!road)
                    {
                        float clear = cell.segment >= 0 ? Mathf.SmoothStep(0f, 1f, (cell.beyond - 12f) / 90f) : 1f;
                        h += rise * clear * Mountain(p, outside);
                        // the bank's limit up and down from the lot
                        float reach = Mathf.Max(0f, outside - level) * bank;
                        float foot = terrace.y > 0f ? terrace.y * Mathf.SmoothStep(0f, 1f, (terrace.x - p.y) / (1.5f + Mathf.Max(0f, outside) * 1.6f)) : 0f;
                        h = Mathf.Clamp(h, foot - reach, foot + reach);
                        // a little under the paving beside it, well under the lot's own floor
                        if (outside < level) h = outside < -1.5f ? -0.4f : foot - 0.05f;
                    }
                    foreach (var t in tunnels) h = Heap(t, p, h);
                    heights[z, x] = h;
                }
            });
            // the generator asks one shaper: the ones beside it (an airfield, a quay) have their turn here
            foreach (var other in GetComponents<ITerrainShaper>())
                if (!ReferenceEquals(other, this)) other.Shape(field, heights, hills);
        }

        // earth over and beside a tunnel, the road's bed cut clear through it
        static float Heap(Tunnel t, Vector2 p, float h)
        {
            float way = Mathf.Sign(t.end - t.mouth), into = (p.x - t.mouth) * way, length = Mathf.Abs(t.end - t.mouth), off = Mathf.Abs(p.y - t.z);
            float past = into - length;
            // the hill comes down to the tunnel's roof about it
            float away = new Vector2(Mathf.Max(0f, Mathf.Max(-into, past)), Mathf.Max(0f, off - Beside)).magnitude;
            h = Mathf.Min(h, Roof + away * 0.4f);
            if (into < -16f) return off < Dug && into > -40f ? Mathf.Min(h, -0.05f) : h;
            if (off < Dug && past < 0f) return into < 0f ? Mathf.Min(h, -0.05f) : -0.3f;
            // up to the roof from the front, then back into the hill behind
            float front = Mathf.Clamp01((into + 9f) / 11f) * Roof;
            float side = Mathf.Max(0f, off - Beside - 3f) * 0.45f;
            float heap = front - side;
            return Mathf.Max(h, heap);
        }
    }
}
