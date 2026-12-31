using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    // What lies between the houses and the street, and the park by the sea. Drawn after Moda: shops and flats of the main streets stand right at the
    // pavement, homes in the side streets behind a narrow planted garden with a gate, cafés put tables out on the stone streets; the shore's grass is
    // crossed by an earth road and trodden paths, its trees stand in groups on bare ground.
    public static partial class CityPlanner
    {
        sealed partial class Planner
        {
            const float GardenGap = 0.9f;

            /// <summary>How far each side's houses stand back from the pavement (m).</summary>
            float[] SetBacks(CityBlock block, List<Vector2> corners)
            {
                Box(block.plot, out _, out float length, out float width);
                bool narrow = Mathf.Min(length, width) < 27f;
                return Enumerable.Range(0, corners.Count).Select(i =>
                {
                    Vector2 middle = (corners[i] + corners[(i + 1) % corners.Count]) * 0.5f;
                    if (block.kind == BlockKind.Villas) return 3f;
                    if (block.outside || narrow) return 0.15f;
                    if (block.kind == BlockKind.Housing) return OnArtery(block, middle) ? 0.15f : 2.7f;
                    if (block.kind == BlockKind.Market && !OnArtery(block, middle)) return R(rLots, 0f, 1f) < 0.7f ? 2.3f : 0.15f;
                    return 0.15f;
                }).ToArray();
            }

            // a low edge along the pavement with a gate at every door, a path to it, planting on both sides
            void FrontGarden(CityBlock block, Vector2 a, Vector2 b, float deep, int look)
            {
                float length = Vector2.Distance(a, b);
                if (length < 1f) return;
                Vector2 along = (b - a) / length, inward = Left(along);
                var doors = new List<(float s, Vector2 door)>();
                foreach (var house in standing)
                {
                    if (Vector2.Dot(house.front, -inward) < 0.99f) continue;
                    float scale = house.size.x / house.model.size.x, open = house.model.overhang * house.size.z / house.model.size.z;
                    // local +X of a front looking along +Z
                    Vector2 door = house.at - Left(house.front) * (house.model.door * scale) + house.front * (house.size.z * 0.5f - open);
                    float s = Vector2.Dot(door - a, along), away = Vector2.Dot(door - a, inward);
                    if (away > deep + open + 1f || s < 0.8f || s > length - 0.8f) continue;
                    doors.Add((s, door));
                }
                bool villa = block.kind == BlockKind.Villas;
                foreach (var (s, door) in doors)
                {
                    Vector2 gate = a + along * s;
                    plan.walks.Add(new CityDriveway { from = gate - inward * 0.1f, to = door, width = 1.7f });
                    Prop(PropKind.GardenGate, gate + inward * 0.3f, -inward, Size(PropKind.GardenGate).y);
                }
                // where a neighbour's flank or the block's own bend is in the way there is no edge
                bool Open(float s)
                {
                    Vector2 p = a + along * s;
                    return Inside(block.plot, p + inward * 0.5f) && !doors.Any(d => Mathf.Abs(d.s - s) < GardenGap) && !standing.Any(o => Overlap(p + inward * 0.4f, along, new Vector3(0.5f, 1f, 0.7f), o));
                }
                float height = villa ? 1.1f : 0.85f;
                float from = -1f;
                for (float s = 0.1f; ; s += 0.4f)
                {
                    bool open = s < length - 0.1f && Open(s);
                    if (open && from < 0f) from = s;
                    if (open) continue;
                    if (from >= 0f && s - 0.4f - from > 0.5f)
                    {
                        float to = s - 0.4f;
                        plan.walls.Add(new CityWall { from = a + along * from + inward * 0.3f, to = a + along * to + inward * 0.3f, height = height, thickness = 0.3f, look = look, solid = 3.2f });
                        if (!villa) Bed(block, a, along, inward, from, to, deep);
                    }
                    from = -1f;
                    if (s >= length - 0.1f) break;
                }
            }

            void Bed(CityBlock block, Vector2 a, Vector2 along, Vector2 inward, float from, float to, float deep)
            {
                if (to - from < 1.2f) return;
                Vector2 P(float s, float z) => a + along * s + inward * z;
                plan.beds.Add(new List<Vector2> { P(from, 0.35f), P(to, 0.35f), P(to, deep - 0.25f), P(from, deep - 0.25f) });
                for (float s = from + R(rLots, 0.8f, 1.8f); s < to - 0.6f; s += R(rLots, 2.6f, 4.6f))
                {
                    Vector2 p = P(s, deep * 0.62f);
                    if (standing.Any(o => Overlap(p, along, new Vector3(1f, 1f, 1f), o))) continue;
                    Prop(PropKind.Bush, p, inward, R(rLots, 0.75f, 1.15f), variant: rLots.Next(1 << 16));
                }
            }

            // cafés on the stone streets: tables under parasols, a board with the menu, plants between one and the next
            void Terraces(CityBlock block, List<Vector2> corners, float[] back)
            {
                for (int side = 0; side < corners.Count; side++)
                {
                    if (back[side] < 1f) continue;
                    Vector2 a = corners[side], b = corners[(side + 1) % corners.Count], along = (b - a).normalized, inward = Left(along);
                    float length = Vector2.Distance(a, b);
                    int slot = rLots.Next(5);
                    for (float s = 1.8f; s < length - 1.6f; s += R(rLots, 2.9f, 3.5f), slot++)
                    {
                        Vector2 p = a + along * s + inward * 1.15f;
                        if (!Inside(block.plot, p) || standing.Any(o => Overlap(p, along, new Vector3(1.8f, 1f, 1.8f), o))) continue;
                        // a way in kept open to every door
                        if (standing.Any(o => Vector2.Dot(o.front, -inward) > 0.99f && Mathf.Abs(Vector2.Dot(o.at - p, along)) < 1.2f)) continue;
                        if (slot % 5 == 4) Prop(PropKind.Planter, p, -inward, Size(PropKind.Planter).y);
                        else if (slot % 5 == 2) Prop(PropKind.MenuBoard, p - inward * 0.5f, -inward, Size(PropKind.MenuBoard).y);
                        else Prop(PropKind.Parasol, p, inward, Size(PropKind.Parasol).y);
                    }
                }
            }

            // the green middle of a block, clear of its houses; round a villa a strip of paving instead
            void Courtyard(CityBlock block)
            {
                if (block.kind == BlockKind.Villas)
                {
                    foreach (var o in standing)
                    {
                        Vector2 r = Left(o.front) * (o.size.x * 0.5f + 0.7f), f = o.front * (o.size.z * 0.5f + 0.7f);
                        plan.aprons.Add(new List<Vector2> { o.at - r - f, o.at - r + f, o.at + r + f, o.at + r - f });
                        if (Area(plan.aprons[^1]) < 0f) plan.aprons[^1].Reverse();
                    }
                    if (Area(block.plot) > 500f) Trees(block, 120f, 1.5f);
                    return;
                }
                if (Area(block.plot) < 700f) return;
                var corners = Corners(block.plot, 0.8f);
                var green = Inset(corners, Enumerable.Range(0, corners.Count).ToList(), _ => 16.5f, 2f);
                if (green.Count < 3 || Area(green) < 40f || !Simple(green)) return;
                // cut back from any house that reaches into it
                if (standing.Any(o => Inside(green, o.at))) return;
                plan.greens.Add(green);
                if (!block.outside) Trees(block, 160f, 4f);
            }

            // iron posts keep cars off the pavements of the stone streets, in runs with gaps to walk through
            void Bollards()
            {
                var kerbside = plan.props.Where(o => o.kind is PropKind.Lamp or PropKind.Hydrant or PropKind.StopSign or PropKind.Dumpster).Select(o => o.at).ToList();
                foreach (int id in plan.CobbledRoads)
                {
                    var road = plan.roads[id];
                    float length = road.Length;
                    foreach (float side in new[] { -1f, 1f })
                        for (float s = 6f; s < length - 5f; s += 2.6f)
                        {
                            if ((int)((s - 6f) / 2.6f + 0.5f) % 4 == 3) continue;
                            Vector2 p = At(road.line, s, out var dir) + Left(dir) * side * (road.Half + 0.32f);
                            if (!Free(p, road, o => o.Half + 3.5f) || plan.driveways.Any(w => Distance(p, w.from, w.to) < w.width * 0.5f + 0.8f)) continue;
                            if (!plan.blocks.Any(b => b.kerb.Count > 2 && !Beyond(b.Box, p, 0f) && Inside(b.kerb, p))) continue;
                            if (kerbside.Any(q => Vector2.Distance(q, p) < 1f)) continue;
                            Prop(PropKind.Bollard, p, Left(dir) * -side, Size(PropKind.Bollard).y, CityMeshBuilder.KerbHeight);
                        }
                }
            }

            // ---------- the park by the sea ----------

            float FromShore(Vector2 p) => plan.shore.Count == 0 ? float.MaxValue : plan.shore.Min(line => Distance(p, line));

            void ShorePark(CityBlock block)
            {
                var sets = sk.sets.Where(set => set.foot <= -100f && Inside(block.plot, set.at)).ToList();
                var track = plan.roads.Where(r => r.kind == RoadKind.Promenade).ToList();
                float Room(Vector2 p)
                {
                    float room = Distance(p, block.plot, true);
                    foreach (var set in sets) room = Mathf.Min(room, Vector2.Distance(p, set.at) - 7f);
                    foreach (var (at, radius) in plan.earths) room = Mathf.Min(room, Vector2.Distance(p, at) - radius);
                    foreach (var trail in plan.trails) room = Mathf.Min(room, Distance(p, trail.line) - trail.half);
                    return room;
                }
                var min = block.Box.min;
                var max = block.Box.max;
                Vector2 Any() => new(R(rLots, min.x, max.x), R(rLots, min.y, max.y));

                // the tea garden first: it wants the widest place near the water
                var tea = new Vector2(float.NaN, 0f);
                if (track.Count > 0)
                {
                    float best = float.MaxValue;
                    for (float x = min.x; x < max.x; x += 3f)
                        for (float y = min.y; y < max.y; y += 3f)
                        {
                            var p = new Vector2(x, y);
                            if (!Inside(block.plot, p) || Room(p) < 10f) continue;
                            float far = FromShore(p);
                            if (far < best) (best, tea) = (far, p);
                        }
                    if (best < 60f && !plan.earths.Any(e => e.radius > 8.9f)) TeaGarden(tea);
                    else tea.x = float.NaN;
                }
                // trodden ways from the earth road to what people come for, and on to the water
                foreach (var (at, clear) in sets.Select(set => (set.at, 5.2f)).Concat(float.IsNaN(tea.x) ? Array.Empty<(Vector2, float)>() : new[] { (tea, 8.2f) }))
                {
                    if (track.Count > 0) Trail(block, at, clear, Nearest(track.Select(r => r.line), at), 0.9f);
                    Vector2 sea = Nearest(plan.shore, at);
                    if (Vector2.Distance(sea, at) < 45f) Trail(block, at, clear, sea, 0.75f);
                }
                foreach (var set in sets) plan.earths.Add((set.at, set.kind == PropKind.Playground ? 9f : 6f));

                // trees in groups on their own bare ground, a bench under some
                float area = Area(block.plot);
                int groves = Mathf.RoundToInt(area / 620f);
                for (int tries = groves * 14; tries > 0 && groves > 0; tries--)
                {
                    Vector2 c = Any();
                    float radius = R(rLots, 4f, 6f);
                    if (!Inside(block.plot, c) || Room(c) < radius + 1.5f) continue;
                    groves--;
                    plan.earths.Add((c, radius));
                    bool pines = rLots.NextDouble() < 0.3;
                    int many = rLots.Next(3, 6);
                    float turn = R(rLots, 0f, Mathf.PI * 2f);
                    for (int i = 0; i < many; i++)
                    {
                        float angle = turn + i * Mathf.PI * 2f / many;
                        Vector2 p = c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * R(rLots, 0.5f, 0.8f));
                        Prop(pines ? PropKind.Tree : PropKind.StreetTree, p, Vector2.up, R(rLots, 5.5f, 8.5f));
                    }
                    for (int i = rLots.Next(1, 4); i > 0; i--)
                    {
                        float angle = R(rLots, 0f, Mathf.PI * 2f);
                        Prop(PropKind.Bush, c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * 0.95f), Vector2.up, R(rLots, 0.8f, 1.4f), variant: rLots.Next(1 << 16));
                    }
                    if (rLots.NextDouble() < 0.35)
                    {
                        float angle = R(rLots, 0f, Mathf.PI * 2f);
                        Prop(PropKind.Boulder, c + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * 0.9f), Vector2.up, R(rLots, 0.9f, 1.5f), variant: rLots.Next(1 << 16));
                    }
                }
                // planes in a loose line along the track
                foreach (var road in track)
                    foreach (float side in new[] { -1f, 1f })
                        for (float s = side > 0f ? 9f : 15f; s < road.Length - 8f; s += R(rLots, 10f, 14f))
                        {
                            Vector2 at = At(road.line, s, out var dir), out1 = Left(dir) * side, p = at + out1 * (road.Half + RoadSizes.Walk(road.kind) + 2.2f);
                            if (!Inside(block.plot, p) || Distance(p, block.plot, true) < 2f || Room(p) < 1.6f) continue;
                            Prop(PropKind.StreetTree, p, Vector2.up, R(rLots, 6f, 8f));
                        }
                Seats(block);
                // the walk along the water: benches looking out over it
                foreach (var line in plan.shore)
                    for (float s = 8f; s < Length(line); s += 10f)
                    {
                        Vector2 at = At(line, s, out var dir), inward = Left(dir);
                        if (!Inside(plan.land, at + inward * 3f)) inward = -inward;
                        Vector2 p = at + inward * 4.4f;
                        if (!Inside(block.kerb, p) || Distance(p, block.kerb, true) < 3f || sk.piers.Any(k => Distance(p, k.from, k.to) < 6f)) continue;
                        Prop(PropKind.Bench, p, -inward, Size(PropKind.Bench).y, CityMeshBuilder.KerbHeight);
                    }
            }

            /// <summary>Benches all along the pavement round the park, their backs to the grass or to the street, whichever way the sea is; a bin by every third.</summary>
            void Seats(CityBlock block)
            {
                const float every = 10f;
                var edge = new List<Vector2>(block.plot) { block.plot[0] };
                float length = Length(edge);
                int count = 0;
                for (float s = every * 0.5f; s < length - every * 0.4f; s += every)
                {
                    Vector2 at = At(edge, s, out var dir), out1 = -Left(dir), seat = at + out1 * 0.5f;
                    // on the walk by the water stand its own
                    if (FromShore(seat) < 9f) continue;
                    // not in a bend, at a crossing or where a trodden way comes out
                    At(edge, Mathf.Max(0.01f, s - 2f), out var before);
                    At(edge, Mathf.Min(length - 0.01f, s + 2f), out var after);
                    if (Vector2.Dot(before, after) < 0.93f || !Inside(block.kerb, seat) || Distance(seat, block.kerb, true) < 1.2f) continue;
                    if (plan.crosswalks.Any(w => Distance(seat, w.at - Left(w.toward) * 12f, w.at + Left(w.toward) * 12f) < 4f)) continue;
                    if (plan.trails.Any(t => Distance(seat, t.line) < t.half + 2f) || posts.Any(q => Vector2.Distance(q, seat) < 2f)) continue;
                    Vector2 look = Vector2.Dot(Nearest(plan.shore, seat) - seat, out1) > 0f ? out1 : -out1;
                    seats.Add(seat);
                    Prop(PropKind.Bench, seat, look, Size(PropKind.Bench).y, CityMeshBuilder.KerbHeight);
                    if (count++ % 3 == 0) Prop(PropKind.Bin, seat + dir * 1.9f, look, Size(PropKind.Bin).y, CityMeshBuilder.KerbHeight);
                }
            }

            static Vector2 Nearest(IEnumerable<List<Vector2>> lines, Vector2 p)
            {
                Vector2 best = p;
                float near = float.MaxValue;
                foreach (var line in lines)
                    for (int i = 1; i < line.Count; i++)
                    {
                        Vector2 ab = line[i] - line[i - 1], q = line[i - 1] + ab * Mathf.Clamp01(Vector2.Dot(p - line[i - 1], ab) / Mathf.Max(ab.sqrMagnitude, 1e-9f));
                        float distance = Vector2.Distance(p, q);
                        if (distance < near) (near, best) = (distance, q);
                    }
                return best;
            }

            // from the place's edge to the other end, bent a little, only where it is on this block's grass
            void Trail(CityBlock block, Vector2 from, float clear, Vector2 to, float half)
            {
                float length = Vector2.Distance(from, to);
                if (length < clear + 2f) return;
                Vector2 dir = (to - from) / length, side = Left(dir) * (length * R(rLots, -0.12f, 0.12f));
                var line = new List<Vector2>();
                for (float s = clear * 0.8f; s <= length; s += 1.5f)
                {
                    float t = s / length;
                    Vector2 p = from + dir * s + side * Mathf.Sin(t * Mathf.PI) + Left(dir) * (Mathf.Sin(s * 0.55f) * 0.25f);
                    if (Inside(block.plot, p)) line.Add(p);
                    else if (line.Count > 0) break;
                }
                if (line.Count >= 3) plan.trails.Add(new CityTrail { line = line, half = half });
            }

            // tables under parasols on trodden earth, the tea house behind them, everyone facing the sea
            void TeaGarden(Vector2 c)
            {
                const float radius = 9f;
                Vector2 sea = (Nearest(plan.shore, c) - c).normalized, across = Left(sea);
                plan.earths.Add((c, radius));
                Prop(PropKind.Kiosk, c - sea * 6.2f, sea, Size(PropKind.Kiosk).y);
                Prop(PropKind.MenuBoard, c - sea * 4.4f + across * 2.6f, sea, Size(PropKind.MenuBoard).y);
                for (int row = 0; row < 3; row++)
                    for (int i = -2; i <= 2; i++)
                    {
                        Vector2 p = c + sea * (-1.6f + row * 3.4f) + across * (i * 3.3f + (row % 2 == 0 ? 0f : 1.6f));
                        if (Vector2.Distance(p, c) < radius - 1.2f) Prop(PropKind.Parasol, p, sea, Size(PropKind.Parasol).y);
                    }
                foreach (float side in new[] { -1f, 1f })
                {
                    Prop(PropKind.StreetTree, c - sea * 6.5f + across * (side * 5.5f), Vector2.up, R(rLots, 7f, 8.5f));
                    Prop(PropKind.Planter, c + sea * 1f + across * (side * 9.4f), across * side, Size(PropKind.Planter).y);
                    Prop(PropKind.Planter, c - sea * 3.2f + across * (side * 8.9f), across * side, Size(PropKind.Planter).y);
                }
            }
        }
    }
}
