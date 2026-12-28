using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    // what makes streets work as streets: crossings on foot, lights and signs, the ends of the played ground, and the lots with a job of their own
    public static partial class CityPlanner
    {
        sealed partial class Planner
        {
            /// <summary>Where lights and signs stand: nothing else goes there.</summary>
            readonly List<Vector2> posts = new();

            // ---------- crossings ----------

            /// <summary>A crossing on foot at every end of a street where both its kerbs run straight, and lights where three wide streets or more meet.</summary>
            void Crosswalks()
            {
                var arms = new Dictionary<string, int>();
                foreach (var (a, b, road) in edges)
                    if (RoadSizes.Artery(road.kind))
                    {
                        arms[a] = arms.GetValueOrDefault(a) + 1;
                        arms[b] = arms.GetValueOrDefault(b) + 1;
                    }
                foreach (var node in sk.nodes)
                    if (!node.outside && node.name != sk.roundabout && arms.GetValueOrDefault(node.name) >= 3 && !plan.barriers.Any(b => Vector2.Distance(b.at, node.at) < 9f)) plan.junctions.Add(node.at);

                foreach (var road in plan.roads)
                {
                    if (road.kind is not (RoadKind.Boulevard or RoadKind.Avenue or RoadKind.Street) || plan.CobbledRoads.Contains(road.id)) continue;
                    float length = road.Length;
                    if (length < 30f) continue;
                    foreach (bool fromStart in new[] { true, false })
                    {
                        float s = Straight(road, length, fromStart);
                        if (s <= 0f) continue;
                        Vector2 at = At(road.line, fromStart ? s : length - s, out var dir), end = fromStart ? road.line[0] : road.line[^1];
                        if (plan.barriers.Any(b => Vector2.Distance(b.at, at) < 5f)) continue;
                        int junction = RoadSizes.Artery(road.kind) ? plan.junctions.FindIndex(j => Vector2.Distance(j, end) < 0.5f) : -1;
                        plan.crosswalks.Add(new CityCrosswalk { road = road.id, fromStart = fromStart, s = s, at = at, toward = fromStart ? -dir : dir, lights = junction >= 0 && !road.outside, junction = junction });
                    }
                }
            }

            // the first place from this end where the crossing's whole width runs from pavement to pavement; 0: none
            float Straight(CityRoad road, float length, bool fromStart)
            {
                for (float s = 4f; s < Mathf.Min(length * 0.42f, 34f); s += 0.5f)
                {
                    bool good = true;
                    foreach (float ds in new[] { -1.8f, 0f, 1.8f })
                    {
                        Vector2 p = At(road.line, fromStart ? s + ds : length - s - ds, out var dir), side = Left(dir) * (road.Half + 0.5f);
                        if (good = plan.OnBlock(p + side) && plan.OnBlock(p - side) && !plan.OnBlock(p)) continue;
                        break;
                    }
                    if (good) return s;
                }
                return 0f;
            }

            // lights hang over the lane that comes up to them; a side street stops for the wide one
            void Signs()
            {
                foreach (var walk in plan.crosswalks)
                {
                    var road = plan.roads[walk.road];
                    if (road.outside) continue;
                    Vector2 right = -Left(walk.toward), foot = walk.at - walk.toward * 3.4f + right * (road.Half + 0.75f);
                    if (!plan.OnBlock(foot)) continue;
                    if (walk.lights)
                    {
                        // the arms of one crossing go by turns: which turn, by the way the arm points
                        var around = plan.crosswalks.Where(w => w.lights && w.junction == walk.junction).OrderBy(w => Mathf.Atan2(w.toward.y, w.toward.x)).ToList();
                        int turn = around.FindIndex(w => w.road == walk.road && w.fromStart == walk.fromStart) % 2;
                        if (around.Count == 3) turn = Alone(around) == around.FindIndex(w => w.road == walk.road && w.fromStart == walk.fromStart) ? 1 : 0;
                        posts.Add(foot);
                        plan.props.Add(new CityProp { kind = PropKind.Signal, at = foot, front = -walk.toward, height = Size(PropKind.Signal).y, variant = turn + walk.junction * 2, lift = CityMeshBuilder.KerbHeight });
                    }
                    else if (road.kind == RoadKind.Street)
                    {
                        int onto = walk.fromStart ? road.onStart : road.onEnd;
                        if (onto < 0 || !RoadSizes.Artery(plan.roads[onto].kind)) continue;
                        posts.Add(foot);
                        plan.props.Add(new CityProp { kind = PropKind.StopSign, at = foot, front = -walk.toward, height = Size(PropKind.StopSign).y, lift = CityMeshBuilder.KerbHeight });
                    }
                }
            }

            // of three arms, the one that does not run on into another
            static int Alone(List<CityCrosswalk> arms)
            {
                int alone = 0;
                float straightest = float.MaxValue;
                for (int i = 0; i < 3; i++)
                {
                    float across = Vector2.Dot(arms[(i + 1) % 3].toward, arms[(i + 2) % 3].toward);
                    if (across < straightest) (straightest, alone) = (across, i);
                }
                return alone;
            }

            // ---------- the ends of the played ground ----------

            // by turns a police cordon and road works, both before a row of concrete blocks; the street and its houses go on behind them
            void CloseOff(CityBarrier end, CityRoad road)
            {
                Vector2 away = -end.inward, across = Left(away);
                Vector2 P(float u, float v) => end.at + across * u + away * v;
                void Put(PropKind kind, float u, float v, Vector2 front, float lift = 0f, int variant = 0) =>
                    plan.props.Add(new CityProp { kind = kind, at = P(u, v), front = front, height = Size(kind).y, lift = lift, variant = variant });
                float half = road.Half, block = 5.9f;
                int blocks = Mathf.Max(1, Mathf.CeilToInt(end.width / block));
                float row = end.kind == CityEnd.Police ? 5.2f : 0f;
                for (int i = 0; i < blocks; i++)
                {
                    float u = (i + 0.5f) / blocks * end.width - end.width * 0.5f;
                    Put(PropKind.Jersey, u, row, across, Mathf.Abs(u) > half ? CityMeshBuilder.KerbHeight * 0.5f : 0f);
                }
                if (end.kind == CityEnd.Police)
                {
                    int cars = Mathf.Max(1, Mathf.RoundToInt((half * 2f - 1f) / 6.2f));
                    for (int i = 0; i < cars; i++)
                    {
                        float u = ((i + 0.5f) / cars - 0.5f) * (half * 2f - 0.6f), tilt = (i % 2 == 0 ? 1f : -1f) * R(rLots, 12f, 24f) * Mathf.Deg2Rad;
                        Vector2 front = (across * Mathf.Cos(tilt) + away * Mathf.Sin(tilt)) * (i % 2 == 0 ? 1f : -1f);
                        plan.parked.Add(new CityParked { at = P(u, 2.2f), front = front, look = i, police = true });
                    }
                    for (float u = -half + 1f; u <= half - 0.9f; u += 3.6f) Put(PropKind.Cone, u, -2.6f, away);
                }
                else
                {
                    Put(PropKind.WorkSign, -half * 0.45f, -2.2f, -away);
                    Put(PropKind.WorkSign, half * 0.55f, -2.2f, -away);
                    for (float u = -half + 1f; u <= half - 0.9f; u += 3.6f) Put(PropKind.Cone, u, -4.6f, away);
                    // the road is up: a trench, what came out of it, and the digger
                    var pit = new List<Vector2>();
                    foreach (var (u, v) in new[] { (-half + 0.5f, 1.4f), (half - 1.2f, 1f), (half - 0.6f, 11f), (0.4f, 14.5f), (-half + 0.8f, 12f) }) pit.Add(P(u, v));
                    if (Area(pit) < 0f) pit.Reverse();
                    plan.dug.Add(pit);
                    Put(PropKind.Excavator, half * 0.25f, 9.6f, (-away + across * 0.5f).normalized);
                    Put(PropKind.Sand, -half * 0.5f, 4.4f, across);
                    Put(PropKind.Sand, -half * 0.35f, 9.5f, away);
                }
            }

            // ---------- lots ----------

            /// <summary>Where a line from inside a plot leaves it.</summary>
            static Vector2 Leaves(List<Vector2> plot, Vector2 from, Vector2 dir)
            {
                float far = 0f;
                for (int i = 0; i < plot.Count; i++)
                {
                    Vector2 a = plot[i], e = plot[(i + 1) % plot.Count] - a;
                    float den = Cross(dir, e);
                    if (Mathf.Abs(den) < 1e-6f) continue;
                    float t = Cross(a - from, e) / den, s = Cross(a - from, dir) / den;
                    if (s >= 0f && s <= 1f && t > far) far = t;
                }
                return from + dir * far;
            }

            /// <summary>Panels round a plot, a little in from its edge, with a gap at each way in.</summary>
            void FenceRound(List<Vector2> plot, FenceKind kind, float inside, List<(Vector2 at, float width)> gaps)
            {
                var corners = Shrink(Corners(plot, 0.6f), inside);
                for (int i = 0; i < corners.Count; i++)
                {
                    Vector2 a = corners[i], b = corners[(i + 1) % corners.Count];
                    float length = Vector2.Distance(a, b);
                    if (length < 0.8f) continue;
                    Vector2 dir = (b - a) / length;
                    var shut = new List<(float from, float to)>();
                    foreach (var (at, width) in gaps)
                        if (Distance(at, a, b) < 1.6f)
                        {
                            float s = Vector2.Dot(at - a, dir);
                            shut.Add((s - width * 0.5f, s + width * 0.5f));
                        }
                    float from = 0f;
                    foreach (var (gapFrom, gapTo) in shut.OrderBy(g => g.from).Append((length, length)))
                    {
                        if (gapFrom - from > 0.8f) plan.fences.Add(new CityFence { from = a + dir * from, to = a + dir * Mathf.Min(gapFrom, length), kind = kind });
                        from = Mathf.Max(from, gapTo);
                    }
                }
            }

            // over the pavement to the street
            void Driveway(CityBlock block, Vector2 at, Vector2 outward, float width)
            {
                Vector2 kerb = Leaves(block.kerb, at - outward * 0.5f, outward);
                // nobody makes a way in at a crossing; a car park has to have its two
                if (block.kind != BlockKind.CarPark && (plan.junctions.Any(j => Vector2.Distance(j, kerb) < 24f) || plan.crosswalks.Any(w => Vector2.Distance(w.at, kerb) < 13f))) return;
                if (Vector2.Distance(kerb, at) < 9f) plan.driveways.Add(new CityDriveway { from = at - outward * 0.6f, to = kerb, width = width });
            }

            /// <summary>Two rows of stalls, and a double one between two lanes where there is room, a wire fence round it all; the way in has a booth between
            /// its two gates, the way out at the far end one.</summary>
            void CarPark(CityBlock block)
            {
                Box(block.plot, out var axis, out float length, out float width);
                Vector2 c = Centroid(block.plot), across = Left(axis);
                // the booth is at the end that looks on the wider street
                if (OnArtery(block, Leaves(block.plot, c, -axis)) && !OnArtery(block, Leaves(block.plot, c, axis))) (axis, across) = (-axis, -across);
                // the first place from an end where the lot is as wide as its gates need
                float Deep(Vector2 end, Vector2 inward, float half)
                {
                    for (float d = 1.4f; d < length * 0.4f; d += 0.4f)
                        if (new[] { -half, half }.All(u => Inside(block.plot, end + inward * d + across * u) && Inside(block.plot, end + inward * (d + 1.2f) + across * u))) return d;
                    return length;
                }
                // a lot that runs out into a point is entered at its broad end
                Vector2 tip = Leaves(block.plot, c, axis), tail = Leaves(block.plot, c, -axis);
                if (Deep(tip, -axis, 4.7f) > Deep(tail, axis, 4.7f) + 2f) (axis, across) = (-axis, -across);
                bool wide = width > 33f;
                float lane = wide ? width * 0.25f + 1f : 0f;
                Vector2 way = Leaves(block.plot, c + across * lane, axis), back = Leaves(block.plot, c - across * lane, -axis);
                var gaps = new List<(Vector2, float)> { (way - axis * 0.4f, 9.6f), (back + axis * 0.4f, 4.8f) };
                Driveway(block, way, axis, 9.2f);
                Driveway(block, back, -axis, 4.6f);

                // in on the right, out on the left, the booth on an island between
                float deep = Mathf.Min(Deep(way, -axis, 4.6f), length * 0.3f), farDeep = Mathf.Min(Deep(back, axis, 2.5f), length * 0.3f);
                Vector2 gate = way - axis * deep;
                Prop(PropKind.Booth, gate - axis * 1.2f, axis, Size(PropKind.Booth).y);
                Prop(PropKind.Gate, gate + across * 1.35f, axis, Size(PropKind.Gate).y, variant: 0);
                Prop(PropKind.Gate, gate - across * 1.35f, axis, Size(PropKind.Gate).y, variant: 1);
                Prop(PropKind.Gate, back + axis * farDeep + across * 2f, -axis, Size(PropKind.Gate).y, variant: 0);
                Prop(PropKind.PayMachine, gate - axis * 3.4f, -axis, Size(PropKind.PayMachine).y);
                FenceRound(block.plot, FenceKind.Chain, 0.35f, gaps);

                // along every side of the lot, noses to the wire, as far as a lane to back out into is left; then a double row down the middle of a wide one
                int first = plan.stalls.Count;
                void Stall(Vector2 p, Vector2 nose)
                {
                    Vector2 side = Left(nose);
                    foreach (float z in new[] { -2.55f, 0f, 2.55f })
                        foreach (float w in new[] { -1.4f, 1.4f })
                            if (!Inside(block.plot, p + nose * z + side * w) || Distance(p + nose * z + side * w, block.plot, true) < 0.5f) return;
                    foreach (float z in new[] { 4.6f, 7.4f })
                        if (!Inside(block.plot, p - nose * z)) return;
                    if (Distance(p, way, gate - axis * 9.5f) < 7.2f || Distance(p, back, back + axis * farDeep) < 6.8f) return;
                    // neither on another stall nor in the lane before it
                    for (int i = first; i < plan.stalls.Count; i++)
                    {
                        var other = plan.stalls[i];
                        if (Overlap(p - nose * 1.6f, nose, 1.36f, 4.1f, other.at, other.front, 1.36f, 2.5f) || Overlap(p, nose, 1.36f, 2.5f, other.at - other.front * 1.6f, other.front, 1.36f, 4.1f)) return;
                    }
                    plan.stalls.Add(new CityStall { at = p, front = nose });
                    if (rProps.NextDouble() < 0.55) plan.parked.Add(new CityParked { at = p, front = rProps.NextDouble() < 0.7 ? nose : -nose, look = rProps.Next(1 << 16) });
                }
                var corners = Corners(block.plot, 0.6f);
                foreach (int i in Enumerable.Range(0, corners.Count).OrderByDescending(k => Vector2.Distance(corners[k], corners[(k + 1) % corners.Count])))
                {
                    Vector2 a = corners[i], b = corners[(i + 1) % corners.Count], dir = (b - a).normalized, inward = Left(dir);
                    if (!Inside(block.plot, (a + b) * 0.5f + inward)) inward = -inward;
                    for (float s = 2.2f; s < Vector2.Distance(a, b) - 1.6f; s += 2.9f) Stall(a + dir * s + inward * 3.4f, -inward);
                }
                if (wide)
                    foreach (float row in new[] { -2.6f, 2.6f })
                        for (float x = -length * 0.5f + 9f; x < length * 0.5f - 9f; x += 2.9f) Stall(c + axis * x + across * row, row > 0f ? -across : across);
                foreach (float x in length > 44f ? new[] { -0.22f, 0.22f } : new[] { 0f })
                    foreach (float side in wide ? new[] { 0f } : new[] { -1f, 1f })
                    {
                        // behind the stalls, its arm over them
                        Vector2 p = c + axis * (length * x) + across * side * (width * 0.5f - 0.75f);
                        if (!wide && side != 0f) p = Leaves(block.plot, c + axis * (length * x), across * side) - across * side * 0.8f;
                        if (Inside(block.plot, p) && Distance(p, block.plot, true) > 0.4f) Prop(wide ? PropKind.LampDouble : PropKind.Lamp, p, wide ? across : -across * side, Size(PropKind.Lamp).y);
                    }
                // the sign over the fence, beside the way in
                Vector2 sign = gate + across * 6.2f;
                if (Inside(block.plot, sign)) Prop(PropKind.ParkingSign, sign, axis, Size(PropKind.ParkingSign).y);
            }

            /// <summary>Whether two boxes (middle, the way they point, half their width and length) lie over one another.</summary>
            static bool Overlap(Vector2 a, Vector2 aDir, float aWide, float aLong, Vector2 b, Vector2 bDir, float bWide, float bLong)
            {
                foreach (var n in new[] { aDir, Left(aDir), bDir, Left(bDir) })
                {
                    float reach = Mathf.Abs(Vector2.Dot(aDir, n)) * aLong + Mathf.Abs(Vector2.Dot(Left(aDir), n)) * aWide + Mathf.Abs(Vector2.Dot(bDir, n)) * bLong + Mathf.Abs(Vector2.Dot(Left(bDir), n)) * bWide;
                    if (Mathf.Abs(Vector2.Dot(b - a, n)) >= reach) return false;
                }
                return true;
            }

            /// <summary>The biggest pitch (a little over half as wide as long) that lies in the plot, along or across it.</summary>
            static bool Fits(List<Vector2> plot, float margin, out Vector2 middle, out Vector2 axis, out float length, out float width)
            {
                Box(plot, out var along, out float l, out float w);
                Vector2 c = Centroid(plot);
                for (length = 48f; length >= 20f; length -= 2f)
                {
                    width = length * 0.6f;
                    foreach (var dir in new[] { along, Left(along) })
                    {
                        axis = dir;
                        Vector2 across = Left(axis);
                        for (int k = 0; k < 49; k++)
                        {
                            // from the middle outwards
                            int x = (k % 7 + 1) / 2 * (k % 2 == 0 ? 1 : -1), y = (k / 7 + 1) / 2 * (k / 7 % 2 == 0 ? 1 : -1);
                            middle = c + along * (x * l * 0.08f) + Left(along) * (y * w * 0.08f);
                            bool fits = true;
                            for (int i = 0; i < 16 && fits; i++)
                            {
                                float t = i % 4 / 4f * 2f - 1f;
                                Vector2 q = (i / 4) switch { 0 => new Vector2(t, -1f), 1 => new Vector2(1f, t), 2 => new Vector2(-t, 1f), _ => new Vector2(-1f, -t) };
                                Vector2 p = middle + axis * (q.x * length * 0.5f) + across * (q.y * width * 0.5f);
                                fits = Inside(plot, p) && Distance(p, plot, true) > margin;
                            }
                            if (fits) return true;
                        }
                    }
                }
                (middle, axis, length, width) = (c, along, 0f, 0f);
                return false;
            }

            /// <summary>The quarter's five-a-side pitch: high wire round it with a way in at two corners, floodlights, benches; open to drive through.</summary>
            void Pitch(CityBlock block)
            {
                if (!Fits(block.plot, 2f, out Vector2 c, out var axis, out float length, out float width))
                {
                    block.kind = BlockKind.Park;
                    Fill(block);
                    return;
                }
                Vector2 across = Left(axis);
                Vector2 P(float x, float y) => c + axis * (length * 0.5f * x) + across * (width * 0.5f * y);
                plan.pitches.Add(new[] { P(-1f, -1f), P(1f, -1f), P(1f, 1f), P(-1f, 1f) });
                var ring = new List<Vector2> { P(-1f, -1f) - (axis + across) * 0.9f, P(1f, -1f) + (axis - across) * 0.9f, P(1f, 1f) + (axis + across) * 0.9f, P(-1f, 1f) + (across - axis) * 0.9f };
                Vector2 one = Vector2.Lerp(ring[0], ring[1], 0.2f), two = Vector2.Lerp(ring[2], ring[3], 0.2f);
                FenceRound(ring, FenceKind.ChainHigh, 0f, new List<(Vector2, float)> { (one, 6f), (two, 6f) });
                Prop(PropKind.Goal, P(1f, 0f), -axis, Size(PropKind.Goal).y);
                Prop(PropKind.Goal, P(-1f, 0f), axis, Size(PropKind.Goal).y);
                foreach (var (at, front) in new[] { (P(0.55f, -1f) - across * 1.7f, across), (P(-0.55f, 1f) + across * 1.7f, -across) })
                    if (Inside(block.plot, at)) Prop(PropKind.Floodlight, at, front, Size(PropKind.Floodlight).y);
                foreach (float x in new[] { -0.1f, 0.15f })
                    if (Inside(block.plot, P(x, 1f) + across * 2.2f)) Prop(PropKind.Bench, P(x, 1f) + across * 2.2f, across, Size(PropKind.Bench).y);
                Driveway(block, Leaves(block.plot, one, -across), -across, 5f);
                Driveway(block, Leaves(block.plot, two, across), across, 5f);
                foreach (var corner in Shrink(Corners(block.plot, 0.8f), 1.6f))
                    if (Distance(corner, ring, true) > 2.4f && !Inside(ring, corner)) Prop(PropKind.StreetTree, corner, Vector2.up, R(rProps, 5.5f, 7.5f));
            }

            /// <summary>A building going up behind a hoarding, under the crane the whole town sees; two ways through it.</summary>
            void Site(CityBlock block)
            {
                Box(block.plot, out var axis, out float length, out float width);
                Vector2 c = Centroid(block.plot), across = Left(axis);
                Vector2 way = Leaves(block.plot, c - across * width * 0.12f, axis), back = Leaves(block.plot, c - across * width * 0.12f, -axis);
                Driveway(block, way, axis, 6f);
                Driveway(block, back, -axis, 6f);
                plan.tracks.Add((back, way));
                FenceRound(block.plot, FenceKind.Hoarding, 0.3f, new List<(Vector2, float)> { (way - axis * 0.3f, 6.6f), (back + axis * 0.3f, 6.6f) });
                var taken = new List<Vector2>();
                bool Room(Vector2 p, float r, float edge) => Inside(block.plot, p) && Distance(p, block.plot, true) > edge && Distance(p, way, back) > r + 2.2f && taken.All(t => Vector2.Distance(t, p) > r + 2.5f);
                // the frame along one side, the crane beside it, the way through left open
                Vector3 frame = Size(PropKind.SiteFrame);
                var edges1 = Corners(block.plot, 0.6f);
                bool stands = false;
                foreach (int i in Enumerable.Range(0, edges1.Count).OrderByDescending(k => Vector2.Distance(edges1[k], edges1[(k + 1) % edges1.Count])))
                {
                    Vector2 a = edges1[i], b = edges1[(i + 1) % edges1.Count], dir = (b - a).normalized, inward = Left(dir);
                    if (!Inside(block.plot, (a + b) * 0.5f + inward)) inward = -inward;
                    for (float s = frame.x * 0.5f; s < Vector2.Distance(a, b) - frame.x * 0.5f && !stands; s += 1f)
                    {
                        Vector2 p = a + dir * s + inward * (frame.z * 0.5f + 1.3f);
                        stands = new[] { (-1f, -1f), (0f, 1f), (1f, -1f), (1f, 1f), (-1f, 1f) }.All(k =>
                        {
                            Vector2 q = p + dir * (k.Item1 * frame.x * 0.5f) + inward * (k.Item2 * frame.z * 0.5f);
                            return Inside(block.plot, q) && Distance(q, way, back) > 2.6f;
                        });
                        if (!stands) continue;
                        Prop(PropKind.SiteFrame, p, inward, frame.y);
                        for (float t = -frame.x * 0.4f; t <= frame.x * 0.41f; t += frame.x * 0.2f) taken.Add(p + dir * t);
                    }
                    if (stands) break;
                }
                foreach (var (kind, r) in new[] { (PropKind.Crane, 2.6f), (PropKind.Excavator, 3.6f), (PropKind.Sand, 2f), (PropKind.Spoil, 2f), (PropKind.Cone, 1.4f) })
                    for (int tries = 0; tries < (kind == PropKind.Crane ? 400 : 90); tries++)
                    {
                        Vector2 p = c + axis * R(rLots, -length * 0.5f, length * 0.5f) + across * R(rLots, -width * 0.5f, width * 0.5f);
                        // its foot is square: no corner of it through the hoarding
                        if (!Room(p, r, kind == PropKind.Crane ? 4.5f : r)) continue;
                        taken.Add(p);
                        float a = R(rLots, 0f, Mathf.PI * 2f);
                        Prop(kind, p, kind == PropKind.Crane ? axis : new Vector2(Mathf.Cos(a), Mathf.Sin(a)), Size(kind).y);
                        break;
                    }
                // what lies ready to be built in, squared up; by dice of its own, so the rest of the city stays as it was
                var stock = new System.Random(d.seed * 31 + 7);
                foreach (var (kind, r) in new[] { (PropKind.Bricks, 1.5f), (PropKind.Pipes, 1.6f), (PropKind.Bricks, 1.5f) })
                    for (int tries = 0; tries < 120; tries++)
                    {
                        Vector2 p = c + axis * R(stock, -length * 0.5f, length * 0.5f) + across * R(stock, -width * 0.5f, width * 0.5f);
                        if (!Room(p, r - 0.8f, r)) continue;
                        taken.Add(p);
                        plan.props.Add(new CityProp { kind = kind, at = p, front = stock.Next(2) == 0 ? axis : across, height = Size(kind).y, lift = CityMeshBuilder.PlotHeight });
                        break;
                    }
            }
        }
    }
}
