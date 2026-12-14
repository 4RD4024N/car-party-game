using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Hırsız Polis maps as one list: builds each out-of-date map, then tells the Playground's mode of every built scene, in this order</summary>
    // an unbuilt scene stays off the list, since a missing scene fails to load
    public static partial class PrototypeBuilder
    {
        static readonly string[] CopsScenes = { "Map_City", CopsCappSceneName, CopsWestScene, CopsPrisonScene };

        /// <summary>Scenes the city map generator made (Map_Cops_Gen_*), after the modelled maps.</summary>
        public const string GeneratedCopsPrefix = "Map_Cops_Gen_";

        static string[] BuiltCopsScenes => CopsScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity"))
            .Concat(Directory.Exists(MapsFolder)
                ? Directory.GetFiles(MapsFolder, GeneratedCopsPrefix + "*.unity").Select(Path.GetFileNameWithoutExtension).OrderBy(s => s, System.StringComparer.Ordinal)
                : Enumerable.Empty<string>())
            .ToArray();

        /// <summary>The cops mode's map list and the build made to match the scenes there are now (the generator's tool calls it).</summary>
        public static void RegisterCopsMapsNow() => RegisterCopsMaps();

        /// <summary>The palette material the city's modelled props are shown in (the race tracks' look).</summary>
        public static Material CityPaletteMaterial() => TrackPalette();

        public static void BuildCopsMapsIfOutOfDate()
        {
            Try("cops kapadokya", BuildCopsCappIfOutOfDate);
            Try("cops west", BuildCopsWestIfOutOfDate);
            Try("cops prison", BuildCopsPrisonIfOutOfDate);
            RegisterCopsMaps();
        }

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
