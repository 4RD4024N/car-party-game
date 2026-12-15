using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>Splits the Playground's big maps into scenes in Scenes/Maps; re-run after anything rebuilds a map there</summary>
    public static partial class PrototypeBuilder
    {
        const string MapsFolder = Root + "/Scenes/Maps";
        const string LobbyMapScene = "Map_Lobby";

        static readonly (string scene, string[] roots, System.Type[] modes)[] MapScenes =
        {
            ("Map_City", new[] { "City" }, new[] { typeof(CopsAndRobbersMode) }),
            // king of the hill: HillMaps
            ("Map_Sumo", new[] { "SumoArenas" }, new[] { typeof(SumoMode) }),
            // combat race: CombatMaps
            ("Map_Race", new[] { "RaceTracks" }, new[] { typeof(RaceMode) }),
            // football: FootballMaps
            // bomb: arena built in code (BombMode.Arena)
            ("Map_Ground", new[] { "Environment", "Walls", "Ramps", "Crates", "Cones", "Trees", "ParkedCar_Yellow", "ParkedCar_Blue", "BombSpawnPoints" },
                System.Array.Empty<System.Type>()),
        };

        /// <summary>Multi-part maps (sumo islands, race tracks): one scene per part, {scene}_{part}</summary>
        static readonly (string scene, string root, System.Type set, string list, (System.Type mode, bool needsHill)[] modes)[] SplitMaps =
        {
            ("Map_Sumo", "SumoArenas", typeof(SumoArenaSet), "arenas", new[] { (typeof(SumoMode), false) }),
            ("Map_Race", "RaceTracks", typeof(RaceTrackSet), "tracks", new[] { (typeof(RaceMode), false) }),
        };

        /// <summary>Multi-part map still in one scene</summary>
        static bool SplitMapsDue() => SplitMaps.Any(m => AssetDatabase.LoadAssetAtPath<SceneAsset>($"{MapsFolder}/{m.scene}.unity"));

        /// <summary>Hand-edited map scenes: the scene is the master, never rewritten from its model</summary>
        public static readonly HashSet<string> HandKeptMapScenes = new() { "Map_Sumo_05_tiers" };

        static bool ignoreHandKept;

        public static bool IsHandKept(string sceneName) =>
            !ignoreHandKept && HandKeptMapScenes.Contains(sceneName) && System.IO.File.Exists($"{MapsFolder}/{sceneName}.unity");

        public static void SplitMapsIntoScenes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var report = new List<string>();

            foreach (var (sceneName, rootNames, modeTypes) in MapScenes)
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                var roots = playground.GetRootGameObjects().Where(g => rootNames.Contains(g.name)).ToList();
                string path = $"{MapsFolder}/{sceneName}.unity";
                if (roots.Count == 0)
                {
                    // already split: the Playground lacks it
                    report.Add($"{sceneName}: already its own scene");
                    continue;
                }
                SetMapScene(playground, modeTypes, sceneName);
                if (sceneName == LobbyMapScene) SetLobbyScene(playground, sceneName);

                var map = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                foreach (var go in roots) SceneManager.MoveGameObjectToScene(go, map);
                var linksObject = new GameObject("MapLinks");
                SceneManager.MoveGameObjectToScene(linksObject, map);
                var links = linksObject.AddComponent<MapLinks>();
                var recorded = RecordAndClearLinks(playground, map);
                links.SetLinks(recorded);
                EditorUtility.SetDirty(links);

                EditorSceneManager.SaveScene(playground);
                EditorSceneManager.SaveScene(map, path);
                report.Add($"{sceneName}: {string.Join(", ", roots.Select(r => r.name))}; links {string.Join(", ", recorded.Select(l => $"{TypeName(l.component)}.{l.field}"))}");
            }

            foreach (var split in SplitMaps) SplitIntoParts(split, report);

            foreach (string path in MapScenePaths())
                SaveWithNetworkIds(EditorSceneManager.OpenScene(path, OpenSceneMode.Single), path);
            SaveWithNetworkIds(EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single), PlaygroundScenePath);
            AddMapScenesToBuild();
            Debug.Log("[CarParty] Maps split into scenes:\n" + string.Join("\n", report));
        }

        /// <summary>Splits a multi-part map into one scene per part, same links</summary>
        static void SplitIntoParts((string scene, string root, System.Type set, string list, (System.Type mode, bool needsHill)[] modes) split,
            List<string> report)
        {
            string wholePath = $"{MapsFolder}/{split.scene}.unity";
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(wholePath)) return;

            var scene = EditorSceneManager.OpenScene(wholePath, OpenSceneMode.Single);
            var parts = new List<(string node, bool hill)>();
            var setComponent = FindSet(scene, split.root, split.set);
            if (!setComponent)
            {
                Debug.LogError($"[CarParty] {split.scene}: no {split.set.Name} on {split.root}; left whole.");
                return;
            }
            var entries = new SerializedObject(setComponent).FindProperty(split.list);
            for (int i = 0; i < entries.arraySize; i++)
            {
                var entry = entries.GetArrayElementAtIndex(i);
                var node = PartNode(entry, setComponent.transform);
                var hill = entry.FindPropertyRelative("hill");
                parts.Add((node ? node.name : null, hill != null && hill.objectReferenceValue));
            }
            if (parts.Count == 0 || parts.Any(p => p.node == null) || parts.Select(p => p.node).Distinct().Count() != parts.Count)
            {
                Debug.LogError($"[CarParty] {split.scene}: its parts could not be told apart under {split.root}; left whole.");
                return;
            }

            var names = new List<string>();
            for (int i = 0; i < parts.Count; i++)
            {
                scene = EditorSceneManager.OpenScene(wholePath, OpenSceneMode.Single);
                setComponent = FindSet(scene, split.root, split.set);
                var so = new SerializedObject(setComponent);
                var list = so.FindProperty(split.list);
                for (int j = list.arraySize - 1; j >= 0; j--)
                    if (j != i) list.DeleteArrayElementAtIndex(j);
                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (Transform child in setComponent.transform.Cast<Transform>().ToList())
                    if (child.name != parts[i].node && parts.Any(p => p.node == child.name)) Object.DestroyImmediate(child.gameObject);

                string name = $"{split.scene}_{PartName(parts[i].node)}";
                // hand-kept scene stays as edited
                if (!IsHandKept(name)) EditorSceneManager.SaveScene(scene, $"{MapsFolder}/{name}.unity", saveAsCopy: false);
                names.Add(name);
            }
            AssetDatabase.DeleteAsset(wholePath);

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var (modeType, needsHill) in split.modes)
            {
                var own = names.Where((_, i) => !needsHill || parts[i].hill).ToArray();
                SetMapScenes(playground, modeType, own);
            }
            EditorSceneManager.SaveScene(playground);
            report.Add($"{split.scene}: one scene each - {string.Join(", ", names)}");
        }

        static Component FindSet(Scene scene, string rootName, System.Type set)
        {
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == rootName);
            return root ? root.GetComponent(set) : null;
        }

        /// <summary>Node under root that an entry's first transform reference belongs to</summary>
        static Transform PartNode(SerializedProperty entry, Transform root)
        {
            var it = entry.Copy();
            var end = entry.GetEndProperty();
            while (it.Next(true) && !SerializedProperty.EqualContents(it, end))
            {
                if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                var t = it.objectReferenceValue switch
                {
                    Transform tr => tr,
                    Component c => c.transform,
                    GameObject g => g.transform,
                    _ => null,
                };
                while (t && t.parent && t.parent != root) t = t.parent;
                if (t && t.parent == root) return t;
            }
            return null;
        }

        /// <summary>"ARENA_06_islands" → "06_islands", "MountainPass" → "MountainPass".</summary>
        static string PartName(string node)
        {
            string name = node.StartsWith("ARENA_") ? node.Substring(6) : node;
            return new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());
        }

        static string TypeName(string assemblyQualified) => assemblyQualified.Split(',')[0].Split('.').Last();

        static void SetMapScene(Scene playground, System.Type[] modeTypes, string sceneName)
        {
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<GameMode>(true))
            {
                if (!modeTypes.Contains(mode.GetType())) continue;
                var so = new SerializedObject(mode);
                so.FindProperty("mapScene").stringValue = sceneName;
                so.FindProperty("mapScenes").arraySize = 0;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // a mode on a multi-part map gets all its scenes
        static void SetMapScenes(Scene playground, System.Type modeType, string[] scenes)
        {
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<GameMode>(true))
            {
                if (mode.GetType() != modeType) continue;
                var so = new SerializedObject(mode);
                so.FindProperty("mapScene").stringValue = string.Empty;
                var list = so.FindProperty("mapScenes");
                list.arraySize = scenes.Length;
                for (int i = 0; i < scenes.Length; i++) list.GetArrayElementAtIndex(i).stringValue = scenes[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static void SetLobbyScene(Scene playground, string sceneName)
        {
            foreach (var root in playground.GetRootGameObjects())
            foreach (var gameManager in root.GetComponentsInChildren<GameManager>(true))
            {
                var so = new SerializedObject(gameManager);
                so.FindProperty("lobbyScene").stringValue = sceneName;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>Records and clears Playground-to-map references so the map saves with none across scenes</summary>
        static List<MapLinks.Link> RecordAndClearLinks(Scene playground, Scene map)
        {
            var links = new List<MapLinks.Link>();
            foreach (var root in playground.GetRootGameObjects())
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!component) continue;
                var so = new SerializedObject(component);
                var fields = new List<string>();
                var it = so.GetIterator();
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference || !InScene(it.objectReferenceValue, map)) continue;
                    string field = it.propertyPath.Split('.')[0];
                    if (it.propertyPath != field && !it.propertyPath.StartsWith(field + ".Array.data["))
                    {
                        Debug.LogWarning($"[CarParty] {component.name}/{component.GetType().Name}.{it.propertyPath} points into {map.name}: " +
                                         "only whole fields and arrays are linked; this one is left as it is.");
                        continue;
                    }
                    if (!fields.Contains(field)) fields.Add(field);
                }
                foreach (string field in fields)
                {
                    var property = so.FindProperty(field);
                    var link = new MapLinks.Link
                    {
                        target = PathOf(component.transform),
                        component = $"{component.GetType().FullName}, {component.GetType().Assembly.GetName().Name}",
                        index = System.Array.IndexOf(component.GetComponents(component.GetType()), component),
                        field = field,
                        array = property.isArray,
                    };
                    if (property.isArray)
                    {
                        link.values = Enumerable.Range(0, property.arraySize)
                            .Select(i => property.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                        property.arraySize = 0;
                    }
                    else
                    {
                        link.values = new[] { property.objectReferenceValue };
                        property.objectReferenceValue = null;
                    }
                    links.Add(link);
                }
                if (fields.Count > 0) so.ApplyModifiedPropertiesWithoutUndo();
            }
            return links;
        }

        static bool InScene(Object value, Scene scene) => value switch
        {
            GameObject go => go.scene == scene,
            Component c => c && c.gameObject.scene == scene,
            _ => false,
        };

        static string PathOf(Transform t) => t.parent ? PathOf(t.parent) + "/" + t.name : t.name;

        // excludes tool scenes like Maps/ParkingPreview
        static IEnumerable<string> MapScenePaths() =>
            AssetDatabase.FindAssets("t:Scene", new[] { MapsFolder }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => !p.Contains("Preview/")).OrderBy(p => p);

        /// <summary>Build list: every map scene in, stale ones out</summary>
        static void AddMapScenesToBuild()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(s => !s.path.StartsWith(MapsFolder + "/") || AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path)).ToList();
            foreach (string path in MapScenePaths())
                if (scenes.All(s => s.path != path)) scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
