using System.Collections.Generic;
using CarParty.Modes;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.FrontGen
{
    /// <summary>A stretch of one kind of border, by metres along the line round the strip.</summary>
    public struct BorderRun
    {
        public BorderKind kind;
        public float from, to;
        public float Length => to - from;
    }

    /// <summary>A point of the line round the strip (closed, a metre apart), and the way out of the strip there.</summary>
    public struct LinePoint
    {
        public Vector2 position, outward;
        public float along;
    }

    public struct PlannedLandmark
    {
        public FrontTheme.Landmark what;
        public Vector2 position;
        public float yaw, height;
    }

    /// <summary>A front worked out as plain data, all from its seed: the line round the strip and what it is built of, trenches, shell holes, the land's heights and paint. Local space: the strip runs along z through the origin.</summary>
    public class FrontPlan
    {
        public readonly FrontDefinition definition;
        public readonly FrontTheme theme;
        public readonly MineLane lane;
        public readonly List<LinePoint> line = new();
        public readonly List<BorderRun> runs = new();
        public readonly List<(Vector2 middle, float radius, float depth)> holes = new();
        /// <summary>Fallen-in trenches across the strip: where on z, and how far they lean per metre of x.</summary>
        public readonly List<(float z, float lean)> dips = new();
        public readonly List<PlannedLandmark> landmarks = new();
        public readonly int resolution;
        public readonly Vector2 size;
        public float[,] heights;   // [z, x], m
        public float lowest, highest;

        // the trench behind a Trench stretch: its middle past the line, half its width, how deep
        public const float TrenchOut = 3.5f, TrenchHalf = 1.15f, TrenchDepth = 1.9f, TrenchEnd = 3f;
        const float Corner = 9f;
        public const float DipDepth = 0.42f, DipHalf = 3.6f;

        readonly Vector2 noise, hillNoise;

        public float Start => -lane.HalfLength - definition.runUp;
        public float End => lane.HalfLength + definition.runOut;

        public FrontPlan(FrontDefinition definition)
        {
            this.definition = definition;
            theme = definition.theme;
            lane = definition.lane;
            resolution = Mathf.ClosestPowerOfTwo(Mathf.Max(128, definition.resolution - 1)) + 1;
            size = definition.land;
            var random = Random(1);
            noise = new Vector2(Next(random, 100f, 5000f), Next(random, 100f, 5000f));
            hillNoise = new Vector2(Next(random, 100f, 5000f), Next(random, 100f, 5000f));
            BuildLine();
            PlanRuns(Random(2));
            PlanDips(Random(3));
        }

        public System.Random Random(int purpose) => new(unchecked(definition.seed * 7919 + purpose * 104729));

        public static float Next(System.Random random, float from, float to) => Mathf.Lerp(from, to, (float)random.NextDouble());

        // ---- the line round the strip

        /// <summary>From the strip's middle to its line at <paramref name="z"/>; wavers, straight by the start and the finish.</summary>
        public float Edge(float z, bool right)
        {
            float wave = Mathf.PerlinNoise(noise.x + z / 26f, right ? noise.y : noise.y + 91.7f);
            float ends = Mathf.SmoothStep(0f, 1f, (lane.HalfLength - 8f - Mathf.Abs(z)) / 26f);
            return lane.HalfWidth + definition.verge + definition.bulge * Mathf.SmoothStep(0f, 1f, (wave - 0.25f) / 0.5f) * ends;
        }

        /// <summary>Metres past the line, negative inside it.</summary>
        public float Beyond(float x, float z)
        {
            float side = x - lane.Shift(z);
            float outX = Mathf.Abs(side) - Edge(z, side > 0f) + Corner;
            float outZ = Mathf.Max(Start - z, z - End) + Corner;
            return new Vector2(Mathf.Max(outX, 0f), Mathf.Max(outZ, 0f)).magnitude + Mathf.Min(Mathf.Max(outX, outZ), 0f) - Corner;
        }

        void BuildLine()
        {
            var rough = new List<Vector2>();
            void Corners(float from, float middleX, float edge, float z)
            {
                for (int i = 0; i <= 8; i++)
                {
                    float a = (from + i / 8f * 90f) * Mathf.Deg2Rad;
                    rough.Add(new Vector2(middleX + edge * Mathf.Sign(Mathf.Cos((from + 45f) * Mathf.Deg2Rad)) + Corner * Mathf.Cos(a), z + Corner * Mathf.Sin(a)));
                }
            }
            // up the right side, over the end, down the left, over the start
            for (float z = Start + Corner; z < End - Corner; z += 1f) rough.Add(new Vector2(lane.Shift(z) + Edge(z, true), z));
            Corners(0f, 0f, Edge(End, true) - Corner, End - Corner);
            Corners(90f, 0f, Edge(End, false) - Corner, End - Corner);
            for (float z = End - Corner; z > Start + Corner; z -= 1f) rough.Add(new Vector2(lane.Shift(z) - Edge(z, false), z));
            Corners(180f, 0f, Edge(Start, false) - Corner, Start + Corner);
            Corners(270f, 0f, Edge(Start, true) - Corner, Start + Corner);

            float total = 0f;
            for (int i = 0; i < rough.Count; i++) total += (rough[(i + 1) % rough.Count] - rough[i]).magnitude;
            int count = Mathf.RoundToInt(total);
            float step = total / count, walked = 0f;
            int at = 0;
            for (int k = 0; k < count; k++)
            {
                float want = k * step;
                float gap = (rough[(at + 1) % rough.Count] - rough[at]).magnitude;
                while (walked + gap < want || gap < 1e-4f)
                {
                    walked += gap;
                    at++;
                    gap = (rough[(at + 1) % rough.Count] - rough[at % rough.Count]).magnitude;
                }
                line.Add(new LinePoint { position = Vector2.Lerp(rough[at], rough[(at + 1) % rough.Count], (want - walked) / gap), along = want });
            }
            Length = total;
            for (int k = 0; k < count; k++)
            {
                Vector2 way = (line[(k + 1) % count].position - line[(k + count - 1) % count].position).normalized;
                var p = line[k];
                p.outward = new Vector2(way.y, -way.x); // it runs anticlockwise, so out is to its right
                line[k] = p;
            }
        }

        public float Length { get; private set; }

        /// <summary>The line at <paramref name="along"/> metres (it closes on itself).</summary>
        public LinePoint LineAt(float along)
        {
            float f = Mathf.Repeat(along, Length) / Length * line.Count;
            int i = Mathf.Min((int)f, line.Count - 1);
            var a = line[i];
            var b = line[(i + 1) % line.Count];
            float t = f - i;
            return new LinePoint { position = Vector2.Lerp(a.position, b.position, t), outward = Vector2.Lerp(a.outward, b.outward, t).normalized, along = along };
        }

        void PlanRuns(System.Random random)
        {
            var kinds = theme && theme.borders.Count > 0 ? theme.borders : new List<FrontTheme.Border> { new() };
            float at = 0f;
            BorderKind? last = null;
            while (at < Length - 0.5f)
            {
                float sum = 0f;
                foreach (var b in kinds) sum += Allowed(b) ? b.weight : 0f;
                float roll = (float)random.NextDouble() * sum;
                var pick = kinds[0];
                foreach (var b in kinds)
                {
                    if (!Allowed(b)) continue;
                    pick = b;
                    if ((roll -= b.weight) <= 0f) break;
                }
                float to = at + Next(random, pick.length.x, pick.length.y);
                if (Length - to < 14f) to = Length;
                var kind = pick.kind;
                // a trench needs a straight side to run along
                if (kind == BorderKind.Trench && !(OnSide(at) && OnSide(to) && OnSide((at + to) * 0.5f))) kind = BorderKind.Sandbags;
                runs.Add(new BorderRun { kind = kind, from = at, to = to });
                last = pick.kind;
                at = to;
            }

            bool Allowed(FrontTheme.Border b) => b.weight > 0f && (b.kind != last || kinds.Count == 1);
        }

        // along one of the long sides, clear of the corners
        bool OnSide(float along)
        {
            float z = LineAt(Mathf.Min(along, Length - 0.01f)).position.y;
            return z > Start + 14f && z < End - 14f;
        }

        void PlanDips(System.Random random)
        {
            int count = theme ? theme.oldTrenches : 0;
            float room = lane.HalfLength * 2f - 120f;
            for (int i = 0; i < count; i++)
                dips.Add((-lane.HalfLength + 60f + room * (i + Next(random, 0.25f, 0.75f)) / count, Next(random, -0.22f, 0.22f)));
        }

        // ---- the land

        float Noise(float x, float z, float scale, float shift) => Mathf.PerlinNoise(noise.x + shift + x / scale, noise.y + shift * 0.7f + z / scale);

        /// <summary>The strip's own ground, before anything is dug: level across the start and the finish.</summary>
        float Strip(float x, float z)
        {
            var c = theme.country;
            float along = Mathf.InverseLerp(-lane.HalfLength + 20f, lane.HalfLength - 20f, z);
            float ends = Mathf.SmoothStep(0f, 1f, (lane.HalfLength - 4f - Mathf.Abs(z)) / 22f);
            float h = c.climb * Mathf.SmoothStep(0f, 1f, along);
            h += (Noise(0f, z, 74f, 11f) - 0.5f) * 2f * c.swell * ends;
            h += ((Noise(x, z, 28f, 23f) - 0.5f) * c.bumps + (Noise(x, z, 10.5f, 37f) - 0.5f) * 0.18f) * ends;
            foreach (var (at, lean) in dips)
            {
                float d = Mathf.Abs(z - at - lean * x) / DipHalf;
                if (d < 1f) h -= DipDepth * (0.5f + 0.5f * Mathf.Cos(d * Mathf.PI));
            }
            return h;
        }

        /// <summary>How the land round it rises, 0..about 1.2 of the hills' height.</summary>
        float Hills(float x, float z)
        {
            var c = theme.country;
            float sum = 0f, gain = 0.5f, norm = 0f, scale = c.hillScale;
            for (int o = 0; o < 5; o++)
            {
                float n = Mathf.PerlinNoise(hillNoise.x + o * 31f + x / scale, hillNoise.y + o * 17f + z / scale);
                float ridge = 1f - Mathf.Abs(n * 2f - 1f);
                sum += Mathf.Lerp(n, ridge * ridge, c.ridges * (o < 3 ? 1f : 0.5f)) * gain;
                norm += gain;
                gain *= 0.48f;
                scale *= 0.47f;
            }
            return sum / norm;
        }

        float Raw(float x, float z)
        {
            var c = theme.country;
            float d = Beyond(x, z);
            float strip = Strip(x, Mathf.Clamp(z, Start, End));
            if (d <= 0f) return strip;
            float near = Mathf.SmoothStep(0f, 1f, d / 14f);
            float h = strip + near * ((Noise(x, z, 17f, 51f) - 0.42f) * 2.2f + 0.7f);
            float rise = Mathf.SmoothStep(0f, 1f, (d - 6f) / c.hillRun);
            h += c.hillHeight * rise * (0.3f + 0.95f * Hills(x, z));
            if (c.mesas > 0f)
            {
                float m = Noise(x, z, 115f, 77f) * 0.8f + Noise(x, z, 31f, 83f) * 0.2f;
                float far = Mathf.SmoothStep(0f, 1f, (d - 60f) / 50f);
                h += far * c.mesas * (Mathf.SmoothStep(0f, 1f, (m - 0.55f) / 0.055f) * 0.62f + Mathf.SmoothStep(0f, 1f, (m - 0.65f) / 0.045f) * 0.38f);
            }
            return h;
        }

        public Vector2 PointOf(int x, int z) => new((x / (resolution - 1f) - 0.5f) * size.x, (z / (resolution - 1f) - 0.5f) * size.y);

        /// <summary>Works the whole land out: hills, rain, room for what stands on it, then trenches and holes.</summary>
        public void BuildLand()
        {
            int res = resolution;
            heights = new float[res, res];
            var beyond = new float[res, res];
            using (BuildClock.Step("Front hills"))
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++)
                    {
                        var p = PointOf(x, z);
                        beyond[z, x] = Beyond(p.x, p.y);
                        heights[z, x] = Raw(p.x, p.y);
                    }
                });
            if (theme.country.erosion > 0f)
                using (BuildClock.Step("Front rain"))
                {
                    var mask = new float[res, res];
                    var rain = new bool[res, res];
                    Rows.Each(res, z =>
                    {
                        for (int x = 0; x < res; x++)
                        {
                            mask[z, x] = Mathf.SmoothStep(0f, 1f, (beyond[z, x] - 10f) / 16f);
                            rain[z, x] = beyond[z, x] > 14f;
                        }
                    });
                    float cell = 0.5f * (size.x + size.y) / (res - 1);
                    TerrainErosion.Erode(heights, mask, rain, cell, TerrainErosion.Settings.Default(Mathf.RoundToInt(260000 * theme.country.erosion)), definition.seed);
                }
            PlanLandmarks(Random(4));
            PlanHoles(Random(5));
            using (BuildClock.Step("Front digging"))
            {
                Level();
                Rows.Each(res, z =>
                {
                    for (int x = 0; x < res; x++)
                    {
                        float d = beyond[z, x];
                        if (d < 0f || d > 12f) continue;
                        var p = PointOf(x, z);
                        heights[z, x] += TrenchWork(p.x, p.y, d);
                    }
                });
                Pit();
            }
            lowest = float.MaxValue;
            highest = float.MinValue;
            foreach (float h in heights)
            {
                lowest = Mathf.Min(lowest, h);
                highest = Mathf.Max(highest, h);
            }
        }

        /// <summary>The trench's middle past the line at <paramref name="z"/>: it zigzags, as they were dug.</summary>
        public static float TrenchMiddle(float z) => TrenchOut + 0.55f * Mathf.Clamp(Mathf.Sin(z * Mathf.PI * 2f / 19f) * 1.4f, -1f, 1f);

        // how much of a trench there is by the line here: 0 none .. 1, running out over the last metres
        float TrenchShare(float x, float z)
        {
            bool right = x > lane.Shift(z);
            foreach (var run in runs)
            {
                if (run.kind != BorderKind.Trench) continue;
                var a = LineAt(run.from).position;
                var b = LineAt(run.to).position;
                if (a.x > lane.Shift(a.y) != right) continue;
                float share = Mathf.Min(z - Mathf.Min(a.y, b.y), Mathf.Max(a.y, b.y) - z) / TrenchEnd;
                if (share > 0f) return Mathf.Clamp01(share);
            }
            return 0f;
        }

        float TrenchWork(float x, float z, float d)
        {
            float share = TrenchShare(x, z);
            if (share <= 0f) return 0f;
            float off = d - TrenchMiddle(z);
            // dug wider than its boards stand: the land's points are most of a metre apart and must not show through them
            float dug = Mathf.SmoothStep(1f, 0f, (Mathf.Abs(off) - TrenchHalf - 0.35f) / 0.7f);
            // the spoil: thrown up behind, a little in front under the bags
            float spoil = off > 0f ? 0.75f * Mathf.SmoothStep(0f, 1f, (off - TrenchHalf - 0.5f) / 0.6f) * Mathf.SmoothStep(1f, 0f, (off - 3f) / 4f)
                : 0.25f * Mathf.SmoothStep(0f, 1f, (-off - TrenchHalf) / 0.4f) * Mathf.SmoothStep(0f, 1f, d / 0.8f);
            return share * (spoil * (1f - dug) - TrenchDepth * dug);
        }

        void PlanLandmarks(System.Random random)
        {
            landmarks.Clear();
            var order = new List<FrontTheme.Landmark>();
            foreach (var what in theme.landmarks)
                if (what.prefab)
                    for (int i = 0; i < what.count; i++) order.Add(what);
            // the roomiest first: small ones still fit between
            order.Sort((a, b) => b.room.CompareTo(a.room));
            foreach (var what in order)
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    var at = LineAt(Next(random, 0f, Length));
                    var p = at.position + at.outward * (Next(random, what.beyond.x, what.beyond.y) + what.room);
                    if (Mathf.Abs(p.x) > size.x * 0.46f || Mathf.Abs(p.y) > size.y * 0.46f) continue;
                    if (Beyond(p.x, p.y) < what.room + 5f) continue;
                    float slope = Mathf.Abs(HeightAt(p.x + what.room, p.y) - HeightAt(p.x - what.room, p.y)) + Mathf.Abs(HeightAt(p.x, p.y + what.room) - HeightAt(p.x, p.y - what.room));
                    if (slope > what.room * 0.9f) continue;
                    if (landmarks.Exists(l => (l.position - p).magnitude < l.what.room + what.room + 4f)) continue;
                    float yaw = what.facesStrip ? Mathf.Atan2(-at.outward.x, -at.outward.y) * Mathf.Rad2Deg + Next(random, -22f, 22f) : Next(random, 0f, 360f);
                    landmarks.Add(new PlannedLandmark { what = what, position = p, yaw = yaw, height = HeightAt(p.x, p.y) });
                    break;
                }
        }

        void Level()
        {
            foreach (var l in landmarks)
                Around(l.position, l.what.room + 7f, (p, far) =>
                    1f - Mathf.SmoothStep(0f, 1f, (far - l.what.room) / 7f), (h, w) => Mathf.Lerp(h, l.height, w));
        }

        void PlanHoles(System.Random random)
        {
            holes.Clear();
            for (int i = 0; i < theme.shellHoles; i++)
            {
                var at = LineAt(Next(random, 0f, Length));
                float roll = (float)random.NextDouble();
                float radius = Next(random, 1.6f, 4.6f);
                var p = at.position + at.outward * (9f + radius + roll * roll * 90f);
                if (Beyond(p.x, p.y) < radius + 8f || landmarks.Exists(l => (l.position - p).magnitude < l.what.room + radius + 1f)) continue;
                holes.Add((p, radius, radius * Next(random, 0.26f, 0.42f)));
            }
        }

        void Pit()
        {
            foreach (var (middle, radius, depth) in holes)
                Around(middle, radius * 1.5f, (p, far) =>
                {
                    float t = Mathf.Clamp01(1f - far / radius);
                    return 0.16f * Mathf.Clamp01(1f - Mathf.Abs(far / radius - 1.08f) / 0.36f) * depth - t * t * (3f - 2f * t) * depth;
                }, (h, w) => h + w);
        }

        void Around(Vector2 middle, float reach, System.Func<Vector2, float, float> weight, System.Func<float, float, float> change)
        {
            int res = resolution;
            float stepX = size.x / (res - 1), stepZ = size.y / (res - 1);
            int x0 = Mathf.Max(0, Mathf.FloorToInt((middle.x - reach + size.x * 0.5f) / stepX)), x1 = Mathf.Min(res - 1, Mathf.CeilToInt((middle.x + reach + size.x * 0.5f) / stepX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((middle.y - reach + size.y * 0.5f) / stepZ)), z1 = Mathf.Min(res - 1, Mathf.CeilToInt((middle.y + reach + size.y * 0.5f) / stepZ));
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                var p = PointOf(x, z);
                float far = (p - middle).magnitude;
                if (far < reach) heights[z, x] = change(heights[z, x], weight(p, far));
            }
        }

        public float HeightAt(float x, float z)
        {
            float fx = Mathf.Clamp((x / size.x + 0.5f) * (resolution - 1), 0f, resolution - 1.001f);
            float fz = Mathf.Clamp((z / size.y + 0.5f) * (resolution - 1), 0f, resolution - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            return Mathf.Lerp(Mathf.Lerp(heights[iz, ix], heights[iz, ix + 1], tx), Mathf.Lerp(heights[iz + 1, ix], heights[iz + 1, ix + 1], tx), tz);
        }

        public float SlopeAt(float x, float z, float over = 1f)
        {
            float gx = (HeightAt(x + over, z) - HeightAt(x - over, z)) / (2f * over), gz = (HeightAt(x, z + over) - HeightAt(x, z - over)) / (2f * over);
            return Mathf.Atan(Mathf.Sqrt(gx * gx + gz * gz)) * Mathf.Rad2Deg;
        }

        /// <summary>The land's paint: growth, earth, rock and burnt ground (the last over the others, not part of their sum).</summary>
        public float[,,] Paint(int texels)
        {
            var paint = new float[texels, texels, 4];
            var c = theme.country;
            Rows.Each(texels, v =>
            {
                for (int u = 0; u < texels; u++)
                {
                    float x = ((u + 0.5f) / texels - 0.5f) * size.x, z = ((v + 0.5f) / texels - 0.5f) * size.y;
                    float d = Beyond(x, z);
                    float patch = Noise(x, z, 9f, 61f), broad = Noise(x, z, 31f, 67f);
                    float earth;
                    if (d < 0f)
                    {
                        // bare where they have crossed, growth left in islands and along the line
                        float left = (1f - c.bareStrip) * 1.6f + 0.5f * Mathf.SmoothStep(0f, 1f, (d + 6f) / 6f) * (1f - c.bareStrip);
                        earth = 1f - Mathf.SmoothStep(0f, 1f, (patch * 0.6f + broad * 0.4f - (1f - left)) / 0.16f);
                    }
                    else
                    {
                        earth = 1f - Mathf.SmoothStep(0f, 1f, (d - c.trodden * (0.25f + 1.1f * patch)) / 3.5f);
                        if (d < 11f && TrenchShare(x, z) > 0f) earth = 1f;
                    }
                    float rock = d < 1f ? 0f : Mathf.SmoothStep(0f, 1f, (SlopeAt(x, z, 1.6f) - c.rockSlope + 4f) / 9f) * Mathf.SmoothStep(0f, 1f, (d - 10f) / 8f);
                    earth *= 1f - rock;
                    paint[v, u, 0] = Mathf.Max(0f, 1f - earth - rock);
                    paint[v, u, 1] = earth;
                    paint[v, u, 2] = rock;
                    // old scorch marks beside the strip, never on it: there they mean a mine
                    paint[v, u, 3] = d > 4f && d < 60f ? 0.45f * Mathf.SmoothStep(0f, 1f, (Noise(x, z, 13f, 97f) - 0.72f) / 0.1f) : 0f;
                }
            });
            foreach (var (middle, radius, _) in holes)
            {
                float reach = radius * 1.45f;
                for (int v = Texel(middle.y - reach, size.y); v <= Texel(middle.y + reach, size.y); v++)
                for (int u = Texel(middle.x - reach, size.x); u <= Texel(middle.x + reach, size.x); u++)
                {
                    float x = ((u + 0.5f) / texels - 0.5f) * size.x, z = ((v + 0.5f) / texels - 0.5f) * size.y;
                    float share = (new Vector2(x, z) - middle).magnitude / radius;
                    float bare = 1f - Mathf.SmoothStep(0f, 1f, (share - 1f) / 0.4f);
                    for (int l = 0; l < 3; l++) paint[v, u, l] = Mathf.Lerp(paint[v, u, l], l == 1 ? 1f : 0f, bare);
                    paint[v, u, 3] = Mathf.Max(paint[v, u, 3], 0.7f * Mathf.Clamp01(1.25f - share));
                }
            }
            return paint;

            int Texel(float at, float whole) => Mathf.Clamp(Mathf.FloorToInt((at / whole + 0.5f) * texels), 0, texels - 1);
        }
    }
}
