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
    /// <item>Three are parts of the sumo set (Art/Arenas/SumoArenas.fbx, split into a scene each): Dev Pikap
    /// (Map_Sumo_01_dohyo, dressed by <see cref="SumoPikapIntoSet"/>), Yörünge İstasyonu (Map_Sumo_04_donut,
    /// <see cref="DressSumoStation"/>) and Kıyamet Stadyumu (Map_Sumo_05_tiers, swapped in from SumoRuin.fbx by
    /// <see cref="DressSumoRuin"/>).</item>
    /// <item>Three are scenes of their own, each from its model: Dev Langırt (Map_Sumo_Pinball), Gökdelen Tepesi
    /// (Map_Sumo_Roof) and Yüzen Pazar (Map_Sumo_06_market).</item>
    /// </list>
    /// The upkeep (PrototypeBuilder.Auto) builds the scenes that are out of date, then gives SumoMode every one of them
    /// in <see cref="SumoMapOrder"/> and puts them into the build (<see cref="RegisterSumoMaps"/>). The set's split
    /// (SplitIntoParts) lists only its own parts, so the list is set again after it.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>Raise when the set's dressing changes (station, pikap, ruin hooks), so the set's scenes are made again.</summary>
        const int SumoSetVersion = 1;
        const string SumoSetStampPrefix = "SumoArenas #";

        /// <summary>
        /// SumoMode's maps, in this order (its onlyMap names one of them). The old 02 hexagon, 03 cross and 06 islands are
        /// not among them: the pinball table, the rooftop and the floating market took their places.
        /// </summary>
        static readonly string[] SumoMapOrder =
        {
            "Map_Sumo_01_dohyo",   // Dev Pikap
            SumoPinballScene,      // Dev Langırt
            SumoRoofScene,         // Gökdelen Tepesi
            "Map_Sumo_04_donut",   // Yörünge İstasyonu
            "Map_Sumo_05_tiers",   // Kıyamet Stadyumu
            SumoMarketScene,       // Yüzen Pazar
        };

        /// <summary>The models the sumo's maps are made from (a change to any of them is upkeep news).</summary>
        static bool IsSumoMapModel(string path) =>
            path.EndsWith(SumoModelPath) || path.EndsWith(SumoPikapModelPath) || path.EndsWith(SumoRuinModelPath)
            || path.EndsWith(SumoPinballModel) || path.EndsWith(SumoRoofModelPath) || path.EndsWith(SumoMarketModelPath);

        // What the set's scenes were made from: its model, the models swapped / dressed into it, and the dressing's version.
        static string SumoSetStamp()
        {
            using var md5 = System.Security.Cryptography.MD5.Create();
            string Hash(string path) => File.Exists(path) ? System.Convert.ToBase64String(md5.ComputeHash(File.ReadAllBytes(path))) : "-";
            return Hash128.Compute(Hash(SumoModelPath) + "|" + Hash(SumoPikapModelPath) + "|" + Hash(SumoRuinModelPath) + "|v" + SumoSetVersion)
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
            BuildSumoPinballIfOutOfDate();
            BuildSumoRoofIfOutOfDate();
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
                BuildSumoPinball();
                BuildSumoRoofScene();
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
        /// SumoMode plays every sumo map built (in <see cref="SumoMapOrder"/>, the retired islands not), and each is in the
        /// build. Does nothing when both hold already, so the upkeep calls it every time.
        /// </summary>
        public static void RegisterSumoMaps()
        {
            var scenes = SumoMapScenesBuilt();
            if (scenes.Length == 0 || !File.Exists(PlaygroundScenePath)) return;

            var paths = scenes.Select(s => $"{MapsFolder}/{s}.unity").ToArray();
            if (!paths.All(p => EditorBuildSettings.scenes.Any(b => b.path == p && b.enabled)))
            {
                var builds = EditorBuildSettings.scenes.ToList();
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
