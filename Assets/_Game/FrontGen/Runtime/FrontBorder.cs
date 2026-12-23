using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.FrontGen
{
    /// <summary>Draws the line round the strip, stretch by stretch, into meshes of about <see cref="Chunk"/> metres: near and far ones. The rocks of a Rocks stretch come back as scatter.</summary>
    public sealed class FrontBorder
    {
        public const float Chunk = 42f;
        /// <summary>Where cars are stopped, past the line (m): the pieces' faces stand on it.</summary>
        public const float Wall = 0.3f;

        const float BagLong = 0.68f, BagHigh = 0.24f, BagDeep = 0.42f;

        readonly FrontPlan plan;
        readonly System.Random random;

        public readonly struct Piece
        {
            public readonly FrontSketch near, far;
            public readonly Vector3 middle;
            public Piece(FrontSketch near, FrontSketch far, Vector3 middle) => (this.near, this.far, this.middle) = (near, far, middle);
        }

        public readonly List<Piece> pieces = new();
        public readonly List<(Vector2 at, float size)> rocks = new();

        FrontSketch near, far;
        Vector3 middle;

        public FrontBorder(FrontPlan plan)
        {
            this.plan = plan;
            random = plan.Random(6);
            foreach (var run in plan.runs)
            {
                int parts = Mathf.Max(1, Mathf.RoundToInt(run.Length / Chunk));
                for (int i = 0; i < parts; i++)
                {
                    float from = Mathf.Lerp(run.from, run.to, (float)i / parts), to = Mathf.Lerp(run.from, run.to, (i + 1f) / parts);
                    middle = On((from + to) * 0.5f, 0.5f);
                    near = new FrontSketch();
                    far = new FrontSketch();
                    switch (run.kind)
                    {
                        case BorderKind.Sandbags: Bags(from, to, 5, 0f); break;
                        case BorderKind.Wire: Wire(from, to); break;
                        case BorderKind.Logs: Logs(from, to); break;
                        case BorderKind.Trench: Trench(run, from, to); break;
                        case BorderKind.Hedgehogs: Hedgehogs(from, to); break;
                        case BorderKind.Rocks: Rocks(from, to); break;
                    }
                    if (!near.Empty) pieces.Add(new Piece(near, far, middle));
                }
            }
        }

        float Next(float from, float to) => FrontPlan.Next(random, from, to);

        Vector3 On(float along, float outward)
        {
            var at = plan.LineAt(along);
            var p = at.position + at.outward * outward;
            return new Vector3(p.x, plan.HeightAt(p.x, p.y), p.y);
        }

        // in the chunk's own space
        Vector3 At(float along, float outward, float up) => On(along, outward) - middle + Vector3.up * up;

        /// <summary>Along the line at a place, x out of the strip.</summary>
        Quaternion Along(float along, float outward = 0.5f)
        {
            Vector3 way = On(along + 0.4f, outward) - On(along - 0.4f, outward);
            return Quaternion.LookRotation(way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward);
        }

        Quaternion Wobble(float degrees) => Quaternion.Euler(Next(-degrees, degrees), Next(-degrees, degrees), Next(-degrees, degrees));

        // a wall of sacks, laid like bricks, two deep at the foot; its top is uneven where sacks have gone
        void Bags(float from, float to, int courses, float outward)
        {
            int count = Mathf.Max(1, Mathf.RoundToInt((to - from) / BagLong));
            float step = (to - from) / count, seed = Next(0f, 500f);
            for (int c = 0; c < courses; c++)
            {
                float lean = outward + Wall + BagDeep * 0.5f + c * 0.035f;
                for (int i = 0; i < count; i++)
                {
                    float along = from + (i + (c % 2 == 0 ? 0.5f : 1f)) * step;
                    if (along > to) along = to - step * 0.25f;
                    float top = courses - 1.35f * Mathf.PerlinNoise(seed + along / 5f, 3f) * (courses > 3 ? 1.6f : 1f);
                    if (c > top) continue;
                    var paint = random.NextDouble() < 0.3 ? FrontPaint.SandbagAlt : FrontPaint.Sandbag;
                    near.Bag(paint, At(along, lean, (c + 0.42f) * BagHigh * 0.93f), new Vector3(BagDeep, BagHigh, step * Next(1f, 1.07f)), Along(along) * Wobble(2.6f));
                }
            }
            // a second row behind the foot
            if (courses > 3)
                for (int i = 0; i < count; i++)
                    if (random.NextDouble() < 0.8)
                    {
                        float along = from + (i + 0.5f) * step;
                        near.Bag(FrontPaint.Sandbag, At(along, outward + Wall + BagDeep * 1.5f, 0.1f), new Vector3(BagDeep, BagHigh, step), Along(along) * Wobble(4f));
                    }
            Slabs(from, to, FrontPaint.Sandbag, outward + Wall + BagDeep * 0.5f, BagDeep, (courses - 0.8f) * BagHigh * 0.93f);
        }

        // from afar a wall is one long box
        void Slabs(float from, float to, FrontPaint paint, float outward, float deep, float high)
        {
            int parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 5f));
            float step = (to - from) / parts;
            for (int i = 0; i < parts; i++)
            {
                float along = from + (i + 0.5f) * step;
                far.Box(paint, At(along, outward, high * 0.5f - 0.15f), new Vector3(deep, high + 0.3f, step * 1.02f), Along(along));
            }
        }

        // rolls of wire between stakes, one on two where it is thick
        void Wire(float from, float to)
        {
            Stakes(from, to, 3.2f, 0.62f, 1.35f, out var tops);
            Coil(from, to, 0.62f, 0.46f, 0.46f);
            Coil(from, to, 1.35f, 0.42f, 0.42f);
            Coil(from, to, 0.98f, 1.1f, 0.4f);
            // two strands from stake to stake keep the rolls up
            for (int s = 0; s < 2; s++)
            {
                var strand = tops.ConvertAll(t => t + Vector3.down * (0.12f + s * 0.55f));
                near.Thread(FrontPaint.Wire, strand, 0.012f);
                far.Thread(FrontPaint.Wire, strand, 0.02f);
            }
        }

        void Stakes(float from, float to, float every, float outward, float high, out List<Vector3> tops)
        {
            tops = new List<Vector3>();
            int parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / every));
            for (int i = 0; i <= parts; i++)
            {
                float along = Mathf.Lerp(from, to, (float)i / parts);
                Vector3 foot = At(along, outward, -0.4f), top = At(along, outward, high + Next(-0.1f, 0.1f)) + new Vector3(Next(-0.08f, 0.08f), 0f, Next(-0.08f, 0.08f));
                near.Pole(FrontPaint.TimberDark, foot, top, 0.07f, 6, 0.055f);
                far.Pole(FrontPaint.TimberDark, foot, top, 0.07f, 4, 0.055f);
                tops.Add(top);
            }
        }

        void Coil(float from, float to, float outward, float up, float radius)
        {
            Draw(near, 2.1f, 11, 0.013f);
            Draw(far, 1f, 6, 0.02f);

            void Draw(FrontSketch into, float loops, int corners, float thick)
            {
                int count = Mathf.CeilToInt((to - from) * loops * corners);
                var points = new List<Vector3>(count + 1);
                for (int i = 0; i <= count; i++)
                {
                    float along = Mathf.Lerp(from, to, (float)i / count), a = i * Mathf.PI * 2f / corners;
                    float sag = 1f + 0.12f * Mathf.Sin(along * 1.9f + up * 7f);
                    points.Add(At(along + 0.12f * Mathf.Sin(a * 1.5f), outward + Mathf.Cos(a) * radius * sag, up + Mathf.Sin(a) * radius * sag));
                }
                into.Thread(FrontPaint.Wire, points, thick);
            }
        }

        // felled trunks stacked between stakes
        void Logs(float from, float to)
        {
            int parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 5.2f));
            float step = (to - from) / parts;
            for (int i = 0; i < parts; i++)
            {
                float a = from + i * step, b = a + step;
                float up = 0f;
                int stack = random.NextDouble() < 0.25 ? 3 : 4;
                for (int c = 0; c < stack; c++)
                {
                    float r = Next(0.16f, 0.215f);
                    var paint = random.NextDouble() < 0.35 ? FrontPaint.TimberDark : FrontPaint.Timber;
                    float over = Next(-0.05f, 0.3f), outward = Wall + 0.22f + Next(-0.03f, 0.03f);
                    Vector3 one = At(a - over, outward, up + r), two = At(b + Next(-0.05f, 0.3f), outward, up + r);
                    bool turned = random.NextDouble() < 0.5;
                    near.Pole(paint, turned ? two : one, turned ? one : two, r, 9, r * 0.86f);
                    up += r * 1.86f;
                }
                foreach (float outward in new[] { Wall + 0.5f, Wall - 0.06f })
                    for (int s = 0; s < 2; s++)
                    {
                        float along = Mathf.Lerp(a, b, s == 0 ? 0.2f : 0.8f);
                        near.Pole(FrontPaint.TimberDark, At(along, outward, -0.3f), At(along, outward, up + Next(0.1f, 0.35f)), 0.085f, 7, 0.075f);
                    }
                // a prop from behind
                near.Pole(FrontPaint.Timber, At((a + b) * 0.5f, Wall + 1.6f, -0.2f), At((a + b) * 0.5f, Wall + 0.45f, up * 0.85f), 0.08f, 6);
            }
            Slabs(from, to, FrontPaint.Timber, Wall + 0.22f, 0.36f, 1.25f);
        }

        // a low parapet on the lip, the dug trench behind it with boards along its sides and a walk of planks on its floor
        void Trench(BorderRun run, float from, float to)
        {
            Bags(from, to, 3, 0.05f);
            int parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 2.1f));
            float step = (to - from) / parts;
            for (int i = 0; i < parts; i++)
            {
                float a = from + i * step, b = a + step, m = (a + b) * 0.5f;
                if (Mathf.Min(m - run.from, run.to - m) < FrontPlan.TrenchEnd + step) continue;
                foreach (int side in new[] { -1, 1 })
                {
                    float High(float along) => Lip(along, side);
                    // boards one over another, from the floor to a hand over the lip
                    float floor = Mathf.Min(Floor(a), Floor(b)), lip = Mathf.Min(High(a), High(b)) + 0.12f;
                    int boards = Mathf.Clamp(Mathf.RoundToInt((lip - floor) / 0.27f), 3, 9);
                    for (int c = 0; c < boards; c++)
                    {
                        float up = floor + (c + 0.5f) * (lip - floor) / boards;
                        Plank(near, Side(a, side, up), Side(b, side, up), (lip - floor) / boards - 0.025f, 0.05f, random.NextDouble() < 0.4 ? FrontPaint.TimberDark : FrontPaint.Timber);
                    }
                    Plank(far, Side(a, side, (floor + lip) * 0.5f), Side(b, side, (floor + lip) * 0.5f), lip - floor, 0.05f, FrontPaint.Timber);
                    // a walk of boards over the gap between them and the ground
                    Vector3 over = Over(a, side, lip), next = Over(b, side, lip);
                    Plank(near, over, next, 0.06f, 1.15f, FrontPaint.Timber);
                    Plank(far, over, next, 0.06f, 1.15f, FrontPaint.Timber);
                    Vector3 post = Side(a, side * 0.93f, floor - 0.2f);
                    near.Pole(FrontPaint.TimberDark, post, new Vector3(post.x, lip + 0.25f, post.z), 0.07f, 6);
                }
                for (int k = 0; k < 4; k++)
                {
                    float along = Mathf.Lerp(a, b, (k + 0.5f) / 4f);
                    Vector3 one = Side(along, -0.55f, Floor(along) + 0.07f), two = Side(along, 0.55f, Floor(along) + 0.07f);
                    Plank(near, one, two, 0.05f, step / 4f - 0.09f, FrontPaint.Timber);
                }
            }

            // heights here are the chunk's own
            float Middle(float along) => FrontPlan.TrenchMiddle(plan.LineAt(along).position.y);
            float Floor(float along) => On(along, Middle(along)).y - middle.y;
            float Lip(float along, float side) => On(along, Middle(along) + side * (FrontPlan.TrenchHalf + 1.15f)).y - middle.y;
            Vector3 Over(float along, float side, float up)
            {
                Vector3 p = On(along, Middle(along) + side * (FrontPlan.TrenchHalf + 0.42f)) - middle;
                p.y = up - 0.02f;
                return p;
            }
            Vector3 Side(float along, float side, float up)
            {
                Vector3 p = On(along, Middle(along) + side * (FrontPlan.TrenchHalf - 0.12f)) - middle;
                p.y = up;
                return p;
            }
        }

        static void Plank(FrontSketch into, Vector3 from, Vector3 to, float high, float thick, FrontPaint paint)
        {
            Vector3 way = to - from;
            if (way.sqrMagnitude < 1e-4f) return;
            into.Box(paint, (from + to) * 0.5f, new Vector3(thick, high, way.magnitude + 0.02f), Quaternion.LookRotation(way));
        }

        // three crossed beams each, a roll of wire through them
        void Hedgehogs(float from, float to)
        {
            int parts = Mathf.Max(1, Mathf.RoundToInt((to - from) / 2.3f));
            float step = (to - from) / parts;
            for (int i = 0; i < parts; i++)
            {
                float along = from + (i + 0.5f) * step, size = Next(1.75f, 2.1f);
                var turn = Quaternion.Euler(0f, Next(0f, 360f), 0f) * Quaternion.FromToRotation(Vector3.one.normalized, Vector3.up);
                Vector3 at = At(along, Wall + 0.75f, size * 0.29f);
                foreach (var axis in new[] { Vector3.right, Vector3.up, Vector3.forward })
                {
                    // an I-beam: two flanges and a web
                    var beam = turn * Quaternion.LookRotation(axis, new Vector3(axis.y, axis.z, axis.x));
                    near.Box(FrontPaint.Steel, at, new Vector3(0.035f, 0.16f, size), beam);
                    near.Box(FrontPaint.Steel, at + beam * Vector3.up * 0.09f, new Vector3(0.17f, 0.035f, size), beam);
                    near.Box(FrontPaint.Steel, at - beam * Vector3.up * 0.09f, new Vector3(0.17f, 0.035f, size), beam);
                    far.Box(FrontPaint.Steel, at, new Vector3(0.15f, 0.18f, size), beam);
                }
            }
            Coil(from, to, Wall + 1.75f, 0.45f, 0.45f);
        }

        void Rocks(float from, float to)
        {
            for (float along = from + 0.6f; along < to; along += Next(1.1f, 1.7f))
            {
                float size = Next(1.7f, 2.9f);
                var at = plan.LineAt(along);
                rocks.Add((at.position + at.outward * (Wall + size * 0.42f), size));
                if (random.NextDouble() < 0.5) rocks.Add((at.position + at.outward * (Wall + size + Next(0.4f, 1.6f)), Next(0.8f, 1.9f)));
            }
        }

        /// <summary>What stops the cars: one smooth thick strip all the way round, whatever stands in front of it.</summary>
        public static Mesh Barrier(FrontPlan plan)
        {
            const float Down = 1.5f, Up = 2.8f, Thick = 0.9f;
            int count = Mathf.RoundToInt(plan.Length / 1.5f);
            var vertices = new Vector3[count * 4];
            var triangles = new int[count * 18];
            for (int i = 0; i < count; i++)
            {
                var at = plan.LineAt(i * plan.Length / count);
                Vector2 face = at.position + at.outward * Wall, back = face + at.outward * Thick;
                float y = plan.HeightAt(at.position.x, at.position.y);
                vertices[i * 4] = new Vector3(face.x, y - Down, face.y);
                vertices[i * 4 + 1] = new Vector3(face.x, y + Up, face.y);
                vertices[i * 4 + 2] = new Vector3(back.x, y + Up, back.y);
                vertices[i * 4 + 3] = new Vector3(back.x, y - Down, back.y);
                int j = (i + 1) % count;
                for (int k = 0; k < 3; k++)
                {
                    int a = i * 4 + k, b = i * 4 + k + 1, c = j * 4 + k + 1, d = j * 4 + k, t = (i * 3 + k) * 6;
                    (triangles[t], triangles[t + 1], triangles[t + 2]) = (a, b, c);
                    (triangles[t + 3], triangles[t + 4], triangles[t + 5]) = (a, c, d);
                }
            }
            var mesh = new Mesh { name = "FrontBarrier", vertices = vertices, triangles = triangles };
            // the faces look into the strip
            if (Vector3.Dot(Vector3.Cross(vertices[1] - vertices[0], vertices[5] - vertices[0]), vertices[3] - vertices[0]) > 0f)
            {
                for (int t = 0; t < triangles.Length; t += 3) (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                mesh.triangles = triangles;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
