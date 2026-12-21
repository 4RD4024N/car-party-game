using System.Collections.Generic;
using System.Linq;
using CarParty.Core;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>Party modes whose arenas are built in code: their components and the shared <see cref="PartyModeNet"/> on GameSystems, added to the GameManager's list; re-running replaces them</summary>
    public static partial class PrototypeBuilder
    {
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
            (typeof(DriftMode), new (string, object)[] { ("roundTimeLimit", 150f), ("mapScene", "Map_Drift_Gen_Port") }),
            (typeof(TronMode), new (string, object)[] { ("roundTimeLimit", 150f) }),
            (typeof(ValetMode), new (string, object)[] { ("roundTimeLimit", 240f) }),
            (typeof(CurlingMode), new (string, object)[] { ("roundTimeLimit", 240f) }),
            (typeof(BowlingMode), new (string, object)[] { ("roundTimeLimit", 240f) }),
            (typeof(LavaMode), new (string, object)[] { ("roundTimeLimit", 200f) }),
        };

        static System.Type[] PartyModeTypes => PartyModes.Select(m => m.type).ToArray();

        static GameMode AddPartyMode(GameObject systems, System.Type type, (string name, object value)[] settings)
        {
            var add = typeof(PrototypeBuilder).GetMethod(nameof(AddMode), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .MakeGenericMethod(type);
            return (GameMode)add.Invoke(null, new object[] { systems, System.Array.Empty<Transform>(), settings });
        }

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
            if (!systems.GetComponent<PartyArt>())
            {
                systems.AddComponent<PartyArt>();
                changed = true;
            }
            AssignPartyArt(systems.GetComponent<PartyArt>());
            return changed;
        }

        const string PartyArtFolder = Root + "/Art/Resources/Party";

        static void AssignPartyArt(PartyArt art)
        {
            if (AssetDatabase.IsValidFolder(PartyArtFolder))
                foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { PartyArtFolder }))
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) ConfigurePrefixedImport(path);
                }
            var so = new SerializedObject(art);
            so.FindProperty("palette").objectReferenceValue = TrackPalette();
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Adds the party modes the Playground lacks and keeps the ones there; what the editor's upkeep does by itself</summary>
        public static void AddMissingPartyModes()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            if (!EnsurePartyModesAndArt(scene)) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>Batch mode: the party modes.</summary>
        public static void ApplyPartyUpdate() => AddPartyModesToPlayground();
    }
}
