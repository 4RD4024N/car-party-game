using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen
{
    /// <summary>
    /// The marks as one mesh of ribbons laid on the track, and the loose things' meshes.
    /// <para>
    /// A ribbon follows the road sample by sample at its own sideways offset, a hair above the surface (bank and kerb lip
    /// included). Its UVs pick its kind's band of a four-band atlas: u runs along the road in metres over the band's tile
    /// length (the texture repeats along u), v stays inside the band. Vertex alpha fades each ribbon in and out over its
    /// ends, so marks start and stop softly; the material must multiply by vertex colour (URP's Particles shaders do).
    /// </para>
    /// </summary>
    public static class DebrisMeshBuilder
    {
        public const int AtlasBands = 4;

        static readonly float[] TileLength = { 6f, 3f, 3f, 6f }; // metres of road per texture repeat, per kind

        public static Mesh Marks(TrackLine line, IReadOnlyList<DecalStrip> strips, CrossSection[] sections, RoadMeshBuilder.BandHeights heights,
            float lift, string name)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colors = new List<Color>();
            var triangles = new List<int>();

            foreach (var strip in strips)
            {
                int count = strip.centre.Length;
                if (count < 2) continue;
                float bandLow = (int)strip.kind / (float)AtlasBands + 0.01f;
                float bandHigh = ((int)strip.kind + 1) / (float)AtlasBands - 0.01f;
                float tile = TileLength[(int)strip.kind];
                float length = 0f;
                var lengths = new float[count];
                int i = strip.from;
                var path = new int[count];
                for (int k = 0; k < count; k++)
                {
                    path[k] = i;
                    if (k > 0) length += Vector3.Distance(line.samples[path[k - 1]].position, line.samples[i].position);
                    lengths[k] = length;
                    i = line.Wrap(i + 1);
                }
                if (length < 0.5f) continue;

                int start = vertices.Count;
                for (int k = 0; k < count; k++)
                {
                    var s = line.samples[path[k]];
                    float c = strip.centre[k];
                    // Fade in and out over a quarter of the length at each end (at most 6 m).
                    float fade = Mathf.Min(6f, length * 0.25f);
                    float edgeFade = Mathf.Min(Mathf.SmoothStep(0f, 1f, lengths[k] / fade), Mathf.SmoothStep(0f, 1f, (length - lengths[k]) / fade));
                    var color = new Color(1f, 1f, 1f, strip.alpha * edgeFade);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        float lateral = c + side * strip.halfWidth;
                        float surface = SurfaceLift(s, sections != null ? sections[path[k]] : default, lateral, heights);
                        vertices.Add(s.PointAt(lateral) + s.up * (surface + lift + strip.extraLift));
                        normals.Add(s.up);
                        uvs.Add(new Vector2(lengths[k] / tile, side < 0f ? bandLow : bandHigh));
                        colors.Add(color);
                    }
                }
                for (int k = 0; k < count - 1; k++)
                {
                    int a = start + 2 * k, b = a + 1, d = a + 2, e = a + 3;
                    // Wound as the road's own triangles (left to right across, start to end along): facing up.
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(e);
                }
            }

            var mesh = new Mesh { name = name };
            if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// How far the band surface stands above the road plane at a sideways offset: the kerb's crown, the verge level with
        /// the road, gravel lower (matching <see cref="RoadMeshBuilder"/>'s columns).
        /// </summary>
        static float SurfaceLift(TrackSample s, CrossSection section, float lateral, RoadMeshBuilder.BandHeights heights)
        {
            bool right = lateral >= 0f;
            float a = Mathf.Abs(lateral) - (right ? s.widthRight : s.widthLeft);
            if (a <= 0f) return 0f;
            var side = section.Side(right);
            if (a <= side.kerb)
                return side.kerb > 0f ? RoadMeshBuilder.KerbCrown(a / side.kerb, RoadMeshBuilder.CrownFor(side.kerb, heights.kerb)) : 0f;
            a -= side.kerb + side.grass;
            if (a <= 0f) return 0f; // the verge
            return side.outerType == BandType.Gravel && side.outer > 0f ? -heights.gravel * Mathf.Clamp01(a / side.outer) : 0f;
        }

        // ================= Loose things =================

        /// <summary>A traffic cone: an orange body (submesh 0) with a white band (submesh 1) on a square foot.</summary>
        public static Mesh Cone(string name)
        {
            var m = new MeshData();
            const int sides = 10;
            const float height = 0.7f, baseRadius = 0.2f, topRadius = 0.04f;
            m.Submesh(0);
            m.Box(Vector3.zero, Vector3.right, Vector3.forward, new Vector3(0.5f, 0.04f, 0.5f), bottom: true);
            // Body in three rings: orange, white band, orange.
            float[] ring = { 0.04f, 0.32f, 0.46f, height };
            for (int band = 0; band < 3; band++)
            {
                m.Submesh(band == 1 ? 1 : 0);
                float y0 = ring[band], y1 = ring[band + 1];
                float r0 = Mathf.Lerp(baseRadius, topRadius, (y0 - 0.04f) / (height - 0.04f));
                float r1 = Mathf.Lerp(baseRadius, topRadius, (y1 - 0.04f) / (height - 0.04f));
                int first = m.vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    var outward = new Vector3(Mathf.Cos(angle), (baseRadius - topRadius) / height, Mathf.Sin(angle)).normalized;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    m.Add(dir * r0 + Vector3.up * y0, outward, new Vector2((float)i / sides, 0f));
                    m.Add(dir * r1 + Vector3.up * y1, outward, new Vector2((float)i / sides, 1f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int v = first + 2 * i;
                    m.Quad(v, v + 1, v + 3, v + 2);
                }
            }
            return m.ToMesh(name);
        }

        /// <summary>A tyre lying flat: an octagonal ring, rubber all over (one submesh).</summary>
        public static Mesh LooseTyre(string name)
        {
            var m = new MeshData();
            const int sides = 12;
            const float outer = 0.32f, inner = 0.18f, height = 0.25f;
            // Outer wall, inner wall, top and bottom rings.
            Ring(m, outer, outer, 0f, height, true);
            Ring(m, inner, inner, 0f, height, false);
            Ring(m, inner, outer, height, height, true, up: true);
            Ring(m, inner, outer, 0f, 0f, true, up: false);
            return m.ToMesh(name);

            static void Ring(MeshData m, float r0, float r1, float y0, float y1, bool outward, bool? up = null)
            {
                int first = m.vertices.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float angle = i * Mathf.PI * 2f / sides;
                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var normal = up.HasValue ? (up.Value ? Vector3.up : Vector3.down) : (outward ? dir : -dir);
                    m.Add(dir * r0 + Vector3.up * y0, normal, new Vector2((float)i / sides, 0f));
                    m.Add(dir * r1 + Vector3.up * y1, normal, new Vector2((float)i / sides, 1f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int v = first + 2 * i;
                    m.Quad(v, v + 1, v + 3, v + 2);
                }
            }
        }
    }
}
