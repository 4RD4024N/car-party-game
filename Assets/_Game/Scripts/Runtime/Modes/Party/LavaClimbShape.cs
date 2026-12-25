using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The meshes of rising lava's volcano, worked out from <see cref="LavaClimbPath"/>. Everything comes from the leg's number and places on the
    /// mountain, so every machine has the same rock and neighbouring legs meet without a gap.</summary>
    public static class LavaClimbShape
    {
        public const float RailLong = 4f, PostHigh = 0.95f, PostWide = 0.16f, StreamHalf = 1.8f, SummitTall = 1.25f;
        // the road carries on this far under the railing, and on the mountain's side to the foot of the rock and a little under it
        const float Kerb = 0.7f, RailOut = 0.4f, Ditch = 0.5f, Under = 1f, Thick = 1.2f;
        const float Step = 1.25f, Overlap = 0.05f;
        const int Across = 6;
        // the flank: metres between its stations along the road, faces from top to bottom, how far it bulges, and how high over a road it keeps clear
        const float Station = 7f, Bulge = 7f, Clear = 9f;
        const int Rows = 11;

        public static readonly Color Dark = new(0.115f, 0.1f, 0.108f);
        static readonly Color Grey = new(0.2f, 0.175f, 0.175f), Rust = new(0.27f, 0.125f, 0.085f);

        const int Road = 0, Rock = 1, Line = 2, Open = 3, Lava = 4, Parts = 5;

        sealed class Builder
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Color> colors = new();
            public readonly List<Vector2> run = new();
            public readonly List<int>[] triangles = new List<int>[Parts];

            // metres to one of the mesh's own
            readonly float across;

            public Builder(float metres = 1f)
            {
                across = metres;
                for (int i = 0; i < Parts; i++) triangles[i] = new List<int>();
            }

            public int Add(Vector3 at, Color color = default, Vector2 along = default)
            {
                vertices.Add(at);
                colors.Add(color);
                run.Add(along);
                return vertices.Count - 1;
            }

            /// <summary>A face of rock with its own corners, so it stays sharp.</summary>
            public void Face(Vector3 a, Vector3 b, Vector3 c, float heatA = 0f, float heatB = 0f, float heatC = 0f)
            {
                var tone = Tone((a + b + c) / 3f * across);
                int first = Add(a, new Color(tone.r, tone.g, tone.b, heatA));
                Add(b, new Color(tone.r, tone.g, tone.b, heatB));
                Add(c, new Color(tone.r, tone.g, tone.b, heatC));
                triangles[Rock].AddRange(new[] { first, first + 1, first + 2 });
            }

            public void Into(Mesh mesh, params int[] parts)
            {
                mesh.Clear();
                mesh.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(1, run);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++) mesh.SetTriangles(triangles[parts[i]], i);
                mesh.RecalculateNormals();
            }
        }

        // ---- noise: from the place alone, the same on every machine

        static float Hash(int x, int y, int z)
        {
            uint h = (uint)x * 2654435761u ^ (uint)y * 2246822519u ^ (uint)z * 3266489917u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (h & 0xffffff) / (float)0xffffff;
        }

        static float Noise(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float u = Smooth(p.x - x), v = Smooth(p.y - y), w = Smooth(p.z - z);
            float Edge(int dy, int dz) => Mathf.Lerp(Hash(x, y + dy, z + dz), Hash(x + 1, y + dy, z + dz), u);
            return Mathf.Lerp(Mathf.Lerp(Edge(0, 0), Edge(1, 0), v), Mathf.Lerp(Edge(0, 1), Edge(1, 1), v), w);
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        // dark basalt, greyer flows and rusty ones; each face a shade of its own
        static Color Tone(Vector3 at)
        {
            float layer = Noise(new Vector3(at.x * 0.012f, at.y * 0.06f, at.z * 0.012f));
            var tone = Color.Lerp(Dark, Grey, Mathf.InverseLerp(0.35f, 0.75f, layer));
            tone = Color.Lerp(tone, Rust, Mathf.InverseLerp(0.62f, 0.8f, Noise(at * 0.021f + Vector3.one * 50f)) * 0.8f);
            return tone * Mathf.Lerp(0.82f, 1.18f, Hash(Mathf.RoundToInt(at.x * 9f), Mathf.RoundToInt(at.y * 9f), Mathf.RoundToInt(at.z * 9f)));
        }

        // how far the rock stands out of its slope at a place, about -1..1: ribs running down with rough blocks on them
        static float Rough(Vector3 at) =>
            (Noise(new Vector3(at.x / 17f, at.y / 60f, at.z / 17f)) - 0.5f) * 1.5f + (Noise(at / 8f + Vector3.one * 20f) - 0.5f) * 0.9f;

        // ---- a leg

        /// <summary>What is seen of a leg, and what is solid: no painted lines or lava in that one.</summary>
        public static void Leg(int seed, int leg, bool openStart, bool openEnd, Mesh look, Mesh solid)
        {
            var seen = new Builder();
            var hard = new Builder();
            RoadOf(seed, seen, leg, false);
            RoadOf(seed, hard, leg, true);
            Lines(seed, seen, leg, openStart, openEnd);
            Flank(seed, leg, seen, hard);
            seen.Into(look, Road, Rock, Line, Open, Lava);
            hard.triangles[Road].AddRange(hard.triangles[Rock]);
            hard.Into(solid, Road);
        }

        static float Wide(int seed, int leg, float u) => LavaClimbPath.HalfWidth(seed, LavaClimbPath.Start(leg) + u);

        // where the railing is left out: the middle of an open straight, short of the corners on either side
        static (float from, float to) Railed(int leg, bool openStart, bool openEnd)
        {
            var (from, to) = LavaClimbPath.Corner(leg);
            return (openStart ? from - 8f : 0f, openEnd ? to + 8f : LavaClimbPath.Length(leg));
        }

        // a and b are the strip's two sides; it faces (b - a) x forward
        static void Strip(int seed, Builder into, int part, int leg, float from, float to, bool joined, Func<LavaClimbPath.Spot, float, Vector3> a,
            Func<LavaClimbPath.Spot, float, Vector3> b)
        {
            if (to - from < 0.01f) return;
            float length = LavaClimbPath.Length(leg);
            // solid legs run a hair into each other, on straight road where both lie the same
            if (joined && from <= 0f) from = -Overlap;
            if (joined && to >= length) to = length + Overlap;
            int steps = Mathf.CeilToInt((to - from) / Step), start = into.vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                float u = Mathf.Lerp(from, to, i / (float)steps), wide = Wide(seed, leg, u);
                var spot = LavaClimbPath.OnLeg(leg, u);
                into.Add(a(spot, wide));
                into.Add(b(spot, wide));
            }
            for (int i = 0; i < steps; i++)
            {
                int v = start + i * 2;
                into.triangles[part].AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
        }

        static void RoadOf(int seed, Builder into, int leg, bool solid)
        {
            float length = LavaClimbPath.Length(leg);
            // several strips across: one as wide as the road dips where it twists into its lean
            for (int i = 0; i < Across; i++)
            {
                float inner = i / (float)Across, outer = (i + 1) / (float)Across;
                Strip(seed, into, Road, leg, 0f, length, solid, (p, w) => p.At(Mathf.Lerp(-w - Ditch - Under, w + Kerb, inner)), (p, w) => p.At(Mathf.Lerp(-w - Ditch - Under, w + Kerb, outer)));
            }
            Strip(seed, into, Road, leg, 0f, length, solid, (p, w) => p.At(w + Kerb, -Thick), (p, w) => p.At(-w - Ditch - Under, -Thick));
            Strip(seed, into, Road, leg, 0f, length, solid, (p, w) => p.At(w + Kerb), (p, w) => p.At(w + Kerb, -Thick));
        }

        static void Lines(int seed, Builder into, int leg, bool openStart, bool openEnd)
        {
            const float over = 0.03f, line = 0.3f;
            float length = LavaClimbPath.Length(leg);
            var (from, to) = Railed(leg, openStart, openEnd);
            Strip(seed, into, Line, leg, 0f, length, false, (p, w) => p.At(-w, over), (p, w) => p.At(-w + line, over));
            Strip(seed, into, Line, leg, from, to, false, (p, w) => p.At(w - line, over), (p, w) => p.At(w, over));
            if (openStart) Strip(seed, into, Open, leg, 0f, from, false, (p, w) => p.At(w - 0.2f, over), (p, w) => p.At(w + Kerb, over));
            if (openEnd) Strip(seed, into, Open, leg, to, length, false, (p, w) => p.At(w - 0.2f, over), (p, w) => p.At(w + Kerb, over));
        }

        /// <summary>Where the leg's stretches of railing stand.</summary>
        public static List<Pose> RailPoses(int seed, int leg, bool openStart, bool openEnd)
        {
            var poses = new List<Pose>();
            var (from, to) = Railed(leg, openStart, openEnd);
            int count = Mathf.RoundToInt((to - from) / RailLong);
            Vector3 At(float u) => LavaClimbPath.OnLeg(leg, u).At(Wide(seed, leg, u) + RailOut);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)count), b = Mathf.Lerp(from, to, (i + 1) / (float)count);
                Vector3 start = At(a), end = At(b);
                poses.Add(new Pose((start + end) * 0.5f, Quaternion.LookRotation(end - start, LavaClimbPath.OnLeg(leg, (a + b) * 0.5f).up)));
            }
            return poses;
        }

        /// <summary>A stretch of railing, as on the combat tracks' bridges: a post and a wide rail.</summary>
        public static Mesh RailPiece()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            void Box(Vector3 middle, Vector3 size)
            {
                foreach (var way in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                {
                    var across = way.y != 0f ? Vector3.right : Vector3.up;
                    var other = Vector3.Cross(way, across);
                    int v = vertices.Count;
                    foreach (var (p, q) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                        vertices.Add(middle + Vector3.Scale(way + across * p + other * q, size) * 0.5f);
                    triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
                }
            }
            // a hair over its length, so the rail runs on round a bend
            Box(new Vector3(0f, 0.72f, 0f), new Vector3(0.12f, 0.36f, RailLong + 0.08f));
            Box(new Vector3(0f, PostHigh * 0.5f, -RailLong * 0.5f), new Vector3(0.18f, PostHigh, 0.18f));
            var mesh = new Mesh { name = "ClimbRailPiece" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        // ---- the flank: from under this road's edge down to the foot of the rock beside the road a lap below

        static void Flank(int seed, int leg, Builder seen, Builder hard)
        {
            float length = LavaClimbPath.Length(leg);
            int count = Mathf.CeilToInt(length / Station), below = leg - LavaClimbPath.LegsPerLap;
            var grid = new Vector3[count + 1, Rows + 1];
            var heat = new float[count + 1, Rows + 1];

            // fissures the lava runs from: one or two a leg, each down one column of the rock
            var streams = new List<(int column, int from, int to)>();
            for (int i = 0; i < 2; i++)
            {
                if (i == 1 && Hash(leg, 3, 7) < 0.4f) continue;
                int column = Mathf.RoundToInt(count * (0.12f + i * 0.5f + 0.28f * Hash(leg, i, 11)));
                int from = 1 + Mathf.FloorToInt(Hash(leg, i, 23) * 3f);
                streams.Add((column, from, Mathf.Min(Rows - 2, from + 5 + Mathf.FloorToInt(Hash(leg, i, 31) * 3f))));
            }

            for (int i = 0; i <= count; i++)
            {
                float u = length * i / count;
                var spot = LavaClimbPath.OnLeg(leg, u);
                var outward = Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized;
                float under = OnLap(leg, below, u), wide = Wide(seed, leg, u);
                var foot = LavaClimbPath.OnLeg(below, under).At(-Wide(seed, below, under) - Ditch);
                // high up the mountain hardly narrows: the road juts out over the one below, and the rock starts under it
                float out_ = Mathf.Clamp(Vector3.Dot(foot - spot.middle, outward), -wide, wide + Kerb);
                var top = spot.At(out_, -Thick);
                for (int row = 0; row <= Rows; row++)
                {
                    float v = row / (float)Rows;
                    var at = Vector3.Lerp(top, foot, v);
                    float stands = Rough(at) * Bulge * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(v * Mathf.PI)), 0.6f);
                    // never out over the road below where cars and their cameras are, nor far out past the one above
                    stands = Mathf.Min(stands, Mathf.Max(0f, at.y - foot.y - Clear) * 0.35f);
                    foreach (var (column, from, to) in streams)
                    {
                        float off = Mathf.Abs(i - column - 0.5f);
                        if (row < from - 1 || row > to + 1 || off > 1.6f) continue;
                        bool banks = off < 1f;
                        if (banks) heat[i, row] = row > from - 1 && row < to + 1 ? 1f : 0.4f;
                        if (banks && row >= from && row <= to) stands -= 1.6f;
                    }
                    grid[i, row] = at + outward * (row == 0 || row == Rows ? 0f : stands);
                }
            }

            for (int i = 0; i < count; i++)
                for (int row = 0; row < Rows; row++)
                {
                    Vector3 a = grid[i, row], b = grid[i + 1, row], c = grid[i, row + 1], d = grid[i + 1, row + 1];
                    float ha = heat[i, row], hb = heat[i + 1, row], hc = heat[i, row + 1], hd = heat[i + 1, row + 1];
                    // along the shorter diagonal, but one way only where lava lies on it
                    bool turned = (a - d).sqrMagnitude < (b - c).sqrMagnitude;
                    foreach (var into in new[] { seen, hard })
                    {
                        if (turned)
                        {
                            into.Face(a, d, b, ha, hd, hb);
                            into.Face(a, c, d, ha, hc, hd);
                        }
                        else
                        {
                            into.Face(a, c, b, ha, hc, hb);
                            into.Face(b, c, d, hb, hc, hd);
                        }
                    }
                }

            foreach (var (column, from, to) in streams)
                if (column >= 0 && column < count) Stream(seen, grid, column, from, to);
        }

        // the same way along the leg a lap below: straight for straight, corner for corner
        static float OnLap(int leg, int below, float u)
        {
            var (from, to) = LavaClimbPath.Corner(leg);
            var (lowFrom, lowTo) = LavaClimbPath.Corner(below);
            if (u <= from) return lowFrom * u / from;
            if (u < to) return Mathf.Lerp(lowFrom, lowTo, (u - from) / (to - from));
            return Mathf.Lerp(lowTo, LavaClimbPath.Length(below), (u - to) / (LavaClimbPath.Length(leg) - to));
        }

        static void Stream(Builder into, Vector3[,] grid, int column, int from, int to)
        {
            const int cuts = 3;
            int steps = (to - from) * cuts, start = into.vertices.Count;
            float down = 0f;
            Vector3 last = default;
            for (int i = 0; i <= steps; i++)
            {
                int row = Mathf.Min(from + i / cuts, to - 1);
                float t = i / (float)cuts - (row - from);
                Vector3 left = Vector3.Lerp(grid[column, row], grid[column, row + 1], t), right = Vector3.Lerp(grid[column + 1, row], grid[column + 1, row + 1], t);
                Vector3 across = (right - left).normalized, fall = (grid[column, row + 1] - grid[column, row]).normalized;
                var middle = (left + right) * 0.5f + Vector3.Cross(across, -fall) * 0.55f;
                if (i > 0) down += (middle - last).magnitude;
                last = middle;
                // out of a crack and into one, wider and narrower on the way
                float share = i / (float)steps, half = StreamHalf * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(share * Mathf.PI))) * Mathf.Lerp(0.7f, 1.1f, Hash(column, i, from));
                into.Add(middle - across * half, default, new Vector2(-1f, down));
                into.Add(middle + across * half, default, new Vector2(1f, down));
            }
            for (int i = 0; i < steps; i++)
            {
                int v = start + i * 2;
                into.triangles[Lava].AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
        }

        /// <summary>A lump of lava rock about a metre across: rough basalt, still hot down in its hollows. Few enough faces to be its own convex collider.</summary>
        public static Mesh Boulder(int kind)
        {
            var into = new Builder();
            Vector3 Out(Vector3 way)
            {
                way.Normalize();
                float lump = Noise(way * 1.3f + Vector3.one * (30f + kind * 17f)) - 0.5f, chip = Noise(way * 3.1f + Vector3.one * (70f + kind * 13f)) - 0.5f;
                return Vector3.Scale(way, new Vector3(0.52f, 0.46f, 0.5f)) * (1f + lump * 0.5f + chip * 0.28f);
            }
            void Split(Vector3 a, Vector3 b, Vector3 c, int more)
            {
                if (more > 0)
                {
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    Split(a, ab, ca, more - 1);
                    Split(ab, b, bc, more - 1);
                    Split(ca, bc, c, more - 1);
                    Split(ab, bc, ca, more - 1);
                    return;
                }
                Vector3 p = Out(a), q = Out(b), r = Out(c);
                into.Face(p, q, r, Heat(p), Heat(q), Heat(r));
            }
            float Heat(Vector3 p) => Mathf.InverseLerp(0.47f, 0.39f, p.magnitude) * 0.8f;
            foreach (float y in new[] { 1f, -1f })
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward, b = Quaternion.Euler(0f, i * 90f + 90f, 0f) * Vector3.forward, top = Vector3.up * y;
                    if (y > 0f) Split(top, a, b, 2);
                    else Split(top, b, a, 2);
                }
            // a shade lighter than the mountain, to stand out on the road
            for (int i = 0; i < into.colors.Count; i++)
            {
                var tone = into.colors[i];
                into.colors[i] = new Color(tone.r * 1.7f, tone.g * 1.6f, tone.b * 1.6f, tone.a);
            }
            var mesh = new Mesh { name = "ClimbBoulder" };
            into.Into(mesh, Rock);
            return mesh;
        }

        // ---- what stands round and over the road

        /// <summary>The mountain's top over the road, one across from the axis to its foot: a cone open at the top, lava running over the rim.</summary>
        public static Mesh Summit()
        {
            var into = new Builder(60f);
            Cone(into, Vector3.zero, 1f, SummitTall, 0.42f, 30, 8, 0.11f, 5, true);
            var mesh = new Mesh { name = "ClimbSummit" };
            into.Into(mesh, Rock, Lava);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Other volcanoes out in the lava, far off.</summary>
        public static Mesh Peaks()
        {
            var into = new Builder();
            // round the axis (degrees), away from it, half width, height
            foreach (var (turn, away, wide, tall) in new[]
                     {
                         (20f, 780f, 330f, 260f), (75f, 920f, 420f, 420f), (128f, 700f, 260f, 170f), (186f, 860f, 380f, 340f),
                         (243f, 720f, 280f, 210f), (301f, 940f, 460f, 500f),
                     })
                Cone(into, Quaternion.Euler(0f, turn, 0f) * Vector3.forward * away + Vector3.down * 40f, wide, tall, 0.2f, 26, 9, wide * 0.09f, 0, false);
            var mesh = new Mesh { name = "ClimbPeaks" };
            into.Into(mesh, Rock);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Cone(Builder into, Vector3 foot, float wide, float tall, float mouth, int sides, int rows, float rough, int streams, bool pool)
        {
            // rows up the slope, then one down into the mouth
            Vector3 At(int side, int row)
            {
                float a = side % sides * Mathf.PI * 2f / sides, v = Mathf.Min(row, rows) / (float)rows;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float radius = wide * (mouth + (1f - mouth) * Mathf.Pow(1f - v, 1.45f)), up = tall * v;
                if (row > rows)
                {
                    radius *= 0.72f;
                    up -= tall * 0.1f;
                }
                float n = Noise(new Vector3(way.x * 4f, v * 2.5f, way.z * 4f) + foot * 0.01f + Vector3.one * 9f) - 0.5f;
                radius += n * rough * 2.4f * (row == 0 ? 0f : radius / wide);
                if (row >= rows) up += n * tall * 0.05f;
                return foot + way * radius + Vector3.up * up;
            }

            for (int side = 0; side < sides; side++)
                for (int row = 0; row <= rows; row++)
                {
                    Vector3 a = At(side, row + 1), b = At(side + 1, row + 1), c = At(side, row), d = At(side + 1, row);
                    float high = row >= rows - 1 ? 1f : 0f, low = row >= rows ? 1f : 0f;
                    into.Face(a, c, b, high, low, high);
                    into.Face(b, c, d, high, low, low);
                }
            if (pool)
            {
                int middle = into.Add(foot + Vector3.up * (tall * 0.9f), default, new Vector2(0f, 0f));
                for (int side = 0; side < sides; side++)
                {
                    int v = into.Add(At(side, rows + 1), default, new Vector2(0.3f, 0f));
                    into.Add(At(side + 1, rows + 1), default, new Vector2(0.3f, 0f));
                    into.triangles[Lava].AddRange(new[] { middle, v, v + 1 });
                }
            }
            for (int i = 0; i < streams; i++)
            {
                int side = Mathf.RoundToInt(sides * (i + 0.4f * Hash(i, 5, 5)) / streams), steps = rows - 1 - i % 3, start = into.vertices.Count;
                for (int s = 0; s <= steps; s++)
                {
                    int row = rows - s;
                    Vector3 left = At(side, row), right = At(side + 1, row), across = right - left;
                    var middle = (left + right) * 0.5f + Vector3.ProjectOnPlane((left + right) * 0.5f - foot, Vector3.up).normalized * (wide * 0.012f);
                    float half = Mathf.Lerp(0.38f, 0.1f, s / (float)steps);
                    // metres as it stands over the road
                    float down = s * tall * 45f / rows;
                    into.Add(middle - across * half, default, new Vector2(-1f, down));
                    into.Add(middle + across * half, default, new Vector2(1f, down));
                }
                for (int s = 0; s < steps; s++)
                {
                    int v = start + s * 2;
                    into.triangles[Lava].AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                }
            }
        }
    }
}
