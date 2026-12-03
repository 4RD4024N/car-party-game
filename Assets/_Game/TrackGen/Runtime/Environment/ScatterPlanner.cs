using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>A scattered thing: which rule, where (local, on the ground), turned how, how big.</summary>
    public struct ScatterInstance
    {
        public int rule;
        public Vector3 position;
        public float yaw;   // radians
        public float scale;
        public float heightScale; // its height's scale (0: the same as scale)
    }

    /// <summary>
    /// What already stands on the land, as circles: a new thing may not overlap any. Bucketed in a grid so a check only
    /// looks nearby.
    /// </summary>
    public class Occupancy
    {
        readonly float cell;
        readonly Dictionary<Vector2Int, List<Vector3>> grid = new(); // x, z, radius
        float largest;

        public Occupancy(float cellSize = 8f) => cell = cellSize;

        public bool Free(Vector2 p, float radius)
        {
            int span = Mathf.CeilToInt((radius + largest) / cell);
            var c = Cell(p);
            for (int dx = -span; dx <= span; dx++)
            for (int dz = -span; dz <= span; dz++)
            {
                if (!grid.TryGetValue(new Vector2Int(c.x + dx, c.y + dz), out var list)) continue;
                foreach (var o in list)
                {
                    float r = radius + o.z;
                    if ((new Vector2(o.x, o.y) - p).sqrMagnitude < r * r) return false;
                }
            }
            return true;
        }

        public void Add(Vector2 p, float radius)
        {
            var c = Cell(p);
            if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<Vector3>();
            list.Add(new Vector3(p.x, p.y, radius));
            largest = Mathf.Max(largest, radius);
        }

        Vector2Int Cell(Vector2 p) => new(Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell));
    }

    /// <summary>
    /// Scatters the biome's things over the land. For each rule (largest spacing first) a jittered grid at the rule's spacing
    /// gives candidates spread like a Poisson disc without its cost; each is kept only if it is far enough past the barrier
    /// (and near enough, if the rule has a limit), on gentle enough ground and off the painted rock, inside the rule's noise patches, clear of the
    /// corners' sightlines (tall things) and clear of everything placed before it. Deterministic for a seed.
    /// </summary>
    public static class ScatterPlanner
    {
        public static List<ScatterInstance> Plan(TrackLine line, TrackAnalysis analysis, TrackTerrainBuilder land,
            IReadOnlyList<ScatterRule> rules, int seed, Occupancy occupancy)
        {
            var result = new List<ScatterInstance>();
            if (rules == null || rules.Count == 0) return result;
            var sightlines = Sightlines(line, analysis);
            var field = land.field;

            // Largest spacing first.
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
                for (int gz = 0; gz < nz; gz++)
                for (int gx = 0; gx < nx; gx++)
                {
                    // Draw every random number every time, so one rejection never shifts what comes after.
                    float jx = (float)random.NextDouble(), jz = (float)random.NextDouble();
                    float keep = (float)random.NextDouble(), turn = (float)random.NextDouble(), size = (float)random.NextDouble();
                    var p = field.origin + new Vector2((gx + jx) * step, (gz + jz) * step);
                    float slope = land.SlopeAt(p.x, p.y);
                    // Slope-loving things (rocks) are likelier on hillsides and scarcer on the flat; the rest thin out over the
                    // steepest third of what they may stand on, so a forest fades up a hillside instead of ending in a wall.
                    float likes = rule.slopeAffinity > 0f
                        ? Mathf.Lerp(1f - rule.slopeAffinity, 1f, Mathf.SmoothStep(0f, 1f, (slope - 12f) / 18f)) // from a real bank up
                        : 1f - Mathf.SmoothStep(0f, 1f, (slope - rule.maxSlope * 0.65f) / Mathf.Max(0.01f, rule.maxSlope * 0.35f));
                    if (keep > rule.density * likes) continue;

                    float beyond = BeyondBarrier(field, p, out bool inReach);
                    if (beyond < rule.minBeyondBarrier) continue;
                    if (rule.maxBeyondBarrier > 0f && (!inReach || beyond > rule.maxBeyondBarrier)) continue;
                    if (slope > rule.maxSlope) continue;
                    // Not on the bare rock the paint shows on steep ground, nor with its trunk at the rock's edge.
                    if (rule.maxRock < 1f && land.RockAt(p.x, p.y, Mathf.Min(radius, 3f)) > rule.maxRock) continue;
                    if (rule.patchiness > 0f &&
                        Mathf.PerlinNoise(p.x / rule.patchScale + patchX, p.y / rule.patchScale + patchZ) < rule.patchiness) continue;
                    if (rule.keepOutOfSightlines && InAny(sightlines, p)) continue;
                    float scale = Mathf.Lerp(rule.scale.x, rule.scale.y, size);
                    // A stone (sunk into the ground) keeps only its own body clear, so small ones gather at the feet of big
                    // ones as scree does; everything else keeps half its spacing clear.
                    float body = rule.bury > 0f && footprint.radius > 0f ? footprint.radius * scale * 0.9f : radius;
                    if (!occupancy.Free(p, body)) continue;

                    occupancy.Add(p, body);
                    // How much taller than modelled, from the turn already drawn (no new number, so nothing after it shifts).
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
            }
            return result;
        }

        static float Frac(float v) => v - Mathf.Floor(v);

        /// <summary>
        /// A prefab's shape for setting it on the ground: how far above its pivot its mesh starts, how tall and how wide it
        /// is (its renderers' bounds, in its own space; the first LOD's when it has LODs).
        /// </summary>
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

            /// <summary>
            /// How far below the ground the pivot goes at this scale: the gap under the mesh closed, then (if buried) the larger
            /// of a share of its height and, on a slope, the fall across its half-width (so its downhill edge touches), never
            /// more than 60% of its height (a squat rock on a steep bank would vanish; grass hides the little gap left).
            /// </summary>
            public float Sink(float scale, float bury, float slopeDegrees) => Sink(scale, scale, bury, slopeDegrees);

            /// <summary>The same for one stretched upwards: <paramref name="heightScale"/> for its height, <paramref name="widthScale"/> across.</summary>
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

        /// <summary>How far past the nearest barrier a point is; far past (and <paramref name="inReach"/> false) out of the field's reach.</summary>
        public static float BeyondBarrier(TrackDistanceField field, Vector2 p, out bool inReach)
        {
            int res = field.resolution;
            int x = Mathf.Clamp(Mathf.RoundToInt((p.x - field.origin.x) / field.size.x * (res - 1)), 0, res - 1);
            int z = Mathf.Clamp(Mathf.RoundToInt((p.y - field.origin.y) / field.size.y * (res - 1)), 0, res - 1);
            var cell = field.At(x, z);
            inReach = cell.segment >= 0;
            return inReach ? cell.beyond : float.MaxValue;
        }

        // ================= Sightlines =================

        /// <summary>
        /// The inside of every real corner, as a polygon: the centre line from 40 m before its entry to 20 m past its exit,
        /// closed by the chord. Tall things there would hide the corner's exit from a driver turning in.
        /// </summary>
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

        // Even-odd rule; the polygon closes from its last point back to its first.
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
