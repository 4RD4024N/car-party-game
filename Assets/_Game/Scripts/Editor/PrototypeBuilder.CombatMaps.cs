using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Modes;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// SAVAŞ YARIŞI's own four tracks (docs/MapPlan.md 3.5). Each builder makes its scene; this puts them on the mode's
    /// list, in order and alone, so the race's tracks are no longer played. It runs after the builders, and after whatever
    /// else may have touched the list: a Playground rebuilt from scratch comes through here with the mode's list empty.
    /// To try one map out, set onlyTrack on the Playground's CombatRaceMode to its scene's name.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        static readonly string[] CombatMapScenes =
        {
            CombatPoligonSceneName, CombatTravertineSceneName, CombatDinoSceneName, CombatFutureSceneName,
        };

        /// <summary>The upkeep (PrototypeBuilder.Auto): each map built when out of date, then the mode's list made right.</summary>
        public static void BuildCombatMapsIfOutOfDate()
        {
            // One map failing does not stop the others.
            Try("combat poligon", BuildCombatPoligonIfOutOfDate);
            Try("combat travertine", BuildCombatTravertineIfOutOfDate);
            Try("combat dino", BuildCombatDinoIfOutOfDate);
            Try("combat future", BuildCombatFutureIfOutOfDate);
            Try("combat map list", UpdateCombatMapList);
        }

        // Only scenes that exist go on the list: a map whose build failed must not be picked and then fail to load.
        static void UpdateCombatMapList()
        {
            if (!File.Exists(PlaygroundScenePath)) return;
            var built = CombatMapScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();
            if (built.Length == 0) return;
            if (built.Length < CombatMapScenes.Length)
                Debug.LogWarning($"[CarParty] Combat race: only {built.Length} of its {CombatMapScenes.Length} maps are built: {string.Join(", ", built)}");

            // Read from the scene file first: the Playground is opened only when the list is really different.
            var found = Regex.Match(File.ReadAllText(PlaygroundScenePath),
                @"Modes\.CombatRaceMode\r?\n(?:.*\n)*?  mapScene:(.*)\n  mapScenes:.*\n((?:  - .*\n)*)");
            if (!found.Success) return;
            string single = found.Groups[1].Value.Trim();
            var listed = found.Groups[2].Value.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)
                .Select(l => l.Substring(1).Trim()).ToArray();
            if (single.Length == 0 && listed.SequenceEqual(built)) return;

            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                SetMapScenes(playground, typeof(CombatRaceMode), built);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
                Debug.Log($"[CarParty] Combat race maps: {string.Join(", ", built)}");
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }
    }
}
