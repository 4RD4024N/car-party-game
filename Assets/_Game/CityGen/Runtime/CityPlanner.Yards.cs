using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    public static partial class CityPlanner
    {
        sealed partial class Planner
        {
            const float StallWide = 3.4f, StallLong = 5.6f, BehindStalls = 1.7f;
            /// <summary>Level ground runs into the street's own slope over this far (m).</summary>
            const float Grade = 34f;

            /// <summary>The two bases stand on level ground: their doors at the yard's height, and nobody starts on a slope.</summary>
            void Pads()
            {
                foreach (var block in plan.blocks)
                    if (block.kind is BlockKind.Police or BlockKind.Hideout && block.plot.Count > 2)
                        plan.pads.Add(new CityPad(Corners(block.plot, 0.6f), Corners(block.plot, 0.6f).Average(p => plan.skeleton.Height(p)), Grade));
            }

            /// <summary>A base's building at the back of its lot, before it the row of stalls its side starts from: side by side, noses to the street, nothing
            /// between them and it.</summary>
            void Base(CityBlock block, CityKit.Building model, CitySide side)
            {
                if (model == null || !model.model) return;
                var corners = Corners(block.plot, 0.8f);
                float best = float.MinValue;
                Vector2 at = default, front = default;
                Vector3 size = default;
                var row = new List<Vector2>();
                foreach (float scale in new[] { 1f, 0.9f, 0.8f, 0.7f, 0.6f })
                    for (int i = 0; i < corners.Count; i++)
                    {
                        Vector2 a = corners[i], along = corners[(i + 1) % corners.Count] - a;
                        float length = along.magnitude;
                        along /= length;
                        Vector2 inward = Left(along);
                        Vector3 s = model.size * scale;
                        for (float d = s.x * 0.5f; d <= length - s.x * 0.5f; d += 2f)
                        {
                            Vector2 p = a + along * d + inward * (0.5f + s.z * 0.5f);
                            if (!Holds(block, p, inward, s)) continue;
                            var stalls = Row(block, p + inward * (s.z * 0.5f + BehindStalls + StallLong * 0.5f), inward, out float ahead);
                            // room for everyone first, then a building of its full size and a deep yard
                            float score = stalls.Count * 10f + scale * 20f + ahead * 1.5f;
                            if (score > best) (best, at, front, size, row) = (score, p, inward, s, stalls);
                        }
                    }
                if (row.Count == 0 || !Stand(block, model, at, front, size))
                {
                    One(block, model);
                    return;
                }
                foreach (var p in row) plan.stalls.Add(new CityStall { at = p, front = front, side = side });
                Yard(block, side, at, front, size, row);
            }

            /// <summary>Stalls next to one another on a line, the longest stretch of up to eight nearest its middle.</summary>
            static List<Vector2> Row(CityBlock block, Vector2 middle, Vector2 nose, out float ahead)
            {
                Vector2 across = Left(nose);
                bool Fits(Vector2 p)
                {
                    foreach (float x in new[] { -StallWide * 0.5f - 0.2f, StallWide * 0.5f + 0.2f })
                        foreach (float z in new[] { -StallLong * 0.5f, StallLong * 0.5f + 0.3f })
                            if (!Inside(block.plot, p + across * x + nose * z)) return false;
                    // off over the pavement, not into the next block
                    return Inside(block.kerb, p + nose * 5f);
                }
                var best = new List<Vector2>();
                float off = float.MaxValue;
                foreach (float shift in new[] { 0f, StallWide * 0.5f })
                {
                    var run = new List<Vector2>();
                    for (int k = -12; k <= 13; k++)
                    {
                        Vector2 p = middle + across * (k * StallWide + shift);
                        if (k == 13 || !Fits(p))
                        {
                            run.Clear();
                            continue;
                        }
                        run.Add(p);
                        if (run.Count > CityCopsPlan.Starts) run.RemoveAt(0);
                        float far = Vector2.Distance((run[0] + run[^1]) * 0.5f, middle);
                        if (run.Count > best.Count || run.Count == best.Count && far < off - 0.01f) (best, off) = (new List<Vector2>(run), far);
                    }
                }
                ahead = 0f;
                foreach (var p in best)
                {
                    float d = 0f;
                    while (d < 10f && Inside(block.plot, p + nose * (StallLong * 0.5f + d + 2f))) d += 2f;
                    ahead += d / best.Count;
                }
                return best;
            }

            /// <summary>What stands in a base's yard, none of it before the stalls: for the police a fence, a guard's booth, a sign, a flag, floodlights and cars off duty,
            /// for the robbers their containers.</summary>
            void Yard(CityBlock block, CitySide side, Vector2 at, Vector2 front, Vector3 size, List<Vector2> row)
            {
                Vector2 across = Left(front), middle = (row[0] + row[^1]) * 0.5f;
                float half = Vector2.Distance(row[0], row[^1]) * 0.5f + StallWide * 0.5f;
                // the stalls and all before them, out to the street
                bool InWay(Vector2 p, float room) => Mathf.Abs(Vector2.Dot(p - middle, across)) < half + room && Vector2.Dot(p - middle, front) > -StallLong * 0.5f - 0.3f;
                bool OnHouse(Vector2 p, float room) => Mathf.Abs(Vector2.Dot(p - at, across)) < size.x * 0.5f + room && Mathf.Abs(Vector2.Dot(p - at, front)) < size.z * 0.5f + room;
                var taken = new List<(Vector2 at, float room)>();
                bool Put(PropKind kind, Vector2 p, Vector2 looks, float room)
                {
                    if (!Inside(block.plot, p) || Distance(p, block.plot, true) < room || InWay(p, room + 0.3f) || OnHouse(p, 0.25f) || taken.Any(t => Vector2.Distance(t.at, p) < t.room + room)) return false;
                    Prop(kind, p, looks, Size(kind).y);
                    taken.Add((p, room));
                    return true;
                }

                // out over the pavement anywhere along the row: a piece before each stall, following the kerb
                foreach (var p in row)
                {
                    Vector2 a = p - across * (StallWide * 0.5f), b = p + across * (StallWide * 0.5f), way = Leaves(block.plot, p, front), kerb = Leaves(block.kerb, way - front * 0.5f, front);
                    plan.driveways.Add(new CityDriveway
                    {
                        from = way - front * 0.6f, to = kerb, width = StallWide,
                        corners = new[] { Leaves(block.plot, a, front) - front * 0.6f, Leaves(block.kerb, a, front), Leaves(block.kerb, b, front), Leaves(block.plot, b, front) - front * 0.6f },
                    });
                }

                if (side == CitySide.Robbers)
                {
                    int before = plan.props.Count;
                    Along(block, PropKind.Container, 17f, 1.9f, 0f, 3);
                    Along(block, PropKind.Dumpster, 15f, 1.2f, 6f, 3);
                    for (int i = plan.props.Count - 1; i >= before; i--)
                        if (InWay(plan.props[i].at, plan.props[i].kind == PropKind.Container ? 3.6f : 1.6f)) plan.props.RemoveAt(i);
                    return;
                }

                // open all along the row
                FenceRound(block.plot, FenceKind.Chain, 0.35f, row.Select(p => (Leaves(block.plot, p, front) - front * 0.4f, StallWide + 3f)).ToList());
                // the booth at one end of the way out and the sign at the other, as near the street as they stand
                foreach (var (kind, room) in new[] { (PropKind.Booth, 2.6f), (PropKind.PoliceSign, 2f) })
                {
                    bool stands = false;
                    foreach (float end in kind == PropKind.Booth ? new[] { 1f, -1f } : new[] { -1f, 1f })
                        for (float out1 = 0.5f; out1 < 7f && !stands; out1 += 1.5f)
                        {
                            Vector2 from = middle + across * (end * (half + room + out1));
                            if (!Inside(block.plot, from)) continue;
                            Vector2 edge = Leaves(block.plot, from, front);
                            for (float back = room + 0.3f; back < 8f && !stands; back += 1f) stands = Put(kind, edge - front * back, front, room);
                        }
                }
                // against the wall beside the row
                foreach (float end in new[] { 1f, -1f })
                {
                    Put(PropKind.Floodlight, at + across * (end * (size.x * 0.5f + 1.1f)) + front * (size.z * 0.5f - 0.6f), front, 0.6f);
                    if (!plan.props.Any(p => p.kind == PropKind.Flag)) Put(PropKind.Flag, at + across * (end * (size.x * 0.5f - 0.8f)) + front * (size.z * 0.5f + 0.8f), front, 0.3f);
                }

                // cars off duty along the fence, where they are in nobody's way
                int spare = 0;
                var corners = Corners(block.plot, 0.6f);
                for (int i = 0; i < corners.Count && spare < 4; i++)
                {
                    Vector2 a = corners[i], b = corners[(i + 1) % corners.Count], dir = (b - a).normalized, inward = Left(dir);
                    for (float s = 2.4f; s < Vector2.Distance(a, b) - 2.2f && spare < 4; s += StallWide)
                    {
                        Vector2 p = a + dir * s + inward * 3.5f;
                        bool free = true;
                        // it, and the lane it backs out into
                        foreach (float z in new[] { -2.7f, 0f, 2.6f, 5f, 7.5f })
                            foreach (float x in new[] { -1.6f, 1.6f })
                            {
                                Vector2 q = p + inward * z + dir * x;
                                free &= Inside(block.plot, q) && !OnHouse(q, 0.3f) && (z > 3f || !InWay(q, 0.6f) && Distance(q, block.plot, true) > 0.45f);
                            }
                        if (!free || taken.Any(t => Vector2.Distance(t.at, p) < t.room + 2.6f)) continue;
                        plan.stalls.Add(new CityStall { at = p, front = inward, side = CitySide.None });
                        if (spare % 2 == 0) plan.parked.Add(new CityParked { at = p, front = inward, look = rProps.Next(1 << 16), police = true, quiet = true });
                        taken.Add((p, 2.6f));
                        spare++;
                    }
                }
                foreach (float end in new[] { 1f, -1f })
                    foreach (float back in new[] { 1.2f, 6f })
                    {
                        Vector2 from = middle + across * (end * (half + 2.6f));
                        if (Inside(block.plot, from)) Put(PropKind.Planter, Leaves(block.plot, from, front) - front * back, front, 1.1f);
                    }
            }
        }
    }
}
