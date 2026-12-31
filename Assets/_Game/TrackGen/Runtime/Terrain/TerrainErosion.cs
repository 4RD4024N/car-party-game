using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Droplet hydraulic erosion (after Beyer, "Implementation of a method for hydraulic erosion", 2015): each drop runs
    /// downhill with some inertia, picks up soil while speeding up on a slope, drops it where it slows or the ground rises.
    /// Pure data on a [z, x] heightmap in metres, deterministic for a seed. A 0..1 mask per point says how much it may
    /// change: 0 leaves the road, its bands and the platform behind the barrier exactly as they are.
    /// </summary>
    public static class TerrainErosion
    {
        public struct Settings
        {
            public int droplets;
            public int lifetime;
            public float inertia;
            public float capacity;
            public float minSlope;
            public float erodeSpeed, depositSpeed;
            public float evaporate;
            public float gravity;
            public int radius;
            /// <summary>Total change limit per point (m), so no canyon forms beside the track</summary>
            public float maxChange;

            public static Settings Default(int droplets) => new()
            {
                droplets = droplets,
                lifetime = 40,
                inertia = 0.1f,
                capacity = 4f,
                minSlope = 0.01f,
                erodeSpeed = 0.35f,
                depositSpeed = 0.2f,
                evaporate = 0.025f,
                gravity = 4f,
                radius = 2,
                maxChange = 3f,
            };
        }

        /// <summary>
        /// Erodes <paramref name="heights"/> in place. <paramref name="cellSize"/> is the distance between heightmap points
        /// (m); drops start only where <paramref name="rainOn"/> is true, and run on wherever the mask lets them.
        /// </summary>
        public static void Erode(float[,] heights, float[,] mask, bool[,] rainOn, float cellSize, Settings settings, int seed)
        {
            int res = heights.GetLength(0);
            if (res < 4 || settings.droplets <= 0) return;

            // slopes per cell, so constants hold at any grid spacing
            float toCells = 1f / Mathf.Max(1e-4f, cellSize);
            var h = new float[res * res];
            var m = new float[res * res];
            int candidates = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * res + x;
                h[i] = heights[z, x] * toCells;
                m[i] = Mathf.Clamp01(mask[z, x]);
                if (m[i] > 0f && rainOn[z, x]) candidates++;
            }
            if (candidates == 0) return;
            var spawn = new int[candidates];
            for (int i = 0, k = 0; i < m.Length; i++)
                if (m[i] > 0f && rainOn[i / res, i % res]) spawn[k++] = i;

            int r = Mathf.Max(1, settings.radius);
            var brushX = new System.Collections.Generic.List<int>();
            var brushZ = new System.Collections.Generic.List<int>();
            var brushW = new System.Collections.Generic.List<float>();
            float sum = 0f;
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > r) continue;
                float w = 1f - d / r;
                if (w <= 0f) continue;
                brushX.Add(dx);
                brushZ.Add(dz);
                brushW.Add(w);
                sum += w;
            }
            for (int i = 0; i < brushW.Count; i++) brushW[i] /= sum;

            // every drop's place first: System.Random is not for Burst
            var random = new System.Random(seed * 48611 + 7);
            var drops = new Vector2[settings.droplets];
            for (int n = 0; n < drops.Length; n++)
            {
                int from = spawn[random.Next(candidates)];
                float px = from % res + (float)random.NextDouble(), pz = from / res + (float)random.NextDouble();
                drops[n] = new Vector2(px, pz);
            }

            var rain = new Rain
            {
                settings = settings,
                res = res,
                maxChange = settings.maxChange * toCells,
                // off the main thread it takes many frames: longer than TempJob memory may live
                drops = new NativeArray<Vector2>(drops, Allocator.Persistent),
                h = new NativeArray<float>(h, Allocator.Persistent),
                m = new NativeArray<float>(m, Allocator.Persistent),
                start = new NativeArray<float>(h, Allocator.Persistent),
                bx = new NativeArray<int>(brushX.ToArray(), Allocator.Persistent),
                bz = new NativeArray<int>(brushZ.ToArray(), Allocator.Persistent),
                bw = new NativeArray<float>(brushW.ToArray(), Allocator.Persistent),
            };
            try
            {
                // a job can only be sent off from the main thread; run plainly it lays the same land, a little slower
                if (BuildClock.Quiet) rain.Execute();
                else rain.Run();
                rain.h.CopyTo(h);
            }
            finally
            {
                rain.drops.Dispose();
                rain.h.Dispose();
                rain.m.Dispose();
                rain.start.Dispose();
                rain.bx.Dispose();
                rain.bz.Dispose();
                rain.bw.Dispose();
            }

            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                heights[z, x] = h[z * res + x] * cellSize;
        }

        /// <summary>The drops one after another (each runs over ground the last one changed); strict, so every machine makes the same land.
        /// Sums inside an expression are in double and each kept value is a float, as Mono does it: written so, Burst and the unbursted
        /// job agree to the last bit (TerrainErosionTests), and the maps laid out before Burst kept their land.</summary>
        [BurstCompile(FloatPrecision.Standard, FloatMode.Strict, CompileSynchronously = true)]
        struct Rain : IJob
        {
            public Settings settings;
            public int res;
            public float maxChange;
            [ReadOnly] public NativeArray<Vector2> drops;
            [ReadOnly] public NativeArray<float> m, start, bw;
            [ReadOnly] public NativeArray<int> bx, bz;
            public NativeArray<float> h;

            public void Execute()
            {
                for (int n = 0; n < drops.Length; n++) Fall(drops[n].x, drops[n].y);
            }

            void Fall(float px, float pz)
            {
                float dirX = 0f, dirZ = 0f, speed = 1f, water = 1f, sediment = 0f;

                for (int step = 0; step < settings.lifetime; step++)
                {
                    int cx = (int)px, cz = (int)pz;
                    if (cx < 0 || cz < 0 || cx >= res - 1 || cz >= res - 1) break;
                    float ox = px - cx, oz = pz - cz;
                    float height = Sample(cx, cz, ox, oz, out float gx, out float gz);

                    dirX = (float)((double)dirX * settings.inertia - (double)gx * (1.0 - settings.inertia));
                    dirZ = (float)((double)dirZ * settings.inertia - (double)gz * (1.0 - settings.inertia));
                    float len = (float)System.Math.Sqrt((float)((double)dirX * dirX + (double)dirZ * dirZ));
                    if (len < 1e-6f) break;
                    dirX /= len;
                    dirZ /= len;
                    px += dirX;
                    pz += dirZ;
                    if (px < 0f || pz < 0f || px >= res - 1 || pz >= res - 1) break;

                    float newHeight = Sample((int)px, (int)pz, px - (int)px, pz - (int)pz, out _, out _);
                    float deltaH = newHeight - height;
                    float capacity = (float)((double)Mathf.Max(-deltaH, settings.minSlope) * speed * water * settings.capacity);

                    if (sediment > capacity || deltaH > 0f)
                    {
                        // uphill fills the dip it left; slowing drops surplus
                        float amount = deltaH > 0f ? Mathf.Min(deltaH, sediment) : (float)(((double)sediment - capacity) * settings.depositSpeed);
                        sediment -= Deposit(cx, cz, ox, oz, amount);
                    }
                    else
                    {
                        // never dig deeper than the drop fell
                        float amount = Mathf.Min((float)(((double)capacity - sediment) * settings.erodeSpeed), -deltaH);
                        sediment += Wear(cx, cz, amount);
                    }

                    speed = (float)System.Math.Sqrt(Mathf.Max(0f, (float)((double)speed * speed - (double)deltaH * settings.gravity)));
                    water = (float)(water * (1.0 - settings.evaporate));
                }
            }

            float Sample(int cx, int cz, float ox, float oz, out float gx, out float gz)
            {
                int i = cz * res + cx;
                float nw = h[i], ne = h[i + 1], sw = h[i + res], se = h[i + res + 1];
                gx = (float)(((double)ne - nw) * (1.0 - oz) + ((double)se - sw) * oz);
                gz = (float)(((double)sw - nw) * (1.0 - ox) + ((double)se - ne) * ox);
                return (float)(nw * (1.0 - ox) * (1.0 - oz) + (double)ne * ox * (1.0 - oz) + sw * (1.0 - ox) * oz + (double)se * ox * oz);
            }

            float Deposit(int cx, int cz, float ox, float oz, float amount)
            {
                if (amount <= 0f) return 0f;
                int i = cz * res + cx;
                double laid = 0.0;
                laid += Lay(i, (float)(amount * (1.0 - ox) * (1.0 - oz)));
                laid += Lay(i + 1, (float)((double)amount * ox * (1.0 - oz)));
                laid += Lay(i + res, (float)(amount * (1.0 - ox) * oz));
                laid += Lay(i + res + 1, (float)((double)amount * ox * oz));
                return (float)laid;
            }

            float Lay(int k, float a)
            {
                a *= m[k];
                a = Mathf.Min(a, (float)((double)start[k] + maxChange - h[k]));
                if (a <= 0f) return 0f;
                h[k] += a;
                return a;
            }

            float Wear(int cx, int cz, float amount)
            {
                if (amount <= 0f) return 0f;
                float taken = 0f;
                for (int b = 0; b < bw.Length; b++)
                {
                    int x = cx + bx[b], z = cz + bz[b];
                    if (x < 0 || z < 0 || x >= res || z >= res) continue;
                    int k = z * res + x;
                    float a = (float)((double)amount * bw[b] * m[k]);
                    a = Mathf.Min(a, (float)(h[k] - ((double)start[k] - maxChange)));
                    if (a <= 0f) continue;
                    h[k] -= a;
                    taken += a;
                }
                return taken;
            }
        }
    }
}
