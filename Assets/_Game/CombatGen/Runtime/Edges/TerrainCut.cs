using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// A valley dug under a stretch of road (a bridge's): the land drops <see cref="depth"/> below the road across
    /// <see cref="halfWidth"/> either side of the middle, its sides running out over <see cref="sideRun"/> and its ends
    /// over <see cref="endRun"/> metres of road, so the road leaves the ground and the bridge builder gives it a deck.
    /// </summary>
    [Serializable]
    public struct TerrainCut
    {
        public float from, to;     // m along the lap
        public float depth;
        public float halfWidth;
        public float sideRun;
        public float endRun;

        /// <summary>How much of the cut a point gets (0..1): <paramref name="x"/> m from <see cref="from"/>, <paramref name="lateral"/> m across.</summary>
        public float Weight(float x, float lateral)
        {
            float span = to - from;
            if (x < -endRun || x > span + endRun) return 0f;
            float along = x < 0f ? 1f - Mathf.SmoothStep(0f, 1f, -x / endRun)
                : x > span ? 1f - Mathf.SmoothStep(0f, 1f, (x - span) / endRun) : 1f;
            float across = 1f - Mathf.SmoothStep(0f, 1f, (Mathf.Abs(lateral) - halfWidth) / Mathf.Max(0.1f, sideRun));
            return along * across;
        }
    }

    /// <summary>Digs the plan's terrain cuts, after the edges are shaped (the deepest of the land and the cut wins).</summary>
    public class CutShaper : ITerrainShaper
    {
        readonly List<TerrainCut> cuts;
        readonly float[] distances;
        readonly float length;

        public CutShaper(List<TerrainCut> cuts, TrackSample[] samples, float length)
        {
            this.cuts = cuts;
            this.length = length;
            distances = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++) distances[i] = samples[i].distance;
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            if (cuts == null || cuts.Count == 0) return;
            int res = field.resolution, n = distances.Length;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                ref var cell = ref field.At(x, z);
                if (cell.segment < 0) continue;
                int next = (cell.segment + 1) % n;
                float gap = next == 0 ? length - distances[cell.segment] : distances[next] - distances[cell.segment];
                float along = distances[cell.segment] + cell.t * gap;
                foreach (var cut in cuts)
                {
                    float w = cut.Weight(Mathf.Repeat(along - cut.from + cut.endRun, length) - cut.endRun, cell.lateral);
                    if (w <= 0f) continue;
                    float target = cell.surfaceY - cut.depth;
                    heights[z, x] = Mathf.Min(heights[z, x], Mathf.Lerp(heights[z, x], target, w));
                }
            }
        }
    }

    /// <summary>Several shapers one after another.</summary>
    public class ShaperChain : ITerrainShaper
    {
        readonly ITerrainShaper[] shapers;
        public ShaperChain(params ITerrainShaper[] shapers) => this.shapers = shapers;

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            foreach (var shaper in shapers) shaper?.Shape(field, heights, hills);
        }
    }
}
