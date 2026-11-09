using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The Car Party menu: a few whole jobs, each running its steps in the order they need. The steps themselves stay
    /// public for batch mode (-executeMethod CarParty.EditorTools.PrototypeBuilder.&lt;Step&gt;).
    /// Build Windows (DevBuild) and the Engine Sound Lab sit in the same menu.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>
        /// After new art (ArtSource → FBX): rebuilds every modelled place in the Playground from its FBX (arenas, race
        /// tracks and the combat race's power-ups, city, lobby), dresses the props (ball, loot bags, gate pillars, crates, cones, trees) and re-bakes
        /// the car bodies the editor shows.
        /// </summary>
        [MenuItem("Car Party/Update Playground From Models", priority = 0)]
        public static void ApplyNewArt()
        {
            // These open and save the scenes: unsaved changes in the open one are offered for saving first.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            AddArenasToPlayground();
            AddRaceTracksToPlayground();
            AddCombatRaceToPlayground();
            AddCityToPlayground();
            AddLobbyToPlayground();
            AddPartyModesToPlayground();
            ApplyPropModels();
            RebakeCarBodies();
        }

        /// <summary>
        /// After the car models changed: re-fits the models into the library, then writes back what re-fitting drops,
        /// in this order (the tunings from <see cref="TuningFor"/>, the lamp rigs), and re-bakes the bodies.
        /// </summary>
        [MenuItem("Car Party/Cars/Rebuild Cars", priority = 1)]
        public static void RebuildCars()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildCarModelLibrary();
            ApplyCarTunings();
            ApplyCarLampRigs();
            RebakeCarBodies();
        }

        /// <summary>Logs the city, arenas and car models, checks the lamp rigs and renders the car previews.</summary>
        [MenuItem("Car Party/Cars/Check Models", priority = 20)]
        public static void CheckModels()
        {
            ReportCity();
            ReportArenas();
            ReportCarModels();
            ValidateCarLampRigs();
            RenderCarModelPreviews();
        }

        /// <summary>
        /// Everything from nothing: the car prefab, the network root, both scenes and the build settings, then every
        /// modelled place on top. Replaces the scenes, so it asks first (not in batch mode).
        /// </summary>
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
