using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The project's upkeep, done by the editor itself instead of by hand from the Car Party menu. Whenever the editor
    /// is idle (not playing, compiling or importing, and no scene with unsaved changes - nothing of yours is touched;
    /// it waits until you save):
    /// <list type="bullet">
    /// <item>A car model added, changed or gone in Art/RealCars: the car library is fitted again (facing, wheel anchors,
    /// hull, lamps, tunings) and the car prefab rebaked. A new folder there is a new car.</item>
    /// <item>Party and weapon models added or changed in Art/Resources: imported like the arenas.</item>
    /// <item>A party mode the code has and the Playground lacks (a new mode): added to the Playground with its
    /// settings.</item>
    /// <item>A fixed map in the Playground (after it was rebuilt from scratch, or one newly made a scene of its own:
    /// the room's park, the menu's ground), or sumo's islands / the race tracks still in one scene: split off into
    /// scenes (<see cref="SplitMapsIntoScenes"/>).</item>
    /// <item>The sumo islands' model (Art/Arenas/SumoArenas.fbx) with other starts or another ring than their scenes:
    /// the islands built again and split off (<see cref="RebuildSumoMaps"/>).</item>
    /// <item>The drift course (DriftPortTrack) or its map builder changed since Map_Drift_Port was built: the port built
    /// again around the course (<see cref="DriftPortBuilder"/>).</item>
    /// <item>A map that should have loose things to knock over (cones, crates) and has not, a rebuilt one too: they are
    /// laid out along its walls (<see cref="PlaceLoosePropsIfOutOfDate"/>).</item>
    /// <item>Code changed during Play mode compiles once play stops, not in the middle of it (a reload mid-play
    /// leaves the running game broken).</item>
    /// </list>
    /// Not in batch mode (builds, test runs): there the menu commands run as asked.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        // Imports the upkeep caused itself (a model's import settings set again): not news.
        static readonly HashSet<string> SelfImports = new(StringComparer.OrdinalIgnoreCase);
        // Party and weapon models come in: read by name at runtime, only their import needs setting up.
        static readonly HashSet<string> modelImportsDue = new(StringComparer.OrdinalIgnoreCase);
        // carsDue: look at the cars; carNews: a model really came in or changed (fit again even if the list matches).
        static bool carsDue, carNews, playgroundDue, driftPortDue, loosePropsDue, waitingLogged, upkeepFailed;
        static double nextTry;

        /// <summary>EditorPrefs: Preferences → General → Script Changes While Playing (1: recompile after finished playing).</summary>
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
            // After every compile and at start-up: a new mode in the code, a map to split, a car not in the library.
            playgroundDue = true;
            carsDue = true;
            driftPortDue = true;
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
                    else if (path.EndsWith(LobbyModelPath)) playgroundDue = true; // the room's lobby (PrototypeBuilder.Lobby)
                    else if (path.Contains("/Art/Arenas/Hill")) playgroundDue = true; // Taç Kapma's maps (PrototypeBuilder.HillMaps)
                    else if (path.Contains("/Art/Arenas/Cops")) playgroundDue = true; // Hırsız Polis's maps (PrototypeBuilder.CopsMaps)
                    else if (IsSumoMapModel(path)) playgroundDue = true; // the sumo's maps (PrototypeBuilder.SumoMaps)
                    else if (path.Contains("/Art/Arenas/Park")) playgroundDue = true; // Park Ustası's maps (PrototypeBuilder.ParkMaps)
                    else if (path.Contains("/Art/Arenas/RaceHighland")) playgroundDue = true; // YARIŞ İskoç Yaylaları (PrototypeBuilder.RaceHighland)
                    else if (path.Contains("/Art/Arenas/Combat")) playgroundDue = true; // SAVAŞ YARIŞI's maps (PrototypeBuilder.CombatMaps)
                    else if (path.Contains("/Art/Tracks/")) playgroundDue = true; // YARIŞ's modelled tracks (PrototypeBuilder.RaceTrackScenes)
                }
            }
        }

        static void RunDueUpkeep()
        {
            if (!carsDue && !playgroundDue && !driftPortDue && !loosePropsDue) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating
                || BuildPipeline.isBuildingPlayer || EditorApplication.timeSinceStartup < nextTry) return;
            nextTry = EditorApplication.timeSinceStartup + 1.5;

            // Never under unsaved work: the upkeep opens and saves scenes.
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
            }
            if (playgroundDue)
            {
                playgroundDue = false;
                loosePropsDue = true;
                Try("playground", UpdatePlayground);
                Try("lobby", BuildLobbyGarageIfOutOfDate);
                Try("cops maps", BuildCopsMapsIfOutOfDate); // after the playground's: a rebuilt Playground has the city alone
                Try("hill maps", BuildHillMapsIfOutOfDate);
                Try("sumo maps", UpdateSumoMaps); // after the playground's: its split lists only the sumo set's parts
                Try("football beach", BuildFootballBeachIfOutOfDate);
                Try("football volcano", BuildFootballVolcanoIfOutOfDate);
                Try("football ice fjord", BuildFootballIceIfOutOfDate);
                Try("football pitches", BuildFootballThemesIfOutOfDate); // last: every football map on the mode's list, in order
                Try("park maps", UpdateParkMaps);
                Try("race tracks", BuildRaceTrackScenesIfOutOfDate);
                Try("race highland", BuildRaceHighlandIfOutOfDate);
                Try("combat maps", BuildCombatMapsIfOutOfDate); // after the playground's: a rebuilt Playground's combat race has no list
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
            // Last: after any map above was built again (which takes its loose things with it).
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

        /// <summary>
        /// The cars' upkeep once, from the command line (batch mode, where the automatic upkeep is off):
        /// <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunCarUpkeepOnce</c>. As the editor does by itself
        /// when a model in Art/RealCars changes - the library fitted again, tunings, lamp rigs, the car prefab - and
        /// then the lamp check, whose errors start with [CarParty] in the log.
        /// </summary>
        public static void RunCarUpkeepOnce()
        {
            BuildCarModelLibrary();
            ApplyCarTunings();
            ApplyCarLampRigs();
            RebakeCarPrefab();
            ValidateCarLampRigs();
            Debug.Log("[CarParty] Car upkeep run from the command line.");
        }

        /// <summary>
        /// The Playground's upkeep once, from the command line (batch mode, where the automatic upkeep is off):
        /// <c>-executeMethod CarParty.EditorTools.PrototypeBuilder.RunUpkeepOnce</c>.
        /// </summary>
        public static void RunUpkeepOnce()
        {
            UpdatePlayground();
            BuildCopsMapsIfOutOfDate();
            BuildHillMapsIfOutOfDate();
            UpdateSumoMaps();
            BuildFootballMapsIfOutOfDate();
            UpdateParkMaps();
            BuildRaceTrackScenesIfOutOfDate();
            BuildRaceHighlandIfOutOfDate();
            BuildCombatMapsIfOutOfDate();
            DriftPortBuilder.BuildIfOutOfDate();
            DriftMapBuilder.BuildIfOutOfDate();
            DriftTeaBuilder.BuildIfOutOfDate();
            BuildDriftAirIfOutOfDate();
            Debug.Log("[CarParty] Upkeep run from the command line.");
        }

        /// <summary>Only the Playground's upkeep, from the command line.</summary>
        public static void RunPlaygroundUpkeepOnce() => UpdatePlayground();

        // The Playground: missing party modes in, models named in the scene out, fixed maps split off. Opened only when
        // there is something to do there (read from the scene file first), and the scenes open before put back after.
        static void UpdatePlayground()
        {
            foreach (string path in modelImportsDue.ToArray()) ConfigurePrefixedImport(path);
            modelImportsDue.Clear();
            string text =System.IO.File.Exists(PlaygroundScenePath) ? System.IO.File.ReadAllText(PlaygroundScenePath) : null;
            if (text == null) return;
            bool modesMissing = PartyModeTypes.Any(t => !text.Contains($"m_EditorClassIdentifier: CarParty.Runtime::{t.FullName}\n")
                                                         && !text.Contains($"m_EditorClassIdentifier: CarParty.Runtime::{t.FullName}\r\n"));
            var roots = RootNames(text);
            // A map back in the Playground, or a map of several (islands, tracks) still in one scene.
            bool mapsInside = MapScenes.Any(m => m.roots.Any(roots.Contains)) || SplitMapsDue();
            bool artChanged = PartyArtOutOfDate(text);
            bool weaponsChanged = WeaponModelsOutOfDate(text);
            // The sumo islands' model redrawn (more starts, a bigger ring) since their scenes were made.
            bool sumoChanged = !mapsInside && SumoMapsOutOfDate();
            // The football stadium drawn anew (the second ball, the goal posts) since its scene was made.
            bool footballChanged = !mapsInside && FootballMapOutOfDate();
            if (!modesMissing && !mapsInside && !artChanged && !weaponsChanged && !sumoChanged && !footballChanged) return;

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
                // The stadium built again into the Playground (with the sumo arenas, as the menu does), then split off.
                if (footballChanged) AddArenasToPlayground();
                if (mapsInside || footballChanged) SplitMapsIntoScenes();
                if (sumoChanged) RebuildSumoMaps();
            }
            finally
            {
                // The scenes open before, but for any the split took away (a map now in parts).
                setup = setup.Where(s => System.IO.File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        /// <summary>The names of a scene file's root GameObjects (their transforms have no parent).</summary>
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

        // The Playground still lists the party models, which would load them all with the scene (PartyArt reads them by name).
        static bool PartyArtOutOfDate(string playgroundText) =>
            System.Text.RegularExpressions.Regex.IsMatch(playgroundText, @"CarParty\.Modes\.PartyArt\r?\n  models:");
    }
}
