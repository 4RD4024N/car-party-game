using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Barrier run meshes in <c>chunkLength</c> pieces: a visual, and a separate collider strip with a smooth road face
    /// (cars slide instead of snagging) rising above the visual so nothing hops it. Barriers stand upright whatever the bank.
    /// A tyre stack is one banded column; UV v counts tyres.
    /// </summary>
    public static class BarrierMeshBuilder
    {
        public struct Piece
        {
            public Mesh visual, collider;
            public Mesh distant; // tyre walls only: one banded strip standing in far away
            public int fromSample, toSample;
        }

        const float TyreHeight = 0.26f;
        const int TyreSides = 8;

        public static List<Piece> Build(TrackLine line, CrossSection[] sections, BarrierRun run, TrackBarrierSettings settings,
            float gravelDepth, float chunkLength, string name)
        {
            var pieces = new List<Piece>();
            var indices = RunSamples(line, run);
            if (indices.Count < 2) return pieces;

            var feet = new Vector3[indices.Count];
            var outward = new Vector3[indices.Count];
            var along = new float[indices.Count];
            for (int k = 0; k < indices.Count; k++)
            {
                var s = line.samples[indices[k]];
                feet[k] = BarrierPlanner.FootAt(s, sections[indices[k]], run.right, gravelDepth);
                var o = Vector3.ProjectOnPlane(s.right, Vector3.up);
                outward[k] = (run.right ? o : -o).normalized;
                if (k > 0) along[k] = along[k - 1] + Vector3.Distance(feet[k - 1], feet[k]);
            }

            // atlas column of the tyre stack this far along; -1: the plain one-column texture
            int Paint(float d)
            {
                if (run.paint == null) return -1;
                int k = 0;
                while (k < along.Length - 2 && along[k + 1] < d) k++;
                bool odd = Mathf.FloorToInt(d / Mathf.Max(0.5f, settings.paintBlock)) % 2 != 0;
                return run.paint[indices[k]] switch
                {
                    TyrePaint.Outside => odd ? 1 : 2,
                    TyrePaint.Apex => odd ? 3 : 0,
                    _ => 0,
                };
            }

            int start = 0;
            float total = along[^1];
            while (start < indices.Count - 1)
            {
                int end = start + 1;
                while (end < indices.Count - 1 && along[end] - along[start] < chunkLength) end++;
                if (end < indices.Count - 1 && total - along[end] < chunkLength / 3f) end = indices.Count - 1;

                var visual = new MeshData();
                var collider = new MeshData();
                switch (run.type)
                {
                    case BarrierType.Concrete: Concrete(visual, feet, outward, start, end, settings.concreteHeight); break;
                    case BarrierType.Armco: Armco(visual, feet, outward, along, start, end, settings); break;
                    default: Tyres(visual, feet, outward, along, start, end, settings, Paint); break;
                }
                CollisionStrip(collider, feet, outward, start, end, Thickness(run.type, settings), settings.colliderHeight);
                MeshData distant = null;
                if (run.type == BarrierType.TyreWall)
                {
                    distant = new MeshData();
                    TyresDistant(distant, feet, outward, along, start, end, settings, run.paint != null ? Paint : null);
                }

                string pieceName = $"{name}_{pieces.Count:00}";
                pieces.Add(new Piece
                {
                    visual = visual.ToMesh(pieceName),
                    collider = collider.ToMesh(pieceName + "_Collider"),
                    distant = distant?.ToMesh(pieceName + "_Distant"),
                    fromSample = indices[start],
                    toSample = indices[end],
                });
                start = end;
            }
            return pieces;
        }

        public static List<int> RunSamples(TrackLine line, BarrierRun run)
        {
            var list = new List<int>();
            int n = line.Count;
            int i = run.from;
            for (int guard = 0; guard <= n; guard++)
            {
                list.Add(i);
                if (guard > 0 && i == run.to) break;
                int next = i + 1;
                if (!line.closed && next >= n) break;
                i = next % n;
            }
            return list;
        }

        public static float Thickness(BarrierType type, TrackBarrierSettings settings) => type switch
        {
            BarrierType.Concrete => 0.45f,
            BarrierType.Armco => 0.35f,
            _ => settings.tyreRadius * 2f + (settings.tyreRows - 1) * settings.tyreRadius * 1.8f,
        };

        static void Concrete(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, float height)
        {
            var profile = new[] { new Vector2(0f, 0f), new Vector2(0.08f, height), new Vector2(0.33f, height), new Vector2(0.45f, 0f) };
            for (int f = 0; f < profile.Length - 1; f++) ExtrudeFace(m, feet, outward, from, to, profile[f], profile[f + 1]);
        }

        static void Armco(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to, TrackBarrierSettings settings)
        {
            float top = settings.armcoHeight, bottom = settings.armcoHeight - 0.32f;
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.08f, bottom), new Vector2(0.08f, top));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.08f, top), new Vector2(0.14f, top));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.14f, top), new Vector2(0.14f, bottom));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.14f, bottom), new Vector2(0.08f, bottom));
            for (float d = Mathf.Ceil(along[from] / settings.armcoPostSpacing) * settings.armcoPostSpacing; d <= along[to]; d += settings.armcoPostSpacing)
            {
                At(feet, outward, along, from, to, d, out var foot, out var o, out var forward);
                m.Box(foot + o * 0.22f, o, forward, new Vector3(0.12f, top - 0.05f, 0.12f));
            }
        }

        static void Tyres(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to, TrackBarrierSettings settings,
            System.Func<float, int> paint)
        {
            float r = settings.tyreRadius;
            float spacing = r * 1.95f;
            float height = settings.tyreStack * TyreHeight;
            for (int row = 0; row < settings.tyreRows; row++)
            {
                float offset = r + row * r * 1.8f;
                float shift = row % 2 == 1 ? spacing * 0.5f : 0f;
                float first = Mathf.Ceil((along[from] - shift) / spacing) * spacing + shift;
                for (float d = first; d < along[to] - 1e-3f || (to == feet.Length - 1 && d <= along[to]); d += spacing)
                {
                    At(feet, outward, along, from, to, d, out var foot, out var o, out var forward);
                    Column(m, foot + o * offset, r, height, paint(d));
                }
            }
        }

        /// <summary>Far-away tyre wall: front, top and back as one strip; v counts tyres like a stack's.</summary>
        static void TyresDistant(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to,
            TrackBarrierSettings settings, System.Func<float, int> paint)
        {
            if (paint != null)
            {
                PaintedDistant(m, feet, outward, along, from, to, settings, paint);
                return;
            }
            float height = settings.tyreStack * TyreHeight;
            float depth = Thickness(BarrierType.TyreWall, settings);
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, 0f), new Vector2(0f, height), 1f / TyreHeight);
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, height), new Vector2(depth, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(depth, height), new Vector2(depth, 0f), 1f / TyreHeight);
        }

        /// <summary>The same strip cut at every painted block, each in its colour's atlas column.</summary>
        static void PaintedDistant(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to,
            TrackBarrierSettings settings, System.Func<float, int> paint)
        {
            float height = settings.tyreStack * TyreHeight, block = Mathf.Max(0.5f, settings.paintBlock);
            float depth = Thickness(BarrierType.TyreWall, settings);
            float d = along[from];
            while (d < along[to] - 1e-3f)
            {
                float next = Mathf.Min((Mathf.Floor(d / block + 1e-4f) + 1f) * block, along[to]);
                float u = (paint((d + next) * 0.5f) + 0.5f) / Columns;
                At(feet, outward, along, from, to, d, out var a, out var oa, out _);
                At(feet, outward, along, from, to, next, out var b, out var ob, out _);
                Face(a, b, Vector3.zero, Vector3.zero, 0f, height, -oa, -ob);
                Face(a + Vector3.up * height, b + Vector3.up * height, oa * depth, ob * depth, 0f, 0f, Vector3.up, Vector3.up);
                Face(a + oa * depth, b + ob * depth, Vector3.zero, Vector3.zero, 0f, height, oa, ob);
                d = next;

                void Face(Vector3 p, Vector3 q, Vector3 offsetP, Vector3 offsetQ, float low, float high, Vector3 np, Vector3 nq)
                {
                    int i = m.vertices.Count;
                    float v = high > low ? (high - low) / TyreHeight : 0.5f;
                    m.Add(p, np, new Vector2(u, 0f));
                    m.Add(p + offsetP + Vector3.up * (high - low), np, new Vector2(u, v));
                    m.Add(q + offsetQ + Vector3.up * (high - low), nq, new Vector2(u, v));
                    m.Add(q, nq, new Vector2(u, 0f));
                    m.Quad(i, i + 1, i + 2, i + 3);
                }
            }
        }

        /// <summary>Colours side by side in the painted tyres' atlas: black, red, white, yellow.</summary>
        public const int Columns = 4;

        /// <summary>Sweeps a profile edge (outward, up from the foot) along the foot line; v is metres × vScale.</summary>
        static void ExtrudeFace(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, Vector2 a, Vector2 b, float vScale = 1f)
        {
            int baseIndex = m.vertices.Count;
            Vector2 edge = b - a;
            // edge turned a quarter: towards the road for a rising edge
            Vector2 n2 = new Vector2(-edge.y, edge.x).normalized;
            float run = 0f;
            for (int k = from; k <= to; k++)
            {
                if (k > from) run += Vector3.Distance(feet[k - 1], feet[k]);
                Vector3 o = outward[k];
                Vector3 normal = (o * n2.x + Vector3.up * n2.y).normalized;
                m.Add(feet[k] + o * a.x + Vector3.up * a.y, normal, new Vector2(run, 0f));
                m.Add(feet[k] + o * b.x + Vector3.up * b.y, normal, new Vector2(run, edge.magnitude * vScale));
            }
            for (int k = 0; k < to - from; k++)
            {
                int i0 = baseIndex + 2 * k, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                m.Quad(i0, i1, i3, i2);
            }
        }

        static void CollisionStrip(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, float thickness, float height)
        {
            const float below = -0.5f;
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, below), new Vector2(0f, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, height), new Vector2(thickness, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(thickness, height), new Vector2(thickness, below));
        }

        static void Column(MeshData m, Vector3 foot, float radius, float height, int column = -1)
        {
            // a little inside the column, so its neighbours never bleed in
            float U(float u) => column < 0 ? u : (column + 0.08f + 0.84f * u) / Columns;
            int side = m.vertices.Count;
            for (int i = 0; i <= TyreSides; i++)
            {
                float a = i * Mathf.PI * 2f / TyreSides;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                m.Add(foot + n * radius, n, new Vector2(U((float)i / TyreSides), 0f));
                m.Add(foot + n * radius + Vector3.up * height, n, new Vector2(U((float)i / TyreSides), height / TyreHeight));
            }
            for (int i = 0; i < TyreSides; i++)
            {
                int i0 = side + 2 * i;
                m.Quad(i0, i0 + 1, i0 + 3, i0 + 2);
            }
            int centre = m.vertices.Count;
            Vector3 top = foot + Vector3.up * height;
            m.Add(top, Vector3.up, new Vector2(U(0.5f), 0.5f));
            for (int i = 0; i <= TyreSides; i++)
            {
                float a = i * Mathf.PI * 2f / TyreSides;
                m.Add(top + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, Vector3.up, new Vector2(U(0.5f + 0.5f * Mathf.Cos(a)), column < 0 ? 0.5f + 0.5f * Mathf.Sin(a) : 0.5f));
            }
            for (int i = 0; i < TyreSides; i++) m.Tri(centre, centre + 1 + i, centre + 2 + i);
            if (column < 0) return;
            // the dark hole in the top tyre
            int hole = m.vertices.Count;
            var dark = new Vector2(0.5f / Columns, 0.02f);
            m.Add(top + Vector3.up * 0.006f, Vector3.up, dark);
            for (int i = 0; i <= TyreSides; i++)
            {
                float a = i * Mathf.PI * 2f / TyreSides;
                m.Add(top + new Vector3(Mathf.Cos(a) * radius * 0.5f, 0.006f, Mathf.Sin(a) * radius * 0.5f), Vector3.up, dark);
            }
            for (int i = 0; i < TyreSides; i++) m.Tri(hole, hole + 1 + i, hole + 2 + i);
        }

        static void At(Vector3[] feet, Vector3[] outward, float[] along, int from, int to, float d, out Vector3 foot,
            out Vector3 o, out Vector3 forward)
        {
            int k = from;
            while (k < to - 1 && along[k + 1] < d) k++;
            float span = along[k + 1] - along[k];
            float f = span > 1e-5f ? Mathf.Clamp01((d - along[k]) / span) : 0f;
            foot = Vector3.Lerp(feet[k], feet[k + 1], f);
            o = Vector3.Slerp(outward[k], outward[k + 1], f).normalized;
            forward = Vector3.ProjectOnPlane(feet[k + 1] - feet[k], Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.5f) forward = Vector3.Cross(o, Vector3.up);
        }
    }
}
