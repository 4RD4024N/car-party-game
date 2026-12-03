using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Shapes the land around a track (pure data: heights and paint weights, in metres; <see cref="Apply"/> writes them to a
    /// Unity <see cref="TerrainData"/>):
    /// <list type="bullet">
    /// <item>under the road and its bands: just below their surface, so it never shows through;</item>
    /// <item>past the barrier: level with its foot for a short platform, then blending over <c>blend</c> metres into
    /// fractal hills, never steeper than <c>maxSlope</c> from the track (cut into a hillside, built up over a dip);</item>
    /// <item>far from the track: the hills alone.</item>
    /// </list>
    /// Paint: rock where it is steep, dirt in a strip past the barriers, grass everywhere else.
    /// </summary>
    public class TrackTerrainBuilder
    {
        public readonly TrackDistanceField field;
        public readonly float[,] heights;  // [z, x], metres (local y)
        public readonly float minHeight, maxHeight;
        readonly TrackTerrainSettings settings;
        readonly float meanTrackY;
        readonly float noiseOffsetX, noiseOffsetZ;

        public int Resolution => field.resolution;

        public TrackTerrainBuilder(TrackLine line, CrossSection[] sections, TrackTerrainSettings settings)
        {
            this.settings = settings;
            var samples = line.samples;
            var random = new System.Random(settings.seed);
            noiseOffsetX = (float)random.NextDouble() * 10000f;
            noiseOffsetZ = (float)random.NextDouble() * 10000f;

            // The area: the barriers' extent plus the margin, square heightmap over a rectangle.
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            float sumY = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                foreach (bool right in new[] { false, true })
                {
                    var p = samples[i].PointAt(right ? TrackDistanceField.Outer(samples[i], sections[i], true)
                        : -TrackDistanceField.Outer(samples[i], sections[i], false));
                    min = Vector2.Min(min, new Vector2(p.x, p.z));
                    max = Vector2.Max(max, new Vector2(p.x, p.z));
                }
                sumY += samples[i].position.y;
            }
            meanTrackY = sumY / Mathf.Max(1, samples.Length);
            min -= Vector2.one * settings.margin;
            max += Vector2.one * settings.margin;

            int res = (int)settings.resolution;
            float reach = settings.platform + settings.blend;
            field = TrackDistanceField.Build(line, sections, res, min, max - min, reach);

            hills = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                hills[z, x] = Hills(field.PointOf(x, z));
            heights = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                heights[z, x] = HeightAt(x, z);
            SmoothBanks();

            minHeight = float.MaxValue;
            maxHeight = float.MinValue;
            foreach (float h in heights)
            {
                minHeight = Mathf.Min(minHeight, h);
                maxHeight = Mathf.Max(maxHeight, h);
            }
        }

        /// <summary>Passes of the smoothing over the land past the platform (each a 1-2-1 blur across, then along).</summary>
        static int BankSmoothing = 1;

        /// <summary>Drops of rain per heightmap point of bank, at full erosion.</summary>
        const float DropletsPerCell = 1.2f;

        /// <summary>
        /// Shapes the banks beside the track like real ground. The creases where a cut or fill bank meets the platform below
        /// and the hills above are sharp (the bank is clamped to <c>maxSlope</c>), and a sharp line running across the
        /// heightmap's grid at an angle comes out as a row of teeth down the whole bank: a light smoothing takes the teeth
        /// off, then rain (<see cref="TerrainErosion"/>) cuts rills and gullies down the banks and leaves fans of soil at
        /// their feet. The road, its bands and the platform are left exactly as they are: both fade in over the few metres
        /// past the platform, and no bank ends up steeper than the limit beside it.
        /// </summary>
        void SmoothBanks()
        {
            int res = field.resolution;
            var weight = new float[res, res];
            var rainOn = new bool[res, res];
            int bankCells = 0;
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                ref var cell = ref field.At(x, z);
                if (cell.segment < 0)
                {
                    weight[z, x] = 1f; // the hills: rain runs on into them, but none is started out there
                    continue;
                }
                float past = cell.beyond - settings.platform;
                weight[z, x] = Mathf.SmoothStep(0f, 1f, (past - 1f) / 3f);
                rainOn[z, x] = weight[z, x] > 0f;
                if (rainOn[z, x]) bankCells++;
            }
            if (bankCells == 0) return;

            var blurred = new float[res, res];
            for (int pass = 0; pass < BankSmoothing; pass++)
            {
                for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    int l = Mathf.Max(0, x - 1), r = Mathf.Min(res - 1, x + 1);
                    blurred[z, x] = (heights[z, l] + 2f * heights[z, x] + heights[z, r]) * 0.25f;
                }
                for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float w = weight[z, x];
                    if (w <= 0f || field.At(x, z).segment < 0) continue;
                    int d = Mathf.Max(0, z - 1), u = Mathf.Min(res - 1, z + 1);
                    float smooth = (blurred[d, x] + 2f * blurred[z, x] + blurred[u, x]) * 0.25f;
                    heights[z, x] = Mathf.Lerp(heights[z, x], smooth, w);
                }
            }

            if (settings.erosion > 0f)
            {
                float cellSize = field.size.x / (res - 1);
                int droplets = Mathf.RoundToInt(bankCells * DropletsPerCell * settings.erosion);
                TerrainErosion.Erode(heights, weight, rainOn, cellSize, TerrainErosion.Settings.Default(droplets), settings.seed);
            }

            // Neither the smoothing nor the rain may make the bank near its foot steeper than the limit. Between two parts of
            // the track the limits are blended as the banks are, so the land is clamped alike either side of the line halfway.
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
            {
                ref var cell = ref field.At(x, z);
                if (cell.segment < 0 || cell.beyond <= settings.platform) continue;
                float limit = settings.maxSlope * (cell.beyond - settings.platform);
                float lo = cell.surfaceY - limit, hi = cell.surfaceY + limit;
                float share = PartShare(cell);
                if (share > 0f)
                {
                    float limit2 = settings.maxSlope * Mathf.Max(0f, cell.beyond2 - settings.platform);
                    lo = Mathf.Lerp(lo, cell.surfaceY2 - limit2, share);
                    hi = Mathf.Lerp(hi, cell.surfaceY2 + limit2, share);
                }
                heights[z, x] = Mathf.Clamp(heights[z, x], Mathf.Min(lo, hi), Mathf.Max(lo, hi));
            }
        }

        public Vector2 Origin => field.origin;
        public Vector2 Size => field.size;

        /// <summary>The hills at every heightmap point (smooth at this spacing: their finest octave is tens of metres across).</summary>
        readonly float[,] hills;

        /// <summary>Samples across a heightmap cell, each way, for the land past the barriers.</summary>
        static int Supersampling = 3;

        /// <summary>
        /// Between two parts of the track (the legs of a hairpin), over this much difference in their distances the land
        /// goes from one's bank to an even blend of both at the line halfway (m).
        /// </summary>
        public const float PartBlend = 16f;

        /// <summary>How much of the other part's bank the land here takes (0 near this part, ½ halfway between the two).</summary>
        public static float PartShare(in TrackDistanceField.Cell cell) =>
            cell.segment2 < 0 ? 0f : 0.5f * (1f - Mathf.SmoothStep(0f, 1f, (cell.beyond2 - cell.beyond) / PartBlend));

        float HeightAt(int x, int z)
        {
            ref var cell = ref field.At(x, z);
            if (cell.segment < 0) return hills[z, x];
            if (cell.beyond <= 0f) return cell.surfaceY - UnderTrack(cell);
            float own = OwnBankHeight(x, z, ref cell);
            if (cell.segment2 < 0) return own;
            // Halfway between two parts of the track the nearest one changes, and with it the bank: a step the height of the
            // difference between the two roads, a wall of teeth across the grid. Near that line, both banks blended.
            float share = PartShare(cell);
            if (share <= 0f) return own;
            return Mathf.Lerp(own, BankHeight(cell.beyond2, cell.surfaceY2, hills[z, x]), share);
        }

        float OwnBankHeight(int x, int z, ref TrackDistanceField.Cell cell)
        {

            // Past the barrier the land is a bank clamped to the slope limit, with a crease at its foot and its top. Taken at
            // the grid point alone, a crease running across the grid at an angle comes out as teeth; so the height here is the
            // average of the land at a few points spread over the cell (the distance to the track, the surface height and the
            // hills found between the grid points around each), as an anti-aliased line is drawn.
            int n = Mathf.Max(1, Supersampling);
            if (n == 1) return BankHeight(cell.beyond, cell.surfaceY, hills[z, x]);
            int res = field.resolution;
            float sum = 0f;
            for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                float fx = x + ((i + 0.5f) / n - 0.5f), fz = z + ((j + 0.5f) / n - 0.5f);
                int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, res - 2), z0 = Mathf.Clamp((int)Mathf.Floor(fz), 0, res - 2);
                float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
                float beyond = 0f, surfaceY = 0f, hill = 0f, weight = 0f;
                for (int c = 0; c < 4; c++)
                {
                    int cx = x0 + (c & 1), cz = z0 + (c >> 1);
                    float w = ((c & 1) == 1 ? tx : 1f - tx) * ((c >> 1) == 1 ? tz : 1f - tz);
                    if (w <= 0f) continue;
                    ref var near = ref field.At(cx, cz);
                    // A point out of the track's reach has no distance of its own: the edge of the reach, at this one's height.
                    bool known = near.segment >= 0;
                    beyond += w * (known ? near.beyond : settings.platform + settings.blend);
                    surfaceY += w * (known ? near.surfaceY : cell.surfaceY);
                    hill += w * hills[cz, cx];
                    weight += w;
                }
                if (weight <= 0f) return BankHeight(cell.beyond, cell.surfaceY, hills[z, x]);
                sum += BankHeight(Mathf.Max(beyond / weight, 1e-3f), surfaceY / weight, hill / weight);
            }
            return sum / (n * n);
        }

        /// <summary>The land this far past the barrier: the level strip, then the bank into the hills, never steeper than the limit.</summary>
        float BankHeight(float beyond, float surfaceY, float hill)
        {
            float past = beyond - settings.platform;
            if (past <= 0f) return surfaceY - GroundBelowSurface; // the level strip behind the barrier
            float w = Mathf.SmoothStep(0f, 1f, past / settings.blend);
            float h = Mathf.Lerp(surfaceY, hill, w);
            float limit = settings.maxSlope * past; // the bank from the track's edge
            return Mathf.Clamp(h, surfaceY - limit, surfaceY + limit);
        }

        /// <summary>Where the land is the visible ground beside the track: a hair under the band surface.</summary>
        public const float GroundBelowSurface = 0.02f;

        /// <summary>Near the road's edge and under kerbs: a few centimetres down, so no trough shows beside them.</summary>
        const float EdgeSink = 0.06f;

        /// <summary>True when the land is what shows at this cell inside the barriers (the verge, the barrier gap).</summary>
        public bool IsVisibleGround(TrackDistanceField.Cell cell) =>
            cell.segment >= 0 && (cell.beyond > 0f || (settings.terrainVerges && (cell.band == BandType.Grass || cell.band == BandType.None)));

        /// <summary>
        /// How far under the track's surface the land sits inside the barriers. The road, kerbs and run-off are meshes, so the
        /// land hides under them: deep under the middle of the road (never showing through), shallow towards its edges and
        /// under kerbs (a terrain cell spans about a metre and a half, so a deep sink next to the visible verge would show as
        /// a trough). Gravel sits lower than the road, so the land does too. The verge and the barrier gap are the land.
        /// </summary>
        float UnderTrack(TrackDistanceField.Cell cell)
        {
            if (IsVisibleGround(cell)) return GroundBelowSurface;
            switch (cell.band)
            {
                case BandType.Asphalt:
                case BandType.EdgeLine:
                    return Mathf.Lerp(EdgeSink, settings.sinkUnderTrack, Mathf.SmoothStep(0f, 1f, -cell.pastRoad / 2f));
                case BandType.Gravel:
                case BandType.Runoff:
                    return EdgeSink + 0.1f; // under the gravel's dip
                default:
                    return EdgeSink; // kerbs, and the verge when the road mesh draws it
            }
        }

        /// <summary>Fractal value noise around the track's average height (deterministic for a seed).</summary>
        public float Hills(Vector2 p)
        {
            float ox = noiseOffsetX, oz = noiseOffsetZ;
            float amplitude = 1f, frequency = 1f / Mathf.Max(1f, settings.scale), sum = 0f, norm = 0f;
            for (int o = 0; o < settings.octaves; o++)
            {
                sum += amplitude * (Mathf.PerlinNoise(p.x * frequency + ox, p.y * frequency + oz) * 2f - 1f);
                norm += amplitude;
                amplitude *= settings.persistence;
                frequency *= settings.lacunarity;
            }
            return meanTrackY + settings.heightOffset + settings.amplitude * sum / Mathf.Max(1e-5f, norm);
        }

        /// <summary>Paint weights [z, x, layer] for grass, dirt, rock at the alphamap's resolution.</summary>
        public float[,,] Paint(int alphaResolution)
        {
            var weights = new float[alphaResolution, alphaResolution, 3];
            int res = field.resolution;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            for (int z = 0; z < alphaResolution; z++)
            for (int x = 0; x < alphaResolution; x++)
            {
                // The heightmap cell under this paint texel.
                int hx = Mathf.Clamp(Mathf.RoundToInt((float)x / (alphaResolution - 1) * (res - 1)), 1, res - 2);
                int hz = Mathf.Clamp(Mathf.RoundToInt((float)z / (alphaResolution - 1) * (res - 1)), 1, res - 2);
                float rock = RockFromSteepness(Steepness(hx, hz));

                ref var cell = ref field.At(hx, hz);
                // Worn ground either side of the barrier line, fading out; grass everywhere else the land shows.
                float dirt = cell.segment >= 0 && settings.dirtAroundBarrier > 0f
                    ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(cell.beyond) / settings.dirtAroundBarrier)
                    : 0f;
                dirt *= 1f - rock;
                float grass = Mathf.Max(0f, 1f - rock - dirt);
                weights[z, x, 0] = grass;
                weights[z, x, 1] = dirt;
                weights[z, x, 2] = rock;
            }
            return weights;
        }

        /// <summary>The ground's rise per metre at a heightmap point (central differences).</summary>
        float Steepness(int hx, int hz)
        {
            int res = field.resolution;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            hx = Mathf.Clamp(hx, 1, res - 2);
            hz = Mathf.Clamp(hz, 1, res - 2);
            float gx = (heights[hz, hx + 1] - heights[hz, hx - 1]) / (2f * cellX);
            float gz = (heights[hz + 1, hx] - heights[hz - 1, hx]) / (2f * cellZ);
            return Mathf.Sqrt(gx * gx + gz * gz);
        }

        /// <summary>How much rock the paint shows for ground this steep (0..1): from 80% of the rock slope's rise, full at 120%.</summary>
        float RockFromSteepness(float steep)
        {
            float rockTan = Mathf.Tan(settings.rockSlope * Mathf.Deg2Rad);
            return Mathf.SmoothStep(0f, 1f, (steep - rockTan * 0.8f) / (rockTan * 0.4f));
        }

        /// <summary>
        /// The most rock the paint shows at a local x/z or within <paramref name="radius"/> of it (0..1): what a tree there
        /// would stand on or next to.
        /// </summary>
        public float RockAt(float x, float z, float radius = 0f)
        {
            int res = field.resolution;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            float most = 0f;
            for (int i = 0; i < 5; i++)
            {
                float px = x + (i == 1 ? radius : i == 2 ? -radius : 0f);
                float pz = z + (i == 3 ? radius : i == 4 ? -radius : 0f);
                int hx = Mathf.RoundToInt((px - field.origin.x) / cellX);
                int hz = Mathf.RoundToInt((pz - field.origin.y) / cellZ);
                most = Mathf.Max(most, RockFromSteepness(Steepness(hx, hz)));
                if (radius <= 0f) break;
            }
            return most;
        }

        /// <summary>The ground's slope at a local x/z (degrees), from the heightmap around it.</summary>
        public float SlopeAt(float x, float z)
        {
            int res = field.resolution;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            int hx = Mathf.Clamp(Mathf.RoundToInt((x - field.origin.x) / cellX), 1, res - 2);
            int hz = Mathf.Clamp(Mathf.RoundToInt((z - field.origin.y) / cellZ), 1, res - 2);
            float gx = (heights[hz, hx + 1] - heights[hz, hx - 1]) / (2f * cellX);
            float gz = (heights[hz + 1, hx] - heights[hz - 1, hx]) / (2f * cellZ);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        /// <summary>The ground height at a local x/z (bilinear between heightmap points).</summary>
        public float GroundAt(float x, float z)
        {
            int res = field.resolution;
            float fx = Mathf.Clamp((x - field.origin.x) / field.size.x * (res - 1), 0f, res - 1.001f);
            float fz = Mathf.Clamp((z - field.origin.y) / field.size.y * (res - 1), 0f, res - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            float a = Mathf.Lerp(heights[iz, ix], heights[iz, ix + 1], tx);
            float b = Mathf.Lerp(heights[iz + 1, ix], heights[iz + 1, ix + 1], tx);
            return Mathf.Lerp(a, b, tz);
        }

        /// <summary>
        /// Writes the land into <paramref name="data"/>: size, heights (normalised to its height range, which starts at
        /// <see cref="minHeight"/> less a little) and, with three layers, the paint.
        /// </summary>
        public void Apply(TerrainData data, TerrainLayer[] layers)
        {
            int res = field.resolution;
            float bottom = minHeight - 1f;
            float range = Mathf.Max(1f, maxHeight - bottom + 1f);
            appliedBottom = bottom;
            appliedRange = range;
            data.heightmapResolution = res;
            data.size = new Vector3(field.size.x, range, field.size.y);
            var normalised = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++)
                normalised[z, x] = (heights[z, x] - bottom) / range;
            data.SetHeights(0, 0, normalised);

            if (layers != null && layers.Length >= 3 && layers[0] && layers[1] && layers[2])
            {
                data.terrainLayers = new[] { layers[0], layers[1], layers[2] };
                int alpha = Mathf.Clamp(Mathf.NextPowerOfTwo(res - 1), 64, 1024);
                data.alphamapResolution = alpha;
                data.SetAlphamaps(0, 0, Paint(data.alphamapResolution));
            }
        }

        float appliedBottom, appliedRange = 1f;

        /// <summary>
        /// The biome's growth into <paramref name="data"/> (after <see cref="Apply"/>): every scattered thing as a terrain tree
        /// (drawn instanced, with the prefab's LODs and billboards far away), and grass as a detail layer on the grass paint,
        /// clear of the dirt strip, in patches.
        /// </summary>
        public void ApplyVegetation(TerrainData data, TrackBiome biome, IReadOnlyList<ScatterInstance> scatter, Occupancy keepClear = null)
        {
            var prototypes = new List<TreePrototype>();
            var prototypeOf = new Dictionary<int, int>();
            if (biome != null)
                for (int r = 0; r < biome.scatter.Count; r++)
                    if (biome.scatter[r]?.prefab)
                    {
                        prototypeOf[r] = prototypes.Count;
                        prototypes.Add(new TreePrototype { prefab = biome.scatter[r].prefab });
                    }
            data.treePrototypes = prototypes.ToArray();
            var instances = new List<TreeInstance>(scatter?.Count ?? 0);
            if (scatter != null)
                foreach (var s in scatter)
                {
                    if (!prototypeOf.TryGetValue(s.rule, out int prototype)) continue;
                    instances.Add(new TreeInstance
                    {
                        prototypeIndex = prototype,
                        position = new Vector3((s.position.x - field.origin.x) / field.size.x, (s.position.y - appliedBottom) / appliedRange,
                            (s.position.z - field.origin.y) / field.size.y),
                        widthScale = s.scale,
                        heightScale = s.heightScale > 0f ? s.heightScale : s.scale,
                        rotation = s.yaw,
                        color = Color.white,
                        lightmapColor = Color.white,
                    });
                }
            data.SetTreeInstances(instances.ToArray(), false);

            // Grass.
            if (biome == null || !biome.grassTexture || biome.grassDensity <= 0)
            {
                data.detailPrototypes = System.Array.Empty<DetailPrototype>();
                return;
            }
            int detailRes = field.resolution - 1;
            data.SetDetailResolution(detailRes, 32);
            // The layer holds blades per cell (the default coverage mode reads 0..255 as a share instead, which would make
            // these small counts a few per cent of grass).
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            // Two grasses: short, mown along the track; long and rough further out.
            data.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototypeTexture = biome.grassTexture,
                    renderMode = DetailRenderMode.GrassBillboard,
                    healthyColor = biome.grassHealthy,
                    dryColor = biome.grassDry,
                    minWidth = 0.4f, maxWidth = 0.8f,
                    minHeight = 0.12f, maxHeight = 0.28f,
                    noiseSpread = 0.4f,
                },
                new DetailPrototype
                {
                    prototypeTexture = biome.grassTexture,
                    renderMode = DetailRenderMode.GrassBillboard,
                    healthyColor = biome.grassHealthy,
                    dryColor = biome.grassDry,
                    minWidth = 0.5f, maxWidth = 1.1f,
                    minHeight = 0.35f, maxHeight = 0.8f,
                    noiseSpread = 0.4f,
                },
            };
            var random = new System.Random(settings.seed * 17 + 3);
            float px = (float)random.NextDouble() * 5000f, pz = (float)random.NextDouble() * 5000f;
            var mown = new int[detailRes, detailRes];
            var rough = new int[detailRes, detailRes];
            float rockTan = Mathf.Tan(settings.rockSlope * Mathf.Deg2Rad * 0.8f);
            const float MownOut = 6f, RoughIn = 3f; // metres past the barrier: mown until 6, rough from 3 (they overlap)
            for (int z = 0; z < detailRes; z++)
            for (int x = 0; x < detailRes; x++)
            {
                ref var cell = ref field.At(x, z);
                // Blades are scattered over the whole detail cell (between four heightmap points), so every corner of it
                // must be bare ground: one corner on a kerb or the road would put grass on them.
                if (!GrassCanGrow(x, z) || !GrassCanGrow(x + 1, z) || !GrassCanGrow(x, z + 1) || !GrassCanGrow(x + 1, z + 1)) continue;
                var p = field.PointOf(x, z);
                if (Mathf.Tan(SlopeAt(p.x, p.y) * Mathf.Deg2Rad) > rockTan) continue;
                if (keepClear != null && !keepClear.Free(p, 0.5f)) continue; // not under a grandstand or a booth
                float n = Mathf.PerlinNoise(p.x / 60f + px, p.y / 60f + pz);
                float beyond = cell.segment >= 0 ? cell.beyond : float.MaxValue;
                // Mown grass is everywhere near the track (no patches: it is kept); rough grass grows in patches further out.
                if (beyond < MownOut) mown[z, x] = Mathf.Max(1, Mathf.RoundToInt(biome.grassDensity * 0.7f));
                if (beyond > RoughIn && n >= biome.grassPatchiness)
                    rough[z, x] = Mathf.RoundToInt(biome.grassDensity * Mathf.InverseLerp(biome.grassPatchiness, 1f, n) + 1f);
            }
            data.SetDetailLayer(0, 0, 0, mown);
            data.SetDetailLayer(0, 0, 1, rough);
        }

        // Ground that shows (not under the road, kerbs or run-off) and is not the worn strip at the barrier's foot.
        bool GrassCanGrow(int x, int z)
        {
            if (x >= field.resolution || z >= field.resolution) return true;
            var cell = field.At(x, z);
            if (cell.segment < 0) return true;
            return IsVisibleGround(cell) && Mathf.Abs(cell.beyond) >= settings.dirtAroundBarrier * 0.6f;
        }

        /// <summary>Where the terrain object stands (local): the area's corner, at the bottom of its height range.</summary>
        public Vector3 TerrainOrigin => new(field.origin.x, minHeight - 1f, field.origin.y);
    }
}
