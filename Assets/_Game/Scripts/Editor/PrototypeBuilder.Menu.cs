using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Car Party menu: whole jobs; steps stay public for batch mode</summary>
    public static partial class PrototypeBuilder
    {
        const string GetReadyToPlayMenu = "Car Party/Get Ready To Play";
        const string GetReadyToPlayPending = "CarParty.GetReadyToPlayPending";

        /// <summary>Compiles, opens the Playground and runs the upkeep; offers saving unsaved scenes</summary>
        [MenuItem(GetReadyToPlayMenu, priority = -10)]
        public static void GetReadyToPlay()
        {
            if (!System.IO.File.Exists(PlaygroundScenePath))
            {
                Debug.LogError("[CarParty] The Playground scene is missing; run Car Party/Rebuild Everything From Scratch first.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetBool(GetReadyToPlayPending, true);
            AssetDatabase.Refresh();
            EditorApplication.update -= FinishGettingReady;
            EditorApplication.update += FinishGettingReady;
        }

        [MenuItem(GetReadyToPlayMenu, true)]
        static bool CanGetReadyToPlay() => !EditorApplication.isPlayingOrWillChangePlaymode && !BuildPipeline.isBuildingPlayer;

        [InitializeOnLoadMethod]
        static void ResumeGettingReady()
        {
            if (SessionState.GetBool(GetReadyToPlayPending, false)) EditorApplication.update += FinishGettingReady;
        }

        static void FinishGettingReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= FinishGettingReady;
            SessionState.EraseBool(GetReadyToPlayPending);
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;

            // open first: the upkeep restores whatever was open
            EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            upkeepFailed = false;
            carsDue = playgroundDue = loosePropsDue = true;
            nextTry = 0;
            RunDueUpkeep();

            EditorApplication.ExecuteMenuItem("Window/General/Game");
            string result = upkeepFailed ? "Upkeep failed, see the Console" : "Ready: press Play";
            EditorWindow.focusedWindow?.ShowNotification(new GUIContent(result));
            if (upkeepFailed) Debug.LogError($"[CarParty] {result}.");
            else Debug.Log($"[CarParty] {result}.");
        }

        /// <summary>After new art: rebuilds modelled places, dresses props, re-bakes car bodies</summary>
        [MenuItem("Car Party/Update Playground From Models", priority = 0)]
        public static void ApplyNewArt()
        {
            // opens and saves scenes: offers saving unsaved changes first
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddArenasToPlayground();
            AddCombatRaceToPlayground();
            AddCityToPlayground();
            AddLobbyToPlayground();
            AddPartyModesToPlayground();
            ApplyPropModels();
            RebakeCarBodies();
        }

        /// <summary>After car model changes: re-fits, writes tunings and lamp rigs, re-bakes bodies</summary>
        [MenuItem("Car Party/Cars/Rebuild Cars", priority = 1)]
        public static void RebuildCars()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildCarModelLibrary();
            ApplyCarTunings();
            ApplyCarLampRigs();
            RebakeCarBodies();
        }

        /// <summary>Logs city, arenas and car models, checks lamp rigs, renders car previews</summary>
        [MenuItem("Car Party/Cars/Check Models", priority = 20)]
        public static void CheckModels()
        {
            ReportCity();
            ReportArenas();
            ReportCarModels();
            ValidateCarLampRigs();
            RenderCarModelPreviews();
        }

        /// <summary>Everything from nothing: car prefab, network root, scenes, build settings, modelled places</summary>
        [MenuItem("Car Party/Rebuild Everything From Scratch", priority = 40)]
        public static void RebuildEverything()
        {
            if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Rebuild everything",
                    "The car prefab, the network setup and both scenes are built again from code. Anything changed by hand in them is lost.",
                    "Rebuild", "Cancel"))
                return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            ApplyNewArt();
        }
    }
}
