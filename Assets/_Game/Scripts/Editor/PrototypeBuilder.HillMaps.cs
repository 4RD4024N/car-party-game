using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// King of the Hill's own maps, each its own scene (no longer the sumo islands):
    /// <list type="bullet">
    /// <item><b>Map_Hill_01</b> Sirk Çadırı (PrototypeBuilder.HillCircus)</item>
    /// <item><b>Map_Hill_02</b> Dev Doğum Günü Pastası (PrototypeBuilder.HillCake)</item>
    /// <item><b>Map_Hill_03</b> Dev Satranç Parkı (PrototypeBuilder.HillChess)</item>
    /// <item><b>Map_Hill_04</b> Deniz Feneri Kayası (PrototypeBuilder.HillLighthouse)</item>
    /// </list>
    /// The upkeep builds each scene again when its model changed, puts every one that exists in the build list, and
    /// sets the mode's map list in the Playground to exactly them (the sumo islands out of it).
    /// </summary>
    public static partial class PrototypeBuilder
    {
        static readonly string[] HillMapScenes = { "Map_Hill_01", "Map_Hill_02", "Map_Hill_03", "Map_Hill_04" };

        const string KingOfTheHillIdentifier = "m_EditorClassIdentifier: CarParty.Runtime::CarParty.Modes.KingOfTheHillMode";

        static string[] ExistingHillMapScenes => HillMapScenes.Where(s => File.Exists($"{MapsFolder}/{s}.unity")).ToArray();

        /// <summary>The upkeep: each hill map built again if out of date, then the build list and the mode told of them.</summary>
        public static void BuildHillMapsIfOutOfDate()
        {
            Step("Sirk Çadırı", BuildHillCircusMapIfOutOfDate);
            Step("Doğum Günü Pastası", BuildHillCakeMapIfOutOfDate);
            Step("Satranç Parkı", BuildHillChessIfOutOfDate);
            Step("Deniz Feneri Kayası", BuildHillLighthouseIfOutOfDate);
            if (!HillMapsRegistered()) RegisterHillMaps();

            // One map failing to build leaves the others (and the registration) going.
            static void Step(string what, Action work)
            {
                try { work(); }
                catch (Exception e)
                {
                    Debug.LogError($"[CarParty] Taç Kapma map ({what}) failed to build; its menu item still does it by hand.");
                    Debug.LogException(e);
                }
            }
        }

        [MenuItem("Car Party/Maps/Taç Kapma/Rebuild All Maps")]
        public static void BuildHillMaps()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildHillCircusMap();
            BuildHillCakeMap();
            BuildHillChess();
            BuildHillLighthouseMap();
            RegisterHillMaps();
        }

        /// <summary>The scenes' list in the Playground's KingOfTheHillMode (read from the scene file; null: not found).</summary>
        static List<string> HillModeSceneList()
        {
            if (!File.Exists(PlaygroundScenePath)) return null;
            var lines = File.ReadAllLines(PlaygroundScenePath);
            int at = Array.FindIndex(lines, l => l.TrimEnd() == "  " + KingOfTheHillIdentifier);
            if (at < 0) return null;
            var list = new List<string>();
            for (int i = at + 1; i < lines.Length && !lines[i].StartsWith("---"); i++)
            {
                if (lines[i].TrimEnd() != "  mapScenes:" && !lines[i].StartsWith("  mapScenes: []")) continue;
                for (int j = i + 1; j < lines.Length && lines[j].StartsWith("  - "); j++) list.Add(lines[j].Substring(4).Trim());
                break;
            }
            return list;
        }

        static bool HillMapsRegistered()
        {
            var existing = ExistingHillMapScenes;
            if (existing.Length == 0) return true; // nothing built yet: the mode keeps what it has
            var builds = EditorBuildSettings.scenes;
            if (existing.Any(s => !builds.Any(b => b.path == $"{MapsFolder}/{s}.unity" && b.enabled))) return false;
            var list = HillModeSceneList();
            return list == null || list.SequenceEqual(existing);
        }

        /// <summary>Every hill map built so far in the build list, and the mode's map list exactly them.</summary>
        public static void RegisterHillMaps()
        {
            var existing = ExistingHillMapScenes;
            if (existing.Length == 0) return;
            var builds = EditorBuildSettings.scenes.ToList();
            foreach (string scene in existing)
            {
                string path = $"{MapsFolder}/{scene}.unity";
                var entry = builds.FirstOrDefault(b => b.path == path);
                if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
                else entry.enabled = true;
            }
            EditorBuildSettings.scenes = builds.ToArray();

            var list = HillModeSceneList();
            if (list == null || list.SequenceEqual(existing)) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                SetMapScenes(playground, typeof(KingOfTheHillMode), existing);
                EditorSceneManager.MarkSceneDirty(playground);
                EditorSceneManager.SaveScene(playground);
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
            Debug.Log($"[CarParty] Taç Kapma plays on {string.Join(", ", existing)}.");
        }

        // A model whose one ARENA_ node must stay a node (a lone FBX root would be folded into the model's own).
        static void PreserveHillHierarchy(string path)
        {
            if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.preserveHierarchy)
            {
                importer.preserveHierarchy = true;
                importer.SaveAndReimport();
            }
        }
    }
}
