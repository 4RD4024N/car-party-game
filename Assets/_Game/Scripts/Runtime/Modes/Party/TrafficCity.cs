using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// The traffic hunt's city, built in code on every machine alike (art keys "Traffic*", see
    /// ArtSource/Party/TRAFFIC_BLENDER_PROMPT.md): a grid of streets crossing at right angles, with blocks of towers,
    /// shops and flats between them, open car parks, a park and the police station. Besides the look, it is the road
    /// network the street traffic drives (<see cref="Lanes"/>, right-hand traffic, one lane each way) and the bots'
    /// map (<see cref="Navigation"/>).
    /// </summary>
    public sealed class TrafficCity
    {
        public const int Blocks = 6;
        /// <summary>From one street's middle to the next's (m).</summary>
        public const float Pitch = 72f;
        public const float RoadHalf = 6.5f;
        /// <summary>A lane's middle, right of the street's middle line.</summary>
        public const float LaneOffset = 3.2f;
        public const float Sidewalk = 3.5f;
        /// <summary>The stop line, back from the middle of a crossing.</summary>
        public const float StopBack = 10f;
        /// <summary>Half a block's inside (between the pavements).</summary>
        public const float Inner = Pitch * 0.5f - RoadHalf - Sidewalk;
        const int Side = Blocks + 1;

        // The blocks from the south-west corner, a row a line (B buildings, L car park, K park, S the police station).
        static readonly string[] Layout =
        {
            "LBBBKB",
            "BBLBBB",
            "BKSBBL",
            "BBBLBB",
            "LBBBKB",
            "BBKBBL",
        };

        static readonly Color Asphalt = new(0.17f, 0.17f, 0.19f);
        static readonly Color LotAsphalt = new(0.23f, 0.23f, 0.25f);
        static readonly Color Concrete = new(0.56f, 0.55f, 0.52f);
        static readonly Color Paving = new(0.47f, 0.45f, 0.42f);
        static readonly Color Curb = new(0.72f, 0.71f, 0.68f);
        static readonly Color White = new(0.9f, 0.9f, 0.88f);
        static readonly Color Yellow = new(0.93f, 0.74f, 0.16f);
        static readonly Color Grass = new(0.29f, 0.47f, 0.22f);
        static readonly Color Hedge = new(0.2f, 0.36f, 0.16f);
        static readonly Color Trunk = new(0.3f, 0.22f, 0.15f);
        static readonly Color Metal = new(0.32f, 0.33f, 0.35f);
        static readonly Color StationBlue = new(0.24f, 0.33f, 0.52f);
        static readonly Color[] Facades =
        {
            new(0.76f, 0.72f, 0.65f), new(0.6f, 0.65f, 0.72f), new(0.7f, 0.54f, 0.44f), new(0.5f, 0.52f, 0.57f),
            new(0.83f, 0.79f, 0.7f), new(0.55f, 0.6f, 0.55f), new(0.66f, 0.5f, 0.4f), new(0.42f, 0.45f, 0.5f),
        };

        public sealed class Lane
        {
            public int index, from, to;
            public Vector3 start, end, dir, right;
            public float length;
            /// <summary>A car park on this lane's right, with its way in and out (world points, in driving order).</summary>
            public Vector3[] detour;
        }

        public readonly Vector3 Center;
        public float Half => Blocks * Pitch * 0.5f;
        /// <summary>The city's edge: the wall stands here, nothing drives past it.</summary>
        public float Outer => Half + RoadHalf + Sidewalk + 1f;
        public Transform Root { get; private set; }
        public readonly List<Vector3> Nodes = new();
        public readonly List<Lane> Lanes = new();
        /// <summary>Lanes leaving each crossing (room for the largest preset's nodes: Banliyö has 289).</summary>
        public readonly List<int>[] Out = new List<int>[640];
        /// <summary>A preset with more than one level: which lanes a car at a place may be put back on (null: all).</summary>
        public System.Func<Lane, Vector3, bool> LaneFilter;
        /// <summary>The İstanbul map's plan, when this city is that map (null otherwise).</summary>
        public TrafficIstCity Istanbul { get; private set; }
        public readonly List<Pose> HiderSpawns = new();
        public readonly List<Pose> HunterSpawns = new();
        public Vector3 Station { get; private set; }

        readonly List<Transform> navPoints = new();
        BotNavGraph navigation;
        readonly System.Random random;
        readonly CarModelLibrary library;
        readonly List<Material> parkedPaint = new();

        public TrafficCity(Vector3 center, int seed, CarModelLibrary library, bool istanbul = false)
        {
            Center = center;
            random = new System.Random(seed);
            this.library = library;
            for (int i = 0; i < Out.Length; i++) Out[i] = new List<int>();
            for (int i = 0; i < Side; i++)
                for (int j = 0; j < Side; j++)
                    Nodes.Add(Center + new Vector3(-Half + i * Pitch, 0f, -Half + j * Pitch));
            MakeLanes();
            if (istanbul) Istanbul = new TrafficIstCity(this, center, seed, library);
        }

        float R(float a, float b) => a + (float)random.NextDouble() * (b - a);

        static int NodeIndex(int i, int j) => i * Side + j;

        Kind KindOf(int bi, int bj) => Layout[bj][bi] switch { 'L' => Kind.Lot, 'K' => Kind.Park, 'S' => Kind.Station, _ => Kind.Buildings };

        enum Kind { Buildings, Lot, Park, Station }

        Vector3 BlockMiddle(int bi, int bj) => Center + new Vector3(-Half + (bi + 0.5f) * Pitch, 0f, -Half + (bj + 0.5f) * Pitch);

        /// <summary>The bots' road map (host, built the first time it is asked for, once the city stands).</summary>
        public BotNavGraph Navigation
        {
            get
            {
                if (navigation == null && Root)
                {
                    Physics.SyncTransforms();
                    navigation = new BotNavGraph(navPoints, Pitch * 0.6f);
                }
                return navigation;
            }
        }

        public void Destroy()
        {
            if (Root) Object.Destroy(Root.gameObject);
            Root = null;
            foreach (var m in parkedPaint) if (m) Object.Destroy(m);
            Istanbul?.Destroy();
            parkedPaint.Clear();
            navigation = null;
            navPoints.Clear();
        }

        // ================= The road network =================

        void MakeLanes()
        {
            for (int i = 0; i < Side; i++)
                for (int j = 0; j < Side; j++)
                {
                    foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= Side || nj >= Side) continue;
                        var lane = new Lane { index = Lanes.Count, from = NodeIndex(i, j), to = NodeIndex(ni, nj) };
                        lane.dir = (Nodes[lane.to] - Nodes[lane.from]).normalized;
                        lane.right = new Vector3(lane.dir.z, 0f, -lane.dir.x);
                        lane.start = Nodes[lane.from] + lane.dir * StopBack + lane.right * LaneOffset;
                        lane.end = Nodes[lane.to] - lane.dir * StopBack + lane.right * LaneOffset;
                        lane.length = Vector3.Distance(lane.start, lane.end);
                        Lanes.Add(lane);
                        Out[lane.from].Add(lane.index);
                    }
                }
        }

        /// <summary>The lane from crossing <paramref name="from"/> to <paramref name="to"/>, or null.</summary>
        Lane LaneBetween(int from, int to)
        {
            foreach (int l in Out[from])
                if (Lanes[l].to == to) return Lanes[l];
            return null;
        }

        /// <summary>The closest place on a lane to <paramref name="position"/>, facing the way it drives.</summary>
        public Pose NearestLanePose(Vector3 position, out Lane nearest, out float along)
        {
            nearest = null;
            along = 0f;
            float best = float.MaxValue;
            foreach (var lane in Lanes)
            {
                if (LaneFilter != null && !LaneFilter(lane, position)) continue;
                float t = Mathf.Clamp(Vector3.Dot(position - lane.start, lane.dir), 0f, lane.length);
                Vector3 p = lane.start + lane.dir * t;
                float d = (p - position).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                nearest = lane;
                along = t;
            }
            if (nearest == null) return new Pose(Center, Quaternion.identity);
            return new Pose(nearest.start + nearest.dir * along, Quaternion.LookRotation(nearest.dir));
        }

        /// <summary>Inside the city's wall (with a margin), at about street height.</summary>
        public bool Contains(Vector3 p, float margin = 0f)
        {
            Vector3 d = p - Center;
            return Mathf.Abs(d.x) < Outer + margin && Mathf.Abs(d.z) < Outer + margin && d.y > -30f && d.y < 150f;
        }

        // ================= Building it =================

        /// <summary>A preset that fills this city itself (instead of <see cref="Build"/>), given the root and a way to add bot road points.</summary>
        public void BuildWith(System.Action<TrafficCity, Transform, System.Action<Vector3>> preset)
        {
            Root = ArenaKit.Root("TrafficCity");
            preset(this, Root, p =>
            {
                var t = new GameObject("Nav").transform;
                t.SetParent(Root, false);
                t.position = p;
                navPoints.Add(t);
            });
        }

        /// <summary>A preset that built itself on this city (instead of <see cref="Build"/>): what it made becomes the city's.</summary>
        public void AdoptPreset(Transform root, Vector3 station, IEnumerable<Transform> nav, System.Func<Lane, Vector3, bool> laneFilter)
        {
            Root = root;
            Station = station;
            navPoints.AddRange(nav);
            LaneFilter = laneFilter;
        }

        public void Build()
        {
            Root = ArenaKit.Root("TrafficCity");
            if (Istanbul != null)
            {
                Station = Istanbul.Build(Root, navPoints);
                return;
            }
            var flat = new FlatMarks();

            // The ground (the pavements' concrete), the streets on it, then everything on the blocks.
            float outer = Outer + 3f;
            ArenaKit.Box(Root, "Ground", Center + Vector3.down * 0.5f, new Vector3(outer * 2f, 1f, outer * 2f), Concrete);
            float span = Half * 2f + RoadHalf * 2f;
            for (int k = 0; k < Side; k++)
            {
                float line = -Half + k * Pitch;
                flat.Add(Asphalt, Center + new Vector3(0f, 0.02f, line), span, RoadHalf * 2f);
                flat.Add(Asphalt, Center + new Vector3(line, 0.021f, 0f), RoadHalf * 2f, span);
            }
            Markings(flat);

            for (int bi = 0; bi < Blocks; bi++)
                for (int bj = 0; bj < Blocks; bj++)
                {
                    Vector3 middle = BlockMiddle(bi, bj);
                    Curbs(flat, middle);
                    switch (KindOf(bi, bj))
                    {
                        case Kind.Lot: CarPark(flat, middle, bi, bj); break;
                        case Kind.Park: Park(flat, middle); break;
                        case Kind.Station: PoliceStation(flat, middle); break;
                        default: BuildingBlock(flat, middle); break;
                    }
                    CornerPosts(middle);
                }

            Edge();
            flat.Build(Root);
            NavPoints();
            HiderStarts();
        }

        void Markings(FlatMarks flat)
        {
            // Each stretch of street once: a dashed middle line, a stop line each way, a zebra at each end.
            for (int a = 0; a < Nodes.Count; a++)
                foreach (int l in Out[a])
                {
                    var lane = Lanes[l];
                    float yaw = Mathf.Atan2(lane.dir.x, lane.dir.z) * Mathf.Rad2Deg;
                    // The stop line across this lane, and a zebra over the whole street just past it.
                    flat.Add(White, lane.end + Vector3.up * 0.03f + lane.right * (RoadHalf * 0.5f - LaneOffset), 0.45f, RoadHalf - 0.4f, yaw + 90f);
                    Vector3 zebra = Nodes[lane.to] - lane.dir * (StopBack - 2.4f) + Vector3.up * 0.03f;
                    for (float x = -RoadHalf + 0.9f; x < RoadHalf - 0.5f; x += 1.3f)
                        flat.Add(White, zebra + lane.right * x, 0.6f, 3.2f, yaw);
                    if (lane.from > lane.to) continue;
                    Vector3 middle = (Nodes[lane.from] + Nodes[lane.to]) * 0.5f + Vector3.up * 0.03f;
                    float run = Pitch - StopBack * 2f - 2f;
                    for (float s = -run * 0.5f + 1.5f; s < run * 0.5f - 1f; s += 6f)
                        flat.Add(Yellow, middle + lane.dir * s, 0.18f, 3f, yaw);
                }
        }

        void Curbs(FlatMarks flat, Vector3 middle)
        {
            float edge = Pitch * 0.5f - RoadHalf;
            float length = edge * 2f;
            flat.Add(Curb, middle + new Vector3(0f, 0.04f, edge), length, 0.35f);
            flat.Add(Curb, middle + new Vector3(0f, 0.04f, -edge), length, 0.35f);
            flat.Add(Curb, middle + new Vector3(edge, 0.04f, 0f), 0.35f, length);
            flat.Add(Curb, middle + new Vector3(-edge, 0.04f, 0f), 0.35f, length);
        }

        // A street lamp at two corners of every block and a traffic light at the other two, on the pavement.
        void CornerPosts(Vector3 middle)
        {
            float c = Pitch * 0.5f - RoadHalf - 1.1f;
            Lamp(middle + new Vector3(c, 0f, c), 225f);
            Lamp(middle + new Vector3(-c, 0f, -c), 45f);
            Signal(middle + new Vector3(-c, 0f, c), 135f);
            Signal(middle + new Vector3(c, 0f, -c), 315f);
        }

        void Lamp(Vector3 foot, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var post = ArenaKit.Box(Root, "StreetLamp", foot + Vector3.up * 3.5f, new Vector3(0.3f, 7f, 0.3f), Metal, turn);
            if (ArenaKit.Dress(post, "TrafficStreetLamp")) FitArt(post, new Vector3(1.6f, 7f, 0.4f));
            else ArenaKit.Box(Root, "LampArm", foot + Vector3.up * 6.9f + turn * Vector3.forward * 0.8f, new Vector3(0.2f, 0.2f, 1.6f), Metal, turn, collider: false);
        }

        void Signal(Vector3 foot, float yaw)
        {
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var post = ArenaKit.Box(Root, "TrafficSignal", foot + Vector3.up * 2.2f, new Vector3(0.25f, 4.4f, 0.25f), Metal, turn);
            if (ArenaKit.Dress(post, "TrafficSignal")) FitArt(post, new Vector3(0.6f, 4.4f, 0.6f));
            else ArenaKit.Box(Root, "SignalHead", foot + Vector3.up * 3.9f, new Vector3(0.45f, 1.2f, 0.45f), new Color(0.12f, 0.12f, 0.12f), turn, collider: false);
        }

        /// <summary>
        /// A dressed thin collider (a post) whose model is wider than it: the model's box is set to its own size
        /// (<paramref name="look"/>, centred on the post) instead of the post's.
        /// </summary>
        static void FitArt(GameObject post, Vector3 look)
        {
            Transform model = null;
            foreach (Transform child in post.transform) model = child;
            if (!model) return;
            // The model sits in the post's unit box: rescale it by how much bigger its own box is.
            Vector3 size = post.transform.localScale;
            model.localScale = Vector3.Scale(model.localScale, new Vector3(look.x / size.x, look.y / size.y, look.z / size.z));
            model.localPosition = Vector3.Scale(model.localPosition, new Vector3(look.x / size.x, look.y / size.y, look.z / size.z));
        }

        // ================= Blocks =================

        // Four plots round two crossing alleys: a tower or an office on each, or two narrower houses (flats, shops)
        // facing the street.
        void BuildingBlock(FlatMarks flat, Vector3 middle)
        {
            flat.Add(Paving, middle + Vector3.up * 0.01f, Inner * 2f, Inner * 2f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 plot = middle + new Vector3(sx * 13f, 0f, sz * 13f);
                    // Facing the nearer street of the two the plot is on (east-west or north-south, at random).
                    bool facesX = random.NextDouble() < 0.5;
                    Vector3 facing = facesX ? new Vector3(sx, 0f, 0f) : new Vector3(0f, 0f, sz);
                    var turn = Quaternion.LookRotation(facing);
                    var color = Facades[random.Next(Facades.Length)];
                    double roll = random.NextDouble();
                    if (roll < 0.55)
                    {
                        var (key, height) = roll < 0.18 ? ("TrafficTowerA", 42f) : roll < 0.36 ? ("TrafficTowerB", 30f) : ("TrafficOffice", 20f);
                        ArenaKit.Box(Root, key, plot + Vector3.up * height * 0.5f, new Vector3(22f, height, 22f), color, turn, art: key);
                        Rooftop(plot + Vector3.up * height, 9f, turn);
                    }
                    else
                    {
                        // Two in a row along the street, a 2 m gap between them, both fronts to the street.
                        Vector3 across = turn * Vector3.right;
                        for (int k = -1; k <= 1; k += 2)
                        {
                            bool shop = random.NextDouble() < 0.45;
                            string key = shop ? "TrafficShop" : "TrafficApartment";
                            float height = shop ? 7f : 16f;
                            Vector3 at = plot + across * k * 6f + turn * Vector3.forward * (shop ? 6f : 0f);
                            ArenaKit.Box(Root, key, at + Vector3.up * height * 0.5f, new Vector3(10f, height, shop ? 10f : 22f), Facades[random.Next(Facades.Length)],
                                turn, art: key);
                        }
                    }
                }
        }

        // A few boxes on a roof: plant rooms, water tanks (no colliders: nothing drives up there).
        void Rooftop(Vector3 roof, float spread, Quaternion turn)
        {
            int count = random.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                Vector3 at = roof + turn * new Vector3(R(-spread, spread), 0f, R(-spread, spread));
                float h = R(1.2f, 3f);
                ArenaKit.Box(Root, "Rooftop", at + Vector3.up * h * 0.5f, new Vector3(R(2f, 4f), h, R(2f, 4f)), Metal, turn, collider: false, art: "TrafficRoofUnit");
            }
        }

        // An open car park: a low fence round it, two gaps on one street (in and out), a loop of driving lane inside
        // with parked cars along it. Cars on that street's near lane may drive in, round and out again.
        void CarPark(FlatMarks flat, Vector3 middle, int bi, int bj)
        {
            // Its way in faces a street at random (one with a lane along it, i.e. any of the four).
            int side = random.Next(4);
            var turn = Quaternion.Euler(0f, side * 90f, 0f);
            Vector3 At(float x, float z, float y = 0f) => middle + turn * new Vector3(x, y, z);
            float yaw = side * 90f;

            flat.Add(LotAsphalt, middle + Vector3.up * 0.015f, Inner * 2f, Inner * 2f);
            // The fence: back and both sides whole, the front with two 9 m gaps (x = ±13).
            Fence(At(0f, Inner - 0.2f, 0.5f), new Vector3(Inner * 2f, 1f, 0.3f), turn);
            Fence(At(Inner - 0.2f, 0f, 0.5f), new Vector3(0.3f, 1f, Inner * 2f), turn);
            Fence(At(-Inner + 0.2f, 0f, 0.5f), new Vector3(0.3f, 1f, Inner * 2f), turn);
            Fence(At(0f, -Inner + 0.2f, 0.5f), new Vector3(16f, 1f, 0.3f), turn);
            Fence(At(21.75f, -Inner + 0.2f, 0.5f), new Vector3(8.5f, 1f, 0.3f), turn);
            Fence(At(-21.75f, -Inner + 0.2f, 0.5f), new Vector3(8.5f, 1f, 0.3f), turn);
            ArenaKit.Box(Root, "ParkingSign", At(0f, -Inner + 0.2f, 2.2f), new Vector3(3f, 1.6f, 0.2f), new Color(0.15f, 0.3f, 0.7f), turn * Quaternion.Euler(0f, 180f, 0f), collider: false, art: "TrafficParkingSign");

            // Stalls: a double row down the middle, a row along the back, one down each side.
            var stalls = new List<(Vector3 at, float yaw)>();
            for (float z = -18.5f; z <= 6.5f; z += 2.8f)
            {
                stalls.Add((At(-6.4f, z), yaw - 90f));
                stalls.Add((At(6.4f, z), yaw + 90f));
            }
            for (float x = -21f; x <= 21.1f; x += 2.8f) stalls.Add((At(x, 20.5f), yaw));
            for (float z = -19f; z <= 9.5f; z += 2.8f)
            {
                stalls.Add((At(21f, z), yaw + 90f));
                stalls.Add((At(-21f, z), yaw - 90f));
            }
            foreach (var (at, stallYaw) in stalls)
            {
                var stallTurn = Quaternion.Euler(0f, stallYaw, 0f);
                // The stall's two side lines.
                flat.Add(White, at + Vector3.up * 0.03f + stallTurn * Vector3.right * 1.4f, 0.12f, 5f, stallYaw);
                flat.Add(White, at + Vector3.up * 0.03f - stallTurn * Vector3.right * 1.4f, 0.12f, 5f, stallYaw);
                if (random.NextDouble() < 0.2) ParkedCar(at, stallYaw + (random.NextDouble() < 0.5 ? 0f : 180f));
            }
            // A planted strip between the middle rows, lamps on it.
            flat.Add(Grass, At(0f, -6f, 0.035f), 3f, 26f, yaw);
            Lamp(At(0f, -14f), yaw);
            Lamp(At(0f, 2f), yaw);

            // The way round for the street cars: in at x = +13 from the westward (local) lane, round, out at x = -13.
            Vector3 n = turn * Vector3.back;   // out of the front, to the street
            Vector3 t = turn * Vector3.right;
            int Node(Vector3 p)
            {
                Vector3 d = p - Center;
                return NodeIndex(Mathf.RoundToInt((d.x + Half) / Pitch), Mathf.RoundToInt((d.z + Half) / Pitch));
            }
            Vector3 street = middle + n * (Pitch * 0.5f);
            var lane = LaneBetween(Node(street + t * Pitch * 0.5f), Node(street - t * Pitch * 0.5f));
            if (lane == null || lane.detour != null) return;
            float laneZ = -(Pitch * 0.5f - LaneOffset);
            lane.detour = new[]
            {
                At(22f, laneZ), At(16f, -Inner - 3f), At(13f, -Inner + 1f), At(13f, -17f), At(13f, 8f), At(10f, 12f),
                At(-10f, 12f), At(-13f, 8f), At(-13f, -17f), At(-13f, -Inner + 1f), At(-16f, -Inner - 3f), At(-22f, laneZ),
            };
        }

        void Fence(Vector3 at, Vector3 size, Quaternion turn)
        {
            // Built along its length (the model's Z) so the model is never stretched across its thickness.
            if (size.x > size.z) ArenaKit.Box(Root, "LotFence", at, new Vector3(size.z, size.y, size.x), Metal, turn * Quaternion.Euler(0f, 90f, 0f), art: "TrafficFence");
            else ArenaKit.Box(Root, "LotFence", at, size, Metal, turn, art: "TrafficFence");
        }

        // A parked car: one of the cars of the game, standing still in a stall (fixed, like a wall).
        void ParkedCar(Vector3 at, float yaw)
        {
            if (!library || library.Count == 0) return;
            int model = library.Selectable(random.Next(library.Count));
            var paint = TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)];
            var root = new GameObject("ParkedCar").transform;
            root.SetParent(Root, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var bounds = TrafficCar.Dress(root, library, model, paint, out _, out var material);
            if (material) parkedPaint.Add(material);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        // A little park: grass, trees, hedges with gaps, a fountain in the middle and paths to it.
        void Park(FlatMarks flat, Vector3 middle)
        {
            flat.Add(Grass, middle + Vector3.up * 0.015f, Inner * 2f, Inner * 2f);
            flat.Add(Paving, middle + Vector3.up * 0.03f, 4f, Inner * 2f);
            flat.Add(Paving, middle + Vector3.up * 0.031f, Inner * 2f, 4f);
            ArenaKit.Cylinder(Root, "Fountain", middle + Vector3.up * 0.5f, 7f, 1f, new Color(0.6f, 0.6f, 0.62f), collider: true, art: "TrafficFountain");
            for (int s = 0; s < 4; s++)
            {
                var turn = Quaternion.Euler(0f, s * 90f, 0f);
                // Two hedges on each side, a gap for the path between them.
                foreach (float x in new[] { -14.5f, 14.5f })
                {
                    Vector3 at = middle + turn * new Vector3(x, 0.5f, Inner - 0.6f);
                    ArenaKit.Box(Root, "Hedge", at, new Vector3(1f, 1f, 21f), Hedge, turn * Quaternion.Euler(0f, 90f, 0f), art: "TrafficHedge");
                }
            }
            for (int i = 0; i < 14; i++)
            {
                float x = R(-Inner + 3f, Inner - 3f), z = R(-Inner + 3f, Inner - 3f);
                if (Mathf.Abs(x) < 4.5f || Mathf.Abs(z) < 4.5f) continue; // off the paths and the fountain
                Tree(middle + new Vector3(x, 0f, z));
            }
            for (int s = 0; s < 4; s++)
            {
                var turn = Quaternion.Euler(0f, s * 90f + 45f, 0f);
                ArenaKit.Box(Root, "Bench", middle + turn * new Vector3(0f, 0.45f, 6.5f), new Vector3(2f, 0.9f, 0.7f), new Color(0.45f, 0.3f, 0.18f), turn, art: "TrafficBench");
            }
        }

        void Tree(Vector3 foot)
        {
            float height = R(6f, 9f);
            var trunk = ArenaKit.Box(Root, "Tree", foot + Vector3.up * height * 0.5f, new Vector3(0.6f, height, 0.6f), Trunk, Quaternion.Euler(0f, R(0f, 360f), 0f));
            if (ArenaKit.Dress(trunk, "TrafficTree")) FitArt(trunk, new Vector3(5f, height, 5f));
            else ArenaKit.Box(Root, "Crown", foot + Vector3.up * (height - 1.5f), new Vector3(4f, 3.5f, 4f), Hedge, collider: false);
        }

        // The police station: the building at the back, a yard in front where the police wait, open to the street.
        void PoliceStation(FlatMarks flat, Vector3 middle)
        {
            Station = middle;
            flat.Add(Paving, middle + Vector3.up * 0.01f, Inner * 2f, Inner * 2f);
            var south = Quaternion.LookRotation(Vector3.back);
            ArenaKit.Box(Root, "PoliceStation", middle + new Vector3(0f, 6f, 16f), new Vector3(44f, 12f, 18f), StationBlue, south, art: "TrafficPoliceStation");
            ArenaKit.Box(Root, "StationWall", middle + new Vector3(Inner - 0.3f, 1f, -6f), new Vector3(0.6f, 2f, 40f), Concrete, art: "TrafficWall");
            ArenaKit.Box(Root, "StationWall", middle + new Vector3(-Inner + 0.3f, 1f, -6f), new Vector3(0.6f, 2f, 40f), Concrete, art: "TrafficWall");
            // Parking marks for the police cars, facing out to the street (south).
            for (int k = 0; k < 6; k++)
            {
                Vector3 at = middle + new Vector3(-12.5f + k * 5f, 0f, -2f);
                flat.Add(White, at + new Vector3(2.5f, 0.03f, 0f), 0.15f, 6f);
                HunterSpawns.Add(new Pose(at, south));
            }
        }

        // The city's edge: a wall all round, and tall buildings behind it so the streets do not end in nothing.
        void Edge()
        {
            float wall = Outer + 0.5f;
            for (int s = 0; s < 4; s++)
            {
                var turn = Quaternion.Euler(0f, s * 90f, 0f);
                ArenaKit.Box(Root, "CityWall", Center + turn * new Vector3(0f, 2f, wall), new Vector3(1f, 4f, wall * 2f + 1f), Concrete, turn * Quaternion.Euler(0f, 90f, 0f), art: "TrafficWall");
                for (float x = -wall; x < wall; x += R(18f, 30f))
                {
                    float h = R(18f, 60f);
                    ArenaKit.Box(Root, "Skyline", Center + turn * new Vector3(x, h * 0.5f, wall + 14f), new Vector3(R(14f, 26f), h, 24f),
                        Facades[random.Next(Facades.Length)] * 0.85f, turn * Quaternion.Euler(0f, 180f, 0f), collider: false, art: h > 40f ? "TrafficTowerA" : "TrafficTowerB");
                }
            }
        }

        // ================= Spots =================

        void NavPoints()
        {
            var parent = new GameObject("NavPoints").transform;
            parent.SetParent(Root, false);
            void Add(Vector3 p)
            {
                var t = new GameObject("Nav").transform;
                t.SetParent(parent, false);
                t.position = p;
                navPoints.Add(t);
            }
            foreach (var node in Nodes) Add(node);
            foreach (var lane in Lanes)
                if (lane.from < lane.to) Add((Nodes[lane.from] + Nodes[lane.to]) * 0.5f);
        }

        // The hiders start in the traffic, spread as far from each other and from the station as the streets allow.
        void HiderStarts()
        {
            var taken = new List<Vector3> { Station };
            var candidates = new List<Pose>();
            foreach (var lane in Lanes)
                candidates.Add(new Pose(lane.start + lane.dir * lane.length * 0.5f, Quaternion.LookRotation(lane.dir)));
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
                HiderSpawns.Add(candidates[best]);
                taken.Add(candidates[best].position);
                candidates.RemoveAt(best);
            }
        }
    }
}
