using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Modes
{
    /// <summary>The meshes of a stunt course's pieces: the look in one mesh with a list per material, and the same surfaces as a solid.</summary>
    public static class StuntCourseShape
    {
        public enum Skin { Asphalt, Line, Kerb, Rail, Cap, Shell, Panel, Glass, Glow }
        public const int Skins = 9;

        const float KerbFrom = 5.1f, LineFrom = 4.88f, RailHigh = 0.95f, RailWide = 0.4f, Thick = 0.8f, TubeThick = 0.3f;
        /// <summary>Metres between two ribs of a tube.</summary>
        const float RibEvery = 9f, RibWide = 1.2f;

        /// <summary>One mesh being filled: points with their normal and the track's metres, and triangles by material.</summary>
        public sealed class Builder
        {
            readonly List<Vector3> points = new(), normals = new();
            readonly List<Vector4> tangents = new();
            readonly List<Vector2> metres = new(), across = new();
            readonly List<int>[] triangles;

            public Builder(int lists)
            {
                triangles = new List<int>[lists];
                for (int i = 0; i < lists; i++) triangles[i] = new List<int>();
            }

            public int Point(Vector3 p, Vector3 normal, Vector3 along, float x, float y)
            {
                points.Add(p);
                normals.Add(normal);
                tangents.Add(new Vector4(along.x, along.y, along.z, 1f));
                metres.Add(new Vector2(x, y));
                across.Add(new Vector2((x + KerbFrom) / (2f * KerbFrom), 0f));
                return points.Count - 1;
            }

            /// <summary>Two triangles facing the side their normals do: a and b go across, c and d the same further along.</summary>
            public void Quad(int list, int a, int b, int c, int d)
            {
                Vector3 facing = Vector3.Cross(points[c] - points[a], points[b] - points[a]) + Vector3.Cross(points[d] - points[c], points[b] - points[c]);
                bool turned = Vector3.Dot(facing, normals[a] + normals[d]) < 0f;
                var t = triangles[Mathf.Min(list, triangles.Length - 1)];
                if (turned) { t.Add(a); t.Add(b); t.Add(c); t.Add(b); t.Add(d); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); t.Add(b); t.Add(c); t.Add(d); }
            }

            /// <summary>Takes over all of another builder's shape, turned and moved.</summary>
            public void AddMoved(Builder other, Quaternion turn, Vector3 by)
            {
                int first = points.Count;
                foreach (var p in other.points) points.Add(turn * p + by);
                foreach (var n in other.normals) normals.Add(turn * n);
                foreach (var t in other.tangents)
                {
                    Vector3 along = turn * (Vector3)t;
                    tangents.Add(new Vector4(along.x, along.y, along.z, t.w));
                }
                metres.AddRange(other.metres);
                across.AddRange(other.across);
                for (int i = 0; i < triangles.Length; i++)
                    foreach (int k in other.triangles[i]) triangles[i].Add(first + k);
            }

            public Mesh Make(string name, out List<int> used)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(points);
                mesh.SetNormals(normals);
                mesh.SetTangents(tangents);
                mesh.SetUVs(0, metres);
                mesh.SetUVs(1, across);
                used = new List<int>();
                for (int i = 0; i < triangles.Length; i++) if (triangles[i].Count > 0) used.Add(i);
                mesh.subMeshCount = used.Count;
                for (int i = 0; i < used.Count; i++) mesh.SetTriangles(triangles[used[i]], i);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // the surface from edge to edge: kerb, edge line, lanes, line, kerb (metres from the middle)
        static readonly (float from, float to, Skin skin)[] Lanes = Cut(5);
        const int WallCuts = 14;

        static (float, float, Skin)[] Cut(int perSide)
        {
            var cuts = new List<(float, float, Skin)> { (-StuntPieceKit.Half, -KerbFrom, Skin.Kerb), (-KerbFrom, -LineFrom, Skin.Line) };
            for (int i = 0; i < perSide * 2; i++)
                cuts.Add((Mathf.Lerp(-LineFrom, LineFrom, i / (perSide * 2f)), Mathf.Lerp(-LineFrom, LineFrom, (i + 1) / (perSide * 2f)), Skin.Asphalt));
            cuts.Add((LineFrom, KerbFrom, Skin.Line));
            cuts.Add((KerbFrom, StuntPieceKit.Half, Skin.Kerb));
            return cuts.ToArray();
        }

        /// <summary>Adds a placed piece's road to a look (a list per <see cref="Skin"/>) and to a solid (one list). The end of the road so far is where it goes on from,
        /// to the bit: where two solids' corners are not the very same, wheels and hull catch on the seam.</summary>
        public static void Add(in StuntCourse.Placed placed, Builder look, Builder solid, ref StuntSpot? end)
        {
            var piece = placed.piece;
            bool tube = piece.Rolls;
            foreach (var (from, to, bare) in Runs(piece))
            {
                int count = Mathf.Max(1, Mathf.CeilToInt((to - from) / piece.Step));
                var spots = new StuntSpot[count + 1];
                var at = new float[count + 1];
                for (int i = 0; i <= count; i++)
                {
                    float u = Mathf.Lerp(from, to, i / (float)count);
                    spots[i] = placed.At(u);
                    at[i] = placed.along + u;
                }
                if (from == 0f && !piece.OpenStart && end.HasValue) spots[0] = end.Value;
                end = to >= piece.Length && !piece.OpenEnd ? spots[^1] : null;
                Rails(spots, at, look, solid);
                if (bare)
                {
                    Beams(spots, at, look, solid);
                    continue;
                }
                Surface(spots, at, tube, look, solid);
                Shell(spots, at, tube, look, solid);
                // at a door the rails run on
                if (from > 0f || piece.OpenStart) Cap(spots[0], at[0], -1f, look, solid, piece.OpenStart || piece.HasGap);
                if (to < piece.Length || piece.OpenEnd) Cap(spots[^1], at[^1], 1f, look, solid, piece.OpenEnd || piece.HasGap);
            }
        }

        // a piece's stretches cut at its doors: there only the rails go on (bare)
        static IEnumerable<(float from, float to, bool bare)> Runs(StuntPiece piece)
        {
            foreach (var (from, to) in piece.Stretches())
            {
                float at = from;
                foreach (var hazard in piece.Hazards)
                {
                    if (hazard.Kind != StuntHazard.Sort.Door) continue;
                    if (hazard.U - hazard.Size > at + 0.01f) yield return (at, hazard.U - hazard.Size, false);
                    yield return (hazard.U - hazard.Size, hazard.U + hazard.Size, true);
                    at = hazard.U + hazard.Size;
                }
                if (to > at) yield return (at, to, false);
            }
        }

        // what carries the rails past a hole in the road
        static void Beams(StuntSpot[] spots, float[] at, Builder look, Builder solid)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                void Strip(float x0, float y0, float x1, float y1, Vector3 normal)
                {
                    for (int i = 1; i < spots.Length; i++)
                    {
                        int Put(Builder into, int k, float x, float y) =>
                            into.Point(spots[k].middle + spots[k].Right * (side * x) + spots[k].up * y, normal, spots[k].forward, x + y, at[k]);
                        look.Quad((int)Skin.Shell, Put(look, i - 1, x0, y0), Put(look, i - 1, x1, y1), Put(look, i, x0, y0), Put(look, i, x1, y1));
                        solid.Quad(0, Put(solid, i - 1, x0, y0), Put(solid, i - 1, x1, y1), Put(solid, i, x0, y0), Put(solid, i, x1, y1));
                    }
                }
                Strip(StuntPieceKit.Half, 0f, StuntPieceKit.Half, -Thick, -side * spots[0].Right);
                Strip(StuntPieceKit.Half, -Thick, StuntPieceKit.Half + RailWide, -Thick, -spots[0].up);
            }
        }

        static bool Rib(float along) => Mathf.Repeat(along, RibEvery) < RibWide;

        // where a place across the usual road is on a wider one: kerbs and lines keep their width, the asphalt between grows
        static float Wide(in StuntSpot spot, float x)
        {
            float more = spot.half - StuntPieceKit.Half;
            return more == 0f ? x : x + more * Mathf.Clamp(x / LineFrom, -1f, 1f);
        }

        static void Surface(StuntSpot[] spots, float[] at, bool tube, Builder look, Builder solid)
        {
            foreach (var (x0, x1, skin) in Lanes)
                Strip(spots, at, (s, _) => Wide(s, x0), (s, _) => Wide(s, x1), 0f, false, i => (int)skin, look, solid);
            if (!tube) return;
            // what the road grows by as it rolls up: painted to shoulder height, windows over it, a lit rib every so often
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < WallCuts; k++)
                {
                    float a = k / (float)WallCuts, b = (k + 1) / (float)WallCuts;
                    float sign = side;
                    int cut = k;
                    int SkinAt(int i) => Rib(at[i]) ? (int)(cut is 3 or 10 ? Skin.Glow : Skin.Cap) : (int)(cut < 4 ? Skin.Panel : Skin.Glass);
                    Strip(spots, at, (s, _) => sign * Mathf.Lerp(s.half, s.Reach, a), (s, _) => sign * Mathf.Lerp(s.half, s.Reach, b), 0f, false, SkinAt, look, solid);
                    // the outside of what is not glass
                    Strip(spots, at, (s, _) => sign * Mathf.Lerp(s.half, s.Reach, a), (s, _) => sign * Mathf.Lerp(s.half, s.Reach, b), -TubeThick, true,
                        i => Rib(at[i]) ? (int)Skin.Cap : cut < 4 ? (int)Skin.Shell : -1, look, null);
                }
        }

        // a band of the cross-section along the spots, raised off the surface by lift, facing up from it or away under it; none where it has no width or skin
        static void Strip(StuntSpot[] spots, float[] at, System.Func<StuntSpot, int, float> from, System.Func<StuntSpot, int, float> to, float lift, bool under,
            System.Func<int, int> skin, Builder look, Builder solid)
        {
            (int a, int b) last = (-1, -1), lastSolid = (-1, -1);
            for (int i = 0; i < spots.Length; i++)
            {
                var spot = spots[i];
                float x0 = from(spot, i), x1 = to(spot, i);
                Vector3 p0 = spot.On(x0, out var n0), p1 = spot.On(x1, out var n1);
                p0 += n0 * lift;
                p1 += n1 * lift;
                if (under) (n0, n1) = (-n0, -n1);
                (int, int) here = (look.Point(p0, n0, spot.forward, x0, at[i]), look.Point(p1, n1, spot.forward, x1, at[i]));
                (int, int) hereSolid = solid == null ? (-1, -1) : (solid.Point(p0, n0, spot.forward, x0, at[i]), solid.Point(p1, n1, spot.forward, x1, at[i]));
                bool wide = Mathf.Abs(x1 - x0) > 0.004f || i > 0 && Mathf.Abs(to(spots[i - 1], i - 1) - from(spots[i - 1], i - 1)) > 0.004f;
                if (i > 0 && wide)
                {
                    int list = skin(i - 1);
                    if (list >= 0) look.Quad(list, last.a, last.b, here.Item1, here.Item2);
                    if (solid != null) solid.Quad(0, lastSolid.a, lastSolid.b, hereSolid.Item1, hereSolid.Item2);
                }
                last = here;
                lastSolid = hereSolid;
            }
        }

        // a rail sinks away as the road rolls up: inside a tube the wall does its job
        static float RailAt(in StuntSpot spot) => RailHigh * (1f - StuntCurve.Smooth(spot.curl * 3f));

        static void Rails(StuntSpot[] spots, float[] at, Builder look, Builder solid)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                var last = new int[6];
                var lastSolid = new int[6];
                for (int i = 0; i < spots.Length; i++)
                {
                    var spot = spots[i];
                    float high = RailAt(spot);
                    Vector3 foot = spot.On(side * spot.Reach, out var normal), out_ = Vector3.Cross(normal, spot.forward) * side;
                    Vector3 top = foot + normal * high, far = top + out_ * RailWide, low = far - normal * (high + (spot.curl > 0f ? TubeThick : Thick));
                    var here = new int[6];
                    var hereSolid = new int[6];
                    void Put(int k, Vector3 p, Vector3 n)
                    {
                        here[k] = look.Point(p, n, spot.forward, side * (spot.half + k * 0.3f), at[i]);
                        hereSolid[k] = solid.Point(p, n, spot.forward, 0f, 0f);
                    }
                    Put(0, foot, -out_);
                    Put(1, top, -out_);
                    Put(2, top, normal);
                    Put(3, far, normal);
                    Put(4, far, out_);
                    Put(5, low, out_);
                    if (i > 0 && Mathf.Max(high, RailAt(spots[i - 1])) > 0.01f)
                        for (int f = 0; f < 3; f++)
                        {
                            look.Quad((int)(f == 1 ? Skin.Cap : Skin.Rail), last[f * 2], last[f * 2 + 1], here[f * 2], here[f * 2 + 1]);
                            solid.Quad(0, lastSolid[f * 2], lastSolid[f * 2 + 1], hereSolid[f * 2], hereSolid[f * 2 + 1]);
                        }
                    last = here;
                    lastSolid = hereSolid;
                }
            }
        }

        // the underside: a slab with a keel, thinner under a tube's floor
        static void Shell(StuntSpot[] spots, float[] at, bool tube, Builder look, Builder solid)
        {
            if (tube)
            {
                for (int k = 0; k < 6; k++)
                {
                    float a = Mathf.Lerp(-1f, 1f, k / 6f), b = Mathf.Lerp(-1f, 1f, (k + 1) / 6f);
                    Strip(spots, at, (s, _) => a * (s.half + RailWide * (1f - s.curl)), (s, _) => b * (s.half + RailWide * (1f - s.curl)), -TubeThick, true, _ => (int)Skin.Shell, look, solid);
                }
                return;
            }
            const float keel = 2.6f, deep = 1.5f;
            (float x, float y)[] outline = { (-StuntPieceKit.Half - RailWide, -Thick), (-keel, -deep), (keel, -deep), (StuntPieceKit.Half + RailWide, -Thick) };
            for (int k = 0; k < 3; k++)
            {
                var (x0, y0) = outline[k];
                var (x1, y1) = outline[k + 1];
                (int a, int b) last = default, lastSolid = default;
                for (int i = 0; i < spots.Length; i++)
                {
                    var spot = spots[i];
                    Vector3 right = spot.Right, normal = (right * (y1 - y0) - spot.up * (x1 - x0)).normalized;
                    float more = spot.half - StuntPieceKit.Half, more0 = more * Mathf.Sign(x0), more1 = more * Mathf.Sign(x1);
                    Vector3 p0 = spot.middle + right * (x0 + more0) + spot.up * y0, p1 = spot.middle + right * (x1 + more1) + spot.up * y1;
                    (int a, int b) here = (look.Point(p0, normal, spot.forward, x0, at[i]), look.Point(p1, normal, spot.forward, x1, at[i]));
                    (int a, int b) hereSolid = (solid.Point(p0, normal, spot.forward, 0f, 0f), solid.Point(p1, normal, spot.forward, 0f, 0f));
                    if (i > 0)
                    {
                        look.Quad((int)Skin.Shell, last.a, last.b, here.a, here.b);
                        solid.Quad(0, lastSolid.a, lastSolid.b, hereSolid.a, hereSolid.b);
                    }
                    (last, lastSolid) = (here, hereSolid);
                }
            }
        }

        // a jump's open end: the slab's edge in the piece's bright colour
        static void Cap(in StuntSpot spot, float at, float ahead, Builder look, Builder solid, bool rails)
        {
            Vector3 right = spot.Right, up = spot.up, facing = spot.forward * ahead, middle = spot.middle;
            void Face(float x0, float x1, float y0, float y1, float y0b, float y1b)
            {
                int Put(Builder into, float x, float y) => into.Point(middle + right * x + up * y, facing, right, x, at);
                look.Quad((int)Skin.Cap, Put(look, x0, y0), Put(look, x1, y1), Put(look, x0, y0b), Put(look, x1, y1b));
                solid.Quad(0, Put(solid, x0, y0), Put(solid, x1, y1), Put(solid, x0, y0b), Put(solid, x1, y1b));
            }
            const float edge = StuntPieceKit.Half + RailWide;
            Face(-edge, -2.6f, -Thick, -1.5f, 0f, 0f);
            Face(-2.6f, 2.6f, -1.5f, -1.5f, 0f, 0f);
            Face(2.6f, edge, -1.5f, -Thick, 0f, 0f);
            for (int side = -1; rails && side <= 1; side += 2)
                Face(side > 0 ? StuntPieceKit.Half : -edge, side > 0 ? edge : -StuntPieceKit.Half, 0f, 0f, RailHigh, RailHigh);
        }

        /// <summary>Arrows pointing up the road on a speed pad, laid on the surface.</summary>
        public static Mesh PadArrows(in StuntCourse.Placed placed, in StuntPiece.Pad pad)
        {
            var arrows = new Builder(1);
            const float every = 3.5f, wide = 4.3f, back = 2.4f, thick = 1.1f, lift = 0.03f;
            int rows = Mathf.Max(2, Mathf.FloorToInt(pad.length / every));
            for (int k = 0; k < rows; k++)
            {
                float tip = pad.at - pad.length * 0.5f + (k + 1f) * pad.length / rows;
                for (int side = -1; side <= 1; side += 2)
                {
                    int Put(StuntCourse.Placed on, float x, float u)
                    {
                        var spot = on.At(u);
                        return arrows.Point(spot.On(x * side, out var n) + n * lift, n, spot.forward, x, u);
                    }
                    arrows.Quad(0, Put(placed, 0f, tip - thick), Put(placed, wide, tip - back - thick), Put(placed, 0f, tip), Put(placed, wide, tip - back));
                }
            }
            return arrows.Make("StuntPad", out _);
        }

        /// <summary>A pylon's shaft from its foot up: square, wider at the foot, with a head under the road.</summary>
        public static void Pylon(Builder into, Vector3 top, float foot, Vector3 along)
        {
            along = new Vector3(along.x, 0f, along.z).normalized;
            Vector3 across = Vector3.Cross(Vector3.up, along);
            float height = top.y - foot, wide = Mathf.Clamp(1.1f + height * 0.018f, 1.3f, 2.4f);
            void Block(float y0, float y1, float x0, float z0, float x1, float z1, Skin skin)
            {
                for (int s = 0; s < 4; s++)
                {
                    Vector3 facing = s switch { 0 => across, 1 => along, 2 => -across, _ => -along }, side = Vector3.Cross(Vector3.up, facing);
                    bool x = (s & 1) == 0;
                    float outLow = x ? x0 : z0, outHigh = x ? x1 : z1, halfLow = x ? z0 : x0, halfHigh = x ? z1 : x1;
                    int Put(float y, float o, float h) => into.Point(new Vector3(top.x, y, top.z) + facing * o + side * h, facing, Vector3.up, h, y);
                    into.Quad((int)skin, Put(y0, outLow, -halfLow), Put(y0, outLow, halfLow), Put(y1, outHigh, -halfHigh), Put(y1, outHigh, halfHigh));
                }
            }
            float head = top.y - 2.4f;
            Block(foot, head, wide, wide, wide * 0.7f, wide * 0.7f, Skin.Panel);
            Block(head, top.y, wide * 0.7f, wide * 0.7f, 4.4f, 1f, Skin.Panel);
            Block(head - 1.6f, head - 0.9f, wide * 0.7f + 0.12f, wide * 0.7f + 0.12f, wide * 0.7f + 0.12f, wide * 0.7f + 0.12f, Skin.Cap);
        }
    }
}
