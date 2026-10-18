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
    /// floor, number floor, the night hunt, the traffic hunt, parking, derby, the king's car, the minefield race, the
    /// paint war, the red light, the drift king, Tron): their components and the shared <see cref="PartyModeNet"/> on
    /// GameSystems, added to the GameManager's list. Re-running replaces them.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        /// <summary>The party modes and their settings on GameSystems (the menu adds them all; the automatic upkeep adds missing ones).</summary>
        static readonly (System.Type type, (string name, object value)[] settings)[] PartyModes =
        {
            (typeof(CaptureTheFlagMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(DynoMode), new (string, object)[] { ("roundTimeLimit", 75f) }),
            (typeof(LabyrinthMode), new (string, object)[] { ("roundTimeLimit", 240f), ("quadrantCells", 15) }),
            (typeof(StuntRaceMode), new (string, object)[] { ("roundTimeLimit", 240f) }),
            (typeof(SpleefMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(NumberFloorMode), new (string, object)[] { ("roundTimeLimit", 300f) }),
            (typeof(NightHuntMode), new (string, object)[] { ("roundTimeLimit", 180f) }),
            (typeof(TrafficHuntMode), new (string, object)[] { ("roundTimeLimit", 240f) }),
            (typeof(ParkingMode), new (string, object)[] { ("roundTimeLimit", 180f) }),
            (typeof(DerbyMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(KingCarMode), new (string, object)[] { ("roundTimeLimit", 180f) }),
            (typeof(MineRaceMode), new (string, object)[] { ("roundTimeLimit", 180f) }),
            (typeof(PaintMode), new (string, object)[] { ("roundTimeLimit", 120f) }),
            (typeof(RedLightMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(DriftMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(TronMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
        };

        static System.Type[] PartyModeTypes => PartyModes.Select(m => m.type).ToArray();

        static GameMode AddPartyMode(GameObject systems, System.Type type, (string name, object value)[] settings)
        {
            var add = typeof(PrototypeBuilder).GetMethod(nameof(AddMode), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .MakeGenericMethod(type);
            return (GameMode)add.Invoke(null, new object[] { systems, System.Array.Empty<Transform>(), settings });
        }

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
            var added = PartyModes.Select(m => AddPartyMode(systems, m.type, m.settings)).ToArray();
            var list = AppendModes(gameManager, added);

            SaveWithNetworkIds(scene, PlaygroundScenePath);
            Debug.Log($"[CarParty] Party modes added; modes: {string.Join(", ", list.Select(m => m.GetType().Name))}");
        }

        /// <summary>The GameManager's modes with <paramref name="added"/> after them (the ones gone dropped).</summary>
        static List<Object> AppendModes(GameManager gameManager, IEnumerable<GameMode> added)
        {
            var so = new SerializedObject(gameManager);
            var modes = so.FindProperty("modes");
            var list = new List<Object>();
            for (int i = 0; i < modes.arraySize; i++)
            {
                var existing = modes.GetArrayElementAtIndex(i).objectReferenceValue;
                if (existing) list.Add(existing);
            }
            list.AddRange(added.Where(m => m && !list.Contains(m)));
            AssignArray(modes, list.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
            return list;
        }

        /// <summary>
        /// The Playground (open now) has every party mode and the newest party art: the modes it lacks are added with
        /// their settings (the ones there keep theirs), the models in Art/Party are wired in. True when anything changed.
        /// </summary>
        static bool EnsurePartyModesAndArt(UnityEngine.SceneManagement.Scene scene)
        {
            var gameManager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<GameManager>(true)).FirstOrDefault();
            if (!gameManager) return false;
            var systems = gameManager.gameObject;
            bool changed = false;
            if (!systems.GetComponent<PartyModeNet>())
            {
                systems.AddComponent<PartyModeNet>();
                changed = true;
            }
            var missing = PartyModes.Where(m => !systems.GetComponent(m.type)).ToList();
            if (missing.Count > 0)
            {
                AppendModes(gameManager, missing.Select(m => AddPartyMode(systems, m.type, m.settings)).ToList());
                Debug.Log($"[CarParty] Added to the Playground: {string.Join(", ", missing.Select(m => m.type.Name))}");
                changed = true;
            }
            var art = systems.GetComponent<PartyArt>() ? systems.GetComponent<PartyArt>() : systems.AddComponent<PartyArt>();
            var before = new SerializedObject(art).FindProperty("models").arraySize;
            AssignPartyArt(art);
            changed |= new SerializedObject(art).FindProperty("models").arraySize != before;
            return changed;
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

        /// <summary>
        /// Batch mode (and the menu): the party modes the Playground lacks added with their settings, the ones there kept
        /// as they are - what the editor's upkeep does by itself when it is open.
        /// </summary>
        [MenuItem("Car Party/Add Missing Party Modes", priority = 3)]
        public static void AddMissingPartyModes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            if (!EnsurePartyModesAndArt(scene)) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Batch mode: the party modes and the city's kerb and gap fixes, in one go.</summary>
        public static void ApplyPartyUpdate()
        {
            AddPartyModesToPlayground();
            FixCityInPlayground();
        }
    }
}
