using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    public static partial class PrototypeBuilder
    {
        const string WeaponsFolder = Root + "/Art/Resources/Weapons";

        static readonly string[] WeaponIconModels = CombatRaceNet.IconModels;

        static readonly string[] OtherWeaponModels = { "Icon_Mystery", "PickupBox", "Rocket", "HomingRocket", "Mine", "OilSlick", "ShieldBubble", "ShockRing" };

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

        static readonly string[] WeaponMountModels = CombatRaceNet.MountModels;

        static int CountWeaponModels() =>
            WeaponIconModels.Concat(WeaponMountModels).Concat(OtherWeaponModels)
                .Count(n => AssetDatabase.LoadAssetAtPath<GameObject>($"{WeaponsFolder}/{n}.fbx"));

        // scene still names the combat models, which would load with it (read by name now)
        static bool WeaponModelsOutOfDate(string sceneText) => sceneText.Contains("\n  pickupModel:");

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
            foreach (string model in WeaponIconModels.Concat(WeaponMountModels).Concat(OtherWeaponModels)) WeaponModel(model);
            var so = new SerializedObject(net);
            so.FindProperty("modelMaterial").objectReferenceValue = PaletteMaterial();
            // materials the show copies at runtime, from the project so a build keeps their shaders
            so.FindProperty("glowBase").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/FxGlow.mat");
            so.FindProperty("shapeBase").objectReferenceValue = CreateMaterial("CombatShape", Color.white, 0.35f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
