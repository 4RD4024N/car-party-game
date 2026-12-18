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
    /// A curved stand's mesh: front wall with a lit fascia, rows of benches climbing back, aisles, a back wall, end walls,
    /// and a tent roof of peaked bays on masts. Submeshes: structure, seat, skin (none here), membrane, steel, fascia. The
    /// fans are a mesh of their own (skin, then one per crowd colour), as they cast no shadow; from afar each is a card of
    /// CarParty/Race Crowd in the stand's seventh submesh, benches included.
    /// </summary>
    public static class CurvedStandBuilder
    {
        public const int CardSubmesh = 6;
        const float Below = 1.5f;

        /// <param name="startCap">Close the first station with an end wall.</param>
        /// <param name="detail">Modelled benches; from afar they and the fans are cards.</param>
        /// <param name="cards">Crowd colours of the far view's cards; 0: none.</param>
        public static Mesh Build(CurvedStand stand, VenueStands s, int seed, string name, bool startCap = true,
            bool endCap = true, bool detail = true, int cards = 0)
        {
            var m = new MeshData();
            int n = stand.front.Count;
            var along = new float[n];
            for (int i = 1; i < n; i++) along[i] = along[i - 1] + Vector3.Distance(stand.front[i - 1], stand.front[i]);
            float total = along[n - 1];
            float depth = s.rows * s.rowDepth;
            float top = s.frontHeight + s.rows * s.rowRise;

            Vector3 At(int i, float d, float y) => stand.front[i] + stand.outward[i] * d + Vector3.up * y;

            for (int i = 0; i < n - 1; i++)
            {
                // front wall and its lit band
                Wall(m, 0, At(i, 0f, -Below), At(i + 1, 0f, -Below), At(i + 1, 0f, s.frontHeight), At(i, 0f, s.frontHeight), stand, i, -1f);
                Wall(m, 5, At(i, -0.03f, s.frontHeight - 0.7f), At(i + 1, -0.03f, s.frontHeight - 0.7f), At(i + 1, -0.03f, s.frontHeight - 0.2f),
                    At(i, -0.03f, s.frontHeight - 0.2f), stand, i, -1f);
                bool aisle = Aisle(along[i], s.aisleSpacing) || Aisle(along[i + 1], s.aisleSpacing);
                for (int r = 0; r < s.rows; r++)
                {
                    float d0 = r * s.rowDepth, d1 = d0 + s.rowDepth;
                    float y0 = s.frontHeight + r * s.rowRise, y1 = y0 + s.rowRise;
                    Flat(m, 0, At(i, d0, y1), At(i + 1, d0, y1), At(i + 1, d1, y1), At(i, d1, y1));
                    Wall(m, 0, At(i, d0, y0), At(i + 1, d0, y0), At(i + 1, d0, y1), At(i, d0, y1), stand, i, -1f);
                    if (aisle) continue;
                    if (!detail)
                    {
                        // a bench seen from afar is its front and back as one sheet, leaning back
                        if (cards > 0)
                            Card(m, At(i, d0 + 0.3f, y1), At(i + 1, d0 + 0.3f, y1), At(i + 1, d0 + 0.72f, y1 + 0.9f), At(i, d0 + 0.72f, y1 + 0.9f),
                                Facing(stand, i), 0f, 0.9f, -1f, 0f);
                        continue;
                    }
                    // bench: seat, its front, the backrest
                    Flat(m, 1, At(i, d0 + 0.3f, y1 + 0.42f), At(i + 1, d0 + 0.3f, y1 + 0.42f), At(i + 1, d0 + 0.7f, y1 + 0.42f), At(i, d0 + 0.7f, y1 + 0.42f));
                    Wall(m, 1, At(i, d0 + 0.3f, y1), At(i + 1, d0 + 0.3f, y1), At(i + 1, d0 + 0.3f, y1 + 0.42f), At(i, d0 + 0.3f, y1 + 0.42f), stand, i, -1f);
                    Wall(m, 1, At(i, d0 + 0.72f, y1 + 0.42f), At(i + 1, d0 + 0.72f, y1 + 0.42f), At(i + 1, d0 + 0.72f, y1 + 0.9f),
                        At(i, d0 + 0.72f, y1 + 0.9f), stand, i, -1f);
                }
                // back wall, both faces
                Wall(m, 0, At(i, depth, -Below), At(i + 1, depth, -Below), At(i + 1, depth, top + 1.2f), At(i, depth, top + 1.2f), stand, i, 1f);
                Wall(m, 0, At(i, depth, -Below), At(i + 1, depth, -Below), At(i + 1, depth, top + 1.2f), At(i, depth, top + 1.2f), stand, i, -1f);
                Flat(m, 0, At(i, depth - 0.01f, top + 1.2f), At(i + 1, depth - 0.01f, top + 1.2f), At(i + 1, depth + 0.3f, top + 1.2f), At(i, depth + 0.3f, top + 1.2f));
            }
            // end walls: the rake's profile
            foreach (int i in new[] { 0, n - 1 })
            {
                if (i == 0 ? !startCap : !endCap) continue;
                var tangent = (stand.front[Mathf.Min(i + 1, n - 1)] - stand.front[Mathf.Max(i - 1, 0)]).normalized;
                var normal = i == 0 ? -tangent : tangent;
                int v = m.vertices.Count;
                m.Add(At(i, 0f, -Below), normal, Vector2.zero);
                m.Add(At(i, 0f, s.frontHeight + 0.3f), normal, Vector2.zero);
                m.Add(At(i, depth, top + 1.2f), normal, Vector2.zero);
                m.Add(At(i, depth, -Below), normal, Vector2.zero);
                m.Submesh(0);
                m.Quad(v, v + 1, v + 2, v + 3);
            }

            if (!detail && cards > 0) Crowd(m, stand, s, along, cards, seed, true);
            if (s.roof) Roof(m, stand, s, along, depth, top);
            return m.ToMesh(name);
        }

        /// <summary>The fans as modelled for close by: submesh 0 skin, then one per crowd colour. Null without any.</summary>
        public static Mesh Fans(CurvedStand stand, VenueStands s, int crowdColours, int seed, string name)
        {
            var m = new MeshData();
            var along = new float[stand.front.Count];
            for (int i = 1; i < along.Length; i++) along[i] = along[i - 1] + Vector3.Distance(stand.front[i - 1], stand.front[i]);
            Crowd(m, stand, s, along, crowdColours, seed, false);
            return m.Empty ? null : m.ToMesh(name);
        }

        // towards the road and up a little: a seated crowd catches the sky
        static Vector3 Facing(CurvedStand stand, int i) => (-stand.outward[i] + Vector3.up * 0.45f).normalized;

        static void Card(MeshData m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, float half, float height, float pick, float shoulder)
        {
            int v = m.vertices.Count;
            var extra = new Vector2(pick, shoulder);
            m.Submesh(CardSubmesh);
            m.Add(a, normal, new Vector2(-half, 0f), extra);
            m.Add(b, normal, new Vector2(half, 0f), extra);
            m.Add(c, normal, new Vector2(half, height), extra);
            m.Add(d, normal, new Vector2(-half, height), extra);
            m.Quad(v, v + 1, v + 2, v + 3);
        }

        static bool Aisle(float along, float spacing) => Mathf.Repeat(along, spacing) < 1.3f;

        // the same seed gives the same fans in the same seats, boxes or cards
        static void Crowd(MeshData m, CurvedStand stand, VenueStands s, float[] along, int colours, int seed, bool cards)
        {
            if (colours <= 0 || s.crowd <= 0f) return;
            var random = new System.Random(seed);
            int n = stand.front.Count;
            float total = along[n - 1];
            for (int r = 0; r < s.rows; r++)
            {
                float y1 = s.frontHeight + (r + 1) * s.rowRise;
                for (float a = 0.6f; a < total - 0.6f; a += 0.58f)
                {
                    double keep = random.NextDouble(), stand_ = random.NextDouble(), pick = random.NextDouble(), jitter = random.NextDouble();
                    if (keep > s.crowd || Aisle(a, s.aisleSpacing) || Aisle(a + 0.3f, s.aisleSpacing)) continue;
                    int i = 0;
                    while (i < n - 2 && along[i + 1] < a) i++;
                    float t = Mathf.InverseLerp(along[i], along[i + 1], a);
                    var foot = Vector3.Lerp(stand.front[i], stand.front[i + 1], t);
                    var outward = Vector3.Lerp(stand.outward[i], stand.outward[i + 1], t).normalized;
                    var tangent = (stand.front[i + 1] - stand.front[i]).normalized;
                    bool up = stand_ < 0.22;
                    float d = r * s.rowDepth + (up ? 0.45f : 0.52f);
                    float h = up ? 0.62f : 0.48f;
                    var body = foot + outward * d + Vector3.up * (y1 + (up ? 0f : 0.42f)) + tangent * (float)(jitter - 0.5) * 0.12f;
                    int clothes = (int)(pick * colours) % colours;
                    if (cards)
                    {
                        // the shader finds a fan's middle from this: across is up × the way it faces
                        var across = Vector3.Cross(Vector3.up, -stand.outward[i]).normalized * 0.19f;
                        var up_ = Vector3.up * (h + 0.24f);
                        var front = body - outward * 0.13f;
                        Card(m, front - across, front + across, front + across + up_, front - across + up_, Facing(stand, i), 0.19f, h + 0.24f, clothes, h);
                        continue;
                    }
                    m.Submesh(1 + clothes);
                    // nobody sees their backs: the stand's own wall is behind them
                    m.Box(body, tangent, outward, new Vector3(0.38f, h, 0.26f), back: false);
                    m.Submesh(0);
                    m.Box(body + Vector3.up * (h + 0.02f), tangent, outward, new Vector3(0.2f, 0.22f, 0.2f), back: false);
                }
            }
        }

        static void Roof(MeshData m, CurvedStand stand, VenueStands s, float[] along, float depth, float top)
        {
            int n = stand.front.Count;
            float total = along[n - 1];
            int bays = Mathf.Max(1, Mathf.RoundToInt(total / s.bayWidth));
            float edge = top + 3f, peak = top + 7f;
            const int Grid = 6;
            const float FrontReach = -1.8f;
            float backReach = depth + 0.8f;

            Vector3 Point(float a, float d, float y)
            {
                int i = 0;
                while (i < n - 2 && along[i + 1] < a) i++;
                float t = Mathf.InverseLerp(along[i], along[i + 1], a);
                var outward = Vector3.Lerp(stand.outward[i], stand.outward[i + 1], t).normalized;
                return Vector3.Lerp(stand.front[i], stand.front[i + 1], t) + outward * d + Vector3.up * y;
            }

            for (int b = 0; b < bays; b++)
            {
                float a0 = total * b / bays, a1 = total * (b + 1) / bays;
                foreach (float sideUp in new[] { 1f, -1f })
                {
                    int first = m.vertices.Count;
                    for (int i = 0; i <= Grid; i++)
                    for (int j = 0; j <= Grid; j++)
                    {
                        float u = (float)i / Grid, v = (float)j / Grid;
                        float uu = 2f * u - 1f, vv = 2f * v - 1f;
                        float r = Mathf.Min(1f, Mathf.Sqrt(uu * uu + vv * vv) / Mathf.Sqrt(2f));
                        float y = edge - 0.55f * (1f - uu * uu * vv * vv) + (peak - edge + 0.55f) * Mathf.Pow(1f - r, 2.4f);
                        m.Add(Point(Mathf.Lerp(a0, a1, u), Mathf.Lerp(FrontReach, backReach, v), y), Vector3.up * sideUp, new Vector2(u, v));
                    }
                    m.Submesh(3);
                    for (int i = 0; i < Grid; i++)
                    for (int j = 0; j < Grid; j++)
                    {
                        int v00 = first + i * (Grid + 1) + j;
                        m.Quad(v00, v00 + Grid + 1, v00 + Grid + 2, v00 + 1);
                    }
                }
                // a mast at the back of each bay's edge, a slim column at its front, the peak's tip
                m.Submesh(4);
                var back = Point(a0, backReach + 0.2f, -Below);
                var forward = Point(a0 + 0.01f, 0f, 0f) - Point(a0, 0f, 0f);
                var right = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.right;
                var outward = Vector3.Cross(right, Vector3.up).normalized;
                m.Box(back, right, outward, new Vector3(0.35f, edge + 0.6f + Below, 0.35f));
                m.Box(Point(a0, FrontReach + 0.2f, s.frontHeight), right, outward, new Vector3(0.14f, edge - s.frontHeight - 0.4f, 0.14f));
                m.Box(Point((a0 + a1) * 0.5f, (FrontReach + backReach) * 0.5f, peak - 0.3f), right, outward, new Vector3(0.12f, 1.8f, 0.12f));
            }
            {
                float a = total;
                var forward = Point(a, 0f, 0f) - Point(a - 0.01f, 0f, 0f);
                var right = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.right;
                var outward = Vector3.Cross(right, Vector3.up).normalized;
                m.Box(Point(a, backReach + 0.2f, -Below), right, outward, new Vector3(0.35f, edge + 0.6f + Below, 0.35f));
                m.Box(Point(a, FrontReach + 0.2f, s.frontHeight), right, outward, new Vector3(0.14f, edge - s.frontHeight - 0.4f, 0.14f));
            }
        }

        // a quad facing towards (+1) or away from (-1) the stand's outward direction at station i
        static void Wall(MeshData m, int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d, CurvedStand stand, int i, float facing)
        {
            var normal = Vector3.Lerp(stand.outward[i], stand.outward[i + 1], 0.5f).normalized * facing;
            int v = m.vertices.Count;
            m.Submesh(submesh);
            m.Add(a, normal, new Vector2(0f, 0f));
            m.Add(b, normal, new Vector2(1f, 0f));
            m.Add(c, normal, new Vector2(1f, 1f));
            m.Add(d, normal, new Vector2(0f, 1f));
            m.Quad(v, v + 1, v + 2, v + 3);
        }

        static void Flat(MeshData m, int submesh, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int v = m.vertices.Count;
            m.Submesh(submesh);
            m.Add(a, Vector3.up, new Vector2(0f, 0f));
            m.Add(b, Vector3.up, new Vector2(1f, 0f));
            m.Add(c, Vector3.up, new Vector2(1f, 1f));
            m.Add(d, Vector3.up, new Vector2(0f, 1f));
            m.Quad(v, v + 1, v + 2, v + 3);
        }
    }
}
