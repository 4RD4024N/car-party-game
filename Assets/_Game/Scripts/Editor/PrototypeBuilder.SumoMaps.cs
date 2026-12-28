using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>The sumo's six maps (<see cref="SumoPlans"/>), each a scene of its own: the upkeep builds stale ones and gives them to the mode and the build in order.</summary>
    public static partial class PrototypeBuilder
    {
        static bool IsSumoMapModel(string path) => path.Contains("/Art/Arenas/Sumo/") && path.EndsWith(".fbx");

        public static void UpdateSumoMaps()
        {
            var stale = Enumerable.Range(0, SumoPlans.Length).Where(i => SumoPlanOutOfDate(SumoPlans[i])).ToArray();
            if (stale.Length > 0) KeepingOpenScenes(() => System.Array.ForEach(stale, BuildSumoPlan));
            RegisterSumoMaps();
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild All Sumo Maps")]
        public static void RebuildAllSumoMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            KeepingOpenScenes(() =>
            {
                for (int i = 0; i < SumoPlans.Length; i++) BuildSumoPlan(i);
            });
            RegisterSumoMaps();
        }

        static void KeepingOpenScenes(System.Action work)
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                work();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static string[] SumoMapScenesBuilt() => SumoPlans.Select(p => p.scene).Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        static string[] SumoModeMapScenesInFile(string playgroundText)
        {
            var match = Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.SumoMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>A sumo scene of the build that is no longer played, or whose file is gone</summary>
        static bool OldSumoMap(EditorBuildSettingsScene b) =>
            b.path.StartsWith(MapsFolder + "/Map_Sumo") && !SumoPlans.Any(p => b.path == SumoPlanScene(p));

        /// <summary>Gives SumoMode every built map in order and the build the same; no-op when it all holds, so the upkeep calls it each time</summary>
        public static void RegisterSumoMaps()
        {
            var scenes = SumoMapScenesBuilt();
            if (scenes.Length == 0 || !File.Exists(PlaygroundScenePath)) return;

            var paths = scenes.Select(s => $"{MapsFolder}/{s}.unity").ToArray();
            if (!paths.All(p => EditorBuildSettings.scenes.Any(b => b.path == p && b.enabled))
                || EditorBuildSettings.scenes.Any(OldSumoMap))
            {
                var builds = EditorBuildSettings.scenes.Where(b => !OldSumoMap(b)).ToList();
                foreach (string path in paths)
                {
                    var entry = builds.FirstOrDefault(b => b.path == path);
                    if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                    else entry.enabled = true;
                }
                EditorBuildSettings.scenes = builds.ToArray();
            }

            var listed = SumoModeMapScenesInFile(File.ReadAllText(PlaygroundScenePath));
            if (listed == null || listed.SequenceEqual(scenes)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                SetMapScenes(playground, typeof(SumoMode), scenes);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            Debug.Log($"[CarParty] Sumo plays {scenes.Length} maps: {string.Join(", ", scenes)}");
        }
    }
}
