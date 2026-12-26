using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    public enum CityGround { Asphalt, Pavement, Grass, Stone }

    /// <summary>
    /// The city's ground. The land is one asphalt floor and every block a kerbed slab on it, so crossings of any shape come out
    /// clean: the street is what no block covers. Colours are cells of the city palette (Map Track Palette).
    /// </summary>
    public static class CityMeshBuilder
    {
        public const float KerbHeight = 0.12f, PlotHeight = 0.15f;
        const float Bevel = 0.14f, KerbWidth = 0.4f, AlleyHeight = 0.018f, PaintHeight = 0.034f, Tile = 24f, Step = 4f;

        static Vector2 Cell(int x, int y) => new((x + 0.5f) / 16f, (y + 0.5f) / 16f);

        static readonly Vector2 Asphalt = Cell(3, 10), Kerb = Cell(4, 11), Pavement = Cell(14, 11), Grass = Cell(6, 15), Plaza = Cell(11, 4),
            Yard = Cell(6, 11), AlleyStone = Cell(10, 9), Sand = Cell(4, 13), WarmPavement = Cell(9, 5), Cobble = Cell(5, 8), White = Cell(15, 15), Yellow = Cell(12, 8), Quay = Cell(14, 11);

        /// <summary>A piece of ground as plain numbers, worked out on any thread; <see cref="Make"/> turns it into a mesh on the main one.</summary>
        public sealed class Piece
        {
            public string name;
            public List<Vector3> vertices, normals;
            public List<Vector2> uvs;
            public List<int> triangles;
            public CityGround ground;
            public bool collider;

            public Mesh Make()
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        sealed class Builder
        {
            public readonly List<Vector3> vertices = new(), normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> triangles = new();

            readonly CityPlan plan;

            public Builder(CityPlan plan) => this.plan = plan;

            public bool Empty => triangles.Count == 0;

            Vector3 On(Vector2 p, float lift) => new(p.x, plan.Height(p) + lift, p.y);

            Vector3 Up(Vector2 p)
            {
                const float e = 0.5f;
                return new Vector3(plan.Height(p - Vector2.right * e) - plan.Height(p + Vector2.right * e), 2f * e, plan.Height(p - Vector2.up * e) - plan.Height(p + Vector2.up * e)).normalized;
            }

            /// <summary>The polygon laid over the hills, cut by one grid for the whole city: layers over each other bend alike.</summary>
            public void Face(IReadOnlyList<Vector2> poly, float lift, Vector2 colour)
            {
                var min = poly[0];
                var max = min;
                foreach (var p in poly)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                var square = new Vector2[4];
                List<float> xs = new(), zs = new();
                for (float x = Mathf.Floor(min.x / Step) * Step; x < max.x; x += Step) xs.Add(x);
                for (float z = Mathf.Floor(min.y / Step) * Step; z < max.y; z += Step) zs.Add(z);
                // the squares some side's box touches
                var crossed = new bool[xs.Count, zs.Count];
                for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
                {
                    Vector2 a = poly[i], b = poly[j], low = Vector2.Min(a, b), high = Vector2.Max(a, b);
                    for (int u = 0; u < xs.Count; u++)
                    {
                        if (high.x < xs[u] || low.x > xs[u] + Step) continue;
                        for (int v = 0; v < zs.Count; v++)
                            if (high.y >= zs[v] && low.y <= zs[v] + Step) crossed[u, v] = true;
                    }
                }
                for (int u = 0; u < xs.Count; u++)
                    for (int v = 0; v < zs.Count; v++)
                    {
                        float x = xs[u], z = zs[v];
                        if (crossed[u, v])
                        {
                            var part = ClipToRect(poly, new Rect(x, z, Step, Step));
                            if (part.Count >= 3 && Area(part) > 1e-4f) Patch(part, lift, colour);
                        }
                        else if (Inside(poly, new Vector2(x + Step * 0.5f, z + Step * 0.5f)))
                        {
                            (square[0], square[1], square[2], square[3]) = (new Vector2(x, z), new Vector2(x + Step, z), new Vector2(x + Step, z + Step), new Vector2(x, z + Step));
                            Patch(square, lift, colour);
                        }
                    }
            }

            void Patch(IReadOnlyList<Vector2> poly, float lift, Vector2 colour)
            {
                int first = vertices.Count;
                foreach (var p in poly)
                {
                    vertices.Add(On(p, lift));
                    normals.Add(Up(p));
                    uvs.Add(colour);
                }
                if (poly.Count == 4)
                {
                    triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
                    return;
                }
                var t = Triangulate(poly);
                // counter-clockwise on the plan is the wrong way round seen from above
                for (int i = 0; i < t.Count; i += 3) triangles.AddRange(new[] { first + t[i], first + t[i + 2], first + t[i + 1] });
            }

            /// <summary>A band between two lines of as many points, the first the outer (right-hand) one.</summary>
            public void Band(IReadOnlyList<Vector2> outer, float y0, IReadOnlyList<Vector2> inner, float y1, Vector2 colour, bool fromSea = false)
            {
                int n = outer.Count;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Vector3 a = On(outer[i], y0), b = On(outer[j], y0), c = On(inner[j], y1), e = On(inner[i], y1);
                    if (fromSea) a.y = b.y = y0;
                    Vector3 normal = Vector3.Cross(c - a, b - a);
                    if (normal.sqrMagnitude < 1e-9f) continue;
                    normal.Normalize();
                    int first = vertices.Count;
                    vertices.AddRange(new[] { a, b, c, e });
                    for (int k = 0; k < 4; k++)
                    {
                        normals.Add(normal);
                        uvs.Add(colour);
                    }
                    triangles.AddRange(new[] { first, first + 2, first + 1, first, first + 3, first + 2 });
                }
            }

            public void Stripe(Vector2 at, Vector2 along, float length, float width, float y, Vector2 colour)
            {
                Vector2 a = along * (length * 0.5f), l = Left(along) * (width * 0.5f);
                Patch(new[] { at - a - l, at + a - l, at + a + l, at - a + l }, y, colour);
            }

        }

        /// <summary>Everything the ground is made of. Each part of it needs only the plan, so they are worked out side by side; the order is always the same.</summary>
        public static List<Piece> Build(CityPlan plan)
        {
            var parts = new List<Action<Action<Builder, string, CityGround, bool>>>();
            Land(plan, parts);
            for (int i = 0; i < plan.blocks.Count; i++)
            {
                int index = i;
                parts.Add(add => Block(plan, plan.blocks[index], index, add));
            }
            parts.Add(add => Streets(plan, add));

            var made = new List<Piece>[parts.Count];
            Parallel.For(0, parts.Count, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Clamp(Environment.ProcessorCount / 2, 1, 4) }, i =>
            {
                var mine = made[i] = new List<Piece>();
                parts[i]((b, name, ground, collider) =>
                {
                    if (!b.Empty) mine.Add(new Piece { name = name, vertices = b.vertices, normals = b.normals, uvs = b.uvs, triangles = b.triangles, ground = ground, collider = collider });
                });
            });
            var pieces = new List<Piece>();
            foreach (var some in made) pieces.AddRange(some);
            return pieces;
        }

        static void Streets(CityPlan plan, Action<Builder, string, CityGround, bool> add)
        {
            void Add(Builder builder, string name, CityGround ground, bool collider = true) => add(builder, name, ground, collider);
            var alleys = new Builder(plan);
            foreach (var road in plan.roads)
                if (road.kind == RoadKind.Alley) Alley(plan, road, alleys, AlleyStone);
            Add(alleys, "Alleys", CityGround.Pavement);
            var cobbled = plan.Cobbled();
            var stones = new Builder(plan);
            foreach (int id in cobbled) Alley(plan, plan.roads[id], stones, Cobble);
            Add(stones, "Cobbles", CityGround.Stone);
            foreach (var ring in plan.medians)
            {
                var kerb = new Builder(plan);
                var top = Shrink(ring, Bevel);
                var bed = Shrink(ring, 0.3f);
                kerb.Band(ring, 0f, top, KerbHeight, Kerb);
                kerb.Band(top, KerbHeight, bed, KerbHeight, Kerb);
                Add(kerb, "MedianKerb", CityGround.Pavement);
                var green = new Builder(plan);
                green.Face(bed, KerbHeight, Grass);
                Add(green, "Median", CityGround.Grass);
            }
            var paint = new Builder(plan);
            foreach (var road in plan.roads)
                if (!cobbled.Contains(road.id)) Paint(plan, road, paint);
            Add(paint, "Paint", CityGround.Asphalt, false);
            if (plan.roundaboutRadius > 0f) Island(plan, plan.roundabout, plan.islandRadius, add);
            foreach (var (at, radius) in plan.islands) Island(plan, at, radius, add);
        }

        /// <summary>No edge longer than the ground's grid, so a kerb follows the hill.</summary>
        static List<Vector2> Dense(List<Vector2> ring)
        {
            var dense = new List<Vector2>();
            for (int i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / Step));
                for (int k = 0; k < steps; k++) dense.Add(Vector2.Lerp(a, b, k / (float)steps));
            }
            return dense;
        }

        static void Land(CityPlan plan, List<Action<Action<Builder, string, CityGround, bool>>> parts)
        {
            var min = plan.land[0];
            var max = min;
            foreach (var p in plan.land)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            // in tiles: no long thin triangles under the wheels, and what is not looked at is not drawn
            const int group = 5;
            for (float x = Mathf.Floor(min.x / Step) * Step; x < max.x; x += Tile * group)
                for (float z = Mathf.Floor(min.y / Step) * Step; z < max.y; z += Tile * group)
                {
                    var tile = new Rect(x, z, Tile * group, Tile * group);
                    parts.Add(add =>
                    {
                        var floor = new Builder(plan);
                        var part = ClipToRect(plan.land, tile);
                        if (part.Count >= 3 && Area(part) > 0.01f) floor.Face(part, 0f, Asphalt);
                        add(floor, "Street", CityGround.Asphalt, true);
                    });
                }
            parts.Add(add =>
            {
                var quay = new Builder(plan);
                var edge = Dense(plan.land);
                quay.Band(edge, -4f, edge, 0f, Quay, true);
                add(quay, "QuayFace", CityGround.Pavement, false);
            });
        }

        static void Block(CityPlan plan, CityBlock block, int index, Action<Builder, string, CityGround, bool> add)
        {
            if (block.kerb.Count < 3) return;
            var kerb = Dense(block.kerb);
            var top = Shrink(kerb, Bevel);
            var inner = Shrink(kerb, KerbWidth);
            var slab = new Builder(plan);
            slab.Band(kerb, 0f, top, KerbHeight, Kerb);
            slab.Band(top, KerbHeight, inner, KerbHeight, Kerb);
            slab.Face(inner, KerbHeight, block.kind switch
            {
                BlockKind.Shore => Sand,
                BlockKind.Market or BlockKind.Bazaar or BlockKind.Square => WarmPavement,
                BlockKind.Villas => Cell(10, 3),
                _ => Pavement,
            });
            add(slab, $"Pavement_{index:000}", CityGround.Pavement, true);
            if (block.plot.Count < 3) return;

            var (colour, ground) = block.kind switch
            {
                BlockKind.Shore or BlockKind.Park or BlockKind.Housing or BlockKind.Villas or BlockKind.Outside => (Grass, CityGround.Grass),
                BlockKind.Square or BlockKind.Bazaar or BlockKind.Mosque => (Plaza, CityGround.Stone),
                BlockKind.CarPark => (Asphalt, CityGround.Asphalt),
                _ => (Yard, CityGround.Pavement),
            };
            var plot = new Builder(plan);
            plot.Face(block.plot, PlotHeight, colour);
            add(plot, $"{block.kind}_{index:000}", ground, true);
            if (block.kind is not (BlockKind.CarPark or BlockKind.Police)) return;

            var stalls = new Builder(plan);
            foreach (var (p, across) in CityPlanner.Stalls(block.plot))
                if (!plan.buildings.Exists(b => Mathf.Abs(Vector2.Dot(p - b.at, b.front)) < b.size.z * 0.5f + 3f && Mathf.Abs(Vector2.Dot(p - b.at, Left(b.front))) < b.size.x * 0.5f + 3f)) stalls.Stripe(p - Left(across) * 1.45f, across, 5f, 0.14f, PlotHeight + 0.016f, White);
            add(stalls, "Stalls", CityGround.Asphalt, false);
        }

        static void Alley(CityPlan plan, CityRoad road, Builder builder, Vector2 colour)
        {
            Vector2 a = road.line[0], b = road.line[^1], dir = (b - a).normalized;
            float Trim(int on, Vector2 at)
            {
                if (on < 0) return 0f;
                var line = plan.roads[on].line;
                Vector2 along = dir;
                float best = float.MaxValue;
                for (int i = 1; i < line.Count; i++)
                {
                    float distance = Distance(at, line[i - 1], line[i]);
                    if (distance < best) (best, along) = (distance, (line[i] - line[i - 1]).normalized);
                }
                // past the rounded corners, where the kerbs run straight
                return plan.roads[on].Half / Mathf.Max(0.4f, Mathf.Abs(Cross(dir, along))) + 3.5f;
            }
            a += dir * Trim(road.onStart, a);
            b -= dir * Trim(road.onEnd, b);
            float length = Vector2.Distance(a, b);
            if (length < 2f || Vector2.Dot(b - a, dir) < 0f) return;
            Vector2 side = Left(dir) * road.Half;
            builder.Face(new[] { a - side, b - side, b + side, a + side }, AlleyHeight, colour);
            // pale bands of stone across it, the first and last closing the ends
            int bands = Mathf.Max(1, Mathf.RoundToInt(length / 7f));
            for (int i = 0; i <= bands; i++)
            {
                Vector2 at = Vector2.Lerp(a + dir * 0.3f, b - dir * 0.3f, i / (float)bands), half = dir * 0.3f;
                builder.Face(new[] { at - half - side, at + half - side, at + half + side, at - half + side }, AlleyHeight + 0.012f, Plaza);
            }
        }

        static void Paint(CityPlan plan, CityRoad road, Builder paint)
        {
            if (road.kind is not (RoadKind.Boulevard or RoadKind.Avenue or RoadKind.Street)) return;
            float length = road.Length;
            bool wide = road.kind == RoadKind.Boulevard;
            for (float s = 3f; s < length - 3f; s += wide ? 2f : 6f)
            {
                Vector2 p = At(road.line, s, out var dir);
                if (!Clear(plan, road, p, RoadSizes.Artery(road.kind) ? 10.5f : 1.5f)) continue;
                if (!wide)
                {
                    paint.Stripe(p, dir, 2.6f, 0.16f, PaintHeight, White);
                    continue;
                }
                Vector2 left = Left(dir);
                paint.Stripe(p + left * 0.2f, dir, 2.05f, 0.14f, PaintHeight, Yellow);
                paint.Stripe(p - left * 0.2f, dir, 2.05f, 0.14f, PaintHeight, Yellow);
                if ((int)(s * 0.5f) % 4 > 1) continue;
                paint.Stripe(p + left * road.Half * 0.5f, dir, 2.05f, 0.14f, PaintHeight, White);
                paint.Stripe(p - left * road.Half * 0.5f, dir, 2.05f, 0.14f, PaintHeight, White);
            }
            if (!RoadSizes.Artery(road.kind) || length < 45f) return;
            Zebra(plan, road, length, true, paint);
            Zebra(plan, road, length, false, paint);
        }

        static void Zebra(CityPlan plan, CityRoad road, float length, bool fromStart, Builder paint)
        {
            for (float s = 4f; s < length * 0.4f; s += 0.5f)
            {
                Vector2 p = At(road.line, fromStart ? s : length - s, out var dir), left = Left(dir);
                if (!Clear(plan, road, p, 5.5f)) continue;
                for (float x = -road.Half + 0.9f; x <= road.Half - 0.6f; x += 1.3f) paint.Stripe(p + left * x, dir, 3f, 0.62f, PaintHeight + 0.002f, White);
                // the stop line of those who come up to it, on their right
                Vector2 toward = fromStart ? -dir : dir, right = -Left(toward);
                paint.Stripe(p - toward * 3.2f + right * road.Half * 0.5f, toward, 0.45f, road.Half - 0.9f, PaintHeight + 0.002f, White);
                return;
            }
        }

        static bool Clear(CityPlan plan, CityRoad own, Vector2 p, float room)
        {
            if (plan.roundaboutRadius > 0f && Vector2.Distance(p, plan.roundabout) < plan.roundaboutRadius + room) return false;
            foreach (var road in plan.roads)
            {
                if (road == own || !RoadSizes.Drivable(road.kind)) continue;
                float r = road.Half + room;
                if (p.x < road.bounds.xMin - r || p.x > road.bounds.xMax + r || p.y < road.bounds.yMin - r || p.y > road.bounds.yMax + r) continue;
                if (Distance(p, road.line) < r) return false;
            }
            return true;
        }

        static void Island(CityPlan plan, Vector2 at, float radius, Action<Builder, string, CityGround, bool> add)
        {
            var ring = new List<Vector2>();
            for (int i = 0; i < 36; i++) ring.Add(at + new Vector2(Mathf.Cos(i * Mathf.PI / 18f), Mathf.Sin(i * Mathf.PI / 18f)) * radius);
            var top = Shrink(ring, Bevel);
            var inner = Shrink(ring, Mathf.Min(0.8f, radius * 0.25f));
            var kerb = new Builder(plan);
            kerb.Band(ring, 0f, top, KerbHeight, White);
            kerb.Band(top, KerbHeight, inner, KerbHeight, White);
            add(kerb, "IslandKerb", CityGround.Pavement, true);
            var green = new Builder(plan);
            green.Face(inner, KerbHeight, Grass);
            add(green, "Island", CityGround.Grass, true);
        }
    }
}
