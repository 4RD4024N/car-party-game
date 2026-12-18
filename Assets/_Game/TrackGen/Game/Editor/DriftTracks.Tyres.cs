using System.Collections.Generic;
using System.Linq;
using CarParty.TrackGen.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    // the free-standing tyre barrier: its model's twelve tyres were 13 thousand triangles. The maps stand TyreStacks' in its
    // place, the same size, under the tyre walls' shader; the model itself stays for the maps that place it by hand
    public static partial class DriftTracks
    {
        const string BarrierProp = "TireBarrier", BarrierModel = "Assets/_Game/Art/Drift/Prefabs/Individual/TireBarrier.prefab";
        const string LobbyMeshes = "Assets/_Game/TrackGen/Prefabs/Lobby/LobbyProps.asset", LobbyBarrier = "Assets/_Game/TrackGen/Prefabs/Lobby/TireBarrier.prefab";

        static Material BareTyres() => TrackGenMenu.TyreMaterial("Assets/_Game/TrackGen/Materials/M_TrackGen_TyreWall.mat");

        /// <summary>Steel, feet, tyres: the submeshes of <see cref="TyreStacks.Barrier"/>.</summary>
        static Material[] BarrierMaterials(GameObject model)
        {
            Material Of(string part) => model.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name.StartsWith(part)).sharedMaterial;
            return new[] { Of("End tie"), Of("Ground foot"), BareTyres() };
        }

        [MenuItem("Car Party/Drift Generator/Refresh Tyre Barriers Of Built Maps")]
        static void RefreshBarriersMenu()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Debug.Log(RefreshBarriers());
        }

        /// <summary>The built maps' and the lobby's barriers made again in place: their meshes keep their identity.</summary>
        public static string RefreshBarriers()
        {
            var materials = BarrierMaterials(AssetDatabase.LoadAssetAtPath<GameObject>(BarrierModel));
            var ours = new HashSet<Mesh>();
            foreach (string path in Maps.Select(m => m.PropsPath).Append(LobbyMeshes))
                foreach (var old in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Where(m => m.name == BarrierProp || m.name == BarrierProp + "_Far"))
                {
                    var made = TyreStacks.Barrier(old.name, old.name != BarrierProp);
                    EditorUtility.CopySerialized(made, old);
                    Object.DestroyImmediate(made);
                    EditorUtility.SetDirty(old);
                    ours.Add(old);
                }
            int Dress(IEnumerable<GameObject> roots)
            {
                int n = 0;
                foreach (var r in roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)))
                    if (r.TryGetComponent(out MeshFilter f) && f.sharedMesh && ours.Contains(f.sharedMesh))
                    {
                        r.sharedMaterials = materials;
                        EditorUtility.SetDirty(r);
                        n++;
                    }
                return n;
            }
            var lobby = PrefabUtility.LoadPrefabContents(LobbyBarrier);
            int dressed = Dress(new[] { lobby });
            PrefabUtility.SaveAsPrefabAsset(lobby, LobbyBarrier);
            PrefabUtility.UnloadPrefabContents(lobby);
            foreach (var map in Maps)
            {
                var scene = SceneManager.GetSceneByPath(map.ScenePath);
                bool opened = !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(map.ScenePath, OpenSceneMode.Additive);
                dressed += Dress(scene.GetRootGameObjects());
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
            return $"[DriftTracks] {ours.Count} tyre barrier meshes made again, {dressed} renderers dressed.";
        }
    }
}
