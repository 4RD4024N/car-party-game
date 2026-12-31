using System.Collections.Generic;
using System;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>Writes the planned edges into the land after TrackGen's banks; fades at the midline where lap parts share ground.</summary>
    public class EdgeShaper : ITerrainShaper
    {
        readonly EdgeProfile[] left, right;
        readonly TrackSample[] samples;
        readonly float blendOut;
        readonly float noiseX, noiseZ;

        // the verge falls gently away from the road so it never stands proud of the shoulder
        const float VergeFall = 0.02f;
        const float BumpScale = 7f;

        // land under the road's outer metre sits just below it: no lip at the join
        // (a deep one there left a sawtooth: points blend from up to ~2.3 m inside)
        const float UnderEdge = 2.6f, UnderEdgeSink = 0.24f;

        public EdgeShaper(EdgeProfile[] left, EdgeProfile[] right, float blendOut, int seed, TrackSample[] samples = null)
        {
            this.left = left;
            this.right = right;
            this.samples = samples;
            this.blendOut = Mathf.Max(1f, blendOut);
            var random = CombatSeed.Random(seed, "edge.bumps");
            noiseX = random.Range(0f, 5000f);
            noiseZ = random.Range(0f, 5000f);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (cell.segment < 0) continue;
                    var profiles = cell.lateral >= 0f ? right : left;
                    if (profiles == null || cell.segment >= profiles.Length) continue;
                    int i = cell.t < 0.5f ? cell.segment : (cell.segment + 1) % profiles.Length;
                    var p = profiles[i];

                    // road height from the mesh samples, not the field's surfaceY (TrackGen's barrier-foot height, off by 0.5 m: wheel-tripping lip, 2026-12-08)
                    float edgeLateral = cell.lateral >= 0f ? 1f : -1f;
                    float edgeY = cell.surfaceY;
                    var point = field.PointOf(x, z);
                    if (samples != null && cell.segment < samples.Length)
                        edgeY = RoadHeight.Edge(samples, cell, point, p.shoulder);

                    // past the shoulder: land stays under the meshes, never far below the road edge
                    float d = cell.pastRoad - p.shoulder;
                    if (d <= 0f)
                    {
                        if (samples != null && d > -UnderEdge && cell.segment2 < 0 && cell.segment < samples.Length)
                        {
                            // the road's height right above this point (a banked road is not level across), just under it
                            float here = RoadHeight.At(samples, cell, point, cell.lateral);
                            heights[z, x] = Mathf.Max(heights[z, x], Mathf.Min(here, edgeY) - UnderEdgeSink);
                        }
                        continue;
                    }
                    float reach = p.verge + p.Reach();
                    float outside = Mathf.SmoothStep(0f, 1f, (d - reach) / blendOut);
                    if (outside >= 1f) continue;

                    float bumps = p.roughness * (Mathf.PerlinNoise(point.x / BumpScale + noiseX, point.y / BumpScale + noiseZ) * 2f - 1f);
                    bumps *= Mathf.SmoothStep(0f, 1f, d / 2f);
                    float shaped = edgeY - VergeFall * Mathf.Min(d, p.verge) + bumps;
                    if (d > p.verge) shaped += p.Height(d - p.verge) - 0.5f * bumps;

                    float keep = outside;
                    // halfway between two parts of the lap the land is the old blend of both banks
                    float share = TrackTerrainBuilder.PartShare(cell);
                    if (share > 0f) keep = Mathf.Max(keep, Mathf.Clamp01(share * 2f));
                    heights[z, x] = Mathf.Lerp(shaped, heights[z, x], keep);
                }
            });
        }
    }

    /// <summary>Takes the grid's teeth off the edges just drawn (TrackGen smooths its own banks before them): one light blur past the shoulder, never the road or its shoulder.</summary>
    public class EdgeSmoother : ITerrainShaper
    {
        readonly EdgeProfile[] left, right;
        readonly float blendOut;

        // m past the shoulder where it begins, and where it is at full strength
        const float From = 1f, Full = 3f;

        public EdgeSmoother(EdgeProfile[] left, EdgeProfile[] right, float blendOut)
        {
            this.left = left;
            this.right = right;
            this.blendOut = Mathf.Max(1f, blendOut);
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            var across = new float[res, res];
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                    across[z, x] = (heights[z, Mathf.Max(0, x - 1)] + 2f * heights[z, x] + heights[z, Mathf.Min(res - 1, x + 1)]) * 0.25f;
            });
            Rows.Each(res, z =>
            {
                int down = Mathf.Max(0, z - 1), up = Mathf.Min(res - 1, z + 1);
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (cell.segment < 0) continue;
                    var profiles = cell.lateral >= 0f ? right : left;
                    if (profiles == null || cell.segment >= profiles.Length) continue;
                    var p = profiles[cell.segment];
                    float d = cell.pastRoad - p.shoulder;
                    if (d <= From || d >= p.verge + p.Reach() + blendOut) continue;
                    float smooth = (across[down, x] + 2f * across[z, x] + across[up, x]) * 0.25f;
                    heights[z, x] = Mathf.Lerp(heights[z, x], smooth, Mathf.SmoothStep(0f, 1f, (d - From) / (Full - From)));
                }
            });
        }
    }

    /// <summary>Last in the chain: no lip where road meets land. Drops near the outer edge are eased to 1:2 (they rolled cars, 2026-12-08); canyons, cliffs and bridges stay.</summary>
    public class EdgeGuard : ITerrainShaper
    {
        readonly EdgeProfile[] left, right;
        readonly TrackSample[] samples;
        readonly List<(float from, float to)> skip;
        readonly float length;

        // under the road just below it; past the edge level for 1.5 m, then no steeper than 1:2
        const float Under = 2.6f, UnderSink = 0.24f, EdgeSink = 0.06f, Level = 1.5f, LevelFall = 0.1f, Reach = 4f, Fall = 0.5f,
            Deepest = 2f;

        public EdgeGuard(EdgeProfile[] left, EdgeProfile[] right, TrackSample[] samples, float length, List<(float from, float to)> skip)
        {
            this.left = left;
            this.right = right;
            this.samples = samples;
            this.length = length;
            this.skip = skip ?? new List<(float, float)>();
        }

        public void Shape(TrackDistanceField field, float[,] heights, Func<Vector2, float> hills)
        {
            int res = field.resolution;
            Rows.Each(res, z =>
            {
                for (int x = 0; x < res; x++)
                {
                    ref var cell = ref field.At(x, z);
                    if (cell.segment < 0 || cell.segment2 >= 0 || cell.segment >= samples.Length) continue;
                    var profiles = cell.lateral >= 0f ? right : left;
                    if (profiles == null || cell.segment >= profiles.Length) continue;
                    var p = profiles[cell.segment];
                    float d = cell.pastRoad - p.shoulder;
                    if (d <= -Under || d > Reach) continue;
                    var a = samples[cell.segment];
                    var b = samples[(cell.segment + 1) % samples.Length];
                    float along = Mathf.Lerp(a.distance, b.distance, cell.t);
                    if (Skipped(along)) continue;
                    var point = field.PointOf(x, z);
                    float edgeY = RoadHeight.Edge(samples, cell, point, p.shoulder);
                    float floor = d > 0f
                        ? edgeY - EdgeSink - LevelFall * Mathf.Min(d, Level) - Fall * Mathf.Max(0f, d - Level)
                        : Mathf.Min(edgeY, RoadHeight.At(samples, cell, point, cell.lateral)) - UnderSink;
                    if (heights[z, x] >= floor || heights[z, x] < edgeY - Deepest) continue;
                    heights[z, x] = floor;
                }
            });
        }

        bool Skipped(float along)
        {
            foreach (var (from, to) in skip)
                if (Mathf.Repeat(along - from, length) <= to - from) return true;
            return false;
        }
    }

    /// <summary>The road's height near a grid point, interpolated along the cell's segment by the point's own place on it, not the clamped t.</summary>
    static class RoadHeight
    {
        public static float At(TrackSample[] samples, in TrackDistanceField.Cell cell, Vector2 point, float lateral)
        {
            var a = samples[cell.segment];
            var b = samples[(cell.segment + 1) % samples.Length];
            float u = Along(a, b, point);
            return Mathf.LerpUnclamped(a.PointAt(lateral).y, b.PointAt(lateral).y, u);
        }

        public static float Edge(TrackSample[] samples, in TrackDistanceField.Cell cell, Vector2 point, float shoulder)
        {
            var a = samples[cell.segment];
            var b = samples[(cell.segment + 1) % samples.Length];
            float u = Along(a, b, point);
            float t = Mathf.Clamp01(u);
            bool right = cell.lateral >= 0f;
            float width = right ? Mathf.Lerp(a.widthRight, b.widthRight, t) : Mathf.Lerp(a.widthLeft, b.widthLeft, t);
            float lateral = (right ? 1f : -1f) * (width + shoulder);
            return Mathf.LerpUnclamped(a.PointAt(lateral).y, b.PointAt(lateral).y, u);
        }

        // where a point falls along a→b (0 at a, 1 at b), unclamped
        static float Along(TrackSample a, TrackSample b, Vector2 point)
        {
            var p0 = new Vector2(a.position.x, a.position.z);
            var d = new Vector2(b.position.x, b.position.z) - p0;
            float len2 = Mathf.Max(1e-4f, d.sqrMagnitude);
            return Mathf.Clamp(Vector2.Dot(point - p0, d) / len2, -1f, 2f);
        }
    }
}
