using System.Collections.Generic;
using NUnit.Framework;
using Unity.Burst;
using UnityEngine;

namespace CarParty.TrackGen.Tests
{
    /// <summary>The faster map build makes the same map: rain with and without Burst, spacing against a plain search.</summary>
    public class MapBuildSpeedTests
    {
        static float[,] Rained(bool burst)
        {
            const int res = 129;
            var heights = new float[res, res];
            var mask = new float[res, res];
            var rainOn = new bool[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                heights[z, x] = 20f + 14f * Mathf.PerlinNoise(x * 0.06f + 3f, z * 0.06f + 8f);
                mask[z, x] = Mathf.PerlinNoise(x * 0.2f, z * 0.2f);
                rainOn[z, x] = x > 10;
            }
            bool before = BurstCompiler.Options.EnableBurstCompilation;
            BurstCompiler.Options.EnableBurstCompilation = burst;
            try { TerrainErosion.Erode(heights, mask, rainOn, 1.5f, TerrainErosion.Settings.Default(8000), 5); }
            finally { BurstCompiler.Options.EnableBurstCompilation = before; }
            return heights;
        }

        [Test]
        public void RainFallsTheSameWithBurst()
        {
            CollectionAssert.AreEqual(Rained(false), Rained(true));
        }

        [Test]
        public void OccupancyAnswersLikeAPlainSearch()
        {
            var random = new System.Random(4);
            var occupancy = new Occupancy();
            var all = new List<Vector3>();
            int free = 0;
            for (int i = 0; i < 4000; i++)
            {
                var p = new Vector2((float)random.NextDouble() * 400f - 200f, (float)random.NextDouble() * 400f - 200f);
                float radius = i % 40 == 0 ? 25f : 0.3f + 3f * (float)random.NextDouble();
                bool clear = all.TrueForAll(o => (new Vector2(o.x, o.y) - p).sqrMagnitude >= (radius + o.z) * (radius + o.z));
                Assert.AreEqual(clear, occupancy.Free(p, radius), $"{p} r {radius}");
                if (!clear) continue;
                free++;
                occupancy.Add(p, radius);
                all.Add(new Vector3(p.x, p.y, radius));
            }
            Assert.Greater(free, 100);
        }
    }
}
