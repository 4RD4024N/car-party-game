using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A road graph for bots, made from points on the streets (the city's markers): two points are linked when a
    /// car-wide sweep between them hits nothing fixed (props that can be knocked over don't count). A bot drives
    /// straight at its target when it can see it, otherwise along the shortest chain of points (A*).
    /// </summary>
    public class BotNavGraph
    {
        const float SweepRadius = 1.1f;
        const float SweepHeight = 1.5f;
        static readonly RaycastHit[] Hits = new RaycastHit[32];
        static readonly Collider[] Overlaps = new Collider[32];

        readonly Vector3[] nodes;
        readonly List<int>[] links;

        public BotNavGraph(IEnumerable<Transform> points, float maxLink = 75f) : this(Positions(points), maxLink) { }

        static IEnumerable<Vector3> Positions(IEnumerable<Transform> points)
        {
            foreach (var p in points)
                if (p) yield return p.position;
        }

        public BotNavGraph(IEnumerable<Vector3> points, float maxLink = 75f)
        {
            nodes = new List<Vector3>(points).ToArray();
            links = new List<int>[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) links[i] = new List<int>();

            // Every pair in reach is swept at once on the job threads: one after another on the main thread, a map's
            // thousands of sweeps held up a whole frame. The batched sweeps leave out what the sphere already touches
            // where it starts, which the single ones in Clear report, so the start points are looked at first.
            var starts = new Start[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) starts[i] = StartAt(nodes[i]);
            var pairs = new List<(int a, int b)>();
            for (int i = 0; i < nodes.Length; i++)
            for (int j = i + 1; j < nodes.Length; j++)
            {
                if (Vector3.Distance(nodes[i], nodes[j]) > maxLink) continue;
                if (!Sweep(nodes[i], nodes[j], out _, out _, out _)) Link(i, j);
                else if (starts[i] == Start.Free) pairs.Add((i, j));
                else if (starts[i] == Start.Unsure && Clear(nodes[i], nodes[j])) Link(i, j);
            }
            if (pairs.Count == 0) return;

            var commands = new NativeArray<SpherecastCommand>(pairs.Count, Allocator.TempJob);
            var results = new NativeArray<RaycastHit>(pairs.Count * Hits.Length, Allocator.TempJob);
            var query = new QueryParameters(~0, false, QueryTriggerInteraction.Ignore, false);
            for (int k = 0; k < pairs.Count; k++)
            {
                Sweep(nodes[pairs[k].a], nodes[pairs[k].b], out var from, out var direction, out float distance);
                commands[k] = new SpherecastCommand(from, SweepRadius, direction, query, distance);
            }
            SpherecastCommand.ScheduleBatch(commands, results, 16, Hits.Length).Complete();
            for (int k = 0; k < pairs.Count; k++)
            {
                bool clear = true;
                for (int h = k * Hits.Length; h < (k + 1) * Hits.Length; h++)
                {
                    var collider = results[h].collider;
                    if (!collider) break; // the rest of this sweep's slots are empty
                    if (!collider.attachedRigidbody)
                    {
                        clear = false;
                        break;
                    }
                }
                if (clear) Link(pairs[k].a, pairs[k].b);
            }
            commands.Dispose();
            results.Dispose();
        }

        void Link(int a, int b)
        {
            links[a].Add(b);
            links[b].Add(a);
        }

        public int Count => nodes.Length;

        /// <summary>Links between points (each counted once), and how many points have none.</summary>
        public int LinkCount
        {
            get
            {
                int total = 0;
                foreach (var l in links) total += l.Count;
                return total / 2;
            }
        }

        public int IsolatedCount
        {
            get
            {
                int isolated = 0;
                foreach (var l in links) if (l.Count == 0) isolated++;
                return isolated;
            }
        }

        /// <summary>Nothing fixed in the way of a car driving from a to b.</summary>
        public static bool Clear(Vector3 a, Vector3 b)
        {
            if (!Sweep(a, b, out var from, out var direction, out float distance)) return true;
            int count = Physics.SphereCastNonAlloc(from, SweepRadius, direction, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (!Hits[i].collider.attachedRigidbody) return false; // cars and props move out of the way
            return true;
        }

        enum Start { Free, Blocked, Unsure }

        // How a sweep from this point begins: touching nothing fixed, blocked from the start (Clear's single sweep
        // reports what it overlaps there), or touching a concave mesh - whether a sweep reports that one depends on
        // which way it goes, so those are swept one by one as before.
        static Start StartAt(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point + Vector3.up * SweepHeight, SweepRadius, Overlaps, ~0, QueryTriggerInteraction.Ignore);
            var start = Start.Free;
            for (int i = 0; i < count; i++)
            {
                if (Overlaps[i].attachedRigidbody) continue;
                if (Overlaps[i] is MeshCollider { convex: false }) start = Start.Unsure;
                else return Start.Blocked;
            }
            return start;
        }

        /// <summary>The car-high sweep from a to b, or false when they are too close to need one.</summary>
        static bool Sweep(Vector3 a, Vector3 b, out Vector3 from, out Vector3 direction, out float distance)
        {
            a.y += SweepHeight;
            b.y += SweepHeight;
            Vector3 delta = b - a;
            distance = delta.magnitude;
            from = a;
            direction = distance > 0f ? delta / distance : Vector3.forward;
            return distance >= 0.5f;
        }

        /// <summary>The points to drive through from <paramref name="from"/> to <paramref name="to"/> (ending at to).</summary>
        public List<Vector3> Path(Vector3 from, Vector3 to)
        {
            var path = new List<Vector3>();
            if (nodes.Length == 0 || Clear(from, to))
            {
                path.Add(to);
                return path;
            }
            int start = NearestVisible(from), goal = NearestVisible(to);
            if (start < 0 || goal < 0)
            {
                path.Add(to);
                return path;
            }

            // A* over the links, by straight-line distance.
            var cost = new Dictionary<int, float> { [start] = 0f };
            var cameFrom = new Dictionary<int, int>();
            var open = new List<int> { start };
            var closed = new HashSet<int>();
            while (open.Count > 0)
            {
                int current = open[0];
                float best = cost[current] + Vector3.Distance(nodes[current], nodes[goal]);
                for (int i = 1; i < open.Count; i++)
                {
                    float f = cost[open[i]] + Vector3.Distance(nodes[open[i]], nodes[goal]);
                    if (f < best)
                    {
                        best = f;
                        current = open[i];
                    }
                }
                if (current == goal) break;
                open.Remove(current);
                closed.Add(current);
                foreach (int next in links[current])
                {
                    if (closed.Contains(next)) continue;
                    float g = cost[current] + Vector3.Distance(nodes[current], nodes[next]);
                    if (cost.TryGetValue(next, out float known) && known <= g) continue;
                    cost[next] = g;
                    cameFrom[next] = current;
                    if (!open.Contains(next)) open.Add(next);
                }
            }

            if (!cost.ContainsKey(goal))
            {
                path.Add(nodes[start]); // cut off: at least get onto the road network
                path.Add(to);
                return path;
            }
            var chain = new List<int> { goal };
            while (cameFrom.TryGetValue(chain[chain.Count - 1], out int previous)) chain.Add(previous);
            chain.Reverse();
            foreach (int node in chain) path.Add(nodes[node]);
            path.Add(to);
            // Skip ahead to the furthest point already in sight: replanning never sends the car back to a point
            // it has passed.
            for (int k = path.Count - 1; k > 0; k--)
            {
                if (!Clear(from, path[k])) continue;
                path.RemoveRange(0, k);
                break;
            }
            return path;
        }

        // The closest point that can be driven to in a straight line (of the ten closest).
        int NearestVisible(Vector3 position)
        {
            var order = new List<int>(nodes.Length);
            for (int i = 0; i < nodes.Length; i++) order.Add(i);
            order.Sort((a, b) => (nodes[a] - position).sqrMagnitude.CompareTo((nodes[b] - position).sqrMagnitude));
            for (int i = 0; i < order.Count && i < 10; i++)
                if (Clear(position, nodes[order[i]])) return order[i];
            return order.Count > 0 ? order[0] : -1;
        }
    }
}
