using System;
using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A leg of a <see cref="LavaTrack"/> as triangles: road, what is on it, and the ground beside it. Touches nothing of Unity's but its maths, so a leg can be
    /// worked out on another thread (<see cref="Leg"/>) and put into meshes afterwards. Neighbouring legs meet: everything comes from places along the road.</summary>
    public sealed class LavaTrackShape
    {
        // the look's submeshes
        public const int Road = 0, Rock = 1, Line = 2, Red = 3, Open = 4, Lava = 5, Timber = 6, Iron = 7;
        /// <summary>From here on the recipe's own paints, in their order: the bridge's boards and the dark under them first.</summary>
        public const int Painted = 6;

        /// <summary>A model's own copy, to be worked into a leg on any thread.</summary>
        public sealed class Model
        {
            public Vector3[] vertices;
            public Color[] colors;
            /// <summary>The falls' second map, where there is lava or flame on it.</summary>
            public Vector2[] run;
            public List<(int part, int[] triangles)> parts = new();
        }

        public struct Plank
        {
            public Pose pose;
            public float wide;
        }

        public readonly List<Vector3> vertices = new(), solid = new();
        public readonly List<Color> colors = new();
        public readonly List<Vector2> metres = new(), run = new();
        public readonly List<int>[] triangles;
        public readonly List<int> solidTriangles = new();
        public readonly List<Pose> rails = new();
        public readonly List<Plank> planks = new();

        const float Station = 5f, Tuck = 0.5f, RiverDown = 23.5f, HoleDeep = 3f, MeltDown = 2.1f, IslandStep = 2.5f, BoardLong = 0.5f;
        public const float RailLong = 4f, PlankLong = 4f, StreamHalf = 11f, FallHalf = 3.6f;

        readonly LavaTrack track;
        readonly LavaRecipe look;
        readonly IReadOnlyDictionary<string, Model> models;

        LavaTrackShape(LavaTrack track, IReadOnlyDictionary<string, Model> models)
        {
            this.track = track;
            this.models = models;
            look = track.recipe;
            triangles = new List<int>[Painted + look.paints.Length];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = new List<int>();
        }

        /// <summary>The road it is a leg of.</summary>
        public LavaTrack Of => track;

        /// <summary>Into what is seen and what is hit; on the game's own thread.</summary>
        public void Into(Mesh seen, Mesh hard)
        {
            seen.Clear();
            seen.indexFormat = vertices.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            seen.SetVertices(vertices);
            seen.SetColors(colors);
            seen.SetUVs(0, metres);
            seen.SetUVs(1, run);
            seen.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) seen.SetTriangles(triangles[i], i);
            seen.RecalculateNormals();
            hard.Clear();
            hard.indexFormat = solid.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            hard.SetVertices(solid);
            hard.SetTriangles(solidTriangles, 0);
        }

        public static LavaTrackShape Leg(LavaTrack track, int leg, IReadOnlyDictionary<string, Model> models)
        {
            var shape = new LavaTrackShape(track, models);
            float from = LavaTrack.LegStart(leg), to = from + LavaTrack.LegLong;
            shape.Roads(from, to);
            shape.Holes(from, to);
            shape.Lines(from, to);
            foreach (int side in new[] { 1, -1 }) shape.Beside(from, to, side);
            foreach (var it in track.stretches)
            {
                if (it.to < from || it.from > to) continue;
                if (it.kind == LavaEvent.Fork) shape.Ridge(it, from, to);
                if (it.kind == LavaEvent.Tunnel) shape.Tunnel(it, from, to);
                if (it.kind == LavaEvent.Bridge) shape.Bridge(it, from, to);
            }
            shape.Rails(from, to);
            shape.Dress(from, to);
            return shape;
        }

        // ---- small things

        int Add(Vector3 at, Color color, Vector2 along = default, Vector2 road = default)
        {
            vertices.Add(at);
            colors.Add(color);
            run.Add(along);
            metres.Add(road);
            return vertices.Count - 1;
        }

        void Hard(Vector3 a, Vector3 b, Vector3 c)
        {
            solidTriangles.Add(solid.Count);
            solidTriangles.Add(solid.Count + 1);
            solidTriangles.Add(solid.Count + 2);
            solid.Add(a);
            solid.Add(b);
            solid.Add(c);
        }

        // three corners of rock of their own, turned to face a place
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 toward, bool hard, float heatA = 0f, float heatB = 0f, float heatC = 0f)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), toward - a) < 0f)
            {
                (b, c) = (c, b);
                (heatB, heatC) = (heatC, heatB);
            }
            var tone = Tone((a + b + c) / 3f);
            var into = triangles[Rock];
            into.Add(Add(a, new Color(tone.r, tone.g, tone.b, heatA)));
            into.Add(Add(b, new Color(tone.r, tone.g, tone.b, heatB)));
            into.Add(Add(c, new Color(tone.r, tone.g, tone.b, heatC)));
            if (hard) Hard(a, b, c);
        }

        // a piece of ground, its top up however steep: a, b along the road, c, d further out on this side
        void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int side, bool hard, float heatAb, float heatCd)
        {
            void Tri(Vector3 p, Vector3 q, Vector3 r, float heatP, float heatQ, float heatR)
            {
                if (side > 0) (q, r, heatQ, heatR) = (r, q, heatR, heatQ);
                Face(p, q, r, p + Vector3.Cross(q - p, r - p), hard, heatP, heatQ, heatR);
            }
            if ((a - d).sqrMagnitude < (b - c).sqrMagnitude)
            {
                Tri(a, b, d, heatAb, heatAb, heatCd);
                Tri(a, d, c, heatAb, heatCd, heatCd);
            }
            else
            {
                Tri(a, b, c, heatAb, heatAb, heatCd);
                Tri(b, d, c, heatAb, heatCd, heatCd);
            }
        }

        // a, b along one edge, c, d along the other the same way
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward, bool hard, float heatAb = 0f, float heatCd = 0f)
        {
            if ((a - d).sqrMagnitude < (b - c).sqrMagnitude)
            {
                Face(a, b, d, toward, hard, heatAb, heatAb, heatCd);
                Face(a, d, c, toward, hard, heatAb, heatCd, heatCd);
            }
            else
            {
                Face(a, b, c, toward, hard, heatAb, heatAb, heatCd);
                Face(b, d, c, toward, hard, heatAb, heatCd, heatCd);
            }
        }

        Color Tone(Vector3 at)
        {
            float patch = LavaClimbShape.Noise(at * 0.045f + Vector3.one * 30f);
            var tone = Color.Lerp(look.rock, look.rockLight, Mathf.InverseLerp(0.45f, 0.8f, patch));
            tone = Color.Lerp(tone, look.rockDark, Mathf.InverseLerp(0.5f, 0.2f, patch) * 0.7f);
            return tone * Mathf.Lerp(0.92f, 1.08f, LavaClimbShape.Hash(Mathf.RoundToInt(at.x * 9f), Mathf.RoundToInt(at.y * 9f), Mathf.RoundToInt(at.z * 9f)));
        }

        static int Steps(float from, float to, float step) => Mathf.Max(1, Mathf.CeilToInt((to - from) / step - 0.01f));

        // a strip along the road, its top up; a and b: metres out, b the further
        void Strip(int part, float from, float to, float step, Func<float, float> a, Func<float, float> b, Func<float, float> over, bool hard)
        {
            if (to - from < 0.01f) return;
            int steps = Steps(from, to, step), first = vertices.Count;
            Vector3 lastA = default, lastB = default;
            for (int i = 0; i <= steps; i++)
            {
                float s = Mathf.Lerp(from, to, i / (float)steps), outA = a(s), outB = b(s), w = track.HalfWidth(s), up = over(s);
                var spot = track.At(s);
                Vector3 pa = spot.At(outA, up), pb = spot.At(outB, up);
                Add(pa, default, new Vector2(Mathf.InverseLerp(-w, w, outA), 0f), new Vector2(outA, s));
                Add(pb, default, new Vector2(Mathf.InverseLerp(-w, w, outB), 0f), new Vector2(outB, s));
                if (i > 0)
                {
                    int v = first + i * 2 - 2;
                    triangles[part].AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
                    if (hard)
                    {
                        Hard(lastA, lastB, pa);
                        Hard(lastB, pb, pa);
                    }
                }
                lastA = pa;
                lastB = pb;
            }
        }

        static float Flat(float _) => 0f;
        static float Paint(float _) => 0.03f;

        float Edge(float s) => track.HalfWidth(s) + LavaTrack.Ditch;

        // ---- the road, cut where there is none

        void Roads(float from, float to)
        {
            var cuts = new List<float> { from, to };
            foreach (var hole in track.holes)
                foreach (float at in new[] { hole.from, hole.to })
                    if (at > from && at < to) cuts.Add(at);
            cuts.Sort();
            for (int i = 0; i + 1 < cuts.Count; i++)
            {
                float a = cuts[i], b = cuts[i + 1], middle = (a + b) * 0.5f;
                if (b - a < 0.01f) continue;
                // what is left between the holes here
                float left = float.MinValue, right = float.MaxValue;
                bool planked = false;
                foreach (var hole in track.holes)
                {
                    if (middle < hole.from || middle > hole.to) continue;
                    planked |= hole.planks;
                    if (hole.b >= 20f) right = Mathf.Min(right, hole.a);
                    else if (hole.a <= -20f) left = Mathf.Max(left, hole.b);
                }
                float Left(float s) => Mathf.Max(left, -Edge(s) - Tuck);
                float Right(float s) => Mathf.Min(right, Edge(s) + Tuck);
                if (planked)
                {
                    // boards, the dark between them a floor just under
                    Strip(Iron, a, b, 2.5f, Left, Right, _ => -0.04f, true);
                    // counted along the whole road, so a join between legs is a gap like any other
                    for (int n = Mathf.FloorToInt(a / BoardLong); n * BoardLong < b; n++)
                    {
                        float p = Mathf.Max(a, n * BoardLong), q = Mathf.Min(b, (n + 1) * BoardLong - 0.05f), lift = LavaClimbShape.Hash(n, 3, 1) * 0.015f;
                        if (q - p > 0.1f) Strip(Timber, p, q, 1f, Left, Right, _ => lift, false);
                    }
                    continue;
                }
                const int across = 5;
                for (int n = 0; n < across; n++)
                {
                    float p = n / (float)across, q = (n + 1f) / across;
                    // legs run a hair into each other
                    Strip(Road, a, b + (b >= to ? 0.05f : 0f), 1.25f, s => Mathf.Lerp(Left(s), Right(s), p), s => Mathf.Lerp(Left(s), Right(s), q), Flat, true);
                }
            }
        }

        void Holes(float from, float to)
        {
            foreach (var hole in track.holes)
            {
                if (hole.planks)
                {
                    Planks(hole, from, to);
                    continue;
                }
                if (hole.from < from || hole.from >= to) continue;
                float w = Edge(hole.from) + Tuck, a = Mathf.Max(hole.a, -w), b = Mathf.Min(hole.b, w);
                Vector3 P(float s, float o, float over) => track.At(s).At(o, over);
                float middle = (hole.from + hole.to) * 0.5f;
                var inside = P(middle, (a + b) * 0.5f, -1f);
                const int cuts = 5;
                for (int i = 0; i < cuts; i++)
                {
                    float p = Mathf.Lerp(a, b, i / (float)cuts), q = Mathf.Lerp(a, b, (i + 1f) / cuts);
                    Quad(P(hole.from, p, 0f), P(hole.from, q, 0f), P(hole.from + 0.5f, p, -HoleDeep), P(hole.from + 0.5f, q, -HoleDeep), inside, true, 0f, 1f);
                    Quad(P(hole.to, p, 0f), P(hole.to, q, 0f), P(hole.to - 0.5f, p, -HoleDeep), P(hole.to - 0.5f, q, -HoleDeep), inside, true, 0f, 1f);
                }
                foreach (float o in new[] { a, b })
                    for (int i = 0; i < 2; i++)
                    {
                        float p = Mathf.Lerp(hole.from, hole.to, i / 2f), q = Mathf.Lerp(hole.from, hole.to, (i + 1f) / 2f);
                        Quad(P(p, o, 0f), P(q, o, 0f), P(p, o, -HoleDeep), P(q, o, -HoleDeep), inside, true, 0f, 1f);
                    }
                Melt(hole.from, hole.to, _ => a, _ => b, -MeltDown);

                // the ramp up to it, orange at its sides, and orange along the hole
                float ka = a + 0.5f, kb = b - 0.5f;
                if (hole.a <= -20f) ka = Mathf.Max(ka, -track.HalfWidth(hole.from) + 0.2f);
                else kb = Mathf.Min(kb, track.HalfWidth(hole.from) - 0.2f);
                float start = hole.from - LavaTrack.KickLong;
                float Kick(float s) => LavaTrack.KickHigh * Mathf.Pow(Mathf.InverseLerp(start, hole.from, s), 1.4f);
                float Painted(float s) => Kick(s) + 0.03f;
                Strip(Road, start, hole.from, 1.5f, _ => ka, _ => kb, Kick, true);
                Strip(Open, start, hole.from, 1.5f, _ => ka, _ => ka + 0.45f, Painted, false);
                Strip(Open, start, hole.from, 1.5f, _ => kb - 0.45f, _ => kb, Painted, false);
                // two broad arrows on it
                float centre = (ka + kb) * 0.5f, arm = Mathf.Min(1.9f, (kb - ka) * 0.32f);
                foreach (float tip in new[] { start + 5f, start + 7.8f })
                    foreach (int side in new[] { 1, -1 })
                    {
                        int v = vertices.Count;
                        void Q(float s, float o) => Add(track.At(s).At(centre + o * side, Painted(s)), default);
                        Q(tip, 0f);
                        Q(tip - 1.1f, 0f);
                        Q(tip - 1.7f, arm);
                        Q(tip - 2.8f, arm);
                        triangles[Open].AddRange(side > 0 ? new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 } : new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
                    }
                for (int i = 0; i < 6; i++)
                    foreach (float o in new[] { ka, kb })
                    {
                        float p = Mathf.Lerp(start, hole.from, i / 6f), q = Mathf.Lerp(start, hole.from, (i + 1f) / 6f);
                        Quad(P(p, o, Kick(p)), P(q, o, Kick(q)), P(p, o, -0.05f), P(q, o, -0.05f), P(p, o > centre ? o + 5f : o - 5f, 0f), true);
                    }
                Quad(P(hole.from, ka, LavaTrack.KickHigh), P(hole.from, kb, LavaTrack.KickHigh), P(hole.from, ka, 0f), P(hole.from, kb, 0f), inside, true);
                float line = hole.b >= 20f ? a : b, towards = hole.b >= 20f ? -1f : 1f;
                Strip(Open, hole.from - 2f, hole.to + 2f, 1.25f, _ => Mathf.Min(line, line + towards * 0.4f), _ => Mathf.Max(line, line + towards * 0.4f), Paint, false);
            }
        }

        // lava lying along the road: the falls' own shader, so x -1..1 across and metres run
        void Melt(float from, float to, Func<float, float> a, Func<float, float> b, float over)
        {
            int steps = Steps(from, to, Station), first = vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                float s = Mathf.Lerp(from, to, i / (float)steps);
                var spot = track.At(s);
                Vector3 outward = Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized, middle = spot.middle + Vector3.up * over;
                // it runs down the canyon, against the road
                Add(middle + outward * a(s), default, new Vector2(-1f, -s));
                Add(middle + outward * b(s), default, new Vector2(1f, -s));
            }
            for (int i = 0; i < steps; i++)
            {
                int v = first + i * 2;
                triangles[Lava].AddRange(new[] { v, v + 1, v + 2, v + 1, v + 3, v + 2 });
            }
        }

        void Planks(LavaTrack.Hole hole, float from, float to)
        {
            int count = Mathf.RoundToInt((hole.to - hole.from) / PlankLong);
            float each = (hole.to - hole.from) / count;
            for (int i = 0; i < count; i++)
            {
                float s = hole.from + (i + 0.5f) * each;
                if (s < from || s >= to) continue;
                float w = Edge(s), a = Mathf.Max(hole.a, -w), b = Mathf.Min(hole.b, w);
                var spot = track.At(s);
                planks.Add(new Plank { pose = new Pose(spot.At((a + b) * 0.5f), Quaternion.LookRotation(spot.forward, spot.up)), wide = b - a - 0.06f });
            }
        }

        void Lines(float from, float to)
        {
            // the edge of the road, not over a hole or a bridge's planks
            bool Gone(float s, float o)
            {
                foreach (var hole in track.holes)
                    if (s > hole.from - 0.01f && s < hole.to + 0.01f && o > hole.a && o < hole.b) return true;
                return false;
            }
            const float each = 2.5f;
            foreach (int side in new[] { 1, -1 })
            {
                float start = from;
                int part = -1;
                for (float s = from; s <= to + 0.01f; s += each)
                {
                    float middle = s + each * 0.5f;
                    int here = s >= to - 0.01f || Gone(middle, side * (track.HalfWidth(middle) - 0.2f)) ? -1 : Unguarded(middle, side) ? Open : Line;
                    if (here == part) continue;
                    if (part >= 0)
                    {
                        float wide = part == Open ? 0.6f : 0.3f;
                        float Near(float u) => track.HalfWidth(u) - wide;
                        float Out(float u) => track.HalfWidth(u);
                        if (side > 0) Strip(part, start, s, each, Near, Out, Paint, false);
                        else Strip(part, start, s, each, u => -Out(u), u => -Near(u), Paint, false);
                    }
                    part = here;
                    start = s;
                }
            }
            for (float s = from + 3f; s < to; s += 9.23f)
            {
                if (s + 3f > to || track.Slim(s) > 0f || track.Slim(s + 3f) > 0f || !track.MayLand(s) || !track.MayLand(s + 3f)) continue;
                Strip(Line, s, s + 3f, 1.5f, _ => -0.11f, _ => 0.11f, Paint, false);
            }
            // red and white blocks on the inside of the corners
            int block = 0;
            for (float s = from; s < to - 0.01f; s += 1.5f, block++)
            {
                float k = track.Curve(s + 0.75f);
                if (Mathf.Abs(k) < 0.009f) continue;
                if (k > 0f) Strip((block & 1) == 0 ? Red : Line, s, s + 1.5f, 1.5f, u => -Edge(u), u => -track.HalfWidth(u), _ => 0.05f, false);
                else Strip((block & 1) == 0 ? Red : Line, s, s + 1.5f, 1.5f, u => track.HalfWidth(u), Edge, _ => 0.05f, false);
            }
        }

        bool Unguarded(float s, int side) => track.Open(s, side) > 0.35f && track.Bare(s, side);

        void Rails(float from, float to)
        {
            for (float s = from; s < to - 0.01f; s += RailLong)
                foreach (int side in new[] { 1, -1 })
                {
                    float middle = s + RailLong * 0.5f;
                    if (track.Open(middle, side) < 0.35f || track.Bare(middle, side) || track.On(middle, LavaEvent.Bridge) != null) continue;
                    bool gone = false;
                    foreach (var hole in track.holes)
                        gone |= s + RailLong > hole.from && s < hole.to && (side > 0 ? hole.b >= 20f : hole.a <= -20f);
                    if (gone) continue;
                    Vector3 At(float u) => track.At(u).At(side * (track.HalfWidth(u) + 0.4f));
                    Vector3 a = At(s), b = At(s + RailLong);
                    rails.Add(new Pose((a + b) * 0.5f, Quaternion.LookRotation(b - a, track.At(middle).up)));
                }
        }

        // ---- the ground beside it

        // how far the rock stands out at a place, 0..1
        static float Rough(Vector3 at) => Mathf.Clamp01(LavaClimbShape.Noise(new Vector3(at.x / 13f, at.y / 34f, at.z / 13f)) * 0.75f + LavaClimbShape.Noise(at / 5f + Vector3.one * 20f) * 0.35f);

        Vector3 Ground(float s, int side, int row)
        {
            var spot = track.At(s);
            var outward = Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized * side;
            float edge = Edge(s), down = Mathf.SmoothStep(0f, 1f, track.Open(s, side)), room = track.Reach(s, side) - edge - 0.5f;
            var foot = spot.At(side * edge);
            Vector2 wall = look.wall[row], drop = look.drop[row];
            if (look.wallVaries) wall.y *= look.wallHigh * Mathf.Lerp(0.72f, 1.3f, LavaClimbShape.Noise(new Vector3(s / 70f, side * 9f, track.seed % 97)));
            if (look.streets) wall.x = drop.x = Mathf.Min(drop.x, Mathf.Max(0.7f, room) + row * 0.001f);
            else
            {
                wall.x *= Mathf.Clamp(room / look.wall[^2].x, 0.12f, 1f);
                drop.x *= Mathf.Clamp(room / look.drop[^2].x, 0.12f, 1f);
            }
            var at2 = Vector2.Lerp(wall, drop, down);
            var at = foot + outward * at2.x + Vector3.up * at2.y;
            if (row == 0 || look.rough <= 0f) return at;
            // back into the rock only: never out over the road
            float deep = row is 3 or 6 or >= 9 ? 0.6f : 2.2f;
            at += outward * (Rough(at) * deep * Mathf.Clamp01(room / 14f) * (row == 1 ? 0.4f : 1f) * look.rough);
            if (row >= 8) at.y += (LavaClimbShape.Noise(at / 9f) - 0.5f) * 6f;
            return at;
        }

        void Beside(float from, float to, int side)
        {
            var cuts = new List<float>();
            int count = Mathf.RoundToInt((to - from) / Station);
            for (int i = 0; i <= count; i++) cuts.Add(from + i * Station);
            foreach (var it in track.stretches)
                if (it.kind == LavaEvent.Bridge)
                    foreach (float at in new[] { it.from, it.to })
                        if (at > from + 0.05f && at < to - 0.05f) cuts.Add(at);
            cuts.Sort();
            int rows = look.wall.Length;
            var last = new Vector3[rows];
            var here = new Vector3[rows];
            for (int i = 0; i < cuts.Count; i++)
            {
                float s = cuts[i];
                for (int row = 0; row < rows; row++) here[row] = Ground(s, side, row);
                if (i > 0 && s - cuts[i - 1] > 0.02f)
                {
                    float middle = (s + cuts[i - 1]) * 0.5f, down = track.Open(middle, side);
                    bool bridge = track.On(middle, LavaEvent.Bridge) != null;
                    for (int row = 0; row + 1 < rows; row++)
                    {
                        // under a bridge the canyon goes through
                        if (bridge && row < 5) continue;
                        float heat = down * (row == 4 ? 0.8f : row == 5 ? 0.8f : 0f), next = down * (row is 3 or 4 ? 0.8f : 0f);
                        Sheet(last[row], here[row], last[row + 1], here[row + 1], side, row < 5 || row == 5 && down > 0.5f, heat, next);
                    }
                }
                (last, here) = (here, last);
            }
            // the river, where there is any drop at all
            float start = float.NaN;
            for (float s = from; s <= to + 0.01f; s += Station)
            {
                bool wet = s < to - 0.01f && (look.streets || track.Open(s, side) > 0.03f || track.Open(s + Station, side) > 0.03f);
                if (wet && float.IsNaN(start)) start = s;
                if (wet || float.IsNaN(start)) continue;
                float Near(float u) => side * (track.On(u, LavaEvent.Bridge) != null ? 0f : Edge(u) + 1f);
                float Beyond(float u) => side * (Edge(u) + Mathf.Min(29f, 29f * Mathf.Clamp01((track.Reach(u, side) - Edge(u)) / look.drop[^2].x)));
                if (side > 0) Melt(start, s, Near, Beyond, -RiverDown);
                else Melt(start, s, Beyond, Near, -RiverDown);
                start = float.NaN;
            }
        }

        // ---- what stands on the road

        // the ridge that parts it, red and white round its foot; between streets a low wall with a crash cushion at its end
        void Ridge(LavaTrack.Stretch it, float from, float to)
        {
            float High(float s) => look.streets ? 1.15f : track.Island(s) * Mathf.Lerp(1.3f, 2.6f, LavaClimbShape.Noise(new Vector3(s / 9f, 3f, track.seed % 89)));
            // out across the ridge and up, as shares
            var section = look.streets ? new Vector2[] { new(-1f, -0.05f), new(-0.93f, 0.35f), new(-0.86f, 1f), new(0.86f, 1f), new(0.93f, 0.35f), new(1f, -0.05f) } : new Vector2[] { new(-1f, -0.05f), new(-0.8f, 0.62f), new(-0.35f, 1f), new(0.4f, 0.93f), new(0.85f, 0.5f), new(1f, -0.05f) };
            // the low wall has blunt ends, the first of them inside its cushion
            float blunt = look.streets ? LavaTrack.ForksIn + 0.7f : 0f, first = it.from + blunt, last = it.to - blunt;
            int n = Steps(first, last, IslandStep);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(first, last, i / (float)n), b = Mathf.Lerp(first, last, (i + 1f) / n);
                if (a < from || a >= to || track.Island(a) <= 0f && track.Island(b) <= 0f) continue;
                Vector3 P(float s, Vector2 q)
                {
                    float wide = track.Island(s);
                    var at = track.At(s).At(q.x * wide, q.y > 0f ? q.y * High(s) : -0.05f);
                    return q.y > 0f && !look.streets ? at + new Vector3(LavaClimbShape.Noise(at / 2f) - 0.5f, LavaClimbShape.Noise(at / 3f + Vector3.one * 7f) - 0.5f, 0f) * Mathf.Min(0.8f, wide * 0.4f) : at;
                }
                var inside = track.At((a + b) * 0.5f).At(0f, 0.2f);
                for (int k = 0; k + 1 < section.Length; k++)
                {
                    Vector3 p = P(a, section[k]), q = P(b, section[k]), r = P(a, section[k + 1]), t = P(b, section[k + 1]);
                    // away from its own middle
                    Quad(p, q, r, t, (p + q + r + t) * 0.5f - inside, true, k == 0 ? 0.5f : 0f, k == section.Length - 2 ? 0.5f : 0f);
                }
                if (!look.streets || i > 0 && i < n - 1) continue;
                float end = i == 0 ? a : b;
                for (int k = 0; k < 2; k++)
                    Quad(P(end, section[k]), P(end, section[5 - k]), P(end, section[k + 1]), P(end, section[4 - k]), track.At(end).At(0f, 0.5f) - inside, true, 0f, 0f);
            }
            float nose = it.from + LavaTrack.ForksIn + 1.9f;
            if (look.nose != null && nose >= from && nose < to) Stand(look.nose, nose, 0f, 0f, Vector3.one);
            for (int k = 0; k * 1.5f < it.to - it.from; k++)
            {
                float a = it.from + k * 1.5f, b = Mathf.Min(it.to, a + 1.5f);
                if (a < from || a >= to || track.Island(a) <= 0f || track.Island(b) <= 0f) continue;
                foreach (int side in new[] { 1, -1 })
                {
                    if (Over(a, side * (track.Island(a) + 0.4f)) || Over(b, side * (track.Island(b) + 0.4f))) continue;
                    if (side > 0) Strip((k & 1) == 0 ? Red : Line, a, b, 1.5f, u => track.Island(u) - 0.1f, u => track.Island(u) + 0.55f, _ => 0.05f, false);
                    else Strip((k & 1) == 0 ? Red : Line, a, b, 1.5f, u => -track.Island(u) - 0.55f, u => -track.Island(u) + 0.1f, _ => 0.05f, false);
                }
            }
        }

        bool Over(float s, float o)
        {
            foreach (var hole in track.holes)
                if (s >= hole.from && s <= hole.to && o > hole.a && o < hole.b) return true;
            return false;
        }

        // the vault's ring, from one foot over to the other; grown: the rock round it
        Vector3 Ring(float s, float share, float grown)
        {
            var spot = track.At(s);
            float a = share * Mathf.PI, wide = Edge(s) + 0.5f + grown, high = 8.6f + grown * 0.9f;
            var outward = Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized;
            // upright at the feet
            float x = Mathf.Cos(a), y = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a)), 0.72f);
            var at = spot.middle + outward * (x * wide) + Vector3.up * (y * high - 0.6f);
            return share is 0f or 1f ? at : at + (at - spot.middle).normalized * ((LavaClimbShape.Noise(at / 3.4f) - 0.2f) * 1.5f);
        }

        void Tunnel(LavaTrack.Stretch it, float from, float to)
        {
            const int around = 10;
            const float shell = 11f;
            if (look.gate != null)
            {
                Gates(it, from, to);
                return;
            }
            int n = Steps(it.from, it.to, 4f);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(it.from, it.to, i / (float)n), b = Mathf.Lerp(it.from, it.to, (i + 1f) / n);
                if (a < from || a >= to) continue;
                var middle = track.At((a + b) * 0.5f).At(0f, 3f);
                // lava shows through its walls every so often
                float Glow(int k) => LavaClimbShape.Hash(Mathf.RoundToInt(a), k, track.seed % 83) < 0.16f ? 0.9f : 0.12f;
                for (int k = 0; k < around; k++)
                {
                    float p = k / (float)around, q = (k + 1f) / around;
                    Quad(Ring(a, p, 0f), Ring(b, p, 0f), Ring(a, q, 0f), Ring(b, q, 0f), middle, k < 3 || k >= around - 3, Glow(k), Glow(k + 1));
                    if (k > 0 && k < around - 1) Quad(Ring(a, p, shell), Ring(b, p, shell), Ring(a, q, shell), Ring(b, q, shell), (Ring(a, p, shell) - middle) * 3f + middle, false);
                }
            }
            foreach (var (s, ahead) in new[] { (it.from, -20f), (it.to, 20f) })
            {
                if (s < from || s >= to) continue;
                var toward = track.At(s + ahead).At(0f, 6f);
                for (int k = 0; k < around; k++)
                {
                    float p = k / (float)around, q = (k + 1f) / around;
                    // in two rings, the inner one leaning back
                    float lean = Mathf.Sign(ahead) * -1.6f;
                    Quad(Ring(s, p, 0f), Ring(s, q, 0f), Ring(s + lean, p, 3.5f), Ring(s + lean, q, 3.5f), toward, false, 0.35f, 0f);
                    Quad(Ring(s + lean, p, 3.5f), Ring(s + lean, q, 3.5f), Ring(s, p, shell), Ring(s, q, shell), toward, false);
                }
            }
            for (float s = it.from + 1.2f; s < it.to; s += 9f)
                if (s >= from && s < to) Stand(look.frame, s, 0f, 0f, new Vector3((Edge(s) + 0.1f) / 6f, 1f, 1f));
        }

        // through the foot of a block: the model's inside is what is seen, two plain walls and a ceiling what is hit
        void Gates(LavaTrack.Stretch it, float from, float to)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((it.to - it.from) / 24f));
            float each = (it.to - it.from) / count;
            for (int i = 0; i < count; i++)
            {
                float s = it.from + (i + 0.5f) * each, wide = Edge(s) / 6.8f;
                if (s < from || s >= to) continue;
                Stand(look.gate, s, 0f, 0f, new Vector3(wide, 1f, each / 24f));
                Vector3 P(float at, float x, float y) => track.At(at).At(x * wide * 6.9f, y);
                float a = s - each * 0.5f, b = s + each * 0.5f;
                foreach (int side in new[] { 1, -1 })
                {
                    Slab(P(a, side, 0f), P(b, side, 0f), P(a, side, 8.5f), P(b, side, 8.5f), track.At(s).At(0f, 3f));
                }
            }
        }

        // seen by nobody: only hit
        void Slab(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 toward)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), toward - a) < 0f) (a, b, c, d) = (b, a, d, c);
            Hard(a, b, c);
            Hard(b, d, c);
        }

        void Bridge(LavaTrack.Stretch it, float from, float to)
        {
            // the two banks, down to the river
            foreach (var (s, way) in new[] { (it.from, 1f), (it.to, -1f) })
            {
                if (s < from || s >= to) continue;
                var spot = track.At(s);
                Vector3 forward = Vector3.ProjectOnPlane(spot.forward, Vector3.up).normalized * way, toward = spot.middle + forward * 50f;
                const int across = 5, down = 4;
                Vector3 P(int i, int k)
                {
                    float w = Edge(s) + 0.02f;
                    // its sides meet the drops' own rock
                    var drop = look.drop[k];
                    float o = Mathf.Lerp(-1f, 1f, i / (float)across) * (w + (k == 0 ? 0f : drop.x * 0.9f));
                    var at = spot.At(0f) + Vector3.ProjectOnPlane(spot.outward, Vector3.up).normalized * o + Vector3.up * (k == 0 ? -0.02f : drop.y);
                    if (k == 0) at = spot.At(o);
                    return k == 0 ? at : at - forward * (Rough(at) * 1.8f) + forward * (k * 0.35f);
                }
                for (int k = 0; k < down; k++)
                    for (int i = 0; i < across; i++) Quad(P(i, k), P(i + 1, k), P(i, k + 1), P(i + 1, k + 1), toward, k < 2, 0f, k == down - 1 ? 0.8f : 0f);
            }
            int count = Mathf.Max(2, Mathf.RoundToInt((it.to - it.from) / 11f));
            for (int i = 0; i < count; i++)
            {
                float s = Mathf.Lerp(it.from, it.to, (i + 0.5f) / count);
                if (s < from || s >= to) continue;
                // its beams lie along the deck
                var spot = track.At(s);
                Stand(look.trestle, spot.At(0f), Quaternion.LookRotation(spot.forward, spot.up), Vector3.one);
            }
            // beams under the deck's two edges, and the orange line where the planks begin
            foreach (int side in new[] { 1, -1 })
            {
                float a = Mathf.Max(it.from, from), b = Mathf.Min(it.to, to);
                if (b <= a) continue;
                Strip(Open, a, b, 4f, _ => side > 0 ? LavaTrack.BridgeHalf - 0.35f : -LavaTrack.BridgeHalf, _ => side > 0 ? LavaTrack.BridgeHalf : -LavaTrack.BridgeHalf + 0.35f, Paint, false);
            }
        }

        // ---- models worked in

        void Stand(string name, float s, float outBy, float yaw, Vector3 size, float over = 0f)
        {
            var spot = track.At(s);
            Stand(name, spot.At(outBy, over), Quaternion.LookRotation(Vector3.ProjectOnPlane(spot.forward, Vector3.up)) * Quaternion.Euler(0f, yaw, 0f), size);
        }

        void Stand(string name, Vector3 at, Quaternion turned, Vector3 size)
        {
            if (name == null || models == null || !models.TryGetValue(name, out var model)) return;
            int first = vertices.Count;
            for (int i = 0; i < model.vertices.Length; i++) Add(at + turned * Vector3.Scale(model.vertices[i], size), i < model.colors.Length ? model.colors[i] : look.rock,
                i < model.run.Length ? model.run[i] : default);
            foreach (var (part, corners) in model.parts)
                foreach (int corner in corners) triangles[part].Add(first + corner);
        }

        void Dress(float from, float to)
        {
            if (look.streets) Street(from, to);
            else Rocks(from, to);
            // boards on the outside of the sharp corners
            for (float s = from + 6f; s < to; s += 12f)
            {
                float k = track.Curve(s);
                if (Mathf.Abs(k) < 0.0155f) continue;
                int outside = k > 0f ? 1 : -1;
                // its face turned to the cars as they come
                Stand(outside > 0 ? "BoardR" : "BoardL", s, outside * (Edge(s) + 0.15f), outside > 0 ? 28f : -28f, Vector3.one);
            }
            foreach (var it in track.stretches)
            {
                float s = it.from + 9f;
                if (it.kind != LavaEvent.Tunnel || s < from || s >= to || track.Reach(s, it.side) < 30f) continue;
                Stand(look.landmark, Vector3.Lerp(Ground(s, it.side, 8), Ground(s, it.side, 9), 0.4f) + Vector3.down, Quaternion.LookRotation(Vector3.ProjectOnPlane(track.At(s).forward, Vector3.up)), Vector3.one);
            }
        }

        // which one of a few, by a draw of 0..1
        static string One(string[] of, float draw) => of[Mathf.Min(of.Length - 1, (int)(draw * of.Length))];

        Quaternion Facing(float s, int side) => Quaternion.LookRotation(Vector3.ProjectOnPlane(track.At(s).outward, Vector3.up) * side);

        void Rocks(float from, float to)
        {
            int slot = Mathf.RoundToInt(from / 20f);
            for (float s = from + 10f; s < to; s += 20f, slot++)
                foreach (int side in new[] { 1, -1 })
                {
                    float Draw(int of) => LavaClimbShape.Hash(slot, side + of, track.seed % 9973);
                    float draw = Draw(5), other = Draw(15), room = track.Reach(s, side) - Edge(s), open = track.Open(s, side);
                    if (track.On(s, LavaEvent.Tunnel) != null) continue;
                    if (look.foot.Length > 0 && open < 0.02f && track.On(s, LavaEvent.Fork) == null && Draw(25) < 0.6f)
                    {
                        string name = One(look.foot, Draw(35));
                        var spot = track.At(s);
                        float edge = Edge(s) + 0.3f;
                        Stand(name, spot.At(side * edge) + Vector3.down * 0.3f, Facing(s, side), Vector3.one * (0.85f + Draw(45) * 0.4f));
                        // a car does not drive into them
                        Slab(track.At(s - 3f).At(side * edge), track.At(s + 3f).At(side * edge), track.At(s - 3f).At(side * edge, 3f), track.At(s + 3f).At(side * edge, 3f), spot.At(0f, 1f));
                    }
                    if (room < 16f) continue;
                    if (open > 0.97f && Draw(55) < look.falls && track.On(s, LavaEvent.Bridge) == null) Fall(s, side);
                    // pillars on the ledges and on the rim, on the river's far side as well
                    if (look.stands.Length > 0 && draw < 0.5f)
                    {
                        bool low = look.onLedge && other < 0.5f && open < 0.05f;
                        var at = Vector3.Lerp(Ground(s, side, low ? 5 : 8), Ground(s, side, low ? 6 : 9), low ? 0.55f : 0.3f);
                        Stand(One(look.stands, other * 16f % 1f), at + Vector3.down * 0.6f, Quaternion.Euler(0f, other * 720f, 0f), Vector3.one * (low ? 0.75f + other * 0.4f : 1.3f + draw * 2f));
                    }
                    else if (look.camps.Length > 0 && draw > 0.86f && room > 40f)
                        Stand(One(look.camps, other), Vector3.Lerp(Ground(s, side, 8), Ground(s, side, 9), 0.35f) + Vector3.down * 0.1f, Facing(s, side) * Quaternion.Euler(0f, (Draw(65) - 0.5f) * 90f, 0f), Vector3.one * 1.25f);
                    if (look.hung.Length > 0)
                        for (int k = 0; k < 3; k++)
                        {
                            float at = s - 7f + k * 6.5f + Draw(75 + k) * 4f;
                            if (open > 0.02f && open < 0.97f || Draw(85 + k) > 0.7f) continue;
                            Stand(One(look.hung, Draw(95 + k)), Vector3.Lerp(Ground(at, side, open > 0.5f && look.drop[look.lip + 2].x < look.drop[look.lip + 1].x ? look.lip + 3 : look.lip), Ground(at, side, look.lip - 1), open > 0.5f ? 0f : 0.25f) + Vector3.up * 0.4f,
                                Facing(at, side), Vector3.one * (0.8f + Draw(105 + k) * 0.7f));
                        }
                    if (look.grown.Length > 0)
                        for (int k = 0; k < 2; k++)
                        {
                            if (Draw(115 + k) > look.grows) continue;
                            // over the cars on a wall, on the far bank over the river
                            int row = open > 0.5f ? 6 + (int)(Draw(125 + k) * 1.99f) : 2 + (int)(Draw(125 + k) * 1.99f);
                            float at = s - 5f + k * 9f, up = Draw(135 + k);
                            Vector3 a = Ground(at - 1.5f, side, row), b = Ground(at + 1.5f, side, row), c = Ground(at, side, row + 1), n = Vector3.Cross(b - a, c - a).normalized * (side > 0 ? -1f : 1f);
                            Stand(One(look.grown, Draw(145 + k)), Vector3.Lerp((a + b) * 0.5f, c, up), Quaternion.FromToRotation(Vector3.up, (n + Vector3.up * 0.5f).normalized) * Quaternion.Euler(0f, up * 720f, 0f),
                                Vector3.one * ((open > 0.5f ? 1.9f : 0.9f) + Draw(155 + k) * 0.8f));
                        }
                }
        }

        // lava over the far bank's edge, free down into the river
        void Fall(float s, int side)
        {
            const int across = 4, down = 7;
            const float wide = FallHalf;
            int first = vertices.Count, top = look.lip + 3;
            var foot = track.At(s);
            float low = foot.middle.y - RiverDown - 1f, run = 0f;
            for (int k = 0; k <= down; k++)
            {
                for (int i = 0; i <= across; i++)
                {
                    float share = i / (float)across * 2f - 1f, at = s + share * wide * (1f - 0.18f * Mathf.Min(1f, k / 3f));
                    var lip = Ground(at, side, top);
                    var back = -Vector3.ProjectOnPlane(track.At(at).outward, Vector3.up).normalized * side;
                    // over the edge, then down
                    var place = k == 0 ? Ground(at, side, top + 1) + Vector3.up * 0.3f : lip + back * (0.6f + 1.4f * Mathf.Sqrt(k / (float)down) + 0.7f * (1f - share * share));
                    if (k > 0) place.y = Mathf.Lerp(lip.y + 0.35f, low, (k - 1f) / (down - 1f));
                    if (i == 0 && k > 0) run += k == 1 ? 6f : (lip.y - low) / (down - 1f);
                    Add(place, default, new Vector2(share, run));
                }
            }
            for (int k = 0; k < down; k++)
                for (int i = 0; i < across; i++)
                {
                    int v = first + k * (across + 1) + i, w = v + across + 1;
                    triangles[Lava].AddRange(side > 0 ? new[] { v, v + 1, w, v + 1, w + 1, w } : new[] { v, w, v + 1, v + 1, w, w + 1 });
                }
            // the river heaped up and churned where it strikes
            const int round = 10;
            var middle = (vertices[first + down * (across + 1) + across / 2] + vertices[first + (down - 1) * (across + 1) + across / 2]) * 0.5f;
            middle.y = low + 1.1f;
            int heap = vertices.Count;
            Add(middle + Vector3.up * 1f, new Color(1f, 0f, 0f, 0f), default);
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < round; i++)
                {
                    float turn = i * Mathf.PI * 2f / round, far = ring * 3f + LavaClimbShape.Hash(i, ring, 7) * 0.9f;
                    var off = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * far;
                    Add(middle + off + Vector3.up * (ring == 1 ? 0.6f : -0.15f), new Color(ring == 1 ? 0.8f : 0f, 0f, 0f, 0f), new Vector2(off.x / StreamHalf, off.z));
                }
            for (int i = 0; i < round; i++)
            {
                int a = heap + 1 + i, b = heap + 1 + (i + 1) % round;
                triangles[Lava].AddRange(new[] { heap, a, b, a, a + round, b, b, a + round, b + round });
            }
        }

        // towers in their rows: right by the road where it has a wall, over the street where it has not; lamps over the road
        void Street(float from, float to)
        {
            const float plot = 24f, deep = 17f, front = 2.4f;
            int slot = Mathf.RoundToInt(from / plot);
            for (float s = from + plot * 0.5f; s < to; s += plot, slot++)
                foreach (int side in new[] { 1, -1 })
                {
                    float Draw(int of) => LavaClimbShape.Hash(slot, side + of, track.seed % 9973);
                    if (track.On(s, LavaEvent.Tunnel) is { } || track.On(s - plot * 0.8f, LavaEvent.Tunnel) is { } || track.On(s + plot * 0.8f, LavaEvent.Tunnel) is { }) continue;
                    bool beside = track.Open(s, side) < 0.2f && track.Open(s - 9f, side) < 0.2f && track.Open(s + 9f, side) < 0.2f;
                    float edge = Mathf.Max(Edge(s), Mathf.Max(Edge(s - 9f), Edge(s + 9f))), off = edge + (beside ? front : 28f), room = Mathf.Min(track.Reach(s, side), Mathf.Min(track.Reach(s - 9f, side), track.Reach(s + 9f, side)));
                    // the plots draw together inside a bend
                    if (room < off + deep || 1f + side * track.Curve(s) * off < 0.84f) continue;
                    var at = track.At(s).At(0f) + Vector3.ProjectOnPlane(track.At(s).outward, Vector3.up).normalized * (side * off);
                    Stand(One(look.towers, Draw(5)), at + Vector3.down * (Draw(15) * 14f), Facing(s, side), new Vector3(beside ? 1f : 1.12f, 1f + Draw(25) * 0.25f, 1f));
                }
            for (float s = from + 20f; s < to; s += 40f)
            {
                int side = Mathf.RoundToInt((s - 20f) / 40f) % 2 == 0 ? 1 : -1;
                if (!track.MayLand(s)) continue;
                Stand(look.lamp, track.At(s).At(side * (Edge(s) + 0.45f)), Facing(s, side), Vector3.one);
            }
        }
    }
}
