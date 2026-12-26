using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>A grandstand that follows the barrier: its front edge, and the way back from it, at each station.</summary>
    public class CurvedStand
    {
        public readonly List<Vector3> front = new();
        public readonly List<Vector3> outward = new(); // level, away from the road
        public int corner = -1;                        // -1: the start straight
        /// <summary>Stations <paramref name="from"/>..<paramref name="to"/> as a stand of their own.</summary>
        public CurvedStand Slice(int from, int to)
        {
            var piece = new CurvedStand { corner = corner };
            piece.front.AddRange(front.GetRange(from, to - from + 1));
            piece.outward.AddRange(outward.GetRange(from, to - from + 1));
            return piece;
        }

        public float Length
        {
            get
            {
                float l = 0f;
                for (int i = 1; i < front.Count; i++) l += Vector3.Distance(front[i - 1], front[i]);
                return l;
            }
        }
    }

    /// <summary>
    /// Where the curved stands go: round the outside of each slow corner from a little before it to a little after, and down
    /// the start straight (on the side away from a pit there). Each runs only over free, level-enough ground, its front kept
    /// at a smooth distance from the road so the rows bend evenly with the track.
    /// </summary>
    public static class CurvedStandPlanner
    {
        const float Station = 1.5f;

        public static List<CurvedStand> Plan(TrackLine line, TrackAnalysis analysis, CrossSection[] sections, TrackTerrainBuilder land,
            VenueStands stands, TracksideSettings trackside, PitPlan pit, float gravelDepth, Occupancy occupancy)
        {
            var result = new List<CurvedStand>();
            if (stands == null || !stands.curved || analysis == null || sections == null) return result;
            float depth = stands.rows * stands.rowDepth + 1f;

            var wanted = new List<(int from, int to, bool right, int corner)>();
            // the start straight, both sides but the pit's if it is there
            int startHalf = Mathf.Max(1, CountFor(line, 0, trackside.startGrandstandLength * 1.6f * 0.5f));
            bool pitAtStart = pit != null && System.Array.IndexOf(pit.samples, 0) >= 0;
            foreach (bool right in new[] { false, true })
                if (!pitAtStart || right != pit.right)
                    wanted.Add((line.Wrap(-startHalf), line.Wrap(startHalf), right, -1));
            // the slowest corners first: with a cap, the hairpins keep their stands
            var corners = new List<int>();
            for (int c = 0; c < analysis.corners.Count; c++)
            {
                var corner = analysis.corners[c];
                if (corner.apexSpeed < trackside.grandstandBelowSpeed && corner.turnDegrees >= 45f) corners.Add(c);
            }
            corners.Sort((a, b) => analysis.corners[a].apexSpeed.CompareTo(analysis.corners[b].apexSpeed));
            foreach (int c in corners)
            {
                var corner = analysis.corners[c];
                int from = Walk(line, corner.entry, -stands.lead), to = Walk(line, corner.exit, stands.lead);
                wanted.Add((from, to, corner.direction < 0, c));
            }

            foreach (var (from, to, right, corner) in wanted)
            {
                if (result.Count >= stands.maxCount) break;
                // samples in order, their distance from the centre line to the stand's front
                var order = new List<int>();
                for (int i = from; ; i = line.Wrap(i + 1))
                {
                    order.Add(i);
                    if (i == to || order.Count > line.Count) break;
                }
                var reach = new float[order.Count];
                var ok = new bool[order.Count];
                for (int k = 0; k < order.Count; k++)
                {
                    var s = line.samples[order[k]];
                    var side = sections[order[k]].Side(right);
                    reach[k] = (right ? s.widthRight : s.widthLeft) + side.Beyond + side.barrierGap + stands.gap;
                }
                reach = SmoothMax(line, order, reach, 14f);
                for (int k = 0; k < order.Count; k++)
                {
                    var s = line.samples[order[k]];
                    var outward = Out(s, right);
                    bool free = true;
                    foreach (float d in new[] { 0f, depth * 0.5f, depth })
                    {
                        var p = s.position + outward * (reach[k] + d);
                        var q = new Vector2(p.x, p.z);
                        if (!TracksidePlanner.FreeGround(line, land.field, order[k], q, 1f) || land.InFlatZone(q, 3f) || !occupancy.Free(q, 1.5f)
                            || Mathf.Abs(land.GroundAt(p.x, p.z) - s.position.y) > 2.5f)
                        {
                            free = false;
                            break;
                        }
                    }
                    ok[k] = free;
                }

                // runs of free stations, each a stand
                int runFrom = -1;
                for (int k = 0; k <= order.Count; k++)
                {
                    bool good = k < order.Count && ok[k];
                    if (good && runFrom < 0) runFrom = k;
                    if (good || runFrom < 0) continue;
                    var stand = Build(line, order, reach, runFrom, k - 1, right, corner, stands.maxLength);
                    runFrom = -1;
                    if (stand == null || stand.Length < stands.minLength || result.Count >= stands.maxCount) continue;
                    for (int j = 0; j < stand.front.Count; j += 2)
                        foreach (float d in new[] { 0f, depth * 0.5f, depth })
                        {
                            var p = stand.front[j] + stand.outward[j] * d;
                            occupancy.Add(new Vector2(p.x, p.z), 2.5f);
                        }
                    result.Add(stand);
                }
            }
            return result;
        }

        static Vector3 Out(in TrackSample s, bool right) => Vector3.ProjectOnPlane(right ? s.right : -s.right, Vector3.up).normalized;

        static CurvedStand Build(TrackLine line, List<int> order, float[] reach, int from, int to, bool right, int corner, float maxLength)
        {
            if (to <= from) return null;
            // trimmed evenly from both ends to the longest allowed
            float length = 0f;
            for (int k = from; k < to; k++) length += line.Gap(order[k]);
            while (length > maxLength && to - from > 2)
            {
                length -= line.Gap(order[from]) + line.Gap(order[to - 1]);
                from++;
                to--;
            }
            var stand = new CurvedStand { corner = corner };
            float travelled = 0f, next = 0f;
            for (int k = from; k <= to; k++)
            {
                var s = line.samples[order[k]];
                if (travelled >= next || k == to)
                {
                    var outward = Out(s, right);
                    stand.front.Add(s.position + outward * reach[k]);
                    stand.outward.Add(outward);
                    next = travelled + Station;
                }
                if (k < to) travelled += line.Gap(order[k]);
            }
            // round the outside of a corner the stand is longer than the stretch of road it faces: trimmed on its own length
            while (stand.front.Count > 2 && stand.Length > maxLength)
            {
                stand.front.RemoveAt(stand.front.Count - 1);
                stand.outward.RemoveAt(stand.outward.Count - 1);
                if (stand.Length <= maxLength) break;
                stand.front.RemoveAt(0);
                stand.outward.RemoveAt(0);
            }
            return stand.front.Count >= 2 ? stand : null;
        }

        // the largest within half a window, then averaged: never nearer the road than asked, and smooth
        static float[] SmoothMax(TrackLine line, List<int> order, float[] values, float window)
        {
            int n = values.Length;
            var along = new float[n];
            for (int k = 1; k < n; k++) along[k] = along[k - 1] + line.Gap(order[k - 1]);
            var max = new float[n];
            var smooth = new float[n];
            for (int k = 0; k < n; k++)
            {
                max[k] = values[k];
                for (int j = k - 1; j >= 0 && along[k] - along[j] <= window; j--) max[k] = Mathf.Max(max[k], values[j]);
                for (int j = k + 1; j < n && along[j] - along[k] <= window; j++) max[k] = Mathf.Max(max[k], values[j]);
            }
            for (int k = 0; k < n; k++)
            {
                float sum = 0f;
                int count = 0;
                for (int j = k; j >= 0 && along[k] - along[j] <= window * 0.5f; j--) { sum += max[j]; count++; }
                for (int j = k + 1; j < n && along[j] - along[k] <= window * 0.5f; j++) { sum += max[j]; count++; }
                smooth[k] = Mathf.Max(values[k], sum / count);
            }
            return smooth;
        }

        static int Walk(TrackLine line, int from, float metres)
        {
            int i = from;
            float d = 0f;
            while (d < Mathf.Abs(metres))
            {
                int j = line.Wrap(metres < 0f ? i - 1 : i + 1);
                if (j == i) break;
                d += line.Gap(metres < 0f ? j : i);
                i = j;
            }
            return i;
        }

        static int CountFor(TrackLine line, int from, float metres)
        {
            int k = 0;
            for (float d = 0f; d < metres && k < line.Count / 4; k++) d += line.Gap(line.Wrap(from + k));
            return k;
        }
    }

    /// <summary>
    /// A curved stand's mesh in one of four builds (<see cref="StandStyle"/>): rows climbing back, seats or benches, aisles with
    /// steps and rails, walls and a roof. Submeshes: structure, seat, walls, membrane, steel, fascia. The fans are a mesh of
    /// their own, one card each, turned to the camera by CarParty/Race Crowd near and far alike.
    /// UVs are metres; UV1 is for the seats' shader (part, row) and the fans'.
    /// </summary>
    public static class CurvedStandBuilder
    {
        const int Structure = 0, Seat = 1, Walls = 2, Membrane = 3, Steel = 4, Fascia = 5;
        const float Below = 1.5f;

        /// <summary>The stand while it is being built: its stations, and points on it.</summary>
        class Site
        {
            public MeshData m;
            public CurvedStand stand;
            public VenueStands s;
            public float[] along;
            public float depth, top;
            public int Last => along.Length - 1;
            public float Total => along[^1];

            public Vector3 At(int i, float d, float y) => stand.front[i] + stand.outward[i] * d + Vector3.up * y;

            public Vector3 Point(float a, float d, float y)
            {
                Find(a, out int i, out float t);
                return Vector3.LerpUnclamped(stand.front[i], stand.front[i + 1], t) + Vector3.Lerp(stand.outward[i], stand.outward[i + 1], t).normalized * d + Vector3.up * y;
            }

            public Vector3 Outward(float a)
            {
                Find(a, out int i, out float t);
                return Vector3.Lerp(stand.outward[i], stand.outward[i + 1], t).normalized;
            }

            /// <summary>An aisle takes the whole stretch from a station to the next: the first one past every aisle spacing.</summary>
            public bool Aisle(int i) => Mathf.FloorToInt(along[i] / s.aisleSpacing) != Mathf.FloorToInt((i > 0 ? along[i - 1] : -1f) / s.aisleSpacing);

            public bool InAisle(float a)
            {
                Find(a, out int i, out _);
                return Aisle(i);
            }

            void Find(float a, out int i, out float t)
            {
                i = 0;
                while (i < Last - 1 && along[i + 1] < a) i++;
                t = (a - along[i]) / Mathf.Max(along[i + 1] - along[i], 1e-4f);
            }

            /// <summary>A face of the stand's section from (d0, y0) to (d1, y1), stations i to j; it faces up, or as asked.</summary>
            public void Strip(int submesh, int i, int j, float d0, float y0, float d1, float y1, float facing = 0f, Vector2 v = default, Vector2 extra = default)
            {
                var o = (stand.outward[i] + stand.outward[j]).normalized;
                var normal = (o * (y0 - y1) + Vector3.up * (d1 - d0)).normalized;
                if (facing != 0f && Vector3.Dot(normal, o) * facing < 0f || facing == 0f && normal.y < 0f) normal = -normal;
                if (v == default) v = new Vector2(0f, new Vector2(d1 - d0, y1 - y0).magnitude);
                m.Submesh(submesh);
                int n = m.vertices.Count;
                m.Add(At(i, d0, y0), normal, new Vector2(along[i], v.x), extra);
                m.Add(At(j, d0, y0), normal, new Vector2(along[j], v.x), extra);
                m.Add(At(j, d1, y1), normal, new Vector2(along[j], v.y), extra);
                m.Add(At(i, d1, y1), normal, new Vector2(along[i], v.y), extra);
                m.Quad(n, n + 1, n + 2, n + 3);
            }

            public void Bar(int submesh, float a0, float d0, float y0, float a1, float d1, float y1, float wide, float deep)
            {
                m.Submesh(submesh);
                Vector3 a = Point(a0, d0, y0), b = Point(a1, d1, y1);
                if ((b - a).sqrMagnitude < 1e-4f) return;
                var o = Outward(a0);
                var side = Vector3.Cross(Vector3.up, o);
                if (Mathf.Abs(Vector3.Dot((b - a).normalized, side)) > 0.9f) side = o;
                VenueMeshBuilder.Beam(m, a, b, side, wide, deep);
            }
        }

        static Site On(CurvedStand stand, VenueStands s) => new()
        {
            m = new MeshData(), stand = stand, s = s, along = BarrierMeshBuilder.Along(stand.front.ToArray()), depth = s.rows * s.rowDepth,
            top = s.frontHeight + s.rows * s.rowRise,
        };

        /// <param name="startCap">Close the first station with an end wall.</param>
        /// <param name="detail">Seats modelled, rails and steps; from afar a sheet a row.</param>
        public static Mesh Build(CurvedStand stand, VenueStands s, string name, bool startCap = true, bool endCap = true, bool detail = true)
        {
            var on = On(stand, s);
            var m = on.m;
            bool scaffold = s.style == StandStyle.Scaffold, timber = s.style == StandStyle.Timber;
            float back = on.top + 1.2f;
            int n = on.Last;
            int stride = detail ? 1 : 2;
            for (int i = 0; i < n; i++)
            {
                bool aisle = on.Aisle(i);
                for (int r = 0; r < s.rows; r++)
                {
                    float d0 = r * s.rowDepth, d1 = d0 + s.rowDepth, y0 = s.frontHeight + r * s.rowRise, y1 = y0 + s.rowRise;
                    on.Strip(Structure, i, i + 1, d0, y1, d1, y1);
                    on.Strip(Structure, i, i + 1, d0, y0, d0, y1, -1f);
                    if (aisle)
                    {
                        if (!detail) continue;
                        // a step half way up to each row, its edge painted
                        if (r > 0)
                        {
                            on.Strip(Structure, i, i + 1, d0 - 0.36f, y0 + s.rowRise * 0.5f, d0, y0 + s.rowRise * 0.5f);
                            on.Strip(Structure, i, i + 1, d0 - 0.36f, y0, d0 - 0.36f, y0 + s.rowRise * 0.5f, -1f);
                            on.Strip(Walls, i, i + 1, d0 - 0.365f, y0 + s.rowRise * 0.5f + 0.004f, d0 - 0.29f, y0 + s.rowRise * 0.5f + 0.004f);
                        }
                        on.Strip(Walls, i, i + 1, d0 - 0.005f, y1 + 0.004f, d0 + 0.07f, y1 + 0.004f);
                        continue;
                    }
                    if (!detail) on.Strip(Seat, i, i + 1, d0 + 0.32f, y1 + 0.12f, d0 + 0.76f, y1 + 0.88f, -1f, new Vector2(0f, 1f), new Vector2(1f, r));
                    else if (timber)
                    {
                        // a thick plank to sit on, one to lean on
                        on.Strip(Seat, i, i + 1, d0 + 0.32f, y1 + 0.43f, d0 + 0.7f, y1 + 0.43f);
                        on.Strip(Seat, i, i + 1, d0 + 0.32f, y1 + 0.35f, d0 + 0.32f, y1 + 0.43f, -1f);
                        on.Strip(Seat, i, i + 1, d0 + 0.74f, y1 + 0.62f, d0 + 0.79f, y1 + 0.88f, -1f);
                        on.Strip(Seat, i, i + 1, d0 + 0.79f, y1 + 0.88f, d0 + 0.84f, y1 + 0.88f);
                    }
                    else
                    {
                        on.Strip(Seat, i, i + 1, d0 + 0.3f, y1 + 0.44f, d0 + 0.7f, y1 + 0.4f, 0f, new Vector2(0f, 1f), new Vector2(0f, r));
                        on.Strip(Seat, i, i + 1, d0 + 0.68f, y1 + 0.36f, d0 + 0.8f, y1 + 0.86f, -1f, new Vector2(0f, 1f), new Vector2(1f, r));
                    }
                }
            }
            for (int i = 0; i < n; i += stride)
            {
                int j = Mathf.Min(i + stride, n);
                // front wall with its coping; back wall, both faces
                int front = scaffold ? Fascia : timber ? Walls : Structure;
                on.Strip(front, i, j, 0f, -Below, 0f, s.frontHeight, -1f, new Vector2(-Below, s.frontHeight));
                if (s.style == StandStyle.Stadium) on.Strip(Fascia, i, j, -0.03f, s.frontHeight - 0.7f, -0.03f, s.frontHeight - 0.2f, -1f, new Vector2(0f, 1f));
                else if (!scaffold)
                {
                    // a band standing proud of the wall
                    on.Strip(Fascia, i, j, -0.06f, s.frontHeight - 0.34f, -0.06f, s.frontHeight + 0.04f, -1f);
                    on.Strip(Fascia, i, j, -0.06f, s.frontHeight + 0.04f, 0.06f, s.frontHeight + 0.04f);
                }
                foreach (float facing in new[] { 1f, -1f })
                    on.Strip(scaffold ? Fascia : timber ? Walls : Structure, i, j, on.depth, -Below, on.depth, back, facing, new Vector2(-Below, back));
                on.Strip(timber || scaffold ? Steel : Structure, i, j, on.depth - 0.06f, back, on.depth + 0.2f, back);
            }
            foreach (int i in new[] { 0, n })
            {
                if (i == 0 ? !startCap : !endCap) continue;
                EndWall(on, i, scaffold ? Fascia : timber ? Walls : Structure, back);
            }
            if (detail) Rails(on, startCap, endCap);
            if (scaffold || timber) Frame(on, back, detail, startCap, endCap);
            if (s.roof)
            {
                if (s.style == StandStyle.Stadium) Tent(on);
                else if (s.style == StandStyle.Desert) Sails(on, detail);
                else Shed(on, detail, scaffold);
            }
            return m.ToMesh(name);
        }

        /// <summary>The fans, a card each, the same near and far. Null without any.</summary>
        public static Mesh Fans(CurvedStand stand, VenueStands s, int crowdColours, int seed, string name)
        {
            var on = On(stand, s);
            Crowd(on, crowdColours, seed);
            return on.m.Empty ? null : on.m.ToMesh(name);
        }

        // UV0: metres from the fan's middle and up from the feet; UV1: the shirt, and 1 for standing plus a number of their own
        static void Crowd(Site on, int colours, int seed)
        {
            var s = on.s;
            if (colours <= 0 || s.crowd <= 0f) return;
            var random = new System.Random(seed);
            const float Half = 0.55f;
            for (int r = 0; r < s.rows; r++)
            {
                float y = s.frontHeight + (r + 1) * s.rowRise;
                for (float a = 0.6f; a < on.Total - 0.6f; a += 0.58f)
                {
                    double keep = random.NextDouble(), standing = random.NextDouble(), pick = random.NextDouble(), key = random.NextDouble();
                    // friends sit together: the share taken goes up and down along the row
                    float party = Mathf.PerlinNoise(a * 0.23f + r * 7.3f + seed % 97, r * 0.41f) * 1.1f + 0.45f;
                    if (keep > s.crowd * party || on.InAisle(a - 0.25f) || on.InAisle(a + 0.25f)) continue;
                    bool up = standing < 0.22;
                    var o = on.Outward(a);
                    var facing = (-o + Vector3.up * 0.45f).normalized;
                    // the shader finds a fan's middle from this: across is up × the way it faces
                    var across = Vector3.Cross(Vector3.up, -o).normalized * Half;
                    var foot = on.Point(a, r * s.rowDepth + (up ? 0.16f : 0.27f), y);
                    var high = Vector3.up * (up ? 2.08f : 1.76f);
                    var extra = new Vector2((int)(pick * colours) % colours, (up ? 1f : 0f) + 0.01f + (float)key * 0.97f);
                    int v = on.m.vertices.Count;
                    on.m.Add(foot - across, facing, new Vector2(-Half, 0f), extra);
                    on.m.Add(foot + across, facing, new Vector2(Half, 0f), extra);
                    on.m.Add(foot + across + high, facing, new Vector2(Half, high.y), extra);
                    on.m.Add(foot - across + high, facing, new Vector2(-Half, high.y), extra);
                    on.m.Quad(v, v + 1, v + 2, v + 3);
                }
            }
        }

        static void EndWall(Site on, int i, int submesh, float back)
        {
            var stand = on.stand;
            int inner = i == 0 ? 1 : i - 1;
            var normal = Vector3.ProjectOnPlane(stand.front[i] - stand.front[inner], Vector3.up).normalized;
            var m = on.m;
            m.Submesh(submesh);
            // the rake's profile, a parapet over the seats
            var profile = new[] { new Vector2(0f, -Below), new Vector2(0f, on.s.frontHeight + 0.95f), new Vector2(on.depth, back), new Vector2(on.depth, -Below) };
            foreach (float side in new[] { 1f, -1f })
            {
                int v = m.vertices.Count;
                foreach (var p in profile) m.Add(on.At(i, p.x, p.y), normal * side, p);
                m.Quad(v, v + 1, v + 2, v + 3);
            }
            float a = i == 0 ? 0f : on.Total;
            on.Bar(Steel, a, -0.04f, on.s.frontHeight + 0.97f, a, on.depth, back + 0.02f, 0.14f, 0.08f);
        }

        // a rail along the front and one up the middle of every aisle
        static void Rails(Site on, bool startCap, bool endCap)
        {
            var s = on.s;
            float y = s.frontHeight + s.rowRise, wide = s.style == StandStyle.Timber ? 0.08f : 0.05f;
            int posts = Mathf.Max(1, Mathf.RoundToInt(on.Total / 2.2f));
            for (int p = 0; p <= posts; p++)
            {
                float a = on.Total * p / posts;
                if (p < posts || endCap) on.Bar(Steel, a, 0.05f, y, a, 0.05f, y + 0.6f, wide, wide);
                if (p == posts) break;
                float b = on.Total * (p + 1) / posts;
                on.Bar(Steel, a, 0.05f, y + 0.6f, b, 0.05f, y + 0.6f, wide * 1.2f, wide * 1.2f);
                on.Bar(Steel, a, 0.05f, y + 0.3f, b, 0.05f, y + 0.3f, wide * 0.7f, wide * 0.7f);
            }
            for (int i = 1; i < on.Last; i++)
            {
                if (!on.Aisle(i)) continue;
                float a = (on.along[i] + on.along[i + 1]) * 0.5f;
                float d0 = s.rowDepth * 0.9f, d1 = on.depth - 0.4f, slope = s.rowRise / s.rowDepth;
                on.Bar(Steel, a, d0, y + d0 * slope + 0.75f, a, d1, y + d1 * slope + 0.75f, wide * 1.2f, wide * 1.2f);
                for (float d = d0; d <= d1; d += s.rowDepth * 2f) on.Bar(Steel, a, d, y + d * slope - s.rowRise, a, d, y + d * slope + 0.75f, wide, wide);
            }
        }

        // posts and braces standing outside the walls, so boards or sheets read as hung on a frame
        static void Frame(Site on, float back, bool detail, bool startCap, bool endCap)
        {
            var s = on.s;
            bool scaffold = s.style == StandStyle.Scaffold;
            float wide = scaffold ? 0.08f : 0.18f;
            int bays = Mathf.Max(1, Mathf.RoundToInt(on.Total / (scaffold ? 2.6f : s.bayWidth * 0.5f)));
            for (int b = 0; b <= bays; b++)
            {
                float a = on.Total * b / bays;
                on.Bar(Steel, a, on.depth + 0.12f, -Below, a, on.depth + 0.12f, back, wide, wide);
                on.Bar(Steel, a, -0.09f, -Below, a, -0.09f, s.frontHeight - (scaffold ? 0f : 0.34f), wide, wide);
                if (!detail || b == bays) continue;
                float next = on.Total * (b + 1) / bays;
                bool odd = b % 2 == 1;
                if (scaffold) on.Bar(Steel, odd ? next : a, on.depth + 0.14f, 0.1f, odd ? a : next, on.depth + 0.14f, back - 0.3f, 0.05f, 0.05f);
                foreach (float y in scaffold ? new[] { 0.1f, back * 0.5f } : new[] { back * 0.55f })
                    on.Bar(Steel, a, on.depth + 0.12f, y, next, on.depth + 0.12f, y, wide * 0.8f, wide * 0.8f);
            }
            if (!detail) return;
            foreach (bool end in new[] { false, true })
            {
                if (end ? !endCap : !startCap) continue;
                float a = end ? on.Total + 0.08f : -0.08f;
                for (float d = s.rowDepth * 2f; d < on.depth - 0.5f; d += s.rowDepth * 2f)
                {
                    float y = Mathf.Lerp(s.frontHeight + 0.95f, back, d / on.depth);
                    on.Bar(Steel, a, d, -Below, a, d, y, wide * 0.8f, wide * 0.8f);
                }
            }
        }

        /// <summary>A roof leaning up towards the track on posts and rafters; a hanging edge in front, on scaffolds a truss.</summary>
        static void Shed(Site on, bool detail, bool scaffold)
        {
            var s = on.s;
            float front = -1.1f, back = on.depth + 0.7f, yBack = on.top + 2.5f, yFront = yBack + (scaffold ? 0.5f : 1.5f);
            float Y(float d) => Mathf.Lerp(yFront, yBack, (d - front) / (back - front));
            int stride = detail ? 1 : 2;
            for (int i = 0; i < on.Last; i += stride)
            {
                int j = Mathf.Min(i + stride, on.Last);
                on.Strip(Membrane, i, j, front, yFront + 0.12f, back, yBack + 0.12f);
                // the underside, seen from the road
                on.Strip(Membrane, i, j, front, yFront, back, yBack, -1f);
                on.Strip(Steel, i, j, back, yBack - 0.08f, back, yBack + 0.14f, 1f);
                if (scaffold) on.Strip(Fascia, i, j, front - 0.02f, yFront - 0.5f, front - 0.02f, yFront + 0.16f, -1f);
                else on.Strip(Fascia, i, j, front - 0.02f, yFront - 0.62f, front - 0.02f, yFront + 0.16f, -1f, new Vector2(0f, 0.78f), new Vector2(1f, 0f));
            }
            int bays = Mathf.Max(1, Mathf.RoundToInt(on.Total / s.bayWidth));
            float wide = scaffold ? 0.12f : 0.2f;
            for (int b = 0; b <= bays; b++)
            {
                float a = on.Total * b / bays;
                on.Bar(Steel, a, on.depth + 0.12f, on.top, a, on.depth + 0.12f, Y(on.depth), wide, wide);
                on.Bar(Steel, a, -0.12f, s.frontHeight - 0.3f, a, -0.12f, Y(0f) - 0.05f, wide, wide);
                on.Bar(Steel, a, front + 0.05f, yFront - 0.13f, a, back - 0.05f, yBack - 0.13f, wide * 0.8f, 0.24f);
                if (!detail) continue;
                // knees under the rafter
                on.Bar(Steel, a, -0.12f, Y(0f) - 1.3f, a, 1.1f, Y(1.1f) - 0.2f, wide * 0.7f, wide * 0.7f);
                on.Bar(Steel, a, on.depth + 0.1f, Y(on.depth) - 1.3f, a, on.depth - 1.1f, Y(on.depth - 1.1f) - 0.2f, wide * 0.7f, wide * 0.7f);
            }
        }

        /// <summary>Shade sails: a cloth a bay, two opposite corners high and two low, its edges hollow; every other one of the second cloth.</summary>
        static void Sails(Site on, bool detail)
        {
            var s = on.s;
            int bays = Mathf.Max(1, Mathf.RoundToInt(on.Total / s.bayWidth)), grid = detail ? 6 : 3;
            float low = on.top + 2.1f, high = on.top + 4.3f, front = -1.4f, back = on.depth + 0.9f;
            float High(int b, bool behind) => (b % 2 == 0) == behind ? low : high;
            for (int b = 0; b < bays; b++)
            {
                float a0 = on.Total * b / bays, a1 = on.Total * (b + 1) / bays;
                Vector3 Cloth(float u, float v)
                {
                    // each edge drawn in towards the middle
                    float x = 2f * u - 1f, z = 2f * v - 1f;
                    float uu = 0.5f + 0.5f * x * (1f - 0.13f * (1f - z * z)), vv = 0.5f + 0.5f * z * (1f - 0.13f * (1f - x * x));
                    float y = Mathf.Lerp(Mathf.Lerp(High(b, false), High(b + 1, false), u), Mathf.Lerp(High(b, true), High(b + 1, true), u), v);
                    return on.Point(Mathf.Lerp(a0 + 0.12f, a1 - 0.12f, uu), Mathf.Lerp(front, back, vv), y);
                }
                foreach (float side in new[] { 1f, -1f })
                {
                    on.m.Submesh(b % 2 == 0 ? Membrane : Fascia);
                    int first = on.m.vertices.Count;
                    for (int i = 0; i <= grid; i++)
                    for (int j = 0; j <= grid; j++)
                    {
                        float u = (float)i / grid, v = (float)j / grid;
                        var normal = Vector3.Cross(Cloth(u, v + 0.02f) - Cloth(u, v - 0.02f), Cloth(u + 0.02f, v) - Cloth(u - 0.02f, v)).normalized;
                        if (normal.y < 0f) normal = -normal;
                        on.m.Add(Cloth(u, v), normal * side, new Vector2(u * (a1 - a0), v * (back - front)));
                    }
                    for (int i = 0; i < grid; i++)
                    for (int j = 0; j < grid; j++)
                    {
                        int k = first + i * (grid + 1) + j;
                        on.m.Quad(k, k + grid + 1, k + grid + 2, k + 1);
                    }
                }
            }
            for (int b = 0; b <= bays; b++)
            {
                float a = on.Total * b / bays;
                // masts lean out against the pull
                on.Bar(Steel, a, back + 0.1f, -Below, a, back + 0.45f, High(b, true) + 0.35f, 0.2f, 0.2f);
                on.Bar(Steel, a, -0.35f, -Below, a, front - 0.1f, High(b, false) + 0.35f, 0.16f, 0.16f);
            }
        }

        /// <summary>A white tent of peaked bays on masts.</summary>
        static void Tent(Site on)
        {
            var s = on.s;
            int bays = Mathf.Max(1, Mathf.RoundToInt(on.Total / s.bayWidth));
            float edge = on.top + 3f, peak = on.top + 7f;
            const int Grid = 6;
            const float FrontReach = -1.8f;
            float backReach = on.depth + 0.8f;
            for (int b = 0; b < bays; b++)
            {
                float a0 = on.Total * b / bays, a1 = on.Total * (b + 1) / bays;
                foreach (float sideUp in new[] { 1f, -1f })
                {
                    int first = on.m.vertices.Count;
                    for (int i = 0; i <= Grid; i++)
                    for (int j = 0; j <= Grid; j++)
                    {
                        float u = (float)i / Grid, v = (float)j / Grid;
                        float uu = 2f * u - 1f, vv = 2f * v - 1f;
                        float r = Mathf.Min(1f, Mathf.Sqrt(uu * uu + vv * vv) / Mathf.Sqrt(2f));
                        float y = edge - 0.55f * (1f - uu * uu * vv * vv) + (peak - edge + 0.55f) * Mathf.Pow(1f - r, 2.4f);
                        on.m.Add(on.Point(Mathf.Lerp(a0, a1, u), Mathf.Lerp(FrontReach, backReach, v), y), Vector3.up * sideUp, new Vector2(u, v));
                    }
                    on.m.Submesh(Membrane);
                    for (int i = 0; i < Grid; i++)
                    for (int j = 0; j < Grid; j++)
                    {
                        int v00 = first + i * (Grid + 1) + j;
                        on.m.Quad(v00, v00 + Grid + 1, v00 + Grid + 2, v00 + 1);
                    }
                }
                float middle = (a0 + a1) * 0.5f, across = (FrontReach + backReach) * 0.5f;
                on.Bar(Steel, middle, across, peak - 0.3f, middle, across, peak + 1.5f, 0.12f, 0.12f);
            }
            for (int b = 0; b <= bays; b++)
            {
                float a = on.Total * b / bays;
                on.Bar(Steel, a, backReach + 0.2f, -Below, a, backReach + 0.2f, edge + 0.6f, 0.35f, 0.35f);
                on.Bar(Steel, a, FrontReach + 0.2f, s.frontHeight, a, FrontReach + 0.2f, edge - 0.4f, 0.14f, 0.14f);
            }
        }
    }
}
