using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Modes;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>SAVAŞ YARIŞI's four track maps and the generated ones (Map_Combat_Gen_*), put alone and in order on the mode's list after the builders run</summary>
    // a rebuilt Playground arrives here with an empty list
    // to try one map, set onlyTrack on the Playground's CombatRaceMode to its scene name
    public static partial class PrototypeBuilder
    {
        static readonly string[] CombatMapScenes =
        {
            CombatPoligonSceneName, CombatTravertineSceneName, CombatDinoSceneName, CombatFutureSceneName,
        };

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
            var modelled = CombatMapScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();
            if (modelled.Length < CombatMapScenes.Length)
                Debug.LogWarning($"[CarParty] Combat race: only {modelled.Length} of its {CombatMapScenes.Length} maps are built: {string.Join(", ", modelled)}");
            // the combat generator's maps (CombatGen) stay on the list after the modelled ones
            var generated = Directory.Exists(MapsFolder)
                ? Directory.GetFiles(MapsFolder, "Map_Combat_Gen_*.unity").Select(Path.GetFileNameWithoutExtension).OrderBy(s => s).ToArray()
                : new string[0];
            var built = modelled.Concat(generated).ToArray();
            if (built.Length == 0) return;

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
