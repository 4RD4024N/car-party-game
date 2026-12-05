using System.Collections.Generic;
using CarParty.Modes;
using UnityEngine;

namespace CarParty.CityGen
{
    /// <summary>
    /// Lays out a city from a <see cref="CityMapDefinition"/>, with nothing but <see cref="System.Random"/> streams from its seed (one per
    /// stage, so a street setting does not reshuffle the trees): a crooked grid of two-lane streets (TrafficCity's sizes, so street
    /// traffic drives it), some inner streets taken out to join two blocks, districts by distance from the middle and the theme, the
    /// police station and the robbers' hideout far apart, buildings on plots facing their street, street furniture, a wall with tunnel
    /// exits, and the modes' points.
    /// </summary>
    public static class CityLayoutPlanner
    {
        const float RoadHalf = TrafficCity.RoadHalf, Sidewalk = TrafficCity.Sidewalk, LaneOffset = TrafficCity.LaneOffset, StopBack = TrafficCity.StopBack;
        const float CurbWidth = 0.35f;
        // flat layers, bottom up: each 13 mm over the last so none fight
        const float YAsphalt = 0.02f, YPaint = 0.033f, YCurb = 0.046f, YWalk = 0.059f, YInside = 0.072f, YDetail = 0.085f, YDetailPaint = 0.098f;

        public static readonly Color Asphalt = new(0.17f, 0.17f, 0.19f);
        public static readonly Color LotAsphalt = new(0.23f, 0.23f, 0.25f);
        public static readonly Color Concrete = new(0.56f, 0.55f, 0.52f);
        public static readonly Color Pavement = new(0.62f, 0.6f, 0.56f);
        public static readonly Color Paving = new(0.47f, 0.45f, 0.42f);
        public static readonly Color PlazaStone = new(0.7f, 0.64f, 0.55f);
        public static readonly Color Curb = new(0.72f, 0.71f, 0.68f);
        public static readonly Color White = new(0.9f, 0.9f, 0.88f);
        public static readonly Color Yellow = new(0.93f, 0.74f, 0.16f);
        public static readonly Color Grass = new(0.29f, 0.47f, 0.22f);
        public static readonly Color Lawn = new(0.36f, 0.55f, 0.27f);
        public static readonly Color Yard = new(0.42f, 0.41f, 0.38f);
        public static readonly Color Grime = new(0.33f, 0.31f, 0.29f);
        public static readonly Color Trunk = new(0.3f, 0.22f, 0.15f);
        public static readonly Color Leaves = new(0.2f, 0.36f, 0.16f);
        public static readonly Color Metal = new(0.32f, 0.33f, 0.35f);
        public static readonly Color StationBlue = new(0.24f, 0.33f, 0.52f);
        public static readonly Color HideoutRed = new(0.55f, 0.2f, 0.16f);
        static readonly Color[] Facades =
        {
            new(0.76f, 0.72f, 0.65f), new(0.6f, 0.65f, 0.72f), new(0.7f, 0.54f, 0.44f), new(0.5f, 0.52f, 0.57f),
            new(0.83f, 0.79f, 0.7f), new(0.55f, 0.6f, 0.55f), new(0.66f, 0.5f, 0.4f), new(0.42f, 0.45f, 0.5f),
        };

        public static Color DistrictColor(CityDistrict district) => district switch
        {
            CityDistrict.Downtown => Paving,
            CityDistrict.Residential => Lawn,
            CityDistrict.Industrial => Yard,
            CityDistrict.Park => Grass,
            CityDistrict.CarPark => LotAsphalt,
            CityDistrict.Plaza => PlazaStone,
            CityDistrict.Station => Paving,
            _ => Grime,
        };

        public static CityLayout Plan(CityMapDefinition definition)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var layout = new Planner(definition).Run();
            layout.milliseconds = watch.Elapsed.TotalMilliseconds;
            return layout;
        }

        sealed class Planner
        {
            readonly CityMapDefinition d;
            readonly CityLayout L = new();
            readonly int bx, bz, nx, nz;
            readonly float pitch;
            readonly System.Random rNet, rDistrict, rBuild, rProp, rPoints;
            int[,] hEdge, vEdge;
            int stationBlock = -1, hideoutBlock = -1, stationSide = -1, hideoutSide = -1;
            readonly List<Vector2> openSpots = new();

            public Planner(CityMapDefinition definition)
            {
                d = definition;
                bx = Mathf.Clamp(d.blocksX, 2, 12);
                bz = Mathf.Clamp(d.blocksZ, 2, 12);
                nx = bx + 1;
                nz = bz + 1;
                pitch = Mathf.Max(48f, d.blockSize);
                int seed = d.seed;
                rNet = new System.Random(Hash(seed, 1));
                rDistrict = new System.Random(Hash(seed, 2));
                rBuild = new System.Random(Hash(seed, 3));
                rProp = new System.Random(Hash(seed, 4));
                rPoints = new System.Random(Hash(seed, 5));
                L.seed = seed;
                L.title = d.Title;
            }

            static int Hash(int seed, int stage) => unchecked(seed * 486187739 + stage * 16777619 + 7);

            static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

            public CityLayout Run()
            {
                Network();
                Merge();
                Lanes();
                Districts();
                Ground();
                foreach (var block in L.blocks) BlockSurfaces(block);
                Markings();
                for (int k = 0; k < L.blocks.Count; k++) Fill(k);
                StreetFurniture();
                Edge();
                Points();
                Validate();
                return L;
            }

            int Node(int i, int j) => i * nz + j;

            // ---------- streets ----------

            void Network()
            {
                L.halfX = bx * pitch * 0.5f;
                L.halfZ = bz * pitch * 0.5f;
                L.outerX = L.halfX + RoadHalf + Sidewalk + 1f;
                L.outerZ = L.halfZ + RoadHalf + Sidewalk + 1f;
                float amp = Mathf.Clamp(d.jitter, 0f, 0.25f) * pitch * 0.5f;
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        var p = new Vector2(-L.halfX + i * pitch, -L.halfZ + j * pitch);
                        // the outer ring stays a rectangle: border crossings only slide along it
                        if (i > 0 && i < nx - 1) p.x += R(rNet, -amp, amp);
                        if (j > 0 && j < nz - 1) p.y += R(rNet, -amp, amp);
                        L.nodes.Add(p);
                        L.degree.Add(0);
                        L.outLanes.Add(new List<int>());
                    }

                hEdge = new int[bx, nz];
                vEdge = new int[nx, bz];
                for (int i = 0; i < bx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        hEdge[i, j] = L.edges.Count;
                        L.edges.Add(new CityEdge { a = Node(i, j), b = Node(i + 1, j), border = j == 0 || j == nz - 1 });
                    }
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < bz; j++)
                    {
                        vEdge[i, j] = L.edges.Count;
                        L.edges.Add(new CityEdge { a = Node(i, j), b = Node(i, j + 1), border = i == 0 || i == nx - 1 });
                    }

                for (int i = 0; i < bx; i++)
                    for (int j = 0; j < bz; j++)
                    {
                        var block = new CityBlock { i = i, j = j };
                        block.nodes[0] = Node(i, j);
                        block.nodes[1] = Node(i + 1, j);
                        block.nodes[2] = Node(i + 1, j + 1);
                        block.nodes[3] = Node(i, j + 1);
                        for (int k = 0; k < 4; k++)
                        {
                            block.corners[k] = L.nodes[block.nodes[k]];
                            block.street[k] = true;
                        }
                        L.blocks.Add(block);
                    }
            }

            int BlockIndex(int i, int j) => i * bz + j;

            // A block is joined to at most one other, so every crossing keeps two streets or more and the network stays in one piece
            // (an edge between two different faces is never a bridge).
            void Merge()
            {
                var inner = new List<int>();
                for (int e = 0; e < L.edges.Count; e++)
                    if (!L.edges[e].border) inner.Add(e);
                Shuffle(inner, rNet);
                int want = Mathf.RoundToInt(inner.Count * Mathf.Clamp01(d.mergeBlocks));
                int done = 0;
                foreach (int e in inner)
                {
                    if (done >= want) break;
                    if (!Sides(e, out int first, out int firstSide, out int second, out int secondSide)) continue;
                    var a = L.blocks[first];
                    var b = L.blocks[second];
                    if (a.partner >= 0 || b.partner >= 0) continue;
                    L.edges[e].removed = true;
                    a.partner = second;
                    b.partner = first;
                    a.street[firstSide] = false;
                    b.street[secondSide] = false;
                    done++;
                }
            }

            // the two blocks an inner edge lies between, and which of their sides it is
            bool Sides(int e, out int first, out int firstSide, out int second, out int secondSide)
            {
                first = second = firstSide = secondSide = -1;
                for (int i = 0; i < bx; i++)
                    for (int j = 1; j < nz - 1; j++)
                        if (hEdge[i, j] == e)
                        {
                            first = BlockIndex(i, j - 1); firstSide = 2;
                            second = BlockIndex(i, j); secondSide = 0;
                            return true;
                        }
                for (int i = 1; i < nx - 1; i++)
                    for (int j = 0; j < bz; j++)
                        if (vEdge[i, j] == e)
                        {
                            first = BlockIndex(i - 1, j); firstSide = 1;
                            second = BlockIndex(i, j); secondSide = 3;
                            return true;
                        }
                return false;
            }

            void Lanes()
            {
                foreach (var edge in L.edges)
                {
                    if (edge.removed) continue;
                    L.degree[edge.a]++;
                    L.degree[edge.b]++;
                    AddLane(edge.a, edge.b);
                    AddLane(edge.b, edge.a);
                }
            }

            void AddLane(int from, int to)
            {
                Vector2 a = L.nodes[from], b = L.nodes[to];
                Vector2 dir = (b - a).normalized;
                Vector2 right = Right(dir);
                var lane = new CityLane
                {
                    from = from,
                    to = to,
                    dir = dir,
                    start = a + dir * StopBack + right * LaneOffset,
                    end = b - dir * StopBack + right * LaneOffset,
                };
                lane.length = Vector2.Distance(lane.start, lane.end);
                L.outLanes[from].Add(L.lanes.Count);
                L.lanes.Add(lane);
            }

            // ---------- districts ----------

            void Districts()
            {
                float industrialAngle = R(rDistrict, 0f, Mathf.PI * 2f);
                var industrialSide = new Vector2(Mathf.Cos(industrialAngle), Mathf.Sin(industrialAngle));
                float core = Mathf.Clamp01(d.downtownSize);
                for (int k = 0; k < L.blocks.Count; k++)
                {
                    var block = L.blocks[k];
                    if (block.partner >= 0 && block.partner < k)
                    {
                        block.district = L.blocks[block.partner].district;
                        continue;
                    }
                    Vector2 c = block.Center;
                    float far = Mathf.Max(Mathf.Abs(c.x) / L.halfX, Mathf.Abs(c.y) / L.halfZ);
                    float side = c.sqrMagnitude > 1f ? Vector2.Dot(c.normalized, industrialSide) : 0f;
                    double roll = rDistrict.NextDouble();
                    CityDistrict district = d.theme switch
                    {
                        CityTheme.Downtown => far < core * 1.4f + 0.25f ? CityDistrict.Downtown : roll < 0.6 ? CityDistrict.Residential : CityDistrict.Industrial,
                        CityTheme.Residential => far < core * 0.6f ? CityDistrict.Downtown : roll < 0.9 ? CityDistrict.Residential : CityDistrict.Industrial,
                        CityTheme.Industrial => far < core * 0.6f ? CityDistrict.Downtown : roll < 0.72 ? CityDistrict.Industrial : CityDistrict.Residential,
                        _ => far < core ? CityDistrict.Downtown : side > 0.35f ? CityDistrict.Industrial : CityDistrict.Residential,
                    };
                    double special = rDistrict.NextDouble();
                    float parks = d.parks, lots = d.carParks, plazas = d.plazas * (district == CityDistrict.Downtown ? 2f : 0.5f);
                    if (special < parks) district = CityDistrict.Park;
                    else if (special < parks + lots) district = CityDistrict.CarPark;
                    else if (special < parks + lots + plazas) district = CityDistrict.Plaza;
                    block.district = district;
                }

                // the station on the city's edge, the hideout as far from it as the city goes
                var edgeBlocks = new List<int>();
                var single = new List<int>();
                for (int k = 0; k < L.blocks.Count; k++)
                {
                    var block = L.blocks[k];
                    if (block.partner >= 0) continue;
                    single.Add(k);
                    if (block.i == 0 || block.j == 0 || block.i == bx - 1 || block.j == bz - 1) edgeBlocks.Add(k);
                }
                if (single.Count == 0) single.Add(0);
                var pool = edgeBlocks.Count > 0 ? edgeBlocks : single;
                stationBlock = pool[rDistrict.Next(pool.Count)];
                Vector2 station = L.blocks[stationBlock].Center;
                var far2 = new List<int>(single);
                far2.Remove(stationBlock);
                if (far2.Count == 0) far2.Add(stationBlock == 0 && L.blocks.Count > 1 ? 1 : 0);
                far2.Sort((a, b) => Vector2.Distance(L.blocks[b].Center, station).CompareTo(Vector2.Distance(L.blocks[a].Center, station)));
                hideoutBlock = far2[rDistrict.Next(Mathf.Min(3, far2.Count))];
                L.blocks[stationBlock].district = CityDistrict.Station;
                L.blocks[hideoutBlock].district = CityDistrict.Hideout;
                stationSide = FacingSide(L.blocks[stationBlock]);
                hideoutSide = FacingSide(L.blocks[hideoutBlock]);
            }

            // the street side looking most towards the middle of the city
            int FacingSide(CityBlock block)
            {
                int best = -1;
                float bestDot = float.MinValue;
                Vector2 toMiddle = -block.Center;
                for (int k = 0; k < 4; k++)
                {
                    if (!block.street[k]) continue;
                    float dot = Vector2.Dot(Outward(block.corners, k), toMiddle.sqrMagnitude > 1f ? toMiddle.normalized : Vector2.up);
                    if (dot > bestDot) (bestDot, best) = (dot, k);
                }
                return best < 0 ? 0 : best;
            }

            // ---------- ground and street paint ----------

            void Ground()
            {
                float extra = 40f;
                L.boxes.Add(new CityBox
                {
                    name = "Ground", kind = CityBoxKind.Ground, center = new Vector3(0f, -0.5f, 0f),
                    size = new Vector3((L.outerX + extra) * 2f, 1f, (L.outerZ + extra) * 2f), color = Concrete,
                });
                float rx = L.halfX + RoadHalf, rz = L.halfZ + RoadHalf;
                Surface(Rect(Vector2.zero, rx, rz), YAsphalt, Asphalt);
                // pavement outside the ring road, out to the wall
                float ox = L.outerX + 1f, oz = L.outerZ + 1f;
                Surface(RectMinMax(-ox, -oz, ox, -rz), YWalk, Pavement);
                Surface(RectMinMax(-ox, rz, ox, oz), YWalk, Pavement);
                Surface(RectMinMax(-ox, -rz, -rx, rz), YWalk, Pavement);
                Surface(RectMinMax(rx, -rz, ox, rz), YWalk, Pavement);
                Surface(RectMinMax(-rx - CurbWidth, -rz - CurbWidth, rx + CurbWidth, -rz), YCurb + 0.02f, Curb);
                Surface(RectMinMax(-rx - CurbWidth, rz, rx + CurbWidth, rz + CurbWidth), YCurb + 0.02f, Curb);
                Surface(RectMinMax(-rx - CurbWidth, -rz, -rx, rz), YCurb + 0.02f, Curb);
                Surface(RectMinMax(rx, -rz, rx + CurbWidth, rz), YCurb + 0.02f, Curb);
            }

            void BlockSurfaces(CityBlock block)
            {
                Surface(InsetBlock(block, RoadHalf), YCurb, Curb);
                Surface(InsetBlock(block, RoadHalf + CurbWidth), YWalk, Pavement);
                Surface(InsetBlock(block, RoadHalf + Sidewalk), YInside, DistrictColor(block.district));
            }

            void Markings()
            {
                foreach (var edge in L.edges)
                {
                    if (edge.removed) continue;
                    Vector2 a = L.nodes[edge.a], b = L.nodes[edge.b];
                    Vector2 dir = (b - a).normalized;
                    float length = Vector2.Distance(a, b);
                    // dashed middle line between the stop lines
                    for (float s = StopBack + 2f; s < length - StopBack - 3f; s += 6f)
                        Surface(Quad(a + dir * (s + 1.5f), dir, 3f, 0.18f), YPaint, Yellow);
                    Approach(edge.b, b, dir);
                    Approach(edge.a, a, -dir);
                }
            }

            // stop line and zebra for the lane coming into a crossing of three streets or more
            void Approach(int node, Vector2 at, Vector2 dir)
            {
                if (L.degree[node] < 3) return;
                Vector2 right = Right(dir);
                Surface(Quad(at - dir * StopBack + right * (RoadHalf * 0.5f), dir, 0.45f, RoadHalf - 0.4f), YPaint, White);
                Vector2 zebra = at - dir * (StopBack - 2.4f);
                for (float x = -RoadHalf + 0.9f; x < RoadHalf - 0.5f; x += 1.3f)
                    Surface(Quad(zebra + right * x, dir, 3.2f, 0.6f), YPaint, White);
            }

            // ---------- blocks ----------

            void Fill(int index)
            {
                var block = L.blocks[index];
                var inner = InsetBlock(block, RoadHalf + Sidewalk);
                switch (block.district)
                {
                    case CityDistrict.Park: Park(block, inner); break;
                    case CityDistrict.CarPark: CarPark(block, inner); break;
                    case CityDistrict.Plaza: Plaza(block, inner); break;
                    case CityDistrict.Station: Station(block, inner); break;
                    case CityDistrict.Hideout: Hideout(block, inner); break;
                    default: Plots(block, inner); break;
                }
            }

            void Plots(CityBlock block, Vector2[] inner)
            {
                float width = (Vector2.Distance(inner[0], inner[1]) + Vector2.Distance(inner[3], inner[2])) * 0.5f;
                float depth = (Vector2.Distance(inner[0], inner[3]) + Vector2.Distance(inner[1], inner[2])) * 0.5f;
                int nu = Mathf.Clamp(Mathf.RoundToInt(width / 26f), 1, 3), nv = Mathf.Clamp(Mathf.RoundToInt(depth / 26f), 1, 3);
                for (int a = 0; a < nu; a++)
                    for (int b = 0; b < nv; b++)
                    {
                        var plot = Sub(inner, a / (float)nu, (a + 1) / (float)nu, b / (float)nv, (b + 1) / (float)nv);
                        // alleys between plots, none at the block's edge
                        plot = Inset(plot, new[] { b == 0 ? 0.3f : 1.2f, a == nu - 1 ? 0.3f : 1.2f, b == nv - 1 ? 0.3f : 1.2f, a == 0 ? 0.3f : 1.2f });
                        var sides = new List<int>();
                        if (b == 0 && block.street[0]) sides.Add(0);
                        if (a == nu - 1 && block.street[1]) sides.Add(1);
                        if (b == nv - 1 && block.street[2]) sides.Add(2);
                        if (a == 0 && block.street[3]) sides.Add(3);
                        if (sides.Count == 0)
                        {
                            Courtyard(block, plot);
                            continue;
                        }
                        int side = sides[rBuild.Next(sides.Count)];
                        Vector2 f = Outward(block.corners, side);
                        FitRect(plot, f, out Vector2 c, out float w, out float dd);
                        if (w < 6f || dd < 6f) continue;
                        bool corner = sides.Count > 1;
                        switch (block.district)
                        {
                            case CityDistrict.Downtown: Downtown(c, w, dd, f, corner); break;
                            case CityDistrict.Industrial: Industrial(c, w, dd, f, corner); break;
                            default: Residential(c, w, dd, f, corner); break;
                        }
                    }
            }

            void Downtown(Vector2 c, float w, float dd, Vector2 f, bool corner)
            {
                if (w >= 16f && dd >= 16f)
                {
                    double roll = rBuild.NextDouble();
                    var (key, height) = roll < 0.28 ? ("TrafficTowerA", 42f) : roll < 0.5 ? ("TrafficTowerB", 30f)
                        : roll < 0.75 ? ("TrafficOffice", 20f) : ("CityGenMidrise", 24f);
                    if (corner && roll > 0.9 && w >= 20f) (key, height) = ("CityGenBank", 14f);
                    height *= d.heightScale * R(rBuild, 0.85f, 1.15f);
                    float bw = Mathf.Min(w, 24f), bd = Mathf.Min(dd, 24f);
                    Building(key, c, f, 0f, dd * 0.5f - bd * 0.5f, bw, height, bd);
                    if (key.StartsWith("TrafficTower") || key == "TrafficOffice")
                        Rooftop(Frame(c, f, 0f, dd * 0.5f - bd * 0.5f), height, Mathf.Min(bw, bd) * 0.35f, f);
                    return;
                }
                Row(c, w, dd, f, corner, 10f, "TrafficShop", 7f, 10f, "CityGenCornerShop", 8f, 12f);
            }

            void Residential(Vector2 c, float w, float dd, Vector2 f, bool corner)
            {
                double roll = rBuild.NextDouble();
                if (w >= 18f && dd >= 16f && roll < 0.22)
                    Building("CityGenMidrise", c, f, 0f, dd * 0.5f - Mathf.Min(dd, 22f) * 0.5f, Mathf.Min(w, 22f), 24f * d.heightScale, Mathf.Min(dd, 22f));
                else if (roll < 0.55) Row(c, w, dd, f, corner, 10f, "TrafficApartment", 16f, 22f, "CityGenCornerShop", 8f, 12f);
                else Row(c, w, dd, f, corner, 10f, "CityGenRowHouse", 12f, 14f, "CityGenCornerShop", 8f, 12f);
            }

            void Industrial(Vector2 c, float w, float dd, Vector2 f, bool corner)
            {
                Surface(RectIn(c, f, 0f, 0f, w, dd), YDetail, Concrete);
                if (w < 14f || dd < 12f)
                {
                    Prop("Container", "CityGenContainer", Frame(c, f, 0f, 0f), new Vector3(6f, 2.6f, 2.5f), f, Metal);
                    return;
                }
                double roll = rBuild.NextDouble();
                if (corner && roll < 0.25)
                {
                    Building("CityGenGasStation", c, f, 0f, dd * 0.5f - 6.5f, Mathf.Min(w, 18f), 6f, Mathf.Min(dd, 12f));
                    return;
                }
                float bw = Mathf.Min(w, 26f), bd = Mathf.Min(dd, 22f);
                Building("CityGenWarehouse", c, f, 0f, dd * 0.5f - bd * 0.5f, bw, 10f * R(rBuild, 0.9f, 1.15f), bd);
                if (dd - bd > 7f)
                    Prop("Container", "CityGenContainer", Frame(c, f, R(rBuild, -w * 0.25f, w * 0.25f), -dd * 0.5f + 2f), new Vector3(6f, 2.6f, 2.5f), Right(f), Metal);
                if (w - bw > 7f && roll > 0.7)
                    Prop("WaterTower", "CityGenWaterTower", Frame(c, f, (bw + (w - bw) * 0.5f) * 0.5f, 0f), new Vector3(6f, 14f, 6f), f, Metal);
            }

            // a row of narrow buildings along the street, a different key at the corner ends
            void Row(Vector2 c, float w, float dd, Vector2 f, bool corner, float unit, string key, float height, float depth,
                string cornerKey, float cornerHeight, float cornerDepth)
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(w / unit));
                float u = w / n;
                for (int k = 0; k < n; k++)
                {
                    bool end = corner && (k == 0 || k == n - 1);
                    string art = end ? cornerKey : key;
                    float h = (end ? cornerHeight : height) * d.heightScale * R(rBuild, 0.92f, 1.1f);
                    float bd = Mathf.Min(dd, end ? cornerDepth : depth);
                    Building(art, c, f, -w * 0.5f + u * (k + 0.5f), dd * 0.5f - bd * 0.5f, u - 0.4f, h, bd);
                }
            }

            void Courtyard(CityBlock block, Vector2[] plot)
            {
                Surface(plot, YDetail, block.district == CityDistrict.Industrial ? Concrete : Lawn);
                Vector2 c = Centroid(plot);
                if (block.district == CityDistrict.Industrial)
                {
                    Prop("Container", "CityGenContainer", c, new Vector3(6f, 2.6f, 2.5f), Right(Outward(block.corners, 0)), Metal);
                    return;
                }
                int trees = Mathf.RoundToInt(3f * d.treeDensity);
                for (int t = 0; t < trees; t++) Tree(c + new Vector2(R(rBuild, -5f, 5f), R(rBuild, -5f, 5f)));
            }

            void Park(CityBlock block, Vector2[] inner)
            {
                Surface(Sub(inner, 0.46f, 0.54f, 0f, 1f), YDetail, Paving);
                Surface(Sub(inner, 0f, 1f, 0.46f, 0.54f), YDetail + 0.006f, Paving);
                Vector2 c = Bilinear(inner, 0.5f, 0.5f);
                L.boxes.Add(new CityBox
                {
                    name = "Fountain", art = "TrafficFountain", kind = CityBoxKind.Prop, cylinder = true,
                    center = new Vector3(c.x, 0.5f, c.y), size = new Vector3(7f, 1f, 7f), color = new Color(0.6f, 0.6f, 0.62f),
                });
                float area = Area(inner);
                int trees = Mathf.RoundToInt(area / 160f * d.treeDensity * 1.6f);
                for (int t = 0; t < trees; t++)
                {
                    float u = R(rBuild, 0.07f, 0.93f), v = R(rBuild, 0.07f, 0.93f);
                    if (Mathf.Abs(u - 0.5f) < 0.1f || Mathf.Abs(v - 0.5f) < 0.1f) continue;
                    Tree(Bilinear(inner, u, v));
                }
                for (int s = 0; s < 4; s++)
                {
                    float u = s % 2 == 0 ? 0.36f : 0.64f, v = s < 2 ? 0.36f : 0.64f;
                    Vector2 at = Bilinear(inner, u, v);
                    Prop("Bench", "TrafficBench", at, new Vector3(2f, 0.9f, 0.7f), (c - at).normalized, new Color(0.45f, 0.3f, 0.18f));
                }
                openSpots.Add(Bilinear(inner, 0.5f, 0.75f));
                openSpots.Add(Bilinear(inner, 0.25f, 0.5f));
            }

            void CarPark(CityBlock block, Vector2[] inner)
            {
                int side = FacingSide(block);
                Vector2 f = Outward(block.corners, side);
                FitRect(inner, f, out Vector2 c, out float w, out float dd);
                Vector2 r = Right(f);
                // two double rows of stalls across the lot
                foreach (float row in new[] { -dd * 0.22f, dd * 0.18f })
                    for (float x = -w * 0.5f + 3f; x <= w * 0.5f - 3f; x += 2.8f)
                        foreach (int facing in new[] { -1, 1 })
                        {
                            Vector2 at = Frame(c, f, x, row + facing * 2.6f);
                            Surface(Quad(at + r * 1.4f, f, 5f, 0.12f), YDetailPaint, White);
                            if (rBuild.NextDouble() < d.parkedCars) L.parkedCars.Add(new CityPose(at, f * facing * (rBuild.NextDouble() < 0.5 ? 1f : -1f)));
                        }
                for (int k = 0; k < 4; k++)
                    if (block.street[k]) FenceWithGap(inner[k], inner[(k + 1) % 4]);
                Lamp(Frame(c, f, -w * 0.25f, 0f), f);
                Lamp(Frame(c, f, w * 0.25f, 0f), f);
                openSpots.Add(Frame(c, f, 0f, -dd * 0.02f));
            }

            void FenceWithGap(Vector2 a, Vector2 b)
            {
                float length = Vector2.Distance(a, b);
                if (length < 16f) return;
                Vector2 dir = (b - a) / length;
                float gap = 11f, run = (length - gap) * 0.5f - 0.5f;
                Fence(a + dir * 0.5f, a + dir * (0.5f + run));
                Fence(b - dir * (0.5f + run), b - dir * 0.5f);
            }

            void Fence(Vector2 a, Vector2 b)
            {
                float length = Vector2.Distance(a, b);
                if (length < 1f) return;
                Vector2 m = (a + b) * 0.5f;
                L.boxes.Add(new CityBox
                {
                    name = "LotFence", art = "TrafficFence", kind = CityBoxKind.Prop, center = new Vector3(m.x, 0.5f, m.y),
                    size = new Vector3(0.3f, 1f, length), yaw = Yaw(b - a), color = Metal,
                });
            }

            void Plaza(CityBlock block, Vector2[] inner)
            {
                var stone = Inset(inner, new[] { 3f, 3f, 3f, 3f });
                Surface(stone, YDetail, Pavement);
                Vector2 c = Centroid(inner);
                Prop("Kiosk", "CityGenKiosk", c, new Vector3(3f, 3f, 3f), Outward(block.corners, FacingSide(block)), new Color(0.3f, 0.45f, 0.35f));
                int planters = 6;
                for (int k = 0; k < planters; k++)
                {
                    float a = (k + 0.5f) / planters * Mathf.PI * 2f;
                    Vector2 at = Bilinear(inner, 0.5f + Mathf.Cos(a) * 0.3f, 0.5f + Mathf.Sin(a) * 0.3f);
                    Prop("Planter", "CityGenPlanter", at, new Vector3(3f, 0.8f, 1.2f), (at - c).normalized, Concrete);
                }
                for (int k = 0; k < 4; k++)
                {
                    if (rBuild.NextDouble() > d.treeDensity) continue;
                    Tree(Bilinear(inner, k % 2 == 0 ? 0.15f : 0.85f, k < 2 ? 0.15f : 0.85f));
                }
                openSpots.Add(Bilinear(inner, 0.5f, 0.2f));
            }

            void Station(CityBlock block, Vector2[] inner)
            {
                Vector2 f = Outward(block.corners, stationSide);
                FitRect(inner, f, out Vector2 c, out float w, out float dd);
                float bd = Mathf.Min(18f, dd * 0.42f), bw = Mathf.Min(44f, w * 0.9f);
                float back = -dd * 0.5f + 1f;
                Building("TrafficPoliceStation", c, f, 0f, back + bd * 0.5f, bw, 12f, bd, StationBlue);
                Surface(RectIn(c, f, 0f, (back + bd + dd * 0.5f) * 0.5f, w - 1f, dd * 0.5f - back - bd), YDetail, Concrete);
                float row = back + bd + 5f;
                int n = Mathf.Clamp(Mathf.FloorToInt((w - 4f) / 5f), 2, 6);
                for (int k = 0; k < n; k++)
                {
                    float x = (k - (n - 1) * 0.5f) * 5f;
                    Vector2 at = Frame(c, f, x, row);
                    Surface(Quad(Frame(c, f, x + 2.5f, row), f, 6f, 0.15f), YDetailPaint, White);
                    L.copSpawns.Add(new CityPose(at, f));
                }
                L.station = Frame(c, f, 0f, row);
                foreach (int s in new[] { -1, 1 })
                    L.boxes.Add(new CityBox
                    {
                        name = "StationWall", art = "TrafficWall", kind = CityBoxKind.Prop,
                        center = V3(Frame(c, f, s * (w * 0.5f - 0.3f), back + bd * 0.5f), 1f), size = new Vector3(0.6f, 2f, bd), yaw = Yaw(f), color = Concrete,
                    });
            }

            void Hideout(CityBlock block, Vector2[] inner)
            {
                Vector2 f = Outward(block.corners, hideoutSide);
                FitRect(inner, f, out Vector2 c, out float w, out float dd);
                float bd = Mathf.Min(22f, dd * 0.42f), bw = Mathf.Min(26f, w * 0.8f);
                float back = -dd * 0.5f + 1f;
                Building("CityGenHideout", c, f, 0f, back + bd * 0.5f, bw, 9f, bd, HideoutRed);
                float front = back + bd;
                float yard = dd * 0.5f - front;
                float radius = Mathf.Clamp(Mathf.Min(w * 0.5f, yard * 0.5f) - 0.5f, 8f, 15f);
                Vector2 zone = Frame(c, f, 0f, front + yard * 0.5f);
                L.hideout = new CityZone { at = zone, radius = radius, yaw = Yaw(f) };
                Surface(RectIn(c, f, 0f, front + yard * 0.5f, w - 1f, yard), YDetail, Grime);
                int n = Mathf.Clamp(Mathf.FloorToInt((radius * 2f - 2f) / 5f), 2, 6);
                for (int k = 0; k < n; k++)
                    L.robberSpawns.Add(new CityPose(Frame(c, f, (k - (n - 1) * 0.5f) * 5f, front + yard * 0.45f), f));
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * (w * 0.5f - 1.6f);
                    if (Mathf.Abs(x) - 1.6f > radius)
                        Prop("Container", "CityGenContainer", Frame(c, f, x, front + yard * 0.45f), new Vector3(6f, 2.6f, 2.5f), Right(f), HideoutRed);
                    Prop("Dumpster", "CityGenDumpster", Frame(c, f, s * (bw * 0.5f + 2f), front - 2f), new Vector3(2f, 1.4f, 1.2f), f, Metal);
                }
            }

            // ---------- street furniture ----------

            void StreetFurniture()
            {
                int busStops = 0;
                for (int k = 0; k < L.blocks.Count; k++)
                {
                    var block = L.blocks[k];
                    var curb = InsetBlock(block, RoadHalf);
                    for (int s = 0; s < 4; s++)
                    {
                        if (!block.street[s]) continue;
                        // cars drive out of the station's and the hideout's yards over this pavement
                        if ((k == stationBlock && s == stationSide) || (k == hideoutBlock && s == hideoutSide)) continue;
                        Vector2 a = curb[s], b = curb[(s + 1) % 4];
                        float length = Vector2.Distance(a, b);
                        Vector2 e = (b - a) / Mathf.Max(length, 0.01f);
                        Vector2 n = Perp(e);
                        bool lot = block.district == CityDistrict.CarPark;
                        int slot = 0;
                        for (float t = 9f; t < length - 9f; t += 13f, slot++)
                        {
                            Vector2 at = a + e * t;
                            if (lot && Mathf.Abs(t - length * 0.5f) < 9f) continue;
                            if (slot % 2 == 0)
                            {
                                if (rProp.NextDouble() < 0.4 + 0.6 * d.propDensity) Lamp(at + n * (CurbWidth + 0.7f), n);
                                continue;
                            }
                            double roll = rProp.NextDouble();
                            if (roll < d.treeDensity * 0.75f && block.district != CityDistrict.Industrial) Tree(at + n * (Sidewalk * 0.6f));
                            else if (roll < 0.75 && rProp.NextDouble() < d.propDensity)
                            {
                                double what = rProp.NextDouble();
                                if (what < 0.25) Prop("Hydrant", "CityGenHydrant", at + n * 1f, new Vector3(0.5f, 0.9f, 0.5f), -n, new Color(0.8f, 0.15f, 0.12f));
                                else if (what < 0.45 && busStops < L.blocks.Count / 3 && block.district != CityDistrict.Industrial)
                                {
                                    Prop("BusStop", "CityGenBusStop", at + n * (Sidewalk - 1f), new Vector3(4f, 3f, 1.6f), -n, Metal);
                                    busStops++;
                                }
                                else if (what < 0.65) Prop("Bench", "TrafficBench", at + n * (Sidewalk - 0.7f), new Vector3(2f, 0.9f, 0.7f), -n, new Color(0.45f, 0.3f, 0.18f));
                                else if (what < 0.85 && block.district != CityDistrict.Park) Prop("Dumpster", "CityGenDumpster", at + n * (Sidewalk - 0.9f), new Vector3(2f, 1.4f, 1.2f), -n, new Color(0.2f, 0.4f, 0.25f));
                                else if (block.district == CityDistrict.Downtown || block.district == CityDistrict.Industrial)
                                    Prop("Billboard", "CityGenBillboard", at + n * (Sidewalk + 1.5f), new Vector3(8f, 9f, 1f), -n, Metal, collider: false);
                            }
                        }
                    }
                    // crossing corners: lamps and signals, as TrafficCity has them
                    for (int c = 0; c < 4; c++)
                    {
                        int before = (c + 3) % 4;
                        if (!block.street[c] || !block.street[before]) continue;
                        Vector2 nIn = Perp((curb[(c + 1) % 4] - curb[c]).normalized), nPrev = Perp((curb[c] - curb[before]).normalized);
                        Vector2 at = curb[c] + (nIn + nPrev) * 1.1f;
                        Vector2 inward = (nIn + nPrev).normalized;
                        if (c % 2 == 0 || L.degree[block.nodes[c]] < 3) Lamp(at, inward);
                        else Signal(at, inward);
                    }
                }
            }

            void Lamp(Vector2 foot, Vector2 facing) => L.boxes.Add(new CityBox
            {
                name = "StreetLamp", art = "TrafficStreetLamp", kind = CityBoxKind.Prop, center = V3(foot, 3.5f), size = new Vector3(0.3f, 7f, 0.3f),
                yaw = Yaw(facing), color = Metal, look = new Vector3(1.6f, 7f, 0.4f),
            });

            void Signal(Vector2 foot, Vector2 facing) => L.boxes.Add(new CityBox
            {
                name = "TrafficSignal", art = "TrafficSignal", kind = CityBoxKind.Prop, center = V3(foot, 2.2f), size = new Vector3(0.25f, 4.4f, 0.25f),
                yaw = Yaw(facing), color = Metal, look = new Vector3(0.6f, 4.4f, 0.6f),
            });

            void Tree(Vector2 foot)
            {
                float height = R(rProp, 6f, 9f);
                L.boxes.Add(new CityBox
                {
                    name = "Tree", art = "TrafficTree", kind = CityBoxKind.Prop, center = V3(foot, height * 0.5f), size = new Vector3(0.6f, height, 0.6f),
                    yaw = R(rProp, 0f, 360f), color = Trunk, look = new Vector3(5f, height, 5f),
                    fallback = new CityBox { name = "Crown", kind = CityBoxKind.Prop, center = V3(foot, height - 1.5f), size = new Vector3(4f, 3.5f, 4f), color = Leaves, collider = false },
                });
            }

            void Prop(string name, string art, Vector2 at, Vector3 size, Vector2 facing, Color color, bool collider = true) => L.boxes.Add(new CityBox
            {
                name = name, art = art, kind = CityBoxKind.Prop, center = V3(at, size.y * 0.5f), size = size, yaw = Yaw(facing), color = color, collider = collider,
            });

            void Building(string art, Vector2 c, Vector2 f, float x, float z, float w, float h, float dd, Color? color = null)
            {
                Vector2 at = Frame(c, f, x, z);
                L.boxes.Add(new CityBox
                {
                    name = art, art = art, kind = CityBoxKind.Building, center = V3(at, h * 0.5f), size = new Vector3(w, h, dd), yaw = Yaw(f),
                    color = color ?? Facades[rBuild.Next(Facades.Length)],
                });
            }

            // boxes on a roof, no colliders
            void Rooftop(Vector2 roof, float height, float spread, Vector2 f)
            {
                int count = rBuild.Next(1, 4);
                for (int i = 0; i < count; i++)
                {
                    Vector2 at = Frame(roof, f, R(rBuild, -spread, spread), R(rBuild, -spread, spread));
                    float h = R(rBuild, 1.2f, 3f);
                    L.boxes.Add(new CityBox
                    {
                        name = "Rooftop", art = "TrafficRoofUnit", kind = CityBoxKind.Prop, center = new Vector3(at.x, height + h * 0.5f, at.y),
                        size = new Vector3(R(rBuild, 2f, 4f), h, R(rBuild, 2f, 4f)), yaw = Yaw(f), color = Metal, collider = false,
                    });
                }
            }

            // ---------- the city's edge ----------

            void Edge()
            {
                // the escape tunnels first: the wall leaves a gap for each
                var candidates = new List<(Vector2 at, Vector2 outward)>();
                foreach (var edge in L.edges)
                {
                    if (!edge.border || edge.removed) continue;
                    Vector2 m = (L.nodes[edge.a] + L.nodes[edge.b]) * 0.5f;
                    Vector2 o = Mathf.Abs(Mathf.Abs(m.y) - L.halfZ) < 0.5f ? new Vector2(0f, Mathf.Sign(m.y)) : new Vector2(Mathf.Sign(m.x), 0f);
                    candidates.Add((m, o));
                }
                var avoid = new List<Vector2> { L.station };
                if (L.hideout != null) avoid.Add(L.hideout.at);
                int want = Mathf.Clamp(d.escapeZones, 1, 4);
                var picked = FarthestPoints(candidates, c => c.at, avoid, want, rPoints, -1);
                foreach (var (at, o) in picked)
                {
                    L.escapes.Add(new CityZone { at = at + o * LaneOffset, radius = 9f, yaw = Yaw(-o) });
                    float wall = RoadHalf + Sidewalk + 1f;
                    L.boxes.Add(new CityBox
                    {
                        name = "TunnelPortal", art = "CityGenTunnelPortal", kind = CityBoxKind.Portal, center = V3(at + o * (wall + 2.5f), 5f),
                        size = new Vector3(18f, 10f, 6f), yaw = Yaw(-o), color = Concrete, collider = false,
                    });
                    L.boxes.Add(new CityBox
                    {
                        name = "TunnelPlug", kind = CityBoxKind.Portal, center = V3(at + o * (wall + 5f), 5f), size = new Vector3(18f, 10f, 1f),
                        yaw = Yaw(-o), color = Concrete, hidden = true,
                    });
                    // sides of the mouth, so nothing slips past the plug
                    foreach (int s in new[] { -1, 1 })
                        L.boxes.Add(new CityBox
                        {
                            name = "TunnelSide", kind = CityBoxKind.Portal, center = V3(at + o * (wall + 2.5f) + Right(o) * s * 9.5f, 5f),
                            size = new Vector3(1f, 10f, 6f), yaw = Yaw(-o), color = Concrete, hidden = true,
                        });
                }

                float wx = L.outerX + 0.5f, wz = L.outerZ + 0.5f;
                WallRun(new Vector2(-wx, -wz), new Vector2(wx, -wz), picked);
                WallRun(new Vector2(wx, -wz), new Vector2(wx, wz), picked);
                WallRun(new Vector2(wx, wz), new Vector2(-wx, wz), picked);
                WallRun(new Vector2(-wx, wz), new Vector2(-wx, -wz), picked);

                // skyline beyond the wall, no colliders
                for (int s = 0; s < 4; s++)
                {
                    Vector2 o = s switch { 0 => Vector2.down, 1 => Vector2.right, 2 => Vector2.up, _ => Vector2.left };
                    Vector2 along = Right(-o);
                    float reach = s % 2 == 0 ? wx : wz, depth = s % 2 == 0 ? wz : wx;
                    for (float x = -reach; x < reach; x += R(rProp, 18f, 30f))
                    {
                        float h = R(rProp, 18f, 60f);
                        Vector2 at = o * (depth + 14f) + along * x;
                        L.boxes.Add(new CityBox
                        {
                            name = "Skyline", art = h > 40f ? "TrafficTowerA" : "TrafficTowerB", kind = CityBoxKind.Skyline, center = V3(at, h * 0.5f),
                            size = new Vector3(R(rProp, 14f, 26f), h, 24f), yaw = Yaw(-o), color = Facades[rProp.Next(Facades.Length)] * 0.85f, collider = false,
                        });
                    }
                }
            }

            void WallRun(Vector2 from, Vector2 to, List<(Vector2 at, Vector2 outward)> gaps)
            {
                Vector2 dir = (to - from).normalized;
                float length = Vector2.Distance(from, to);
                var cuts = new List<(float a, float b)>();
                foreach (var (at, _) in gaps)
                {
                    Vector2 rel = at - from;
                    float along = Vector2.Dot(rel, dir);
                    if (Mathf.Abs(Vector2.Dot(rel, Perp(dir))) > RoadHalf + Sidewalk + 3f || along < 0f || along > length) continue;
                    cuts.Add((along - 9f, along + 9f));
                }
                cuts.Sort((x, y) => x.a.CompareTo(y.a));
                float start = 0f;
                foreach (var (a, b) in cuts)
                {
                    WallPiece(from + dir * start, from + dir * a);
                    start = b;
                }
                WallPiece(from + dir * start, to);
            }

            void WallPiece(Vector2 a, Vector2 b)
            {
                float length = Vector2.Distance(a, b);
                if (length < 0.5f) return;
                Vector2 m = (a + b) * 0.5f;
                L.boxes.Add(new CityBox
                {
                    name = "CityWall", art = "TrafficWall", kind = CityBoxKind.Wall, center = V3(m, 2f), size = new Vector3(1f, 4f, length + 1f),
                    yaw = Yaw(b - a), color = Concrete,
                });
            }

            // ---------- the modes' points ----------

            void Points()
            {
                Vector2 hideout = L.hideout?.at ?? L.station;
                foreach (var edge in L.edges)
                    if (!edge.removed) L.nav.Add((L.nodes[edge.a] + L.nodes[edge.b]) * 0.5f);
                for (int n = 0; n < L.nodes.Count; n++)
                    if (L.degree[n] > 0) L.nav.Add(L.nodes[n]);

                // put back at crossings, on a lane leaving it
                var crossings = new List<CityPose>();
                for (int n = 0; n < L.nodes.Count; n++)
                {
                    if (L.degree[n] < 3 || L.outLanes[n].Count == 0) continue;
                    var lane = L.lanes[L.outLanes[n][rPoints.Next(L.outLanes[n].Count)]];
                    crossings.Add(new CityPose(lane.start, lane.dir));
                }
                L.respawns.AddRange(FarthestPoints(crossings, p => new Vector2(p.position.x, p.position.z), new List<Vector2>(), Mathf.Clamp(d.respawnPoints, 1, 64), rPoints, -1));

                var middles = new List<CityPose>();
                foreach (var lane in L.lanes) middles.Add(new CityPose(lane.start + lane.dir * lane.length * 0.5f, lane.dir));

                // loot on open ground and on streets, away from both bases and the exits
                var lootSpots = new List<Vector2>(openSpots);
                foreach (var m in middles) lootSpots.Add(new Vector2(m.position.x, m.position.z));
                lootSpots.RemoveAll(p => Vector2.Distance(p, L.station) < 50f || Vector2.Distance(p, hideout) < 50f
                                         || L.escapes.Exists(e => Vector2.Distance(p, e.at) < 30f));
                var lootAvoid = new List<Vector2> { L.station, hideout };
                L.loot.AddRange(FarthestPoints(lootSpots, p => p, lootAvoid, Mathf.Clamp(d.lootPoints, 1, 32), rPoints, rPoints.Next(Mathf.Max(1, lootSpots.Count))));

                // hiders start far from the police and from each other (as TrafficCity.HiderStarts)
                L.hiderSpawns.AddRange(FarthestPoints(middles, p => new Vector2(p.position.x, p.position.z), new List<Vector2> { L.station },
                    Mathf.Clamp(d.hiderSpawns, 1, 64), rPoints, -1));
            }

            void Validate()
            {
                if (L.nodes.Count > 640) L.warnings.Add($"{L.nodes.Count} crossings: Trafikte Saklambaç holds at most 640.");
                if (L.copSpawns.Count < 2) L.warnings.Add("The police station has room for fewer than two cars.");
                if (L.robberSpawns.Count < 2) L.warnings.Add("The hideout has room for fewer than two cars.");
                if (L.loot.Count < d.lootPoints) L.warnings.Add($"Only {L.loot.Count} of {d.lootPoints} loot points found room.");
                if (L.hideout == null) L.warnings.Add("No hideout.");
                if (L.respawns.Count < 4) L.warnings.Add("Fewer than four put-back points (crossings of three streets).");
            }

            // ---------- helpers ----------

            void Surface(Vector2[] poly, float y, Color color) => L.surfaces.Add(new CitySurface { poly = poly, y = y, color = color });

            Vector2[] InsetBlock(CityBlock block, float by)
            {
                var amounts = new float[4];
                for (int k = 0; k < 4; k++) amounts[k] = block.street[k] ? by : 0f;
                return Inset(block.corners, amounts);
            }

            static Vector3 V3(Vector2 p, float y) => new(p.x, y, p.y);
        }

        // ---------- geometry (x, z as a Vector2) ----------

        /// <summary>Left of a direction: inside a counter-clockwise polygon.</summary>
        public static Vector2 Perp(Vector2 v) => new(-v.y, v.x);

        /// <summary>Right of a facing, as a car or building sees it.</summary>
        public static Vector2 Right(Vector2 f) => new(f.y, -f.x);

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        public static float Yaw(Vector2 forward) => Mathf.Atan2(forward.x, forward.y) * Mathf.Rad2Deg;

        /// <summary>Out of the polygon through side k (corner k to k+1).</summary>
        public static Vector2 Outward(Vector2[] corners, int side) => -Perp((corners[(side + 1) % 4] - corners[side]).normalized);

        /// <summary>Each side moved in by its own amount; corners where the moved sides meet.</summary>
        public static Vector2[] Inset(Vector2[] c, float[] by)
        {
            int n = c.Length;
            var result = new Vector2[n];
            for (int k = 0; k < n; k++)
            {
                int prev = (k + n - 1) % n, next = (k + 1) % n;
                Vector2 ePrev = c[k] - c[prev], eNext = c[next] - c[k];
                Vector2 p = c[prev] + Perp(ePrev.normalized) * by[prev];
                Vector2 q = c[k] + Perp(eNext.normalized) * by[k];
                float denominator = Cross(ePrev, eNext);
                result[k] = Mathf.Abs(denominator) < 1e-6f
                    ? c[k] + Perp(eNext.normalized) * by[k]
                    : p + ePrev * (Cross(q - p, eNext) / denominator);
            }
            return result;
        }

        public static Vector2 Bilinear(Vector2[] q, float u, float v) => Vector2.Lerp(Vector2.Lerp(q[0], q[1], u), Vector2.Lerp(q[3], q[2], u), v);

        public static Vector2[] Sub(Vector2[] q, float u0, float u1, float v0, float v1) => new[]
        {
            Bilinear(q, u0, v0), Bilinear(q, u1, v0), Bilinear(q, u1, v1), Bilinear(q, u0, v1),
        };

        public static Vector2 Centroid(Vector2[] q)
        {
            Vector2 sum = Vector2.zero;
            foreach (var p in q) sum += p;
            return sum / q.Length;
        }

        public static float Area(Vector2[] q)
        {
            float a = 0f;
            for (int k = 0; k < q.Length; k++) a += Cross(q[k], q[(k + 1) % q.Length]);
            return Mathf.Abs(a) * 0.5f;
        }

        static bool Inside(Vector2[] q, Vector2 p)
        {
            for (int k = 0; k < q.Length; k++)
                if (Cross(q[(k + 1) % q.Length] - q[k], p - q[k]) < -1e-4f) return false;
            return true;
        }

        /// <summary>A point <paramref name="x"/> right and <paramref name="z"/> forward of <paramref name="c"/>, facing <paramref name="f"/>.</summary>
        public static Vector2 Frame(Vector2 c, Vector2 f, float x, float z) => c + Right(f) * x + f * z;

        /// <summary>The biggest rectangle facing <paramref name="f"/> found inside a convex quad: its middle, width across and depth along f.</summary>
        public static void FitRect(Vector2[] q, Vector2 f, out Vector2 center, out float width, out float depth)
        {
            Vector2 r = Right(f), c = Centroid(q);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var p in q)
            {
                float x = Vector2.Dot(p - c, r), z = Vector2.Dot(p - c, f);
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minZ = Mathf.Min(minZ, z); maxZ = Mathf.Max(maxZ, z);
            }
            center = c + r * ((minX + maxX) * 0.5f) + f * ((minZ + maxZ) * 0.5f);
            float hx = (maxX - minX) * 0.5f, hz = (maxZ - minZ) * 0.5f;
            Vector2 mid = center;
            bool Fits(float sx, float sz) =>
                Inside(q, mid + r * sx + f * sz) && Inside(q, mid - r * sx + f * sz) && Inside(q, mid + r * sx - f * sz) && Inside(q, mid - r * sx - f * sz);
            // the same share of both first, then each side as far as it goes
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 14; i++)
            {
                float m = (lo + hi) * 0.5f;
                if (Fits(hx * m, hz * m)) lo = m; else hi = m;
            }
            float sxBest = hx * lo, szBest = hz * lo;
            lo = sxBest; hi = hx;
            for (int i = 0; i < 12; i++)
            {
                float m = (lo + hi) * 0.5f;
                if (Fits(m, szBest)) lo = m; else hi = m;
            }
            sxBest = lo;
            lo = szBest; hi = hz;
            for (int i = 0; i < 12; i++)
            {
                float m = (lo + hi) * 0.5f;
                if (Fits(sxBest, m)) lo = m; else hi = m;
            }
            szBest = lo;
            width = sxBest * 2f;
            depth = szBest * 2f;
        }

        public static Vector2[] Quad(Vector2 center, Vector2 along, float length, float across)
        {
            Vector2 a = along.normalized * (length * 0.5f), r = Right(along.normalized) * (across * 0.5f);
            return new[] { center - a + r, center + a + r, center + a - r, center - a - r };
        }

        static Vector2[] RectIn(Vector2 c, Vector2 f, float x, float z, float width, float depth) => Quad(Frame(c, f, x, z), f, depth, width);

        static Vector2[] Rect(Vector2 c, float hx, float hz) => RectMinMax(c.x - hx, c.y - hz, c.x + hx, c.y + hz);

        static Vector2[] RectMinMax(float x0, float z0, float x1, float z1) => new[]
        {
            new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1),
        };

        static void Shuffle<T>(List<T> list, System.Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>Picks <paramref name="count"/> candidates, each the farthest from those already taken and from <paramref name="avoid"/>; <paramref name="first"/> starts with that candidate (-1: farthest from avoid).</summary>
        static List<T> FarthestPoints<T>(List<T> candidates, System.Func<T, Vector2> at, List<Vector2> avoid, int count, System.Random random, int first)
        {
            var pool = new List<T>(candidates);
            var taken = new List<Vector2>(avoid);
            var result = new List<T>();
            if (first >= 0 && first < pool.Count)
            {
                result.Add(pool[first]);
                taken.Add(at(pool[first]));
                pool.RemoveAt(first);
            }
            while (result.Count < count && pool.Count > 0)
            {
                int best = 0;
                float bestDistance = -1f;
                for (int i = 0; i < pool.Count; i++)
                {
                    float d = taken.Count == 0 ? (float)random.NextDouble() : float.MaxValue;
                    foreach (var p in taken) d = Mathf.Min(d, Vector2.Distance(p, at(pool[i])));
                    if (d > bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                result.Add(pool[best]);
                taken.Add(at(pool[best]));
                pool.RemoveAt(best);
            }
            return result;
        }
    }
}
