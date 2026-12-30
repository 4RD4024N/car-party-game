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
        static readonly Color Grey = new(0.165f, 0.148f, 0.155f), Rust = new(0.215f, 0.095f, 0.066f);

        const int Road = 0, Rock = 1, Line = 2, Open = 3, Lava = 4, Red = 5, Parts = 6;

        sealed class Builder
        {
            public readonly List<Vector3> vertices = new();
            public readonly List<Color> colors = new();
            // UV0: metres across the road from its middle and along it. UV1: a fall's run, or 0..1 across the road
            public readonly List<Vector2> metres = new(), run = new();
            public readonly List<int>[] triangles = new List<int>[Parts];

            public Builder()
            {
                for (int i = 0; i < Parts; i++) triangles[i] = new List<int>();
            }

            public int Add(Vector3 at, Color color = default, Vector2 along = default, Vector2 road = default)
            {
                metres.Add(road);
                vertices.Add(at);
                colors.Add(color);
                run.Add(along);
                return vertices.Count - 1;
            }

            /// <summary>A face of rock with its own corners, so it stays sharp.</summary>
            public void Face(Vector3 a, Vector3 b, Vector3 c, float heatA = 0f, float heatB = 0f, float heatC = 0f)
            {
                var tone = Tone((a + b + c) / 3f);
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
                mesh.SetUVs(0, metres);
                mesh.SetUVs(1, run);
                mesh.subMeshCount = parts.Length;
                for (int i = 0; i < parts.Length; i++) mesh.SetTriangles(triangles[parts[i]], i);
                mesh.RecalculateNormals();
            }
        }

        // ---- noise: from the place alone, the same on every machine

        internal static float Hash(int x, int y, int z)
        {
            uint h = (uint)x * 2654435761u ^ (uint)y * 2246822519u ^ (uint)z * 3266489917u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return (h & 0xffffff) / (float)0xffffff;
        }

        internal static float Noise(Vector3 p)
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
            return tone * Mathf.Lerp(0.9f, 1.1f, Hash(Mathf.RoundToInt(at.x * 9f), Mathf.RoundToInt(at.y * 9f), Mathf.RoundToInt(at.z * 9f)));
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
            Curbs(seed, seen, leg);
            Flank(seed, leg, seen, hard);
            Pipes(seed, leg, seen, hard);
            Arch(seed, leg, seen, hard);
            seen.Into(look, Road, Rock, Line, Open, Lava, Red);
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
            Func<LavaClimbPath.Spot, float, Vector3> b, Func<float, float> outA = null, Func<float, float> outB = null)
        {
            if (to - from < 0.01f) return;
            float length = LavaClimbPath.Length(leg);
            // solid legs run a hair into each other, on straight road where both lie the same
            if (joined && from <= 0f) from = -Overlap;
            if (joined && to >= length) to = length + Overlap;
            float along = LavaClimbPath.Start(leg);
            int steps = Mathf.CeilToInt((to - from) / Step), start = into.vertices.Count;
            Vector2 Metres(Func<float, float> out_, float wide, float u) => out_ == null ? default : new Vector2(out_(wide), along + u);
            Vector2 Share(Func<float, float> out_, float wide) => out_ == null ? default : new Vector2(Mathf.InverseLerp(-wide, wide, out_(wide)), 0f);
            for (int i = 0; i <= steps; i++)
            {
                float u = Mathf.Lerp(from, to, i / (float)steps), wide = Wide(seed, leg, u);
                var spot = LavaClimbPath.OnLeg(leg, u);
                into.Add(a(spot, wide), default, Share(outA, wide), Metres(outA, wide, u));
                into.Add(b(spot, wide), default, Share(outB, wide), Metres(outB, wide, u));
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
                float Inner(float w) => Mathf.Lerp(-w - Ditch - Under, w + Kerb, inner);
                float Outer(float w) => Mathf.Lerp(-w - Ditch - Under, w + Kerb, outer);
                Strip(seed, into, Road, leg, 0f, length, solid, (p, w) => p.At(Inner(w)), (p, w) => p.At(Outer(w)), Inner, Outer);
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

        // dashes down the middle of the wide road, and red and white blocks on the inside of the corner. Paint only: nothing for a wheel to feel
        static void Curbs(int seed, Builder into, int leg)
        {
            float length = LavaClimbPath.Length(leg);
            int dashes = Mathf.RoundToInt(length / 9f);
            for (int i = 0; i < dashes; i++)
            {
                float from = (i + 0.33f) * length / dashes;
                if (LavaClimbPath.Slim(seed, LavaClimbPath.Start(leg) + from) > 0f) continue;
                Strip(seed, into, Line, leg, from, from + 3f, false, (p, _) => p.At(-0.11f, 0.03f), (p, _) => p.At(0.11f, 0.03f));
            }
            var (start, end) = LavaClimbPath.Corner(leg);
            int blocks = Mathf.RoundToInt((end - start) / 1.5f);
            for (int i = 0; i < blocks; i++)
                Strip(seed, into, (i & 1) == 0 ? Red : Line, leg, Mathf.Lerp(start, end, i / (float)blocks), Mathf.Lerp(start, end, (i + 1) / (float)blocks), false,
                    (p, w) => p.At(-w - Ditch, 0.14f), (p, w) => p.At(-w, 0.04f));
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

        // ---- models standing on it, drawn and hit as part of the leg

        sealed class Shape
        {
            public Vector3[] vertices;
            public Color[] colors;
            public int[] triangles;
            public Bounds bounds;
        }

        static readonly Dictionary<string, Shape> shapes = new();

        static Shape Model(string name)
        {
            if (shapes.TryGetValue(name, out var shape) && shape != null) return shape;
            var piece = LavaLook.Instance ? LavaLook.Instance.Piece(name) : null;
            if (!piece) return null;
            var mesh = piece.sharedMesh;
            return shapes[name] = new Shape { vertices = mesh.vertices, colors = mesh.colors, triangles = mesh.triangles, bounds = mesh.bounds };
        }

        static void Stand(Builder into, Shape shape, Vector3 at, Quaternion turned, Vector3 size)
        {
            int first = into.vertices.Count;
            for (int i = 0; i < shape.vertices.Length; i++) into.Add(at + turned * Vector3.Scale(shape.vertices[i], size), shape.colors.Length > 0 ? shape.colors[i] : Dark);
            foreach (int corner in shape.triangles) into.triangles[Rock].Add(first + corner);
        }

        // clusters of basalt columns against the foot of this leg's rock, beside the road a lap below
        static void Pipes(int seed, int leg, Builder seen, Builder hard)
        {
            const float every = 16f;
            int below = leg - LavaClimbPath.LegsPerLap, slots = Mathf.FloorToInt(LavaClimbPath.Length(below) / every);
            for (int i = 0; i < slots; i++)
            {
                if (Hash(leg, i, 61) > 0.66f) continue;
                var shape = Model("Pipes" + Mathf.Min(2, Mathf.FloorToInt(Hash(leg, i, 67) * 3f)));
                if (shape == null) return;
                float u = (i + 0.3f + 0.4f * Hash(leg, i, 71)) * every, size = Mathf.Lerp(0.95f, 1.6f, Hash(leg, i, 73));
                var spot = LavaClimbPath.OnLeg(below, u);
                var outward = Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized;
                var at = spot.At(-Wide(seed, below, u) - Ditch) - outward * 0.05f;
                // the export leaves a model's front on +z
                var turned = Quaternion.LookRotation(outward);
                Stand(seen, shape, at, turned, Vector3.one * size);
                // solid: its flat front and two sides, low enough that no car gets over them
                float half = shape.bounds.extents.x * size * 0.9f, high = shape.bounds.max.y * size * 0.5f;
                Vector3 along = turned * Vector3.right * half, up = Vector3.up * high, down = Vector3.down * 1.5f, back = outward * -2f;
                Vector3 a = at - along + down, b = at + along + down, c = at - along + up, d = at + along + up;
                void Wall(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
                {
                    hard.Face(p, q, r);
                    hard.Face(q, s, r);
                }
                Wall(a, b, c, d);
                Wall(b, b + back, d, d + back);
                Wall(a + back, a, c + back, c);
                Wall(c, d, c + back, d + back);
            }
        }

        // a bridge of rock over the road where the leg starts
        static void Arch(int seed, int leg, Builder seen, Builder hard)
        {
            if (!LavaClimbPath.Arch(seed, leg) || Model("Arch") is not { } shape) return;
            var spot = LavaClimbPath.OnLeg(leg, 0f);
            var turned = Quaternion.LookRotation(-Vector3.ProjectOnPlane(spot.forward, Vector3.up));
            var size = new Vector3((Wide(seed, leg, 0f) + 1f) / 7f, 1f, 1f);
            Stand(seen, shape, spot.middle, turned, size);
            Stand(hard, shape, spot.middle, turned, size);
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
    }
}
