using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// Meshes for a barrier run, in pieces about <c>chunkLength</c> long: what is seen (concrete wall profile, armco beam on
    /// posts, stacked tyres) and, separately, what a car hits: a plain box strip whose road-side face is one smooth surface
    /// (a car slides along it instead of snagging on posts or tyres) and which rises to <c>colliderHeight</c>, above what is
    /// seen, so nothing hops it.
    /// <para>
    /// The barrier follows its foot line (past the bands); it stands upright (world up) whatever the road's bank.
    /// Tyres are not individual meshes: each stack is one banded column (UV v counts tyres, so a two-colour texture paints
    /// them alternately), a few dozen triangles a stack.
    /// </para>
    /// </summary>
    public static class BarrierMeshBuilder
    {
        public struct Piece
        {
            public Mesh visual, collider;
            /// <summary>Tyre walls only: the far-away stand-in (one banded strip instead of every stack), else null.</summary>
            public Mesh distant;
            public int fromSample, toSample;
        }

        const float TyreHeight = 0.26f;
        const int TyreSides = 8; // instancing and LOD come with the optimisation pass

        public static List<Piece> Build(TrackLine line, CrossSection[] sections, BarrierRun run, TrackBarrierSettings settings,
            float gravelDepth, float chunkLength, string name)
        {
            var pieces = new List<Piece>();
            var indices = RunSamples(line, run);
            if (indices.Count < 2) return pieces;

            // Foot points and the outward direction (away from the road, horizontal) at each.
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
                    default: Tyres(visual, feet, outward, along, start, end, settings); break;
                }
                CollisionStrip(collider, feet, outward, start, end, Thickness(run.type, settings), settings.colliderHeight);
                MeshData distant = null;
                if (run.type == BarrierType.TyreWall)
                {
                    distant = new MeshData();
                    TyresDistant(distant, feet, outward, start, end, settings);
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

        /// <summary>The run's samples in driving order, its last being the next run's first.</summary>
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

        // ================= Visuals =================

        // A trapezoid section: a sloped road face, a flat top, a sloped back.
        static void Concrete(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, float height)
        {
            var profile = new[] { new Vector2(0f, 0f), new Vector2(0.08f, height), new Vector2(0.33f, height), new Vector2(0.45f, 0f) };
            for (int f = 0; f < profile.Length - 1; f++) ExtrudeFace(m, feet, outward, from, to, profile[f], profile[f + 1]);
        }

        // A beam (a thin box) at bumper height, and a post every few metres behind it.
        static void Armco(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to, TrackBarrierSettings settings)
        {
            float top = settings.armcoHeight, bottom = settings.armcoHeight - 0.32f;
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.08f, bottom), new Vector2(0.08f, top)); // road face
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.08f, top), new Vector2(0.14f, top));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.14f, top), new Vector2(0.14f, bottom));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0.14f, bottom), new Vector2(0.08f, bottom));
            for (float d = Mathf.Ceil(along[from] / settings.armcoPostSpacing) * settings.armcoPostSpacing; d <= along[to]; d += settings.armcoPostSpacing)
            {
                At(feet, outward, along, from, to, d, out var foot, out var o, out var forward);
                m.Box(foot + o * 0.22f, o, forward, new Vector3(0.12f, top - 0.05f, 0.12f));
            }
        }

        // Stacks of tyres in rows, the back rows staggered by half a tyre.
        static void Tyres(MeshData m, Vector3[] feet, Vector3[] outward, float[] along, int from, int to, TrackBarrierSettings settings)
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
                    Column(m, foot + o * offset, r, height);
                }
            }
        }

        /// <summary>
        /// A tyre wall seen from afar: its front, top and back as one strip a few dozen triangles long, instead of hundreds
        /// of stacks. Its v counts tyres up the front, like a stack's, so the same material paints the same bands.
        /// </summary>
        static void TyresDistant(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, TrackBarrierSettings settings)
        {
            float height = settings.tyreStack * TyreHeight;
            float depth = Thickness(BarrierType.TyreWall, settings);
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, 0f), new Vector2(0f, height), 1f / TyreHeight);
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, height), new Vector2(depth, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(depth, height), new Vector2(depth, 0f), 1f / TyreHeight);
        }

        /// <summary>A face swept along the foot line: profile points are (outward, up) from the foot; v is metres × vScale.</summary>
        static void ExtrudeFace(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, Vector2 a, Vector2 b, float vScale = 1f)
        {
            int baseIndex = m.vertices.Count;
            Vector2 edge = b - a;
            // The face's normal in the profile plane: the edge turned a quarter, towards the road for a rising edge.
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

        // The collider: road face, top and back, as one strip.
        static void CollisionStrip(MeshData m, Vector3[] feet, Vector3[] outward, int from, int to, float thickness, float height)
        {
            const float below = -0.5f;
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, below), new Vector2(0f, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(0f, height), new Vector2(thickness, height));
            ExtrudeFace(m, feet, outward, from, to, new Vector2(thickness, height), new Vector2(thickness, below));
        }

        // An upright cylinder with a top cap; v counts tyres up the side.
        static void Column(MeshData m, Vector3 foot, float radius, float height)
        {
            int side = m.vertices.Count;
            for (int i = 0; i <= TyreSides; i++)
            {
                float a = i * Mathf.PI * 2f / TyreSides;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                m.Add(foot + n * radius, n, new Vector2((float)i / TyreSides, 0f));
                m.Add(foot + n * radius + Vector3.up * height, n, new Vector2((float)i / TyreSides, height / TyreHeight));
            }
            for (int i = 0; i < TyreSides; i++)
            {
                int i0 = side + 2 * i;
                m.Quad(i0, i0 + 1, i0 + 3, i0 + 2);
            }
            int centre = m.vertices.Count;
            Vector3 top = foot + Vector3.up * height;
            m.Add(top, Vector3.up, new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= TyreSides; i++)
            {
                float a = i * Mathf.PI * 2f / TyreSides;
                m.Add(top + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius, Vector3.up, new Vector2(0.5f + 0.5f * Mathf.Cos(a), 0.5f + 0.5f * Mathf.Sin(a)));
            }
            for (int i = 0; i < TyreSides; i++) m.Tri(centre, centre + 1 + i, centre + 2 + i);
        }

        /// <summary>The foot point, outward and forward directions at a distance along the run's foot line.</summary>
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
