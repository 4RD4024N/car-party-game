using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CarParty.TrackGen.Game.EditorTools
{
    /// <summary>
    /// The race set-up's inspector: where the track stands with the game (scene saved, in the build, on the race's map list)
    /// and a button that puts it on the list.
    /// </summary>
    [CustomEditor(typeof(TrackRaceSetup))]
    public class TrackRaceSetupEditor : Editor
    {
        const string PlaygroundPath = "Assets/_Game/Scenes/Playground.unity";

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var setup = (TrackRaceSetup)target;
            var scene = setup.gameObject.scene;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Race mode", EditorStyles.boldLabel);
            bool saved = !string.IsNullOrEmpty(scene.path);
            bool inBuild = saved && EditorBuildSettings.scenes.Any(s => s.path == scene.path && s.enabled);
            bool onList = saved && OnRaceList(scene.name);
            Status("Scene saved", saved);
            Status("In the build", inBuild);
            Status("On the race's map list", onList);

            var generator = setup.GetComponent<TrackGenerator>();
            var layout = generator ? generator.LastResult?.race : null;
            if (layout != null)
                EditorGUILayout.HelpBox($"{layout.gates.Length} gates · {layout.spawns.Length} grid slots · bots' path {layout.path.Length} points",
                    MessageType.None);

            using (new EditorGUI.DisabledScope(!saved || (inBuild && onList)))
                if (GUILayout.Button(inBuild && onList ? "Registered for Race Mode" : "Register for Race Mode", GUILayout.Height(24)))
                    Register(scene);
            if (!saved) EditorGUILayout.HelpBox("Save the scene first (Maps folder, e.g. Map_Race_MyTrack).", MessageType.Info);
        }

        static void Status(string label, bool ok) =>
            EditorGUILayout.LabelField(label, ok ? "✓" : "—", ok ? EditorStyles.boldLabel : EditorStyles.label);

        static bool OnRaceList(string sceneName) =>
            File.Exists(PlaygroundPath) && File.ReadAllText(PlaygroundPath).Contains("- " + sceneName + "\n");

        /// <summary>Into the build list, and onto the race's (not the combat race's) map list in the Playground.</summary>
        static void Register(Scene scene)
        {
            if (!EditorUtility.DisplayDialog("Register for Race Mode",
                    $"Add '{scene.name}' to the Build Settings and to the race's map list in Playground.unity?\n\n" +
                    "The Playground scene is opened alongside this one, changed and saved.", "Register", "Cancel"))
                return;
            if (scene.isDirty) EditorSceneManager.SaveScene(scene);

            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == scene.path);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(scene.path, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            if (OnRaceList(scene.name)) return;
            var playground = SceneManager.GetSceneByPath(PlaygroundPath);
            bool opened = !playground.isLoaded;
            if (opened) playground = EditorSceneManager.OpenScene(PlaygroundPath, OpenSceneMode.Additive);
            int added = 0;
            foreach (var root in playground.GetRootGameObjects())
                foreach (var mode in root.GetComponentsInChildren<RaceMode>(true))
                {
                    if (mode.GetType() != typeof(RaceMode)) continue; // the combat race has its own maps
                    var so = new SerializedObject(mode);
                    var list = so.FindProperty("mapScenes");
                    bool present = false;
                    for (int i = 0; i < list.arraySize; i++) present |= list.GetArrayElementAtIndex(i).stringValue == scene.name;
                    if (present) continue;
                    so.FindProperty("mapScene").stringValue = string.Empty;
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).stringValue = scene.name;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    added++;
                }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            if (opened) EditorSceneManager.CloseScene(playground, true);
            Debug.Log(added > 0
                ? $"[TrackGen] {scene.name} is on the race's map list and in the build."
                : $"[TrackGen] No race mode found in {PlaygroundPath} to add {scene.name} to.");
        }
    }
}
