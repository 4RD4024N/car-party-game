using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Capture the flag's modelled fields: each scene below goes in CaptureTheFlagMode.mapScenes (fields after the coded ones, in this order) and in the build
    /// once its file exists. Each field's own builder (PrototypeBuilder.Ctf&lt;Name&gt;.cs) builds its scene and calls <see cref="RegisterCtfScenes"/>.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        static readonly string[] CtfModelledScenes = { "Map_Ctf_Golf", "Map_Ctf_Forest", "Map_Ctf_Mars", "Map_Ctf_Pirate" };

        static string[] CtfMapScenesInFile(string playgroundText)
        {
            var match = Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.CaptureTheFlagMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>Names the modelled fields that exist CaptureTheFlagMode's map scenes and puts them in the build; no-op when both hold, so the upkeep calls it each time</summary>
        public static void RegisterCtfScenes()
        {
            if (!File.Exists(PlaygroundScenePath)) return;
            var wanted = CtfModelledScenes.Where(n => File.Exists($"{MapsFolder}/{n}.unity")).ToArray();
            if (wanted.Length == 0) return;
            var builds = EditorBuildSettings.scenes.ToList();
            bool buildsChanged = false;
            foreach (var name in wanted)
            {
                string path = $"{MapsFolder}/{name}.unity";
                if (builds.Any(b => b.path == path && b.enabled)) continue;
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
                buildsChanged = true;
                Debug.Log($"[CarParty] {name} added to the build's scenes.");
            }
            if (buildsChanged) EditorBuildSettings.scenes = builds.ToArray();

            var listed = CtfMapScenesInFile(File.ReadAllText(PlaygroundScenePath));
            if (listed != null && listed.SequenceEqual(wanted)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                var modes = playground.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<CaptureTheFlagMode>(true)).ToList();
                bool held = modes.Count > 0 && modes.All(mode =>
                {
                    var list = new SerializedObject(mode).FindProperty("mapScenes");
                    return list.arraySize == wanted.Length && Enumerable.Range(0, wanted.Length).All(i => list.GetArrayElementAtIndex(i).stringValue == wanted[i]);
                });
                if (modes.Count == 0 || held) return;
                SetMapScenes(playground, typeof(CaptureTheFlagMode), wanted);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
                Debug.Log($"[CarParty] Capture the flag's modelled fields: mapScenes = [{string.Join(", ", wanted)}].");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (!Application.isBatchMode && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}
