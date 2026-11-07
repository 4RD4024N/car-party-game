using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CarParty.Modes
{
    /// <summary>
    /// TRAFİKTE SAKLAMBAÇ, "Neon Tokyo" (docs/MapPlan.md 3.19.4): a <see cref="TrafficCity"/> preset. The city's own street
    /// grid at rainy night, and over it the second level: a ring expressway on portal frames above the streets at
    /// ±144 m, with sweeping curved corners and four ramps out through the outer blocks to the perimeter street.
    /// <para>
    /// The ring is part of the road network like any street: nodes and lanes (one each way, right-hand traffic) added to
    /// the city's lists, so traffic and hiding bots use it, and the hunt has routes in two layers. Nodes are never shared
    /// between the levels except by a ramp. The bots' <see cref="BotNavGraph"/> cannot link the levels (the deck and the
    /// rails stop its sweeps), and <see cref="LaneFits"/> keeps the nearest-lane lookup on the car's own level.
    /// </para>
    /// Coordinates: everything of one side is written once in a frame k (<see cref="P"/>), east side x = 144 running
    /// north, its curve to the next frame at the north-east corner, its ramp on z = -30.
    /// </summary>
    public static class TrafficTokyo
    {
        /// <summary>The road surface of the expressway above the streets (m). The model numbers are in TrafficTokyo.py.</summary>
        public const float DeckTop = 6.6f;
        /// <summary>Nodes this map adds to the city's 49: <see cref="TrafficCity.Out"/> must have room for them.</summary>
        public const int ExtraNodes = 72;

        const float RingLine = TrafficCity.Pitch * 2f;
        const float DeckHalf = 7f;
        const float ArcRadius = 44f;
        const float ArcCentre = RingLine - ArcRadius;
        const float RailHeight = 3.5f;
        const float RampZ = -30f;
        const float RampTop = 155f;      // the slope's upper end (x), past the deck's edge and the flat pad
        const float RampFoot = 209.5f;   // on the perimeter street's kerb
        const float RampRun = RampFoot - RampTop;
        const float DeckEdge = RingLine + DeckHalf;
        const float PerimeterLine = TrafficCity.Pitch * 3f;
        const float StopAtRingJoin = 9f;
        const float StopAtRampGround = 6.5f;
        const int ArcSteps = 10;         // 9 degrees a lane: the traffic takes them as a straight road (under 10)

        static readonly float[] RingStops = { -100f, -65f, RampZ, 5f, 40f, 70f, 100f };
        static readonly float[] Portals = { -96f, -52f, -20f, 20f, 52f, 96f };

        // The blocks from the south-west, a row a line: T towers, A yokocho alleys, L an open car park under a curve,
        // K a shrine, S the police, R a ramp's block, X an LED tower block round the scramble crossing.
        static readonly string[] Layout =
        {
            "TARTAT",
            "ALTSLA",
            "TKXXAR",
            "RAXXTK",
            "TLKTLA",
            "ATKRTA",
        };

        /// <summary>What the map hands the city (see the integration notes in the map's report).</summary>
        public sealed class Built
        {
            public Transform Root;
            public Vector3 Station;
            public readonly List<Transform> NavPoints = new();
            public Func<TrafficCity.Lane, Vector3, bool> LaneFilter;
        }

        /// <summary>
        /// A car at this height may be put on this lane: on the ground only ground lanes, on the deck only the deck's and
        /// the ramps' upper halves, in between (on a ramp) whichever is nearest.
        /// </summary>
        public static bool LaneFits(TrafficCity.Lane lane, Vector3 position, float groundY)
        {
            float h = position.y - groundY;
            float top = Mathf.Max(lane.start.y, lane.end.y) - groundY;
            float low = Mathf.Min(lane.start.y, lane.end.y) - groundY;
            if (h < 2.2f) return top < 1f;
            if (h > 4.5f) return low > 2f;
            return true;
        }

        /// <summary>Builds the whole map on <paramref name="city"/> (constructed, not built) and adds the upper road network to it.</summary>
        public static Built Build(TrafficCity city, int seed, CarModelLibrary library) => new Builder(city, seed, library).Run();

        sealed class Builder
        {
            static readonly Color Concrete = new(0.22f, 0.22f, 0.25f);
            static readonly Color Paving = new(0.2f, 0.2f, 0.23f);
            static readonly Color LotAsphalt = new(0.14f, 0.14f, 0.17f);
            static readonly Color Asphalt = new(0.1f, 0.1f, 0.125f);
            static readonly Color Curb = new(0.42f, 0.42f, 0.44f);
            static readonly Color White = new(0.74f, 0.75f, 0.78f);
            static readonly Color Yellow = new(0.8f, 0.62f, 0.14f);
            static readonly Color Gravel = new(0.3f, 0.29f, 0.27f);
            static readonly Color Moss = new(0.14f, 0.24f, 0.15f);
            static readonly Color Metal = new(0.2f, 0.2f, 0.23f);
            static readonly Color Dark = new(0.13f, 0.13f, 0.16f);
            static readonly Color Cyan = new(0.13f, 0.9f, 1f, 0.9f);
            static readonly Color Pink = new(1f, 0.17f, 0.84f, 0.9f);
            static readonly Color Warm = new(1f, 0.78f, 0.45f, 0.26f);
            static readonly Color[] Neons =
            {
                new(1f, 0.17f, 0.84f, 0.3f), new(0.13f, 0.9f, 1f, 0.28f), new(1f, 0.35f, 0.1f, 0.3f),
                new(0.72f, 0.35f, 1f, 0.3f), new(0.95f, 0.15f, 0.55f, 0.3f), new(0.3f, 0.6f, 1f, 0.28f),
            };
            static readonly string[] SignKeys = { "TrafficTokyoSign", "TrafficTokyoSignB", "TrafficTokyoSignC" };

            readonly TrafficCity city;
            readonly System.Random random;
            readonly CarModelLibrary library;
            readonly Built built = new();
            readonly Vector3 center;
            Transform root;
            TrafficTokyoRig rig;
            FlatMarks flat, asphalt, cyanStrips, pinkStrips;
            readonly SoftQuads soft = new();
            readonly List<Vector2> posts = new();   // legs and columns (x, z world): what props keep off
            Material towerGlow, shopGlow, signGlow, signFlickerA, signFlickerB, vendingGlow, lanternGlow;

            public Builder(TrafficCity city, int seed, CarModelLibrary library)
            {
                this.city = city;
                this.library = library;
                random = new System.Random(seed ^ 0x70C10);
                center = city.Center;
            }

            float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
            bool Roll(double chance) => random.NextDouble() < chance;
            static Quaternion Turn(int k) => Quaternion.Euler(0f, -90f * k, 0f);
            Vector3 P(int k, float x, float y, float z) => center + Turn(k) * new Vector3(x, y, z);
            static float RampY(float x) => x <= RampTop ? DeckTop : Mathf.Max(0f, DeckTop * (RampFoot - x) / RampRun);

            public Built Run()
            {
                root = ArenaKit.Root("TrafficTokyo");
                rig = root.gameObject.AddComponent<TrafficTokyoRig>();
                towerGlow = rig.ModelGlow(1.05f);
                shopGlow = rig.ModelGlow(1.5f);
                signGlow = rig.ModelGlow(3f);
                signFlickerA = rig.FlickerGlow(3f, 0.11f);
                signFlickerB = rig.FlickerGlow(3f, 0.63f);
                vendingGlow = rig.ModelGlow(1.7f);
                lanternGlow = rig.ModelGlow(2.4f);
                flat = new FlatMarks();
                asphalt = new FlatMarks();
                cyanStrips = new FlatMarks();
                pinkStrips = new FlatMarks();
                built.Root = root;

                float outer = city.Outer + 3f;
                ArenaKit.Box(root, "Ground", center + Vector3.down * 0.5f, new Vector3(outer * 2f, 1f, outer * 2f), Concrete);
                Streets();
                GroundNav();
                Scramble();
                Expressway();   // splits street lanes at the ramps' feet: after the markings and the ground's nav points
                Blocks();
                Edge();
                Backdrop();
                FinishMeshes();
                Atmosphere();
                HiderStarts();
                float groundY = center.y;
                built.LaneFilter = (lane, position) => LaneFits(lane, position, groundY);
                CheckNetwork();
                return built;
            }

            // ================= Streets =================

            void Streets()
            {
                float half = city.Half, road = TrafficCity.RoadHalf;
                float span = half * 2f + road * 2f;
                for (int k = 0; k <= TrafficCity.Blocks; k++)
                {
                    float line = -half + k * TrafficCity.Pitch;
                    asphalt.Add(Asphalt, center + new Vector3(0f, 0.02f, line), span, road * 2f);
                    // The other way only between the crossings: no two asphalt sheets over each other.
                    for (int j = 0; j < TrafficCity.Blocks; j++)
                    {
                        float middle = -half + (j + 0.5f) * TrafficCity.Pitch;
                        asphalt.Add(Asphalt, center + new Vector3(line, 0.02f, middle), road * 2f, TrafficCity.Pitch - road * 2f);
                    }
                }
                foreach (var lane in city.Lanes)
                {
                    float yaw = Mathf.Atan2(lane.dir.x, lane.dir.z) * Mathf.Rad2Deg;
                    flat.Add(White, lane.end + Vector3.up * 0.04f + lane.right * (road * 0.5f - TrafficCity.LaneOffset), 0.45f, road - 0.4f, yaw + 90f);
                    Vector3 zebra = city.Nodes[lane.to] - lane.dir * (TrafficCity.StopBack - 2.4f) + Vector3.up * 0.04f;
                    for (float x = -road + 0.9f; x < road - 0.5f; x += 1.3f)
                        flat.Add(White, zebra + lane.right * x, 0.6f, 3.2f, yaw);
                    if (lane.from > lane.to) continue;
                    Vector3 middle = (city.Nodes[lane.from] + city.Nodes[lane.to]) * 0.5f + Vector3.up * 0.04f;
                    float run = TrafficCity.Pitch - TrafficCity.StopBack * 2f - 2f;
                    for (float s = -run * 0.5f + 1.5f; s < run * 0.5f - 1f; s += 6f)
                        flat.Add(Yellow, middle + lane.dir * s, 0.18f, 3f, yaw);
                }
            }

            void GroundNav()
            {
                foreach (var node in city.Nodes) Nav(node);
                foreach (var lane in city.Lanes)
                    if (lane.from < lane.to) Nav((city.Nodes[lane.from] + city.Nodes[lane.to]) * 0.5f);
            }

            void Nav(Vector3 p)
            {
                var t = new GameObject("Nav").transform;
                t.SetParent(root, false);
                t.position = p;
                built.NavPoints.Add(t);
            }

            // The set piece's floor: the middle crossing painted corner to corner as well (Shibuya's scramble).
            void Scramble()
            {
                for (int d = 0; d < 2; d++)
                {
                    float yaw = 45f + d * 90f;
                    var turn = Quaternion.Euler(0f, yaw, 0f);
                    for (float s = -7.2f; s <= 7.3f; s += 1.45f)
                    {
                        // Two rungs: where the diagonals cross they are never in one plane.
                        flat.Add(White, center + Vector3.up * (0.046f + d * 0.008f) + turn * Vector3.forward * s, 3.2f, 0.7f, yaw);
                    }
                }
            }

            // ================= The expressway =================

            void Expressway()
            {
                // The lanes need room in the city's Out table (one line in TrafficCity, see the integration notes). Without
                // it the deck still stands and can be driven, the traffic just stays on the ground.
                bool lanes = city.Out.Length >= city.Nodes.Count + ExtraNodes;
                if (!lanes) Debug.LogError("TrafficTokyo: TrafficCity.Out has no room for the expressway's lanes, traffic stays on the ground.");

                var chain = new int[4][];
                var joins = new int[4];
                if (lanes)
                    for (int k = 0; k < 4; k++)
                    {
                        chain[k] = new int[RingStops.Length + ArcSteps - 1];
                        int n = 0;
                        for (int i = 0; i < RingStops.Length; i++)
                        {
                            int node = AddNode(P(k, RingLine, DeckTop, RingStops[i]));
                            if (Mathf.Approximately(RingStops[i], RampZ)) joins[k] = node;
                            chain[k][n++] = node;
                        }
                        for (int i = 1; i < ArcSteps; i++)
                        {
                            float a = i * 90f / ArcSteps * Mathf.Deg2Rad;
                            chain[k][n++] = AddNode(P(k, ArcCentre + ArcRadius * Mathf.Cos(a), DeckTop, ArcCentre + ArcRadius * Mathf.Sin(a)));
                        }
                    }

                for (int k = 0; k < 4; k++)
                {
                    Side(k);
                    Curve(k);
                    Ramp(k);
                    if (!lanes) continue;
                    float y = center.y + DeckTop;
                    var c = chain[k];
                    for (int i = 0; i < c.Length; i++)
                    {
                        int a = c[i], b = i + 1 < c.Length ? c[i + 1] : chain[(k + 1) % 4][0];
                        float backA = a == joins[k] ? StopAtRingJoin : 0f, backB = b == joins[k] ? StopAtRingJoin : 0f;
                        Both(a, b, backA, backB, y, y);
                    }
                    RampLanes(k, joins[k]);
                }
                if (lanes)
                    foreach (var c in chain)
                        foreach (int node in c)
                            Nav(city.Nodes[node]);
            }

            int AddNode(Vector3 p)
            {
                city.Nodes.Add(p);
                return city.Nodes.Count - 1;
            }

            // Two lanes between two nodes, backed off from them (where a junction is), at given road heights.
            void Both(int a, int b, float backA, float backB, float yA, float yB)
            {
                Lane(a, b, backA, backB, yA, yB);
                Lane(b, a, backB, backA, yB, yA);
            }

            void Lane(int from, int to, float backFrom, float backTo, float yFrom, float yTo)
            {
                Vector3 pa = city.Nodes[from], pb = city.Nodes[to];
                Vector3 flatDir = pb - pa;
                flatDir.y = 0f;
                flatDir.Normalize();
                var right = new Vector3(flatDir.z, 0f, -flatDir.x);
                Vector3 start = pa + flatDir * backFrom + right * TrafficCity.LaneOffset;
                Vector3 end = pb - flatDir * backTo + right * TrafficCity.LaneOffset;
                start.y = yFrom;
                end.y = yTo;
                var lane = new TrafficCity.Lane
                {
                    index = city.Lanes.Count, from = from, to = to, start = start, end = end,
                    dir = (end - start).normalized, right = right, length = Vector3.Distance(start, end),
                };
                city.Lanes.Add(lane);
                city.Out[from].Add(lane.index);
            }

            // A ramp: the join on the ring, a middle node on the slope, a new T on the perimeter street, whose two lanes
            // through it are cut in two there.
            void RampLanes(int k, int join)
            {
                float groundY = center.y;
                const float middleX = 182f;
                int middle = AddNode(P(k, middleX, RampY(middleX), RampZ));
                int foot = AddNode(P(k, PerimeterLine, 0f, RampZ));
                SplitStreet(foot);
                Both(join, middle, RampTop - RingLine, 0f, groundY + DeckTop, groundY + RampY(middleX));
                Both(middle, foot, 0f, PerimeterLine - RampFoot, groundY + RampY(middleX), groundY);
                Nav(P(k, RampTop, DeckTop, RampZ));
                Nav(city.Nodes[middle]);
                Nav(P(k, RampFoot, 0f, RampZ));
                Nav(city.Nodes[foot]);
            }

            void SplitStreet(int node)
            {
                Vector3 at = city.Nodes[node];
                int count = city.Lanes.Count;
                for (int i = 0; i < count; i++)
                {
                    var lane = city.Lanes[i];
                    if (Mathf.Abs(lane.start.y - at.y) > 0.5f || Mathf.Abs(lane.end.y - at.y) > 0.5f) continue;
                    Vector3 to = at - lane.start;
                    float along = Vector3.Dot(to, lane.dir);
                    if (along <= 0f || along >= lane.length) continue;
                    if (Mathf.Abs((to - lane.dir * along).magnitude - TrafficCity.LaneOffset) > 0.5f) continue;
                    var rest = new TrafficCity.Lane
                    {
                        index = city.Lanes.Count, from = node, to = lane.to, dir = lane.dir, right = lane.right,
                        start = at + lane.dir * TrafficCity.StopBack + lane.right * TrafficCity.LaneOffset, end = lane.end,
                    };
                    rest.length = Vector3.Distance(rest.start, rest.end);
                    city.Lanes.Add(rest);
                    city.Out[node].Add(rest.index);
                    lane.to = node;
                    lane.end = at - lane.dir * TrafficCity.StopBack + lane.right * TrafficCity.LaneOffset;
                    lane.length = Vector3.Distance(lane.start, lane.end);
                    float yaw = Mathf.Atan2(lane.dir.x, lane.dir.z) * Mathf.Rad2Deg;
                    flat.Add(White, lane.end + Vector3.up * 0.04f + lane.right * (TrafficCity.RoadHalf * 0.5f - TrafficCity.LaneOffset), 0.45f, TrafficCity.RoadHalf - 0.4f, yaw + 90f);
                }
            }

            GameObject Solid(string name, Vector3 at, Vector3 size, Quaternion turn)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.SetPositionAndRotation(at, turn);
                go.AddComponent<BoxCollider>().size = size;
                return go;
            }

            void Side(int k)
            {
                var turn = Turn(k);
                // Deck and rails: the 1.4 m rail in the model, the 3.5 m one here (invisible).
                Solid("Deck", P(k, RingLine, DeckTop - 0.5f, 0f), new Vector3(DeckHalf * 2f, 1f, 200f), turn);
                float railY = DeckTop + RailHeight * 0.5f;
                float inner = RingLine - DeckHalf + 0.2f, outer = RingLine + DeckHalf - 0.2f;
                Solid("Rail", P(k, inner, railY, 0f), new Vector3(0.4f, RailHeight, 200f), turn);
                float gapA = RampZ - DeckHalf, gapB = RampZ + DeckHalf;
                Solid("Rail", P(k, outer, railY, (-100f + gapA) * 0.5f), new Vector3(0.4f, RailHeight, gapA + 100f), turn);
                Solid("Rail", P(k, outer, railY, (100f + gapB) * 0.5f), new Vector3(0.4f, RailHeight, 100f - gapB), turn);

                for (int i = 0; i < 10; i++)
                {
                    float z = -90f + i * 20f;
                    bool open = Mathf.Approximately(z, RampZ);
                    string key = open ? "TrafficTokyoExpressOpen" : "TrafficTokyoExpressway";
                    ArenaKit.Box(root, "Express", P(k, RingLine, DeckTop + 0.2f, z), new Vector3(DeckHalf * 2f, 2.4f, 20f), Dark, turn, collider: false, art: key);
                    // The neon along the rails' tops.
                    cyanStrips.Add(Cyan, P(k, inner - 0.02f, DeckTop + 0.94f, z), 0.1f, 20f, -90f * k);
                    if (!open) pinkStrips.Add(Pink, P(k, outer + 0.02f, DeckTop + 0.94f, z), 0.1f, 20f, -90f * k);
                }
                foreach (float z in Portals)
                {
                    ArenaKit.Box(root, "Portal", P(k, RingLine, 2.79f, z), new Vector3(22.46f, 5.6f, 1.6f), Dark, turn, collider: false, art: "TrafficTokyoExpressPortal");
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 leg = P(k, RingLine + side * 10.6f, 2.8f, z);
                        Solid("PortalLeg", leg, new Vector3(1.2f, 5.6f, 1.2f), turn);
                        posts.Add(new Vector2(leg.x, leg.z));
                    }
                    // The lamps under the beam light the wet street.
                    soft.Add(Warm, P(k, RingLine, 0.07f, z), 15f, 9f, -90f * k);
                }
                // The way off, over the deck before the ramp both ways, the board's arrow out over the ramp's side (+X).
                ArenaKit.Box(root, "Gantry", P(k, RingLine, DeckTop + 3.25f, RampZ - 26f), new Vector3(DeckHalf * 2f, 6.5f, 0.55f), Metal, turn, collider: false, art: "TrafficTokyoGantry");
                ArenaKit.Box(root, "Gantry", P(k, RingLine, DeckTop + 3.25f, RampZ + 26f), new Vector3(DeckHalf * 2f, 6.5f, 0.55f), Metal, turn, collider: false, art: "TrafficTokyoGantry");
            }

            void Curve(int k)
            {
                var turn = Turn(k);
                float c = ArcCentre;
                // The model's box: its low corner is the circle's middle.
                ArenaKit.Box(root, "ExpressCurve", P(k, c + 25.5f, DeckTop + 0.2f, c + 25.5f), new Vector3(51f, 2.4f, 51f), Dark, turn, collider: false, art: "TrafficTokyoExpressCurve");
                const int chords = 15;
                float step = 90f / chords * Mathf.Deg2Rad;
                float railY = DeckTop + RailHeight * 0.5f;
                for (int i = 0; i < chords; i++)
                {
                    float a = (i + 0.5f) * step;
                    Vector3 radial = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var along = Quaternion.LookRotation(new Vector3(-radial.z, 0f, radial.x));
                    Vector3 On(float r, float y) => P(k, c + radial.x * r, y, c + radial.z * r);
                    float Length(float r) => 2f * r * Mathf.Sin(step * 0.5f) + 0.3f;
                    Solid("Deck", On(ArcRadius, DeckTop - 0.5f), new Vector3(DeckHalf * 2f, 1f, Length(ArcRadius + DeckHalf)), turn * along);
                    Solid("Rail", On(ArcRadius - DeckHalf + 0.2f, railY), new Vector3(0.4f, RailHeight, Length(ArcRadius - DeckHalf)), turn * along);
                    Solid("Rail", On(ArcRadius + DeckHalf - 0.2f, railY), new Vector3(0.4f, RailHeight, Length(ArcRadius + DeckHalf)), turn * along);
                    float yaw = -90f * k + Mathf.Atan2(-radial.z, radial.x) * Mathf.Rad2Deg;
                    cyanStrips.Add(Cyan, On(ArcRadius - DeckHalf + 0.2f, DeckTop + 0.94f), 0.1f, 2f * (ArcRadius - DeckHalf) * Mathf.Sin(step * 0.5f), yaw);
                    pinkStrips.Add(Pink, On(ArcRadius + DeckHalf - 0.2f, DeckTop + 0.94f), 0.1f, 2f * (ArcRadius + DeckHalf) * Mathf.Sin(step * 0.5f), yaw);
                }
                // Two columns where the curve is over the block, off the streets and pavements.
                foreach (float degrees in new[] { 40f, 50f })
                {
                    float a = degrees * Mathf.Deg2Rad;
                    Vector3 at = P(k, c + ArcRadius * Mathf.Cos(a), 2.79f, c + ArcRadius * Mathf.Sin(a));
                    ArenaKit.Box(root, "Column", at, new Vector3(DeckHalf * 2f, 5.6f, 2.4f), Dark, turn * Quaternion.Euler(0f, -degrees, 0f), collider: false, art: "TrafficTokyoExpressColumn");
                    Solid("Column", at, new Vector3(1.8f, 5.6f, 1.8f), turn * Quaternion.Euler(0f, -degrees, 0f));
                    posts.Add(new Vector2(at.x, at.z));
                }
            }

            void Ramp(int k)
            {
                var turn = Turn(k);
                // The look: a walled-in slope, high end at the ring.
                float xMiddle = (DeckEdge + RampFoot) * 0.5f;
                var inward = Quaternion.LookRotation(Vector3.left);
                ArenaKit.Box(root, "Ramp", P(k, xMiddle, 3.99f, RampZ), new Vector3(DeckHalf * 2f, 8f, RampFoot - DeckEdge), Dark, turn * inward, collider: false, art: "TrafficTokyoRamp");

                // The slope: one thick box under the road, solid down into the ground: nothing gets under it.
                float angle = Mathf.Atan2(DeckTop, RampRun);
                Vector3 up = new(Mathf.Sin(angle), Mathf.Cos(angle), 0f);
                Vector3 forward = new(-Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var slope = turn * Quaternion.LookRotation(forward, up);
                float length = Mathf.Sqrt(RampRun * RampRun + DeckTop * DeckTop);
                float xSlope = (RampTop + RampFoot) * 0.5f;
                Vector3 surface = new(xSlope, DeckTop * 0.5f, RampZ);
                const float thick = 8f;
                Vector3 body = surface - up * (thick * 0.5f);
                Solid("RampBody", P(k, body.x, body.y, body.z), new Vector3(DeckHalf * 2f, thick, length), slope);
                foreach (int side in new[] { -1, 1 })
                {
                    Vector3 rail = surface + up * (RailHeight * 0.5f - 0.25f);
                    Solid("RampRail", P(k, rail.x, rail.y, RampZ + side * (DeckHalf - 0.2f)), new Vector3(0.4f, RailHeight + 0.5f, length), slope);
                    Solid("RampRail", P(k, (DeckEdge + RampTop) * 0.5f, DeckTop + RailHeight * 0.5f, RampZ + side * (DeckHalf - 0.2f)), new Vector3(RampTop - DeckEdge + 0.2f, RailHeight, 0.4f), turn);
                }
                // The flat pad between the deck's edge and the slope, over the pavement.
                Solid("RampPad", P(k, (DeckEdge + RampTop) * 0.5f + 0.5f, DeckTop - 0.5f, RampZ), new Vector3(RampTop - DeckEdge + 1f, 1f, DeckHalf * 2f), turn);
            }

            // ================= Blocks =================

            void Blocks()
            {
                float half = city.Half, pitch = TrafficCity.Pitch;
                for (int bi = 0; bi < TrafficCity.Blocks; bi++)
                    for (int bj = 0; bj < TrafficCity.Blocks; bj++)
                    {
                        Vector3 middle = center + new Vector3(-half + (bi + 0.5f) * pitch, 0f, -half + (bj + 0.5f) * pitch);
                        Curbs(middle);
                        switch (Layout[bj][bi])
                        {
                            case 'A': AlleyBlock(middle); break;
                            case 'L': Lot(middle); break;
                            case 'K': Shrine(middle); break;
                            case 'S': Police(middle); break;
                            case 'R': RampBlock(middle); break;
                            case 'X': LedBlock(middle, bi, bj); break;
                            default: TowerBlock(middle); break;
                        }
                        CornerPosts(middle);
                        StreetGlow(middle);
                    }
            }

            void Curbs(Vector3 middle)
            {
                float edge = TrafficCity.Pitch * 0.5f - TrafficCity.RoadHalf;
                float length = edge * 2f;
                flat.Add(Curb, middle + new Vector3(0f, 0.04f, edge), length, 0.35f);
                flat.Add(Curb, middle + new Vector3(0f, 0.04f, -edge), length, 0.35f);
                flat.Add(Curb, middle + new Vector3(edge, 0.045f, 0f), 0.35f, length - 0.7f);
                flat.Add(Curb, middle + new Vector3(-edge, 0.045f, 0f), 0.35f, length - 0.7f);
            }

            void CornerPosts(Vector3 middle)
            {
                float c = TrafficCity.Pitch * 0.5f - TrafficCity.RoadHalf - 1.1f;
                Lamp(middle + new Vector3(c, 0f, c), 225f);
                Lamp(middle + new Vector3(-c, 0f, -c), 45f);
                SignalPost(middle + new Vector3(-c, 0f, c), 135f);
                SignalPost(middle + new Vector3(c, 0f, -c), 315f);
                soft.Add(Warm, middle + new Vector3(c, 0.07f, c), 9f, 9f);
                soft.Add(Warm, middle + new Vector3(-c, 0.07f, -c), 9f, 9f);
            }

            void Lamp(Vector3 foot, float yaw)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                // Shorter beside the deck: its head stays under the rail.
                Vector3 d = foot - center;
                bool under = (Mathf.Abs(Mathf.Abs(d.x) - RingLine) < 9f && Mathf.Abs(d.z) < 104f) || (Mathf.Abs(Mathf.Abs(d.z) - RingLine) < 9f && Mathf.Abs(d.x) < 104f);
                float height = under ? 5f : 7f;
                var post = ArenaKit.Box(root, "StreetLamp", foot + Vector3.up * height * 0.5f, new Vector3(0.3f, height, 0.3f), Metal, turn);
                if (ArenaKit.Dress(post, "TrafficStreetLamp")) FitArt(post, new Vector3(1.6f, height, 0.4f));
            }

            void SignalPost(Vector3 foot, float yaw)
            {
                var turn = Quaternion.Euler(0f, yaw, 0f);
                var post = ArenaKit.Box(root, "TrafficSignal", foot + Vector3.up * 2.2f, new Vector3(0.25f, 4.4f, 0.25f), Metal, turn);
                if (ArenaKit.Dress(post, "TrafficSignal")) FitArt(post, new Vector3(0.6f, 4.4f, 0.6f));
            }

            static void FitArt(GameObject post, Vector3 look)
            {
                Transform model = null;
                foreach (Transform child in post.transform) model = child;
                if (!model) return;
                Vector3 size = post.transform.localScale;
                var ratio = new Vector3(look.x / size.x, look.y / size.y, look.z / size.z);
                model.localScale = Vector3.Scale(model.localScale, ratio);
                model.localPosition = Vector3.Scale(model.localPosition, ratio);
            }

            static void UseMaterial(GameObject shape, Material material)
            {
                var own = shape.GetComponent<Renderer>();
                foreach (var r in shape.GetComponentsInChildren<Renderer>())
                    if (r != own)
                    {
                        var materials = r.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++) materials[i] = material;
                        r.sharedMaterials = materials;
                    }
            }

            // Neon on the wet road: colour streaks across it, off the signs on this block's four sides.
            void StreetGlow(Vector3 middle)
            {
                float edge = TrafficCity.Pitch * 0.5f - TrafficCity.RoadHalf;
                for (int s = 0; s < 4; s++)
                {
                    var turn = Quaternion.Euler(0f, s * 90f, 0f);
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 at = middle + turn * new Vector3(R(-20f, 20f), 0.07f, edge + 3.5f);
                        soft.Add(Neons[random.Next(Neons.Length)], at, R(2.5f, 5f), 9f, s * 90f);
                    }
                }
            }

            GameObject Tall(string key, Vector3 foot, Vector3 size, Quaternion turn, Material material)
            {
                var go = ArenaKit.Box(root, key, foot + Vector3.up * (size.y * 0.5f - 0.01f), size, Dark, turn, art: key);
                UseMaterial(go, material);
                return go;
            }

            void Prop(string key, Vector3 at, Vector3 size, Quaternion turn, Material material)
            {
                var go = ArenaKit.Box(root, key, at, size, Dark, turn, collider: false, art: key);
                if (material) UseMaterial(go, material);
                NoShadows(go);
            }

            static void NoShadows(GameObject go)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            void BladeSign(Vector3 faceFoot, Quaternion turn, float height)
            {
                float bottom = R(4.5f, Mathf.Max(4.6f, height - 11f));
                double roll = random.NextDouble();
                var material = roll < 0.18 ? signFlickerA : roll < 0.36 ? signFlickerB : signGlow;
                Prop(SignKeys[random.Next(SignKeys.Length)], faceFoot + Vector3.up * (bottom + 3.75f) + turn * Vector3.forward * 0.8f, new Vector3(0.5f, 7.5f, 1.6f), turn, material);
            }

            void RoofSign(Vector3 foot, float height, Quaternion turn, Material material)
            {
                Prop("TrafficTokyoRoofSign", foot + Vector3.up * (height + 3.49f), new Vector3(14f, 7f, 1.2f), turn, material);
            }

            bool Near(Vector3 at, float reach)
            {
                foreach (var post in posts)
                {
                    float dx = post.x - at.x, dz = post.y - at.z;
                    if (dx * dx + dz * dz < reach * reach) return true;
                }
                return false;
            }

            void Vending(Vector3 foot, Quaternion turn)
            {
                if (Near(foot, 2.4f)) return;
                string key = Roll(0.5) ? "TrafficTokyoVending" : "TrafficTokyoVendingB";
                var go = ArenaKit.Box(root, key, foot + Vector3.up * 0.965f, new Vector3(1.1f, 1.95f, 0.85f), Dark, turn, art: key);
                UseMaterial(go, vendingGlow);
                soft.Add(new Color(1f, 0.95f, 0.75f, 0.24f), foot + turn * Vector3.forward * 1.7f + Vector3.up * 0.07f, 3f, 3f);
            }

            void Lanterns(Vector3 at, float span, float yaw)
            {
                Prop("TrafficTokyoLanterns", at, new Vector3(span, 1.2f, 0.7f), Quaternion.Euler(0f, yaw, 0f), lanternGlow);
                soft.Add(new Color(1f, 0.3f, 0.2f, 0.2f), new Vector3(at.x, center.y + 0.075f, at.z), span, 4f, yaw);
            }

            // Four plots round two 4 m alleys: a tower, a pair of pencil buildings, or shops with a building behind.
            void TowerBlock(Vector3 middle)
            {
                flat.Add(Paving, middle + Vector3.up * 0.01f, TrafficCity.Inner * 2f, TrafficCity.Inner * 2f);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        Plot(middle + new Vector3(sx * 13f, 0f, sz * 13f), Roll(0.5) ? new Vector3(sx, 0f, 0f) : new Vector3(0f, 0f, sz));
                Lanterns(middle + new Vector3(0f, 5f, 8f), 4.1f, 0f);
                Lanterns(middle + new Vector3(0f, 5f, -8f), 4.1f, 0f);
                Lanterns(middle + new Vector3(8f, 5f, 0f), 4.1f, 90f);
                Lanterns(middle + new Vector3(-8f, 5f, 0f), 4.1f, 90f);
            }

            void Plot(Vector3 plot, Vector3 facing)
            {
                var turn = Quaternion.LookRotation(facing);
                Vector3 across = turn * Vector3.right, forward = turn * Vector3.forward;
                double roll = random.NextDouble();
                if (roll < 0.45)
                {
                    float height = R(38f, 58f);
                    Tall("TrafficTokyoTower", plot, new Vector3(22f, height, 22f), turn, towerGlow);
                    BladeSign(plot + forward * 11f + across * R(-9f, -3f), turn, height);
                    BladeSign(plot + forward * 11f + across * R(-2f, 1f), turn, height);
                    if (roll < 0.22) RoofSign(plot, height, turn, signGlow);
                    Vending(plot + forward * 11.5f + across * R(-8f, 8f), turn);
                }
                else if (roll < 0.75)
                {
                    for (int k = -1; k <= 1; k += 2)
                    {
                        float height = R(20f, 34f);
                        Vector3 at = plot + across * k * 5.5f;
                        Tall("TrafficTokyoTowerB", at, new Vector3(10f, height, 22f), turn, towerGlow);
                        BladeSign(at + forward * 11.2f + across * k * 3.5f, turn, height);
                    }
                    Vending(plot + forward * 11.5f, turn);
                }
                else
                {
                    float height = R(16f, 28f);
                    Tall("TrafficTokyoTowerB", plot - forward * 6f, new Vector3(20f, height, 10f), turn, towerGlow);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Vector3 at = plot + forward * 6f + across * k * 5.5f;
                        Tall("TrafficTokyoShop", at, new Vector3(10f, 6.5f, 10f), turn, shopGlow);
                        soft.Add(new Color(1f, 0.72f, 0.4f, 0.25f), at + forward * 7f + Vector3.up * 0.07f, 8f, 5f, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
                    }
                    RoofSign(plot - forward * 6f, height, turn, signGlow);
                }
            }

            // A yokochō: two 7 m alleys crossing in the block's middle, shops facing them, pencil buildings on the street.
            void AlleyBlock(Vector3 middle)
            {
                flat.Add(Paving, middle + Vector3.up * 0.01f, TrafficCity.Inner * 2f, TrafficCity.Inner * 2f);
                for (int s = 0; s < 4; s++)
                {
                    var turn = Quaternion.Euler(0f, s * 90f, 0f);
                    // In this quarter's frame: the alley runs along local z at x = 0; shops on its +x side face -x.
                    var shopFace = turn * Quaternion.LookRotation(Vector3.left);
                    foreach (float z in new[] { 8.5f, 19f })
                    {
                        Vector3 at = middle + turn * new Vector3(8.5f, 0f, z);
                        Tall("TrafficTokyoShop", at, new Vector3(10f, 6.5f, 10f), shopFace, shopGlow);
                        Tall("TrafficTokyoTowerB", middle + turn * new Vector3(19f, 0f, z), new Vector3(10f, R(16f, 26f), 10f), turn * Quaternion.LookRotation(Vector3.right), towerGlow);
                        soft.Add(new Color(1f, 0.72f, 0.4f, 0.25f), middle + turn * new Vector3(1.5f, 0.07f, z), 4f, 8f, s * 90f);
                        Lanterns(middle + turn * new Vector3(0f, 4.7f, z), 7f, s * 90f);
                    }
                    Vending(middle + turn * new Vector3(14f, 0f, 3f), turn * Quaternion.LookRotation(Vector3.back));
                }
            }

            // Open parking under a curve: its columns stand in it, stalls and cars keep off them.
            void Lot(Vector3 middle)
            {
                flat.Add(LotAsphalt, middle + Vector3.up * 0.015f, TrafficCity.Inner * 2f, TrafficCity.Inner * 2f);
                for (float z = -20f; z <= 20.1f; z += 13.3f)
                    for (float x = -22f; x <= 22.1f; x += 2.8f)
                    {
                        Vector3 at = middle + new Vector3(x, 0f, z);
                        if (Near(at, 4.2f)) continue;
                        flat.Add(White, at + new Vector3(1.4f, 0.03f, 0f), 0.12f, 5f);
                        if (Roll(0.28)) ParkedCar(at, z > 0f ? 0f : 180f);
                    }
                Prop("TrafficParkingSign", middle + new Vector3(-23f, 3f, -24f), new Vector3(3f, 1.6f, 0.2f), Quaternion.LookRotation(Vector3.back), null);
                var post = ArenaKit.Box(root, "SignPost", middle + new Vector3(-23f, 1.1f, -24f), new Vector3(0.2f, 2.2f, 0.2f), Metal);
                post.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                soft.Add(Neons[1], middle + new Vector3(0f, 0.08f, 0f), 26f, 26f);
            }

            void ParkedCar(Vector3 at, float yaw)
            {
                if (!library || library.Count == 0) return;
                int model = library.Selectable(random.Next(library.Count));
                var paint = TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)];
                var car = new GameObject("ParkedCar").transform;
                car.SetParent(root, false);
                car.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                var bounds = TrafficCar.Dress(car, library, model, paint, out _, out var material);
                if (material) rig.Own(material);
                var box = car.gameObject.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
            }

            // A shrine in its wood: gravel, a hall at the back, the red gate on the path from the south street.
            void Shrine(Vector3 middle)
            {
                float inner = TrafficCity.Inner;
                flat.Add(Moss, middle + Vector3.up * 0.015f, inner * 2f, inner * 2f);
                flat.Add(Gravel, middle + new Vector3(0f, 0.03f, -12f), 9f, 28f);
                flat.Add(Gravel, middle + new Vector3(0f, 0.03f, 12f), 24f, 20f);
                var south = Quaternion.LookRotation(Vector3.back);
                ArenaKit.Box(root, "Shrine", middle + new Vector3(0f, 3.99f, 13f), new Vector3(12f, 8f, 10f), Dark, south, art: "TrafficTokyoShrine");
                soft.Add(Warm, middle + new Vector3(0f, 0.07f, 4f), 12f, 8f);
                foreach (float z in new[] { -18f, -6f })
                {
                    Prop("TrafficTokyoTorii", middle + new Vector3(0f, 3.75f, z), new Vector3(9f, 7.5f, 1.4f), Quaternion.identity, null);
                    foreach (int side in new[] { -1, 1 })
                        Solid("ToriiLeg", middle + new Vector3(side * 3.4f, 3f, z), new Vector3(0.9f, 6f, 0.9f), Quaternion.identity);
                }
                for (int s = 0; s < 4; s++)
                {
                    var turn = Quaternion.Euler(0f, s * 90f, 0f);
                    foreach (float x in new[] { -15f, 15f })
                        ArenaKit.Box(root, "Hedge", middle + turn * new Vector3(x, 0.5f, inner - 0.6f), new Vector3(1f, 1f, 20f), Moss, turn * Quaternion.Euler(0f, 90f, 0f), art: "TrafficHedge");
                }
                for (int i = 0; i < 16; i++)
                {
                    float x = R(-inner + 3f, inner - 3f), z = R(-inner + 3f, inner - 3f);
                    if (Mathf.Abs(x) < 8f || (Mathf.Abs(x) < 14f && z > 0f)) continue; // off the path and the hall's yard
                    float height = R(6f, 10f);
                    var trunk = ArenaKit.Box(root, "Tree", middle + new Vector3(x, height * 0.5f, z), new Vector3(0.6f, height, 0.6f), Metal, Quaternion.Euler(0f, R(0f, 360f), 0f));
                    if (ArenaKit.Dress(trunk, "TrafficTree")) FitArt(trunk, new Vector3(5f, height, 5f));
                }
            }

            // The police: the station at the back, the yard in front open to the south street under the deck.
            void Police(Vector3 middle)
            {
                built.Station = middle;
                float inner = TrafficCity.Inner;
                flat.Add(Paving, middle + Vector3.up * 0.01f, inner * 2f, inner * 2f);
                var south = Quaternion.LookRotation(Vector3.back);
                ArenaKit.Box(root, "PoliceStation", middle + new Vector3(0f, 6f, 16f), new Vector3(44f, 12f, 18f), Dark, south, art: "TrafficPoliceStation");
                ArenaKit.Box(root, "StationWall", middle + new Vector3(inner - 0.3f, 1f, -6f), new Vector3(0.6f, 2f, 40f), Concrete, art: "TrafficWall");
                ArenaKit.Box(root, "StationWall", middle + new Vector3(-inner + 0.3f, 1f, -6f), new Vector3(0.6f, 2f, 40f), Concrete, art: "TrafficWall");
                ArenaKit.Box(root, "Koban", middle + new Vector3(-20f, 1.59f, -20f), new Vector3(4f, 3.2f, 3f), Dark, south, art: "TrafficTokyoKoban");
                soft.Add(new Color(0.3f, 0.5f, 1f, 0.22f), middle + new Vector3(0f, 0.07f, -2f), 34f, 14f);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 at = middle + new Vector3(-12.5f + k * 5f, 0f, -2f);
                    flat.Add(White, at + new Vector3(2.5f, 0.03f, 0f), 0.15f, 6f);
                    city.HunterSpawns.Add(new Pose(at, south));
                }
            }

            // The block a ramp goes through, in its own frame: which side's frame is found from its middle. Pencil buildings
            // between the ramp and one street, a row of shops between it and the other.
            void RampBlock(Vector3 middle)
            {
                flat.Add(Paving, middle + Vector3.up * 0.01f, TrafficCity.Inner * 2f, TrafficCity.Inner * 2f);
                int side = -1;
                for (int k = 0; k < 4; k++)
                    if ((P(k, 180f, 0f, -36f) - middle).sqrMagnitude < 1f) side = k;
                if (side < 0) return;
                var turn = Turn(side);
                var north = turn;
                var south = turn * Quaternion.Euler(0f, 180f, 0f);
                foreach (float x in new[] { 162.5f, 174.5f, 186.5f, 198.5f })
                {
                    Tall("TrafficTokyoTowerB", P(side, x, 0f, -50.5f), new Vector3(10f, R(18f, 34f), 21f), south, towerGlow);
                    BladeSign(P(side, x + 3.5f, 0f, -61f), south, 18f);
                    Tall("TrafficTokyoShop", P(side, x, 0f, -15.5f), new Vector3(10f, 6.5f, 10f), north, shopGlow);
                    soft.Add(new Color(1f, 0.72f, 0.4f, 0.25f), P(side, x, 0.07f, -8.5f), 8f, 4f, -90f * side);
                }
                Vending(P(side, 168.5f, 0f, -10.6f), north);
            }

            // Round the scramble: the LED tower on the plot at the crossing, turned so its two screens look at it.
            void LedBlock(Vector3 middle, int bi, int bj)
            {
                flat.Add(Paving, middle + Vector3.up * 0.01f, TrafficCity.Inner * 2f, TrafficCity.Inner * 2f);
                float yaw = bi == 2 ? (bj == 2 ? 0f : 90f) : (bj == 3 ? 180f : -90f);
                float sx = bi == 2 ? 1f : -1f, sz = bj == 2 ? 1f : -1f;
                Vector3 plot = middle + new Vector3(sx * 13f, 0f, sz * 13f);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Tall("TrafficTokyoScreenTower", plot, new Vector3(22f, 52f, 22f), turn, towerGlow);
                for (int row = 0; row < rig.RowCount; row++)
                {
                    float h = 28f / rig.RowCount;
                    float y = 18f + (row + 0.5f) * h;
                    ScreenBand(plot + turn * new Vector3(0f, y, 10.8f), new Vector3(18f, h - 0.08f, 0.04f), turn, row);
                    ScreenBand(plot + turn * new Vector3(10.8f, y, 0f), new Vector3(0.04f, h - 0.08f, 18f), turn, row);
                }
                soft.Add(Neons[bi == 2 ? 0 : 1], center + new Vector3(sx * -16f, 0.08f, sz * -16f), 22f, 22f, 45f);
                Plot(middle + new Vector3(-sx * 13f, 0f, sz * 13f), new Vector3(0f, 0f, sz));
                Plot(middle + new Vector3(sx * 13f, 0f, -sz * 13f), new Vector3(sx, 0f, 0f));
                Plot(middle + new Vector3(-sx * 13f, 0f, -sz * 13f), new Vector3(-sx, 0f, 0f));
            }

            void ScreenBand(Vector3 at, Vector3 size, Quaternion turn, int row)
            {
                var band = ArenaKit.Box(root, "ScreenBand", at, size, Dark, turn, collider: false);
                var renderer = band.GetComponent<Renderer>();
                renderer.sharedMaterial = rig.ScreenRow(row);
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // ================= The edge, the world beyond =================

            void Edge()
            {
                float wall = city.Outer + 0.5f;
                const int pieces = 19;
                float each = (wall + 0.5f) * 2f / pieces;
                for (int k = 0; k < 4; k++)
                {
                    var turn = Turn(k);
                    for (int i = 0; i < pieces; i++)
                    {
                        float z = -(wall + 0.5f) + (i + 0.5f) * each;
                        ArenaKit.Box(root, "CityWall", P(k, wall, 2.09f, z), new Vector3(1f, 4.2f, each), Concrete, turn, collider: false, art: "TrafficTokyoWall");
                    }
                    Solid("CityWall", P(k, wall, 3f, 0f), new Vector3(1f, 6f, wall * 2f + 1f), turn);
                    // The containment shell behind it.
                    Solid("Shell", P(k, wall + 2f, 6f, 0f), new Vector3(1f, 12f, wall * 2f + 6f), turn);
                }
                Solid("ShellRoof", center + Vector3.up * 25.5f, new Vector3((wall + 3f) * 2f, 1f, (wall + 3f) * 2f), Quaternion.identity);
            }

            void Backdrop()
            {
                // The ground the far city stands on.
                var skirt = ArenaKit.Box(root, "Skirt", center + Vector3.down * 26f, new Vector3(1800f, 1f, 1800f), new Color(0.05f, 0.05f, 0.07f), collider: false);
                skirt.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float wall = city.Outer + 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    var turn = Turn(k);
                    for (float z = -wall - 30f; z < wall + 30f; z += R(22f, 34f))
                    {
                        float h = R(24f, 70f);
                        Vector3 at = P(k, wall + R(16f, 26f), (h - 25f) * 0.5f, z);
                        Skyline(h > 45f ? "TrafficTokyoTower" : "TrafficTokyoTowerB", at, new Vector3(R(14f, 22f), h + 25f, 22f), turn * Quaternion.Euler(0f, -90f, 0f));
                    }
                    for (int i = 0; i < 14; i++)
                    {
                        float h = R(50f, 150f);
                        Vector3 at = P(k, wall + R(70f, 340f), (h - 25f) * 0.5f, R(-wall - 300f, wall + 300f));
                        Skyline("TrafficTokyoTower", at, new Vector3(R(20f, 36f), h + 25f, R(20f, 36f)), turn * Quaternion.Euler(0f, -90f, 0f));
                    }
                }
                Vector3 mark = center + new Vector3(wall + 80f, 40f, wall + 60f);
                Prop("TrafficTokyoTvTower", mark, new Vector3(36f, 130f, 36f), Quaternion.Euler(0f, 20f, 0f), null);
                var beacon = ArenaKit.Box(root, "Beacon", mark + Vector3.up * 66f, new Vector3(1.4f, 1.4f, 1.4f), Dark, collider: false);
                var renderer = beacon.GetComponent<Renderer>();
                renderer.sharedMaterial = rig.Beacon();
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            void Skyline(string key, Vector3 at, Vector3 size, Quaternion turn)
            {
                var go = ArenaKit.Box(root, key, at, size, Dark, turn, collider: false, art: key);
                UseMaterial(go, towerGlow);
                NoShadows(go);
            }

            void FinishMeshes()
            {
                flat.Build(root);

                var road = new GameObject("WetRoad").transform;
                road.SetParent(root, false);
                asphalt.Build(road);
                var wet = rig.Wet(Asphalt, 0.82f);
                foreach (var r in road.GetComponentsInChildren<Renderer>()) r.sharedMaterial = wet;

                Strips(cyanStrips, Cyan);
                Strips(pinkStrips, Pink);
                soft.Build(root, rig);
            }

            void Strips(FlatMarks marks, Color color)
            {
                var holder = new GameObject("RailNeon").transform;
                holder.SetParent(root, false);
                marks.Build(holder);
                var glow = rig.Own(ArenaKit.Glow(color, 2.6f));
                foreach (var r in holder.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.sharedMaterial = glow;
                }
            }

            void Atmosphere()
            {
                // Rainy night: a dim blue moon behind the cloud, wet navy air that fades the far towers, the ambient kept up
                // so the streets stay readable from the chase camera.
                var at = new GameObject("Atmosphere");
                at.transform.SetParent(root, false);
                at.transform.position = center;
                at.AddComponent<Fx.DriftAtmosphere>().Within(800f).ClearToSky()
                    .Configure(new Vector3(62f, -30f, 0f), new Color(0.55f, 0.65f, 1f), 0.5f, new Color(0.055f, 0.06f, 0.115f), 0.0028f,
                        new Color(0.03f, 0.03f, 0.075f), new Color(0.46f, 0.44f, 0.66f), new Color(0.42f, 0.34f, 0.46f), new Color(0.17f, 0.15f, 0.22f), 1.2f);
                rig.StartRain();
            }

            // ================= Spots, checks =================

            void HiderStarts()
            {
                var taken = new List<Vector3> { built.Station };
                var candidates = new List<Pose>();
                foreach (var lane in city.Lanes)
                {
                    if (lane.length < 15f || Mathf.Abs(lane.dir.y) > 0.02f) continue;
                    candidates.Add(new Pose(lane.start + lane.dir * lane.length * 0.5f, Quaternion.LookRotation(lane.dir)));
                }
                for (int k = 0; k < 16 && candidates.Count > 0; k++)
                {
                    int best = 0;
                    float bestDistance = -1f;
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        float d = float.MaxValue;
                        foreach (var p in taken) d = Mathf.Min(d, Vector3.Distance(p, candidates[i].position));
                        if (d > bestDistance)
                        {
                            bestDistance = d;
                            best = i;
                        }
                    }
                    city.HiderSpawns.Add(candidates[best]);
                    taken.Add(candidates[best].position);
                    candidates.RemoveAt(best);
                }
            }

            // A lane leading nowhere would stop the traffic's planner: say so at once.
            void CheckNetwork()
            {
                foreach (var lane in city.Lanes)
                    if (lane.to >= city.Out.Length || city.Out[lane.to].Count == 0)
                        Debug.LogError($"TrafficTokyo: lane {lane.index} ends at node {lane.to} with no way on.");
            }
        }

        /// <summary>Soft-edged glows laid flat on the ground (light pools, neon on the wet road), one mesh a colour.</summary>
        sealed class SoftQuads
        {
            readonly Dictionary<Color32, (List<Vector3> v, List<Vector2> uv, List<int> t, Color color)> byColor = new();

            public void Add(Color color, Vector3 middle, float sizeX, float sizeZ, float yaw = 0f)
            {
                Color32 key = color;
                if (!byColor.TryGetValue(key, out var mesh)) byColor[key] = mesh = (new List<Vector3>(), new List<Vector2>(), new List<int>(), color);
                var turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 x = turn * Vector3.right * sizeX * 0.5f, z = turn * Vector3.forward * sizeZ * 0.5f;
                int first = mesh.v.Count;
                mesh.v.Add(middle - x - z);
                mesh.v.Add(middle - x + z);
                mesh.v.Add(middle + x + z);
                mesh.v.Add(middle + x - z);
                mesh.uv.Add(new Vector2(0f, 0f));
                mesh.uv.Add(new Vector2(0f, 1f));
                mesh.uv.Add(new Vector2(1f, 1f));
                mesh.uv.Add(new Vector2(1f, 0f));
                mesh.t.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            public void Build(Transform parent, TrafficTokyoRig rig)
            {
                var texture = rig.Own(SoftSpot());
                foreach (var (_, (v, uv, t, color)) in byColor)
                {
                    var mesh = rig.Own(new Mesh { name = "TokyoGlowPool", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 });
                    mesh.SetVertices(v);
                    mesh.SetUVs(0, uv);
                    mesh.SetTriangles(t, 0);
                    var normals = new Vector3[v.Count];
                    var colors = new Color[v.Count];
                    for (int i = 0; i < v.Count; i++)
                    {
                        normals[i] = Vector3.up;
                        colors[i] = Color.white;
                    }
                    mesh.normals = normals;
                    mesh.colors = colors;
                    mesh.RecalculateBounds();
                    var go = new GameObject("TokyoGlowPool");
                    go.transform.SetParent(parent, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = go.AddComponent<MeshRenderer>();
                    var material = rig.Own(ArenaKit.Fade(color));
                    material.SetTexture("_BaseMap", texture);
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }

            static Texture2D SoftSpot()
            {
                const int size = 64;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "TokyoSoftSpot", wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * (3f - 2f * a) * 255f));
                    }
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                return texture;
            }
        }
    }
}
