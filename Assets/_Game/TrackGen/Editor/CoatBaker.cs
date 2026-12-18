using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CarParty.TrackGen.EditorTools
{
    /// <summary>
    /// Plain paints of a model in one material (CarParty/Map Coat): each part's colour goes into its corners, so a prop of
    /// eleven materials is one draw and looks as it did. Glass, pictures, screens and whatever is asked for stay apart.
    /// </summary>
    public static class CoatBaker
    {
        const string CoatPath = "Assets/_Game/TrackGen/Materials/M_Map_Coat.mat", LampPath = "Assets/_Game/TrackGen/Materials/M_Map_CoatLit.mat";

        /// <summary>The coat; <paramref name="alwaysLit"/>: its lamps burn by day as well (indoors).</summary>
        public static Material Coat(bool alwaysLit = false)
        {
            string path = alwaysLit ? LampPath : CoatPath;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            m = new Material(Shader.Find("CarParty/Map Coat")) { enableInstancing = true };
            m.SetFloat("_GlowDay", alwaysLit ? 1f : 0.12f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>One colour, opaque, one-sided: nothing the coat would lose.</summary>
        public static bool Plain(Material m)
        {
            if (!m || m.shader.name is not ("Universal Render Pipeline/Lit" or "CarParty/Map Painted")) return false;
            if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") || m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") > 0.5f || m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f) return false;
            if (m.HasProperty("_Cull") && m.GetFloat("_Cull") != 2f || m.HasProperty("_Ground") && m.GetFloat("_Ground") > 0.5f) return false;
            return !m.HasProperty("_Metallic") || m.GetFloat("_Metallic") < 0.2f;
        }

        static Color32 Paint(Material m, Func<Material, float> glow)
        {
            var c = m.GetColor("_BaseColor");
            float bright = glow?.Invoke(m) ?? 0f;
            if (bright <= 0f && m.IsKeywordEnabled("_EMISSION"))
            {
                var e = m.GetColor("_EmissionColor");
                float peak = e.maxColorComponent;
                // a hint of glow on a paint is no lamp
                if (peak > 0.6f)
                {
                    bright = peak;
                    c = (e / peak).gamma;
                }
            }
            c.a = bright > 0f ? 0.51f + 0.49f * Mathf.Clamp01(bright / 4f) : Mathf.Clamp(m.GetFloat("_Smoothness"), 0f, 0.96f) * 0.5f;
            return c;
        }

        /// <summary>The mesh with its plain paints in one last submesh, or the same one when there is nothing to win.</summary>
        /// <param name="keep">Paints that stay a submesh of their own (looked up by others, or drawn better by their own shader).</param>
        /// <param name="glow">Brightness of a material that is a lamp though it does not say so; 0: as it says.</param>
        public static (Mesh mesh, Material[] materials) Bake(Mesh mesh, Material[] materials, Material coat, Func<Material, bool> keep = null,
            Func<Material, float> glow = null)
        {
            int parts = Mathf.Min(mesh.subMeshCount, materials.Length);
            var plain = Enumerable.Range(0, parts).Where(s => mesh.GetIndexCount(s) > 0 && Plain(materials[s]) && !(keep?.Invoke(materials[s]) ?? false)).ToList();
            if (plain.Count == 0 || plain.Count == 1 && glow == null) return (mesh, materials);
            var apart = Enumerable.Range(0, parts).Where(s => mesh.GetIndexCount(s) > 0 && !plain.Contains(s)).ToList();
            var temporary = new List<Mesh>();
            CombineInstance Piece(int s)
            {
                var one = Object.Instantiate(mesh);
                temporary.Add(one);
                var colour = plain.Contains(s) ? Paint(materials[s], glow) : new Color32(255, 255, 255, 255);
                one.colors32 = Enumerable.Repeat(colour, one.vertexCount).ToArray();
                return new CombineInstance { mesh = one, subMeshIndex = s, transform = Matrix4x4.identity };
            }
            var groups = apart.Select(s => new[] { Piece(s) }).Append(plain.Select(Piece).ToArray()).Select(g =>
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(g, true, true);
                temporary.Add(m);
                return new CombineInstance { mesh = m };
            }).ToArray();
            var whole = new Mesh { name = mesh.name, indexFormat = groups.Sum(g => g.mesh.vertexCount) < 65536 ? IndexFormat.UInt16 : IndexFormat.UInt32 };
            whole.CombineMeshes(groups, false, false);
            whole.RecalculateBounds();
            foreach (var m in temporary) Object.DestroyImmediate(m);
            return (whole, apart.Select(s => materials[s]).Append(coat).ToArray());
        }

        public static int Triangles(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(s => (int)mesh.GetIndexCount(s)) / 3;

        /// <summary>A copy of no more than about this many triangles, by the engine's own mesh levels; null when it is that light.</summary>
        public static Mesh Thinned(Mesh mesh, int triangles)
        {
            if (Triangles(mesh) <= triangles) return null;
            var work = Object.Instantiate(mesh);
            MeshLodUtility.GenerateMeshLods(work, -1);
            int level = 0;
            while (level < work.lodCount - 1 && Enumerable.Range(0, work.subMeshCount).Sum(s => (int)work.GetLod(s, level).indexCount) / 3 > triangles) level++;
            var lists = Enumerable.Range(0, work.subMeshCount).Select(s => work.GetTriangles(s, level, true)).ToArray();
            var used = lists.SelectMany(l => l).Distinct().ToList();
            var place = new Dictionary<int, int>();
            foreach (int v in used) place[v] = place.Count;
            T[] Kept<T>(T[] all) => all.Length == 0 ? all : used.Select(v => all[v]).ToArray();
            var thin = new Mesh
            {
                name = mesh.name, vertices = Kept(work.vertices), normals = Kept(work.normals), tangents = Kept(work.tangents), uv = Kept(work.uv),
                uv2 = Kept(work.uv2), colors32 = Kept(work.colors32), subMeshCount = lists.Length,
            };
            for (int s = 0; s < lists.Length; s++) thin.SetTriangles(lists[s].Select(v => place[v]).ToArray(), s);
            thin.RecalculateBounds();
            Object.DestroyImmediate(work);
            return thin;
        }

        /// <summary>A model's parts as one mesh in its root's space, a submesh to a material.</summary>
        public static (Mesh mesh, Material[] materials) Whole(GameObject model)
        {
            var byMaterial = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || !filter.TryGetComponent(out MeshRenderer r)) continue;
                for (int s = 0; s < filter.sharedMesh.subMeshCount && r.sharedMaterials.Length > 0; s++)
                {
                    var material = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)];
                    if (!material || filter.sharedMesh.GetIndexCount(s) == 0) continue;
                    if (!byMaterial.TryGetValue(material, out var list)) byMaterial[material] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = filter.sharedMesh, subMeshIndex = s, transform = model.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix });
                }
            }
            var pieces = byMaterial.Values.Select(l =>
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(l.ToArray(), true, true);
                return new CombineInstance { mesh = m };
            }).ToArray();
            var whole = new Mesh { name = model.name, indexFormat = IndexFormat.UInt32 };
            whole.CombineMeshes(pieces, false, false);
            whole.RecalculateBounds();
            foreach (var p in pieces) Object.DestroyImmediate(p.mesh);
            return (whole, byMaterial.Keys.ToArray());
        }

        /// <summary>A mesh into an asset file under its name: one there already is filled again and keeps its identity.</summary>
        public static Mesh Store(Mesh mesh, string path)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToList();
            var old = all.FirstOrDefault(m => m.name == mesh.name);
            if (old)
            {
                EditorUtility.CopySerialized(mesh, old);
                EditorUtility.SetDirty(old);
                Object.DestroyImmediate(mesh);
                return old;
            }
            if (all.Count == 0) AssetDatabase.CreateAsset(mesh, path);
            else AssetDatabase.AddObjectToAsset(mesh, path);
            return mesh;
        }
    }
}
