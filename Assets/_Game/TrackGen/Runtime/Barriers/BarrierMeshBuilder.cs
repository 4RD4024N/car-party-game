using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Barrier run meshes in <c>chunkLength</c> pieces: a visual, and a separate collider strip with a smooth road face
    /// (cars slide instead of snagging) rising above the visual so nothing hops it. Barriers stand upright whatever the bank.
    /// Tyres are <see cref="TyreStacks"/>: shaped ones in the front row near, one strip with the stacks drawn on it far.
    /// </summary>
    public static class BarrierMeshBuilder
    {
        public struct Piece
        {
            public Mesh visual, collider; // a tyre wall's visual is the first of its looks
            /// <summary>Tyre walls only: the piece in short lengths, so few tyres are shaped at a time; far, a strip stands in.</summary>
            public List<(Mesh near, Mesh far)> looks;
            public int fromSample, toSample;
        }

        const float TyreHeight = TyreStacks.TyreHeight;
        const int TyreSides = 10;
        const float TyreLook = 35f;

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

            // paint of the tyre stack this far along (TyreStacks' numbers)
            int Paint(float d)
            {
                if (run.paint == null) return TyreStacks.Alternate;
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
                }
                CollisionStrip(collider, feet, outward, start, end, Thickness(run.type, settings), settings.colliderHeight);
                string pieceName = $"{name}_{pieces.Count:00}";
                List<(Mesh near, Mesh far)> looks = null;
                if (run.type == BarrierType.TyreWall)
                {
                    looks = new List<(Mesh near, Mesh far)>();
                    int lengths = Mathf.Max(1, Mathf.RoundToInt((along[end] - along[start]) / TyreLook));
                    int a = start;
                    for (int l = 1; l <= lengths && a < end; l++)
                    {
                        int b = a + 1;
                        float until = Mathf.Lerp(along[start], along[end], (float)l / lengths);
                        while (b < end && (l == lengths || along[b] < until)) b++;
                        var near = new MeshData();
                        var far = new MeshData();
                        Tyres(near, feet, outward, along, a, b, settings, Paint);
                        TyresDistant(far, feet, outward, along, a, b, settings, Paint);
                        string lookName = $"{pieceName}_{l}";
                        if (!near.Empty) looks.Add((near.ToMesh(lookName), far.ToMesh(lookName + "_Far")));
                        a = b;
                    }
                }

                pieces.Add(new Piece
                {
                    visual = looks is { Count: > 0 } ? looks[0].near : visual.ToMesh(pieceName),
                    collider = collider.ToMesh(pieceName + "_Collider"),
                    looks = looks,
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
            float spacing = r * TyreStacks.Pitch;
            for (int row = 0; row < settings.tyreRows; row++)
            {
                float offset = r + row * r * TyreStacks.RowPitch;
                float shift = row % 2 == 1 ? spacing * 0.5f : 0f;
                float first = Mathf.Ceil((along[from] - shift) / spacing) * spacing + shift;
                for (float d = first; d < along[to] - 1e-3f || (to == feet.Length - 1 && d <= along[to]); d += spacing)
                {
                    At(feet, outward, along, from, to, d, out var foot, out var o, out _);
                    int number = Mathf.RoundToInt((d - shift) / spacing) + row * 37;
                    // behind the front row only the tops show
                    if (row == 0) TyreStacks.Near(m, foot + o * offset, r, TyreHeight, settings.tyreStack, number, paint(d), TyreSides,
                        settings.tyreRows > 1 ? o : Vector3.zero);
                    else TyreStacks.Plain(m, foot + o * offset, r, TyreHeight, settings.tyreStack, number, paint(d), TyreSides);
                }
            }
        }

        /// <summary>Far-away tyre wall: front, top and back as one strip cut at every painted block, its stacks where the near ones stand.</summary>
        static void TyresDistant(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to,
            TrackBarrierSettings settings, System.Func<float, int> paint)
        {
            float height = settings.tyreStack * TyreHeight, spacing = settings.tyreRadius * TyreStacks.Pitch;
            float block = settings.paintBlock > 0.5f ? settings.paintBlock : 2.6f;
            float depth = Thickness(BarrierType.TyreWall, settings), rows = depth / settings.tyreRadius;
            float d = along[from];
            while (d < along[to] - 1e-3f)
            {
                float next = Mathf.Min((Mathf.Floor(d / block + 1e-4f) + 1f) * block, along[to]);
                int colour = paint((d + next) * 0.5f), top = TyreStacks.TopPaint(colour, settings.tyreStack);
                // a stack's middle is half way between two whole numbers
                float u0 = d / spacing + 0.5f, u1 = next / spacing + 0.5f;
                At(feet, outward, along, from, to, d, out var a, out var oa, out _);
                At(feet, outward, along, from, to, next, out var b, out var ob, out _);
                var up = Vector3.up * height;
                Face(a, a + up, b + up, b, -oa, -ob, 0f, settings.tyreStack, TyreStacks.Strip, colour);
                Face(a + up, a + up + oa * depth, b + up + ob * depth, b + up, Vector3.up, Vector3.up, 0f, rows, TyreStacks.StripTop, top);
                Face(a + oa * depth, a + oa * depth + up, b + ob * depth + up, b + ob * depth, oa, ob, 0f, settings.tyreStack, TyreStacks.Strip, colour);
                d = next;

                void Face(Vector3 p0, Vector3 p1, Vector3 q1, Vector3 q0, Vector3 np, Vector3 nq, float v0, float v1, float kind, int painted)
                {
                    int i = m.vertices.Count;
                    var extra = new Vector2(kind, painted);
                    m.Add(p0, np, new Vector2(u0, v0), extra);
                    m.Add(p1, np, new Vector2(u0, v1), extra);
                    m.Add(q1, nq, new Vector2(u1, v1), extra);
                    m.Add(q0, nq, new Vector2(u1, v0), extra);
                    m.Quad(i, i + 1, i + 2, i + 3);
                }
            }
        }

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
