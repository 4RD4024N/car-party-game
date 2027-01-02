using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>Land heights and paint weights around a track as plain data; <see cref="Apply"/> writes them to a TerrainData.</summary>
    public class TrackTerrainBuilder
    {
        public readonly TrackDistanceField field;
        public readonly float[,] heights;  // [z, x] local y
        public float minHeight { get; private set; }
        public float maxHeight { get; private set; }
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
            using (BuildClock.Step("Distance field")) field = TrackDistanceField.Build(line, sections, res, min, max - min, reach);

            hills = new float[res, res];
            using (BuildClock.Step("Hills"))
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++) hills[z, x] = Hills(field.PointOf(x, z));
                });
            heights = new float[res, res];
            using (BuildClock.Step("Banks"))
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++) heights[z, x] = HeightAt(x, z);
                });
            using (BuildClock.Step("Smoothing and rain")) SmoothBanks();
            using (BuildClock.Step("Flat zones")) ApplyFlatZones();
            Shape(settings.shaper);
        }

        /// <summary>A last hand on the heights (<see cref="ITerrainShaper"/>; null: none), and how low and high the land then goes.</summary>
        public void Shape(ITerrainShaper shaper)
        {
            using (BuildClock.Step("Land shaper")) shaper?.Shape(field, heights, Hills);
            if (shaper is { KeepsPads: true }) ApplyFlatZones();

            minHeight = float.MaxValue;
            maxHeight = float.MinValue;
            foreach (float h in heights)
            {
                minHeight = Mathf.Min(minHeight, h);
                maxHeight = Mathf.Max(maxHeight, h);
            }
        }

        static int BankSmoothing = 1;

        const float DropletsPerCell = 1.2f;

        // clamped bank creases alias into teeth on the grid: blur, then erode
        // gullies; road, bands and platform stay untouched
        void SmoothBanks()
        {
            int res = field.resolution;
            var weight = new float[res, res];
            var rainOn = new bool[res, res];
            int bankCells = 0;
            Rows.Each(res, z =>
            {
                int found = 0;
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (cell.segment < 0)
                    {
                        weight[z, x] = 1f; // rain runs on into the hills but none starts there
                        continue;
                    }
                    float past = cell.beyond - settings.platform;
                    weight[z, x] = Mathf.SmoothStep(0f, 1f, (past - 1f) / 3f);
                    rainOn[z, x] = weight[z, x] > 0f;
                    if (rainOn[z, x]) found++;
                }
                System.Threading.Interlocked.Add(ref bankCells, found);
            });
            if (bankCells == 0) return;

            var blurred = new float[res, res];
            for (int pass = 0; pass < BankSmoothing; pass++)
            {
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++)
                    {
                        int l = Mathf.Max(0, x - 1), r = Mathf.Min(res - 1, x + 1);
                        blurred[z, x] = (heights[z, l] + 2f * heights[z, x] + heights[z, r]) * 0.25f;
                    }
                });
                Rows.Each(res, z =>
                {
                    int d = Mathf.Max(0, z - 1), u = Mathf.Min(res - 1, z + 1);
                    for (int x = 0; x < res; x++)
                    {
                        float w = weight[z, x];
                        if (w <= 0f || field.At(x, z).segment < 0) continue;
                        float smooth = (blurred[d, x] + 2f * blurred[z, x] + blurred[u, x]) * 0.25f;
                        heights[z, x] = Mathf.Lerp(heights[z, x], smooth, w);
                    }
                });
            }

            if (settings.erosion > 0f)
            {
                float cellSize = field.size.x / (res - 1);
                int droplets = Mathf.RoundToInt(bankCells * DropletsPerCell * settings.erosion);
                using (BuildClock.Step("Rain")) TerrainErosion.Erode(heights, weight, rainOn, cellSize, TerrainErosion.Settings.Default(droplets), settings.seed);
            }

            // smoothing and rain must not push the bank past the slope limit; limits blend like the banks do
            Rows.Each(res, z =>
            {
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
            });
        }

        public Vector2 Origin => field.origin;
        public Vector2 Size => field.size;

        public bool InFlatZone(Vector2 p, float margin = 0f)
        {
            if (settings.flatZones == null || settings.flatZones.Count == 0) return false;
            for (int i = 0; i < settings.flatZones.Count; i++)
                if (settings.flatZones[i].DistanceTo(p) <= margin) return true;
            return false;
        }

        void ApplyFlatZones()
        {
            if (settings.flatZones == null || settings.flatZones.Count == 0) return;
            int res = field.resolution;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            for (int i = 0; i < settings.flatZones.Count; i++)
            {
                // only the cells this one reaches: a map may have dozens of small yards
                var zone = settings.flatZones[i];
                float blend = Mathf.Max(0.5f, zone.blend), reach = zone.size.magnitude * 0.5f + blend;
                Vector2 low = zone.center - field.origin - Vector2.one * reach, high = zone.center - field.origin + Vector2.one * reach;
                for (int z = Mathf.Max(0, Mathf.FloorToInt(low.y / cellZ)); z <= Mathf.Min(res - 1, Mathf.CeilToInt(high.y / cellZ)); z++)
                for (int x = Mathf.Max(0, Mathf.FloorToInt(low.x / cellX)); x <= Mathf.Min(res - 1, Mathf.CeilToInt(high.x / cellX)); x++)
                {
                    var p = field.PointOf(x, z);
                    ref var cell = ref field.At(x, z);
                    bool onRoad = cell.segment >= 0 && cell.pastRoad <= 0.5f;
                    bool insideTrackFootprint = cell.segment >= 0 && cell.beyond <= 3f;
                    float d = zone.DistanceTo(p);
                    if (d >= blend) continue;
                    // keep terrain under elevated bands
                    if (insideTrackFootprint && Mathf.Abs(cell.surfaceY - zone.height) > 0.5f) continue;
                    float target = zone.height - zone.sink;
                    if (d <= 0f)
                    {
                        heights[z, x] = onRoad ? Mathf.Min(heights[z, x], target) : target;
                    }
                    else
                    {
                        float w = Mathf.SmoothStep(0f, 1f, d / blend);
                        float blended = Mathf.Lerp(target, heights[z, x], w);
                        heights[z, x] = onRoad ? Mathf.Min(heights[z, x], blended) : blended;
                    }
                }
            }
        }

        readonly float[,] hills;

        static int Supersampling = 3;

        // distance difference over which two parts' banks (hairpin legs) blend evenly at the midline, m
        public const float PartBlend = 16f;

        // share of the other part's bank: 0 near this part, 0.5 at the midline
        public static float PartShare(in TrackDistanceField.Cell cell) =>
            cell.segment2 < 0 ? 0f : 0.5f * (1f - Mathf.SmoothStep(0f, 1f, (cell.beyond2 - cell.beyond) / PartBlend));

        float HeightAt(int x, int z)
        {
            ref var cell = ref field.At(x, z);
            if (cell.segment < 0) return hills[z, x];
            if (cell.beyond <= 0f) return cell.surfaceY - UnderTrack(cell);
            float own = OwnBankHeight(x, z, ref cell);
            if (cell.segment2 < 0) return own;
            // the nearest part flips at the midline, leaving a step of teeth: blend both banks there
            float share = PartShare(cell);
            if (share <= 0f) return own;
            return Mathf.Lerp(own, BankHeight(cell.beyond2, cell.surfaceY2, hills[z, x]), share);
        }

        float OwnBankHeight(int x, int z, ref TrackDistanceField.Cell cell)
        {
            // supersampled like an anti-aliased line, a single grid point turns creases into teeth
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

        float BankHeight(float beyond, float surfaceY, float hill)
        {
            float past = beyond - settings.platform;
            if (past <= 0f) return surfaceY - GroundBelowSurface;
            float w = Mathf.SmoothStep(0f, 1f, past / settings.blend);
            float h = Mathf.Lerp(surfaceY, hill, w);
            float limit = settings.maxSlope * past;
            return Mathf.Clamp(h, surfaceY - limit, surfaceY + limit);
        }

        public const float GroundBelowSurface = 0.02f;

        // shallow near edges and kerbs so no trough shows beside them
        const float EdgeSink = 0.06f;

        public bool IsVisibleGround(TrackDistanceField.Cell cell) =>
            cell.segment >= 0 && (cell.beyond > 0f || (settings.terrainVerges && (cell.band == BandType.Grass || cell.band == BandType.None)));

        // land hides under the meshes: deep mid-road, shallow at edges (cell ~1.5 m, deep sink shows as a trough)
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
                    return EdgeSink + 0.1f;
                default:
                    return EdgeSink;
            }
        }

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
            float h = meanTrackY + settings.heightOffset + settings.amplitude * sum / Mathf.Max(1e-5f, norm);
            if (settings.coastDrop > 0f && field != null)
            {
                float a = settings.coastHeading * Mathf.Deg2Rad;
                var toward = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                var centre = field.origin + field.size * 0.5f;
                float t = Vector2.Dot(p - centre, toward) / Mathf.Max(1f, 0.5f * Mathf.Max(field.size.x, field.size.y));
                h -= settings.coastDrop * Mathf.SmoothStep(0f, 1f, (t - settings.coastStart) / settings.coastWidth);
            }
            return h;
        }

        public float[,,] Paint(int alphaResolution)
        {
            var weights = new float[alphaResolution, alphaResolution, 3];
            int res = field.resolution;
            Rows.Each(alphaResolution, z =>
            {
                int hz = Mathf.Clamp(Mathf.RoundToInt((float)z / (alphaResolution - 1) * (res - 1)), 1, res - 2);
                for (int x = 0; x < alphaResolution; x++)
                {
                    int hx = Mathf.Clamp(Mathf.RoundToInt((float)x / (alphaResolution - 1) * (res - 1)), 1, res - 2);
                    float rock = RockFromSteepness(Steepness(hx, hz));

                    ref var cell = ref field.At(hx, hz);
                    float dirt = cell.segment >= 0 && settings.dirtAroundBarrier > 0f
                        ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(cell.beyond) / settings.dirtAroundBarrier)
                        : 0f;
                    dirt *= 1f - rock;
                    float grass = Mathf.Max(0f, 1f - rock - dirt);
                    weights[z, x, 0] = grass;
                    weights[z, x, 1] = dirt;
                    weights[z, x, 2] = rock;
                }
            });
            return weights;
        }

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

        // 0 below 80% of the rock slope's rise, full at 120%
        float RockFromSteepness(float steep)
        {
            float rockTan = Mathf.Tan(settings.rockSlope * Mathf.Deg2Rad);
            return Mathf.SmoothStep(0f, 1f, (steep - rockTan * 0.8f) / (rockTan * 0.4f));
        }

        /// <summary>Most rock paint (0..1) at a local x/z or within <paramref name="radius"/> of it.</summary>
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
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++) normalised[z, x] = (heights[z, x] - bottom) / range;
            });
            using (BuildClock.Step("SetHeights")) data.SetHeights(0, 0, normalised);

            if (layers != null && layers.Length >= 3 && layers[0] && layers[1] && layers[2])
            {
                data.terrainLayers = new[] { layers[0], layers[1], layers[2] };
                int alpha = Mathf.Clamp(Mathf.NextPowerOfTwo(res - 1), 64, 1024);
                data.alphamapResolution = alpha;
                float[,,] paint;
                using (BuildClock.Step("Paint")) paint = Paint(data.alphamapResolution);
                using (BuildClock.Step("SetAlphamaps")) data.SetAlphamaps(0, 0, paint);
            }
        }

        float appliedBottom, appliedRange = 1f;

        /// <summary>Scattered things as terrain trees and grass as detail layers; call after <see cref="Apply"/>.</summary>
        public void ApplyVegetation(TerrainData data, TrackBiome biome, IReadOnlyList<ScatterInstance> scatter, Occupancy keepClear = null,
            GameObject[] tufts = null)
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
            using (BuildClock.Step("SetTreeInstances")) data.SetTreeInstances(instances.ToArray(), false);

            bool modelled = tufts is { Length: >= 3 } && System.Array.TrueForAll(tufts, t => t);
            if (biome == null || (!biome.grassTexture && !modelled) || biome.grassDensity <= 0)
            {
                data.detailPrototypes = System.Array.Empty<DetailPrototype>();
                return;
            }
            int detailRes = field.resolution - 1;
            data.SetDetailResolution(detailRes, 32);
            // default coverage mode would read these counts as a percentage
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            if (modelled)
            {
                Tufts(data, biome, tufts, keepClear, detailRes);
                return;
            }
            data.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototypeTexture = biome.grassTexture,
                    renderMode = DetailRenderMode.GrassBillboard,
                    healthyColor = biome.grassHealthy,
                    dryColor = biome.grassDry,
                    minWidth = 0.45f, maxWidth = 0.9f,
                    minHeight = 0.14f, maxHeight = 0.3f,
                    noiseSpread = 0.4f,
                },
                new DetailPrototype
                {
                    prototypeTexture = biome.grassTexture,
                    renderMode = DetailRenderMode.GrassBillboard,
                    healthyColor = biome.grassHealthy,
                    dryColor = biome.grassDry,
                    minWidth = 0.7f, maxWidth = 1.25f,
                    minHeight = 0.32f, maxHeight = 0.66f,
                    noiseSpread = 0.4f,
                },
            };
            var random = new System.Random(settings.seed * 17 + 3);
            float px = (float)random.NextDouble() * 5000f, pz = (float)random.NextDouble() * 5000f;
            var mown = new int[detailRes, detailRes];
            var rough = new int[detailRes, detailRes];
            float rockTan = Mathf.Tan(settings.rockSlope * Mathf.Deg2Rad * 0.8f);
            const float MownOut = 6f, RoughIn = 3f; // metres past the barrier, overlapping
            float density = biome.grassDensity, patchiness = biome.grassPatchiness;
            Rows.Each(detailRes, z =>
            {
                for (int x = 0; x < detailRes; x++)
                {
                    ref var cell = ref field.At(x, z);
                    // blades spread over the whole cell, so all four corners must be bare ground
                    if (!GrassCanGrow(x, z) || !GrassCanGrow(x + 1, z) || !GrassCanGrow(x, z + 1) || !GrassCanGrow(x + 1, z + 1)) continue;
                    var p = field.PointOf(x, z);
                    if (InFlatZone(p, 1.5f)) continue;
                    if (Mathf.Tan(SlopeAt(p.x, p.y) * Mathf.Deg2Rad) > rockTan) continue;
                    if (keepClear != null && !keepClear.Free(p, 0.5f)) continue;
                    float n = Mathf.PerlinNoise(p.x / 60f + px, p.y / 60f + pz);
                    float beyond = cell.segment >= 0 ? cell.beyond : float.MaxValue;
                    if (beyond < MownOut) mown[z, x] = Mathf.Max(1, Mathf.RoundToInt(density * 0.7f));
                    if (beyond > RoughIn && n >= patchiness)
                        rough[z, x] = Mathf.RoundToInt(density * Mathf.InverseLerp(patchiness, 1f, n) + 1f);
                }
            });
            using (BuildClock.Step("SetDetailLayer"))
            {
                data.SetDetailLayer(0, 0, 0, mown);
                data.SetDetailLayer(0, 0, 1, rough);
            }
        }

        /// <summary>Modelled tufts, thinned by noise and not cut off: mown along the road, taller further out, in bloom here and there.</summary>
        void Tufts(TerrainData data, TrackBiome biome, GameObject[] tufts, Occupancy keepClear, int detailRes)
        {
            DetailPrototype Tuft(GameObject prefab, float least, float most) => new()
            {
                usePrototypeMesh = true, prototype = prefab, renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                minWidth = least, maxWidth = most, minHeight = least * 0.85f, maxHeight = most, noiseSpread = 0.3f,
                healthyColor = Color.white, dryColor = Color.white, alignToGround = 0.6f, positionJitter = 1f,
            };
            data.detailPrototypes = new[] { Tuft(tufts[0], 0.8f, 1.35f), Tuft(tufts[1], 0.7f, 1.3f), Tuft(tufts[2], 0.8f, 1.2f) };
            var layers = new[] { new int[detailRes, detailRes], new int[detailRes, detailRes], new int[detailRes, detailRes] };
            var random = new System.Random(settings.seed * 17 + 3);
            float px = (float)random.NextDouble() * 5000f, pz = (float)random.NextDouble() * 5000f;
            float rockTan = Mathf.Tan(settings.rockSlope * Mathf.Deg2Rad * 0.8f);
            float cellArea = field.size.x * field.size.y / (detailRes * (float)detailRes);
            // the biome's density as tufts to the square metre (6: a meadow)
            float mown = 1.5f * cellArea * Mathf.Sqrt(biome.grassDensity / 6f), tall = 1.1f * cellArea * biome.grassDensity / 6f, bloom = 0.22f * cellArea;
            Rows.Each(detailRes, z =>
            {
                var dice = new System.Random(settings.seed * 31 + z);
                int Count(float wanted) => Mathf.Min(16, (int)(wanted + dice.NextDouble()));
                for (int x = 0; x < detailRes; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (!GrassCanGrow(x, z) || !GrassCanGrow(x + 1, z) || !GrassCanGrow(x, z + 1) || !GrassCanGrow(x + 1, z + 1)) continue;
                    var p = field.PointOf(x, z);
                    if (InFlatZone(p, 1.5f) || Mathf.Tan(SlopeAt(p.x, p.y) * Mathf.Deg2Rad) > rockTan) continue;
                    if (keepClear != null && !keepClear.Free(p, 0.5f)) continue;
                    // wide meadows and, within them, clumps a few steps across
                    float wide = Mathf.PerlinNoise(p.x / 60f + px, p.y / 60f + pz), near = Mathf.PerlinNoise(p.x / 7f + pz, p.y / 7f + px);
                    float thick = Mathf.SmoothStep(0f, 1f, (wide * 0.6f + near * 0.4f - biome.grassPatchiness * 0.75f) / 0.4f);
                    float beyond = cell.segment >= 0 ? Mathf.Abs(cell.beyond) : float.MaxValue;
                    float outward = Mathf.InverseLerp(1.5f, 9f, beyond);
                    layers[0][z, x] = Count(mown * Mathf.Lerp(0.45f, 1f, thick) * Mathf.Lerp(1f, 0.55f, outward));
                    layers[1][z, x] = Count(tall * thick * thick * outward);
                    float blooms = Mathf.SmoothStep(0f, 1f, (Mathf.PerlinNoise(p.x / 24f + 77f + px, p.y / 24f + pz) - 0.5f) / 0.2f);
                    layers[2][z, x] = Count(bloom * blooms * (0.3f + 0.7f * outward));
                }
            });
            using (BuildClock.Step("SetDetailLayer"))
                for (int k = 0; k < layers.Length; k++) data.SetDetailLayer(0, 0, k, layers[k]);
        }

        bool GrassCanGrow(int x, int z)
        {
            if (x >= field.resolution || z >= field.resolution) return true;
            var cell = field.At(x, z);
            if (cell.segment < 0) return true;
            return IsVisibleGround(cell) && Mathf.Abs(cell.beyond) >= settings.dirtAroundBarrier * 0.6f;
        }

        public Vector3 TerrainOrigin => new(field.origin.x, minHeight - 1f, field.origin.y);
    }
}
