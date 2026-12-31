using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    public enum CityGround { Asphalt, Pavement, Grass, Stone, Dirt }

    /// <summary>What a piece is drawn with: the palette, or a material that reads how far across and along its road a point is.</summary>
    public enum CityLook { Palette, Setts, Earth, Site, Ways }

    /// <summary>
    /// The city's ground. The land is one asphalt floor and every block a kerbed slab on it, so crossings of any shape come out
    /// clean: the street is what no block covers. Colours are cells of the city palette (Map Track Palette).
    /// </summary>
    public static class CityMeshBuilder
    {
        public const float KerbHeight = 0.12f, PlotHeight = 0.15f;
        /// <summary>What the wheels meet at a kerb: a ramp this wide (m), starting this far out in the gutter. About 18 degrees: gentle enough to ride
        /// up at speed, and still steep enough that the car knows it for a kerb and holds its lift (CarController.LimitKerbLaunch).</summary>
        public const float RampWidth = 0.36f, RampOut = 0.1f;
        const float Bevel = 0.14f, KerbWidth = 0.4f, PlotSkirt = 0.08f, AlleyHeight = 0.018f, PaintHeight = 0.034f, Tile = 24f, Step = 4f;

        static Vector2 Cell(int x, int y) => new((x + 0.5f) / 16f, (y + 0.5f) / 16f);

        static readonly Vector2 Asphalt = Cell(3, 10), Kerb = Cell(4, 11), Pavement = Cell(14, 11), Grass = Cell(6, 15), Plaza = Cell(11, 4),
            Yard = Cell(6, 11), Brick = Cell(12, 3), Joint = Cell(13, 1), WarmPavement = Cell(9, 5), White = Cell(15, 15), PoliceBlue = Cell(15, 3), Yellow = Cell(12, 8), Quay = Cell(14, 11),
            Earth = Cell(0, 8), Dug = Cell(2, 5), Turf = Cell(5, 15), Iron = Cell(3, 2), Bush = Cell(8, 15);

        /// <summary>A piece of ground as plain numbers, worked out on any thread; <see cref="Make"/> turns it into a mesh on the main one.</summary>
        public sealed class Piece
        {
            public string name;
            public List<Vector3> vertices, normals;
            public List<Vector2> uvs;
            public List<int> triangles;
            public CityGround ground;
            public bool collider;
            /// <summary>Only driven on, never drawn.</summary>
            public bool unseen;
            public CityLook look;
            /// <summary>Setts and earth only: metres in from the edge and from the middle line (UV2), and how solid it is (the colour's alpha).</summary>
            public List<Vector2> road;
            public List<Color32> colours;

            public Mesh Make()
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                if (look != CityLook.Palette)
                {
                    mesh.SetUVs(2, road);
                    mesh.SetColors(colours);
                }
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        sealed class Builder
        {
            /// <summary>Its piece is only driven on.</summary>
            public bool unseen;
            public readonly List<Vector3> vertices = new(), normals = new();
            public readonly List<Vector2> uvs = new();
            public readonly List<int> triangles = new();
            public readonly List<Vector2> road = new();
            public readonly List<Color32> colours = new();
            public readonly CityLook look;

            readonly CityPlan plan;
            /// <summary>Where the pavement comes down to the street: what is laid here bends with it, drawn and driven on alike.</summary>
            public List<Dip> dips;

            public Builder(CityPlan plan, CityLook look = CityLook.Palette) => (this.plan, this.look) = (plan, look);

            /// <summary>A pavement's face, cut along the edges of its dips so that it bends just there; the ways over it are laid in stone (<paramref name="ways"/>).</summary>
            public void Pavement(List<Vector2> poly, float lift, Vector2 colour, Builder ways = null)
            {
                var pieces = new List<(List<Vector2> poly, Dip way)> { (poly, null) };
                if (dips != null)
                    foreach (var dip in dips)
                    {
                        var cut = new List<(List<Vector2>, Dip)>();
                        foreach (var piece in pieces) cut.AddRange(dip.Cut(piece.poly, piece.way));
                        pieces = cut;
                    }
                foreach (var piece in pieces)
                {
                    if (piece.way == null || ways == null)
                    {
                        Face(piece.poly, lift, colour);
                        continue;
                    }
                    ways.Face(piece.poly, lift, Vector2.zero);
                    ways.Lay(piece.way.Stones);
                }
            }

            /// <summary>Every corner added since the last call: how far across and along its road, in from its edge, how solid.</summary>
            public void Lay(Func<Vector2, (float across, float along, float edge, float alpha)> at)
            {
                for (int i = road.Count; i < vertices.Count; i++)
                {
                    var (across, along, edge, alpha) = at(new Vector2(vertices[i].x, vertices[i].z));
                    uvs[i] = new Vector2(across, along);
                    road.Add(new Vector2(edge, across));
                    colours.Add(new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(alpha))));
                }
            }

            /// <summary>A road's surface along a line: half as wide as <paramref name="half"/>, fading over <paramref name="fade"/> at its edges (0: cut clean)
            /// and over <paramref name="ends"/> at both ends.</summary>
            public void Ribbon(List<Vector2> line, float half, float lift, float fade, float ends)
            {
                float length = Length(line), rim = fade > 0f ? Mathf.Min(fade, half * 0.7f) : Mathf.Min(0.6f, half * 0.4f);
                if (length < 1f) return;
                var stops = new List<float> { 0f };
                for (float s = Mathf.Min(0.6f, length * 0.2f); s < length - 0.6f; s += s < ends || s > length - ends - 1f ? 0.8f : 2.4f) stops.Add(s);
                stops.Add(Mathf.Max(stops[^1] + 0.05f, length - 0.6f));
                stops.Add(length);
                var middle = new List<Vector2>();
                foreach (float s in stops) middle.Add(CityGeometry.At(line, Mathf.Min(s, length - 0.001f), out _));
                var side = new List<Vector2>();
                for (int i = 0; i < middle.Count; i++)
                {
                    Vector2 a = middle[Mathf.Max(0, i - 1)], b = middle[Mathf.Min(middle.Count - 1, i + 1)];
                    side.Add(Left((b - a).normalized));
                }
                var lanes = fade > 0f ? new[] { -half, -half + rim, 0f, half - rim, half } : new[] { -half, 0f, half };
                for (int i = 1; i < middle.Count; i++)
                {
                    Vector2 a = middle[i - 1], b = middle[i], u = side[i - 1], v = side[i], along = b - a;
                    if (along.sqrMagnitude < 1e-5f) continue;
                    for (int k = 1; k < lanes.Length; k++)
                    {
                        Face(new[] { a + u * lanes[k - 1], b + v * lanes[k - 1], b + v * lanes[k], a + u * lanes[k] }, lift, Vector2.zero);
                        Lay(p =>
                        {
                            float t = Mathf.Clamp01(Vector2.Dot(p - a, along) / along.sqrMagnitude);
                            Vector2 at = Vector2.Lerp(a, b, t), l = Vector2.Lerp(u, v, t).normalized;
                            float across = Vector2.Dot(p - at, l), s = Mathf.Lerp(stops[i - 1], stops[i], t), end = Mathf.Min(s, length - s), edge = half - Mathf.Abs(across);
                            float alpha = (fade > 0f ? Mathf.Clamp01(edge / rim) : 1f) * (ends > 0f ? Mathf.Clamp01(end / ends) : 1f);
                            return (across, s, Mathf.Max(0f, ends > 0f ? edge : Mathf.Min(edge, end)), alpha);
                        });
                    }
                }
            }

            /// <summary>Bare ground round a point, its rim uneven and fading out.</summary>
            public void Spot(Vector2 at, float radius, float lift)
            {
                const int sides = 14;
                Vector2[] outer = new Vector2[sides], inner = new Vector2[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, wave = 0.93f + 0.13f * Mathf.PerlinNoise(at.x * 0.7f + Mathf.Cos(a) * 1.3f + 40f, at.y * 0.7f + Mathf.Sin(a) * 1.3f + 40f);
                    outer[i] = at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * wave);
                    inner[i] = at + (outer[i] - at) * (1f - Mathf.Min(1.5f, radius * 0.4f) / (radius * wave));
                }
                // no wheel tracks: its middle line is far off
                Face(inner, lift, Vector2.zero);
                Lay(p => (50f, p.y, 1.5f, 1f));
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    Vector2 a = inner[i], b = inner[j];
                    Face(new[] { outer[i], outer[j], b, a }, lift, Vector2.zero);
                    Lay(p => Mathf.Min(Distance(p, a, b), 1.5f) is var d ? (50f, p.y, 1.5f - d, 1f - d / 1.4f) : default);
                }
            }

            public bool Empty => triangles.Count == 0;

            Vector3 On(Vector2 p, float lift)
            {
                // what lies at the street's own height stays there
                if (dips != null && lift > 0f)
                    foreach (var dip in dips) lift += dip.Lift(p);
                return new Vector3(p.x, plan.Height(p) + lift, p.y);
            }

            Vector3 Up(Vector2 p)
            {
                if (dips != null)
                {
                    const float near = 0.12f;
                    float Y(Vector2 q) => On(q, KerbHeight).y;
                    return new Vector3(Y(p - Vector2.right * near) - Y(p + Vector2.right * near), 2f * near, Y(p - Vector2.up * near) - Y(p + Vector2.up * near)).normalized;
                }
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
                var t = poly.Count == 4 ? new List<int> { 0, 1, 2, 0, 2, 3 } : Triangulate(poly);
                Round(poly, t);
                // counter-clockwise on the plan is the wrong way round seen from above
                for (int i = 0; i < t.Count; i += 3) triangles.AddRange(new[] { first + t[i], first + t[i + 2], first + t[i + 1] });
            }

            /// <summary>A band between two lines of as many points, the first the outer (right-hand) one.</summary>
            public void Band(IReadOnlyList<Vector2> outer, float y0, IReadOnlyList<Vector2> inner, float y1, Vector2 colour, bool fromSea = false) =>
                Strip(outer, y0, inner, y1, colour, fromSea, true);

            public void Strip(IReadOnlyList<Vector2> outer, float y0, IReadOnlyList<Vector2> inner, float y1, Vector2 colour, bool fromSea = false, bool closed = false)
            {
                int n = outer.Count;
                for (int i = 0; i < (closed ? n : n - 1); i++)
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

            /// <summary>What wheels and bodies meet at a kerb: a ramp up to its top, and that top as far as <paramref name="inner"/> (m in from the kerb).</summary>
            public void Ramp(List<Vector2> kerb, float inner)
            {
                unseen = true;
                var top = Shrink(kerb, RampWidth - RampOut);
                Band(Shrink(kerb, -RampOut), -0.004f, top, KerbHeight, Kerb);
                if (inner > RampWidth - RampOut) Band(top, KerbHeight, Shrink(kerb, inner), KerbHeight, Kerb);
            }

            /// <summary>A line of paint along a straight, in short lengths that follow the hill.</summary>
            public void Line(Vector2 a, Vector2 b, float width, float y, Vector2 colour)
            {
                float length = Vector2.Distance(a, b);
                if (length < 0.05f) return;
                int n = Mathf.Max(1, Mathf.CeilToInt(length / 2.4f));
                for (int i = 0; i < n; i++) Stripe(Vector2.Lerp(a, b, (i + 0.5f) / n), (b - a) / length, length / n + 0.004f, width, y, colour);
            }

            /// <summary>An arrow on the road, its tail at <paramref name="at"/>; <paramref name="turn"/>: -1 also right, 1 also left, 0 only on.</summary>
            public void Arrow(Vector2 at, Vector2 along, int turn, float y, Vector2 colour)
            {
                Vector2 left = Left(along);
                Line(at, at + along * 2.9f, 0.2f, y, colour);
                void Head(Vector2 p, Vector2 d) => Patch(new[] { p - Left(d) * 0.42f, p + d * 1.15f, p + Left(d) * 0.42f }, y, colour);
                Head(at + along * 2.9f, along);
                if (turn == 0) return;
                Vector2 side = left * turn, bend = at + along * 1.1f;
                Line(bend, bend + side * 0.6f, 0.2f, y, colour);
                Head(bend + side * 0.55f, side);
            }

            /// <summary>The same in squares of the map, so what is behind the camera is not drawn.</summary>
            public IEnumerable<Builder> Parts(CityPlan of, float side)
            {
                var parts = new SortedDictionary<(int, int), (Builder builder, Dictionary<int, int> place)>();
                for (int i = 0; i < triangles.Count; i += 3)
                {
                    Vector3 p = vertices[triangles[i]];
                    var cell = (Mathf.FloorToInt(p.x / side), Mathf.FloorToInt(p.z / side));
                    if (!parts.TryGetValue(cell, out var part)) parts[cell] = part = (new Builder(of), new Dictionary<int, int>());
                    for (int k = 0; k < 3; k++)
                    {
                        int v = triangles[i + k];
                        if (!part.place.TryGetValue(v, out int at))
                        {
                            part.place[v] = at = part.builder.vertices.Count;
                            part.builder.vertices.Add(vertices[v]);
                            part.builder.normals.Add(normals[v]);
                            part.builder.uvs.Add(uvs[v]);
                        }
                        part.builder.triangles.Add(at);
                    }
                }
                foreach (var part in parts.Values) yield return part.builder;
            }

            public void Cone(Vector3 foot, float radius, float height, Vector2 colour)
            {
                const int sides = 5;
                int from = vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    var out1 = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(foot + out1 * radius);
                    vertices.Add(foot + Vector3.up * height);
                    for (int k = 0; k < 2; k++)
                    {
                        normals.Add((out1 * height + Vector3.up * radius).normalized);
                        uvs.Add(colour);
                    }
                    if (i < sides) triangles.AddRange(new[] { from + i * 2, from + i * 2 + 1, from + i * 2 + 2 });
                }
            }

            public void Disc(Vector2 at, float radius, float y, Vector2 colour)
            {
                var ring = new Vector2[10];
                for (int i = 0; i < 10; i++) ring[i] = at + new Vector2(Mathf.Cos(i * Mathf.PI / 5f), Mathf.Sin(i * Mathf.PI / 5f)) * radius;
                Patch(ring, y, colour);
            }

            public void Stripe(Vector2 at, Vector2 along, float length, float width, float y, Vector2 colour)
            {
                Vector2 a = along * (length * 0.5f), l = Left(along) * (width * 0.5f);
                Patch(new[] { at - a - l, at + a - l, at + a + l, at - a + l }, y, colour);
            }

        }

        /// <summary>A dropped kerb: over a way in the kerbstones go down almost to the street, the pavement slopes up from there to the plot's edge,
        /// and on both sides it is brought back to its own height. One function for what is seen and what is driven on.</summary>
        sealed class Dip
        {
            /// <summary>The kerb's height over the street there (above its paint, which reaches a little under the kerb), and how far the pavement takes to come down beside the way (m).</summary>
            const float Low = 0.04f, Flare = 1.3f, Under = 0.25f;
            /// <summary>The paler course along the stones' edges lies within this (m).</summary>
            const float Course = 0.5f;

            readonly Vector2 from, outward, side;
            readonly float half;
            // across the way, from edge to edge and over both flares: where the kerb or the plot's edge turns, and how far out each is there. Straight in between
            readonly List<float> across = new(), kerbs = new(), plots = new();

            Dip(CityBlock block, CityDriveway way)
            {
                (from, half) = (way.from, way.width * 0.5f);
                outward = (way.to - way.from).normalized;
                side = Left(outward);
                // where the ring's side towards the street is, u beside the way's middle: behind its start too, where the street runs past at a slant
                float Out(List<Vector2> ring, float u)
                {
                    float middle = Vector2.Dot(Leaves(ring, from, outward) - from, outward), best = float.PositiveInfinity;
                    for (int i = 0; i < ring.Count; i++)
                    {
                        Vector2 a = ring[i] - from - side * u, e = ring[(i + 1) % ring.Count] - ring[i];
                        float den = Cross(outward, e);
                        if (den < 1e-6f) continue; // in, not out
                        float t = Cross(a, e) / den, s = Cross(a, outward) / den;
                        if (s >= -1e-3f && s <= 1.001f && Mathf.Abs(t - middle) < Mathf.Abs(best - middle)) best = t;
                    }
                    return float.IsInfinity(best) ? middle : best;
                }
                across.AddRange(new[] { -half - Flare, -half, Course - half, half - Course, half, half + Flare });
                foreach (var ring in new[] { block.kerb, block.plot })
                    foreach (var p in ring)
                    {
                        float u = Vector2.Dot(p - from, side);
                        // the corners on the street's side; a round corner's points no closer than they matter
                        if (Mathf.Abs(u) < half + Flare && Mathf.Abs(Out(ring, u) - Vector2.Dot(p - from, outward)) < 0.02f && across.TrueForAll(o => Mathf.Abs(o - u) > 0.15f)) across.Add(u);
                    }
                across.Sort();
                foreach (float u in across)
                {
                    kerbs.Add(Out(block.kerb, u));
                    plots.Add(Out(block.plot, u));
                }
            }

            public static List<Dip> Of(CityPlan plan, CityBlock block)
            {
                List<Dip> dips = null;
                foreach (var way in plan.driveways)
                    if (way.dropped && block.plot.Count > 2 && Inside(block.plot, way.from)) (dips ??= new List<Dip>()).Add(new Dip(block, way));
                return dips;
            }

            float Along(List<float> outs, float u)
            {
                int i = 1;
                while (i < across.Count - 1 && u > across[i]) i++;
                return Mathf.Lerp(outs[i - 1], outs[i], (u - across[i - 1]) / (across[i] - across[i - 1]));
            }

            /// <summary>How much higher (lower: below 0) the pavement is at this point than the rest of it.</summary>
            public float Lift(Vector2 p)
            {
                float u = Vector2.Dot(p - from, side), share = Mathf.Clamp01((half + Flare - Mathf.Abs(u)) / Flare);
                if (share <= 0f) return 0f;
                float v = Vector2.Dot(p - from, outward), kerb = Along(kerbs, u), plot = Along(plots, u) - PlotSkirt;
                // under the plot it goes back to where it was, out of sight
                if (v <= plot) return share * (PlotHeight - 0.003f - KerbHeight) * Mathf.Clamp01((v - plot) / (Under - PlotSkirt) + 1f);
                return share * (Mathf.Lerp(Low, PlotHeight - 0.003f, (kerb - v) / Mathf.Max(0.1f, kerb - plot)) - KerbHeight);
            }

            Vector2 At(List<float> outs, float u) => from + side * u + outward * Along(outs, u);

            /// <summary>The polygon in parts along the lines where its height bends.</summary>
            public IEnumerable<(List<Vector2>, Dip)> Cut(List<Vector2> poly, Dip other)
            {
                static bool Any(List<Vector2> p) => p.Count > 2 && Area(p) > 1e-4f;
                float wide = half + Flare;
                foreach (var beside in new[] { LeftOf(poly, from + side * wide, outward), LeftOf(poly, from - side * wide, -outward) })
                    if (Any(beside)) yield return (beside, other);
                for (int i = 1; i < across.Count; i++)
                {
                    float a = across[i - 1], b = across[i];
                    var strip = LeftOf(LeftOf(poly, from + side * b, -outward), from + side * a, outward);
                    if (!Any(strip)) continue;
                    // from the plot outwards: the rest of the block, the bit under the plot's edge, the slope
                    Vector2 plot = At(plots, a), along = (At(plots, b) - plot).normalized;
                    Vector2 inner = plot - outward * Under, edge = plot - outward * PlotSkirt;
                    var rest = LeftOf(strip, inner, along);
                    if (Any(rest)) yield return (rest, other);
                    bool way = Mathf.Abs(a + b) * 0.5f < half;
                    var slope = LeftOf(strip, edge, -along);
                    foreach (var part in way ? new[] { LeftOf(LeftOf(strip, inner, -along), edge, along), LeftOf(slope, plot + outward * Course, along), LeftOf(slope, plot + outward * Course, -along) }
                                 : new[] { LeftOf(LeftOf(strip, inner, -along), edge, along), slope })
                        if (Any(part)) yield return (part, way ? this : other);
                }
            }

            /// <summary>The kerb line with a corner wherever its height bends.</summary>
            public List<Vector2> Marked(List<Vector2> kerb)
            {
                var ring = new List<Vector2>();
                for (int i = 0; i < kerb.Count; i++)
                {
                    Vector2 a = kerb[i], b = kerb[(i + 1) % kerb.Count];
                    ring.Add(a);
                    float ua = Vector2.Dot(a - from, side), ub = Vector2.Dot(b - from, side);
                    if (Mathf.Abs(ub - ua) < 1e-4f) continue;
                    var marks = new List<float>();
                    foreach (float u in across)
                        if ((u - ua) / (ub - ua) is > 0f and < 1f and var t && Vector2.Distance(a, b) * Mathf.Min(t, 1f - t) > 0.03f
                            // on the street's side of the block (the side itself may begin far behind the way, at a slant)
                            && Mathf.Abs(Vector2.Dot(Vector2.Lerp(a, b, t) - from, outward) - Along(kerbs, u)) < 0.3f) marks.Add(t);
                    marks.Sort();
                    foreach (float t in marks) ring.Add(Vector2.Lerp(a, b, t));
                }
                return ring;
            }

            /// <summary>How the stones lie at this point: across and along the way, in from its sides and its upper end (the kerb closes the lower one).</summary>
            public (float across, float along, float edge, float alpha) Stones(Vector2 p)
            {
                float u = Vector2.Dot(p - from, side), up = Vector2.Dot(p - from, outward) - Along(plots, u);
                // (4: between two of the stones' paler bands)
                return (u, up + 4f, Mathf.Clamp(Mathf.Min(half - Mathf.Abs(u), up), 0f, Course), 1f);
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
            parts.Add(add => Lots(plan, add));
            parts.Add(add => Gardens(plan, add));
            parts.Add(add => Hinterland(plan, add));

            var made = new List<Piece>[parts.Count];
            Parallel.For(0, parts.Count, new ParallelOptions { MaxDegreeOfParallelism = Mathf.Clamp(Environment.ProcessorCount / 2, 1, 4) }, i =>
            {
                var mine = made[i] = new List<Piece>();
                parts[i]((b, name, ground, collider) =>
                {
                    if (!b.Empty) mine.Add(new Piece { name = name, vertices = b.vertices, normals = b.normals, uvs = b.uvs, triangles = b.triangles, ground = ground, collider = collider, unseen = b.unseen,
                        look = b.look, road = b.road, colours = b.colours });
                });
            });
            var pieces = new List<Piece>();
            foreach (var some in made) pieces.AddRange(some);
            return pieces;
        }

        static void Streets(CityPlan plan, Action<Builder, string, CityGround, bool> add)
        {
            void Add(Builder builder, string name, CityGround ground, bool collider = true) => add(builder, name, ground, collider);
            var cobbled = plan.Cobbled();
            var stones = new Builder(plan, CityLook.Setts);
            foreach (var road in plan.roads)
            {
                if (road.kind != RoadKind.Alley && !cobbled.Contains(road.id)) continue;
                // up to the other street's stones where that is laid too, else past the rounded corners, where the kerbs run straight
                bool Laid(int id) => id >= 0 && cobbled.Contains(id);
                bool one = Laid(road.onStart), two = Laid(road.onEnd);
                stones.Ribbon(Between(plan, road, 3.5f, one, two), road.Half, AlleyHeight, 0f, 0f);
                if (one) Corners(plan, road, true, stones);
                if (two) Corners(plan, road, false, stones);
            }
            Add(stones, "Cobbles", CityGround.Stone);
            // the park's road: earth from kerb line to kerb line, crumbling into the asphalt it comes from
            foreach (var road in plan.roads)
                if (road.kind == RoadKind.Promenade)
                {
                    var earth = new Builder(plan, CityLook.Earth);
                    earth.Ribbon(Between(plan, road, 1.5f), road.Half + 0.12f, AlleyHeight, 0f, 3.5f);
                    Add(earth, "DirtRoad", CityGround.Dirt);
                }
            var trodden = new Builder(plan, CityLook.Earth);
            foreach (var trail in plan.trails) trodden.Ribbon(trail.line, trail.half + 0.25f, PlotHeight + 0.022f, 0.6f, 1.2f);
            foreach (var (at, radius) in plan.earths) trodden.Spot(at, radius, PlotHeight + 0.026f);
            Add(trodden, "Trails", CityGround.Dirt);
            foreach (var ring in plan.medians)
            {
                var kerb = new Builder(plan);
                var top = Shrink(ring, Bevel);
                var bed = Shrink(ring, 0.3f);
                kerb.Band(ring, 0f, top, KerbHeight, Kerb);
                kerb.Band(top, KerbHeight, bed, KerbHeight, Kerb);
                Add(kerb, "MedianKerb", CityGround.Pavement, false);
                var edge = new Builder(plan);
                edge.Ramp(ring, 0.3f);
                Add(edge, "MedianEdge", CityGround.Pavement);
                var green = new Builder(plan);
                green.Face(bed, KerbHeight, Grass);
                Add(green, "Median", CityGround.Grass);
            }
            var paint = new Builder(plan);
            foreach (var road in plan.roads)
                if (!cobbled.Contains(road.id)) Paint(plan, road, paint);
            for (int i = 0; i < plan.junctions.Count; i++) BoxJunction(plan, i, paint);
            foreach (var part in paint.Parts(plan, 200f)) Add(part, "Paint", CityGround.Asphalt, false);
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
            var dips = Dip.Of(plan, block);
            var line = block.kerb;
            if (dips != null)
                foreach (var dip in dips) line = dip.Marked(line);
            var kerb = Dense(line);
            var top = Shrink(kerb, Bevel);
            var inner = Shrink(kerb, KerbWidth);
            var slab = new Builder(plan) { dips = dips };
            var ways = new Builder(plan, CityLook.Ways) { dips = dips };
            slab.Band(kerb, 0f, top, KerbHeight, Kerb);
            slab.Band(top, KerbHeight, inner, KerbHeight, Kerb);
            slab.Pavement(inner, KerbHeight, block.kind switch
            {
                BlockKind.Market or BlockKind.Bazaar or BlockKind.Square => WarmPavement,
                BlockKind.Villas => Cell(10, 3),
                _ => Pavement,
            }, ways);
            add(slab, $"Pavement_{index:000}", CityGround.Pavement, false);
            add(ways, $"WaysIn_{index:000}", CityGround.Pavement, false);
            var solid = new Builder(plan) { dips = dips };
            solid.Ramp(kerb, 0f);
            solid.Pavement(Shrink(kerb, RampWidth - RampOut), KerbHeight, Kerb);
            add(solid, $"PavementEdge_{index:000}", CityGround.Pavement, true);
            if (block.plot.Count < 3) return;
            if (block.kind == BlockKind.Shore) ShoreWalk(plan, block, index, add);

            var (colour, ground) = block.kind switch
            {
                BlockKind.Shore or BlockKind.Park or BlockKind.Villas => (Grass, CityGround.Grass),
                // homes stand on paving, their planting in beds and in the middle of the block (Gardens)
                BlockKind.Housing => (Plaza, CityGround.Stone),
                BlockKind.Outside => (Pavement, CityGround.Pavement),
                BlockKind.Market or BlockKind.School => (Plaza, CityGround.Stone),
                BlockKind.Police or BlockKind.Hideout or BlockKind.Petrol => (Asphalt, CityGround.Asphalt),
                BlockKind.Square or BlockKind.Bazaar or BlockKind.Mosque => (Plaza, CityGround.Stone),
                BlockKind.CarPark => (Asphalt, CityGround.Asphalt),
                BlockKind.Site => (Earth, CityGround.Dirt),
                BlockKind.Pitch => (Grass, CityGround.Grass),
                _ => (Yard, CityGround.Pavement),
            };
            var plot = new Builder(plan, block.kind == BlockKind.Site ? CityLook.Site : CityLook.Palette);
            var rim = Dense(block.plot);
            var bed = Shrink(rim, PlotSkirt);
            plot.Band(rim, KerbHeight - 0.002f, bed, PlotHeight, colour);
            plot.Face(bed, PlotHeight, colour);
            if (plot.look == CityLook.Site)
            {
                // ruts where the lorries go through, loose ground beside them
                int lane = plan.tracks.FindIndex(t => Inside(block.plot, (t.from + t.to) * 0.5f));
                Vector2 from = lane < 0 ? Vector2.one * 1e4f : plan.tracks[lane].from, on = lane < 0 ? Vector2.up : (plan.tracks[lane].to - from).normalized, side = Left(on);
                plot.Lay(p => (Vector2.Dot(p - from, side), Vector2.Dot(p - from, on), 2.4f, 1f));
            }
            add(plot, $"{block.kind}_{index:000}", ground, true);
        }

        // the walk along the water: grey paving between two lines of brick, a brick band every few metres
        static void ShoreWalk(CityPlan plan, CityBlock block, int index, Action<Builder, string, CityGround, bool> add)
        {
            var walk = new Builder(plan);
            const float y = KerbHeight + 0.012f;
            foreach (var line in plan.shore)
            {
                float length = Length(line);
                Vector2 On(float s, float z, out Vector2 dir)
                {
                    Vector2 p = At(line, Mathf.Clamp(s, 0.01f, length - 0.01f), out dir), inward = Left(dir);
                    if (!Inside(plan.land, p + inward * 3f)) inward = -inward;
                    return p + inward * z;
                }
                bool Here(Vector2 p) => Inside(block.kerb, p) && !Inside(block.plot, p);
                int k = 0;
                for (float s = 1f; s < length - 2f; s += 2f, k++)
                {
                    if (!Here(On(s, 2.6f, out var dir)) || !Here(On(s + 2f, 2.6f, out _))) continue;
                    foreach (float z in new[] { 1.05f, 4.35f }) walk.Line(On(s, z, out _), On(s + 2f, z, out _), 0.4f, y, Brick);
                    if (k % 4 == 0) walk.Line(On(s, 1.25f, out _), On(s, 4.15f, out _), 0.8f, y, Brick);
                    else walk.Line(On(s, 1.25f, out _), On(s, 4.15f, out _), 0.06f, y, Joint);
                }
            }
            add(walk, $"ShoreWalk_{index:000}", CityGround.Pavement, false);
        }

        /// <summary>What is laid over the plots round the houses: paths to doors, beds, the green middles.</summary>
        static void Gardens(CityPlan plan, Action<Builder, string, CityGround, bool> add)
        {
            var laid = new Builder(plan);
            foreach (var bed in plan.beds)
            {
                laid.Face(bed, PlotHeight + 0.012f, Kerb);
                laid.Face(Shrink(bed, 0.14f), PlotHeight + 0.03f, Dug);
            }
            foreach (var apron in plan.aprons) laid.Face(apron, PlotHeight + 0.014f, WarmPavement);
            foreach (var green in plan.greens)
            {
                laid.Face(green, PlotHeight + 0.012f, Kerb);
                laid.Face(Shrink(green, 0.25f), PlotHeight + 0.03f, Grass);
            }
            foreach (var way in plan.walks)
            {
                Vector2 dir = way.to - way.from;
                float length = dir.magnitude;
                if (length < 0.4f) continue;
                dir /= length;
                Vector2 side = Left(dir) * (way.width * 0.5f);
                laid.Face(new[] { way.from - side, way.to - side, way.to + side, way.from + side }, PlotHeight + 0.036f, WarmPavement);
                for (float s = 0.6f; s < length; s += 0.8f) laid.Line(way.from + dir * s - side, way.from + dir * s + side, 0.05f, PlotHeight + 0.046f, Joint);
            }
            foreach (var part in laid.Parts(plan, 120f)) add(part, "Gardens", CityGround.Pavement, false);
        }

        /// <summary>Lots' paint and what lies over the pavement: stalls, ways in, pitches, dug-up road.</summary>
        static void Lots(CityPlan plan, Action<Builder, string, CityGround, bool> add)
        {
            var ways = new Builder(plan);
            var paint = new Builder(plan);
            foreach (var way in plan.driveways)
            {
                Vector2 dir = (way.to - way.from).normalized, side = Left(dir) * (way.width * 0.5f);
                if (!way.dropped) ways.Face(way.corners ?? new[] { way.from - side, way.to - side, way.to + side, way.from + side }, KerbHeight + 0.014f, Asphalt);
                Vector2 middle = (way.from + way.to) * 0.5f;
                if (way.width < 8f || Vector2.Distance(way.from, way.to) < 1.5f) continue;
                // in on the right, out on the left
                paint.Arrow(way.from - dir * 6.4f + side * 0.55f + dir * 2.2f, -dir, 0, PlotHeight + 0.016f, White);
                if (!way.dropped) paint.Line(middle - dir * 0.8f, middle + dir * 0.8f, 0.14f, KerbHeight + 0.03f, White);
            }
            add(ways, "Driveways", CityGround.Asphalt, false);
            foreach (var stall in plan.stalls)
            {
                Vector2 side = Left(stall.front);
                if (stall.kerb != Vector2.zero)
                {
                    // a bay at the kerb: its street side dashed by the next one's corner marks
                    foreach (float end in new[] { -2.95f, 2.95f })
                    {
                        Vector2 p = stall.at + stall.front * end;
                        paint.Line(p + stall.kerb * 1.1f, p - stall.kerb * 1.15f, 0.12f, PaintHeight, White);
                        paint.Line(p - stall.kerb * 1.15f, p - stall.kerb * 1.15f - stall.front * (Mathf.Sign(end) * 0.8f), 0.12f, PaintHeight, White);
                    }
                    continue;
                }
                if (stall.side != CitySide.None)
                {
                    // a base's row: closed at the back, the police's on blue
                    Vector2 back = stall.at - stall.front * 2.8f, nose = stall.at + stall.front * 2.8f, wide = side * 1.7f;
                    if (stall.side == CitySide.Police) paint.Face(new[] { back - wide, nose - wide, nose + wide, back + wide }, PlotHeight + 0.01f, PoliceBlue);
                    foreach (float w in new[] { -1f, 1f }) paint.Line(back + wide * w, nose + wide * w, 0.16f, PlotHeight + 0.018f, White);
                    paint.Line(back - wide, back + wide, 0.16f, PlotHeight + 0.018f, White);
                    continue;
                }
                foreach (float w in new[] { -1.45f, 1.45f }) paint.Line(stall.at + side * w - stall.front * 2.5f, stall.at + side * w + stall.front * 2.5f, 0.13f, PlotHeight + 0.016f, White);
            }
            foreach (var field in plan.pitches)
            {
                var turf = new Builder(plan);
                Vector2 a = field[0], along = field[1] - field[0], up = field[3] - field[0];
                // a paved strip under the wire, and the turf mown in bands
                Vector2 u1 = along.normalized * 1.9f, v1 = up.normalized * 1.9f;
                var strip = new Builder(plan);
                // only round the turf: under it, it came through on a slope
                Vector2 b = a + along, c1 = b + up, d = a + up;
                strip.Face(new[] { a - u1 - v1, b + u1 - v1, b + u1, a - u1 }, PlotHeight + 0.008f, Pavement);
                strip.Face(new[] { d - u1, c1 + u1, c1 + u1 + v1, d - u1 + v1 }, PlotHeight + 0.008f, Pavement);
                strip.Face(new[] { a - u1, a, d, d - u1 }, PlotHeight + 0.008f, Pavement);
                strip.Face(new[] { b, b + u1, c1 + u1, c1 }, PlotHeight + 0.008f, Pavement);
                add(strip, "PitchStrip", CityGround.Pavement, false);
                const int bands = 8;
                for (int i = 0; i < bands; i++)
                    turf.Face(new[] { a + along * (i / (float)bands), a + along * ((i + 1f) / bands), a + along * ((i + 1f) / bands) + up, a + along * (i / (float)bands) + up }, PlotHeight + 0.02f, i % 2 == 0 ? Grass : Turf);
                add(turf, "Pitch", CityGround.Grass, true);
                float y = PlotHeight + 0.036f;
                Vector2 A(float u, float v) => a + along * u + up * v;
                foreach (var (p, q) in new[] { (A(0f, 0f), A(1f, 0f)), (A(1f, 0f), A(1f, 1f)), (A(1f, 1f), A(0f, 1f)), (A(0f, 1f), A(0f, 0f)), (A(0.5f, 0f), A(0.5f, 1f)),
                             (A(0f, 0.22f), A(0.15f, 0.22f)), (A(0.15f, 0.22f), A(0.15f, 0.78f)), (A(0.15f, 0.78f), A(0f, 0.78f)),
                             (A(1f, 0.22f), A(0.85f, 0.22f)), (A(0.85f, 0.22f), A(0.85f, 0.78f)), (A(0.85f, 0.78f), A(1f, 0.78f)) }) paint.Line(p, q, 0.12f, y, White);
                Vector2 c = A(0.5f, 0.5f);
                float r = up.magnitude * 0.16f;
                for (int i = 0; i < 20; i++)
                {
                    float t0 = i * Mathf.PI / 10f, t1 = (i + 1) * Mathf.PI / 10f;
                    paint.Line(c + new Vector2(Mathf.Cos(t0), Mathf.Sin(t0)) * r, c + new Vector2(Mathf.Cos(t1), Mathf.Sin(t1)) * r, 0.12f, y, White);
                }
            }
            add(paint, "LotPaint", CityGround.Asphalt, false);
            var pits = new Builder(plan, CityLook.Site);
            foreach (var pit in plan.dug) pits.Face(pit, 0.022f, Earth);
            pits.Lay(p => (50f, p.x + p.y, 2.4f, 1f));
            add(pits, "Dug", CityGround.Dirt, false);
        }

        /// <summary>A street's middle line without what lies on the streets it ends on, <paramref name="more"/> m past their kerbs.</summary>
        static List<Vector2> Between(CityPlan plan, CityRoad road, float more, bool startLaid = false, bool endLaid = false)
        {
            float length = road.Length, from = 0f, to = length;
            bool Clear(float s, bool laid)
            {
                float past = laid ? 0.05f : more;
                Vector2 p = At(road.line, Mathf.Clamp(s, 0.01f, length - 0.01f), out var dir);
                foreach (var other in plan.roads)
                {
                    if (other == road || !RoadSizes.Drivable(other.kind) || Beyond(other.bounds, p, other.Half + past)) continue;
                    if (Distance(p, other.line) < other.Half + past) return false;
                }
                return true;
            }
            while (from < length * 0.5f && !Clear(from, startLaid)) from += 0.2f;
            while (to > length * 0.5f && !Clear(to, endLaid)) to -= 0.2f;
            var line = new List<Vector2>();
            if (to - from < 2f) return new List<Vector2> { road.line[0], road.line[0] };
            for (float s = from; s < to; s += 2f) line.Add(At(road.line, Mathf.Max(0.001f, s), out _));
            line.Add(At(road.line, Mathf.Min(to, length - 0.001f), out _));
            return line;
        }

        // the wedges beside a stone street's mouth, out to where the kerbs run straight; what lies under the pavements is never seen
        static void Corners(CityPlan plan, CityRoad road, bool start, Builder stones)
        {
            var on = plan.roads[start ? road.onStart : road.onEnd];
            float length = road.Length, s = 0f;
            Vector2 p = default, dir = default;
            for (; s < length * 0.5f; s += 0.2f)
            {
                p = At(road.line, Mathf.Clamp(start ? s : length - s, 0.01f, length - 0.01f), out dir);
                if (Distance(p, on.line) > on.Half - 0.3f) break;
            }
            if (!start) dir = -dir;
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 l = Left(dir) * side, a = p, b = p + l * (road.Half + 4.5f), c = b + dir * 4.5f, d = a + dir * 4.5f;
                // the street it opens on may run across at a slant
                Vector2 along = Vector2.zero;
                float near = float.MaxValue;
                for (int i = 1; i < on.line.Count; i++)
                {
                    float distance = Distance(p, on.line[i - 1], on.line[i]);
                    if (distance < near) (near, along) = (distance, (on.line[i] - on.line[i - 1]).normalized);
                }
                if (Vector2.Dot(along, l) < 0f) along = -along;
                if (Vector2.Dot(along, l) > 0.5f) b = a + along * ((road.Half + 4.5f) / Vector2.Dot(along, l));
                // a little way in under the other street, whose edge may meet this one at a slant
                (a, b) = (a - dir * 1.5f, b - dir * 1.5f);
                var poly = new List<Vector2> { a, b, c, d };
                if (Area(poly) < 0f) poly.Reverse();
                stones.Face(poly, AlleyHeight - 0.008f, Vector2.zero);
                stones.Lay(q => (Vector2.Dot(q - p, Left(dir)), Vector2.Dot(q - p, dir) + 1.2f, 3f, 1f));
            }
        }

        static void Paint(CityPlan plan, CityRoad road, Builder paint)
        {
            if (road.kind is not (RoadKind.Boulevard or RoadKind.Avenue or RoadKind.Street)) return;
            float length = road.Length;
            bool wide = road.kind == RoadKind.Boulevard, artery = RoadSizes.Artery(road.kind);
            CityCrosswalk one = plan.Crosswalk(road, true), two = plan.Crosswalk(road, false);
            // the lines stop at the stop line; for the last lengths before it nobody overtakes: they run on unbroken
            float from = one.s > 0f ? one.s + 3.2f : 3f, to = length - (two.s > 0f ? two.s + 3.2f : 3f), closed = artery ? 15f : 7f;
            for (float s = from + 1f; s < to; s += 2f)
            {
                Vector2 p = At(road.line, s, out var dir);
                if (!Clear(plan, road, p, artery ? 2.5f : 1.5f)) continue;
                bool solid = one.s > 0f && s < from + closed || two.s > 0f && s > to - closed;
                int beat = (int)(s * 0.5f) % 4;
                Vector2 left = Left(dir);
                if (!wide)
                {
                    if (solid || beat < 2) paint.Stripe(p, dir, 2.05f, 0.16f, PaintHeight, White);
                    continue;
                }
                paint.Stripe(p + left * 0.2f, dir, 2.05f, 0.14f, PaintHeight, Yellow);
                paint.Stripe(p - left * 0.2f, dir, 2.05f, 0.14f, PaintHeight, Yellow);
                foreach (float side in new[] { -1f, 1f })
                {
                    // each half of it has its own way: unbroken only before its own stop line
                    bool mine = side < 0f ? two.s > 0f && s > to - closed : one.s > 0f && s < from + closed;
                    if (mine || beat < 2) paint.Stripe(p + left * (side * road.Half * 0.5f), dir, 2.05f, 0.14f, PaintHeight, White);
                }
            }
            foreach (var walk in new[] { one, two })
            {
                if (walk.s <= 0f) continue;
                Vector2 toward = walk.toward, right = -Left(toward);
                for (float x = -road.Half + 0.75f; x <= road.Half - 0.5f; x += 1.2f) paint.Stripe(walk.at + right * x, toward, 3f, 0.6f, PaintHeight + 0.002f, White);
                Vector2 stop = walk.at - toward * 2.7f;
                if (artery) paint.Stripe(stop + right * road.Half * 0.5f, toward, 0.45f, road.Half - 0.5f, PaintHeight + 0.002f, White);
                // a side street's: teeth that point at the one who has to wait
                else
                    for (float x = 0.5f; x < road.Half - 0.3f; x += 0.75f)
                    {
                        Vector2 p = stop + right * x;
                        paint.Stripe(p, toward, 0.4f, 0.42f, PaintHeight + 0.002f, White);
                    }
                if (!walk.lights || length < 46f) continue;
                Vector2 tail = At(road.line, walk.fromStart ? walk.s + 12f : length - walk.s - 12f, out var way), on = walk.fromStart ? -way : way, side1 = -Left(on);
                if (wide)
                {
                    paint.Arrow(tail + side1 * road.Half * 0.26f, on, 1, PaintHeight, White);
                    paint.Arrow(tail + side1 * road.Half * 0.75f, on, -1, PaintHeight, White);
                }
                else paint.Arrow(tail + side1 * 2.1f, on, 0, PaintHeight, White);
            }
            // drains and covers, off the middle where wheels do not run
            for (float s = 17f; s < length - 12f; s += 37f)
            {
                Vector2 p = At(road.line, s, out var dir) + Left(dir) * (road.Half * (((int)s + road.id) % 2 == 0 ? 0.42f : -0.42f));
                if (!Clear(plan, road, p, 3f)) continue;
                paint.Disc(p, 0.42f, PaintHeight - 0.004f, Cell(6, 7));
                paint.Disc(p, 0.34f, PaintHeight, Iron);
            }
        }

        /// <summary>Yellow hatching over the middle of a crossing with lights: keep it clear.</summary>
        static void BoxJunction(CityPlan plan, int junction, Builder paint)
        {
            var ring = new List<Vector2>();
            Vector2 middle = plan.junctions[junction];
            foreach (var walk in plan.crosswalks)
            {
                if (walk.junction != junction) continue;
                var road = plan.roads[walk.road];
                Vector2 p = walk.at + walk.toward * 2.6f, side = Left(walk.toward) * (road.Half - 0.8f);
                ring.Add(p + side);
                ring.Add(p - side);
            }
            if (ring.Count < 6) return;
            ring.Sort((a, b) => Mathf.Atan2(a.y - middle.y, a.x - middle.x).CompareTo(Mathf.Atan2(b.y - middle.y, b.x - middle.x)));
            if (!Simple(ring)) return;
            const float gap = 3.2f, width = 0.17f;
            for (int i = 0; i < ring.Count; i++) paint.Line(ring[i], ring[(i + 1) % ring.Count], width, PaintHeight, Yellow);
            foreach (var dir in new[] { new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f) })
            {
                Vector2 step = Left(dir);
                for (float o = -40f; o <= 40f; o += gap)
                {
                    var cuts = new List<float>();
                    Vector2 a = middle + step * o;
                    for (int i = 0; i < ring.Count; i++)
                    {
                        Vector2 p = ring[i], e = ring[(i + 1) % ring.Count] - p;
                        float den = Cross(dir, e);
                        if (Mathf.Abs(den) < 1e-6f) continue;
                        float s = Cross(p - a, dir) / den;
                        if (s >= 0f && s < 1f) cuts.Add(Cross(p - a, e) / den);
                    }
                    cuts.Sort();
                    for (int i = 0; i + 1 < cuts.Count; i += 2) paint.Line(a + dir * cuts[i], a + dir * cuts[i + 1], width, PaintHeight - 0.003f, Yellow);
                }
            }
        }

        /// <summary>Green hills beyond the last houses, down to the water at both ends: the land does not stop where the town does.</summary>
        static void Hinterland(CityPlan plan, Action<Builder, string, CityGround, bool> add)
        {
            var edge = new List<Vector2>();
            foreach (var road in plan.roads)
                if (road.kind == RoadKind.Frame)
                    foreach (var p in road.line)
                        if (edge.Count == 0 || Vector2.Distance(edge[^1], p) > 0.05f) edge.Add(p);
            if (edge.Count < 3) return;
            var hills = new Builder(plan);
            float length = Length(edge);
            int n = Mathf.CeilToInt(length / 14f);
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = At(edge, length * i / n, out _);
                float end = Mathf.SmoothStep(0f, 1f, Mathf.Min(i, n - i) / 5f);
                for (int k = 0; k < Rise.Length; k++) hills.vertices.Add(HillAt(plan, p, k, end));
            }
            int rows = Rise.Length;
            var up = new Vector3[hills.vertices.Count];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < rows - 1; k++)
                {
                    int a = i * rows + k, b = a + 1, c = a + rows, d = c + 1;
                    foreach (var (x, y, z) in new[] { (a, b, c), (c, b, d) })
                    {
                        Vector3 normal = Vector3.Cross(hills.vertices[y] - hills.vertices[x], hills.vertices[z] - hills.vertices[x]);
                        bool flip = normal.y < 0f;
                        if (flip) normal = -normal;
                        hills.triangles.AddRange(flip ? new[] { x, z, y } : new[] { x, y, z });
                        up[x] += normal;
                        up[y] += normal;
                        up[z] += normal;
                    }
                }
            for (int i = 0; i < up.Length; i++)
            {
                hills.normals.Add(up[i].normalized);
                hills.uvs.Add(Grass);
            }
            // woods on them: far off, so all of it this one mesh
            var random = new System.Random(plan.roads.Count * 7919 + plan.blocks.Count);
            float R(float from, float to) => from + (to - from) * (float)random.NextDouble();
            for (int clump = 0; clump < 110; clump++)
            {
                float s = R(0.08f, 0.92f) * length, away = R(24f, 175f);
                for (int i = random.Next(3, 9); i > 0; i--)
                {
                    float along = Mathf.Clamp(s + R(-13f, 13f), 0f, length), out1 = away + R(-13f, 13f);
                    Vector2 p = At(edge, along, out _);
                    int k = 0;
                    while (k < rows - 2 && Rise[k + 1].out1 < out1) k++;
                    float end = Mathf.SmoothStep(0f, 1f, Mathf.Min(along, length - along) / length * n / 5f);
                    Vector3 foot = Vector3.Lerp(HillAt(plan, p, k, end), HillAt(plan, p, k + 1, end), Mathf.InverseLerp(Rise[k].out1, Rise[k + 1].out1, out1));
                    if (foot.y < 1f) continue;
                    float high = R(7f, 13f), wide = high * R(0.24f, 0.32f);
                    hills.Cone(foot, wide, high, Bush);
                }
            }
            foreach (var part in hills.Parts(plan, 330f)) add(part, "Hinterland", CityGround.Grass, false);
        }

        static readonly Vector2 HillsFrom = new(40f, 0f);
        static readonly (float out1, float up)[] Rise = { (0f, -0.1f), (10f, 0.6f), (30f, 5f), (60f, 14f), (100f, 25f), (150f, 33f), (210f, 30f), (290f, 14f), (380f, -6f) };

        /// <summary>A point of the hills: <paramref name="ring"/> steps out from the land's edge at <paramref name="p"/>.</summary>
        public static Vector3 HillAt(CityPlan plan, Vector2 p, int ring, float end)
        {
            Vector2 at = p + (p - HillsFrom).normalized * Rise[ring].out1;
            float rough = Mathf.PerlinNoise(at.x * 0.011f + 31.7f, at.y * 0.011f + 12.3f);
            float y = Mathf.Lerp(plan.Height(p), 0f, ring / (Rise.Length - 1f)) + Rise[ring].up * (0.45f + 1.1f * rough);
            return new Vector3(at.x, ring == 0 ? y : Mathf.Lerp(-5f, y, end), at.y);
        }

        public static int HillRings => Rise.Length;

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
            add(kerb, "IslandKerb", CityGround.Pavement, false);
            var edge = new Builder(plan);
            edge.Ramp(ring, Mathf.Min(0.8f, radius * 0.25f));
            add(edge, "IslandEdge", CityGround.Pavement, true);
            var green = new Builder(plan);
            green.Face(inner, KerbHeight, Grass);
            add(green, "Island", CityGround.Grass, true);
        }
    }
}
