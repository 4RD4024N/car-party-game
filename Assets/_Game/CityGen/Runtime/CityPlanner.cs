using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    /// <summary>
    /// Plans a city: the skeleton's arteries and shore close off areas, every area is divided by streets across its long side
    /// until the blocks have their district's size. A dividing street always ends on two others, so there are no dead ends.
    /// Only <see cref="System.Random"/> from the seed, a stream per stage.
    /// </summary>
    public static partial class CityPlanner
    {
        /// <summary>Two crossings on one street are never nearer than this (m); a street landing nearer lines up with the other.</summary>
        public const float CrossingGap = 20f;
        const float MinBlock = 620f, MinBlockWidth = 24f, ClosedAt = 1.5f;

        public static CityPlan Plan(CityDefinition definition, bool check = true)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var plan = new Planner(definition).Run(check);
            plan.milliseconds = watch.Elapsed.TotalMilliseconds;
            return plan;
        }

        sealed partial class Planner
        {
            readonly CityDefinition d;
            readonly CitySkeleton sk;
            readonly CityPlan plan = new();
            readonly Dictionary<string, CitySkeleton.Node> nodes = new();
            readonly System.Random rStreets, rOutside, rBuild, rProps, rLots;
            readonly List<(string a, string b, CityRoad road)> edges = new();

            public Planner(CityDefinition definition)
            {
                d = definition;
                sk = d.skeleton;
                rStreets = Stream(1);
                rBuild = Stream(2);
                rProps = Stream(3);
                rOutside = Stream(4);
                rLots = Stream(5);
            }

            System.Random Stream(int stage) => new(unchecked(d.seed * 486187739 + stage * 16777619 + 7));
            static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

            static float Gauss(System.Random r, float spread) =>
                spread * (float)(Math.Sqrt(-2.0 * Math.Log(1.0 - r.NextDouble())) * Math.Cos(2.0 * Math.PI * r.NextDouble()));

            public CityPlan Run(bool check)
            {
                plan.skeleton = sk;
                foreach (var node in sk.nodes) nodes[node.name] = node;
                using (BuildClock.Step("Arteries")) Arteries();
                using (BuildClock.Step("Areas and streets"))
                    foreach (var area in Areas()) Divide(area);
                using (BuildClock.Step("Blocks")) Blocks();
                using (BuildClock.Step("Specials"))
                {
                    Specials();
                    Pads();
                    Barriers();
                    Crosswalks();
                    Medians();
                    Islands();
                    Signs();
                }
                using (BuildClock.Step("Block fill"))
                    foreach (var block in plan.blocks) Fill(block);
                using (BuildClock.Step("Street life")) StreetLife();
                using (BuildClock.Step("Parked")) Parked();
                foreach (var set in sk.sets)
                    plan.props.Add(new CityProp { kind = set.kind, at = set.at, front = set.front.normalized, lift = set.foot, afloat = set.foot > -100f, height = Size(set.kind).y });
                foreach (var fence in sk.fences) plan.walls.Add(new CityWall { from = fence.from, to = fence.to, height = 2f, thickness = 0.5f });
                if (check) Check();
                return plan;
            }

            // ---------- arteries and the areas between them ----------

            void Arteries()
            {
                var uses = new Dictionary<string, int>();
                foreach (var road in sk.roads)
                    foreach (var name in road.through.Split(' ', StringSplitOptions.RemoveEmptyEntries)) uses[name] = uses.GetValueOrDefault(name) + 1;
                foreach (var road in sk.roads)
                {
                    var names = road.through.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    var points = names.Select(n => new Vector3(nodes[n].at.x, 0f, nodes[n].at.y)).ToList();
                    var spline = new TrackSpline(points, false);
                    var line = new List<Vector2> { nodes[names[0]].at };
                    string start = names[0];
                    for (int i = 1; i < names.Length; i++)
                    {
                        int steps = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(points[i - 1], points[i]) / 4f));
                        if (road.kind == RoadKind.Frame) steps = 1;
                        for (int k = 1; k < steps; k++)
                        {
                            Vector3 p = spline.Evaluate(i - 1 + k / (float)steps);
                            line.Add(Cm(new Vector2(p.x, p.z)));
                        }
                        line.Add(nodes[names[i]].at);
                        if (uses[names[i]] < 2 && i < names.Length - 1) continue;
                        edges.Add((start, names[i], AddRoad(road.kind, line, nodes[start].outside || nodes[names[i]].outside)));
                        line = new List<Vector2> { nodes[names[i]].at };
                        start = names[i];
                    }
                }
                foreach (var pair in uses)
                    if (pair.Value > 1) plan.crossings.Add(nodes[pair.Key].at);
                if (nodes.TryGetValue(sk.roundabout ?? "", out var ring))
                    (plan.roundabout, plan.roundaboutRadius, plan.islandRadius) = (ring.at, sk.roundaboutRadius, sk.islandRadius);
            }

            // whole centimetres: the same number on every machine from here on
            static Vector2 Cm(Vector2 p) => new(Mathf.Round(p.x * 100f) / 100f, Mathf.Round(p.y * 100f) / 100f);

            CityRoad AddRoad(RoadKind kind, List<Vector2> line, bool outside)
            {
                var min = line[0];
                var max = line[0];
                foreach (var p in line)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                var road = new CityRoad { id = plan.roads.Count, kind = kind, line = line, outside = outside, bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y) };
                plan.roads.Add(road);
                return road;
            }

            sealed class Area2
            {
                public List<Vector2> poly = new();
                public List<int> sides = new();
                public BlockKind kind;
                public bool outside;
            }

            List<Area2> Areas()
            {
                var at = new Dictionary<string, List<(string to, int edge, bool forward, float angle)>>();
                void Leave(string from, string to, int edge, bool forward)
                {
                    var line = edges[edge].road.line;
                    Vector2 dir = forward ? line[1] - line[0] : line[^2] - line[^1];
                    if (!at.TryGetValue(from, out var list)) at[from] = list = new List<(string, int, bool, float)>();
                    list.Add((to, edge, forward, Mathf.Atan2(dir.y, dir.x)));
                }
                for (int e = 0; e < edges.Count; e++)
                {
                    Leave(edges[e].a, edges[e].b, e, true);
                    Leave(edges[e].b, edges[e].a, e, false);
                }

                var areas = new List<Area2>();
                var seen = new HashSet<(int, bool)>();
                for (int e0 = 0; e0 < edges.Count; e0++)
                    foreach (bool f0 in new[] { true, false })
                    {
                        if (seen.Contains((e0, f0))) continue;
                        var area = new Area2();
                        var names = new List<string>();
                        var walked = new List<(int edge, bool forward)>();
                        int e = e0;
                        bool f = f0;
                        while (seen.Add((e, f)))
                        {
                            walked.Add((e, f));
                            var edge = edges[e];
                            names.Add(f ? edge.a : edge.b);
                            var line = edge.road.line;
                            for (int i = 0; i < line.Count - 1; i++)
                            {
                                area.poly.Add(f ? line[i] : line[line.Count - 1 - i]);
                                area.sides.Add(edge.road.id);
                            }
                            // at the far end take the next one clockwise from where it came: keeps the area on the left
                            var leaving = at[f ? edge.b : edge.a];
                            int back = leaving.FindIndex(x => x.edge == e && x.forward == !f);
                            float from = leaving[back].angle, best = float.MaxValue;
                            int next = back;
                            for (int i = 0; i < leaving.Count; i++)
                            {
                                if (i == back) continue;
                                float turn = Mathf.Repeat(from - leaving[i].angle, Mathf.PI * 2f);
                                if (turn < best) (best, next) = (turn, i);
                            }
                            (e, f) = (leaving[next].edge, leaving[next].forward);
                        }
                        float size = Area(area.poly);
                        if (size < 0f)
                        {
                            // round the outside of everything: the land's outline, the other way about
                            for (int i = area.poly.Count - 1; i >= 0; i--) plan.land.Add(area.poly[i]);
                            continue;
                        }
                        bool shore = walked.Any(w => edges[w.edge].road.kind is RoadKind.Shore or RoadKind.Promenade);
                        area.outside = !shore && names.Any(n => nodes[n].outside);
                        area.kind = shore ? BlockKind.Shore : area.outside ? BlockKind.Outside : District(Centroid(area.poly));
                        areas.Add(area);
                    }
                foreach (var road in plan.roads)
                    if (road.kind == RoadKind.Shore) plan.shore.Add(road.line);
                return areas;
            }

            BlockKind District(Vector2 at)
            {
                var best = BlockKind.Housing;
                float near = float.MaxValue;
                foreach (var district in sk.districts)
                {
                    float distance = Vector2.Distance(district.at, at);
                    if (distance < near) (near, best) = (distance, district.kind);
                }
                return best;
            }

            // ---------- streets ----------

            void Divide(Area2 area, int level = 0)
            {
                Box(area.poly, out var axis, out float length, out _);
                if (area.kind == BlockKind.Shore || Reserved(area) || Area(area.poly) < d.Target(area.kind) * R(area.outside ? rOutside : rStreets, 0.85f, 1.35f) || length < 46f || !Split(area, axis, length, level))
                    plan.blocks.Add(new CityBlock { kind = area.kind, outside = area.outside, middles = area.poly, sides = area.sides });
            }

            bool Reserved(Area2 area)
            {
                foreach (var special in sk.specials)
                    if (special.reserve > 0f && !area.outside && Area(area.poly) < special.reserve && Inside(area.poly, special.near)) return true;
                return false;
            }

            bool Split(Area2 area, Vector2 axis, float length, int level)
            {
                var random = area.outside ? rOutside : rStreets;
                Vector2 middle = Centroid(area.poly);
                float size = Area(area.poly);
                for (int tries = 0; tries < 260; tries++)
                {
                    Vector2 at = middle + axis * (length * R(random, -0.13f, 0.13f) * Mathf.Min(2.6f, 1f + tries / 40f));
                    float tilt = Gauss(random, 5f + Mathf.Min(tries, 120) * 0.22f) * Mathf.Deg2Rad;
                    Vector2 across = Left(axis);
                    across = new Vector2(across.x * Mathf.Cos(tilt) - across.y * Mathf.Sin(tilt), across.x * Mathf.Sin(tilt) + across.y * Mathf.Cos(tilt));
                    if (!Ends(area, at, across, tries > 24, out int i, out var p, out int j, out var q)) continue;

                    if (i > j) (i, p, j, q) = (j, q, i, p);
                    int id = plan.roads.Count;
                    var one = Half(area, i, p, j, q, id);
                    var two = Half(area, j, q, i, p, id);
                    float a = Area(one.poly), b = Area(two.poly);
                    if (Mathf.Abs(a + b - size) > 1f || Mathf.Min(a, b) < MinBlock) continue;
                    Box(one.poly, out _, out _, out float w1);
                    Box(two.poly, out _, out _, out float w2);
                    if (Mathf.Min(w1, w2) < MinBlockWidth) continue;

                    float span = Vector2.Distance(p, q);
                    var kind = span > 85f || (level < 2 && area.kind != BlockKind.Market) ? RoadKind.Street : RoadKind.Lane;
                    double roll = random.NextDouble();
                    if (area.kind == BlockKind.Market && level >= 2 && roll < 0.45 || area.kind == BlockKind.Housing && level >= 3 && roll < 0.3) kind = RoadKind.Alley;
                    // out there nobody drives: rather one block than two of which one has no room
                    if (area.outside && !(Holds(one, id, kind) && Holds(two, id, kind))) continue;
                    var road = AddRoad(kind, new List<Vector2> { p, q }, area.outside);
                    (road.onStart, road.onEnd) = (area.sides[i], area.sides[j]);
                    plan.crossings.Add(p);
                    plan.crossings.Add(q);
                    Divide(one, level + 1);
                    Divide(two, level + 1);
                    return true;
                }
                return false;
            }

            // whether pavements are left between its streets, the new one (id) among them
            bool Holds(Area2 half, int id, RoadKind kind)
            {
                var kerb = Inset(half.poly, half.sides, side => side == id ? RoadSizes.Half(kind) : plan.roads[side].Half, 4f);
                return kerb.Count > 2 && Simple(kerb);
            }

            // where a line across the area meets its sides, nearest the middle each way
            bool Ends(Area2 area, Vector2 at, Vector2 across, bool lineUp, out int i, out Vector2 p, out int j, out Vector2 q)
            {
                i = j = -1;
                p = q = default;
                float ahead = float.MaxValue, behind = float.MinValue;
                var poly = area.poly;
                for (int k = 0; k < poly.Count; k++)
                {
                    Vector2 a = poly[k], e = poly[(k + 1) % poly.Count] - a;
                    float den = Cross(e, across);
                    if (Mathf.Abs(den) < 1e-6f) continue;
                    float s = Cross(at - a, across) / den;
                    if (s < 0f || s >= 1f) continue;
                    Vector2 hit = a + e * s;
                    float t = Vector2.Dot(hit - at, across);
                    if (t > 0f && t < ahead) (ahead, i, p) = (t, k, hit);
                    if (t <= 0f && t > behind) (behind, j, q) = (t, k, hit);
                }
                if (i < 0 || j < 0 || i == j) return false;
                if (!Settle(area, ref i, ref p, lineUp) || !Settle(area, ref j, ref q, lineUp) || i == j) return false;
                Vector2 dir = q - p;
                float length = dir.magnitude;
                if (length < 24f) return false;
                dir /= length;
                foreach (int k in new[] { i, j })
                    if (Mathf.Abs(Vector2.Dot(dir, (poly[(k + 1) % poly.Count] - poly[k]).normalized)) > 0.8f) return false;
                // a lined-up end can pull the street out of a hollow side
                for (int s = 1; s < 8; s++)
                    if (!Inside(poly, Vector2.Lerp(p, q, s / 8f))) return false;
                return true;
            }

            bool Settle(Area2 area, ref int i, ref Vector2 p, bool lineUp)
            {
                p = Cm(p);
                var kind = plan.roads[area.sides[i]].kind;
                if (!RoadSizes.Drivable(kind)) return area.outside;
                // no scenery street opens onto a played one: houses close its far side, not a barrier at every corner
                if (area.outside && !plan.roads[area.sides[i]].outside) return false;
                int near = -1;
                float best = CrossingGap;
                for (int c = 0; c < plan.crossings.Count; c++)
                {
                    float distance = Vector2.Distance(plan.crossings[c], p);
                    if (distance < best) (best, near) = (distance, c);
                }
                if (near < 0) return true;
                if (!lineUp) return false;
                Vector2 other = plan.crossings[near];
                foreach (var c in plan.crossings)
                {
                    float distance = Vector2.Distance(c, other);
                    if (distance > 0.5f && distance < CrossingGap) return false;
                }
                for (int k = 0; k < area.poly.Count; k++)
                {
                    Vector2 a = area.poly[k], b = area.poly[(k + 1) % area.poly.Count];
                    if (Distance(other, a, b) > 0.05f || Vector2.Distance(other, b) < 0.05f) continue;
                    (i, p) = (k, other);
                    return true;
                }
                return false;
            }

            // from the new street's end p (on side i) round to q (on side j) and back over the street
            static Area2 Half(Area2 area, int i, Vector2 p, int j, Vector2 q, int street)
            {
                var half = new Area2 { kind = area.kind, outside = area.outside };
                int n = area.poly.Count;
                void Add(Vector2 at, int side)
                {
                    if (half.poly.Count > 0 && Vector2.Distance(half.poly[^1], at) < 0.02f)
                    {
                        half.sides[^1] = side;
                        return;
                    }
                    half.poly.Add(at);
                    half.sides.Add(side);
                }
                Add(p, area.sides[i]);
                for (int k = (i + 1) % n; ; k = (k + 1) % n)
                {
                    Add(area.poly[k], area.sides[k]);
                    if (k == j) break;
                }
                Add(q, street);
                return half;
            }

            // ---------- blocks ----------

            void Blocks()
            {
                foreach (var block in plan.blocks)
                {
                    float round = block.kind == BlockKind.Shore ? 6f : 4f;
                    List<Vector2> Plot(float corners) => Inset(block.middles, block.sides, id => plan.roads[id].Half + RoadSizes.Walk(plan.roads[id].kind), corners);
                    block.kerb = Inset(block.middles, block.sides, id => plan.roads[id].Half, round);
                    block.plot = Plot(1.5f);
                    // beside a narrow edge the plot's sharper corner would stick out over the kerb's rounder one and hang over the street: turned as wide as the kerb it cannot
                    if (Spills(block.plot, block.kerb)) block.plot = Plot(round);
                    if (plan.roundaboutRadius > 0f)
                    {
                        if (block.kerb.Count > 0) block.kerb = WithoutDisc(block.kerb, plan.roundabout, plan.roundaboutRadius);
                        if (block.plot.Count > 0) block.plot = WithoutDisc(block.plot, plan.roundabout, plan.roundaboutRadius + 3f);
                    }
                    if (block.kerb.Count > 0 && !Simple(block.kerb)) Problem(block, "kerb crosses itself");
                    if (block.plot.Count > 0 && !Simple(block.plot)) block.plot = new List<Vector2>();
                    if (block.kerb.Count == 0) Problem(block, "no room between its streets");
                }
            }

            /// <summary>Whether a plot reaches onto its kerbstones or past them.</summary>
            static bool Spills(List<Vector2> plot, List<Vector2> kerb)
            {
                if (plot.Count < 3 || kerb.Count < 3) return false;
                foreach (var p in plot)
                    if (!Inside(kerb, p) || Distance(p, kerb, true) < 0.2f) return true;
                return false;
            }

            void Problem(CityBlock block, string what)
            {
                Vector2 c = Centroid(block.middles);
                plan.problems.Add($"{block.kind} block at ({c.x:0}, {c.y:0}): {what}");
            }

            void Specials()
            {
                foreach (var special in sk.specials)
                {
                    CityBlock best = null;
                    float score = float.MaxValue;
                    foreach (var block in plan.blocks)
                    {
                        if (block.outside || block.kind is not (BlockKind.Housing or BlockKind.Market or BlockKind.Centre or BlockKind.Villas) || block.plot.Count < 3) continue;
                        float area = Area(block.plot), far = Vector2.Distance(Centroid(block.plot), special.near);
                        // a size that does not suit counts as distance: every city gets its police station
                        if (area < special.minArea) far += (special.minArea - area) * 0.4f;
                        if (area > special.maxArea) far += (area - special.maxArea) * 0.2f;
                        if (far < score) (score, best) = (far, block);
                    }
                    if (best != null) best.kind = special.kind;
                    else plan.problems.Add($"no block for {special.kind}");
                }
            }

            // every street that leaves the played ground is closed just past its pavement
            void Barriers()
            {
                foreach (var road in plan.roads)
                {
                    if (!road.outside || !RoadSizes.Drivable(road.kind)) continue;
                    if (road.onStart < 0)
                    {
                        var (a, b, _) = edges.Find(e => e.road == road);
                        if (!nodes[a].outside) Close(road, Clear(road, true), true);
                        if (!nodes[b].outside) Close(road, Clear(road, false), false);
                        continue;
                    }
                    if (OnPlayed(road.onStart)) Close(road, Clear(road, true), true);
                    if (OnPlayed(road.onEnd)) Close(road, Clear(road, false), false);
                }
            }

            bool OnPlayed(int id)
            {
                var road = plan.roads[id];
                return !road.outside && RoadSizes.Drivable(road.kind);
            }

            void Close(CityRoad road, float s, bool fromStart)
            {
                Vector2 at = At(road.line, fromStart ? s : road.Length - s, out var dir);
                var end = new CityBarrier { at = at, along = dir, inward = fromStart ? -dir : dir, width = (road.Half + RoadSizes.Walk(road.kind)) * 2f + 1f,
                    kind = plan.barriers.Count % 2 == 0 ? CityEnd.Police : CityEnd.RoadWorks };
                plan.barriers.Add(end);
                CloseOff(end, road);
            }

            /// <summary>How far from its end a road is clear of the others' pavements (m).</summary>
            float Clear(CityRoad road, bool fromStart)
            {
                float length = road.Length;
                for (float s = 3f; s < length * 0.5f; s += 1f)
                    if (Free(At(road.line, fromStart ? s : length - s, out _), road, o => o.Half + RoadSizes.Walk(o.kind) + ClosedAt)) return s;
                return length * 0.5f;
            }

            bool Free(Vector2 p, CityRoad own, Func<CityRoad, float> room)
            {
                if (plan.roundaboutRadius > 0f && Vector2.Distance(p, plan.roundabout) < plan.roundaboutRadius + 4f) return false;
                foreach (var road in plan.roads)
                {
                    if (road == own || !RoadSizes.Drivable(road.kind)) continue;
                    float r = room(road);
                    if (p.x < road.bounds.xMin - r || p.x > road.bounds.xMax + r || p.y < road.bounds.yMin - r || p.y > road.bounds.yMax + r) continue;
                    if (Distance(p, road.line) < r) return false;
                }
                return true;
            }

            // ---------- what stands on a block ----------

            readonly List<CityBuilding> standing = new();

            void Fill(CityBlock block)
            {
                if (block.plot.Count == 0) return;
                standing.Clear();
                switch (block.kind)
                {
                    case BlockKind.Shore: ShorePark(block); return;
                    case BlockKind.Park:
                        Middle(block, rProps.NextDouble() < 0.5 ? PropKind.Playground : PropKind.Gazebo);
                        Along(block, PropKind.Bench, 14f, 1.2f);
                        Trees(block, 80f, 3.5f);
                        return;
                    case BlockKind.Square:
                        Middle(block, PropKind.Fountain);
                        Along(block, PropKind.Bench, 11f, 1.5f);
                        Along(block, PropKind.Planter, 11f, 1.5f, 5.5f);
                        Along(block, PropKind.Parasol, 7f, 5f, 2f);
                        Trees(block, 150f, 4f);
                        return;
                    case BlockKind.Mosque:
                        One(block, d.kit ? d.kit.mosque : null);
                        Trees(block, 140f, 3f);
                        return;
                    case BlockKind.Petrol: One(block, d.kit ? d.kit.petrol : null); return;
                    case BlockKind.Bazaar: Kiosks(block); return;
                    case BlockKind.CarPark: CarPark(block); return;
                    case BlockKind.Pitch: Pitch(block); return;
                    case BlockKind.Site: Site(block); return;
                    case BlockKind.Police:
                        Base(block, d.kit ? d.kit.police : null, CitySide.Police);
                        return;
                    case BlockKind.Hideout:
                        Base(block, d.kit ? d.kit.hideout : null, CitySide.Robbers);
                        return;
                    case BlockKind.School:
                        One(block, d.kit ? d.kit.school : null);
                        Trees(block, 200f, 4f);
                        return;
                    default: Rows(block); return;
                }
            }

            void Rows(CityBlock block)
            {
                if (!d.kit) return;
                if (Area(block.plot) < 260f)
                {
                    // a corner left over between streets: a green spot, open all round
                    Middle(block, PropKind.Planter);
                    Trees(block, 70f, 2f);
                    return;
                }
                var choice = d.kit.buildings.Where(b => Array.IndexOf(b.rows, block.kind) >= 0).ToList();
                var corners = Corners(block.plot, 0.8f);
                int n = corners.Count;
                var rows = new List<(float from, float to)>[n];
                var back = SetBacks(block, corners);
                // the wide streets get the house fronts first, then the long sides
                foreach (int side in Enumerable.Range(0, n).OrderByDescending(i => Vector2.Distance(corners[i], corners[(i + 1) % n]) * (OnArtery(block, (corners[i] + corners[(i + 1) % n]) * 0.5f) ? 3f : 1f)))
                {
                    rows[side] = new List<(float, float)>();
                    Vector2 a = corners[side], along = corners[(side + 1) % n] - a;
                    float length = along.magnitude;
                    along /= length;
                    if (length < 7f) continue;
                    Vector2 inward = Left(along);
                    for (float s = 0.1f; s < length - 6f;)
                    {
                        var order = choice.OrderByDescending(b => Math.Pow(rBuild.NextDouble(), 1.0 / Math.Max(0.01f, b.weight))).ToList();
                        bool placed = false;
                        if (block.kind == BlockKind.Villas && rows[side].Count > 0 && s - rows[side][^1].to < 1f) s += R(rBuild, 2.5f, 6f);
                        foreach (var model in order)
                        {
                            float left = length - s, w = model.size.x * R(rBuild, 0.95f, 1.06f);
                            // the row's last house takes up what is left
                            if (left < w * 1.12f && left > w * 0.88f) w = left - 0.1f;
                            if (w > left) continue;
                            float height = model.size.y * (block.kind == BlockKind.Villas ? R(rBuild, 0.95f, 1.08f) : R(rBuild, 0.82f, 1.22f));
                            // a thin block: shallower houses, so both its streets have fronts
                            bool stands = false;
                            foreach (float depth in new[] { 1f, 0.8f, 0.64f })
                            {
                                var size = new Vector3(w, height, model.size.z * depth);
                                stands = Stand(block, model, a + along * (s + w * 0.5f) + inward * (back[side] + size.z * 0.5f), -inward, size);
                                if (stands || model.size.x > 14f) break;
                            }
                            if (!stands) continue;
                            rows[side].Add((s, s + w));
                            s += w + 0.05f;
                            placed = true;
                            break;
                        }
                        if (!placed) s += 0.5f;
                    }
                }
                // market and centre yards stay open: short cuts between the shops
                if (block.kind is BlockKind.Market or BlockKind.Centre)
                {
                    Terraces(block, corners, back);
                    Along(block, PropKind.Parasol, 5.5f, 2.2f, 0f, 7);
                    Along(block, PropKind.Planter, 9f, 1.2f, 3f, 6);
                    if (Area(block.plot) > 700f) Trees(block, 190f, 2f);
                    return;
                }
                float wall = block.kind == BlockKind.Villas ? 1.1f : R(rBuild, 1.5f, 2.2f);
                int look = rBuild.Next(1 << 16);
                // garden walls close the gaps, so nobody drives into a yard there is no way out of
                for (int side = 0; side < n; side++)
                {
                    if (back[side] > 1f)
                    {
                        FrontGarden(block, corners[side], corners[(side + 1) % n], back[side], look);
                        continue;
                    }
                    Vector2 a = corners[side], b = corners[(side + 1) % n], along = (b - a).normalized;
                    float s = 0f, length = Vector2.Distance(a, b);
                    foreach (var (from, to) in rows[side].Append((length, length)))
                    {
                        if (from - s > 0.4f)
                            plan.walls.Add(new CityWall { from = a + along * s + Left(along) * 0.3f, to = a + along * from + Left(along) * 0.3f, height = wall, thickness = 0.3f, look = look });
                        s = to;
                    }
                }
                Courtyard(block);
            }

            bool OnArtery(CityBlock block, Vector2 p)
            {
                int near = -1;
                float best = float.MaxValue;
                foreach (int id in block.sides.Distinct())
                {
                    float distance = Distance(p, plan.roads[id].line) - plan.roads[id].Half;
                    if (distance < best) (best, near) = (distance, id);
                }
                return near >= 0 && RoadSizes.Artery(plan.roads[near].kind);
            }

            void One(CityBlock block, CityKit.Building model)
            {
                if (model == null || !model.model) return;
                var corners = Corners(block.plot, 0.8f);
                // its back to the side farthest from the middle of the city: the yard opens towards the streets that matter
                var sides = Enumerable.Range(0, corners.Count).OrderByDescending(i => ((corners[i] + corners[(i + 1) % corners.Count]) * 0.5f - plan.roundabout).magnitude);
                foreach (float scale in new[] { 1f, 0.9f, 0.8f, 0.7f, 0.6f, 0.5f })
                    foreach (int i in sides)
                    {
                        Vector2 a = corners[i], along = corners[(i + 1) % corners.Count] - a;
                        float length = along.magnitude;
                        along /= length;
                        Vector3 size = model.size * scale;
                        for (float s = size.x * 0.5f; s <= length - size.x * 0.5f; s += 1f)
                            if (Stand(block, model, a + along * s + Left(along) * (0.5f + size.z * 0.5f), Left(along), size)) return;
                    }
                Problem(block, "its building does not fit");
            }

            static bool Holds(CityBlock block, Vector2 at, Vector2 front, Vector3 size)
            {
                Vector2 r = Left(front);
                // the plot's own line may bow in a little between its corners
                foreach (float x in new[] { -0.5f, 0f, 0.5f })
                    foreach (float z in new[] { -0.5f, 0f, 0.5f })
                    {
                        Vector2 p = at + r * (size.x * x) + front * (size.z * z);
                        if (!Inside(block.plot, p) && Distance(p, block.plot, true) > 0.9f) return false;
                    }
                return true;
            }

            bool Stand(CityBlock block, CityKit.Building model, Vector2 at, Vector2 front, Vector3 size)
            {
                Vector2 r = Left(front);
                if (!Holds(block, at, front, size)) return false;
                foreach (var other in standing)
                    if (Overlap(at, front, size, other)) return false;
                // the door is level with the pavement in front; on a slope the foundation fills what is under the rest
                float low = float.MaxValue, door = float.MinValue;
                foreach (float x in new[] { -0.5f, 0f, 0.5f })
                    foreach (float z in new[] { -0.5f, 0f, 0.5f })
                    {
                        float y = plan.Height(at + r * (size.x * x) + front * (size.z * z));
                        low = Mathf.Min(low, y);
                        if (z > 0.4f) door = Mathf.Max(door, y);
                    }
                var building = new CityBuilding
                {
                    model = model, at = at, front = front, size = size, outside = block.outside, floor = door, foundation = door - low + 0.6f, look = rBuild.Next(1 << 16),
                };
                standing.Add(building);
                plan.buildings.Add(building);
                return true;
            }

            static bool Overlap(Vector2 at, Vector2 front, Vector3 size, CityBuilding o)
            {
                Vector2 between = o.at - at;
                foreach (var axis in new[] { front, Left(front), o.front, Left(o.front) })
                {
                    float reach = Reach(axis, front, size) + Reach(axis, o.front, o.size);
                    if (Mathf.Abs(Vector2.Dot(between, axis)) > reach - 0.08f) return false;
                }
                return true;
            }

            static float Reach(Vector2 axis, Vector2 front, Vector3 size) =>
                Mathf.Abs(Vector2.Dot(axis, front)) * size.z * 0.5f + Mathf.Abs(Vector2.Dot(axis, Left(front))) * size.x * 0.5f;

            void Trees(CityBlock block, float perTree, float fromEdge)
            {
                var min = block.plot[0];
                var max = min;
                foreach (var p in block.plot)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                int want = Mathf.RoundToInt(Area(block.plot) / perTree);
                var taken = new List<Vector2>();
                for (int tries = want * 8; tries > 0 && taken.Count < want; tries--)
                {
                    var p = new Vector2(R(rProps, min.x, max.x), R(rProps, min.y, max.y));
                    if (!Inside(block.plot, p) || Distance(p, block.plot, true) < fromEdge || taken.Any(t => Vector2.Distance(t, p) < 5f)) continue;
                    if (block.kind is BlockKind.Square or BlockKind.Park && Vector2.Distance(p, Centroid(block.plot)) < 9f) continue;
                    if (sk.sets.Any(set => set.foot <= -100f && Vector2.Distance(set.at, p) < 10f)) continue;
                    if (standing.Any(b => Overlap(p, Vector2.up, new Vector3(4f, 1f, 4f), b))) continue;
                    if (sk.fences.Any(f => Distance(p, f.from, f.to) < 3f)) continue;
                    // on a paved plot trees grow in its green middle
                    if (block.kind == BlockKind.Housing && !plan.greens.Any(g => Inside(g, p))) continue;
                    if (block.kind == BlockKind.Villas && plan.walks.Any(w => Distance(p, w.from, w.to) < 2.2f)) continue;
                    taken.Add(p);
                    bool leafy = block.kind is not BlockKind.Shore ? rProps.NextDouble() < 0.7 : rProps.NextDouble() < 0.3;
                    Prop(leafy ? PropKind.StreetTree : PropKind.Tree, p, Vector2.up, d.kit ? R(rProps, d.kit.treeHeight.x, d.kit.treeHeight.y) : 7f);
                }
            }

            void Kiosks(CityBlock block)
            {
                Box(block.plot, out var axis, out float length, out float width);
                Vector2 c = Centroid(block.plot), across = Left(axis);
                for (float x = -length * 0.5f + 6f; x < length * 0.5f - 4f; x += 9f)
                    for (float y = -width * 0.5f + 6f; y < width * 0.5f - 4f; y += 9f)
                    {
                        Vector2 p = c + axis * x + across * y;
                        if (Inside(block.plot, p) && Distance(p, block.plot, true) > 3.5f) Prop(PropKind.Kiosk, p, across, Size(PropKind.Kiosk).y);
                    }
            }

            Vector3 Size(PropKind kind) => d.kit && d.kit.Find(kind) != null ? d.kit.Find(kind).size : Vector3.one;

            void Middle(CityBlock block, PropKind kind)
            {
                Box(block.plot, out var axis, out _, out _);
                Vector2 c = Centroid(block.plot), front = Left(axis);
                Vector3 size = Size(kind);
                if (Inside(block.plot, c) && Distance(c, block.plot, true) > Mathf.Max(size.x, size.z) * 0.5f + 0.5f) Prop(kind, c, front, size.y);
                else if (kind == PropKind.Playground) Middle(block, PropKind.Gazebo);
            }

            // set out just inside the block's edge, looking in over it
            void Along(CityBlock block, PropKind kind, float every, float inside, float first = 0f, int most = 99)
            {
                var corners = Corners(block.plot, 0.8f);
                Vector3 size = Size(kind);
                for (int i = 0; i < corners.Count; i++)
                {
                    Vector2 a = corners[i], along = corners[(i + 1) % corners.Count] - a;
                    float length = along.magnitude;
                    along /= length;
                    for (float s = every * 0.5f + first; s < length - size.x * 0.6f && most > 0; s += every)
                    {
                        Vector2 p = a + along * s + Left(along) * inside;
                        if (Inside(block.plot, p) && !standing.Any(b => Overlap(p, Left(along), size + new Vector3(0.6f, 0f, 0.6f), b)))
                        {
                            Prop(kind, p, Left(along), size.y);
                            most--;
                        }
                    }
                }
            }

            void Medians()
            {
                const float half = 0.95f;
                foreach (var road in plan.roads)
                {
                    if (road.kind != RoadKind.Boulevard) continue;
                    float length = road.Length;
                    // never over a crossing on foot
                    float first = plan.Crosswalk(road, true).s + 2.6f, last = length - plan.Crosswalk(road, false).s - 2.6f;
                    var run = new List<(Vector2 p, Vector2 dir)>();
                    for (float s = 2f; ; s += 2f)
                    {
                        bool open = s < length - 2f;
                        Vector2 dir = default, p = open ? At(road.line, s, out dir) : default;
                        open = open && s > first && s < last && Free(p, road, o => o.Half + (RoadSizes.Artery(o.kind) ? 7.5f : 3f)) && !plan.barriers.Any(b => Vector2.Distance(b.at, p) < 3f);
                        if (open) run.Add((p, dir));
                        if (open) continue;
                        if (run.Count >= 8)
                        {
                            var ring = new List<Vector2>();
                            foreach (var (q, t) in run) ring.Add(q - Left(t) * half);
                            ring.Add(run[^1].p + run[^1].dir * half * 0.8f);
                            for (int i = run.Count - 1; i >= 0; i--) ring.Add(run[i].p + Left(run[i].dir) * half);
                            ring.Add(run[0].p - run[0].dir * half * 0.8f);
                            plan.medians.Add(ring);
                            // lamps only: a tree in the middle of the road hides it
                            for (int i = 5; i < run.Count - 1; i += 12) Prop(PropKind.LampDouble, run[i].p, Left(run[i].dir), Size(PropKind.LampDouble).y, CityMeshBuilder.KerbHeight);
                        }
                        run.Clear();
                        if (s >= length - 2f) break;
                    }
                }
            }

            // the middle of a wide crossing of arteries, with a good lane left all round it
            void Islands()
            {
                var kerbs = plan.blocks.Where(b => b.kerb.Count > 2).Select(b => b.kerb).Concat(plan.medians).Select(k => (line: k, box: Bounds(k))).ToList();
                foreach (var node in sk.nodes)
                {
                    if (node.outside || node.name == sk.roundabout || edges.Count(e => (e.a == node.name || e.b == node.name) && RoadSizes.Artery(e.road.kind)) < 3) continue;
                    Vector2 best = node.at;
                    float room = 0f;
                    for (float x = -9f; x <= 9f; x += 1.5f)
                        for (float y = -9f; y <= 9f; y += 1.5f)
                        {
                            Vector2 p = node.at + new Vector2(x, y);
                            float near = float.MaxValue;
                            foreach (var (line, box) in kerbs)
                            {
                                if (Beyond(box, p, near)) continue;
                                near = Mathf.Min(near, Distance(p, line, true));
                                if (near <= room) break;
                            }
                            if (near > room && !kerbs.Any(k => !Beyond(k.box, p, 0f) && Inside(k.line, p))) (room, best) = (near, p);
                        }
                    float radius = Mathf.Min(room - 7.2f, 4.5f);
                    if (radius < 3.4f || plan.junctions.Any(j => Vector2.Distance(j, node.at) < 1f) || plan.barriers.Any(b => Vector2.Distance(b.at, best) < radius + 9f)) continue;
                    plan.islands.Add((best, radius));
                    Prop(PropKind.LampDouble, best, Vector2.up, Size(PropKind.LampDouble).y, CityMeshBuilder.KerbHeight);
                }
                if (plan.roundaboutRadius > 0f)
                {
                    Prop(PropKind.Fountain, plan.roundabout, Vector2.up, Size(PropKind.Fountain).y, CityMeshBuilder.KerbHeight);
                    // low planting round it, in four beds
                    float ring = (Size(PropKind.Fountain).x * 0.5f + plan.islandRadius) * 0.5f;
                    for (int i = 0; i < 12 && plan.islandRadius > 7f; i++)
                    {
                        float a = (i / 3 * 90f + 45f + (i % 3 - 1) * 15f) * Mathf.Deg2Rad;
                        // added without the common dice: the rest of the city stays as it was
                        plan.props.Add(new CityProp { kind = PropKind.Bush, at = plan.roundabout + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ring, front = Vector2.up, height = i % 3 == 1 ? 0.95f : 0.75f, variant = i * 37 + i % 3, lift = CityMeshBuilder.KerbHeight });
                    }
                }
            }

            // what stands on the pavements: lamps and trees by turns at the kerb, the rest against the houses
            void StreetLife()
            {
                foreach (int id in plan.Cobbled())
                {
                    var road = plan.roads[id];
                    for (float s = 9f; s < road.Length - 7f; s += 13f)
                    {
                        Vector2 p = At(road.line, s, out var dir);
                        if (Free(p, road, o => o.Half + 5f)) Prop(PropKind.Lanterns, p, dir, Size(PropKind.Lanterns).y, 5.6f);
                    }
                }
                foreach (var road in plan.roads)
                {
                    if (!RoadSizes.Drivable(road.kind) || road.kind is RoadKind.Alley or RoadKind.Lane) continue;
                    float length = road.Length, walk = RoadSizes.Walk(road.kind);
                    bool artery = RoadSizes.Artery(road.kind), leafy = artery && rProps.NextDouble() < 0.75;
                    foreach (float side in new[] { -1f, 1f })
                    {
                        int slot = rProps.Next(4);
                        for (float s = R(rProps, 5f, 10f); s < length - 5f; s += road.kind == RoadKind.Street ? 13f : 8f, slot++)
                        {
                            Vector2 p = At(road.line, s, out var dir), out1 = Left(dir) * side;
                            Vector2 kerb = p + out1 * (road.Half + 0.7f), wall = p + out1 * (road.Half + walk - 0.7f);
                            if (!Free(kerb, road, o => o.Half + 2.5f) || posts.Any(q => Vector2.Distance(q, kerb) < 2.6f) || plan.driveways.Any(w => Distance(kerb, w.from, w.to) < w.width * 0.5f + 1.6f)) continue;
                            // where a corner is rounded off the kerb has already turned away
                            if (!plan.blocks.Any(b => b.kerb.Count > 2 && Inside(b.kerb, kerb) && Distance(kerb, b.kerb, true) > 0.45f)) continue;
                            if (slot % 3 == 0)
                            {
                                if (!road.outside || slot % 2 == 0) Prop(PropKind.Lamp, kerb, -out1, Size(PropKind.Lamp).y, CityMeshBuilder.KerbHeight);
                                continue;
                            }
                            if (road.outside) continue;
                            if (road.kind == RoadKind.Promenade) continue;
                            if (leafy && slot % 3 == 1)
                            {
                                Prop(PropKind.StreetTree, kerb, -out1, R(rProps, 5f, 7f), CityMeshBuilder.KerbHeight);
                                continue;
                            }
                            double roll = rProps.NextDouble();
                            if (!artery)
                            {
                                if (roll < 0.22) Prop(PropKind.Dumpster, wall, -out1, Size(PropKind.Dumpster).y, CityMeshBuilder.KerbHeight);
                                else if (roll < 0.32) Prop(PropKind.Hydrant, kerb, -out1, Size(PropKind.Hydrant).y, CityMeshBuilder.KerbHeight);
                                continue;
                            }
                            var kind = roll < 0.3 ? PropKind.Bench : roll < 0.45 ? PropKind.Planter : roll < 0.55 ? PropKind.Hydrant : roll < 0.64 ? PropKind.Simit : roll < 0.74 ? PropKind.BusStop : PropKind.Lamp;
                            if (kind == PropKind.Lamp) continue;
                            if (kind != PropKind.Hydrant && seats.Any(q => Vector2.Distance(q, wall) < (kind == PropKind.BusStop ? 4.5f : 2.8f))) continue;
                            if (kind == PropKind.BusStop) wall = p + out1 * (road.Half + walk - 0.9f);
                            Prop(kind, kind == PropKind.Hydrant ? kerb : wall, -out1, Size(kind).y, CityMeshBuilder.KerbHeight);
                        }
                    }
                }
                Bollards();
            }

            // cars left at the kerb, a few in a row, never near a crossing; and in the car parks
            void Parked()
            {
                foreach (var road in plan.roads)
                {
                    if (road.kind is not (RoadKind.Avenue or RoadKind.Street) || plan.CobbledRoads.Contains(road.id)) continue;
                    float length = road.Length, side = rProps.NextDouble() < 0.5 ? 1f : -1f;
                    float first = Mathf.Max(10f, plan.Crosswalk(road, true).s + 9f), last = length - Mathf.Max(10f, plan.Crosswalk(road, false).s + 9f);
                    float s = first + R(rProps, 0f, 8f);
                    while (s < last)
                    {
                        int row = rProps.Next(3, road.outside ? 4 : 8);
                        for (int i = 0; i < row && s < last; i++, s += 5.9f)
                        {
                            Vector2 p = At(road.line, s, out var dir);
                            if (!Free(p, road, o => o.Half + 9f) || plan.barriers.Any(b => Vector2.Distance(b.at, p) < 14f)) continue;
                            Vector2 aside = Left(dir) * side, at = p + aside * (road.Half - 1.2f);
                            if (plan.driveways.Any(w => Distance(at, w.from, w.to) < w.width * 0.5f + 3.4f)) continue;
                            // each side parks the way it drives
                            if (!road.outside) plan.stalls.Add(new CityStall { at = at, front = dir * -side, kerb = aside });
                            if (rProps.NextDouble() < 0.62) plan.parked.Add(new CityParked { at = at, front = dir * -side, look = rProps.Next(1 << 16) });
                        }
                        s += R(rProps, 12f, 30f);
                        if (road.kind == RoadKind.Avenue && rProps.NextDouble() < 0.5) side = -side;
                    }
                }
            }

            void Prop(PropKind kind, Vector2 at, Vector2 front, float height, float lift = CityMeshBuilder.PlotHeight, int variant = -1)
            {
                int look = rProps.Next(1 << 16);
                plan.props.Add(new CityProp { kind = kind, at = at, front = front, height = height, variant = variant < 0 ? look : variant, lift = lift });
            }

            // ---------- check ----------

            void Check()
            {
                foreach (BlockKind need in new[] { BlockKind.Police, BlockKind.Hideout })
                    if (!plan.blocks.Any(b => b.kind == need)) plan.problems.Add($"no {need} block");
                if (plan.land.Count == 0) plan.problems.Add("the land has no closed outline");

                // everything driven hangs together, also with any one street shut
                var ids = new Dictionary<Vector2Int, int>();
                int Id(Vector2 p)
                {
                    var key = new Vector2Int(Mathf.RoundToInt(p.x * 10f), Mathf.RoundToInt(p.y * 10f));
                    if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
                    return id;
                }
                var links = new List<(int a, int b)>();
                foreach (var road in plan.roads)
                {
                    if (road.outside || !RoadSizes.Drivable(road.kind)) continue;
                    // crossings along its line cut it into pieces
                    var on = plan.crossings.Where(c => Distance(c, road.line) < 0.1f).Append(road.line[0]).Append(road.line[^1])
                        .Select(c => (s: Along(road.line, c), id: Id(c))).OrderBy(c => c.s).ToList();
                    for (int i = 1; i < on.Count; i++)
                        if (on[i].id != on[i - 1].id) links.Add((on[i - 1].id, on[i].id));
                }
                var played = links.SelectMany(l => new[] { l.a, l.b }).Distinct().ToList();
                for (int shut = -1; shut < links.Count; shut++)
                {
                    var reach = new HashSet<int> { played[0] };
                    for (bool more = true; more;)
                    {
                        more = false;
                        for (int i = 0; i < links.Count; i++)
                            if (i != shut && reach.Contains(links[i].a) != reach.Contains(links[i].b))
                            {
                                reach.Add(links[i].a);
                                reach.Add(links[i].b);
                                more = true;
                            }
                    }
                    if (reach.Count < played.Count) plan.problems.Add(shut < 0 ? "streets do not hang together" : $"street {links[shut]} is the only way across");
                    if (shut < 0 && reach.Count < played.Count) break;
                }
                foreach (var building in plan.buildings)
                    foreach (var road in plan.roads)
                        if (RoadSizes.Drivable(road.kind) && Distance(building.at, road.line) < road.Half + Mathf.Min(building.size.x, building.size.z) * 0.5f - 0.5f)
                            plan.problems.Add($"building at {building.at} stands on a street");
            }

            static float Along(List<Vector2> line, Vector2 p)
            {
                float s = 0f, best = float.MaxValue, at = 0f;
                for (int i = 1; i < line.Count; i++)
                {
                    float l = Vector2.Distance(line[i - 1], line[i]), t = Mathf.Clamp01(Vector2.Dot(p - line[i - 1], line[i] - line[i - 1]) / Mathf.Max(l * l, 1e-9f));
                    float distance = Vector2.Distance(p, Vector2.Lerp(line[i - 1], line[i], t));
                    if (distance < best) (best, at) = (distance, s + l * t);
                    s += l;
                }
                return at;
            }
        }
    }
}
