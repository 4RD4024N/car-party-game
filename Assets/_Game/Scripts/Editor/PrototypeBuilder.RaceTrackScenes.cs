using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using CarParty.Fx;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The race's three modelled tracks (Art/Tracks: Kartal Geçidi, Anadolu Grand Prix, Ege Sahil Yolu; see
    /// <see cref="RaceTracks"/>), each its own scene Map_Race_&lt;model&gt;. They were made once by building the track set
    /// into the Playground and splitting it; this builds each scene straight from its model and centre line instead, and
    /// again whenever either changes (a stamp of both in the scene), so a track redrawn in Blender reaches the game by
    /// itself (PrototypeBuilder.Auto). The race's map list already names these scenes and is left alone.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int RaceTrackScenesVersion = 1;
        const string RaceTrackStampPrefix = "Race Track #";

        static string RaceTrackScenePath(string model) => $"{MapsFolder}/Map_Race_{model}.unity";

        static string RaceTrackPathFile(string model) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtSource", "Tracks", model + ".path.json"));

        static string RaceTrackStamp(string model)
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            var text = new System.Text.StringBuilder($"v{RaceTrackScenesVersion}:{model}");
            string fbx = $"{TracksFolder}/{model}.fbx";
            if (File.Exists(fbx)) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(fbx))));
            if (File.Exists(RaceTrackPathFile(model))) text.Append(System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(RaceTrackPathFile(model)))));
            return Hash128.Compute(text.ToString()).ToString().Substring(0, 10);
        }

        static bool RaceTrackSceneOutOfDate(string model)
        {
            if (!File.Exists($"{TracksFolder}/{model}.fbx")) return false;
            string path = RaceTrackScenePath(model);
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + RaceTrackStampPrefix + RaceTrackStamp(model));
        }

        /// <summary>The upkeep: each track's scene built again when its model or centre line changed.</summary>
        public static void BuildRaceTrackScenesIfOutOfDate()
        {
            var due = RaceTracks.Where(t => RaceTrackSceneOutOfDate(t.model)).ToArray();
            if (due.Length == 0) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (var track in due) BuildRaceTrackScene(track.name, track.model, track.position);
                RegisterRaceTrackScenes();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Race/Rebuild Modelled Tracks")]
        public static void BuildRaceTrackScenes()
        {
            foreach (var (name, model, position) in RaceTracks) BuildRaceTrackScene(name, model, position);
            RegisterRaceTrackScenes();
        }

        static void BuildRaceTrackScene(string name, string model, Vector3 position)
        {
            if (!AssetDatabase.LoadAssetAtPath<GameObject>($"{TracksFolder}/{model}.fbx"))
            {
                Debug.LogWarning($"[CarParty] Race track model missing: {TracksFolder}/{model}.fbx");
                return;
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("RaceTracks");
            var set = root.AddComponent<RaceTrackSet>();
            new GameObject(RaceTrackStampPrefix + RaceTrackStamp(model)).transform.SetParent(root.transform, false);

            var track = BuildRaceTrack(name, model, position, root.transform);
            // The map revision's flagship track takes the shared daylight (docs/MapRevision/ART_BIBLE.md §1); the other
            // tracks keep the game's base look until their turn.
            if (model == "GrandPrix")
            {
                var air = new GameObject("Atmosphere");
                air.transform.SetParent(root.transform, false);
                air.transform.position = position;
                air.AddComponent<DriftAtmosphere>().Within(3000f).UsePreset(MapLookPreset.Day,
                    new MapLookTweak { Tint = new Color(0.95f, 0.82f, 0.62f), TintAmount = 0.06f });
            }
            var so = new SerializedObject(set);
            var list = so.FindProperty("tracks");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = name;
            AssignArray(element.FindPropertyRelative("gates"), track.gates);
            var widths = element.FindPropertyRelative("gateHalfWidths");
            widths.arraySize = track.halfWidths.Length;
            for (int i = 0; i < track.halfWidths.Length; i++) widths.GetArrayElementAtIndex(i).floatValue = track.halfWidths[i];
            AssignArray(element.FindPropertyRelative("banners"), track.banners);
            AssignArray(element.FindPropertyRelative("spawns"), track.spawns);
            element.FindPropertyRelative("fallY").floatValue = track.fallY;
            var pathProperty = element.FindPropertyRelative("path");
            pathProperty.arraySize = track.path.Length;
            for (int i = 0; i < track.path.Length; i++) pathProperty.GetArrayElementAtIndex(i).vector3Value = track.path[i];
            var indexProperty = element.FindPropertyRelative("gatePathIndex");
            indexProperty.arraySize = track.gatePathIndex.Length;
            for (int i = 0; i < track.gatePathIndex.Length; i++) indexProperty.GetArrayElementAtIndex(i).intValue = track.gatePathIndex[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            // Links into the always-loaded Playground: only the race takes these tracks (the combat race has its own).
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new()
                {
                    target = "GameSystems",
                    component = $"{typeof(RaceMode).FullName}, {typeof(RaceMode).Assembly.GetName().Name}",
                    index = 0,
                    field = "tracks",
                    array = false,
                    values = new Object[] { set },
                },
            });
            EditorUtility.SetDirty(links);

            EditorSceneManager.MarkSceneDirty(scene);
            SaveWithNetworkIds(scene, RaceTrackScenePath(model));
            Debug.Log($"[CarParty] Map_Race_{model} built ({name}): {track.gates.Length} gates, {track.spawns.Length} starts, " +
                      $"{track.path.Length} path points, falls below {track.fallY:0.0}.");
        }

        // Into the build list, and on the race's (not the combat race's) list of maps if it is not there yet.
        static void RegisterRaceTrackScenes()
        {
            var scenes = RaceTracks.Select(t => RaceTrackScenePath(t.model)).Where(File.Exists).ToArray();
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (string path in scenes)
            {
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();

            if (!File.Exists(PlaygroundScenePath)) return;
            string text = File.ReadAllText(PlaygroundScenePath);
            var missing = scenes.Select(Path.GetFileNameWithoutExtension).Where(s => !text.Contains("- " + s)).ToArray();
            if (missing.Length == 0) return;
            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<RaceMode>(true))
                {
                    if (mode.GetType() != typeof(RaceMode)) continue;
                    var so = new SerializedObject(mode);
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    var list = so.FindProperty("mapScenes");
                    foreach (string s in missing)
                    {
                        list.arraySize++;
                        list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = s;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
        }
    }
}
