using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Sumo's "Yüzen Pazar" (Map_Sumo_06_market): Thai floating market from SumoMarket.fbx (SumoMarket.py), same layout as the islands it replaces.
    /// Decks heave on the swell (<see cref="SumoMarketHeave"/>), bridges ride both ends (<see cref="SumoMarketBridge"/>), a long-tail boat laps the lagoon
    /// and knocks cars hanging over an edge (<see cref="SumoMarketBoat"/>), a car going over the side splashes (<see cref="SumoMarketSplash"/>).
    /// The model comes flat (the FBX exporter mangles deeper hierarchies); moving parts are put under their pivots again by name.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoMarketVersion = 1;
        const string SumoMarketScene = "Map_Sumo_06_market";
        const string SumoMarketReplaces = "Map_Sumo_06_islands";
        const string SumoMarketStampPrefix = "SumoMarket #";
        // where the islands stood (arena top plus ARENA_06's offset in SumoArenas.fbx), clear of everything in the Playground
        static readonly Vector3 SumoMarketOrigin = new(-750f, 8f, 115f);
        const float SumoMarketWaterDepth = 0.8f;  // SumoMarket.py WATER_Z
        const float SumoMarketHeaveAmplitude = 0.2f;
        const float SumoMarketHeavePeriod = 6.5f;
        const float SumoMarketBridgeRest = 10.8f;  // barge centre to bridge rest
        static readonly string[] SumoMarketBarges = { "E", "N", "W", "S" };

        static string SumoMarketModelPath => $"{Root}/Art/Arenas/SumoMarket.fbx";
        static string SumoMarketScenePath => $"{MapsFolder}/{SumoMarketScene}.unity";

        static string SumoMarketStamp()
        {
            var bytes = File.Exists(SumoMarketModelPath) ? File.ReadAllBytes(SumoMarketModelPath) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + SumoMarketVersion).ToString().Substring(0, 10);
        }

        /// <summary>Model present, scene missing or built from another version of it</summary>
        public static bool SumoMarketOutOfDate() =>
            File.Exists(SumoMarketModelPath)
            && (!File.Exists(SumoMarketScenePath) || !File.ReadAllText(SumoMarketScenePath).Contains("m_Name: " + SumoMarketStampPrefix + SumoMarketStamp()));

        public static void BuildSumoMarketIfOutOfDate()
        {
            bool due = SumoMarketOutOfDate();
            if (!due && SumoMarketRegistered()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if (due) BuildSumoMarketScene();
                RegisterSumoMarket();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Floating Market (Yüzen Pazar)")]
        public static void BuildSumoMarket()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSumoMarketScene();
            RegisterSumoMarket();
        }

        static void BuildSumoMarketScene()
        {
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoMarketModelPath, "SumoMarket", SumoMarketOrigin);
            // a lone ARENA_ node is folded into the model root on import
            var arena = FindPrefixed(root.transform, "ARENA_") ?? root.transform;
            if (!arena)
            {
                Debug.LogError($"[CarParty] {SumoMarketModelPath} has no ARENA_ root; the floating market was not built.");
                return;
            }
            new GameObject(SumoMarketStampPrefix + SumoMarketStamp());

            // moving parts back under their pivots (static batching would freeze them)
            ParentSumoMarketParts(arena);
            foreach (var pivot in arena.Cast<Transform>().Where(t => t.name.StartsWith("MK_BARGE_") || t.name.StartsWith("MK_BRIDGE_") || t.name == "MK_BOAT"))
                foreach (var t in pivot.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)0);

            var heaves = new Dictionary<string, SumoMarketHeave>();
            for (int i = 0; i < SumoMarketBarges.Length; i++)
            {
                var pivot = arena.Find("MK_BARGE_" + SumoMarketBarges[i]);
                if (!pivot) continue;
                var heave = pivot.gameObject.AddComponent<SumoMarketHeave>();
                heave.Configure(SumoMarketHeaveAmplitude, SumoMarketHeavePeriod, i * 0.25f);
                heaves[SumoMarketBarges[i]] = heave;
            }
            foreach (var pivot in arena.Cast<Transform>().Where(t => t.name.StartsWith("MK_BRIDGE_")).ToList())
            {
                var ends = pivot.name.Substring("MK_BRIDGE_".Length).Split('_');
                if (ends.Length != 2 || !heaves.TryGetValue(ends[0], out var a) || !heaves.TryGetValue(ends[1], out var b)) continue;
                Vector3 along = b.transform.position - a.transform.position;
                along.y = 0f;
                pivot.gameObject.AddComponent<SumoMarketBridge>().Configure(a, b, along, along.magnitude - 2f * SumoMarketBridgeRest);
            }

            var center = arena.Find("MK_ARENA_CENTER");
            var boat = arena.Find("MK_BOAT");
            if (boat && center)
            {
                var body = boat.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                var bow = boat.Find("MK_BOAT_BOW");
                var prop = boat.Find("MK_PROP");
                var axis = prop ? prop.Find("MK_PROP_AXIS") : null;
                Vector3 fromMiddle = boat.position - center.position;
                fromMiddle.y = 0f;
                Vector3 heading = bow ? bow.position - boat.position : boat.forward;
                float way = Vector3.Dot(heading, Vector3.Cross(Vector3.up, fromMiddle)) >= 0f ? 1f : -1f;
                boat.gameObject.AddComponent<SumoMarketBoat>().Configure(center.position, way, prop,
                    prop && axis ? prop.InverseTransformDirection(axis.position - prop.position) : Vector3.forward);
            }

            var random = new System.Random(606);
            foreach (var t in arena.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("MK_PARASOL_"))
                    t.gameObject.AddComponent<DriftSpin>().Configure(Vector3.up, (random.Next(2) == 0 ? -1f : 1f) * (6f + (float)random.NextDouble() * 4f),
                        (float)random.NextDouble() * 60f);
                else if (t.name.StartsWith("DECO_SumoMarketVendor_"))
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, (StaticEditorFlags)0);
                    t.gameObject.AddComponent<PortSway>().Configure(0.05f, 2.5f, 1.2f, 3.4f + (float)random.NextDouble() * 1.2f, (float)random.NextDouble() * 4f);
                }
                else if (t.name.StartsWith("MK_LANTERN_"))
                    t.gameObject.AddComponent<PortSway>().Configure(0f, 5f + (float)random.NextDouble() * 4f, 3f + (float)random.NextDouble() * 3f,
                        2.3f + (float)random.NextDouble() * 1.2f, (float)random.NextDouble() * 4f);
            }

            var water = FindPrefixed(arena, "WATER_");
            if (water && water.TryGetComponent(out Renderer waterRenderer))
            {
                waterRenderer.sharedMaterial = SumoMarketWaterMaterial();
                waterRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // one arena, starts on the barges (they heave with them)
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = center ? center : arena;
            AssignArray(element.FindPropertyRelative("spawns"), starts);
            element.FindPropertyRelative("hill").objectReferenceValue = null;
            element.FindPropertyRelative("hillRadius").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // bright humid morning: low warm sun in the east, pale jade-blue haze
            root.AddComponent<DriftAtmosphere>().Within(450f).ClearToSky().Configure(new Vector3(30f, -58f, 0f), new Color(1f, 0.92f, 0.78f), 1.6f,
                new Color(0.83f, 0.9f, 0.88f), 0.0026f, new Color(0.62f, 0.8f, 0.95f),
                new Color(0.56f, 0.74f, 0.98f), new Color(1f, 0.9f, 0.76f), new Color(0.3f, 0.5f, 0.45f), 1.05f);
            Vector3 middle = center ? center.position : arena.position;
            root.AddComponent<SumoMarketSplash>().Configure(middle.y - SumoMarketWaterDepth, middle, 140f);

            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);
            SaveWithNetworkIds(scene, SumoMarketScenePath);
            Debug.Log($"[CarParty] {SumoMarketScene} built from {SumoMarketModelPath}: {heaves.Count} barges, {starts.Length} starts.");
        }

        // pivot each part of the flat model goes under (null: stays under the ARENA_ root)
        static readonly (Regex pattern, string parent)[] SumoMarketParents =
        {
            (new Regex(@"^MK_PARASOL_([ENWS])_\d+$"), "MK_BARGE_$1"),
            (new Regex(@"^MK_LANTERN_P_([ENWS])_(\d+)_\d+$"), "MK_PARASOL_$1_$2"),
            (new Regex(@"^MK_LANTERN_B_([ENWS]_[ENWS])_.+$"), "MK_BRIDGE_$1"),
            (new Regex(@"^MK_PROP_AXIS$"), "MK_PROP"),
            (new Regex(@"^MK_(PROP|BOAT_BOW)$"), "MK_BOAT"),
            (new Regex(@"^(ROAD|SOLID|DECO)_SumoMarketBarge_([ENWS])_.+$"), "MK_BARGE_$2"),
            (new Regex(@"^SOLID_SumoMarketParasol_([ENWS])_\d+_stand$"), "MK_BARGE_$1"),
            (new Regex(@"^DECO_SumoMarketParasol_([ENWS])_(\d+)$"), "MK_PARASOL_$1_$2"),
            (new Regex(@"^DECO_SumoMarketLantern_([PB])_(.+)$"), "MK_LANTERN_$1_$2"),
            (new Regex(@"^(ROAD|SOLID|DECO)_SumoMarketBridge_([ENWS]_[ENWS])(_.+)?$"), "MK_BRIDGE_$2"),
            (new Regex(@"^DECO_SumoMarketBoat_prop$"), "MK_PROP"),
            (new Regex(@"^(SOLID|DECO)_SumoMarketBoat_.+$"), "MK_BOAT"),
        };

        static void ParentSumoMarketParts(Transform arena)
        {
            var parts = arena.Cast<Transform>().ToList();
            var byName = parts.GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var barges = SumoMarketBarges.Select(k => byName.GetValueOrDefault("MK_BARGE_" + k)).Where(t => t).ToList();
            var moves = new List<(Transform part, Transform parent)>();
            foreach (var part in parts)
            {
                Transform parent = null;
                if (part.name.StartsWith("MK_SPAWN_"))
                    parent = barges.OrderBy(b => Vector3.ProjectOnPlane(b.position - part.position, Vector3.up).sqrMagnitude).FirstOrDefault();
                else
                    foreach (var (pattern, target) in SumoMarketParents)
                    {
                        var match = pattern.Match(part.name);
                        if (!match.Success) continue;
                        byName.TryGetValue(match.Result(target), out parent);
                        if (!parent) Debug.LogWarning($"[CarParty] Floating market: no {match.Result(target)} for {part.name}.");
                        break;
                    }
                if (parent && parent != part) moves.Add((part, parent));
            }
            foreach (var (part, parent) in moves) part.SetParent(parent, true);
        }

        static Material SumoMarketWaterMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoMarket_Water.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", new Color(0.22f, 0.55f, 0.5f));
            material.SetFloat("_Smoothness", 0.86f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static bool SumoMarketRegistered()
        {
            if (!File.Exists(SumoMarketScenePath)) return true;
            if (EditorBuildSettings.scenes.All(b => b.path != SumoMarketScenePath || !b.enabled)) return false;
            if (!File.Exists(PlaygroundScenePath)) return true;
            string text = File.ReadAllText(PlaygroundScenePath);
            return text.Contains("- " + SumoMarketScene) && !text.Contains("- " + SumoMarketReplaces);
        }

        /// <summary>Registers the market in the build and the sumo's maps in the islands' place (at the end if they are not listed)</summary>
        public static void RegisterSumoMarket()
        {
            if (!File.Exists(SumoMarketScenePath)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == SumoMarketScenePath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(SumoMarketScenePath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();
            if (!File.Exists(PlaygroundScenePath)) return;

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            bool changed = false;
            foreach (var go in playground.GetRootGameObjects())
            foreach (var mode in go.GetComponentsInChildren<SumoMode>(true))
            {
                var so = new SerializedObject(mode);
                var scenes = so.FindProperty("mapScenes");
                var names = Enumerable.Range(0, scenes.arraySize).Select(i => scenes.GetArrayElementAtIndex(i).stringValue).ToList();
                var updated = names.Select(n => n == SumoMarketReplaces ? SumoMarketScene : n).Distinct().ToList();
                if (!updated.Contains(SumoMarketScene)) updated.Add(SumoMarketScene);
                if (updated.SequenceEqual(names)) continue;
                SetMapScenes(playground, typeof(SumoMode), updated.ToArray());
                changed = true;
            }
            if (!changed) return;
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log($"[CarParty] Sumo plays the floating market ({SumoMarketScene}) in place of {SumoMarketReplaces}.");
        }
    }
}
