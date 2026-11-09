using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Taç Kapma's birthday cake, "Dev Doğum Günü Pastası" (Map_Hill_02): a giant three-tier cake on a party table in a
    /// room lit by a warm afternoon window, the ring on the top tier, a spiral icing ramp winding up to it, candles
    /// standing on tier 2, a cherry rolling down the spiral every 20 s. The model
    /// (ArtSource/Maps/_build/HillCake.py -> Art/Arenas/HillCake.fbx) holds one sumo-style arena (ARENA_02_cake with
    /// MK_ARENA_CENTER, MK_SPAWN_1..8, MK_HILL scaled to the ring radius), so <see cref="KingOfTheHillMode"/> plays it
    /// through a <see cref="SumoArenaSet"/> of one, linked in by the scene's <see cref="MapLinks"/>. The scene brings its
    /// own light and air (<see cref="DriftAtmosphere"/>), the flames' and the window's glow, the candles' little lights and
    /// <see cref="HillCakeShow"/> (cherry, flicker, balloons). Built again by <see cref="BuildHillCakeMapIfOutOfDate"/>
    /// when the model changes.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int HillCakeVersion = 1;
        const string HillCakeScene = "Map_Hill_02";
        const string HillCakeModelPath = Root + "/Art/Arenas/HillCake.fbx";
        const string HillCakeStampPrefix = "HillCake #";
        // Where the cake's middle (tier 1's top) sits; the scene is loaded on its own, so it may share the place with
        // the other islands' and rings' scenes.
        static readonly Vector3 HillCakeOrigin = new(0f, 8f, 115f);

        static string HillCakeStamp()
        {
            var bytes = File.Exists(HillCakeModelPath) ? File.ReadAllBytes(HillCakeModelPath) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + HillCakeVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool HillCakeMapOutOfDate()
        {
            if (!File.Exists(HillCakeModelPath)) return false;
            string path = $"{MapsFolder}/{HillCakeScene}.unity";
            return !File.Exists(path) || !File.ReadAllText(path).Contains("m_Name: " + HillCakeStampPrefix + HillCakeStamp());
        }

        /// <summary>The upkeep: the cake's scene built again if its model changed (the open scenes kept).</summary>
        public static void BuildHillCakeMapIfOutOfDate()
        {
            if (!HillCakeMapOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildHillCakeMap();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Taç Kapma/Rebuild Birthday Cake (Map_Hill_02)")]
        public static void BuildHillCakeMap()
        {
            if (!File.Exists(HillCakeModelPath))
            {
                Debug.LogError($"[CarParty] {HillCakeModelPath} is missing: run ArtSource/Maps/_build/HillCake.py in Blender first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            // The model's one ARENA_ node kept as a node (a lone root would be folded into the model's own).
            if (AssetImporter.GetAtPath(HillCakeModelPath) is ModelImporter importer && !importer.preserveHierarchy)
            {
                importer.preserveHierarchy = true;
                importer.SaveAndReimport();
            }

            string path = $"{MapsFolder}/{HillCakeScene}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(HillCakeModelPath, "HillArenas", HillCakeOrigin);
            var arena = root.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("ARENA_")) ?? root.transform;

            // The arena set of one: KingOfTheHillMode picks it, takes its ring, starts and floor.
            var set = root.AddComponent<SumoArenaSet>();
            var hill = FindPrefixed(arena, "MK_HILL");
            var spawns = FindAllPrefixed(arena, "MK_SPAWN_");
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var element = list.GetArrayElementAtIndex(0);
            element.FindPropertyRelative("name").stringValue = arena.name;
            element.FindPropertyRelative("center").objectReferenceValue = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
            AssignArray(element.FindPropertyRelative("spawns"), spawns);
            element.FindPropertyRelative("hill").objectReferenceValue = hill;
            element.FindPropertyRelative("hillRadius").floatValue = hill ? Mathf.Abs(hill.lossyScale.x) : 5.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // What moves is not static (static batching would freeze it).
            var all = root.GetComponentsInChildren<Transform>(true);
            Transform[] Named(string prefix) => all.Where(t => t.name.StartsWith(prefix)).OrderBy(t => t.name).ToArray();
            var flames = Named("DECO_HillCakeFlame_");
            var balloons = Named("DECO_HillCakeBalloon_");
            var cherry = all.FirstOrDefault(t => t.name.StartsWith("DECO_HillCakeCherry"));
            foreach (var t in flames.Concat(balloons).Append(cherry).Where(t => t))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            // The cherry: a ball that shoves cars (kinematic, moved by HillCakeShow), its stem only for show.
            if (cherry)
            {
                var ball = cherry.gameObject.AddComponent<SphereCollider>();
                ball.center = Vector3.zero;
                ball.radius = HillCakeShow.CherryRadius / Mathf.Max(0.001f, Mathf.Abs(cherry.lossyScale.x));
                var body = cherry.gameObject.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            }
            var cherryPath = FindAllPrefixed(arena, "MK_CHERRY_").Where(t => !t.name.StartsWith("MK_CHERRY_TABLE")).Select(t => t.position).ToArray();
            var table = FindPrefixed(arena, "MK_CHERRY_TABLE");

            // Glow: the flames, the garden through the window.
            var flameGlow = HillCakeGlow("HillCakeFlame", 2.6f);
            var windowGlow = HillCakeGlow("HillCakeWindow", 1.1f);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("DECO_HillCakeFlame_"))
                {
                    r.sharedMaterial = flameGlow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                else if (r.name.StartsWith("BLD_HillCakeOutside")) r.sharedMaterial = windowGlow;
                // The room, the rug and the bunting are far off: no shadows from them (the ceiling would put the whole
                // table in shade).
                if (r.name.StartsWith("BLD_HillCake") || r.name.StartsWith("DECO_HillCakeRug") || r.name.StartsWith("DECO_HillCakeBunting")
                    || r.name.StartsWith("ROAD_HillCakeRoom"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // A small warm light at each flame (no shadows), flickered with it.
            var lightsRoot = new GameObject("CandleLights").transform;
            lightsRoot.SetParent(root.transform, false);
            var lights = new List<Light>();
            foreach (var flame in flames)
            {
                var light = new GameObject("CandleLight").AddComponent<Light>();
                light.transform.SetParent(lightsRoot, true);
                light.transform.position = flame.position + Vector3.up * 0.7f;
                light.type = LightType.Point;
                light.range = 9f;
                light.intensity = 14f;
                light.color = new Color(1f, 0.72f, 0.38f);
                light.shadows = LightShadows.None;
                lights.Add(light);
            }

            var show = root.AddComponent<HillCakeShow>();
            show.Configure(cherry, cherryPath, table ? table.position.y : HillCakeOrigin.y - 6.1f, flames, lights.ToArray(), balloons);
            EditorUtility.SetDirty(show);

            // Warm afternoon sun low through the window (the window is on the room's -Z side), golden haze, the room's
            // warm bounce light. Indoors: the camera clears to the room's colour, never a sky.
            root.AddComponent<DriftAtmosphere>().ClearToSky().Configure(new Vector3(27f, -19f, 0f), new Color(1f, 0.84f, 0.62f), 1.75f,
                new Color(0.95f, 0.86f, 0.72f), 0.0016f, new Color(0.93f, 0.86f, 0.74f),
                new Color(0.98f, 0.9f, 0.8f), new Color(0.92f, 0.8f, 0.68f), new Color(0.62f, 0.5f, 0.42f), 1.0f);

            new GameObject(HillCakeStampPrefix + HillCakeStamp());

            // The map's link into the Playground's King of the Hill: its arena set.
            string component = $"{typeof(KingOfTheHillMode).FullName}, {typeof(KingOfTheHillMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);
            SaveWithNetworkIds(scene, path);
            Debug.Log($"[CarParty] {HillCakeScene} built from {HillCakeModelPath}: {spawns.Length} starts, ring r {(hill ? Mathf.Abs(hill.lossyScale.x) : 0f):0.0}, " +
                      $"{flames.Length} candles, {balloons.Length} balloons, cherry path {cherryPath.Length} points.");
        }

        /// <summary>
        /// For the integrator: the cake's scene in the build list and in King of the Hill's map list (added to what is
        /// there, nothing taken out).
        /// </summary>
        public static void RegisterHillCakeMap()
        {
            string path = $"{MapsFolder}/{HillCakeScene}.unity";
            if (!File.Exists(path)) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == path);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(path, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<KingOfTheHillMode>(true))
            {
                var mso = new SerializedObject(mode);
                var scenes = mso.FindProperty("mapScenes");
                for (int i = 0; i < scenes.arraySize; i++)
                    if (scenes.GetArrayElementAtIndex(i).stringValue == HillCakeScene) return;
                scenes.arraySize++;
                scenes.GetArrayElementAtIndex(scenes.arraySize - 1).stringValue = HillCakeScene;
                mso.FindProperty("mapScene").stringValue = string.Empty;
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
        }

        // The palette lit by itself (a plain lit material: the palette's own shader has one emission colour, not a map).
        static Material HillCakeGlow(string name, float strength)
        {
            string matPath = $"{Root}/Art/Arenas/Palette_Glow_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
