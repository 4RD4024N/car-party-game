using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Automatic editor upkeep (cars, models, party modes, map splits) while idle; off in batch mode.</summary>
    public static partial class PrototypeBuilder
    {
        // imports the upkeep caused itself
        static readonly HashSet<string> SelfImports = new(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> modelImportsDue = new(StringComparer.OrdinalIgnoreCase);
        // carNews: a model really changed, refit even if the list matches
        static bool carsDue, carNews, playgroundDue, driftPortDue, loosePropsDue, mazeKitDue, waitingLogged, upkeepFailed;
        static double nextTry;

        // EditorPrefs for Script Changes While Playing (1: recompile after play stops)
        const string ScriptChangesWhilePlaying = "ScriptCompilationDuringPlay";

        [InitializeOnLoadMethod]
        static void StartUpkeep()
        {
            if (Application.isBatchMode) return;
            if (EditorPrefs.GetInt(ScriptChangesWhilePlaying, 0) != 1)
            {
                EditorPrefs.SetInt(ScriptChangesWhilePlaying, 1);
                Debug.Log("[CarParty] Code changed while playing now compiles when play stops (Preferences → General).");
            }
            playgroundDue = true;
            carsDue = true;
            driftPortDue = true;
            mazeKitDue = true;
            EditorApplication.update -= RunDueUpkeep;
            EditorApplication.update += RunDueUpkeep;
        }

        class UpkeepImports : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (string raw in imported.Concat(deleted).Concat(moved).Concat(movedFrom))
                {
                    string path = raw.Replace('\\', '/');
                    // the labyrinth kits: pieces and their textures
                    if (path.Contains("/Art/Resources/MazeKit/") || path.Contains("/Art/Maze/"))
                    {
                        if (path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) mazeKitDue = true;
                        continue;
                    }
                    if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                    if (path.Contains("/Art/RealCars/"))
                    {
                        if (!SelfImports.Remove(path)) carsDue = carNews = true;
                    }
                    else if (path.Contains("/Art/Resources/Party/") || path.Contains("/Art/Resources/Weapons/"))
                    {
                        modelImportsDue.Add(path);
                        playgroundDue = true;
                    }
                    else if (path.EndsWith(SumoModelPath)) playgroundDue = true;
                    else if (path.EndsWith(LobbyModelPath)) playgroundDue = true;
                    else if (path.Contains("/Art/Arenas/Hill")) playgroundDue = true;
                    else if (path.Contains("/Art/Arenas/Cops")) playgroundDue = true;
                    else if (IsSumoMapModel(path)) playgroundDue = true;
                    else if (path.Contains("/Art/Arenas/Park")) playgroundDue = true;
                    else if (path.Contains("/Art/Arenas/Football_")) playgroundDue = true;
                    else if (path.Contains("/Art/Arenas/Combat")) playgroundDue = true;
                    else if (path.EndsWith(PaintFactoryModelPath)) playgroundDue = true;
                    else if (path.EndsWith(PaintIceLakeModelPath)) playgroundDue = true;
                    else if (IsPaintArenaModel(path)) playgroundDue = true;
                }
            }
        }

        static void RunDueUpkeep()
        {
            if (!mazeKitDue && MazeKitReportsChanged()) mazeKitDue = true;
            if (!carsDue && !playgroundDue && !driftPortDue && !loosePropsDue && !mazeKitDue) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating
                || BuildPipeline.isBuildingPlayer || EditorApplication.timeSinceStartup < nextTry) return;
            nextTry = EditorApplication.timeSinceStartup + 1.5;

            // the upkeep opens and saves scenes, never run it over unsaved work
            if (Enumerable.Range(0, EditorSceneManager.sceneCount).Any(i => EditorSceneManager.GetSceneAt(i).isDirty))
            {
                if (!waitingLogged) Debug.Log("[CarParty] Project upkeep waits for the open scenes to be saved.");
                waitingLogged = true;
                return;
            }
            waitingLogged = false;

            if (carsDue)
            {
                carsDue = false;
                Try("cars", () =>
                {
                    bool news = carNews;
                    carNews = false;
                    if (!news && !CarLibraryOutOfDate()) return;
                    BuildCarModelLibrary();
                    ApplyCarTunings();
                    ApplyCarLampRigs();
                    RebakeCarPrefab();
                    Debug.Log("[CarParty] Car library updated from Art/RealCars.");
                });
                Try("car lods", BuildCarLodsIfOutOfDate);
            }
            if (playgroundDue)
            {
                playgroundDue = false;
                loosePropsDue = true;
                Try("playground", UpdatePlayground);
                Try("lobby", BuildLobbyGarageIfOutOfDate);
                Try("cops maps", BuildCopsMapsIfOutOfDate); // after the playground's
                Try("hill maps", BuildHillMapsIfOutOfDate);
                Try("sumo maps", UpdateSumoMaps); // after the playground's
                Try("football maps", BuildFootballMapsIfOutOfDate);
                Try("park maps", UpdateParkMaps);
                Try("combat maps", BuildCombatMapsIfOutOfDate); // after the playground's
                Try("paint factory", UpdatePaintFactory); // after the playground's
                Try("paint ice lake", UpdatePaintIceLake); // after the factory's
                Try("paint arenas", UpdatePaintArenas); // the later arenas, in arena order
                Try("ctf golf", UpdateCtfGolf); // capture the flag's modelled field
                Try("ctf forest", UpdateCtfForest); // capture the flag's modelled field
                Try("ctf mars", UpdateCtfMars); // capture the flag's modelled field
                Try("ctf pirate", UpdateCtfPirate); // capture the flag's modelled field
                Try("bomb maps", RegisterBombFisekhane); // after the playground's
            }
            if (driftPortDue)
            {
                driftPortDue = false;
                loosePropsDue = true;
                Try("drift port", DriftPortBuilder.BuildIfOutOfDate);
                Try("drift maps", DriftMapBuilder.BuildIfOutOfDate);
                Try("drift tea", DriftTeaBuilder.BuildIfOutOfDate);
                Try("drift airfield", BuildDriftAirIfOutOfDate);
            }
            if (mazeKitDue)
            {
                mazeKitDue = false;
                Try("maze kits", BuildMazeKitsIfOutOfDate);
            }
            // after maps are rebuilt, which drops their loose props
            if (loosePropsDue)
            {
                loosePropsDue = false;
                Try("loose props", PlaceLoosePropsIfOutOfDate);
            }
        }

        static void Try(string what, Action work)
        {
            try { work(); }
            catch (Exception e)
            {
                upkeepFailed = true;
                Debug.LogError($"[CarParty] Project upkeep ({what}) failed; the Car Party menu still does it by hand.");
                Debug.LogException(e);
            }
        }

        /// <summary>Car upkeep once from the command line: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunCarUpkeepOnce</c>.</summary>
        public static void RunCarUpkeepOnce()
        {
            BuildCarModelLibrary();
            ApplyCarTunings();
            ApplyCarLampRigs();
            RebakeCarPrefab();
            ValidateCarLampRigs();
            BuildCarLodsIfOutOfDate();
            Debug.Log("[CarParty] Car upkeep run from the command line.");
        }

        /// <summary>Playground upkeep once from the command line: <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunUpkeepOnce</c>.</summary>
        public static void RunUpkeepOnce()
        {
            UpdatePlayground();
            BuildCopsMapsIfOutOfDate();
            BuildHillMapsIfOutOfDate();
            UpdateSumoMaps();
            BuildFootballMapsIfOutOfDate();
            UpdateParkMaps();
            BuildCombatMapsIfOutOfDate();
            UpdatePaintFactory();
            UpdatePaintIceLake();
            UpdatePaintArenas();
            RegisterBombFisekhane();
            DriftPortBuilder.BuildIfOutOfDate();
            DriftMapBuilder.BuildIfOutOfDate();
            DriftTeaBuilder.BuildIfOutOfDate();
            BuildDriftAirIfOutOfDate();
            BuildMazeKitsIfOutOfDate();
            Debug.Log("[CarParty] Upkeep run from the command line.");
        }

        public static void RunPlaygroundUpkeepOnce() => UpdatePlayground();

        // opens the Playground only if its scene file shows work to do, then restores the open scenes
        static void UpdatePlayground()
        {
            foreach (string path in modelImportsDue.ToArray()) ConfigurePrefixedImport(path);
            modelImportsDue.Clear();
            string text =System.IO.File.Exists(PlaygroundScenePath) ? System.IO.File.ReadAllText(PlaygroundScenePath) : null;
            if (text == null) return;
            bool modesMissing = PartyModeTypes.Any(t => !text.Contains($"m_EditorClassIdentifier: CarParty.Runtime::{t.FullName}\n")
                                                         && !text.Contains($"m_EditorClassIdentifier: CarParty.Runtime::{t.FullName}\r\n"));
            var roots = RootNames(text);
            bool mapsInside = MapScenes.Any(m => m.roots.Any(roots.Contains)) || SplitMapsDue();
            bool artChanged = PartyArtOutOfDate(text);
            bool weaponsChanged = WeaponModelsOutOfDate(text);
            bool sumoChanged = !mapsInside && SumoMapsOutOfDate();
            if (!modesMissing && !mapsInside && !artChanged && !weaponsChanged && !sumoChanged) return;

            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (modesMissing || artChanged || weaponsChanged)
                {
                    var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
                    if (modesMissing || artChanged) EnsurePartyModesAndArt(scene);
                    if (weaponsChanged) RewireCombatRace();
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                if (mapsInside) SplitMapsIntoScenes();
                if (sumoChanged) RebuildSumoMaps();
            }
            finally
            {
                // drop scenes the split removed
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        static HashSet<string> RootNames(string sceneText)
        {
            var names = new Dictionary<string, string>();
            var roots = new HashSet<string>();
            var docs = sceneText.Replace("\r\n", "\n").Split(new[] { "\n--- !u!" }, StringSplitOptions.None);
            foreach (string doc in docs)
            {
                if (!doc.StartsWith("1 &")) continue;
                var name = System.Text.RegularExpressions.Regex.Match(doc, @"\n  m_Name: (.*)");
                if (name.Success) names[doc.Substring(3).Split(' ', '\n')[0]] = name.Groups[1].Value;
            }
            foreach (string doc in docs)
            {
                if (!(doc.StartsWith("4 &") || doc.StartsWith("224 &")) || !doc.Contains("m_Father: {fileID: 0}")) continue;
                var go = System.Text.RegularExpressions.Regex.Match(doc, @"m_GameObject: \{fileID: (\d+)\}");
                if (go.Success && names.TryGetValue(go.Groups[1].Value, out string n)) roots.Add(n);
            }
            return roots;
        }

        // the Playground still lists party models, loading them all with the scene (PartyArt reads them by name)
        static bool PartyArtOutOfDate(string playgroundText) =>
            System.Text.RegularExpressions.Regex.IsMatch(playgroundText, @"CarParty\.Modes\.PartyArt\r?\n  models:");
    }
}
