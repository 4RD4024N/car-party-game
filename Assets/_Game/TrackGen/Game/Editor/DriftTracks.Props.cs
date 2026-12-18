using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    // the dressing's props in one paint (CoatBaker), and its floodlights as the shared prefab with a lamp of its own
    public static partial class DriftTracks
    {
        const string FloodlightProp = "Floodlight", LobbyPrefabs = "Assets/_Game/TrackGen/Prefabs/Lobby";
        // a thing this large is looked at: its own paints' detail maps stay
        const float CoatMaxSize = 6f;
        // modelled for close-ups no car gets to: a spare wheel came in seven thousand
        const int PropTriangles = 2600;
        // thin rims go to pieces that low, racked tyres and lettering at any: 0 keeps those as modelled (the far copy is light anyway)
        static readonly Dictionary<string, int> OwnTriangles = new() { ["SpareWheel"] = 4800, ["TireRack"] = 0, ["ServiceTent"] = 0 };

        /// <summary>The prop with its plain paints in one draw and no more triangles than a thing behind the barrier needs.</summary>
        static (Mesh mesh, Material[] materials) Coated(Mesh mesh, Material[] materials)
        {
            var size = mesh.bounds.size;
            if (Mathf.Max(size.x, size.y, size.z) > CoatMaxSize) return (mesh, materials);
            var (coated, paints) = CoatBaker.Bake(mesh, materials, CoatBaker.Coat());
            int most = OwnTriangles.Where(o => mesh.name.StartsWith(o.Key)).Select(o => o.Value).DefaultIfEmpty(PropTriangles).First();
            if (most > 0 && CoatBaker.Thinned(coated, most) is { } thin) coated = thin;
            coated.name = mesh.name;
            return (coated, paints);
        }

        static GameObject PlaceFloodlight(Transform parent, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(FloodlightKit.Stand, parent);
            go.name = FloodlightProp;
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            return go;
        }

        [MenuItem("Car Party/Drift Generator/Refresh Props And Floodlights Of Built Maps")]
        static void RefreshPropsMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(RefreshProps());
        }

        /// <summary>The built maps' props painted and their floodlights replaced in place; meshes keep their identity.</summary>
        public static string RefreshProps()
        {
            int draws = 0, left = 0, floods = 0;
            foreach (var map in Maps)
            {
                var scene = SceneManager.GetSceneByPath(map.ScenePath);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(map.ScenePath, OpenSceneMode.Additive);
                var dressing = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Dressing");
                if (dressing)
                {
                    foreach (var old in dressing.GetComponentsInChildren<Transform>(true).Where(t => t && t.name == FloodlightProp && !PrefabUtility.IsPartOfPrefabInstance(t)).ToList())
                    {
                        PlaceFloodlight(old.parent, old.localPosition, old.localRotation, old.localScale);
                        Object.DestroyImmediate(old.gameObject);
                        floods++;
                    }
                    // the lamps the port once hung on them by hand
                    foreach (var t in dressing.GetComponentsInChildren<Transform>(true).Where(t => t.name is "Lamp face" or "Flood").ToList())
                        if (t) Object.DestroyImmediate(t.gameObject);
                    Paint(map.PropsPath, dressing.GetComponentsInChildren<MeshRenderer>(true), ref draws, ref left);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            var lobby = Directory.GetFiles(LobbyPrefabs, "*.prefab").Select(p => (path: p, root: PrefabUtility.LoadPrefabContents(p))).ToList();
            Paint(LobbyMeshes, lobby.SelectMany(p => p.root.GetComponentsInChildren<MeshRenderer>(true)).ToArray(), ref draws, ref left);
            foreach (var (path, root) in lobby)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            return $"[DriftTracks] props painted: {draws} draws now {left}; {floods} floodlights replaced.";
        }

        static void Paint(string asset, MeshRenderer[] renderers, ref int draws, ref int left)
        {
            foreach (var users in renderers.Where(r => r.TryGetComponent(out MeshFilter f) && f.sharedMesh && AssetDatabase.GetAssetPath(f.sharedMesh) == asset)
                         .GroupBy(r => r.GetComponent<MeshFilter>().sharedMesh))
            {
                var mesh = users.Key;
                var materials = users.First().sharedMaterials;
                // one mesh in several liveries cannot carry its colours
                if (mesh.name.StartsWith(BarrierProp) || !mesh.isReadable || users.Any(r => !r.sharedMaterials.SequenceEqual(materials))) continue;
                string name = mesh.name;
                bool levels = mesh.lodCount > 1;
                var (coated, paints) = Coated(mesh, materials);
                if (ReferenceEquals(coated, mesh)) continue;
                if (levels && CoatBaker.Triangles(coated) > 400) MeshLodUtility.GenerateMeshLods(coated, NearLevels);
                coated.name = name;
                EditorUtility.CopySerialized(coated, mesh);
                EditorUtility.SetDirty(mesh);
                Object.DestroyImmediate(coated);
                foreach (var r in users)
                {
                    draws += materials.Length;
                    left += paints.Length;
                    r.sharedMaterials = paints;
                    EditorUtility.SetDirty(r);
                }
            }
        }
    }
}
