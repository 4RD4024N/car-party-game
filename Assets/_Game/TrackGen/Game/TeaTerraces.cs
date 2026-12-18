using System;
using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// Steps the hills round the track into tea terraces, raises mountains towards the land's edge, and plants the rows of
    /// tea along the treads. Sits beside the Track Generator: the land is shaped during its build, the rows set after it.
    /// Yards (the definition's flat zones) are left level and unplanted.
    /// </summary>
    [DisallowMultipleComponent]
    public class TeaTerraces : MonoBehaviour, ITerrainShaper, ITrackBuildStep
    {
        [Tooltip("A 10 m row, modelled along z.")]
        [SerializeField] GameObject row;
        [SerializeField] int seed = 11;
        [Tooltip("Height of one terrace (m).")]
        [SerializeField] float step = 2.4f;
        [Tooltip("The steps fade in over this far from the barriers (m).")]
        [SerializeField] Vector2 fadeIn = new(4f, 16f);
        [Tooltip("Added height at the land's edge (m), lowest and highest.")]
        [SerializeField] Vector2 mountains = new(22f, 105f);
        [Tooltip("No rows here: x, z and radius (m), from the generator.")]
        [SerializeField] List<Vector3> keepClear = new();

        const float RowLength = 10f, RowSpacing = 10.35f, RowWidth = 2.75f;
        // the flat share of a step
        const float Tread = 0.72f;
        // where on a step the rows run, and the steepest smooth ground (rise over run) that has room for that one
        static readonly (float at, float maxSlope)[] Lines = { (0.36f, 0.6f), (0.14f, 0.2f), (0.58f, 0.2f), (0.25f, 0.09f), (0.47f, 0.09f), (0.69f, 0.09f), (0.03f, 0.09f) };

        // from the last Shape, for the rows; dropped once they are planted
        TrackDistanceField land;
        float[,] smooth, shaped, open;

        public GameObject Row { get => row; set => row = value; }
        public List<Vector3> KeepClear => keepClear;
        public int RowCount { get; private set; }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            var random = new System.Random(seed);
            float ox = (float)random.NextDouble() * 5000f, oz = (float)random.NextDouble() * 5000f;
            int res = field.resolution;
            Vector2 middle = field.origin + field.size * 0.5f;
            float edge = Mathf.Min(field.size.x, field.size.y) * 0.5f;
            land = field;
            shaped = heights;
            smooth = new float[res, res];
            open = OutsideYards(field);
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    Vector2 p = field.PointOf(x, z);
                    float outward = (p - middle).magnitude / edge;
                    float free = open[z, x];
                    float h = heights[z, x];
                    float rise = Mathf.SmoothStep(0f, 1f, (outward - 0.62f) / 0.5f) * free;
                    // field cells without a segment are beyond its reach
                    float away = cell.segment < 0 ? 1f : Mathf.SmoothStep(0f, 1f, (cell.beyond - fadeIn.x) / Mathf.Max(0.1f, fadeIn.y - fadeIn.x));
                    if (rise > 0f && away > 0f)
                    {
                        float ridge = 1f - Mathf.Abs(Mathf.PerlinNoise(p.x / 210f + ox, p.y / 210f + oz) * 2f - 1f);
                        float rough = Mathf.PerlinNoise(p.x / 70f + oz, p.y / 70f + ox);
                        h += rise * away * Mathf.Lerp(mountains.x, mountains.y, ridge * ridge * 0.75f + rough * 0.25f);
                    }
                    smooth[z, x] = h;
                    // forest above the gardens, not steps
                    float gardens = 1f - Mathf.SmoothStep(0f, 1f, (outward - 0.95f) / 0.2f);
                    heights[z, x] = Mathf.Lerp(h, Stepped(h), away * free * gardens);
                }
            });
        }

        float Stepped(float h)
        {
            float k = h / step, floor = Mathf.Floor(k);
            return (floor + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((k - floor - Tread) / (1f - Tread)))) * step;
        }

        /// <summary>0 on the definition's flat zones, 1 past their blend.</summary>
        float[,] OutsideYards(TrackDistanceField field)
        {
            int res = field.resolution;
            var free = new float[res, res];
            for (int z = 0; z < res; z++)
            for (int x = 0; x < res; x++) free[z, x] = 1f;
            var generator = GetComponent<TrackGenerator>();
            var zones = generator && generator.Definition ? generator.Definition.terrain.flatZones : null;
            if (zones == null) return free;
            float cellX = field.size.x / (res - 1), cellZ = field.size.y / (res - 1);
            foreach (var zone in zones)
            {
                float blend = Mathf.Max(0.5f, zone.blend), reach = zone.size.magnitude * 0.5f + blend;
                Vector2 low = (zone.center - field.origin - Vector2.one * reach), high = (zone.center - field.origin + Vector2.one * reach);
                for (int z = Mathf.Max(0, (int)(low.y / cellZ)); z <= Mathf.Min(res - 1, (int)(high.y / cellZ) + 1); z++)
                for (int x = Mathf.Max(0, (int)(low.x / cellX)); x <= Mathf.Min(res - 1, (int)(high.x / cellX) + 1); x++)
                    free[z, x] = Mathf.Min(free[z, x], Mathf.SmoothStep(0f, 1f, zone.DistanceTo(field.PointOf(x, z)) / blend));
            }
            return free;
        }

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks)
        {
            if (!result.terrain || land == null || !row) return;
            Plant(result);
            land = null;
            smooth = shaped = open = null;
        }

        void Plant(TrackBuildResult result)
        {
            int res = land.resolution;
            var blocked = new bool[res, res];
            float cellX = land.size.x / (res - 1), cellZ = land.size.y / (res - 1);

            void Block(Vector2 at, float radius)
            {
                int x0 = Mathf.FloorToInt((at.x - radius - land.origin.x) / cellX), x1 = Mathf.CeilToInt((at.x + radius - land.origin.x) / cellX);
                int z0 = Mathf.FloorToInt((at.y - radius - land.origin.y) / cellZ), z1 = Mathf.CeilToInt((at.y + radius - land.origin.y) / cellZ);
                for (int z = Mathf.Max(0, z0); z <= Mathf.Min(res - 1, z1); z++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(res - 1, x1); x++)
                    if ((land.PointOf(x, z) - at).sqrMagnitude <= radius * radius) blocked[z, x] = true;
            }

            var data = result.terrain.terrainData;
            var trees = new List<TreeInstance>(data.treeInstances);
            foreach (var tree in trees)
                Block(land.origin + new Vector2(tree.position.x * land.size.x, tree.position.z * land.size.y), 2.4f);
            foreach (var stand in result.stands)
                for (int i = 0; i < stand.front.Count; i++)
                    for (float d = -1f; d < 12f; d += 2f)
                    {
                        Vector3 p = stand.front[i] + stand.outward[i] * d;
                        Block(new Vector2(p.x, p.z), 3f);
                    }
            foreach (var prop in result.trackside) Block(new Vector2(prop.pose.position.x, prop.pose.position.z), 3f);
            foreach (var spot in keepClear) Block(new Vector2(spot.x, spot.y), spot.z);

            float Sample(float[,] map, Vector2 p)
            {
                float fx = Mathf.Clamp((p.x - land.origin.x) / cellX, 0f, res - 1.001f), fz = Mathf.Clamp((p.y - land.origin.y) / cellZ, 0f, res - 1.001f);
                int x = (int)fx, z = (int)fz;
                return Mathf.Lerp(Mathf.Lerp(map[z, x], map[z, x + 1], fx - x), Mathf.Lerp(map[z + 1, x], map[z + 1, x + 1], fx - x), fz - z);
            }
            // over a wide step, so rows keep one smooth line
            Vector2 Uphill(Vector2 p)
            {
                const float D = 3f;
                return new Vector2(Sample(smooth, p + Vector2.right * D) - Sample(smooth, p + Vector2.left * D),
                    Sample(smooth, p + Vector2.up * D) - Sample(smooth, p + Vector2.down * D)) / (2f * D);
            }
            bool Inside(Vector2 p)
            {
                Vector2 q = p - land.origin;
                return q.x > 12f && q.y > 12f && q.x < land.size.x - 12f && q.y < land.size.y - 12f;
            }
            bool Bare(Vector2 p)
            {
                int x = Mathf.RoundToInt((p.x - land.origin.x) / cellX), z = Mathf.RoundToInt((p.y - land.origin.y) / cellZ);
                if (blocked[z, x] || open[z, x] < 0.98f) return false;
                ref var cell = ref land.At(x, z);
                return cell.segment < 0 || cell.beyond > 4f;
            }
            // onto the line of this height
            bool Snap(ref Vector2 p, float level, float maxSlope)
            {
                for (int k = 0; k < 4; k++)
                {
                    if (!Inside(p)) return false;
                    Vector2 up = Uphill(p);
                    float slope = up.magnitude;
                    if (slope < 0.012f || slope > maxSlope) return false;
                    float off = (level - Sample(smooth, p)) / slope;
                    if (Mathf.Abs(off) < 0.1f) return true;
                    p += up / slope * Mathf.Clamp(off, -4f, 4f);
                }
                return Inside(p) && Mathf.Abs(Sample(smooth, p) - level) < step * 0.12f;
            }

            var rows = new Dictionary<Vector2Int, List<Vector2>>();
            Vector2Int Key(Vector2 p) => new(Mathf.FloorToInt(p.x / RowWidth), Mathf.FloorToInt(p.y / RowWidth));
            bool Apart(Vector2 p)
            {
                var key = Key(p);
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (rows.TryGetValue(new Vector2Int(key.x + dx, key.y + dz), out var list))
                        foreach (var q in list)
                            if ((q - p).sqrMagnitude < RowWidth * RowWidth) return false;
                return true;
            }

            var random = new System.Random(seed * 31 + 5);
            int prototype = data.treePrototypes.Length;
            float bottom = result.terrain.transform.position.y - transform.position.y;
            RowCount = 0;

            bool Set(Vector2 a, Vector2 b)
            {
                Vector2 along = (b - a).normalized, c = (a + b) * 0.5f, side = new Vector2(along.y, -along.x);
                float h = Sample(shaped, c);
                for (int k = -2; k <= 2; k++)
                {
                    Vector2 p = c + along * (k * RowLength * 0.25f);
                    if (!Inside(p) || !Bare(p) || Mathf.Abs(Sample(shaped, p) - h) > 0.4f) return false;
                }
                if (Mathf.Abs(Sample(shaped, c + side * 1.3f) - h) > 0.5f || Mathf.Abs(Sample(shaped, c - side * 1.3f) - h) > 0.5f) return false;
                for (int k = 0; k < 4; k++)
                    if (!Apart(c + along * ((k - 1.5f) * 2.5f))) return false;
                for (int k = 0; k < 4; k++)
                {
                    Vector2 p = c + along * ((k - 1.5f) * 2.5f);
                    var key = Key(p);
                    if (!rows.TryGetValue(key, out var list)) rows[key] = list = new List<Vector2>();
                    list.Add(p);
                }
                trees.Add(new TreeInstance
                {
                    prototypeIndex = prototype,
                    position = new Vector3((c.x - land.origin.x) / land.size.x, (h - bottom) / data.size.y, (c.y - land.origin.y) / land.size.y),
                    widthScale = 1f,
                    heightScale = 1.3f + (float)random.NextDouble() * 0.2f,
                    rotation = Mathf.Atan2(along.x, along.y) + (random.Next(2) == 0 ? Mathf.PI : 0f),
                    color = Color.white,
                    lightmapColor = Color.white,
                });
                RowCount++;
                return true;
            }

            const float Seeds = 7f;
            foreach (var (at, maxSlope) in Lines)
                for (float z = land.origin.y + 14f; z < land.origin.y + land.size.y - 14f; z += Seeds)
                for (float x = land.origin.x + 14f; x < land.origin.x + land.size.x - 14f; x += Seeds)
                {
                    var start = new Vector2(x, z);
                    float level = (Mathf.Round(Sample(smooth, start) / step - at) + at) * step;
                    if (!Snap(ref start, level, maxSlope) || !Bare(start) || !Apart(start)) continue;
                    // the line followed both ways, a row between each pair of points
                    foreach (float way in new[] { 1f, -1f })
                    {
                        Vector2 from = start;
                        for (int k = 0; k < 40; k++)
                        {
                            Vector2 up = Uphill(from).normalized, to = from + new Vector2(up.y, -up.x) * (way * RowSpacing);
                            if (!Snap(ref to, level, maxSlope)) break;
                            float length = (to - from).magnitude;
                            if (length < RowLength + 0.1f || length > RowLength + 1.6f || !Set(from, to)) break;
                            from = to;
                        }
                    }
                }

            var prototypes = new List<TreePrototype>(data.treePrototypes) { new() { prefab = row } };
            data.treePrototypes = prototypes.ToArray();
            data.SetTreeInstances(trees.ToArray(), false);
            ClearGrass(data, rows.Values);
        }

        /// <summary>No grass under the rows or right beside them: it stands as tall as the tea and would hide it.</summary>
        void ClearGrass(TerrainData data, IEnumerable<List<Vector2>> rows)
        {
            int layers = data.detailPrototypes.Length, res = data.detailResolution;
            if (layers == 0 || res == 0) return;
            const float Reach = 2.4f;
            var bare = new bool[res, res];
            float cellX = land.size.x / res, cellZ = land.size.y / res;
            foreach (var list in rows)
                foreach (var p in list)
                {
                    Vector2 at = p - land.origin;
                    for (int z = Mathf.Max(0, (int)((at.y - Reach) / cellZ)); z <= Mathf.Min(res - 1, (int)((at.y + Reach) / cellZ)); z++)
                    for (int x = Mathf.Max(0, (int)((at.x - Reach) / cellX)); x <= Mathf.Min(res - 1, (int)((at.x + Reach) / cellX)); x++)
                        bare[z, x] = true;
                }
            for (int l = 0; l < layers; l++)
            {
                var map = data.GetDetailLayer(0, 0, res, res, l);
                for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    if (bare[z, x]) map[z, x] = 0;
                data.SetDetailLayer(0, 0, l, map);
            }
        }
    }
}
