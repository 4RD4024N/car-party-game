using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.TrackGen.Game
{
    /// <summary>
    /// A range of mountains round the land, past its edge: one mesh, never driven on, seen over the country in the haze. It
    /// opens into a valley where something flies through (<see cref="Gap"/>). Sits beside the Track Generator, which has it built.
    /// </summary>
    [DisallowMultipleComponent]
    public class MountainBackdrop : MonoBehaviour, ITrackBuildStep
    {
        [Serializable]
        public struct Gap
        {
            [Tooltip("A line over the land (local x, z), and its heading (degrees): low ground either way along it.")]
            public Vector2 through;
            public float heading, halfWidth;
        }

        const string RootName = "Mountains";
        const int Around = 300;
        // metres past the land's edge, and the share of the height there
        static readonly (float past, float share)[] Rows =
        {
            (-14f, -1f), (4f, 0f), (45f, 0.05f), (95f, 0.16f), (150f, 0.34f), (205f, 0.56f), (260f, 0.8f), (310f, 1f), (370f, 0.86f), (440f, 0.5f),
        };

        [SerializeField] int seed = 3;
        [SerializeField] float height = 150f;
        [SerializeField] Material material;
        [SerializeField] List<Gap> gaps = new();
        Mesh mesh;

        public void Set(int seed, float height, Material material, List<Gap> gaps) => (this.seed, this.height, this.material, this.gaps) = (seed, height, material, gaps);

        public void OnTrackBuilt(TrackGenerator generator, TrackBuildResult result, IReadOnlyList<GameObject> roadChunks) =>
            Build(generator.transform.Find(TrackGenerator.GeneratedRootName), result.terrain);

        /// <summary>The same for a map of another generator.</summary>
        public void Build(Transform generated, Terrain land)
        {
            Discard();
            var old = generated ? generated.Find(RootName) : null;
            if (old)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            if (!generated || !land || !material) return;
            Vector3 corner = land.transform.position - generated.parent.position, size = land.terrainData.size;
            Vector2 middle = new(corner.x + size.x * 0.5f, corner.z + size.z * 0.5f), half = new(size.x * 0.5f, size.z * 0.5f);
            var random = new System.Random(seed);
            float ox = (float)random.NextDouble() * 5000f, oz = (float)random.NextDouble() * 5000f;

            var vertices = new List<Vector3>((Around + 1) * Rows.Length);
            var uvs = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(Around * (Rows.Length - 1) * 6);
            foreach (var (past, share) in Rows)
                for (int i = 0; i <= Around; i++)
                {
                    float a = i % Around * Mathf.PI * 2f / Around;
                    Vector2 way = new(Mathf.Sin(a), Mathf.Cos(a));
                    // out to the land's edge, a rectangle, its corners rounded off further out
                    float edge = Mathf.Min(half.x / Mathf.Max(1e-4f, Mathf.Abs(way.x)), half.y / Mathf.Max(1e-4f, Mathf.Abs(way.y)));
                    Vector2 rim = middle + way * edge, p = rim + way * past;
                    Vector2 inside = new(Mathf.Clamp(rim.x, middle.x - half.x + 1f, middle.x + half.x - 1f), Mathf.Clamp(rim.y, middle.y - half.y + 1f, middle.y + half.y - 1f));
                    float foot = corner.y + land.terrainData.GetInterpolatedHeight((inside.x - corner.x) / size.x, (inside.y - corner.z) / size.z);
                    float y, patchy = 0f;
                    if (share < 0f) y = foot - 6f; // tucked under the land
                    else
                    {
                        float Noise(float scale, float shift) => Mathf.PerlinNoise(p.x / scale + ox + shift, p.y / scale + oz - shift);
                        float range = Mathf.Lerp(0.3f, 1.15f, Mathf.SmoothStep(0f, 1f, (Noise(520f, 0f) - 0.25f) / 0.5f));
                        // creased, not rounded: ridges where the noise turns
                        float ridge = 1f - Mathf.Abs(Noise(190f, 50f) * 2f - 1f) * 1.5f, crag = 1f - Mathf.Abs(Noise(70f, 120f) * 2f - 1f) * 1.6f;
                        y = foot + share * height * range * (0.62f + 0.42f * ridge + 0.16f * crag) - (share <= 0f ? 0.4f : 0f);
                        patchy = (ridge + crag) * 0.16f - 0.1f;
                        foreach (var gap in gaps)
                        {
                            float h = gap.heading * Mathf.Deg2Rad;
                            float off = Mathf.Abs(Vector2.Dot(p - gap.through, new Vector2(Mathf.Cos(h), -Mathf.Sin(h))));
                            y = Mathf.Lerp(Mathf.Min(y, foot + 6f * share), y, Mathf.SmoothStep(0f, 1f, (off - gap.halfWidth) / 190f));
                        }
                    }
                    vertices.Add(new Vector3(p.x, y, p.y));
                    // the material's paint runs up v: grass at the foot, bare rock further up, higher on some slopes than on others
                    uvs.Add(new Vector2(0.5f, Mathf.Clamp01((y - foot) / height + patchy)));
                }
            int across = Around + 1;
            for (int r = 0; r < Rows.Length - 1; r++)
                for (int i = 0; i < Around; i++)
                {
                    int v = r * across + i;
                    triangles.Add(v); triangles.Add(v + across); triangles.Add(v + 1);
                    triangles.Add(v + 1); triangles.Add(v + across); triangles.Add(v + across + 1);
                }
            mesh = new Mesh { name = RootName };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // the seam's two columns are one place
            var normals = mesh.normals;
            for (int r = 0; r < Rows.Length; r++) normals[r * across] = normals[r * across + Around] = (normals[r * across] + normals[r * across + Around]).normalized;
            mesh.normals = normals;
            mesh.RecalculateBounds();

            var go = new GameObject(RootName);
            go.transform.SetParent(generated, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = go.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Discard()
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
        }

        void OnDestroy() => Discard();
    }
}
