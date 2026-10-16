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
    /// The party modes whose arenas are built in code (capture the flag, dyno, labyrinth, stunt race, collapsing
    /// floor, number floor): their components and the shared <see cref="PartyModeNet"/> on GameSystems, added to the
    /// GameManager's list. Re-running replaces them.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        static readonly System.Type[] PartyModeTypes =
        {
            typeof(CaptureTheFlagMode), typeof(DynoMode), typeof(LabyrinthMode), typeof(StuntRaceMode),
            typeof(SpleefMode), typeof(NumberFloorMode),
        };

        [MenuItem("Car Party/Add Party Modes", priority = 2)]
        public static void AddPartyModesToPlayground()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            var gameManager = Object.FindFirstObjectByType<GameManager>();
            if (!gameManager)
            {
                Debug.LogError("[CarParty] The Playground scene has no GameManager.");
                return;
            }
            var systems = gameManager.gameObject;
            foreach (var type in PartyModeTypes)
                foreach (var old in systems.GetComponents(type)) Object.DestroyImmediate(old);
            foreach (var old in systems.GetComponents<PartyModeNet>()) Object.DestroyImmediate(old);

            systems.AddComponent<PartyModeNet>();
            foreach (var old in systems.GetComponents<PartyArt>()) Object.DestroyImmediate(old);
            AssignPartyArt(systems.AddComponent<PartyArt>());
            var none = System.Array.Empty<Transform>();
            var added = new GameMode[]
            {
                AddMode<CaptureTheFlagMode>(systems, none, ("roundTimeLimit", 150f)),
                AddMode<DynoMode>(systems, none, ("roundTimeLimit", 75f)),
                AddMode<LabyrinthMode>(systems, none, ("roundTimeLimit", 240f), ("quadrantCells", 15)),
                AddMode<StuntRaceMode>(systems, none, ("roundTimeLimit", 240f)),
                AddMode<SpleefMode>(systems, none, ("roundTimeLimit", 150f)),
                AddMode<NumberFloorMode>(systems, none, ("roundTimeLimit", 300f)),
            };

            var so = new SerializedObject(gameManager);
            var modes = so.FindProperty("modes");
            var list = new List<Object>();
            for (int i = 0; i < modes.arraySize; i++)
            {
                var existing = modes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (existing) list.Add(existing);
            }
            list.AddRange(added);
            AssignArray(modes, list.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();

            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Party modes added; modes: {string.Join(", ", list.Select(m => m.GetType().Name))}");
        }

        const string PartyArtFolder = Root + "/Art/Party";

        /// <summary>
        /// Every FBX in Art/Party (made in Blender, see ArtSource/Party) by its file name as the key - SpleefCell.fbx is
        /// the "SpleefCell" part - imported like the arenas (no materials, colliders or animation) and shown on the city
        /// palette.
        /// </summary>
        static void AssignPartyArt(PartyArt art)
        {
            var entries = new List<(string key, GameObject model)>();
            if (AssetDatabase.IsValidFolder(PartyArtFolder))
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { PartyArtFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                    ConfigurePrefixedImport(path);
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (model) entries.Add((System.IO.Path.GetFileNameWithoutExtension(path), model));
                }
            var so = new SerializedObject(art);
            var list = so.FindProperty("models");
            list.arraySize = entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("key").stringValue = entries[i].key;
                element.FindPropertyRelative("model").objectReferenceValue = entries[i].model;
            }
            so.FindProperty("palette").objectReferenceValue = PaletteMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
            Debug.Log($"[CarParty] Party art: {(entries.Count == 0 ? "no models yet (plain shapes)" : string.Join(", ", entries.Select(e => e.key)))}");
        }

        /// <summary>Batch mode: the party modes and the city's kerb and gap fixes, in one go.</summary>
        public static void ApplyPartyUpdate()
        {
            AddPartyModesToPlayground();
            FixCityInPlayground();
        }
    }
}
