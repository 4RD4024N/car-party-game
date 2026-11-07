using System;
using System.Collections.Generic;

namespace CarParty.Modes
{
    /// <summary>
    /// Banliyö's plan, in plain numbers (x, z in metres from the map's middle; no Unity in here, so it can be checked on its
    /// own): one big wavy loop road, an S-shaped street across it past the school and the police station, a crescent on the
    /// south side, and twelve cul-de-sacs. A cul-de-sac is a walled stem with a one-way ring at its end (anticlockwise seen
    /// from above: right-hand traffic keeps the island on its left), so a car that drives in comes out again and nothing stalls.
    /// <para>
    /// The street traffic (<see cref="TrafficSim"/>) only knows straight lanes between nodes, and slows hard at any turn of
    /// 10 degrees or more. So a curve is many short lanes bending under 9 degrees each, through nodes of their own (one chain
    /// each way). Where two chains meet at a real crossing the arriving lane's <see cref="Lane.from"/> is set to the first
    /// node of the same road's chain the other way: that is what the sim and the bots read as "straight back", and leave out.
    /// </para>
    /// </summary>
    public sealed class TrafficSubLayout
    {
        public const float RoadHalf = 6f, LaneOffset = 3f, KerbWidth = 0.3f, PaveWidth = 2.4f;
        /// <summary>From a road's middle to its pavement's far edge.</summary>
        public const float Corridor = RoadHalf + KerbWidth + PaveWidth;
        public const float StopBack = 9.5f;
        /// <summary>A cul-de-sac: island, lane and outer radius of its ring.</summary>
        public const float RingIsland = 8f, RingLane = 14f, RingOuter = 20f;
        public const float RingCorridor = RingOuter + KerbWidth + PaveWidth;
        /// <summary>Half the square that is played on: the wall's inner face is just outside.</summary>
        public const float Playable = 221.5f;
        const float MaxLane = 26f, MinLane = 5.6f, MaxBend = 8.5f, MaxLead = 4.2f, Dense = 0.5f;
        const int RingSegments = 7;
        const float RingEntryTrim = 3f, RingTrim = 2f;
        /// <summary>A cul-de-sac's house, from the ring's middle.</summary>
        const float RingLotRadius = 34.7f;
        const float StemFence = 10f;

        // House A, B, C: width, depth, height (the models' size).
        public static readonly (float w, float d, float h)[] Houses = { (15.2f, 10.8f, 6f), (13f, 10.8f, 9.1f), (16f, 11f, 7.3f) };
        /// <summary>Where each house's garage is, along its own right (driveway's middle).</summary>
        static readonly float[] Garage = { 4.3f, -3.6f, 5.1f };
        public const float YardWidth = 17f, YardDepth = 8f;

        public readonly struct V
        {
            public readonly float x, z;
            public V(float x, float z) { this.x = x; this.z = z; }
            public static V operator +(V a, V b) => new(a.x + b.x, a.z + b.z);
            public static V operator -(V a, V b) => new(a.x - b.x, a.z - b.z);
            public static V operator *(V a, float k) => new(a.x * k, a.z * k);
            public float Length => (float)Math.Sqrt(x * x + z * z);
            public V Unit { get { float l = Length; return l > 1e-6f ? new V(x / l, z / l) : new V(0f, 1f); } }
            /// <summary>The right of this heading (seen from above, x to the right and z up).</summary>
            public V Right => new(z, -x);
            public float Yaw => (float)(Math.Atan2(x, z) * 180.0 / Math.PI);
            public static float Dot(V a, V b) => a.x * b.x + a.z * b.z;
            public static float Angle(V a, V b)
            {
                float c = Dot(a.Unit, b.Unit);
                return (float)(Math.Acos(Math.Max(-1f, Math.Min(1f, c))) * 180.0 / Math.PI);
            }
            public V Turned(float degrees)
            {
                double r = degrees * Math.PI / 180.0;
                float c = (float)Math.Cos(r), s = (float)Math.Sin(r);
                return new V(x * c - z * s, x * s + z * c);
            }
        }

        public sealed class Lane
        {
            public int from, origin, to;
            public V start, end;
            public V[] detour;
            public bool ring;
            public float Length => (end - start).Length;
            public V Dir => (end - start).Unit;
        }

        public sealed class Road
        {
            public V[] c;
            public V[] n; // the right of the way it runs
            public bool branch, stem;
            /// <summary>Metres from each end that the asphalt, the kerb and the pavement leave free.</summary>
            public float asphalt0, asphalt1, kerb0, kerb1, pave0, pave1;
            public float Length => (c.Length - 1) * Dense;
            public static float Step => Dense;
        }

        public sealed class Lot
        {
            public V at, facing;
            public int variant;
            public float w, d, h;
            public V driveMiddle;
            public float driveLength;
            public V mailbox;
            public bool car, yard;
            public V carAt;
            public int lawn;
        }

        public struct Rect
        {
            public float x0, x1, z0, z1;
            public Rect(float x0, float x1, float z0, float z1) { this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; }
            public bool Has(V p, float margin) => p.x > x0 - margin && p.x < x1 + margin && p.z > z0 - margin && p.z < z1 + margin;
        }

        public readonly List<V> Nodes = new();
        public readonly List<Lane> Lanes = new();
        public readonly List<List<int>> Out = new();
        public readonly List<Road> Roads = new();
        public readonly List<(V at, V u)> Rings = new();
        public readonly List<(V at, V arm)> Junctions = new();
        public readonly List<(V at, V arm)> Mouths = new();
        public readonly List<Lot> Lots = new();
        public readonly List<(V a, V b)> Fences = new();
        public readonly List<(V at, float height)> Trees = new();
        public readonly List<(V at, V facing)> Lamps = new();
        public readonly List<(V at, V facing)> StopSigns = new();
        public readonly List<(V at, V dir)> StopBars = new();
        public readonly List<V> Sprinklers = new();
        public readonly List<V> NavPoints = new();
        public readonly List<(V at, V dir)> HiderSpawns = new();
        public readonly List<(V at, V dir)> HunterSpawns = new();

        // The places that are not houses and gardens.
        public static readonly Rect SchoolGround = new(-48f, 48f, 26.7f, 120f);
        public static readonly Rect StationGround = new(-26f, 26f, -32f, 9.3f);
        public static readonly Rect ParkGround = new(-27f, 27f, -118f, -74f);
        /// <summary>The school's asphalt drop-off, off the street's north side.</summary>
        public static readonly Rect DropOff = new(-20f, 20f, 24f, 36f);
        public const float ConnectorZ = 18f;

        readonly Random random = new(19850714);
        readonly List<V> roadPoints = new();
        readonly List<(V at, V f, float w, float d)> taken = new();

        public TrafficSubLayout()
        {
            MakeRoads();
            SchoolDetour();
            for (int i = 0; i < Rings.Count; i++) RingLots(i);
            RoadLots();
            Scatter();
            Street();
            Spawns();
        }

        // ================= The roads =================

        struct W
        {
            public V p;
            public V? t;
            public W(float x, float z, V? t = null) { p = new V(x, z); this.t = t; }
            public W(V p, V? t = null) { this.p = p; this.t = t; }
        }

        static V D(float x, float z) => new V(x, z).Unit;

        int NewNode(V at)
        {
            Nodes.Add(at);
            Out.Add(new List<int>());
            return Nodes.Count - 1;
        }

        void MakeRoads()
        {
            const float s = 10f; // every road leaves a crossing dead straight
            // The loop's crossings, anticlockwise from the south-west corner: place, the way the loop runs through it, and
            // what branches off (null: nothing). A branch's ring is given by its middle and the way the stem comes into it.
            var loop = new (V at, V t)[]
            {
                (new V(-97.5f, -113.4f), new V(0.773f, -0.634f).Unit), (new V(-38f, -132f), D(1f, 0f)), (new V(0f, -132f), D(1f, 0f)), (new V(38f, -132f), D(1f, 0f)),
                (new V(97.5f, -113.4f), new V(0.773f, 0.634f).Unit), (new V(126f, -66f), D(0.2f, 1f)), (new V(134f, 0f), D(0f, 1f)), (new V(126f, 62f), D(-0.2f, 1f)),
                (new V(96f, 112f), new V(-0.773f, 0.634f).Unit), (new V(0f, 132f), D(-1f, 0f)), (new V(-96f, 112f), new V(-0.773f, -0.634f).Unit),
                (new V(-126f, 62f), D(-0.2f, -1f)), (new V(-134f, 0f), D(0f, -1f)), (new V(-126f, -66f), D(0.2f, -1f)),
            };

            var node = new int[loop.Length];
            for (int i = 0; i < loop.Length; i++)
            {
                node[i] = NewNode(loop[i].at);
                Junctions.Add((loop[i].at, loop[i].t));
            }

            for (int i = 0; i < loop.Length; i++)
            {
                int j = (i + 1) % loop.Length;
                var points = new List<W> { new(loop[i].at, loop[i].t), new(loop[i].at + loop[i].t * s, loop[i].t) };
                points.Add(new W(loop[j].at - loop[j].t * s, loop[j].t));
                points.Add(new W(loop[j].at, loop[j].t));
                var road = MakeRoad(points, false);
                Chains(road, node[i], node[j], null);
            }

            // The street across the middle: straight past the school (one lane each way there, for the drop-off's loop).
            {
                var e = D(1f, 0f);
                var points = new List<W>
                {
                    new(loop[12].at, e), new(loop[12].at + e * s, e), new(-85f, 9f),
                    new(-40f, ConnectorZ, e), new(40f, ConnectorZ, e), new(85f, 9f),
                    new(loop[6].at - e * s, e), new(loop[6].at, e),
                };
                var road = MakeRoad(points, true);
                road.asphalt1 = RoadHalf;
                road.kerb1 = road.pave1 = Corridor;
                Chains(road, node[12], node[6], new[] { new V(-19f, ConnectorZ), new V(19f, ConnectorZ) });
            }

            // The crescent over the south side, round the little park.
            {
                var n = D(0f, 1f);
                var points = new List<W>
                {
                    new(loop[1].at, n), new(-38f, -96f, n), new(-26.87f, -69.13f, D(1f, 1f)), new(0f, -58f, D(1f, 0f)), new(26.87f, -69.13f, D(1f, -1f)),
                    new(38f, -96f, D(0f, -1f)), new(loop[3].at, D(0f, -1f)),
                };
                var road = MakeRoad(points, true);
                road.asphalt1 = RoadHalf;
                road.kerb1 = road.pave1 = Corridor;
                Chains(road, node[1], node[3], null);
            }

            // The twelve cul-de-sacs: from a crossing of the loop, an arm, sometimes a curve in it, into its ring.
            V E = D(1f, 0f), W_ = D(-1f, 0f), N = D(0f, 1f), S = D(0f, -1f);
            CulDeSac(node[0], loop[0].at, new V(-0.634f, -0.773f).Unit, new V(-172f, -172f), D(-1f, -0.8f));
            CulDeSac(node[2], loop[2].at, S, new V(0f, -180f), S);
            CulDeSac(node[4], loop[4].at, new V(0.634f, -0.773f).Unit, new V(172f, -172f), D(1f, -0.8f));
            CulDeSac(node[5], loop[5].at, D(-1f, 0.2f), new V(85f, -58f), D(-1f, 0.2f));
            CulDeSac(node[6], loop[6].at, E, new V(181f, 0f), E);
            CulDeSac(node[7], loop[7].at, D(-1f, -0.2f), new V(85f, 54f), D(-1f, -0.2f));
            CulDeSac(node[8], loop[8].at, new V(0.634f, 0.773f).Unit, new V(172f, 172f), D(1f, 0.8f));
            CulDeSac(node[9], loop[9].at, N, new V(0f, 180f), N);
            CulDeSac(node[10], loop[10].at, new V(-0.634f, 0.773f).Unit, new V(-172f, 172f), D(-1f, 0.8f));
            CulDeSac(node[11], loop[11].at, D(1f, -0.2f), new V(-85f, 54f), D(1f, -0.2f));
            CulDeSac(node[12], loop[12].at, W_, new V(-181f, 0f), W_);
            CulDeSac(node[13], loop[13].at, D(1f, 0.2f), new V(-85f, -58f), D(1f, 0.2f));

            foreach (var road in Roads)
                for (int i = 0; i < road.c.Length; i += 4) roadPoints.Add(road.c[i]);
            foreach (var road in Roads)
                for (float a = 0f; a <= road.Length; a += 16f) NavPoints.Add(road.c[Math.Min(road.c.Length - 1, (int)(a / Dense))]);
        }

        void CulDeSac(int junction, V at, V arm, V ring, V u)
        {
            float along = (float)Math.Sqrt(RingLane * RingLane - LaneOffset * LaneOffset) + RingEntryTrim + RingTrim - 0.5f;
            var points = new List<W> { new(at, arm), new(at + arm * 12f, arm) };
            float straight = (ring - at).Length > 60f ? 36f : along + 2f;
            points.Add(new W(ring - u * straight, u));
            points.Add(new W(ring - u * along, u));
            var road = MakeRoad(points, true);
            road.stem = true;
            // The asphalt reaches the ring's edge, the kerb and the pavement run into the ring's.
            float asphaltEnd = (float)Math.Sqrt(RingOuter * RingOuter - RoadHalf * RoadHalf);
            road.asphalt1 = asphaltEnd - along;
            road.kerb1 = 19.5f - along;
            road.pave1 = 21f - along;

            Rings.Add((ring, u));
            V right = u.Right;
            float depth = (float)Math.Sqrt(RingLane * RingLane - LaneOffset * LaneOffset);
            V first = (right * LaneOffset - u * depth);
            V last = (right * -LaneOffset - u * depth);
            double a0 = Math.Atan2(first.z, first.x);
            double sweep = 2.0 * Math.PI - 2.0 * Math.Asin(LaneOffset / RingLane);
            var nodes = new int[RingSegments + 1];
            var points2 = new V[RingSegments + 1];
            for (int k = 0; k <= RingSegments; k++)
            {
                double t = a0 + sweep * k / RingSegments;
                points2[k] = k == RingSegments ? ring + last : ring + new V((float)Math.Cos(t), (float)Math.Sin(t)) * RingLane;
                nodes[k] = NewNode(points2[k]);
            }
            for (int k = 0; k < RingSegments; k++)
            {
                V dir = (points2[k + 1] - points2[k]).Unit;
                var lane = AddLane(nodes[k], nodes[k + 1], points2[k] + dir * (k == 0 ? RingEntryTrim : RingTrim),
                    points2[k + 1] - dir * (k == RingSegments - 1 ? RingEntryTrim : RingTrim));
                lane.ring = true;
                NavPoints.Add(points2[k]);
            }
            NavPoints.Add(points2[RingSegments]);
            Chains(road, junction, nodes[0], null, nodes[RingSegments]);

            // The stem's walls: a fence each side, all along, from just past the crossing to where the ring's houses start.
            float wall = road.Length + along - 33f; // 33 m before the ring's middle
            for (int side = -1; side <= 1; side += 2)
            {
                V previous = default;
                bool any = false;
                for (float a = 10f; ; a += 12f)
                {
                    float at2 = Math.Min(a, wall);
                    int i = Math.Min(road.c.Length - 1, (int)(at2 / Dense));
                    V p = road.c[i] + road.n[i] * (side * StemFence);
                    if (any && (p - previous).Length > 1.2f) Fences.Add((previous, p));
                    previous = p;
                    any = true;
                    if (a >= wall) break;
                }
            }
        }

        Lane AddLane(int origin, int to, V start, V end)
        {
            var lane = new Lane { from = origin, origin = origin, to = to, start = start, end = end };
            Lanes.Add(lane);
            Out[origin].Add(Lanes.Count - 1);
            return lane;
        }

        // Dense points along the way-points (each span a cubic with the given or the neighbours' direction).
        Road MakeRoad(List<W> ways, bool branch)
        {
            var raw = new List<V>();
            for (int i = 0; i + 1 < ways.Count; i++)
            {
                W a = ways[i], b = ways[i + 1];
                float chord = (b.p - a.p).Length;
                V ta = (a.t ?? ((ways[i + 1].p - ways[Math.Max(0, i - 1)].p).Unit)) * chord;
                V tb = (b.t ?? ((ways[Math.Min(ways.Count - 1, i + 2)].p - ways[i].p).Unit)) * chord;
                int steps = Math.Max(4, (int)(chord * 4f));
                for (int k = 0; k < steps; k++)
                {
                    float t = (float)k / steps, t2 = t * t, t3 = t2 * t;
                    raw.Add(a.p * (2 * t3 - 3 * t2 + 1) + ta * (t3 - 2 * t2 + t) + b.p * (-2 * t3 + 3 * t2) + tb * (t3 - t2));
                }
            }
            raw.Add(ways[ways.Count - 1].p);

            var c = new List<V> { raw[0] };
            float over = 0f;
            for (int i = 1; i < raw.Count; i++)
            {
                V from = raw[i - 1];
                float d = (raw[i] - from).Length;
                while (over + d >= Dense)
                {
                    float t = (Dense - over) / d;
                    from = from + (raw[i] - from) * t;
                    c.Add(from);
                    d = (raw[i] - from).Length;
                    over = 0f;
                }
                over += d;
            }
            // The last point exactly on the end.
            if ((c[c.Count - 1] - raw[raw.Count - 1]).Length > Dense * 0.5f) c.Add(raw[raw.Count - 1]);
            else c[c.Count - 1] = raw[raw.Count - 1];

            var road = new Road { c = c.ToArray(), n = new V[c.Count], branch = branch };
            for (int i = 0; i < c.Count; i++)
            {
                V t = (c[Math.Min(c.Count - 1, i + 1)] - c[Math.Max(0, i - 1)]).Unit;
                road.n[i] = t.Right;
            }
            if (branch)
            {
                road.asphalt0 = RoadHalf;
                road.kerb0 = road.pave0 = Corridor;
            }
            Roads.Add(road);
            return road;
        }

        /// <summary>
        /// The two chains of lanes along a road, from crossing <paramref name="a"/> to crossing <paramref name="b"/>
        /// (<paramref name="ringOut"/>: the road ends in a ring, <paramref name="b"/> its first node and this its last).
        /// </summary>
        void Chains(Road road, int a, int b, V[] pins, int ringOut = -1)
        {
            int n = road.c.Length;
            bool ring = ringOut >= 0;
            int stop = (int)(StopBack / Dense);
            int endIndex = ring ? n - 1 : n - 1 - stop;

            var forward = Select(road, false, stop, endIndex, pins);
            var backward = Select(road, true, ring ? 0 : stop, n - 1 - stop, pins);

            var there = LaneChain(forward, a, b);
            var back = LaneChain(backward, ring ? ringOut : b, a);
            // "Straight back" at each crossing: see the class's note.
            if (!ring) there[there.Count - 1].from = back[0].to;
            back[back.Count - 1].from = there[0].to;
        }

        List<Lane> LaneChain(List<V> points, int first, int last)
        {
            var result = new List<Lane>();
            int previous = first;
            for (int i = 0; i + 1 < points.Count; i++)
            {
                int to = i + 2 == points.Count ? last : NewNode(points[i + 1]);
                result.Add(AddLane(previous, to, points[i], points[i + 1]));
                previous = to;
            }
            return result;
        }

        // The points of one way's chain, right of the middle: as long as a lane may be, bending under MaxBend from the last.
        static List<V> Select(Road road, bool reversed, int from, int to, V[] pins)
        {
            int n = road.c.Length;
            V[] o = new V[n];
            for (int i = 0; i < n; i++)
            {
                int k = reversed ? n - 1 - i : i;
                o[i] = road.c[k] + road.n[k] * (reversed ? -LaneOffset : LaneOffset);
            }
            var pinIndex = new List<int>();
            if (pins != null)
                foreach (var pin in pins)
                {
                    int best = 0;
                    float bestD = float.MaxValue;
                    for (int i = 0; i < n; i++)
                    {
                        float d = (o[i] - pin).Length;
                        if (d < bestD) { bestD = d; best = i; }
                    }
                    pinIndex.Add(best);
                }
            pinIndex.Sort();

            int minSteps = (int)(MinLane / Dense);
            var result = new List<V> { o[from] };
            V previous = (o[Math.Min(to, from + 2)] - o[from]).Unit;
            int at = from;
            while (at < to)
            {
                int next = Math.Min(to, at + minSteps);
                int pinned = -1;
                if (pinIndex.Count == 2 && at == pinIndex[0]) pinned = pinIndex[1];
                if (pinned >= 0) next = pinned;
                else
                {
                    for (int j = at + minSteps; j <= to; j++)
                    {
                        float length = (o[j] - o[at]).Length;
                        if (length > MaxLane) break;
                        V chord = o[j] - o[at];
                        // Not past a bend's start: the next lane has to go on from here under the limit too.
                        if (V.Angle(previous, chord) > MaxBend || V.Angle(chord, o[Math.Min(n - 1, j + 2)] - o[j]) > MaxLead) break;
                        next = j;
                    }
                    foreach (int p in pinIndex)
                        if (p > at && p - next < minSteps) { next = p; break; }
                }
                if (to - next < minSteps) next = to;
                result.Add(o[next]);
                previous = (o[next] - o[at]).Unit;
                at = next;
            }
            return result;
        }

        // The school's drop-off: cars going west along the street may pull in, stop by the door and pull out.
        void SchoolDetour()
        {
            foreach (var lane in Lanes)
            {
                if (Math.Abs(lane.start.x - 19f) > 0.4f || Math.Abs(lane.end.x + 19f) > 0.4f) continue;
                if (lane.start.z < ConnectorZ) continue;
                float z = lane.start.z;
                lane.detour = new[]
                {
                    new V(16f, z), new V(13f, 28f), new V(9f, 31f), new V(-9f, 31f), new V(-13f, 28f), new V(-16f, z),
                };
            }
            NavPoints.Add(new V(0f, 31f));
            NavPoints.Add(new V(0f, 4f));
            NavPoints.Add(new V(0f, -4f));
        }

        // ================= Houses =================

        bool RoadFree(V p, float clearance)
        {
            float limit = Corridor + clearance;
            float limit2 = limit * limit;
            foreach (var q in roadPoints)
            {
                float dx = q.x - p.x, dz = q.z - p.z;
                if (dx * dx + dz * dz < limit2) return false;
            }
            float ringLimit = RingCorridor + clearance;
            foreach (var (at, _) in Rings)
                if ((at - p).Length < ringLimit) return false;
            return true;
        }

        static float SegmentDistance(V p, V a, V b)
        {
            V ab = b - a;
            float len2 = V.Dot(ab, ab);
            float t = len2 > 1e-6f ? Math.Max(0f, Math.Min(1f, V.Dot(p - a, ab) / len2)) : 0f;
            return (a + ab * t - p).Length;
        }

        bool FenceFree(V p, float clearance)
        {
            foreach (var (a, b) in Fences)
                if (SegmentDistance(p, a, b) < clearance) return false;
            return true;
        }

        static bool GroundFree(V p, float margin) =>
            !SchoolGround.Has(p, margin) && !StationGround.Has(p, margin) && !ParkGround.Has(p, margin);

        static IEnumerable<V> Perimeter(V at, V f, float w, float d, float margin)
        {
            V r = f.Right;
            float hw = w * 0.5f + margin, hd = d * 0.5f + margin;
            int nw = Math.Max(1, (int)(hw * 2f / 2.5f)), nd = Math.Max(1, (int)(hd * 2f / 2.5f));
            for (int i = 0; i <= nw; i++)
            {
                float u = -hw + 2f * hw * i / nw;
                yield return at + r * u + f * hd;
                yield return at + r * u - f * hd;
            }
            for (int i = 1; i < nd; i++)
            {
                float v = -hd + 2f * hd * i / nd;
                yield return at + r * hw + f * v;
                yield return at - r * hw + f * v;
            }
        }

        static bool Overlap((V at, V f, float w, float d) a, (V at, V f, float w, float d) b, float gap)
        {
            foreach (var axis in new[] { a.f, a.f.Right, b.f, b.f.Right })
            {
                float Reach((V at, V f, float w, float d) o) =>
                    Math.Abs(V.Dot(o.f, axis)) * o.d * 0.5f + Math.Abs(V.Dot(o.f.Right, axis)) * o.w * 0.5f;
                if (Math.Abs(V.Dot(b.at - a.at, axis)) > Reach(a) + Reach(b) + gap) return false;
            }
            return true;
        }

        bool Free(V at, V f, float w, float d, float roadClear, int skipLast = 0)
        {
            var box = (at, f, w, d);
            for (int i = 0; i < taken.Count - skipLast; i++)
                if (Overlap(box, taken[i], 2.5f)) return false;
            foreach (var p in Perimeter(at, f, w, d, 0f))
            {
                if (Math.Abs(p.x) > Playable - 1.5f || Math.Abs(p.z) > Playable - 1.5f) return false;
                if (!RoadFree(p, roadClear) || !FenceFree(p, 1.2f) || !GroundFree(p, 1.5f)) return false;
            }
            return true;
        }

        Lot MakeLot(V at, V f, int variant, float groundToRoad)
        {
            var (w, d, h) = Houses[variant];
            var lot = new Lot { at = at, facing = f, variant = variant, w = w, d = d, h = h, lawn = random.Next(3) };
            // The drive from the garage door out to the pavement (a metre under the pavement's edge, which lies above it).
            V r = f.Right;
            float length = groundToRoad + 1f;
            lot.driveLength = length;
            lot.driveMiddle = at + r * Garage[variant] + f * (d * 0.5f + length * 0.5f);
            lot.mailbox = at + r * (Garage[variant] + (Garage[variant] > 0f ? 2.7f : -2.7f)) + f * (d * 0.5f + groundToRoad - 0.8f);
            lot.car = random.NextDouble() < 0.4;
            lot.carAt = at + r * Garage[variant] + f * (d * 0.5f + 3f);
            Lots.Add(lot);
            taken.Add((at, f, w, d));
            return lot;
        }

        // Six houses round each ring, their fronts to it, with fences between them: nothing leaves but by the stem.
        void RingLots(int index)
        {
            var (ring, u) = Rings[index];
            V toStem = u * -1f;
            float[] angles = { -152f, -94f, -36f, 36f, 94f, 152f };
            var edges = new (V inner, V outer)[angles.Length];
            for (int k = 0; k < angles.Length; k++)
            {
                V d = toStem.Turned(angles[k]);
                int variant = (index * 2 + k) % 3;
                V at = ring + d * RingLotRadius;
                V f = d * -1f;
                // Where the neighbouring road leaves no room for this one, the fence runs on across its plot instead.
                bool room = true;
                foreach (var p in Perimeter(at, f, Houses[variant].w, Houses[variant].d, 0f))
                    if (!RoadFree(p, 0.4f) || Math.Abs(p.x) > Playable - 0.1f || Math.Abs(p.z) > Playable - 0.1f) { room = false; break; }
                if (room) MakeLot(at, f, variant, RingLotRadius - Houses[variant].d * 0.5f - RingCorridor);
                // Its two side middles, the lower-angle one first (facing inwards, angle grows towards the house's left).
                V r = f.Right;
                float hw = Houses[variant].w * 0.5f;
                edges[k] = V.Dot(d.Turned(90f), r) > 0f ? (at - r * hw, at + r * hw) : (at + r * hw, at - r * hw);
                if (!room) Fences.Add(edges[k]);
            }
            // Between neighbours (the first of a pair is the house at the lower angle: its higher-angle side).
            for (int k = 0; k + 1 < angles.Length; k++)
            {
                if (k == 2) continue; // the stem's mouth
                Fences.Add((edges[k].outer, edges[k + 1].inner));
            }
            Fences.Add((edges[5].outer, edges[0].inner));
            // The stem's fences run up to the two houses beside it.
            V right = u.Right;
            V stemA = ring - u * 33f + right * -StemFence, stemB = ring - u * 33f + right * StemFence;
            V a = edges[2].outer, b = edges[3].inner;
            bool straight = (a - stemA).Length < (a - stemB).Length;
            Fences.Add((a, straight ? stemA : stemB));
            Fences.Add((b, straight ? stemB : stemA));
        }

        // Along the loop, the street and the crescent: a house wherever one fits, on either side.
        void RoadLots()
        {
            const float front = 8f, step = 19f;
            int count = 0;
            foreach (var road in Roads)
            {
                if (road.stem) continue; // walled
                for (int side = -1; side <= 1; side += 2)
                    for (float a = 12f; a < road.Length - 12f; a += step)
                    {
                        int i = (int)(a / Dense);
                        V n = road.n[i] * side;
                        int variant = count % 3;
                        var (w, d, _) = Houses[variant];
                        V at = road.c[i] + n * (Corridor + front + d * 0.5f);
                        V f = n * -1f;
                        if (!Free(at, f, w, d, 1.5f)) continue;
                        var lot = MakeLot(at, f, variant, front);
                        count++;
                        V yard = at - f * (d * 0.5f + YardDepth * 0.5f);
                        if (Free(yard, f, YardWidth, YardDepth, 1.2f, 1))
                        {
                            lot.yard = true;
                            taken.Add((yard, f, YardWidth, YardDepth));
                        }
                        a += Math.Max(0f, w - 13f);
                    }
            }
        }

        // ================= Trees, lamps, signs =================

        void Scatter()
        {
            // One in the front garden of most houses, on the side away from the drive; sprinklers on the rest.
            int everySprinkler = 0;
            foreach (var lot in Lots)
            {
                V r = lot.facing.Right;
                float side = Garage[lot.variant] > 0f ? -1f : 1f;
                V lawn = lot.at + r * (side * lot.w * 0.28f) + lot.facing * (lot.d * 0.5f + 3.8f);
                if (!RoadFree(lawn, 1.2f)) continue;
                if (everySprinkler++ % 4 == 0) Sprinklers.Add(lawn);
                else if (random.NextDouble() < 0.6) Trees.Add((lawn, 6.5f + (float)random.NextDouble() * 3f));
            }
            // Loose trees on whatever open ground is left.
            for (float x = -214f; x <= 214f; x += 15f)
                for (float z = -214f; z <= 214f; z += 15f)
                {
                    V p = new V(x + (float)random.NextDouble() * 9f - 4.5f, z + (float)random.NextDouble() * 9f - 4.5f);
                    double roll = random.NextDouble();
                    if (roll > 0.32 || Math.Abs(p.x) > 215f || Math.Abs(p.z) > 215f) continue;
                    if (!RoadFree(p, 2f) || !FenceFree(p, 1f) || !GroundFree(p, 1f)) continue;
                    bool clear = true;
                    foreach (var o in taken)
                        if (Overlap((p, new V(0f, 1f), 1f, 1f), o, 1f)) { clear = false; break; }
                    foreach (var lot in Lots)
                        if (SegmentDistance(p, lot.at, lot.driveMiddle + lot.facing * (lot.driveLength * 0.5f)) < 4f) { clear = false; break; }
                    if (clear) Trees.Add((p, 7f + (float)random.NextDouble() * 4f));
                }
        }

        void Street()
        {
            // Lamps down one side of the through roads at a time, on the pavement's far half.
            foreach (var road in Roads)
            {
                if (road.stem) continue;
                int side = 1;
                for (float a = 24f; a < road.Length - 20f; a += 48f, side = -side)
                {
                    int i = (int)(a / Dense);
                    V n = road.n[i] * side;
                    Lamps.Add((road.c[i] + n * (Corridor - 0.5f), n * -1f));
                }
            }
            // A stop sign and a bar where each branch meets the loop.
            foreach (var lane in Lanes)
            {
                if (lane.ring || lane.origin == lane.to) continue;
                if (lane.to >= Junctions.Count) continue;
                V dir = lane.Dir;
                if (!IsBranchArrival(lane, dir)) continue;
                StopBars.Add((lane.end + dir * 0.8f - dir.Right * (LaneOffset - RoadHalf * 0.5f), dir));
                StopSigns.Add((lane.end + dir.Right * (RoadHalf - LaneOffset + KerbWidth + 0.9f), dir));
            }
            // A branch's mouth, for the widening of its corners.
            foreach (var road in Roads)
            {
                if (!road.branch) continue;
                Mouths.Add((road.c[0], (road.c[8] - road.c[0]).Unit));
                if (!road.stem) Mouths.Add((road.c[road.c.Length - 1], (road.c[road.c.Length - 9] - road.c[road.c.Length - 1]).Unit));
            }
        }

        // Is this lane coming down a branch into a loop crossing (not along the loop itself)?
        bool IsBranchArrival(Lane lane, V dir)
        {
            var (_, along) = Junctions[lane.to];
            return Math.Abs(V.Dot(dir, along)) < 0.75f;
        }

        void Spawns()
        {
            // The police in the station's yard, nose to the street.
            for (int k = 0; k < 6; k++) HunterSpawns.Add((new V(-12.5f + k * 5f, -2f), new V(0f, 1f)));

            // The hiders in the traffic, as far apart and from the station as the streets allow (never in a ring).
            var taken2 = new List<V> { new(0f, -21f) };
            var candidates = new List<(V at, V dir)>();
            foreach (var lane in Lanes)
            {
                if (lane.ring || lane.detour != null || lane.Length < 7f) continue;
                candidates.Add((lane.start + lane.Dir * (lane.Length * 0.5f), lane.Dir));
            }
            for (int k = 0; k < 16 && candidates.Count > 0; k++)
            {
                int best = 0;
                float bestDistance = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = float.MaxValue;
                    foreach (var p in taken2) d = Math.Min(d, (p - candidates[i].at).Length);
                    if (d > bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                HiderSpawns.Add(candidates[best]);
                taken2.Add(candidates[best].at);
                candidates.RemoveAt(best);
            }
        }
    }
}
