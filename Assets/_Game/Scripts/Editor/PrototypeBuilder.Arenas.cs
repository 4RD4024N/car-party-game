using System.Collections.Generic;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        public static void AddArenasToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects().Where(r => r.name is "SumoArena" or "SumoArenas" or "ArenaSpawnPoints").ToList())
                Object.DestroyImmediate(root);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Arenas added: {arenas.Count} sumo arenas");
        }

        static void Configure(GameMode mode, Transform[] spawns, params (string name, object value)[] settings)
        {
            var so = new SerializedObject(mode);
            AssignArray(so.FindProperty("spawnPoints"), spawns);
            foreach (var (name, value) in settings)
            {
                var property = so.FindProperty(name);
                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case Object o: property.objectReferenceValue = o; break;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material PaletteMaterial()
        {
            var material = CreateMaterial("CityPalette", Color.white, 0.15f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            EditorUtility.SetDirty(material);
            return material;
        }

        static GameObject InstantiatePrefixedModel(string path, string name, Vector3 position)
        {
            ConfigurePrefixedImport(path);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = name;
            root.transform.position = position;
            SetupPrefixedObjects(root, PaletteMaterial());
            return root;
        }

        static Transform FindPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(prefix));

        static Transform[] FindAllPrefixed(Transform root, string prefix) =>
            root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();

        static Transform SpawnAbove(Transform marker, Transform parent, string name, float lift)
        {
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up);
            return Marker(name, parent, marker.position + Vector3.up * lift,
                forward.sqrMagnitude > 0.01f ? Quaternion.LookRotation(forward.normalized) : Quaternion.identity);
        }


        const string SecondBallName = "Ball2";
        const float SecondBallParkDepth = 30f;
        // sliding goal posts FootballMode moves inward as goals narrow, found by name (FootballMode.GoalPostNames)
        static readonly (string name, float side, float z)[] GoalPosts =
        {
            ("GoalPostRedLeft", -1f, -1f), ("GoalPostRedRight", -1f, 1f),
            ("GoalPostBlueLeft", 1f, -1f), ("GoalPostBlueRight", 1f, 1f),
        };
        const float GoalPostRadius = 0.35f;

        static SumoArenaSet BuildSumoArenas(Vector3 origin)
        {
            var root = InstantiatePrefixedModel(SumoModelPath, "SumoArenas", origin);
            // retired islands (old turntable, old station) are maps of their own now
            foreach (var retired in root.transform.Cast<Transform>().Where(t => SumoRetiredArenas.Contains(t.name)).ToList())
                Object.DestroyImmediate(retired.gameObject);
            // themed arena's own model swapped in before the list is read
            DressSumoRuin(root.transform);
            StampSumoSet(root.transform);
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            var arenaRoots = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("ARENA_")).OrderBy(t => t.name).ToList();
            list.arraySize = arenaRoots.Count;
            var report = new List<string>();
            for (int i = 0; i < arenaRoots.Count; i++)
            {
                var arena = arenaRoots[i];
                var element = list.GetArrayElementAtIndex(i);
                var hill = FindPrefixed(arena, "MK_HILL");
                var markers = FindAllPrefixed(arena, "MK_SPAWN_");
                element.FindPropertyRelative("name").stringValue = arena.name;
                element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
                AssignArray(element.FindPropertyRelative("spawns"), markers);
                element.FindPropertyRelative("hill").objectReferenceValue = hill;
                element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 4.5f;
                report.Add($"{arena.name} ({markers.Length} starts{(hill ? ", ring" : "")})");
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log("[CarParty] Sumo arenas: " + string.Join(", ", report));
            return set;
        }

        public static void RebuildSumoMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var old in scene.GetRootGameObjects().Where(r => r.name == "SumoArenas").ToList())
                Object.DestroyImmediate(old);
            var arenas = BuildSumoArenas(PlaygroundArenaTop);
            var sumo = Object.FindFirstObjectByType<SumoMode>();
            if (sumo) Configure(sumo, System.Array.Empty<Transform>(), ("arenas", arenas));
            SaveWithNetworkIds(scene, PlaygroundScenePath);
            SplitMapsIntoScenes();
            // split lists only the set's parts, so own-scene maps go back on
            RegisterSumoMaps();
        }

        static bool SumoMapsOutOfDate()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(SumoModelPath);
            if (!model) return false;
            if (SumoRuinOutOfDate()) return true;
            foreach (Transform arena in model.transform)
            {
                if (!arena.name.StartsWith("ARENA_") || SumoRetiredArenas.Contains(arena.name)) continue;
                string path = $"{MapsFolder}/Map_Sumo_{PartName(arena.name)}.unity";
                if (IsHandKept($"Map_Sumo_{PartName(arena.name)}")) continue;
                if (!System.IO.File.Exists(path)) return true;
                // starts and ring aren't compared: tiers use their own model and would always mismatch
                if (SumoSetSceneStale(System.IO.File.ReadAllText(path))) return true;
            }
            return false;
        }
    }
}
