using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Hydraulic erosion by droplets (after Hans Theobald Beyer's "Implementation of a method for hydraulic erosion", 2015):
    /// each drop of rain runs downhill over the heightmap with a little inertia, picks up soil while it speeds up on a slope
    /// and has room for more, drops it where it slows down or the ground rises. Thousands of them cut branching rills and
    /// gullies down a bank and spread small fans of soil at its foot, the way rain shapes a real cutting.
    /// <para>
    /// Pure data on a [z, x] heightmap in metres, deterministic for a seed. A mask (0..1 per point) says how much each point
    /// may change: 0 leaves it exactly as it is (the road, its bands, the platform behind the barrier).
    /// </para>
    /// </summary>
    public static class TerrainErosion
    {
        public struct Settings
        {
            /// <summary>Drops of rain, each starting at a random point where the mask lets the land change.</summary>
            public int droplets;
            /// <summary>Steps a drop runs before it is gone.</summary>
            public int lifetime;
            /// <summary>How much a drop keeps going its own way rather than straight downhill (0..1).</summary>
            public float inertia;
            /// <summary>Soil a drop can carry per unit of speed, water and slope.</summary>
            public float capacity;
            /// <summary>Slope a drop always counts as at least, so it keeps some capacity on the flat.</summary>
            public float minSlope;
            /// <summary>Share of its spare capacity a drop takes from the ground in a step, and of its surplus it drops.</summary>
            public float erodeSpeed, depositSpeed;
            /// <summary>Water lost per step (0..1).</summary>
            public float evaporate;
            public float gravity;
            /// <summary>Radius of ground a drop wears at once (cells).</summary>
            public int radius;
            /// <summary>The most any point may be lowered or raised in all (m), so no gully becomes a canyon beside the track.</summary>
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

            // The simulation runs on slopes per cell (rise over run), so its constants mean the same at any grid spacing.
            float toCells = 1f / Mathf.Max(1e-4f, cellSize);
            var h = new float[res * res];
            var m = new float[res * res];
            var start = new float[res * res];
            int candidates = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                int i = z * res + x;
                h[i] = start[i] = heights[z, x] * toCells;
                m[i] = Mathf.Clamp01(mask[z, x]);
                if (m[i] > 0f && rainOn[z, x]) candidates++;
            }
            if (candidates == 0) return;
            var spawn = new int[candidates];
            for (int i = 0, k = 0; i < m.Length; i++)
                if (m[i] > 0f && rainOn[i / res, i % res]) spawn[k++] = i;

            // The wear brush: every cell within the radius, weighted by how close it is.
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

            float maxChange = settings.maxChange * toCells;
            var random = new System.Random(seed * 48611 + 7);
            for (int n = 0; n < settings.droplets; n++)
            {
                int from = spawn[random.Next(candidates)];
                float px = from % res + (float)random.NextDouble(), pz = from / res + (float)random.NextDouble();
                float dirX = 0f, dirZ = 0f, speed = 1f, water = 1f, sediment = 0f;

                for (int step = 0; step < settings.lifetime; step++)
                {
                    int cx = (int)px, cz = (int)pz;
                    if (cx < 0 || cz < 0 || cx >= res - 1 || cz >= res - 1) break;
                    float ox = px - cx, oz = pz - cz;
                    float height = Sample(h, res, cx, cz, ox, oz, out float gx, out float gz);

                    dirX = dirX * settings.inertia - gx * (1f - settings.inertia);
                    dirZ = dirZ * settings.inertia - gz * (1f - settings.inertia);
                    float len = Mathf.Sqrt(dirX * dirX + dirZ * dirZ);
                    if (len < 1e-6f) break; // on the flat, nowhere to go
                    dirX /= len;
                    dirZ /= len;
                    px += dirX;
                    pz += dirZ;
                    if (px < 0f || pz < 0f || px >= res - 1 || pz >= res - 1) break;

                    float newHeight = Sample(h, res, (int)px, (int)pz, px - (int)px, pz - (int)pz, out _, out _);
                    float deltaH = newHeight - height;
                    float capacity = Mathf.Max(-deltaH, settings.minSlope) * speed * water * settings.capacity;

                    if (sediment > capacity || deltaH > 0f)
                    {
                        // Uphill: fill the dip it came out of (no more than it has); slowing down: drop some of the surplus.
                        float amount = deltaH > 0f ? Mathf.Min(deltaH, sediment) : (sediment - capacity) * settings.depositSpeed;
                        sediment -= Deposit(h, m, start, res, cx, cz, ox, oz, amount, maxChange);
                    }
                    else
                    {
                        // Never digs deeper than the drop just fell: no pits.
                        float amount = Mathf.Min((capacity - sediment) * settings.erodeSpeed, -deltaH);
                        sediment += Wear(h, m, start, res, cx, cz, amount, brushX, brushZ, brushW, maxChange);
                    }

                    speed = Mathf.Sqrt(Mathf.Max(0f, speed * speed - deltaH * settings.gravity));
                    water *= 1f - settings.evaporate;
                }
            }

            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                heights[z, x] = h[z * res + x] * cellSize;
        }

        /// <summary>Height and gradient at a point inside cell (cx, cz), bilinear between its four corners.</summary>
        static float Sample(float[] h, int res, int cx, int cz, float ox, float oz, out float gx, out float gz)
        {
            int i = cz * res + cx;
            float nw = h[i], ne = h[i + 1], sw = h[i + res], se = h[i + res + 1];
            gx = (ne - nw) * (1f - oz) + (se - sw) * oz;
            gz = (sw - nw) * (1f - ox) + (se - ne) * ox;
            return nw * (1f - ox) * (1f - oz) + ne * ox * (1f - oz) + sw * (1f - ox) * oz + se * ox * oz;
        }

        /// <summary>Soil laid on the cell's four corners by how near the drop is to each; returns what was actually laid.</summary>
        static float Deposit(float[] h, float[] m, float[] start, int res, int cx, int cz, float ox, float oz, float amount, float maxChange)
        {
            if (amount <= 0f) return 0f;
            int i = cz * res + cx;
            float laid = 0f;
            laid += Add(i, amount * (1f - ox) * (1f - oz));
            laid += Add(i + 1, amount * ox * (1f - oz));
            laid += Add(i + res, amount * (1f - ox) * oz);
            laid += Add(i + res + 1, amount * ox * oz);
            return laid;

            float Add(int k, float a)
            {
                a *= m[k];
                a = Mathf.Min(a, start[k] + maxChange - h[k]);
                if (a <= 0f) return 0f;
                h[k] += a;
                return a;
            }
        }

        /// <summary>Soil taken from the brush around the cell; returns what was actually taken.</summary>
        static float Wear(float[] h, float[] m, float[] start, int res, int cx, int cz, float amount,
            System.Collections.Generic.List<int> bx, System.Collections.Generic.List<int> bz, System.Collections.Generic.List<float> bw,
            float maxChange)
        {
            if (amount <= 0f) return 0f;
            float taken = 0f;
            for (int b = 0; b < bw.Count; b++)
            {
                int x = cx + bx[b], z = cz + bz[b];
                if (x < 0 || z < 0 || x >= res || z >= res) continue;
                int k = z * res + x;
                float a = amount * bw[b] * m[k];
                a = Mathf.Min(a, h[k] - (start[k] - maxChange));
                if (a <= 0f) continue;
                h[k] -= a;
                taken += a;
            }
            return taken;
        }
    }
}
