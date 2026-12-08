using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Writes the planned edges into the land after TrackGen has made its banks: past the shoulder a slightly bumpy verge
    /// at the road's level, then the edge kinds' shapes, then a blend back to whatever the land was. Where two parts of
    /// the lap share ground (between hairpin legs) the shaping fades out at the midline so neither cuts into the other.
    /// </summary>
    public class EdgeShaper : ITerrainShaper
    {
        readonly EdgeProfile[] left, right;
        readonly float blendOut;
        readonly float noiseX, noiseZ;

        // the verge falls gently away from the road so it never stands proud of the shoulder
        const float VergeFall = 0.02f;
        const float BumpScale = 7f;

        public EdgeShaper(EdgeProfile[] left, EdgeProfile[] right, float blendOut, int seed)
        {
            this.left = left;
            this.right = right;
            this.blendOut = Mathf.Max(1f, blendOut);
            var random = CombatSeed.Random(seed, "edge.bumps");
            noiseX = random.Range(0f, 5000f);
            noiseZ = random.Range(0f, 5000f);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                ref var cell = ref field.At(x, z);
                if (cell.segment < 0) continue;
                var profiles = cell.lateral >= 0f ? right : left;
                if (profiles == null || cell.segment >= profiles.Length) continue;
                int i = cell.t < 0.5f ? cell.segment : (cell.segment + 1) % profiles.Length;
                var p = profiles[i];

                // past the shoulder's edge; the shoulder and road are the meshes' and the land stays under them
                float d = cell.pastRoad - p.shoulder;
                if (d <= 0f) continue;
                float reach = p.verge + p.Reach();
                float outside = Mathf.SmoothStep(0f, 1f, (d - reach) / blendOut);
                if (outside >= 1f) continue;

                var point = field.PointOf(x, z);
                float bumps = p.roughness * (Mathf.PerlinNoise(point.x / BumpScale + noiseX, point.y / BumpScale + noiseZ) * 2f - 1f);
                bumps *= Mathf.SmoothStep(0f, 1f, d / 2f);
                float shaped = cell.surfaceY - VergeFall * Mathf.Min(d, p.verge) + bumps;
                if (d > p.verge) shaped += p.Height(d - p.verge) - 0.5f * bumps;

                float keep = outside;
                // halfway between two parts of the lap the land is the old blend of both banks
                float share = TrackTerrainBuilder.PartShare(cell);
                if (share > 0f) keep = Mathf.Max(keep, Mathf.Clamp01(share * 2f));
                heights[z, x] = Mathf.Lerp(shaped, heights[z, x], keep);
            }
        }
    }
}
