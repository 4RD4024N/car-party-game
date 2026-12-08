using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    public enum BasinKind
    {
        /// <summary>A dry creek valley crossing the road and running on across the land, winding a little.</summary>
        Valley,
        /// <summary>A closed bowl round the crossing with still water in it.</summary>
        Lake,
    }

    /// <summary>
    /// Low ground a bridge crosses. In its own frame: <c>v</c> along the valley (across the road), <c>u</c> across it (along
    /// the road at the crossing). A flat floor <see cref="floorHalfWidth"/> wide either side of a gently winding middle
    /// line, banks rising at <see cref="bankSlope"/> (gentle enough to stay grass); a valley's floor runs on and falls
    /// gently, a lake's rises at its ends into a closed bowl so its water never reaches anything else.
    /// </summary>
    [Serializable]
    public struct Basin
    {
        public BasinKind kind;
        public Vector2 centre;      // local x/z where the road crosses
        public Vector2 along;       // unit, along the valley
        public float floorY;
        public float floorHalfWidth;
        public float bankSlope;     // rise over run
        public float floorLength;   // lake: half length of its flat floor along the valley
        public float endSlope;      // lake: how its floor rises past that
        public float fall;          // valley: how its floor falls along it (rise over run)
        public float meander, meanderLength, meanderPhase;
        public float waterLevel;    // lake only
        public float protectFrom, protectTo; // the lap's stretch that may be dug under (the bridge)

        public Vector2 Across => new(-along.y, along.x);

        /// <summary>The basin's ground at a point (local x/z), ignoring the land that was there.</summary>
        public float Ground(Vector2 p)
        {
            var d = p - centre;
            float v = Vector2.Dot(d, along), u = Vector2.Dot(d, Across);
            // no wind right at the crossing, so the bridge stays square to the valley
            float wind = meander * Mathf.Sin(2f * Mathf.PI * v / Mathf.Max(1f, meanderLength) + meanderPhase)
                         * Mathf.SmoothStep(0f, 1f, (Mathf.Abs(v) - 40f) / 80f);
            float off = Mathf.Abs(u - wind);
            float floor = kind == BasinKind.Valley
                ? floorY - fall * v
                : floorY + Mathf.Max(0f, Mathf.Abs(v) - floorLength) * endSlope;
            return floor + Mathf.Max(0f, off - floorHalfWidth) * bankSlope;
        }

        /// <summary>Whether a point (local x/z) is on a valley's open floor (where a creek would run: nothing grows there).</summary>
        public bool OnFloor(Vector2 p, float share = 0.8f)
        {
            if (kind != BasinKind.Valley) return false;
            var d = p - centre;
            float v = Vector2.Dot(d, along), u = Vector2.Dot(d, Across);
            float wind = meander * Mathf.Sin(2f * Mathf.PI * v / Mathf.Max(1f, meanderLength) + meanderPhase)
                         * Mathf.SmoothStep(0f, 1f, (Mathf.Abs(v) - 40f) / 80f);
            return Mathf.Abs(u - wind) <= floorHalfWidth * share;
        }

        /// <summary>The lake's water reaches this far from the middle (u, v); for the water surface's size.</summary>
        public Vector2 WaterReach
        {
            get
            {
                float rise = Mathf.Max(0f, waterLevel - floorY);
                return new Vector2(floorHalfWidth + meander + rise / Mathf.Max(0.05f, bankSlope),
                    floorLength + rise / Mathf.Max(0.05f, endSlope));
            }
        }

        /// <summary>Whether a point (local x/z) lies inside the water's outline (an ellipse round the bowl).</summary>
        public bool UnderWater(Vector2 p, float margin = 0f)
        {
            if (kind != BasinKind.Lake) return false;
            var d = p - centre;
            var reach = WaterReach + Vector2.one * margin;
            float u = Vector2.Dot(d, Across) / reach.x, v = Vector2.Dot(d, along) / reach.y;
            return u * u + v * v <= 1f;
        }
    }

    /// <summary>
    /// Shapes the land into the plan's basins over the whole map (not only near the road). A valley only digs; a lake
    /// sets its bowl outright (raising a low rim if need be, so it holds its water) and blends out round it. Near other
    /// stretches of road the land is left alone, so they cross on their own ground.
    /// </summary>
    public class BasinShaper : ITerrainShaper
    {
        readonly List<Basin> basins;
        readonly float[] distances;
        readonly float length;

        const float KeepNearRoad = 6f, KeepFade = 22f;

        public BasinShaper(List<Basin> basins, TrackSample[] samples, float length)
        {
            this.basins = basins;
            this.length = length;
            distances = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++) distances[i] = samples[i].distance;
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            if (basins == null || basins.Count == 0) return;
            int res = field.resolution, n = distances.Length;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                var p = field.PointOf(x, z);
                ref var cell = ref field.At(x, z);
                foreach (var basin in basins)
                {
                    float ground = basin.Ground(p);
                    float h = heights[z, x];
                    float shaped;
                    if (basin.kind == BasinKind.Lake)
                    {
                        // inside the rim the bowl is the ground (raised where the land was lower, so it holds its water);
                        // past it the bowl only digs, and a raised rim falls back to the land at about 1:1
                        float rim = basin.waterLevel + 1.5f;
                        if (ground <= rim) shaped = ground;
                        else
                        {
                            shaped = Mathf.Min(h, ground);
                            if (h < rim) shaped = Mathf.Max(h, rim - (ground - rim) / basin.bankSlope);
                        }
                        if (Mathf.Abs(shaped - h) < 1e-3f) continue;
                    }
                    else
                    {
                        if (ground >= h) continue;
                        shaped = ground;
                    }

                    // other stretches of road keep their ground; the bridge's stretch may be dug under
                    float keep = 0f;
                    if (cell.segment >= 0)
                    {
                        int next = (cell.segment + 1) % n;
                        float gap = next == 0 ? length - distances[cell.segment] : distances[next] - distances[cell.segment];
                        float along = distances[cell.segment] + cell.t * gap;
                        bool bridge = Mathf.Repeat(along - basin.protectFrom, length) <= basin.protectTo - basin.protectFrom;
                        if (!bridge) keep = 1f - Mathf.SmoothStep(0f, 1f, (cell.pastRoad - KeepNearRoad) / KeepFade);
                    }
                    heights[z, x] = Mathf.Lerp(shaped, h, keep);
                }
            }
        }
    }
}
