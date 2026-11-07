using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace CarParty.EditorTools
{
    /// <summary>
    /// PARK USTASI's maps, all in one upkeep: each new map built again if its models changed (the mall stays as baked,
    /// see <see cref="ParkingImporter"/>), then every built one in the build and on the mode's list, in
    /// <see cref="ParkScenes"/>' order.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        // The mall first (map number 0, the one the single mapScene was), then in the plan's order (docs/MapPlan.md 3.21).
        static readonly string[] ParkScenes = { "Map_Parking", ParkCinemaScene, ParkExpoScene, ParkStopScene };

        static string[] BuiltParkScenes => ParkScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        /// <summary>The upkeep: see the class's summary.</summary>
        public static void UpdateParkMaps()
        {
            BuildParkCinemaIfOutOfDate();
            BuildParkExpoIfOutOfDate();
            BuildParkStopIfOutOfDate();
            RegisterParkMaps();
        }

        // The Playground parking mode's map list as saved (its scene file read as text; empty if it has none).
        static List<string> PlaygroundParkScenes()
        {
            var found = new List<string>();
            var lines = File.ReadAllLines(PlaygroundScenePath);
            int i = System.Array.FindIndex(lines, l => l.TrimEnd().EndsWith("CarParty.Modes.ParkingMode"));
            if (i < 0) return found;
            for (i++; i < lines.Length && !lines[i].StartsWith("---"); i++)
            {
                if (lines[i].Trim() != "mapScenes:") continue;
                for (int j = i + 1; j < lines.Length && lines[j].TrimStart().StartsWith("- "); j++) found.Add(lines[j].Trim().Substring(2).Trim());
                break;
            }
            return found;
        }

        static void RegisterParkMaps()
        {
            var scenes = BuiltParkScenes;
            var builds = EditorBuildSettings.scenes.ToList();
            bool buildChanged = false;
            foreach (var scene in scenes)
            {
                string path = $"{MapsFolder}/{scene}.unity";
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry != null && entry.enabled) continue;
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
                buildChanged = true;
            }
            if (buildChanged) EditorBuildSettings.scenes = builds.ToArray();

            if (scenes.Length == 0 || !File.Exists(PlaygroundScenePath) || PlaygroundParkScenes().SequenceEqual(scenes)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                SetMapScenes(playground, typeof(ParkingMode), scenes);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            UnityEngine.Debug.Log($"[CarParty] Park Ustası's maps: {string.Join(", ", scenes)}.");
        }
    }
}
