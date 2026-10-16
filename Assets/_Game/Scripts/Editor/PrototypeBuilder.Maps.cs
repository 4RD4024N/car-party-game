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
    /// <summary>
    /// Splits the Playground's big fixed maps off into scenes of their own (Scenes/Maps), each loaded only while a
    /// round is played on it (GameManager loads it through NGO and unloads it after). The Playground keeps what is
    /// always there: the room, the free-drive ground (the bomb's arena), the game systems, the camera.
    /// <para>
    /// Unity keeps no references across scenes: every field in the Playground that pointed into a map (a mode's arena
    /// set, its spawn points, the ball, the loot) is recorded in that map's <see cref="MapLinks"/>, which sets it again
    /// when the map loads, and cleared here. Each mode played on a map gets its scene's name
    /// (<see cref="GameMode.MapScene"/>). The scenes go into the build list.
    /// </para>
    /// Run it again after anything rebuilds a map into the Playground (Rebuild Everything From Scratch, the city and
    /// arena updates): the map's scene is made afresh from what the Playground holds.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string MapsFolder = Root + "/Scenes/Maps";

        /// <summary>Each map scene: the Playground roots it takes, and the modes played on it.</summary>
        static readonly (string scene, string[] roots, System.Type[] modes)[] MapScenes =
        {
            ("Map_City", new[] { "City" }, new[] { typeof(CopsAndRobbersMode) }),
            ("Map_Sumo", new[] { "SumoArenas" }, new[] { typeof(SumoMode), typeof(KingOfTheHillMode) }),
            ("Map_Race", new[] { "RaceTracks" }, new[] { typeof(RaceMode), typeof(CombatRaceMode) }),
            ("Map_Football", new[] { "FootballStadium", "FootballSpawnPoints" }, new[] { typeof(FootballMode) }),
        };

        [MenuItem("Car Party/Split Maps Into Scenes", priority = 3)]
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
                SetMapScene(playground, modeTypes, sceneName);
                if (roots.Count == 0)
                {
                    // Split before: the Playground no longer holds it.
                    EditorSceneManager.SaveScene(playground);
                    report.Add($"{sceneName}: already its own scene");
                    continue;
                }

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
                report.Add($"{sceneName}: {string.Join(", ", rootNames)}; links {string.Join(", ", recorded.Select(l => $"{TypeName(l.component)}.{l.field}"))}");
            }

            // Every map scene and the Playground again, with the in-scene network objects' ids of their scene.
            foreach (var (sceneName, _, _) in MapScenes)
            {
                string path = $"{MapsFolder}/{sceneName}.unity";
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path))
                    SaveWithNetworkIds(EditorSceneManager.OpenScene(path, OpenSceneMode.Single), path);
            }
            SaveWithNetworkIds(EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single), PlaygroundScenePath);
            AddMapScenesToBuild();
            Debug.Log("[CarParty] Maps split into scenes:\n" + string.Join("\n", report));
        }

        static string TypeName(string assemblyQualified) => assemblyQualified.Split(',')[0].Split('.').Last();

        // The modes on this map are told its scene's name.
        static void SetMapScene(Scene playground, System.Type[] modeTypes, string sceneName)
        {
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<GameMode>(true))
            {
                if (!modeTypes.Contains(mode.GetType())) continue;
                var so = new SerializedObject(mode);
                so.FindProperty("mapScene").stringValue = sceneName;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>
        /// Every serialized reference from the Playground into <paramref name="map"/>: recorded (the field whole, an
        /// array in its order) and cleared, so the Playground saves without references across scenes.
        /// </summary>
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

        static void AddMapScenesToBuild()
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            foreach (var (sceneName, _, _) in MapScenes)
            {
                string path = $"{MapsFolder}/{sceneName}.unity";
                if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(path) || scenes.Any(s => s.path == path)) continue;
                scenes.Add(new EditorBuildSettingsScene(path, true));
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
