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
    /// The sumo's six maps (MapPlan 3.2): Kıyamet Stadyumu comes from the set (SumoArenas.fbx, swapped in from SumoRuin.fbx by <see cref="DressSumoRuin"/>),
    /// the other five have scenes of their own. The old turntable and station islands are retired (<see cref="SumoRetiredArenas"/>, <see cref="SumoRetiredScenes"/>).
    /// The upkeep builds stale scenes, gives SumoMode every map in <see cref="SumoMapOrder"/> and registers them in the build;
    /// the set's split lists only its own parts, so the list is set again after it.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoSetVersion = 1;
        const string SumoSetStampPrefix = "SumoArenas #";

        static readonly string[] SumoMapOrder =
        {
            SumoPikapScene,
            SumoPinballScene,
            SumoRoofScene,
            SumoStationScene,
            "Map_Sumo_05_tiers",
            SumoMarketScene,
        };

        /// <summary>Set islands that are no map any more (old turntable, old station); left out when built and checked</summary>
        static readonly string[] SumoRetiredArenas = { "ARENA_01_dohyo", "ARENA_04_donut" };

        /// <summary>Retired sumo scenes, kept out of the build (the splitter puts every scene of the folder in)</summary>
        static readonly string[] SumoRetiredScenes = { "Map_Sumo_02_hexagon", "Map_Sumo_03_cross", "Map_Sumo_04_donut", "Map_Sumo_06_islands" };

        static bool IsSumoMapModel(string path) =>
            path.EndsWith(SumoModelPath) || path.EndsWith(SumoPikapModelPath) || path.EndsWith(SumoRuinModelPath)
            || path.EndsWith(SumoPinballModel) || path.EndsWith(SumoRoofModelPath) || path.EndsWith(SumoMarketModelPath)
            || path.EndsWith(SumoStationModelPath);

        // the old turntable model was part of the set's stamp; its hash stays so the remaining scene is not seen as stale
        const string SumoSetLegacyPikap = "WfUwF7/Dqm5hOo2WV5MCsg==";

        static string SumoSetStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            return Hash128.Compute(Hash(SumoModelPath) + "|" + SumoSetLegacyPikap + "|" + Hash(SumoRuinModelPath) + "|v" + SumoSetVersion)
                .ToString().Substring(0, 10);
        }

        static void StampSumoSet(Transform setRoot)
        {
            var stamp = new GameObject(SumoSetStampPrefix + SumoSetStamp());
            stamp.transform.SetParent(setRoot, false);
        }

        static bool SumoSetSceneStale(string sceneText) => !sceneText.Contains("m_Name: " + SumoSetStampPrefix + SumoSetStamp());

        public static void UpdateSumoMaps()
        {
            BuildSumoPikapIfOutOfDate();
            BuildSumoPinballIfOutOfDate();
            BuildSumoRoofIfOutOfDate();
            BuildSumoStationIfOutOfDate();
            BuildSumoMarketIfOutOfDate();
            RegisterSumoMaps();
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild All Sumo Maps")]
        public static void RebuildAllSumoMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                RebuildSumoMaps();
                BuildSumoPikapScene();
                BuildSumoPinballScene();
                BuildSumoRoofScene();
                BuildSumoStationScene();
                BuildSumoMarketScene();
                RegisterSumoMaps();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static string[] SumoMapScenesBuilt() => SumoMapOrder.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        static string[] SumoModeMapScenesInFile(string playgroundText)
        {
            var match = Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.SumoMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>Gives SumoMode every built map in order and the build the same; no-op when it all holds, so the upkeep calls it each time</summary>
        public static void RegisterSumoMaps()
        {
            var scenes = SumoMapScenesBuilt();
            if (scenes.Length == 0 || !File.Exists(PlaygroundScenePath)) return;

            var paths = scenes.Select(s => $"{MapsFolder}/{s}.unity").ToArray();
            var retired = SumoRetiredScenes.Select(s => $"{MapsFolder}/{s}.unity").ToArray();
            if (!paths.All(p => EditorBuildSettings.scenes.Any(b => b.path == p && b.enabled))
                || EditorBuildSettings.scenes.Any(b => retired.Contains(b.path)))
            {
                var builds = EditorBuildSettings.scenes.Where(b => !retired.Contains(b.path)).ToList();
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
