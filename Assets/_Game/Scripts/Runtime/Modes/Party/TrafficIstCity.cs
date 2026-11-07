using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>
    /// A set of triangles gathered by colour into one mesh each, laid on sloping ground (what <see cref="FlatMarks"/> is
    /// on level ground): each triangle keeps its own normal.
    /// </summary>
    sealed class TrafficIstMesh
    {
        sealed class Part
        {
            public readonly List<Vector3> vertices = new(), normals = new();
            public readonly List<int> triangles = new();
        }

        readonly Dictionary<Color32, Part> parts = new();

        void Emit(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            Color32 key = color;
            if (!parts.TryGetValue(key, out var part)) parts[key] = part = new Part();
            int first = part.vertices.Count;
            part.vertices.Add(a);
            part.vertices.Add(b);
            part.vertices.Add(c);
            part.normals.Add(normal);
            part.normals.Add(normal);
            part.normals.Add(normal);
            part.triangles.Add(first);
            part.triangles.Add(first + 1);
            part.triangles.Add(first + 2);
        }

        /// <summary>A triangle seen from the side <paramref name="toward"/> points to.</summary>
        public void Tri(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 toward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            if (Vector3.Dot(n, toward) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            Emit(color, a, b, c, n.normalized);
        }

        public void Quad(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward)
        {
            Tri(color, a, b, c, toward);
            Tri(color, a, c, d, toward);
        }

        /// <summary>A level-footed box's sides and top (no bottom).</summary>
        public void Block(Color color, Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth, float y0, float y1)
        {
            Vector3 P(float sx, float sz, float y)
            {
                Vector3 p = middle + right * (sx * halfWidth) + forward * (sz * halfDepth);
                p.y = y;
                return p;
            }
            Quad(color, P(-1, 1, y0), P(1, 1, y0), P(1, 1, y1), P(-1, 1, y1), forward);
            Quad(color, P(-1, -1, y0), P(1, -1, y0), P(1, -1, y1), P(-1, -1, y1), -forward);
            Quad(color, P(1, -1, y0), P(1, 1, y0), P(1, 1, y1), P(1, -1, y1), right);
            Quad(color, P(-1, -1, y0), P(-1, 1, y0), P(-1, 1, y1), P(-1, -1, y1), -right);
            Quad(color, P(-1, -1, y1), P(1, -1, y1), P(1, 1, y1), P(-1, 1, y1), Vector3.up);
        }

        /// <summary>A thin square bar from a to b, all four sides.</summary>
        public void Bar(Color color, Vector3 a, Vector3 b, float width)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, along);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
            side = side.normalized * (width * 0.5f);
            Vector3 up = Vector3.Cross(along, side).normalized * (width * 0.5f);
            Quad(color, a + side + up, b + side + up, b + side - up, a + side - up, side);
            Quad(color, a - side + up, b - side + up, b - side - up, a - side - up, -side);
            Quad(color, a + side + up, b + side + up, b - side + up, a - side + up, up);
            Quad(color, a + side - up, b + side - up, b - side - up, a - side - up, -up);
        }

        /// <summary>The meshes under <paramref name="parent"/>; all of them are added to <paramref name="made"/> (to be destroyed with the map).</summary>
        public void Build(Transform parent, string name, bool collider, bool shadows, List<Mesh> made)
        {
            foreach (var pair in parts)
            {
                var part = pair.Value;
                var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(part.vertices);
                mesh.SetNormals(part.normals);
                mesh.SetTriangles(part.triangles, 0);
                mesh.RecalculateBounds();
                made.Add(mesh);
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = ArenaKit.Lit(pair.Key);
                renderer.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
        }
    }

    /// <summary>
    /// The traffic hunt's <b>İstanbul Mahallesi</b>, late afternoon: wooden bay-window houses packed along an organic old
    /// town on a hill (<see cref="TrafficIstLayout"/>), a tram avenue up the middle, a promenade on the sea road with simit
    /// carts, a mosque on the hill top, minarets on every skyline, the old land walls round it all.
    /// <para>
    /// A preset of <see cref="TrafficCity"/>: it replaces the city's grid (<see cref="TrafficCity.Nodes"/>,
    /// <see cref="TrafficCity.Lanes"/>, <see cref="TrafficCity.Out"/>) with this plan's graph, lanes and starts, so the
    /// street traffic and the bots run on it as they do on the grid. The twist is the tram: never catchable, never a wrong
    /// car, it runs through everything, and a car keeping close to it is hard to single out.
    /// </para>
    /// The edge is the wall: the land walls or the sea rail, an invisible shell over them and a ceiling; the mode's own
    /// check under it all (y &lt; centre - 10) stays.
    /// </summary>
    public sealed class TrafficIstCity
    {
        static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        static readonly Color AvenueAsphalt = Hex(0x2B2B30), StreetAsphalt = Hex(0x3B3B40), SeaAsphalt = Hex(0x33333B);
        static readonly Color Median = Hex(0x585C54), RailMetal = Hex(0x4A4E54), WireMetal = Hex(0x2A2A2E), PoleMetal = Hex(0x3A3C41);
        static readonly Color Kerb = Hex(0xB9B8B0), White = Hex(0xEDEDEB), Yellow = Hex(0xE0B030);
        static readonly Color Paving = Hex(0x8A8270), SquarePaving = Hex(0xB5AD98), PromenadeStone = Hex(0xBDB5A2), Court = Hex(0xD8D1BE), YardPaving = Hex(0x8C8578);
        static readonly Color Garden = Hex(0x4C7A38), Plinth = Hex(0xA89F8C), Quay = Hex(0x7C7F76), FarLand = Hex(0x35402F);
        static readonly Color Sea = new(0.27f, 0.42f, 0.5f);
        static readonly Color Trunk = new(0.3f, 0.22f, 0.15f), Crown = new(0.2f, 0.36f, 0.16f), Metal = new(0.32f, 0.33f, 0.35f);
        static readonly Color StationBlue = new(0.24f, 0.33f, 0.52f), WallColor = new(0.55f, 0.52f, 0.47f);

        static readonly (string key, float width, float height, Color plain)[] Houses =
        {
            ("TrafficIstHouse", 12f, 13.5f, new Color(0.62f, 0.48f, 0.3f)),
            ("TrafficIstHouseB", 9f, 16f, new Color(0.92f, 0.87f, 0.75f)),
            ("TrafficIstHouseC", 12f, 11f, new Color(0.62f, 0.25f, 0.18f)),
            ("TrafficIstHouseD", 10f, 14f, new Color(0.37f, 0.48f, 0.42f)),
        };
        const float HouseDepth = 11f;

        readonly TrafficCity city;
        readonly Vector3 center;
        readonly System.Random random;
        readonly CarModelLibrary library;

        Transform root;
        readonly List<Mesh> meshes = new();
        readonly List<Material> paints = new();
        readonly TrafficIstMesh ground = new(), marks = new(), solids = new(), far = new();
        readonly List<(Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth)> taken = new();
        TrafficIstMotion motion;

        /// <summary>Takes the city over: its graph is this plan's from here on (call before the city is built).</summary>
        public TrafficIstCity(TrafficCity city, Vector3 center, int seed, CarModelLibrary library)
        {
            this.city = city;
            this.center = center;
            this.library = library;
            random = new System.Random(seed);
            TrafficIstLayout.Prepare();
            city.Nodes.Clear();
            city.Lanes.Clear();
            foreach (var list in city.Out) list.Clear();
            for (int n = 0; n < TrafficIstLayout.NodeCount; n++)
            {
                Vector3 p = TrafficIstLayout.Node(n);
                p.y = TrafficIstLayout.RoadY(p.x, p.z);
                city.Nodes.Add(center + p);
            }
            foreach (var line in TrafficIstLayout.Lanes())
            {
                Vector3 start = center + line.start, end = center + line.end;
                Vector3 dir = (end - start).normalized;
                var lane = new TrafficCity.Lane
                {
                    index = city.Lanes.Count, from = line.from, to = line.to, start = start, end = end, dir = dir,
                    right = new Vector3(dir.z, 0f, -dir.x).normalized, length = Vector3.Distance(start, end),
                };
                city.Lanes.Add(lane);
                city.Out[lane.from].Add(lane.index);
            }
        }

        /// <summary>A street car's height here (world x, z).</summary>
        public float CarY(float x, float z) => center.y + TrafficIstLayout.CarY(x - center.x, z - center.z);

        /// <summary>Host: the trams, for the street cars to keep clear of.</summary>
        public void AddObstacles(List<Vector3> obstacles, List<bool> isPlayer)
        {
            if (motion) motion.AddObstacles(obstacles, isPlayer);
        }

        public void Destroy()
        {
            foreach (var mesh in meshes) if (mesh) Object.Destroy(mesh);
            meshes.Clear();
            foreach (var paint in paints) if (paint) Object.Destroy(paint);
            paints.Clear();
            taken.Clear();
        }

        // ================= Building it =================

        /// <summary>Builds everything under <paramref name="parent"/>; returns where the police station stands.</summary>
        public Vector3 Build(Transform parent, List<Transform> navPoints)
        {
            root = parent;
            var air = new GameObject("IstanbulAir");
            air.transform.SetParent(root, false);
            air.transform.position = center;
            // Late afternoon: a low golden sun out over the sea to the south-west, warm haze down the strait.
            air.AddComponent<Fx.DriftAtmosphere>().Within(1100f).ClearToSky()
                .Configure(new Vector3(22f, 58f, 0f), new Color(1f, 0.72f, 0.46f), 1.3f, new Color(0.93f, 0.72f, 0.58f), 0.0013f,
                    new Color(0.95f, 0.7f, 0.52f), new Color(0.7f, 0.62f, 0.66f), new Color(0.95f, 0.74f, 0.58f), new Color(0.42f, 0.36f, 0.32f), 1f);

            GroundTiles();
            Streets();
            Crossings();
            Markings();

            // The cells with one big thing first: the houses keep clear of them.
            Vector3 station = center;
            for (int j = 0; j < TrafficIstLayout.Lines - 1; j++)
                for (int i = 0; i < TrafficIstLayout.Lines - 1; i++)
                {
                    switch (TrafficIstLayout.CellKind(i, j))
                    {
                        case 'S': station = PoliceStation(i, j); break;
                        case 'C': Mosque(i, j); break;
                        case 'M': Square(i, j); break;
                        case 'P': break;
                    }
                }
            Tramway();
            Promenade();
            for (int j = 0; j < TrafficIstLayout.Lines - 1; j++)
                for (int i = 0; i < TrafficIstLayout.Lines - 1; i++)
                {
                    char kind = TrafficIstLayout.CellKind(i, j);
                    if (kind == 'B' || kind == 'R') HouseCell(i, j, kind == 'B');
                }
            AvenueCarts();
            CornerPosts();
            Edge();
            Trams();

            ground.Build(root, "IstanbulGround", true, false, meshes);
            marks.Build(root, "IstanbulMarks", false, false, meshes);
            solids.Build(root, "IstanbulSolids", false, true, meshes);
            far.Build(root, "IstanbulFar", false, false, meshes);

            NavPoints(navPoints);
            HiderStarts(station);
            return station;
        }

        Vector3 OnGround(Vector3 local, float lift = 0f)
        {
            local.y = TrafficIstLayout.GroundY(local.x, local.z) + lift;
            return center + local;
        }

        // A level-footed four corners on the ground, lifted (a mark on the road, a bed of grass).
        void Patch(TrafficIstMesh mesh, Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float lift) =>
            mesh.Quad(color, OnGround(a, lift), OnGround(b, lift), OnGround(c, lift), OnGround(d, lift), Vector3.up);

        // ================= The ground and the streets =================

        void GroundTiles()
        {
            for (int j = 0; j < TrafficIstLayout.Lines - 1; j++)
                for (int i = 0; i < TrafficIstLayout.Lines - 1; i++)
                {
                    char kind = TrafficIstLayout.CellKind(i, j);
                    Color color = kind switch { 'P' => PromenadeStone, 'M' => SquarePaving, 'C' => Court, 'S' => YardPaving, _ => Paving };
                    int tiles = kind == 'P' || kind == 'R' ? 6 : 10;
                    for (int b = 0; b < tiles; b++)
                        for (int a = 0; a < tiles; a++)
                        {
                            float u0 = (float)a / tiles, u1 = (float)(a + 1) / tiles, v0 = (float)b / tiles, v1 = (float)(b + 1) / tiles;
                            ground.Quad(color, center + TrafficIstLayout.CellPoint(i, j, u0, v0), center + TrafficIstLayout.CellPoint(i, j, u1, v0),
                                center + TrafficIstLayout.CellPoint(i, j, u1, v1), center + TrafficIstLayout.CellPoint(i, j, u0, v1), Vector3.up);
                        }
                }
        }

        static Color StreetColor(TrafficIstLayout.Street s)
        {
            if (s.avenue) return AvenueAsphalt;
            TrafficIstLayout.NodeOf(s.a, out _, out int ja);
            TrafficIstLayout.NodeOf(s.b, out _, out int jb);
            return ja == 1 && jb == 1 ? SeaAsphalt : StreetAsphalt;
        }

        // A strip along a street between two distances and two sideways offsets, in tiles short enough to follow the ground.
        void Strip(TrafficIstMesh mesh, Color color, TrafficIstLayout.Street s, float s0, float s1, float lat0, float lat1, float lift, float tile = 6f)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((s1 - s0) / tile));
            for (int k = 0; k < n; k++)
            {
                float a = Mathf.Lerp(s0, s1, (float)k / n), b = Mathf.Lerp(s0, s1, (float)(k + 1) / n);
                Patch(mesh, color, s.At(a, lat0), s.At(b, lat0), s.At(b, lat1), s.At(a, lat1), lift);
            }
        }

        void Streets()
        {
            foreach (var s in TrafficIstLayout.Streets)
            {
                float s0 = s.capA, s1 = s.length - s.capB;
                Color color = StreetColor(s);
                if (s.avenue)
                {
                    float m = TrafficIstLayout.MedianHalf;
                    Strip(ground, color, s, s0, s1, -s.half, -m, TrafficIstLayout.RoadLift);
                    Strip(ground, Median, s, s0, s1, -m, m, TrafficIstLayout.RoadLift);
                    Strip(ground, color, s, s0, s1, m, s.half, TrafficIstLayout.RoadLift);
                    Strip(marks, Kerb, s, s0, s1, -m, -m + 0.28f, TrafficIstLayout.MarkLift);
                    Strip(marks, Kerb, s, s0, s1, m - 0.28f, m, TrafficIstLayout.MarkLift);
                }
                else
                {
                    Strip(ground, color, s, s0, s1, -s.half, 0f, TrafficIstLayout.RoadLift);
                    Strip(ground, color, s, s0, s1, 0f, s.half, TrafficIstLayout.RoadLift);
                }
                // The kerbs, on the ground beside the road.
                Strip(marks, Kerb, s, s0, s1, -s.half - 0.4f, -s.half, TrafficIstLayout.MarkLift);
                Strip(marks, Kerb, s, s0, s1, s.half, s.half + 0.4f, TrafficIstLayout.MarkLift);
            }
        }

        void Crossings()
        {
            for (int node = 0; node < TrafficIstLayout.NodeCount; node++)
            {
                var around = TrafficIstLayout.AtNode[node];
                Vector3 middle = TrafficIstLayout.Node(node);
                var rim = new List<Vector3>();
                Color color = StreetAsphalt;
                for (int k = 0; k < around.Count; k++)
                {
                    var s = TrafficIstLayout.Streets[around[k]];
                    var t = TrafficIstLayout.Streets[around[(k + 1) % around.Count]];
                    if (s.avenue) color = AvenueAsphalt;
                    else if (color != AvenueAsphalt && StreetColor(s) == SeaAsphalt) color = SeaAsphalt;
                    Vector3 d = TrafficIstLayout.Away(s, node), e = TrafficIstLayout.Away(t, node);
                    // Round the crossing anticlockwise: left of "away" is further round.
                    Vector3 p = new(-d.z, 0f, d.x), q = new(-e.z, 0f, e.x);
                    float cap = node == s.a ? s.capA : s.capB;
                    rim.Add(middle + d * cap - p * s.half);
                    rim.Add(middle + d * cap + p * s.half);
                    // The outside of a bend: on to where the two kerbs would meet.
                    float turn = Mathf.Repeat(Mathf.Atan2(e.z, e.x) - Mathf.Atan2(d.z, d.x), Mathf.PI * 2f) * Mathf.Rad2Deg;
                    if (turn >= 210f && around.Count > 1)
                    {
                        Vector3 a = middle + p * s.half, b = middle - q * t.half;
                        float det = d.x * e.z - d.z * e.x;
                        if (Mathf.Abs(det) > 0.05f)
                        {
                            float along = ((b.x - a.x) * e.z - (b.z - a.z) * e.x) / det;
                            rim.Add(a + d * along);
                        }
                    }
                }
                // Long rim edges in two, so the paving follows the ground.
                var fine = new List<Vector3>();
                for (int k = 0; k < rim.Count; k++)
                {
                    Vector3 a = rim[k], b = rim[(k + 1) % rim.Count];
                    fine.Add(a);
                    int parts = Mathf.CeilToInt(Vector3.Distance(a, b) / 8f);
                    for (int n = 1; n < parts; n++) fine.Add(Vector3.Lerp(a, b, (float)n / parts));
                }
                Vector3 mid = OnGround(middle, TrafficIstLayout.RoadLift);
                for (int k = 0; k < fine.Count; k++)
                {
                    Vector3 a = fine[k], b = fine[(k + 1) % fine.Count];
                    Vector3 ma = Vector3.Lerp(middle, a, 0.5f), mb = Vector3.Lerp(middle, b, 0.5f);
                    ground.Tri(color, mid, OnGround(ma, TrafficIstLayout.RoadLift), OnGround(mb, TrafficIstLayout.RoadLift), Vector3.up);
                    ground.Quad(color, OnGround(ma, TrafficIstLayout.RoadLift), OnGround(a, TrafficIstLayout.RoadLift),
                        OnGround(b, TrafficIstLayout.RoadLift), OnGround(mb, TrafficIstLayout.RoadLift), Vector3.up);
                }
            }
        }

        void Markings()
        {
            foreach (var s in TrafficIstLayout.Streets)
            {
                float s0 = s.capA, s1 = s.length - s.capB;
                float lift = TrafficIstLayout.MarkLift;
                if (!s.avenue)
                {
                    for (float a = s0 + 3f; a + 3f < s1 - 2f; a += 6f)
                        Patch(marks, Yellow, s.At(a, -0.09f), s.At(a + 3f, -0.09f), s.At(a + 3f, 0.09f), s.At(a, 0.09f), lift);
                }
                float inner = s.avenue ? TrafficIstLayout.MedianHalf : 0f;
                // Each way: a stop line across its lane, a zebra over the street just past it (at real crossings).
                for (int end = 0; end < 2; end++)
                {
                    int node = end == 0 ? s.b : s.a;
                    float stop = end == 0 ? s.length - s.StopB : s.StopA;
                    float sign = end == 0 ? 1f : -1f; // towards the crossing along the street
                    float side = end == 0 ? -1f : 1f; // the lane's side
                    float w = s.half - inner;
                    Patch(marks, White, s.At(stop - 0.22f, side * (inner + 0.2f)), s.At(stop + 0.22f, side * (inner + 0.2f)),
                        s.At(stop + 0.22f, side * (inner + 0.2f + w - 0.4f)), s.At(stop - 0.22f, side * (inner + 0.2f + w - 0.4f)), lift);
                    if (TrafficIstLayout.AtNode[node].Count < 3) continue;
                    float z = stop + sign * 2.4f;
                    for (float x = -s.half + 0.9f; x < s.half - 0.5f; x += 1.3f)
                    {
                        if (s.avenue && Mathf.Abs(x) < TrafficIstLayout.MedianHalf + 0.5f) continue;
                        Patch(marks, White, s.At(z - 1.6f, x - 0.3f), s.At(z + 1.6f, x - 0.3f), s.At(z + 1.6f, x + 0.3f), s.At(z - 1.6f, x + 0.3f), lift);
                    }
                }
            }
        }

        // ================= Buildings =================

        static bool Overlap((Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth) a,
            (Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth) b)
        {
            Vector3 d = b.middle - a.middle;
            d.y = 0f;
            foreach (Vector3 axis in new[] { a.right, a.forward, b.right, b.forward })
            {
                float reachA = Mathf.Abs(Vector3.Dot(a.right, axis)) * a.halfWidth + Mathf.Abs(Vector3.Dot(a.forward, axis)) * a.halfDepth;
                float reachB = Mathf.Abs(Vector3.Dot(b.right, axis)) * b.halfWidth + Mathf.Abs(Vector3.Dot(b.forward, axis)) * b.halfDepth;
                if (Mathf.Abs(Vector3.Dot(d, axis)) > reachA + reachB) return false;
            }
            return true;
        }

        bool Free(Vector3 middle, Vector3 right, Vector3 forward, float halfWidth, float halfDepth)
        {
            var box = (middle, right, forward, halfWidth, halfDepth);
            foreach (var other in taken)
                if (Overlap(box, other)) return false;
            return true;
        }

        // A building: its model on a stone plinth that takes up the slope (the street front stays level, the low side
        // shows a basement). The one collider covers both. Local offsets, front to forward.
        GameObject Building(string key, Color plain, Vector3 middle, Vector3 forward, float width, float depth, float height, bool plinth = true)
        {
            Vector3 right = new(forward.z, 0f, -forward.x);
            float lo = float.MaxValue, hi = float.MinValue;
            for (int a = -1; a <= 1; a++)
                for (int b = -1; b <= 1; b++)
                {
                    Vector3 p = middle + right * (a * width * 0.5f) + forward * (b * depth * 0.5f);
                    float y = TrafficIstLayout.GroundY(p.x, p.z);
                    lo = Mathf.Min(lo, y);
                    hi = Mathf.Max(hi, y);
                }
            float foot = hi + 0.06f, floor = lo - 0.5f;
            Vector3 at = middle;
            at.y = foot + height * 0.5f;
            var go = ArenaKit.Box(root, key, center + at, new Vector3(width, height, depth), plain, Quaternion.LookRotation(forward), art: key);
            float under = foot - floor;
            var box = go.GetComponent<BoxCollider>();
            if (box)
            {
                box.size = new Vector3(1f, (height + under) / height, 1f);
                box.center = new Vector3(0f, -under * 0.5f / height, 0f);
            }
            if (plinth)
                solids.Block(Plinth, center + middle, right, forward, width * 0.5f + 0.12f, depth * 0.5f + 0.12f, center.y + floor, center.y + foot + 0.03f);
            taken.Add((middle, right, forward, width * 0.5f + 0.15f, depth * 0.5f + 0.15f));
            return go;
        }

        // Houses shoulder to shoulder along every street of the cell, fronts to the street; now and then a gap wide enough
        // for a car, through to the yard behind them with its garden and trees.
        void HouseCell(int i, int j, bool garden)
        {
            Vector3[] inner = TrafficIstLayout.CellInner(i, j, TrafficIstLayout.Sidewalk, 2f);
            for (int side = 0; side < 4; side++)
            {
                if (TrafficIstLayout.SideStreet(i, j, side) == null) continue;
                Vector3 p = inner[side], q = inner[(side + 1) % 4];
                Vector3 run = q - p;
                float length = run.magnitude;
                if (length < 8f) continue;
                run /= length;
                Vector3 inward = new(-run.z, 0f, run.x);
                Vector3 facing = -inward;
                Vector3 right = new(facing.z, 0f, facing.x * -1f);
                float at = (float)random.NextDouble();
                int sinceGap = 0;
                while (at < length - 8.5f)
                {
                    var house = Houses[random.Next(Houses.Length)];
                    Vector3 middle = p + run * (at + house.width * 0.5f) + inward * (HouseDepth * 0.5f + 0.15f);
                    middle.y = 0f;
                    if (at + house.width > length || !Fits(middle, right, facing, house.width * 0.5f + 0.15f))
                    {
                        at += 1.5f;
                        continue;
                    }
                    Building(house.key, house.plain, middle, facing, house.width, HouseDepth, house.height);
                    at += house.width + 0.5f;
                    sinceGap++;
                    // Way in to the yard (and fewer houses to draw): a car's width and a bit.
                    if (random.NextDouble() < 0.2 + 0.3 * sinceGap)
                    {
                        at += 7f;
                        sinceGap = 0;
                    }
                }
            }
            if (!garden) return;

            // The yard: a bed of grass, a few trees.
            Vector3[] bed = TrafficIstLayout.CellInner(i, j, TrafficIstLayout.Sidewalk + HouseDepth + 1.5f, 3f);
            if (!Convex(bed)) return;
            Bed(bed);
            for (int k = 0; k < 4; k++)
            {
                float u = 0.15f + 0.7f * (float)random.NextDouble(), v = 0.15f + 0.7f * (float)random.NextDouble();
                Vector3 a = Vector3.Lerp(bed[0], bed[1], u), b = Vector3.Lerp(bed[3], bed[2], u);
                Vector3 foot = Vector3.Lerp(a, b, v);
                if (Free(foot, Vector3.right, Vector3.forward, 1.2f, 1.2f)) Tree(foot);
            }
        }

        bool Fits(Vector3 middle, Vector3 right, Vector3 facing, float halfWidth)
        {
            float halfDepth = HouseDepth * 0.5f + 0.15f;
            return TrafficIstLayout.RectClear(middle, right, facing, halfWidth, halfDepth, TrafficIstLayout.Sidewalk - 0.1f)
                && Free(middle, right, facing, halfWidth, halfDepth);
        }

        static bool Convex(Vector3[] q)
        {
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = q[(k + 1) % 4] - q[k], b = q[(k + 2) % 4] - q[(k + 1) % 4];
                if (a.x * b.z - a.z * b.x < 1f) return false;
            }
            return true;
        }

        void Bed(Vector3[] q)
        {
            const int n = 4;
            Vector3 P(int a, int b) => Vector3.Lerp(Vector3.Lerp(q[0], q[1], (float)a / n), Vector3.Lerp(q[3], q[2], (float)a / n), (float)b / n);
            for (int b = 0; b < n; b++)
                for (int a = 0; a < n; a++)
                    Patch(marks, Garden, P(a, b), P(a + 1, b), P(a + 1, b + 1), P(a, b + 1), 0.05f);
        }

        void Tree(Vector3 foot)
        {
            float height = 6f + 3f * (float)random.NextDouble();
            Vector3 world = OnGround(foot);
            var trunk = ArenaKit.Box(root, "Tree", world + Vector3.up * height * 0.5f, new Vector3(0.6f, height, 0.6f), Trunk, Quaternion.Euler(0f, 360f * (float)random.NextDouble(), 0f));
            if (ArenaKit.Dress(trunk, "TrafficTree")) FitArt(trunk, new Vector3(5f, height, 5f));
            else ArenaKit.Box(root, "Crown", world + Vector3.up * (height - 1.5f), new Vector3(4f, 3.5f, 4f), Crown, collider: false);
            taken.Add((foot, Vector3.right, Vector3.forward, 1.2f, 1.2f));
        }

        // A thin collider whose model is wider than it: the model's box is set to its own size (as the grid city does).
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

        static Vector3 CellMiddle(int i, int j)
        {
            Vector3 m = TrafficIstLayout.CellPoint(i, j, 0.5f, 0.5f);
            m.y = 0f;
            return m;
        }

        // The police station on its terrace: the building at the back, a yard in front open to the street to the south
        // where the police wait (as in the grid city).
        Vector3 PoliceStation(int i, int j)
        {
            var street = TrafficIstLayout.SideStreet(i, j, 0);
            Vector3 front = street != null ? -street.left : Vector3.back;
            Vector3 right = new(front.z, 0f, -front.x);
            Vector3 middle = CellMiddle(i, j);
            Building("TrafficPoliceStation", StationBlue, middle - front * 13.5f, front, 44f, 18f, 12f);
            foreach (float sx in new[] { -1f, 1f })
            {
                for (float length = 34f; length >= 16f; length -= 6f)
                {
                    Vector3 wall = middle + right * (sx * 23f) + front * (17f - length * 0.5f + 6f);
                    if (!TrafficIstLayout.RectClear(wall, right, front, 0.4f, length * 0.5f, 0.3f)) continue;
                    wall.y = 0f;
                    ArenaKit.Box(root, "StationWall", OnGround(wall, 0.7f), new Vector3(0.6f, 3f, length), WallColor, Quaternion.LookRotation(front), art: "TrafficWall");
                    taken.Add((wall, right, front, 0.5f, length * 0.5f));
                    break;
                }
            }
            for (int k = 0; k < 6; k++)
            {
                Vector3 at = middle + right * (-12.5f + k * 5f) + front * 2f;
                at.y = 0f;
                Vector3 line = at + right * 2.5f;
                Patch(marks, White, line - right * 0.08f - front * 3f, line + right * 0.08f - front * 3f, line + right * 0.08f + front * 3f, line - right * 0.08f + front * 3f, 0.05f);
                city.HunterSpawns.Add(new Pose(OnGround(at, 0.05f), Quaternion.LookRotation(front)));
            }
            Vector3 world = OnGround(middle, 0f);
            return world;
        }

        // The mosque on the hill top, the map's landmark from everywhere, cypresses round its court.
        void Mosque(int i, int j)
        {
            var street = TrafficIstLayout.SideStreet(i, j, 0);
            Vector3 front = street != null ? -street.left : Vector3.back;
            Vector3 right = new(front.z, 0f, -front.x);
            Vector3 middle = CellMiddle(i, j);
            Building("TrafficIstMosque", new Color(0.85f, 0.82f, 0.75f), middle, front, 36f, 36f, 44f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Vector3 foot = middle + right * (sx * 21f) + front * (sz * 21f);
                    foot.y = 0f;
                    if (TrafficIstLayout.RectClear(foot, right, front, 1f, 1f, 1.5f)) Tree(foot);
                }
        }

        // A square: pale paving, a fountain in the middle, trees and benches, simit carts: open ground to cut across.
        void Square(int i, int j)
        {
            Vector3 middle = CellMiddle(i, j);
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (Vector3 d in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                float y = TrafficIstLayout.GroundY(middle.x + d.x * 3.6f, middle.z + d.z * 3.6f);
                lo = Mathf.Min(lo, y);
                hi = Mathf.Max(hi, y);
            }
            float h = hi + 1f - (lo - 0.1f);
            ArenaKit.Cylinder(root, "Fountain", center + new Vector3(middle.x, (hi + 1f + lo - 0.1f) * 0.5f, middle.z), 7f, h, new Color(0.6f, 0.6f, 0.62f), collider: true, art: "TrafficFountain");
            taken.Add((middle, Vector3.right, Vector3.forward, 4f, 4f));
            for (int k = 0; k < 4; k++)
            {
                var turn = Quaternion.Euler(0f, k * 90f + 45f, 0f);
                Vector3 at = middle + turn * new Vector3(0f, 0f, 7f);
                at.y = 0f;
                ArenaKit.Box(root, "Bench", OnGround(at, 0.45f), new Vector3(2f, 0.9f, 0.7f), new Color(0.45f, 0.3f, 0.18f), turn, art: "TrafficBench");
                taken.Add((at, Vector3.right, Vector3.forward, 1.2f, 1.2f));
            }
            for (int k = 0; k < 8; k++)
            {
                float angle = k * Mathf.PI / 4f + 0.35f;
                Vector3 foot = middle + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (13f + 4f * (k % 2));
                if (TrafficIstLayout.ClearOfStreets(foot, 2.5f)) Tree(foot);
            }
            foreach (float angle in new[] { 0.3f, 3.4f })
            {
                Vector3 at = middle + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 9.5f;
                Cart(at, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            }
        }

        // A simit cart, its length across forward (solid, as carts are).
        void Cart(Vector3 foot, Vector3 forward)
        {
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = new(forward.z, 0f, -forward.x);
            foot.y = 0f;
            if (!Free(foot, right, forward, 1.1f, 0.8f)) return;
            ArenaKit.Box(root, "SimitCart", OnGround(foot, 1.2f), new Vector3(2.06f, 2.4f, 1.48f), new Color(0.8f, 0.15f, 0.12f), Quaternion.LookRotation(forward), art: "TrafficIstSimit");
            taken.Add((foot, right, forward, 1.1f, 0.8f));
        }

        void AvenueCarts()
        {
            // Mid pavement: past where a street car pulling over reaches, short of the house fronts.
            float lateral = TrafficIstLayout.AvenueHalf + 3.25f;
            int n = 0;
            foreach (var s in TrafficIstLayout.Streets)
            {
                if (!s.avenue) continue;
                float side = n % 2 == 0 ? 1f : -1f;
                Cart(s.At(s.length * 0.3f, side * lateral), s.left * side);
                if (n % 2 == 1) Cart(s.At(s.length * 0.72f, -side * lateral), s.left * -side);
                n++;
            }
        }

        // ================= The tramway =================

        void Tramway()
        {
            var lineA = TrafficIstLayout.TrackLine(-1, 0f);
            var lineB = TrafficIstLayout.TrackLine(1, 0f);
            foreach (var line in new[] { lineA, lineB })
            {
                float[] gauge = { -0.72f, 0.72f };
                for (int k = 1; k < line.Count; k++)
                {
                    Vector3 a = line[k - 1], b = line[k];
                    a.y = b.y = 0f;
                    Vector3 d = (b - a).normalized;
                    Vector3 left = new(-d.z, 0f, d.x);
                    float length = Vector3.Distance(a, b);
                    int n = Mathf.Max(1, Mathf.CeilToInt(length / 6f));
                    for (int t = 0; t < n; t++)
                    {
                        Vector3 p0 = Vector3.Lerp(a, b, (float)t / n), p1 = Vector3.Lerp(a, b, (float)(t + 1) / n);
                        foreach (float g in gauge)
                            Patch(marks, RailMetal, p0 + left * (g - 0.06f), p1 + left * (g - 0.06f), p1 + left * (g + 0.06f), p0 + left * (g + 0.06f), TrafficIstLayout.MarkLift);
                    }
                }
            }
            // The stops on the median (solid, tilted with the street).
            foreach (int stretch in TrafficIstLayout.StopStretches)
            {
                var s = TrafficIstLayout.SideStreet(TrafficIstLayout.AvenueColumn, stretch + 1, 3);
                float middle = TrafficIstLayout.StopAlong(stretch);
                Vector3 a = s.At(middle - 6f, 0f), b = s.At(middle + 6f, 0f), m = s.At(middle, 0f);
                a.y = TrafficIstLayout.RoadY(a.x, a.z);
                b.y = TrafficIstLayout.RoadY(b.x, b.z);
                m.y = TrafficIstLayout.RoadY(m.x, m.z);
                Quaternion turn = Quaternion.LookRotation((b - a).normalized);
                Vector3 up = turn * Vector3.up;
                ArenaKit.Box(root, "TramStop", center + m + up * 1.6f, new Vector3(3f, 3.2f, 16f), new Color(0.74f, 0.7f, 0.6f), turn, art: "TrafficIstTramStop");
            }
            // The overhead line on poles down the median's middle, skipping the stops.
            for (int side = -1; side <= 1; side += 2)
            {
                var line = TrafficIstLayout.TrackLine(side, 0f);
                for (int k = 1; k < line.Count; k++)
                {
                    Vector3 a = line[k - 1], b = line[k];
                    float length = Vector3.Distance(new Vector3(a.x, 0f, a.z), new Vector3(b.x, 0f, b.z));
                    int n = Mathf.Max(1, Mathf.CeilToInt(length / 12f));
                    for (int t = 0; t < n; t++)
                    {
                        Vector3 p0 = Vector3.Lerp(a, b, (float)t / n), p1 = Vector3.Lerp(a, b, (float)(t + 1) / n);
                        solids.Bar(WireMetal, OnGround(p0, 4.15f), OnGround(p1, 4.15f), 0.05f);
                    }
                }
            }
            foreach (var s in TrafficIstLayout.Streets)
            {
                if (!s.avenue) continue;
                float s0 = s.capA + 3f, s1 = s.length - s.capB - 3f;
                int poles = Mathf.Max(1, Mathf.FloorToInt((s1 - s0) / 26f));
                float stopMiddle = -100f;
                TrafficIstLayout.NodeOf(s.a, out _, out int j);
                foreach (int stretch in TrafficIstLayout.StopStretches)
                    if (stretch + 1 == j) stopMiddle = TrafficIstLayout.StopAlong(stretch);
                for (int k = 0; k <= poles; k++)
                {
                    float along = Mathf.Lerp(s0, s1, (float)k / poles);
                    if (Mathf.Abs(along - stopMiddle) < 11f) continue;
                    Vector3 foot = s.At(along, 0f);
                    foot.y = 0f;
                    Vector3 top = OnGround(foot, 4.4f);
                    Vector3 bottom = OnGround(foot, 0f);
                    solids.Bar(PoleMetal, bottom, top, 0.22f);
                    solids.Bar(PoleMetal, OnGround(s.At(along, -3.3f), 4.2f), OnGround(s.At(along, 3.3f), 4.2f), 0.09f);
                    ColliderBox("TramPole", bottom + Vector3.up * 2.2f, new Vector3(0.3f, 4.6f, 0.3f), Quaternion.identity);
                    taken.Add((foot, Vector3.right, Vector3.forward, 0.4f, 0.4f));
                }
            }
        }

        void Trams()
        {
            motion = root.gameObject.AddComponent<TrafficIstMotion>();
            motion.Setup(center);
            for (int side = -1; side <= 1; side += 2)
            {
                var line = new TrafficIstTramLine(side, side < 0 ? 0f : 0.5f);
                var box = ArenaKit.Box(root, "Tram", center, new Vector3(2.6f, 3.9f, 13f), new Color(0.75f, 0.14f, 0.11f), art: "TrafficIstTram");
                var body = box.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                motion.AddTram(line, body);
            }
            // Ferries on the strait, too far out to reach.
            var ferry1 = ArenaKit.Box(root, "Ferry", center, new Vector3(9f, 13f, 40f), Color.white, collider: false, art: "TrafficIstFerry");
            motion.AddFerry(ferry1.transform, new Vector3(center.x - 1100f, center.y + 3.9f, center.z - 430f), new Vector3(center.x + 1100f, center.y + 3.9f, center.z - 430f), 620f, 0.1f);
            var ferry2 = ArenaKit.Box(root, "Ferry", center, new Vector3(9f, 13f, 40f), Color.white, collider: false, art: "TrafficIstFerry");
            motion.AddFerry(ferry2.transform, new Vector3(center.x + 900f, center.y + 3.9f, center.z - 720f), new Vector3(center.x - 900f, center.y + 3.9f, center.z - 720f), 560f, 0.55f);
        }

        // ================= The sea side =================

        const float SeaRailZ = -228.9f, SeaLevel = -2.5f;

        // The sea road's promenade: cars parked nose to the sea, plane trees, benches facing the water, simit carts, lamps.
        void Promenade()
        {
            for (float x = -212f; x <= 212f; x += 26f)
            {
                Vector3 tree = new(x + 6f, 0f, -224.5f);
                Tree(tree);
                if (((int)(x + 212f) / 26) % 2 == 0)
                {
                    Vector3 bench = new(x - 3f, 0f, -226.5f);
                    ArenaKit.Box(root, "Bench", OnGround(bench, 0.45f), new Vector3(2f, 0.9f, 0.7f), new Color(0.45f, 0.3f, 0.18f), Quaternion.LookRotation(Vector3.back), art: "TrafficBench");
                    taken.Add((bench, Vector3.right, Vector3.forward, 1.2f, 0.6f));
                }
                else
                {
                    Vector3 cart = new(x - 3f, 0f, -224f);
                    Cart(cart, Vector3.forward);
                }
                Lamp(new Vector3(x + 13f, 0f, -227f), Vector3.forward);
            }
            if (!library || library.Count == 0) return;
            for (float x = -180f; x <= 180f; x += 42f)
            {
                Vector3 at = new(x + 4f * (float)random.NextDouble(), 0f, -219.5f);
                if (!Free(at, Vector3.right, Vector3.forward, 1.3f, 2.5f)) continue;
                ParkedCar(OnGround(at, 0.02f), 180f + 6f * ((float)random.NextDouble() - 0.5f));
                taken.Add((at, Vector3.right, Vector3.forward, 1.3f, 2.5f));
            }
        }

        void ParkedCar(Vector3 at, float yaw)
        {
            int model = library.Selectable(random.Next(library.Count));
            var paint = TrafficSim.Palette[random.Next(TrafficSim.Palette.Length)];
            var car = new GameObject("ParkedCar").transform;
            car.SetParent(root, false);
            car.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var bounds = TrafficCar.Dress(car, library, model, paint, out _, out var material);
            if (material) paints.Add(material);
            var box = car.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        // ================= Posts =================

        void Lamp(Vector3 foot, Vector3 forward)
        {
            foot.y = 0f;
            Vector3 world = OnGround(foot);
            var turn = Quaternion.LookRotation(forward);
            var post = ArenaKit.Box(root, "StreetLamp", world + Vector3.up * 3.5f, new Vector3(0.3f, 7f, 0.3f), Metal, turn);
            if (ArenaKit.Dress(post, "TrafficStreetLamp")) FitArt(post, new Vector3(1.6f, 7f, 0.4f));
        }

        void Signal(Vector3 foot, Vector3 forward)
        {
            foot.y = 0f;
            Vector3 world = OnGround(foot);
            var turn = Quaternion.LookRotation(forward);
            var post = ArenaKit.Box(root, "TrafficSignal", world + Vector3.up * 2.2f, new Vector3(0.25f, 4.4f, 0.25f), Metal, turn);
            if (ArenaKit.Dress(post, "TrafficSignal")) FitArt(post, new Vector3(0.6f, 4.4f, 0.6f));
        }

        // A lamp and a signal on opposite corners of the real blocks, on the pavement just back from the kerbs.
        void CornerPosts()
        {
            for (int j = 1; j <= 6; j++)
                for (int i = 1; i <= 6; i++)
                {
                    Vector3[] corner = TrafficIstLayout.CellInner(i, j, 1.1f, 0f);
                    Vector3 middle = CellMiddle(i, j);
                    for (int k = 0; k < 4; k++)
                    {
                        // Only where both sides of this corner have a street (a crossing), and clear of everything.
                        if (TrafficIstLayout.SideStreet(i, j, k) == null || TrafficIstLayout.SideStreet(i, j, (k + 3) % 4) == null) continue;
                        Vector3 foot = corner[k];
                        foot.y = 0f;
                        if (!TrafficIstLayout.ClearOfStreets(foot, 0.5f) || !Free(foot, Vector3.right, Vector3.forward, 0.3f, 0.3f)) continue;
                        Vector3 inward = (middle - foot).normalized;
                        if ((i + j + k) % 2 == 0) Lamp(foot, inward);
                        else if ((i + k) % 4 == 1) Signal(foot, inward);
                    }
                }
        }

        // ================= The edge =================

        void ColliderBox(string name, Vector3 world, Vector3 size, Quaternion rotation)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(world, rotation);
            go.AddComponent<BoxCollider>().size = size;
        }

        // The old land walls on three sides, the rail on the quay on the fourth; the hard edge is an invisible shell over
        // both, with a ceiling. Past it: the sea to the south, land and skylines everywhere else.
        void Edge()
        {
            float side = TrafficIstLayout.WallInner;
            const float low = -20f, high = 90f, thick = 6f, span = 480f;
            float mid = (low + high) * 0.5f, tall = high - low;
            ColliderBox("Shell", center + new Vector3(side + thick * 0.5f, mid, 0f), new Vector3(thick, tall, span), Quaternion.identity);
            ColliderBox("Shell", center + new Vector3(-side - thick * 0.5f, mid, 0f), new Vector3(thick, tall, span), Quaternion.identity);
            ColliderBox("Shell", center + new Vector3(0f, mid, side + thick * 0.5f), new Vector3(span, tall, thick), Quaternion.identity);
            ColliderBox("Shell", center + new Vector3(0f, mid, SeaRailZ - 0.1f - thick * 0.5f), new Vector3(span, tall, thick), Quaternion.identity);
            ColliderBox("Ceiling", center + new Vector3(0f, high + 1f, 0f), new Vector3(span, 2f, span), Quaternion.identity);

            // The wall's pieces, stepping with the ground.
            const int pieces = 23;
            float pieceLength = TrafficIstLayout.Border * 2f / pieces;
            float wallX = side + 1.215f;
            for (int k = 0; k < pieces; k++)
            {
                float t = -TrafficIstLayout.Border + (k + 0.5f) * pieceLength;
                foreach (float s in new[] { -1f, 1f })
                {
                    Vector3 at = new(s * wallX, 0f, t);
                    WallPiece(at, new Vector3(s * (side - 1f), 0f, t), Quaternion.identity, pieceLength);
                }
                WallPiece(new Vector3(t, 0f, wallX), new Vector3(t, 0f, side - 1f), Quaternion.Euler(0f, 90f, 0f), pieceLength);
            }

            // The rail along the quay, and the quay's face down to the water.
            const float railLength = 6f;
            for (float x = -TrafficIstLayout.Border + railLength * 0.5f; x < TrafficIstLayout.Border; x += railLength)
            {
                Vector3 at = new(x, 0f, SeaRailZ);
                ArenaKit.Box(root, "SeaRail", OnGround(at, 0.55f), new Vector3(0.25f, 1.1f, railLength), Metal, Quaternion.Euler(0f, 90f, 0f), collider: false, art: "TrafficIstSeaRail");
            }
            float top = center.y + TrafficIstLayout.Lattice(4, 1).y;
            float y = center.y + SeaLevel;
            float border = center.z - TrafficIstLayout.Border - 0.05f;
            const float world = 2600f;
            far.Quad(Quay, new Vector3(center.x - world, y, border), new Vector3(center.x + world, y, border), new Vector3(center.x + world, top, border), new Vector3(center.x - world, top, border), Vector3.back);
            far.Quad(Sea, new Vector3(center.x - world, y, border), new Vector3(center.x + world, y, border), new Vector3(center.x + world, y, center.z - world), new Vector3(center.x - world, y, center.z - world), Vector3.up);

            // The land beyond the walls, each side at its border's heights (a metre down, the wall hides the step).
            int last = TrafficIstLayout.Lines - 1;
            for (int k = 0; k < last; k++)
            {
                Vector3 a = TrafficIstLayout.Lattice(0, k), b = TrafficIstLayout.Lattice(0, k + 1);
                Land(new Vector3(-world, a.y, a.z), new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(-world, b.y, b.z));
                a = TrafficIstLayout.Lattice(last, k);
                b = TrafficIstLayout.Lattice(last, k + 1);
                Land(new Vector3(a.x, a.y, a.z), new Vector3(world, a.y, a.z), new Vector3(world, b.y, b.z), new Vector3(b.x, b.y, b.z));
                a = TrafficIstLayout.Lattice(k, last);
                b = TrafficIstLayout.Lattice(k + 1, last);
                Land(new Vector3(a.x, a.y, a.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, world), new Vector3(a.x, a.y, world));
            }
            Vector3 nw = TrafficIstLayout.Lattice(0, last), ne = TrafficIstLayout.Lattice(last, last);
            Land(new Vector3(-world, nw.y, nw.z), new Vector3(nw.x, nw.y, nw.z), new Vector3(nw.x, nw.y, world), new Vector3(-world, nw.y, world));
            Land(new Vector3(ne.x, ne.y, ne.z), new Vector3(world, ne.y, ne.z), new Vector3(world, ne.y, world), new Vector3(ne.x, ne.y, world));

            // Minarets on every skyline: close behind the walls, and across the water in the haze.
            Skyline(new Vector3(-170f, 26f, 300f), Vector3.back, 1f);
            Skyline(new Vector3(170f, 28f, 305f), Vector3.back, 1.1f);
            Skyline(new Vector3(305f, 19f, 110f), Vector3.left, 1f);
            Skyline(new Vector3(310f, 5f, -120f), Vector3.left, 0.9f);
            Skyline(new Vector3(-305f, 19f, 110f), Vector3.right, 1f);
            Skyline(new Vector3(-310f, 5f, -120f), Vector3.right, 0.9f);
            Skyline(new Vector3(-820f, SeaLevel, -1000f), Vector3.forward, 2.6f);
            Skyline(new Vector3(0f, SeaLevel, -1040f), Vector3.forward, 3f);
            Skyline(new Vector3(860f, SeaLevel, -1000f), Vector3.forward, 2.6f);
        }

        void WallPiece(Vector3 at, Vector3 inside, Quaternion turn, float length)
        {
            float foot = TrafficIstLayout.GroundY(inside.x, inside.z) - 1f;
            at.y = foot + 4.5f;
            ArenaKit.Box(root, "CityWall", center + at, new Vector3(2.43f, 9f, length), WallColor, turn, collider: false, art: "TrafficIstWall");
        }

        void Land(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 down = Vector3.up * -1f + center;
            far.Quad(FarLand, a + down, b + down, c + down, d + down, Vector3.up);
        }

        void Skyline(Vector3 at, Vector3 facing, float scale)
        {
            Vector3 size = new Vector3(320f, 90f, 37.3f) * scale;
            Vector3 world = center + at + Vector3.up * (size.y * 0.5f);
            ArenaKit.Box(root, "Skyline", world, size, new Color(0.45f, 0.42f, 0.5f), Quaternion.LookRotation(facing), collider: false, art: "TrafficIstSkyline");
        }

        // ================= Spots =================

        void NavPoints(List<Transform> navPoints)
        {
            var parent = new GameObject("NavPoints").transform;
            parent.SetParent(root, false);
            void Add(Vector3 local)
            {
                var t = new GameObject("Nav").transform;
                t.SetParent(parent, false);
                t.position = OnGround(local, TrafficIstLayout.RoadLift);
                navPoints.Add(t);
            }
            for (int n = 0; n < TrafficIstLayout.NodeCount; n++) Add(TrafficIstLayout.Node(n));
            foreach (var s in TrafficIstLayout.Streets)
            {
                // At most some 28 m apart (the graph links points within 43 m). The avenue's run down its carriageways: its
                // middle has poles and stops on it.
                int parts = Mathf.Max(2, Mathf.CeilToInt(s.length / 28f));
                for (int k = 1; k < parts; k++)
                {
                    float along = s.length * k / parts;
                    if (s.avenue)
                    {
                        Add(s.At(along, TrafficIstLayout.AvenueLaneOffset));
                        Add(s.At(along, -TrafficIstLayout.AvenueLaneOffset));
                    }
                    else Add(s.At(along, 0f));
                }
            }
            if (city.HunterSpawns.Count > 0)
            {
                Vector3 yard = city.HunterSpawns[city.HunterSpawns.Count / 2].position - center;
                yard.y = 0f;
                Add(yard);
            }
        }

        // The hiders start in the traffic, spread as far from each other and from the station as the streets allow.
        void HiderStarts(Vector3 station)
        {
            var spots = new List<Vector3> { station };
            var candidates = new List<Pose>();
            foreach (var lane in city.Lanes)
                candidates.Add(new Pose(lane.start + lane.dir * lane.length * 0.5f, Quaternion.LookRotation(lane.dir)));
            for (int k = 0; k < 16 && candidates.Count > 0; k++)
            {
                int best = 0;
                float bestDistance = -1f;
                for (int i = 0; i < candidates.Count; i++)
                {
                    float d = float.MaxValue;
                    foreach (var p in spots) d = Mathf.Min(d, Vector3.Distance(p, candidates[i].position));
                    if (d > bestDistance)
                    {
                        bestDistance = d;
                        best = i;
                    }
                }
                city.HiderSpawns.Add(candidates[best]);
                spots.Add(candidates[best].position);
                candidates.RemoveAt(best);
            }
        }
    }
}
