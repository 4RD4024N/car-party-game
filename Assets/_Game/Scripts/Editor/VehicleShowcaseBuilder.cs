using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    public static class VehicleShowcaseBuilder
    {
        const string Folder = "Assets/_Game/Art/ImportedVehicles/AssetsvilleTown";
        const string ScenePath = "Assets/_Game/Scenes/VehicleShowcase.unity";

        [MenuItem("Car Party/Cars/Create Vehicle Showcase")]
        public static void Create()
        {
            var paths = AssetDatabase.FindAssets("t:Model", new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetFileName(p).StartsWith("SK_veh_", StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p, StringComparer.Ordinal).ToArray();
            if (paths.Length == 0) { Debug.LogError("Vehicle showcase: no vehicle models found."); return; }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
                ground.name = "Showroom Floor";
                SceneManager.MoveGameObjectToScene(ground, scene);
                ground.transform.localScale = new Vector3(6.5f, 1, 4.8f);
                UnityEngine.Object.DestroyImmediate(ground.GetComponent<Collider>());
                var light = new GameObject("Directional Light", typeof(Light));
                SceneManager.MoveGameObjectToScene(light, scene);
                var sun = light.GetComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.5f;
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
                var cameraObject = new GameObject("Showcase Camera", typeof(Camera), typeof(AudioListener));
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                var camera = cameraObject.GetComponent<Camera>(); camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.24f, 0.29f, 0.34f); camera.orthographic = true; camera.orthographicSize = 29;
                camera.transform.position = new Vector3(0, 42, -40); camera.transform.LookAt(new Vector3(0, 0, 0));
                for (int i = 0; i < paths.Length; i++)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                    var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
                    model.name = System.IO.Path.GetFileNameWithoutExtension(paths[i]);
                    var renderers = model.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) { Debug.LogWarning("No renderer: " + paths[i]); continue; }
                    Bounds bounds = renderers[0].bounds;
                    foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
                    float maxDimension = Mathf.Max(bounds.size.x, bounds.size.z);
                    float scale = maxDimension > 0 ? Mathf.Min(1f, 7.5f / maxDimension) : 1f;
                    model.transform.localScale = Vector3.one * scale;
                    float x = (i % 6 - 2.5f) * 9.5f, z = (1 - i / 6) * 13f;
                    model.transform.position = new Vector3(x - bounds.center.x * scale, -bounds.min.y * scale, z - bounds.center.z * scale);
                    var label = new GameObject("Label " + model.name, typeof(TextMesh));
                    SceneManager.MoveGameObjectToScene(label, scene);
                    label.transform.position = new Vector3(x, 0.06f, z - 5.2f);
                    label.transform.rotation = Quaternion.Euler(90, 0, 0);
                    var text = label.GetComponent<TextMesh>(); text.text = model.name.Replace("SK_veh_", "");
                    text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center; text.characterSize = 0.32f; text.fontSize = 48; text.color = new Color(0.086f, 0.118f, 0.18f);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new Exception("Scene could not be saved");
                Debug.Log($"Vehicle showcase saved: {ScenePath}, {paths.Length} models.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            AssetDatabase.Refresh();
        }
    }
}
