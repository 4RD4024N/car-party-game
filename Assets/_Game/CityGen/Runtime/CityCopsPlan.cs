using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static CarParty.Cities.CityGeometry;

namespace CarParty.Cities
{
    /// <summary>Hırsız Polis' places in a planned city: where each side starts, the hideout, the ways out, the loot, and the road points bots drive by and cars are put back on.</summary>
    public sealed class CityCopsPlan
    {
        /// <summary>Bags are a bit each of LootState's mask: 32 at the most.</summary>
        public const int Starts = 8, Loot = 24, LeastLoot = 20, Escapes = 2;

        public readonly List<(Vector2 at, Vector2 front)> police = new(), robbers = new(), roads = new();
        public Vector2 hideout;
        public float hideoutRadius;
        public readonly List<(Vector2 at, float radius)> escapes = new();
        public readonly List<Vector2> loot = new();
        public readonly List<string> problems = new();

        readonly CityPlan plan;
        readonly System.Random random;

        public CityCopsPlan(CityPlan plan, int seed)
        {
            this.plan = plan;
            random = new System.Random(unchecked(seed * 486187739 + 11 * 16777619 + 7));
            var station = plan.blocks.Find(b => b.kind == BlockKind.Police);
            var den = plan.blocks.Find(b => b.kind == BlockKind.Hideout);
            if (station == null || den == null || station.plot.Count < 3 || den.plot.Count < 3)
            {
                problems.Add("no police station or hideout");
                return;
            }
            Roads();
            Yard(station, Centroid(station.plot), police, CitySide.Police);
            Den(den);
            Yard(den, hideout, robbers, CitySide.Robbers);
            Exits(Centroid(station.plot));
            Bags(Centroid(station.plot));
            Check();
        }

        // ---------- roads ----------

        void Roads()
        {
            foreach (var road in plan.roads)
            {
                if (road.outside || !RoadSizes.Drivable(road.kind)) continue;
                float length = road.Length;
                bool wide = RoadSizes.Artery(road.kind);
                int steps = Mathf.Max(1, Mathf.RoundToInt(length / 20f));
                for (int i = 0; i < steps; i++)
                {
                    Vector2 p = At(road.line, length * (i + 0.5f) / steps, out var dir);
                    if (Vector2.Distance(p, plan.roundabout) < plan.roundaboutRadius + 2f) continue;
                    // between the median or the middle line and the parked cars, each side the way it drives
                    float lane = road.kind == RoadKind.Boulevard ? road.Half * 0.5f : 2.2f;
                    if (!wide)
                    {
                        roads.Add((p, i % 2 == 0 ? dir : -dir));
                        continue;
                    }
                    roads.Add((p - Left(dir) * lane, dir));
                    roads.Add((p + Left(dir) * lane, -dir));
                }
            }
            // crossings in the open, so the points on either side of a corner see each other
            foreach (var c in plan.crossings.Distinct())
            {
                if (Vector2.Distance(c, plan.roundabout) < plan.roundaboutRadius) continue;
                var road = plan.roads.Where(r => !r.outside && RoadSizes.Drivable(r.kind)).OrderBy(r => Distance(c, r.line)).First();
                if (Distance(c, road.line) > 0.1f || roads.Any(r => Vector2.Distance(r.at, c) < 4f)) continue;
                Vector2 ahead = road.line.OrderByDescending(p => Vector2.Distance(p, c)).First() - c;
                roads.Add((c, ahead.normalized));
            }
            if (plan.roundaboutRadius > 0f)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var out1 = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    roads.Add((plan.roundabout + out1 * (plan.roundaboutRadius + plan.islandRadius) * 0.5f, Left(out1)));
                }
            foreach (var (at, radius) in plan.islands)
            {
                roads.RemoveAll(r => Vector2.Distance(r.at, at) < radius + 1.8f);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    var out1 = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    roads.Add((at + out1 * (radius + 3.4f), Left(out1)));
                }
            }
            roads.RemoveAll(r => plan.parked.Any(c => Vector2.Distance(c.at, r.at) < 2.6f) || plan.barriers.Any(b => Vector2.Distance(b.at, r.at) < 4f));
        }

        // ---------- starts ----------

        /// <summary>How far a place is from anything that stands (m).</summary>
        /// <remarks>Nothing beyond <paramref name="enough"/> matters to the one who asks: it may answer any number past it.</remarks>
        float Room(Vector2 p, float enough = float.MaxValue)
        {
            float room = enough;
            foreach (var b in plan.buildings)
            {
                Vector2 d = p - b.at;
                // half of width and depth together reach past every corner
                float reach = room + (b.size.x + b.size.z) * 0.5f;
                if (Mathf.Abs(d.x) > reach || Mathf.Abs(d.y) > reach) continue;
                float x = Mathf.Abs(Vector2.Dot(d, Left(b.front))) - b.size.x * 0.5f, z = Mathf.Abs(Vector2.Dot(d, b.front)) - b.size.z * 0.5f;
                room = Mathf.Min(room, x > 0f && z > 0f ? Mathf.Sqrt(x * x + z * z) : Mathf.Max(x, z));
            }
            foreach (var prop in plan.props)
                if (!prop.afloat && prop.kind != PropKind.Lanterns) room = Mathf.Min(room, Vector2.Distance(p, prop.at) - Reach(prop.kind));
            foreach (var car in plan.parked) room = Mathf.Min(room, Vector2.Distance(p, car.at) - 2.4f);
            foreach (var wall in plan.walls)
            {
                float far = room + 0.4f;
                if (p.x < Mathf.Min(wall.from.x, wall.to.x) - far || p.x > Mathf.Max(wall.from.x, wall.to.x) + far || p.y < Mathf.Min(wall.from.y, wall.to.y) - far
                    || p.y > Mathf.Max(wall.from.y, wall.to.y) + far) continue;
                room = Mathf.Min(room, Distance(p, wall.from, wall.to) - 0.3f);
            }
            foreach (var fence in plan.fences)
            {
                if (p.x < Mathf.Min(fence.from.x, fence.to.x) - room || p.x > Mathf.Max(fence.from.x, fence.to.x) + room || p.y < Mathf.Min(fence.from.y, fence.to.y) - room
                    || p.y > Mathf.Max(fence.from.y, fence.to.y) + room) continue;
                room = Mathf.Min(room, Distance(p, fence.from, fence.to) - 0.2f);
            }
            foreach (var barrier in plan.barriers)
            {
                Vector2 across = Left(barrier.along) * (barrier.width * 0.5f);
                room = Mathf.Min(room, Distance(p, barrier.at - across, barrier.at + across) - 0.4f);
            }
            return room;
        }

        static float Reach(PropKind kind) => kind switch
        {
            PropKind.Playground or PropKind.Gazebo or PropKind.Fountain => 7f,
            PropKind.SiteFrame => 9f,
            PropKind.Excavator or PropKind.Billboard or PropKind.Crane => 4.6f,
            PropKind.Container or PropKind.Jersey or PropKind.Goal => 3.6f,
            PropKind.Gate or PropKind.Spoil or PropKind.Bricks or PropKind.Pipes => 3f,
            _ => 1.6f,
        };

        // in the row of stalls before the building, from its middle outwards; what does not fit there elsewhere in the yard, then on the street outside
        void Yard(CityBlock block, Vector2 near, List<(Vector2, Vector2)> starts, CitySide own)
        {
            var row = plan.stalls.Where(s => s.side == own).ToList();
            if (row.Count > 0)
            {
                Vector2 centre = row.Aggregate(Vector2.zero, (sum, s) => sum + s.at) / row.Count;
                foreach (var s in row.OrderBy(s => Vector2.Distance(s.at, centre)).Take(Starts)) starts.Add((s.at, s.front));
            }
            if (starts.Count >= Starts) return;
            // nobody right behind or before another
            bool Queues(Vector2 p) => starts.Any(s => Mathf.Abs(Vector2.Dot(p - s.Item1, Left(s.Item2))) < 3.2f && Mathf.Abs(Vector2.Dot(p - s.Item1, s.Item2)) < 12f);
            var building = plan.buildings.Find(b => Inside(block.plot, b.at));
            Vector2 front = building.model != null ? building.front : Vector2.up, side = Left(front);
            var min = block.plot[0];
            var max = min;
            foreach (var p in block.plot)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            float reach = (max - min).magnitude * 0.5f;
            Vector2 middle = (min + max) * 0.5f;
            var free = new List<Vector2>();
            for (float x = -reach; x <= reach; x += 3.6f)
                for (float z = -reach; z <= reach; z += 6.4f)
                {
                    Vector2 p = middle + side * x + front * z;
                    if (Inside(block.plot, p + front * 2.2f) && Inside(block.plot, p - front * 2.2f) && Room(p + front * 1.4f, 1.5f) > 1.4f && Room(p - front * 1.4f, 1.5f) > 1.4f) free.Add(p);
                }
            foreach (var p in free.OrderBy(p => Vector2.Distance(p, near)))
                if (starts.Count < Starts && !Queues(p)) starts.Add((p, front));
            foreach (var road in roads.OrderBy(r => Vector2.Distance(r.at, near)))
            {
                if (starts.Count >= Starts) break;
                if (!Queues(road.at) && !starts.Any(s => Vector2.Distance(s.Item1, road.at) < 5f) && Room(road.at) > 0.5f) starts.Add(road);
            }
        }

        void Den(CityBlock block)
        {
            var min = block.plot[0];
            var max = min;
            foreach (var p in block.plot)
            {
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            hideout = Centroid(block.plot);
            float best = -1f;
            for (float x = min.x; x <= max.x; x += 1f)
                for (float y = min.y; y <= max.y; y += 1f)
                {
                    var p = new Vector2(x, y);
                    if (!Inside(block.plot, p)) continue;
                    float room = Mathf.Min(Room(p), Distance(p, block.plot, true));
                    if (room > best) (best, hideout) = (room, p);
                }
            // it may reach out over the pavement, so a car slips in from the street
            hideoutRadius = Mathf.Clamp(best + 2.5f, 8f, 13f);
        }

        // ---------- ways out and loot ----------

        void Exits(Vector2 station)
        {
            var ends = new List<Vector2>();
            // out past the road works, not through the cordon, while there are enough of those
            bool quiet = plan.barriers.Count(b => b.kind != CityEnd.Police) >= Escapes;
            foreach (var barrier in plan.barriers)
            {
                if (quiet && barrier.kind == CityEnd.Police) continue;
                var road = plan.roads.Where(r => RoadSizes.Drivable(r.kind)).OrderBy(r => Distance(barrier.at, r.line)).First();
                if (RoadSizes.Artery(road.kind)) ends.Add(barrier.at + barrier.inward * 10f);
            }
            var taken = new List<Vector2> { station, hideout };
            while (escapes.Count < Escapes && ends.Count > 0)
            {
                Vector2 pick = ends.OrderByDescending(p => taken.Min(t => Vector2.Distance(t, p))).First();
                ends.Remove(pick);
                taken.Add(pick);
                escapes.Add((pick, 9f));
            }
        }

        void Bags(Vector2 station)
        {
            bool Far(Vector2 p, float bases) => Vector2.Distance(p, station) > bases && Vector2.Distance(p, hideout) > bases && escapes.All(e => Vector2.Distance(e.at, p) > 28f);
            var open = new List<Vector2>();
            foreach (var block in plan.blocks)
            {
                if (block.outside || block.plot.Count < 3 || block.kind is BlockKind.Police or BlockKind.Hideout or BlockKind.Housing or BlockKind.Villas) continue;
                var min = block.plot[0];
                var max = min;
                foreach (var p in block.plot)
                {
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
                // the long shore is worth a few, an ordinary yard one
                for (int n = 0; n < (block.kind == BlockKind.Shore ? 6 : 1); n++)
                {
                    float best = 2.2f;
                    Vector2? spot = null;
                    for (int i = 0; i < 60; i++)
                    {
                        var p = new Vector2(Mathf.Lerp(min.x, max.x, (float)random.NextDouble()), Mathf.Lerp(min.y, max.y, (float)random.NextDouble()));
                        // near enough to a street that is driven: the shore runs on past the fences
                        if (!Inside(block.plot, p) || roads.Min(r => Vector2.Distance(r.at, p)) > 32f) continue;
                        float room = Mathf.Min(Room(p, 5f), Distance(p, block.plot, true) + 1.5f, 5f);
                        if (room > best && InReach(p)) (best, spot) = (room, p);
                    }
                    if (spot != null && Far(spot.Value, 45f)) open.Add(spot.Value);
                }
            }
            var alleys = plan.roads.Where(r => !r.outside && r.kind is RoadKind.Alley or RoadKind.Lane && !r.outside).Select(r => At(r.line, r.Length * 0.5f, out _)).Where(p => Far(p, 45f) && Room(p) > 1.5f).ToList();
            var streets = roads.Select(r => r.at).Where(p => Far(p, 55f) && Room(p) > 1.5f).ToList();
            Pick(open, 10);
            Pick(alleys, 16);
            Pick(streets, Loot);
        }

        // a car gets to it in a straight line from some street, past the tables and trees
        bool InReach(Vector2 p)
        {
            foreach (var road in roads)
            {
                float far = Vector2.Distance(road.at, p);
                if (far > 32f) continue;
                bool clear = true;
                for (float s = 1.5f; s < far && clear; s += 1.5f) clear = Room(Vector2.Lerp(p, road.at, s / far), 1.4f) > 1.3f;
                if (clear) return true;
            }
            return false;
        }

        void Pick(List<Vector2> from, int until)
        {
            while (loot.Count < until && from.Count > 0)
            {
                Vector2 best = loot.Count == 0 ? from[random.Next(from.Count)] : from.OrderByDescending(p => loot.Min(l => Vector2.Distance(l, p))).First();
                from.Remove(best);
                if (loot.Count == 0 || loot.Min(l => Vector2.Distance(l, best)) > 18f) loot.Add(best);
            }
        }

        void Check()
        {
            if (police.Count < Starts) problems.Add($"{police.Count} police starts");
            if (robbers.Count < Starts) problems.Add($"{robbers.Count} robber starts");
            if (escapes.Count < Escapes) problems.Add($"{escapes.Count} ways out");
            if (loot.Count < LeastLoot) problems.Add($"{loot.Count} loot points");
            float between = Vector2.Distance(hideout, Centroid(plan.blocks.Find(b => b.kind == BlockKind.Police).plot));
            if (between < 110f) problems.Add($"hideout {between:0} m from the police station");
            foreach (var (at, _) in police.Concat(robbers))
                if (Room(at) < 0.4f) problems.Add($"start at {at} stands in something");
            // the mode knows the hideout by the robbers starting within its radius and 25 m
            Vector2 middle = robbers.Aggregate(Vector2.zero, (sum, r) => sum + r.at) / Mathf.Max(1, robbers.Count);
            if (Vector2.Distance(middle, hideout) > hideoutRadius + 20f) problems.Add("robbers start too far from the hideout");
        }
    }
}
