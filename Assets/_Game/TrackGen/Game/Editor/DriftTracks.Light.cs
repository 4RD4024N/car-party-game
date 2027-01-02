using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    // the dressing's cost by distance: thousands of triangles in up to eleven materials each, as modelled for close-ups.
    // Near, the mesh thins out by itself (Mesh LOD); from 25 times its size on a light copy in one to three materials stands
    // in; small things are gone where they would be a few pixels
    public static partial class DriftTracks
    {
        const int NearLevels = 5;

        [MenuItem("Car Party/Drift Generator/Lighten Dressing Of Built Maps")]
        static void LightenMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            foreach (var map in Maps) Debug.Log(Lighten(map.Key));
        }

        /// <summary>Gives a built map's dressing its levels without building it again.</summary>
        public static string Lighten(string key)
        {
            var map = Find(key);
            var scene = SceneManager.GetSceneByPath(map.ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(map.ScenePath, OpenSceneMode.Additive);
            var dressing = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Dressing");
            string report = dressing ? Levels(map, dressing.transform) : $"[DriftTracks] no dressing in {map.ScenePath}.";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened) EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            return report;
        }

        /// <summary>Levels for what stands in a map of another mode; the light copies go into <paramref name="meshes"/>.</summary>
        internal static int Levels(Transform dressing, string meshes)
        {
            var light = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            int done = 0;
            foreach (var near in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!near.TryGetComponent(out MeshFilter filter) || near.GetComponentInParent<LODGroup>(true)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                string look = mesh.GetEntityId() + ":" + string.Join(",", near.sharedMaterials.Select(m => m ? m.name : "-"));
                if (!light.TryGetValue(look, out var far)) light[look] = far = Light(meshes, mesh, near.sharedMaterials);
                Levels(near, far);
                done++;
            }
            return done;
        }

        static string Levels(Map map, Transform dressing)
        {
            // many-part things become one first, so they get their levels like any other prop
            string pieces = OnePieces(map, dressing);
            // by mesh and paint: the same container stands in six colours
            var light = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            int done = 0;
            foreach (var near in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!near.TryGetComponent(out MeshFilter filter) || near.GetComponentInParent<LODGroup>(true)) continue;
                var mesh = filter.sharedMesh;
                // the props baked for this map, and shared ones in many materials; the sea is moved by its shader and is one piece;
                // a mesh with no CPU copy (a yard block) is final as it is
                if (!mesh || !mesh.isReadable || mesh.name == "Sea" || AssetDatabase.GetAssetPath(mesh) != map.PropsPath && (mesh.subMeshCount < 3 || !mesh.isReadable)) continue;
                string look = mesh.GetEntityId() + ":" + string.Join(",", near.sharedMaterials.Select(m => m ? m.name : "-"));
                if (!light.TryGetValue(look, out var far)) light[look] = far = Light(map.PropsPath, mesh, near.sharedMaterials);

                Levels(near, far);
                done++;
            }
            // the levels first: the blocks are made of each box's two
            return $"[DriftTracks] {map.Key}: {done} things given levels, {light.Count(l => l.Value.mesh)} light meshes." + pieces + Blocks(map, dressing);
        }

        /// <summary>The thing's levels: itself, its light copy, and nothing where it would be a few pixels.</summary>
        static void Levels(MeshRenderer near, (Mesh mesh, Material[] materials) far)
        {
            var go = near.gameObject;
            // a batched mesh loses its levels
            GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(go) & ~StaticEditorFlags.BatchingStatic);
            var size = near.bounds.size;
            float s = Mathf.Max(size.x, size.y, size.z);
            var group = go.AddComponent<LODGroup>();
            var levels = new List<LOD>();
            float gone = s < 6f ? FarLook.At(s, Mathf.Max(120f, s * 160f)) : 0f;
            if (far.mesh)
            {
                var copy = new GameObject("Far");
                copy.transform.SetParent(go.transform, false);
                copy.AddComponent<MeshFilter>().sharedMesh = far.mesh;
                var renderer = copy.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = far.materials;
                if (s < 4f) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                levels.Add(new LOD(Mathf.Max(FarLook.At(s, Mathf.Clamp(s * 25f, 35f, 90f)), gone * 1.5f), new Renderer[] { near }));
                levels.Add(new LOD(gone, new Renderer[] { renderer }));
            }
            else levels.Add(new LOD(gone, new Renderer[] { near }));
            group.SetLODs(levels.ToArray());
            group.RecalculateBounds();
        }

        /// <summary>
        /// A prop of many small parts as a prefab of one mesh with its levels, colliders and scripts as they were. Its meshes
        /// go into <paramref name="meshes"/>; what is there already is used again.
        /// </summary>
        public static GameObject OnePiece(GameObject prefab, string folder, string meshes)
        {
            string path = $"{folder}/{prefab.name}.prefab";
            var made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (made) return made;
            if (!AssetDatabase.LoadAssetAtPath<Mesh>(meshes)) AssetDatabase.CreateAsset(new Mesh { name = "Props" }, meshes);
            var (mesh, materials) = Bake(prefab, meshes);
            var go = Object.Instantiate(prefab);
            try
            {
                go.name = prefab.name;
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var group in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
                foreach (var part in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var filter = part.GetComponent<MeshFilter>();
                    Object.DestroyImmediate(part);
                    if (filter) Object.DestroyImmediate(filter);
                }
                // bare nodes that only held a part
                foreach (var t in go.GetComponentsInChildren<Transform>(true).Reverse())
                    if (t != go.transform && t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var near = go.AddComponent<MeshRenderer>();
                near.sharedMaterials = materials;
                Levels(near, Light(meshes, mesh, materials));
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>A prefab's meshes as one, a submesh to a material, added to an asset.</summary>
        static (Mesh mesh, Material[] materials) Bake(GameObject prefab, string into)
        {
            if (prefab.name == BarrierProp)
            {
                var barrier = TyreStacks.Barrier(BarrierProp, false);
                AssetDatabase.AddObjectToAsset(barrier, into);
                return (barrier, BarrierMaterials(prefab));
            }
            var far = new HashSet<Renderer>();
            foreach (var group in prefab.GetComponentsInChildren<LODGroup>(true))
                foreach (var lod in group.GetLODs().Skip(1))
                    far.UnionWith(lod.renderers);
            var parts = new Dictionary<Material, List<CombineInstance>>();
            var toRoot = prefab.transform.worldToLocalMatrix;
            foreach (var part in prefab.GetComponentsInChildren<MeshRenderer>())
            {
                var mesh = part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (!mesh || !part.enabled || far.Contains(part)) continue;
                var materials = part.sharedMaterials;
                for (int i = 0; i < mesh.subMeshCount && materials.Length > 0; i++)
                {
                    var material = materials[Mathf.Min(i, materials.Length - 1)];
                    // blanked lettering is an empty mesh: combined, its submesh vanishes and the materials after it shift
                    if (!material || mesh.GetIndexCount(i) == 0) continue;
                    // a palette model straight from its file still wears the importer's plain white
                    if (material.name == "Lit") material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Arenas/Palette_Track.mat");
                    if (!parts.TryGetValue(material, out var list)) parts[material] = list = new List<CombineInstance>();
                    list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = toRoot * part.transform.localToWorldMatrix });
                }
            }
            var pieces = new List<CombineInstance>();
            foreach (var list in parts.Values)
            {
                var piece = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                piece.CombineMeshes(list.ToArray(), true, true);
                pieces.Add(new CombineInstance { mesh = piece });
            }
            // chosen before combining: changing it on a filled mesh empties its triangles
            var whole = new Mesh
            {
                name = prefab.name,
                indexFormat = pieces.Sum(p => p.mesh.vertexCount) < 65536 ? UnityEngine.Rendering.IndexFormat.UInt16 : UnityEngine.Rendering.IndexFormat.UInt32,
            };
            whole.CombineMeshes(pieces.ToArray(), false, false);
            foreach (var piece in pieces) Object.DestroyImmediate(piece.mesh);
            whole.RecalculateBounds();
            var (coated, paints) = Coated(whole, parts.Keys.ToArray());
            AssetDatabase.AddObjectToAsset(coated, into);
            return (coated, paints);
        }

        /// <summary>Thins the mesh itself by distance and makes its far copy; none for one that is light already.</summary>
        static (Mesh mesh, Material[] materials) Light(string asset, Mesh mesh, Material[] materials)
        {
            if (mesh.name == BarrierProp)
            {
                // thinned by the mesh tools its rings would lose what the tyre shader reads from them
                var plain = TyreStacks.Barrier(BarrierProp + "_Far", true);
                AssetDatabase.AddObjectToAsset(plain, asset);
                return (plain, materials);
            }
            int triangles = Enumerable.Range(0, mesh.subMeshCount).Sum(s => (int)mesh.GetIndexCount(s)) / 3;
            if (triangles < 400 && mesh.subMeshCount < 3) return (null, null);
            var work = Object.Instantiate(mesh);
            MeshLodUtility.GenerateMeshLods(work, -1);
            // boxes and other plain shapes keep theirs: thinned further their faces bend
            int budget = triangles < 1500 ? triangles : Mathf.Clamp(triangles / 8, 400, 1000), level = 0;
            while (level < work.lodCount - 1 && Enumerable.Range(0, work.subMeshCount).Sum(s => (int)work.GetLod(s, level).indexCount) / 3 > budget) level++;
            var (parts, kept) = FarLook.Merge(work, materials, 0.18f, 2, level);

            // only the corners still used
            var used = parts.SelectMany(p => p).Distinct().ToList();
            var place = new Dictionary<int, int>();
            foreach (int v in used) place[v] = place.Count;
            T[] Kept<T>(T[] all) => all.Length == 0 ? all : used.Select(v => all[v]).ToArray();
            var far = new Mesh
            {
                name = mesh.name + "_Far", vertices = Kept(work.vertices), normals = Kept(work.normals), tangents = Kept(work.tangents),
                uv = Kept(work.uv), uv2 = Kept(work.uv2), colors32 = Kept(work.colors32), subMeshCount = parts.Length,
            };
            for (int s = 0; s < parts.Length; s++) far.SetTriangles(parts[s].Select(v => place[v]).ToArray(), s);
            far.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(far, asset);
            Object.DestroyImmediate(work);
            // a mesh other maps share stays as it is
            if (triangles > 400 && mesh.lodCount < 2 && AssetDatabase.GetAssetPath(mesh) == asset)
            {
                MeshLodUtility.GenerateMeshLods(mesh, NearLevels);
                EditorUtility.SetDirty(mesh);
            }
            return (far, kept);
        }
    }
}
