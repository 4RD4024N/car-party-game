using System.Collections.Generic;
using CarParty.TrackGen;
using UnityEngine;

namespace CarParty.CombatGen
{
    /// <summary>
    /// Where dirt road meets asphalt the dirt carries on over the asphalt as a thin see-through skin of the same texture,
    /// fading out with a ragged, noisy front and two tongues in the wheel tracks: no ruled line where one mesh ends.
    /// Needs a material that blends by vertex alpha with the dirt road's texture and tiling.
    /// </summary>
    public static class SeamBlend
    {
        const float Step = 1f;            // m between the skin's rows
        const float BackOverDirt = 3f;    // the skin starts this far over the dirt and fades in there
        const float Lift = 0.012f;
        const int Columns = 14;
        const float WheelTrack = 1.7f;

        /// <summary>Each place the surface changes: the sample the new surface starts at, and whether asphalt lies ahead.</summary>
        public static List<(int sample, bool asphaltAhead)> Seams(RoadSurface[] surfaces)
        {
            var seams = new List<(int, bool)>();
            int n = surfaces.Length;
            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                if (surfaces[i] != surfaces[next]) seams.Add((next, surfaces[next] == RoadSurface.Asphalt));
            }
            return seams;
        }

        public static Mesh Build(CombatPlan plan, RoadSurfaceSettings settings, RoadMeshBuilder.BandHeights heights, int seed)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            var random = CombatSeed.Random(seed, "seams");
            foreach (var (sample, asphaltAhead) in Seams(plan.surfaces))
                Add(plan, sample, asphaltAhead, settings, heights, random.Range(0f, 1000f), vertices, normals, uvs, colours, triangles);

            var mesh = new Mesh { name = "SurfaceSeams" };
            if (vertices.Count > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Add(CombatPlan plan, int sample, bool asphaltAhead, RoadSurfaceSettings settings, RoadMeshBuilder.BandHeights heights,
            float noise, List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<Color> colours, List<int> triangles)
        {
            float seam = plan.samples[sample].distance;
            float reach = Mathf.Max(settings.seamSpread, settings.seamTracks);
            float from = asphaltAhead ? -BackOverDirt : -reach, to = asphaltAhead ? reach : BackOverDirt;
            var rows = new List<TrackSample>();
            var sections = new List<CrossSection>();
            for (float d = from; d <= to + 1e-3f; d += Step)
            {
                rows.Add(Interpolate(plan, seam + d, out int nearest));
                sections.Add(plan.sections[nearest]);
            }
            if (rows.Count < 2) return;
            var skin = RoadMeshBuilder.BuildSingle(rows.ToArray(), sections.ToArray(), heights, false, plan.length, Columns, "Seam");
            // only the road band: the shoulder keeps its own gravel
            var road = skin.GetTriangles(0);
            var skinVertices = skin.vertices;
            var skinNormals = skin.normals;
            var skinUvs = skin.uv;
            int start = vertices.Count;
            var used = new Dictionary<int, int>();
            foreach (int index in road)
            {
                if (!used.TryGetValue(index, out int mapped))
                {
                    mapped = vertices.Count;
                    used[index] = mapped;
                    var v = skinVertices[index];
                    var normal = skinNormals.Length > index ? skinNormals[index] : Vector3.up;
                    vertices.Add(v + normal * Lift);
                    normals.Add(normal);
                    uvs.Add(skinUvs[index]);
                    colours.Add(new Color(1f, 1f, 1f, Alpha(rows, v, seam, asphaltAhead, settings, noise)));
                }
                triangles.Add(mapped);
            }
            Object.DestroyImmediate(skin);
        }

        // opaque at the seam; over the dirt it fades in, over the asphalt it fades out at a ragged front
        static float Alpha(List<TrackSample> rows, Vector3 v, float seam, bool asphaltAhead, RoadSurfaceSettings settings, float noise)
        {
            int best = 0;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < rows.Count; i++)
            {
                float d = (rows[i].position - v).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            var row = rows[best];
            float along = (row.distance - seam) * (asphaltAhead ? 1f : -1f); // + over the asphalt
            float lateral = Vector3.Dot(v - row.position, row.right);
            if (along <= 0f) return Mathf.SmoothStep(0f, 1f, (along + BackOverDirt) / BackOverDirt);

            float ragged = Mathf.PerlinNoise(lateral * 0.45f + noise, along * 0.15f + noise * 0.5f) - 0.5f;
            float front = settings.seamSpread * (0.6f + 0.7f * ragged);
            // earth carried on in the wheel tracks
            float wheels = Mathf.Max(Mathf.Exp(-Sq(lateral - WheelTrack) / 0.35f), Mathf.Exp(-Sq(lateral + WheelTrack) / 0.35f));
            front = Mathf.Lerp(front, settings.seamTracks * (0.8f + 0.4f * ragged), wheels);
            float fade = Mathf.Max(2f, front * 0.45f);
            float alpha = 1f - Mathf.SmoothStep(0f, 1f, (along - (front - fade)) / fade);
            return Mathf.Clamp01(alpha * (wheels > 0.3f ? 0.85f : 1f));
        }

        static float Sq(float x) => x * x;

        /// <summary>The road between two samples at a distance along the lap (frames and widths blended).</summary>
        public static TrackSample Interpolate(CombatPlan plan, float along, out int nearest)
        {
            along = Mathf.Repeat(along, plan.length);
            int a = plan.SampleAt(along);
            int b = (a + 1) % plan.samples.Length;
            float gap = plan.line.Gap(a);
            float t = gap > 1e-4f ? Mathf.Clamp01((along - plan.samples[a].distance) / gap) : 0f;
            nearest = t < 0.5f ? a : b;
            var sa = plan.samples[a];
            var sb = plan.samples[b];
            var s = sa;
            s.position = Vector3.Lerp(sa.position, sb.position, t);
            s.tangent = Vector3.Lerp(sa.tangent, sb.tangent, t).normalized;
            s.right = Vector3.Lerp(sa.right, sb.right, t).normalized;
            s.up = Vector3.Lerp(sa.up, sb.up, t).normalized;
            s.widthLeft = Mathf.Lerp(sa.widthLeft, sb.widthLeft, t);
            s.widthRight = Mathf.Lerp(sa.widthRight, sb.widthRight, t);
            s.distance = along;
            return s;
        }
    }
}
