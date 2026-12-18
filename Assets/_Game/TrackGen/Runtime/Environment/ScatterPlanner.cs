using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    public struct ScatterInstance
    {
        public int rule;
        public Vector3 position;
        public float yaw;   // radians
        public float scale;
        public float heightScale; // 0: same as scale
    }

    /// <summary>Circles already standing on the land. Each is listed in every grid cell it touches, so a check looks only at the cells under itself, however large the others are.</summary>
    public class Occupancy
    {
        readonly float cell;
        readonly Dictionary<Vector2Int, List<Vector3>> grid = new(); // x, z, radius

        public Occupancy(float cellSize = 8f) => cell = cellSize;

        public bool Free(Vector2 p, float radius)
        {
            var (from, to) = Under(p, radius);
            for (int x = from.x; x <= to.x; x++)
            for (int z = from.y; z <= to.y; z++)
            {
                if (!grid.TryGetValue(new Vector2Int(x, z), out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    float r = radius + o.z;
                    if ((new Vector2(o.x, o.y) - p).sqrMagnitude < r * r) return false;
                }
            }
            return true;
        }

        public void Add(Vector2 p, float radius)
        {
            var (from, to) = Under(p, radius);
            for (int x = from.x; x <= to.x; x++)
            for (int z = from.y; z <= to.y; z++)
            {
                var c = new Vector2Int(x, z);
                if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<Vector3>();
                list.Add(new Vector3(p.x, p.y, radius));
            }
        }

        // a hair wider than the circle, so two that overlap by a rounding still share a cell
        (Vector2Int from, Vector2Int to) Under(Vector2 p, float radius)
        {
            float r = radius + 0.01f;
            return (new Vector2Int(Mathf.FloorToInt((p.x - r) / cell), Mathf.FloorToInt((p.y - r) / cell)),
                new Vector2Int(Mathf.FloorToInt((p.x + r) / cell), Mathf.FloorToInt((p.y + r) / cell)));
        }
    }

    /// <summary>Scatters the biome's things over the land from a jittered grid per rule; deterministic for a seed.</summary>
    public static class ScatterPlanner
    {
        public static List<ScatterInstance> Plan(TrackLine line, TrackAnalysis analysis, TrackTerrainBuilder land,
            IReadOnlyList<ScatterRule> rules, int seed, Occupancy occupancy)
        {
            var result = new List<ScatterInstance>();
            if (rules == null || rules.Count == 0) return result;
            var sightlines = Sightlines(line, analysis);
            var field = land.field;

            var order = new List<int>();
            for (int i = 0; i < rules.Count; i++) order.Add(i);
            order.Sort((a, b) => rules[b].spacing.CompareTo(rules[a].spacing));

            foreach (int r in order)
            {
                var rule = rules[r];
                if (rule == null || !rule.prefab || rule.density <= 0f) continue;
                var random = new System.Random(seed * 7919 + r * 104729);
                var footprint = Footprint.Of(rule.prefab);
                float patchX = (float)random.NextDouble() * 5000f, patchZ = (float)random.NextDouble() * 5000f;
                float step = Mathf.Max(0.5f, rule.spacing);
                float radius = step * 0.5f;
                int nx = Mathf.FloorToInt(field.size.x / step), nz = Mathf.FloorToInt(field.size.y / step);
                // draw every random number each time so a rejection never shifts later ones
                var draws = new Draw[nx * nz];
                for (int i = 0; i < draws.Length; i++)
                    draws[i] = new Draw
                    {
                        jx = (float)random.NextDouble(), jz = (float)random.NextDouble(),
                        keep = (float)random.NextDouble(), turn = (float)random.NextDouble(), size = (float)random.NextDouble(),
                    };
                // whether the land takes it, on every core; then, in order, whether there is room among the ones before
                var spots = new Spot[draws.Length];
                Rows.Each(nz, gz =>
                {
                    for (int gx = 0; gx < nx; gx++)
                        if (Grows(gx, gz, draws[gz * nx + gx], out var spot)) spots[gz * nx + gx] = spot;
                });
                for (int i = 0; i < spots.Length; i++)
                {
                    if (!spots[i].grows) continue;
                    var (p, slope, scale, body) = (spots[i].p, spots[i].slope, spots[i].scale, spots[i].body);
                    float turn = draws[i].turn, size = draws[i].size;
                    if (!occupancy.Free(p, body)) continue;

                    occupancy.Add(p, body);
                    // reuses the drawn turn so no new random number shifts later ones
                    float tall = scale * Mathf.Lerp(1f, Mathf.Max(1f, rule.heightVariation), Frac(turn * 7.31f + size * 3.17f));
                    result.Add(new ScatterInstance
                    {
                        rule = r,
                        position = new Vector3(p.x, land.GroundAt(p.x, p.y) - footprint.Sink(scale, tall, rule.bury, slope), p.y),
                        yaw = turn * Mathf.PI * 2f,
                        scale = scale,
                        heightScale = tall,
                    });
                }

                bool Grows(int gx, int gz, in Draw draw, out Spot spot)
                {
                    spot = default;
                    var p = field.origin + new Vector2((gx + draw.jx) * step, (gz + draw.jz) * step);
                    float slope = land.SlopeAt(p.x, p.y);
                    // rocks favour slopes; the rest thin out over the steepest third so a forest fades up a hillside
                    float likes = rule.slopeAffinity > 0f
                        ? Mathf.Lerp(1f - rule.slopeAffinity, 1f, Mathf.SmoothStep(0f, 1f, (slope - 12f) / 18f))
                        : 1f - Mathf.SmoothStep(0f, 1f, (slope - rule.maxSlope * 0.65f) / Mathf.Max(0.01f, rule.maxSlope * 0.35f));
                    if (draw.keep > rule.density * likes) return false;

                    float beyond = BeyondBarrier(field, p, out bool inReach);
                    if (beyond < rule.minBeyondBarrier) return false;
                    if (rule.maxBeyondBarrier > 0f && (!inReach || beyond > rule.maxBeyondBarrier)) return false;
                    if (slope > rule.maxSlope) return false;
                    if (rule.maxRock < 1f && land.RockAt(p.x, p.y, Mathf.Min(radius, 3f)) > rule.maxRock) return false;
                    if (rule.patchiness > 0f &&
                        Mathf.PerlinNoise(p.x / rule.patchScale + patchX, p.y / rule.patchScale + patchZ) < rule.patchiness) return false;
                    if (rule.keepOutOfSightlines && InAny(sightlines, p)) return false;
                    float scale = Mathf.Lerp(rule.scale.x, rule.scale.y, draw.size);
                    // stones keep only their body clear so small ones gather by big ones like scree
                    float body = rule.bury > 0f && footprint.radius > 0f ? footprint.radius * scale * 0.9f : radius;
                    if (land.InFlatZone(p, body + 2f)) return false;
                    spot = new Spot { grows = true, p = p, slope = slope, scale = scale, body = body };
                    return true;
                }
            }
            return result;
        }

        struct Draw
        {
            public float jx, jz, keep, turn, size;
        }

        struct Spot
        {
            public bool grows;
            public Vector2 p;
            public float slope, scale, body;
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        // from renderer bounds in its own space, LOD0 when it has LODs
        public readonly struct Footprint
        {
            public readonly float bottom, height, radius;

            Footprint(float bottom, float height, float radius)
            {
                this.bottom = bottom;
                this.height = height;
                this.radius = radius;
            }

            public static Footprint Of(GameObject prefab)
            {
                if (!prefab) return default;
                var lod = prefab.GetComponent<LODGroup>();
                var renderers = lod && lod.GetLODs().Length > 0 ? lod.GetLODs()[0].renderers : prefab.GetComponentsInChildren<Renderer>(true);
                var toRoot = prefab.transform.worldToLocalMatrix;
                bool any = false;
                var bounds = new Bounds();
                foreach (var renderer in renderers)
                {
                    var filter = renderer ? renderer.GetComponent<MeshFilter>() : null;
                    if (!filter || !filter.sharedMesh) continue;
                    var m = toRoot * filter.transform.localToWorldMatrix;
                    var b = filter.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2f - Vector3.one));
                        if (!any) bounds = new Bounds(corner, Vector3.zero);
                        else bounds.Encapsulate(corner);
                        any = true;
                    }
                }
                if (!any) return default;
                return new Footprint(bounds.min.y, bounds.size.y, 0.5f * Mathf.Max(bounds.size.x, bounds.size.z));
            }

            // pivot depth below ground: closes the gap under the mesh, then buries by a height share or the slope's fall
            // across half its width, capped at 60% of height so a squat rock on a steep bank doesn't vanish
            public float Sink(float scale, float bury, float slopeDegrees) => Sink(scale, scale, bury, slopeDegrees);

            public float Sink(float widthScale, float heightScale, float bury, float slopeDegrees)
            {
                float sink = bottom * heightScale;
                if (bury > 0f)
                {
                    float tall = height * heightScale;
                    float onSlope = Mathf.Tan(Mathf.Min(slopeDegrees, 60f) * Mathf.Deg2Rad) * radius * widthScale;
                    sink += Mathf.Min(Mathf.Max(bury * tall, onSlope), 0.6f * tall);
                }
                return sink;
            }
        }

        // MaxValue and inReach false when out of the field's reach
        public static float BeyondBarrier(TrackDistanceField field, Vector2 p, out bool inReach)
        {
            int res = field.resolution;
            int x = Mathf.Clamp(Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (res - 1)), 0, res - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((p.y - field.origin.y) / field.size.y * (res - 1)), 0, res - 1);
            var cell = field.At(x, z);
            inReach = cell.segment >= 0;
            return inReach ? cell.beyond : float.MaxValue;
        }

        /// <summary>Corner insides as polygons (40 m before entry to 20 m past exit): tall things there hide the exit.</summary>
        public static List<Vector2[]> Sightlines(TrackLine line, TrackAnalysis analysis)
        {
            var polygons = new List<Vector2[]>();
            if (analysis?.corners == null) return polygons;
            foreach (var corner in analysis.corners)
            {
                if (corner.turnDegrees < 30f) continue;
                var points = new List<Vector2>();
                float before = 40f, after = 20f;
                int i = corner.entry;
                for (float d = 0f; d < before && line.Wrap(i - 1) != i; )
                {
                    int prev = line.Wrap(i - 1);
                    d += line.Gap(prev);
                    i = prev;
                }
                int end = corner.exit;
                for (float d = 0f; d < after && line.Wrap(end + 1) != end; )
                {
                    d += line.Gap(end);
                    end = line.Wrap(end + 1);
                }
                for (int k = i, guard = 0; guard <= line.Count; guard++)
                {
                    var p = line.samples[k].position;
                    points.Add(new Vector2(p.x, p.z));
                    if (k == end) break;
                    k = line.Wrap(k + 1);
                }
                if (points.Count >= 3) polygons.Add(points.ToArray());
            }
            return polygons;
        }

        public static bool InAny(List<Vector2[]> polygons, Vector2 p)
        {
            foreach (var polygon in polygons)
                if (Inside(polygon, p)) return true;
            return false;
        }

        // even-odd rule
        static bool Inside(Vector2[] polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
    }
}
