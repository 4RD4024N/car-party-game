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
    /// The sumo's six maps (MapPlan 3.2), wired into the mode:
    /// <list type="bullet">
    /// <item>One is a part of the sumo set (Art/Arenas/SumoArenas.fbx, split into a scene a part): Kıyamet Stadyumu
    /// (Map_Sumo_05_tiers, swapped in from SumoRuin.fbx by <see cref="DressSumoRuin"/>).</item>
    /// <item>Five are scenes of their own, each from its model: Dev Pikap (Map_Sumo_01_dohyo), Dev Langırt
    /// (Map_Sumo_Pinball), Gökdelen Tepesi (Map_Sumo_Roof), Yörünge İstasyonu (Map_Sumo_Station) and Yüzen Pazar
    /// (Map_Sumo_06_market).</item>
    /// </list>
    /// The turntable and the station used to be the set's first and fourth islands (ARENA_01_dohyo, ARENA_04_donut):
    /// made again from scratch as their own models, their old nodes are retired and so is the station's old scene
    /// (<see cref="SumoRetiredArenas"/>, <see cref="SumoRetiredScenes"/>; the turntable's scene keeps its name).
    /// The upkeep (PrototypeBuilder.Auto) builds the scenes that are out of date, then gives SumoMode every one of them
    /// in <see cref="SumoMapOrder"/> and puts them into the build (<see cref="RegisterSumoMaps"/>). The set's split
    /// (SplitIntoParts) lists only its own parts, so the list is set again after it.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Raise when the set's dressing changes (the ruin's hook), so the set's scenes are made again.</summary>
        const int SumoSetVersion = 1;
        const string SumoSetStampPrefix = "SumoArenas #";

        /// <summary>
        /// SumoMode's maps, in this order (its onlyMap names one of them). The old 02 hexagon, 03 cross and 06 islands are
        /// not among them: the pinball table, the rooftop and the floating market took their places.
        /// </summary>
        static readonly string[] SumoMapOrder =
        {
            SumoPikapScene,        // Dev Pikap
            SumoPinballScene,      // Dev Langırt
            SumoRoofScene,         // Gökdelen Tepesi
            SumoStationScene,      // Yörünge İstasyonu
            "Map_Sumo_05_tiers",   // Kıyamet Stadyumu
            SumoMarketScene,       // Yüzen Pazar
        };

        /// <summary>
        /// Islands of the set's model that are no map any more (the model may still hold them until it is exported
        /// again): left out when the set is built and when its scenes are checked. ARENA_01_dohyo was the old
        /// turntable (the plain round record), ARENA_04_donut the old station.
        /// </summary>
        static readonly string[] SumoRetiredArenas = { "ARENA_01_dohyo", "ARENA_04_donut" };

        /// <summary>
        /// Sumo scenes no mode plays any more, each replaced by a map of its own: kept out of the build (the map
        /// splitter puts every scene of the maps' folder in). The old station's scene is gone from the project too.
        /// </summary>
        static readonly string[] SumoRetiredScenes = { "Map_Sumo_02_hexagon", "Map_Sumo_03_cross", "Map_Sumo_04_donut", "Map_Sumo_06_islands" };

        /// <summary>The models the sumo's maps are made from (a change to any of them is upkeep news).</summary>
        static bool IsSumoMapModel(string path) =>
            path.EndsWith(SumoModelPath) || path.EndsWith(SumoPikapModelPath) || path.EndsWith(SumoRuinModelPath)
            || path.EndsWith(SumoPinballModel) || path.EndsWith(SumoRoofModelPath) || path.EndsWith(SumoMarketModelPath)
            || path.EndsWith(SumoStationModelPath);

        // The old turntable's model was dressed into the set and so was part of its stamp. The turntable is a scene of
        // its own now; the old model's hash stays in the stamp so that the set's remaining scene, made from the very
        // same models, is not taken for stale and built again for nothing.
        const string SumoSetLegacyPikap = "WfUwF7/Dqm5hOo2WV5MCsg==";

        // What the set's scenes were made from: its model, the model swapped into it, and the dressing's version.
        static string SumoSetStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            return Hash128.Compute(Hash(SumoModelPath) + "|" + SumoSetLegacyPikap + "|" + Hash(SumoRuinModelPath) + "|v" + SumoSetVersion)
                .ToString().Substring(0, 10);
        }

        /// <summary>The stamp under the set's root (kept in every part's scene by the split, as no part's node).</summary>
        static void StampSumoSet(Transform setRoot)
        {
            var stamp = new GameObject(SumoSetStampPrefix + SumoSetStamp());
            stamp.transform.SetParent(setRoot, false);
        }

        /// <summary>A part's scene (its text) made from other models or an older dressing than today's.</summary>
        static bool SumoSetSceneStale(string sceneText) => !sceneText.Contains("m_Name: " + SumoSetStampPrefix + SumoSetStamp());

        /// <summary>The upkeep: the sumo's own-scene maps built when out of date, then the mode told of every map.</summary>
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

        /// <summary>The sumo's maps that have a scene now, in <see cref="SumoMapOrder"/>.</summary>
        static string[] SumoMapScenesBuilt() => SumoMapOrder.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        /// <summary>SumoMode's map list in the Playground's file (null: no sumo there).</summary>
        static string[] SumoModeMapScenesInFile(string playgroundText)
        {
            var match = Regex.Match(playgroundText.Replace("\r\n", "\n"),
                @"m_EditorClassIdentifier: CarParty\.Runtime::CarParty\.Modes\.SumoMode\n(?:  (?!mapScenes:).*\n)*?  mapScenes:(?: \[\])?\n((?:  - .*\n)*)");
            if (!match.Success) return null;
            return match.Groups[1].Value.Split('\n').Where(l => l.StartsWith("  - ")).Select(l => l.Substring(4).Trim()).ToArray();
        }

        /// <summary>
        /// SumoMode plays every sumo map built (in <see cref="SumoMapOrder"/>, the retired islands not), each is in the
        /// build and the retired scenes are not. Does nothing when all of it holds already, so the upkeep calls it
        /// every time.
        /// </summary>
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
