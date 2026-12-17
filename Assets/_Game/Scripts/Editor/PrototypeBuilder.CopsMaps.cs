using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Hırsız Polis maps as one list: the scenes the city generator made (Map_Cops_Gen_*), told to the Playground's mode in this order</summary>
    // an unbuilt scene stays off the list, since a missing scene fails to load
    public static partial class PrototypeBuilder
    {
        /// <summary>scenes the city map generator made (Map_Cops_Gen_*): the mode's only maps</summary>
        public const string GeneratedCopsPrefix = "Map_Cops_Gen_";

        static string[] BuiltCopsScenes => Directory.Exists(MapsFolder)
            ? Directory.GetFiles(MapsFolder, GeneratedCopsPrefix + "*.unity").Select(Path.GetFileNameWithoutExtension).OrderBy(s => s, System.StringComparer.Ordinal).ToArray()
            : System.Array.Empty<string>();

        /// <summary>syncs the cops mode's map list and the build with the scenes that exist (the generator's tool calls it)</summary>
        public static void RegisterCopsMapsNow() => RegisterCopsMaps();

        /// <summary>palette material of the city's modelled props (the race tracks' look)</summary>
        public static Material CityPaletteMaterial() => TrackPalette();

        public static void BuildCopsMapsIfOutOfDate() => RegisterCopsMaps();

        static void RegisterCopsMaps()
        {
            var scenes = BuiltCopsScenes;
            if (scenes.Length == 0) return;
            var builds = EditorBuildSettings.scenes.ToList();
            bool buildsChanged = false;
            foreach (string scene in scenes)
            {
                string path = $"{MapsFolder}/{scene}.unity";
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else if (!entry.enabled) entry.enabled = true;
                else continue;
                buildsChanged = true;
            }
            if (buildsChanged) EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath) || PlaygroundHasCopsScenes(scenes)) return;

            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                SetMapScenes(playground, typeof(CopsAndRobbersMode), scenes);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
                Debug.Log("[CarParty] Hırsız Polis plays on: " + string.Join(", ", scenes) + ".");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        // The Playground's cops mode has exactly this list and no single scene (its scene file read as text).
        static bool PlaygroundHasCopsScenes(string[] scenes)
        {
            var lines = File.ReadAllLines(PlaygroundScenePath);
            int mode = System.Array.FindIndex(lines, l => l.TrimEnd().EndsWith("CarParty.Modes.CopsAndRobbersMode"));
            if (mode < 0) return true;
            for (int i = mode + 1; i < lines.Length && !lines[i].StartsWith("--- "); i++)
            {
                string line = lines[i].Trim();
                if (line.StartsWith("mapScene:") && line.Substring("mapScene:".Length).Trim().Length > 0) return false;
                if (!line.StartsWith("mapScenes:")) continue;
                var list = new List<string>();
                for (int j = i + 1; j < lines.Length && lines[j].TrimStart().StartsWith("- "); j++) list.Add(lines[j].Trim().Substring(2).Trim());
                return list.SequenceEqual(scenes);
            }
            return false;
        }
    }
}
