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

        static string Levels(Map map, Transform dressing)
        {
            // by mesh and paint: the same container stands in six colours
            var light = new Dictionary<string, (Mesh mesh, Material[] materials)>();
            int done = 0;
            foreach (var near in dressing.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!near.TryGetComponent(out MeshFilter filter) || near.GetComponentInParent<LODGroup>(true)) continue;
                var mesh = filter.sharedMesh;
                // the props baked for this map, and shared ones in many materials; the sea is moved by its shader and is one piece
                if (!mesh || mesh.name == "Sea" || AssetDatabase.GetAssetPath(mesh) != map.PropsPath && (mesh.subMeshCount < 3 || !mesh.isReadable)) continue;
                string look = mesh.GetEntityId() + ":" + string.Join(",", near.sharedMaterials.Select(m => m ? m.name : "-"));
                if (!light.TryGetValue(look, out var far)) light[look] = far = Light(map, mesh, near.sharedMaterials);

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
                done++;
            }
            return $"[DriftTracks] {map.Key}: {done} things given levels, {light.Count(l => l.Value.mesh)} light meshes.";
        }

        /// <summary>Thins the mesh itself by distance and makes its far copy; none for one that is light already.</summary>
        static (Mesh mesh, Material[] materials) Light(Map map, Mesh mesh, Material[] materials)
        {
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
            AssetDatabase.AddObjectToAsset(far, map.PropsPath);
            Object.DestroyImmediate(work);
            // a mesh other maps share stays as it is
            if (triangles > 400 && mesh.lodCount < 2 && AssetDatabase.GetAssetPath(mesh) == map.PropsPath)
            {
                MeshLodUtility.GenerateMeshLods(mesh, NearLevels);
                EditorUtility.SetDirty(mesh);
            }
            return (far, kept);
        }
    }
}
