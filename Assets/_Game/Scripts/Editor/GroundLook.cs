using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Map_Ground (free roam) in the race tracks' look: its flat materials onto Map Track Palette, its round trees swapped
    /// for pines. Look only: colliders, names and positions stay. Runs once per GroundLookVersion, also after the scene is rebuilt.</summary>
    [InitializeOnLoad]
    public static class GroundLook
    {
        const int GroundLookVersion = 1;
        const string ScenePath = "Assets/_Game/Scenes/Maps/Map_Ground.unity";
        const string StampPrefix = "GroundTrackLook #";
        const string Drift = "Assets/_Game/Art/Drift/";

        // flat material -> (colour, grass mode); null colour keeps the material's own (clean paint)
        static readonly Dictionary<string, (Color? colour, float grass)> Looks = new()
        {
            ["Asphalt"] = (new Color(0.03f, 0.03f, 0.03f), 0f), // dark neutral level face: drawn as the tracks' asphalt
            ["Grass"] = (new Color(0.35f, 0.6f, 0.15f), 2f),
            ["Wall"] = (null, 0f), ["Ramp"] = (null, 0f), ["Platform"] = (null, 0f), ["PlatformRing"] = (null, 0f),
            ["Pitch"] = (null, 2f), ["FieldWall"] = (null, 0f), ["GatePillar"] = (null, 0f), ["Cone"] = (null, 0f),
            ["Crate"] = (null, 0f), ["TreeLeaves"] = (null, 0f),
        };

        static GroundLook() => EditorApplication.delayCall += ApplyIfDue;

        static void ApplyIfDue()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (!File.Exists(ScenePath) || File.ReadAllText(ScenePath).Contains($"m_Name: {StampPrefix}{GroundLookVersion}")) return;
            Apply();
        }

        [MenuItem("Car Party/Maps/Free Roam/Apply Track Look", priority = 60)]
        public static void Apply()
        {
            var scene = EditorSceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var roots = scene.GetRootGameObjects();
            foreach (var old in roots.Where(r => r.name.StartsWith(StampPrefix))) Object.DestroyImmediate(old);

            var made = new Dictionary<Material, Material>();
            int swapped = 0;
            foreach (var renderer in roots.SelectMany(r => r.GetComponentsInChildren<Renderer>(true)))
            {
                var mats = renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m || !AssetDatabase.GetAssetPath(m).StartsWith("Assets/_Game/Materials/") || !Looks.TryGetValue(m.name, out var look)) continue;
                    if (!made.TryGetValue(m, out var track)) made[m] = track = TrackMaterial(m, look.colour, look.grass);
                    mats[i] = track;
                    changed = true;
                }
                if (!changed) continue;
                renderer.sharedMaterials = mats;
                swapped++;
            }

            int trees = SwapTrees(roots.FirstOrDefault(r => r.name == "Trees"));

            EdgeSeams.Ground(scene);
            var stamp = new GameObject(StampPrefix + GroundLookVersion);
            SceneManager_Move(stamp, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened && EditorSceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            Debug.Log($"[CarParty] Map_Ground: track look laid on {swapped} renderers, {trees} trees now pines.");
        }

        static void SceneManager_Move(GameObject go, UnityEngine.SceneManagement.Scene scene) =>
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);

        static Material TrackMaterial(Material source, Color? colour, float grass)
        {
            string path = $"Assets/_Game/Art/Arenas/FreeRoam_{source.name}.mat";
            var shader = Shader.Find("CarParty/Map Track Palette");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            var tint = colour ?? (source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white);
            tint.a = 1f;
            m.SetTexture("_BaseMap", null);
            m.SetTexture("_SurfaceIds", null);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Grass", grass);
            m.SetFloat("_Patches", 0f);
            m.SetFloat("_Smoothness", 0.3f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        // each tree's modelled crown (child "Model") becomes a pine or spruce of the same height; the trunk collider stays
        static int SwapTrees(GameObject root)
        {
            if (!root) return 0;
            var conifers = new[] { "PassGenerated/Vegetation/Pine0", "PassGenerated/Vegetation/Pine1", "PassGenerated/Vegetation/Pine2",
                    "TeaGenerated/Vegetation/Spruce0", "TeaGenerated/Vegetation/Spruce1" }
                .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>($"{Drift}{p}.prefab")).Where(p => p).ToArray();
            if (conifers.Length == 0) return 0;
            int count = 0;
            foreach (Transform tree in root.transform)
            {
                var model = tree.Find("Model");
                if (!model) continue;
                var old = Bounds(model.gameObject);
                Object.DestroyImmediate(model.gameObject);
                var pine = (GameObject)PrefabUtility.InstantiatePrefab(conifers[count % conifers.Length], tree);
                pine.name = "Model";
                pine.transform.localPosition = Vector3.zero;
                pine.transform.localRotation = Quaternion.Euler(0f, count * 47f % 360f, 0f);
                foreach (var c in pine.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                var now = Bounds(pine);
                float height = old.size.y > 0.5f ? old.size.y : 6.2f;
                pine.transform.localScale *= height / Mathf.Max(0.1f, now.size.y);
                now = Bounds(pine);
                pine.transform.position += Vector3.up * (tree.position.y - now.min.y);
                foreach (var t in pine.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
                count++;
            }
            return count;
        }

        static Bounds Bounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }
    }
}
