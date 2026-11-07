using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// The combat race (Blur-style): a <see cref="CombatRaceMode"/> (its own tracks: PrototypeBuilder.CombatMaps), and its show
    /// (<see cref="CombatRaceNet"/>) with the power-up models from Art/Weapons where they exist (ArtSource/Weapons);
    /// without them the show uses simple shapes.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const string WeaponsFolder = Root + "/Art/Weapons";

        /// <summary>Model files for <see cref="CombatRaceNet"/>'s icons, in <see cref="WeaponType"/> order.</summary>
        static readonly string[] WeaponIconModels =
            {
                "Icon_Rocket", "Icon_Homing", "Icon_Gun", "Icon_Mine", "Icon_Oil", "Icon_Shockwave", "Icon_Nitro", "Icon_Shield", "Icon_Emp",
                // The later power-ups (ArtSource/Weapons/NEW_ICONS_BLENDER_PROMPT.md); a missing one is built from shapes.
                "Icon_Teleport", "Icon_Leader", "Icon_Hook", "Icon_Ghost", "Icon_Smoke", "Icon_FakeBox", "Icon_Jump", "Icon_BoostThief", "Icon_Mirror",
            };

        /// <summary>Adds (or rebuilds) the combat race in the Playground, on the same tracks and laps as the race.</summary>
        public static void AddCombatRaceToPlayground()
        {
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            var gameManager = Object.FindFirstObjectByType<GameManager>();
            var race = gameManager ? gameManager.GetComponents<RaceMode>().FirstOrDefault(m => m.GetType() == typeof(RaceMode)) : null;
            if (!race)
            {
                Debug.LogError("[CarParty] The Playground has no GameManager with a race to build the combat race on.");
                return;
            }
            var systems = gameManager.gameObject;
            var raceSo = new SerializedObject(race);
            var tracks = raceSo.FindProperty("tracks").objectReferenceValue;
            int laps = raceSo.FindProperty("laps").intValue;
            float time = raceSo.FindProperty("roundTimeLimit").floatValue;

            foreach (var old in systems.GetComponents<CombatRaceMode>()) Object.DestroyImmediate(old);
            foreach (var old in systems.GetComponents<CombatRaceNet>()) Object.DestroyImmediate(old);

            var net = systems.AddComponent<CombatRaceNet>();
            AssignWeaponModels(net);
            var mode = AddMode<CombatRaceMode>(systems, System.Array.Empty<Transform>(),
                ("tracks", tracks), ("laps", laps), ("roundTimeLimit", time + 30f), ("net", net));

            var so = new SerializedObject(gameManager);
            var modes = so.FindProperty("modes");
            var list = new List<Object>();
            for (int i = 0; i < modes.arraySize; i++)
            {
                var existing = modes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (existing) list.Add(existing);
            }
            list.Add(mode);
            AssignArray(modes, list.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Combat race added ({laps} lap(s), models: {CountWeaponModels()} of {WeaponIconModels.Length + WeaponMountModels.Length + 8}); modes: {list.Count}");
        }

        static GameObject WeaponModel(string name)
        {
            string path = $"{WeaponsFolder}/{name}.fbx";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(path)) return null;
            ConfigurePrefixedImport(path);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>Model files for the kit a car carries (CombatRaceNet's mounts), in <see cref="WeaponType"/> order.</summary>
        static readonly string[] WeaponMountModels =
            { "Mount_Rocket", "Mount_Homing", "Mount_Gun", "Mount_Mine", "Mount_Oil", "Mount_Shockwave", "Mount_Nitro", "Mount_Shield", "Mount_Emp" };

        static int CountWeaponModels() =>
            WeaponIconModels.Concat(WeaponMountModels).Concat(new[] { "Icon_Mystery", "PickupBox", "Rocket", "HomingRocket", "Mine", "OilSlick", "ShieldBubble", "ShockRing" })
                .Count(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponsFolder}/{n}.fbx"));

        /// <summary>
        /// The Playground's combat race lacks a model that is in Art/Weapons now (a new icon, a new mount): its file is not
        /// referenced in the scene.
        /// </summary>
        static bool WeaponModelsOutOfDate(string sceneText) =>
            sceneText.Contains("CombatRaceNet") && WeaponIconModels.Concat(WeaponMountModels)
                .Select(n => AssetDatabase.AssetPathToGUID($"{WeaponsFolder}/{n}.fbx"))
                .Any(guid => !string.IsNullOrEmpty(guid) && !sceneText.Contains(guid));

        /// <summary>Every model in Art/Weapons onto the open Playground's combat race, the mode itself left as it is set up.</summary>
        static void RewireCombatRace()
        {
            var net = Object.FindFirstObjectByType<CombatRaceNet>();
            if (!net) return;
            AssignWeaponModels(net);
            EditorUtility.SetDirty(net);
            Debug.Log($"[CarParty] Combat race models updated ({CountWeaponModels()} of {WeaponIconModels.Length + WeaponMountModels.Length + 8}).");
        }

        static void AssignWeaponModels(CombatRaceNet net)
        {
            var so = new SerializedObject(net);
            so.FindProperty("modelMaterial").objectReferenceValue = PaletteMaterial();
            so.FindProperty("pickupModel").objectReferenceValue = WeaponModel("PickupBox");
            var icons = so.FindProperty("iconModels");
            icons.arraySize = WeaponIconModels.Length;
            for (int i = 0; i < WeaponIconModels.Length; i++)
                icons.GetArrayElementAtIndex(i).objectReferenceValue = WeaponModel(WeaponIconModels[i]);
            so.FindProperty("mysteryIconModel").objectReferenceValue = WeaponModel("Icon_Mystery");
            so.FindProperty("rocketModel").objectReferenceValue = WeaponModel("Rocket");
            so.FindProperty("homingModel").objectReferenceValue = WeaponModel("HomingRocket");
            so.FindProperty("mineModel").objectReferenceValue = WeaponModel("Mine");
            so.FindProperty("oilModel").objectReferenceValue = WeaponModel("OilSlick");
            so.FindProperty("shieldModel").objectReferenceValue = WeaponModel("ShieldBubble");
            so.FindProperty("shockModel").objectReferenceValue = WeaponModel("ShockRing");
            var mounts = so.FindProperty("mountModels");
            mounts.arraySize = WeaponMountModels.Length;
            for (int i = 0; i < WeaponMountModels.Length; i++)
                mounts.GetArrayElementAtIndex(i).objectReferenceValue = WeaponModel(WeaponMountModels[i]);
            // Materials the show copies at runtime: from the project, so a build keeps their shaders.
            so.FindProperty("glowBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/FxGlow.mat");
            so.FindProperty("shapeBase").objectReferenceValue = CreateMaterial("CombatShape", Color.white, 0.35f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
