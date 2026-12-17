using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// How a model is drawn from afar: its small parts take the colour of a big one, so a building in seven materials is
    /// two or three draws. Walls with windows (CarParty/Building Facade) keep their own material: their lights are the view.
    /// </summary>
    public static class FarLook
    {
        const string Facade = "CarParty/Building Facade";
        // the engine's detail setting at High; lower settings bring every distance in
        const float LodBias = 2f, ViewHeight = 1.155f;

        static readonly Dictionary<Mesh, (Mesh mesh, Material[] materials)> Buildings = new();

        /// <summary>Screen share (a LODGroup's) at which something this big stands this far off (m).</summary>
        public static float At(float size, float distance) => Mathf.Clamp(size * LodBias / (ViewHeight * distance), 0.0005f, 0.95f);

        /// <summary>The triangles of every part under the few materials kept: windowed walls, the biggest others, and what stands out.</summary>
        public static (List<int>[] triangles, Material[] materials) Merge(Mesh mesh, Material[] materials, float share, int most, int lod = 0)
        {
            int parts = Mathf.Min(mesh.subMeshCount, materials.Length);
            var vertices = mesh.vertices;
            var area = new float[parts];
            for (int s = 0; s < parts; s++)
            {
                var t = mesh.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3) area[s] += Vector3.Cross(vertices[t[i + 1]] - vertices[t[i]], vertices[t[i + 2]] - vertices[t[i]]).magnitude;
            }
            float all = area.Sum();
            bool Windowed(int s) => materials[s] && materials[s].shader.name == Facade;
            var plain = Enumerable.Range(0, parts).Where(s => !Windowed(s)).OrderByDescending(s => area[s]).ToList();
            // in three materials or fewer there is little to win: a board keeps its arrows
            var kept = plain.Where((s, i) => i == 0 || parts <= 3 || i < most && area[s] > share * all).ToList();
            // what stands out is what it is known by from afar: a chimney's red bands, the arrows on a board, a lit crown
            // one colour (the widest) and one light (the brightest) at most
            foreach (bool light in new[] { false, true })
            {
                var odd = plain.Where(s => !kept.Contains(s) && Glows(materials[s]) == light && area[s] > (light ? 0.0002f : 0.01f) * all)
                    .Select(s => (part: s, off: kept.Min(k => Unlike(materials[s], materials[k])))).Where(p => p.off > 0.7f)
                    .OrderByDescending(p => light ? p.off : area[p.part]).FirstOrDefault();
                if (odd.off > 0f) kept.Add(odd.part);
            }
            var looks = kept.Concat(Enumerable.Range(0, parts).Where(Windowed)).ToList();
            var triangles = looks.Select(_ => new List<int>()).ToArray();
            for (int s = 0; s < parts; s++)
            {
                int look = looks.IndexOf(s);
                if (look < 0) look = kept.Select((k, i) => (i, off: Unlike(materials[s], materials[k]))).OrderBy(p => p.off).First().i;
                triangles[look].AddRange(lod > 0 ? mesh.GetTriangles(s, lod, true) : mesh.GetTriangles(s));
            }
            return (triangles, looks.Select(s => materials[s]).ToArray());
        }

        static bool Glows(Material m) => m && m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor");

        static float Unlike(Material a, Material b)
        {
            static Color Of(Material m)
            {
                if (!m) return Color.grey;
                var c = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.grey;
                return Glows(m) ? c + m.GetColor("_EmissionColor") : c;
            }
            Color x = Of(a), y = Of(b);
            return Mathf.Abs(x.r - y.r) + Mathf.Abs(x.g - y.g) + Mathf.Abs(x.b - y.b);
        }

        /// <summary>A placed building's second level, from this far (m) on.</summary>
        public static void Add(GameObject building, float from)
        {
            if (building.GetComponentInChildren<LODGroup>()) return;
            var filters = building.GetComponentsInChildren<MeshFilter>();
            if (filters.Length != 1 || !filters[0].TryGetComponent(out MeshRenderer near)) return;
            var mesh = filters[0].sharedMesh;
            if (!mesh || !mesh.isReadable || mesh.subMeshCount < 3) return;
            if (!Buildings.TryGetValue(mesh, out var far) || !far.mesh)
            {
                // one per model, kept for the next track
                var (triangles, materials) = Merge(mesh, near.sharedMaterials, 0.12f, 2);
                far = (Object.Instantiate(mesh), materials);
                far.mesh.name = mesh.name + "_Far";
                far.mesh.hideFlags = HideFlags.DontSave;
                far.mesh.subMeshCount = triangles.Length;
                for (int s = 0; s < triangles.Length; s++) far.mesh.SetTriangles(triangles[s], s, false);
                far.mesh.bounds = mesh.bounds;
                Buildings[mesh] = far;
            }
            var go = new GameObject("Far") { isStatic = near.gameObject.isStatic };
            go.transform.SetParent(near.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = far.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = far.materials;
            var group = building.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(0.9f, new Renderer[] { near }), new LOD(0f, new Renderer[] { renderer }) });
            group.RecalculateBounds();
            var lods = group.GetLODs();
            lods[0].screenRelativeTransitionHeight = At(group.size, from);
            group.SetLODs(lods);
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
        }
    }
}
