using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.EditorTools
{
    /// <summary>
    /// Sumo's <b>Gökdelen Tepesi</b> (Map_Sumo_Roof, the retheme of the old cross, Map_Sumo_03_cross): a skyscraper's
    /// crown at sunset, the city's lights coming on 235 m below. The play shape is the cross exactly (same floor, rim,
    /// starts and reach - ArtSource/Maps/_build/SumoRoof.py builds Art/Arenas/SumoRoof.fbx to the old measures), so
    /// SumoMode plays it as before:
    /// <list type="bullet">
    /// <item>the centre is the roof, the four arms teak balconies ending in glass sky-decks with 0.4 m glass
    /// balustrades;</item>
    /// <item>the sweeper is the window washers' crane (ROT_35_SumoRoofCrane): its boom turns overhead round the
    /// antenna, its two gondola cradles sweep the centre at car height;</item>
    /// <item>the breakables are AC units and wooden water tanks (and the washers' cones);</item>
    /// <item>the antenna mast at the centre blinks red; a news helicopter circles the tower; the drop is to the city
    /// (SumoMode eliminates at the floor - 8 m as on every sumo arena).</item>
    /// </list>
    /// The scene holds the model at the old cross's place, its <see cref="SumoArenaSet"/> (one arena) and the
    /// <see cref="MapLinks"/> pointing the Playground's SumoMode at it, its own light (<see cref="DriftAtmosphere"/>:
    /// a low orange sun, warm haze, violet sky) and lamps. Built again when the model changes
    /// (<see cref="BuildSumoRoofIfOutOfDate"/>); <see cref="RegisterSumoRoof"/> puts it in place of the cross in the
    /// mode's map list and the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoRoofVersion = 1;
        public const string SumoRoofScene = "Map_Sumo_Roof";
        const string SumoRoofReplaces = "Map_Sumo_03_cross";
        const string SumoRoofModelPath = Root + "/Art/Arenas/SumoRoof.fbx";
        const string SumoRoofStampPrefix = "SumoRoof #";

        // Where the old cross stood (ARENA_03 of SumoArenas: the arena top + 150 m per arena).
        static Vector3 SumoRoofOrigin => PlaygroundArenaTop + new Vector3(300f, 0f, 0f);

        // The light: a sun 9 degrees up (the model's sun disc sits on this bearing - SumoRoof.py SUN_EL / SUN_YAW).
        static readonly Vector3 SumoRoofSun = new(9f, -60f, 0f);

        static string SumoRoofPath => $"{MapsFolder}/{SumoRoofScene}.unity";

        static string SumoRoofStamp()
        {
            var bytes = File.Exists(SumoRoofModelPath) ? File.ReadAllBytes(SumoRoofModelPath) : new byte[0];
            return Hash128.Compute(System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes)) + "|v" + SumoRoofVersion)
                .ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool SumoRoofOutOfDate()
        {
            if (!File.Exists(SumoRoofModelPath)) return false;
            return !File.Exists(SumoRoofPath) || !File.ReadAllText(SumoRoofPath).Contains("m_Name: " + SumoRoofStampPrefix + SumoRoofStamp());
        }

        /// <summary>The upkeep's hook: the scene built again if its model changed (the open scenes put back after).</summary>
        public static void BuildSumoRoofIfOutOfDate()
        {
            if (!SumoRoofOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildSumoRoofScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Gökdelen Tepesi")]
        public static void BuildSumoRoof()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSumoRoofScene();
        }

        static void BuildSumoRoofScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoRoofModelPath, "SumoRoof", SumoRoofOrigin);
            var arena = root.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("ARENA_")) ?? root.transform;
            new GameObject(SumoRoofStampPrefix + SumoRoofStamp());

            // The arena set: one arena, no King of the Hill ring (as the cross had none).
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var entry = list.GetArrayElementAtIndex(0);
            var centre = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            entry.FindPropertyRelative("name").stringValue = arena.name;
            entry.FindPropertyRelative("center").objectReferenceValue = centre;
            AssignArray(entry.FindPropertyRelative("spawns"), starts);
            entry.FindPropertyRelative("hill").objectReferenceValue = null;
            entry.FindPropertyRelative("hillRadius").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            SumoRoofProps(root.transform);
            SumoRoofLook(root.transform);
            SumoRoofLights(root.transform, arena, centre);
            SumoRoofHelicopterRig(arena);

            // The map's link into the Playground's sumo (KotH keeps away: no ring here).
            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int breakables = root.GetComponentsInChildren<Rigidbody>().Count(b => !b.isKinematic); // counted before the save (it reopens the scene)
            SaveWithNetworkIds(scene, SumoRoofPath);
            Debug.Log($"[CarParty] {SumoRoofScene} built from {SumoRoofModelPath}: {starts.Length} starts, {breakables} breakables.");
        }

        // The breakables' weight (heavier than the city's crates: an AC unit and a full water tank) and the moving
        // parts' children kept out of static batching (they turn with the crane / fly with the helicopter).
        static void SumoRoofProps(Transform root)
        {
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.isKinematic) continue;
                string n = body.name;
                if (n.StartsWith("BRK_ac_")) body.mass = 90f;
                else if (n.StartsWith("BRK_tank_")) body.mass = 140f;
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("ROT_") && !t.name.StartsWith("DECO_SumoRoof_heli")) continue;
                foreach (var child in t.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            }
        }

        // What shines: the lit windows, streets, lamps and beacons with an emissive palette; the sky dome and the
        // clouds unlit (they are the sky); nothing far away casts a shadow.
        static void SumoRoofLook(Transform root)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            Material Mat(string name, string shader, float emission)
            {
                string path = $"{Root}/Art/Arenas/Palette_SumoRoof_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    m = new Material(Shader.Find(shader));
                    AssetDatabase.CreateAsset(m, path);
                }
                else if (m.shader != Shader.Find(shader)) m.shader = Shader.Find(shader);
                m.SetTexture("_BaseMap", palette);
                m.SetColor("_BaseColor", Color.white);
                if (emission > 0f)
                {
                    m.SetFloat("_Smoothness", 0.2f);
                    m.EnableKeyword("_EMISSION");
                    m.SetTexture("_EmissionMap", palette);
                    m.SetColor("_EmissionColor", Color.white * emission);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(m);
                return m;
            }
            var glow = Mat("Glow", "Universal Render Pipeline/Lit", 2.2f);
            var city = Mat("CityGlow", "Universal Render Pipeline/Lit", 1.6f);
            var sky = Mat("Sky", "Universal Render Pipeline/Unlit", 0f);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("DECO_SumoRoof_glow_city") || n.StartsWith("DECO_SumoRoof_glow_streets") || n.StartsWith("DECO_SumoRoof_glow_towers"))
                    r.sharedMaterial = city;
                else if (n.StartsWith("DECO_SumoRoof_glow_")) r.sharedMaterial = glow;
                else if (n.StartsWith("DECO_SumoRoof_env_sky") || n.StartsWith("DECO_SumoRoof_env_clouds")) r.sharedMaterial = sky;

                bool far = n.StartsWith("DECO_SumoRoof_env_") || n.StartsWith("DECO_SumoRoofCityBackdrop") || n.StartsWith("DECO_SumoRoof_tower")
                           || n.StartsWith("DECO_SumoRoof_glow_") || n.StartsWith("DECO_SumoRoof_heli") || n.StartsWith("DECO_SumoRoof_slab");
                if (far) r.shadowCastingMode = ShadowCastingMode.Off;
                if (n.StartsWith("DECO_SumoRoof_env_sky") || n.StartsWith("DECO_SumoRoof_glow_sun"))
                {
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }

            // Sunset: a low orange sun, warm haze thin enough to see the city 600 m out, violet-pink sky light.
            root.gameObject.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Configure(SumoRoofSun, new Color(1f, 0.62f, 0.36f), 1.55f,
                new Color(0.93f, 0.56f, 0.45f), 0.0006f, new Color(0.55f, 0.36f, 0.6f),
                new Color(0.56f, 0.46f, 0.78f), new Color(1f, 0.6f, 0.42f), new Color(0.26f, 0.22f, 0.36f), 1.0f);
        }

        // The lamps: the antenna's beacon blinking red, the arm ends' warm sky-deck glow, the crane's tip lights and
        // the city's aviation lights blinking out of step.
        static void SumoRoofLights(Transform root, Transform arena, Transform centre)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);

            Light Point(string name, Vector3 position, Color colour, float range, float intensity)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(lights, true);
                light.transform.position = position;
                light.type = LightType.Point;
                light.color = colour;
                light.range = range;
                light.intensity = intensity;
                light.shadows = LightShadows.None;
                return light;
            }

            var beaconMarker = FindPrefixed(arena, "MK_ROOF_BEACON");
            var beaconLight = Point("Beacon", beaconMarker ? beaconMarker.position : centre.position + Vector3.up * 17.8f,
                new Color(1f, 0.12f, 0.08f), 26f, 30f);
            var beacon = FindPrefixed(arena, "DECO_SumoRoof_glow_beacon");
            if (beacon) beacon.gameObject.AddComponent<SumoRoofBlink>().Configure(1.6f, 0.55f, 0f, beaconLight);

            foreach (var lamp in FindAllPrefixed(arena, "MK_ROOF_LAMP_"))
                Point("Sky-deck glow", lamp.position, new Color(1f, 0.82f, 0.55f), 11f, 9f);

            var tips = FindPrefixed(arena, "DECO_SumoRoof_glow_cranetips");
            if (tips) tips.gameObject.AddComponent<SumoRoofBlink>().Configure(1.0f, 0.3f, 0.5f, null);
            var aviation = FindPrefixed(arena, "DECO_SumoRoof_glow_aviation2");
            if (aviation) aviation.gameObject.AddComponent<SumoRoofBlink>().Configure(2.2f, 0.9f, 0.7f, null);
            var cityRed = arena.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DECO_SumoRoof_glow_aviation");
            if (cityRed) cityRed.gameObject.AddComponent<SumoRoofBlink>().Configure(2.6f, 1.4f, 1.3f, null);
        }

        // The helicopter: the model's body (rotors under it) moved under a pivot at MK_ROOF_HELI that flies it round.
        static void SumoRoofHelicopterRig(Transform arena)
        {
            var body = arena.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DECO_SumoRoof_heli");
            if (!body) return;
            var marker = FindPrefixed(arena, "MK_ROOF_HELI");
            var pivot = new GameObject("Helicopter orbit").transform;
            pivot.SetParent(arena, false);
            pivot.position = marker ? marker.position : body.position;
            body.SetParent(pivot, true);
            var main = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DECO_SumoRoof_heli_rotor");
            var tail = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DECO_SumoRoof_heli_tailrotor");
            pivot.gameObject.AddComponent<SumoRoofHelicopter>().Configure(body, main, tail, 85f, 7f);
        }

        /// <summary>
        /// Gökdelen Tepesi takes the cross's place: SumoMode's map list gets Map_Sumo_Roof where Map_Sumo_03_cross was
        /// (or at the end), and the scene goes into the build. For the integrator to call once the scene exists.
        /// </summary>
        public static void RegisterSumoRoof()
        {
            if (!File.Exists(SumoRoofPath)) return;
            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == SumoRoofPath && b.enabled);
            bool inMode = !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + SumoRoofScene);
            if (inBuild && inMode) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == SumoRoofPath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(SumoRoofPath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<SumoMode>(true))
            {
                var mso = new SerializedObject(mode);
                var scenes = mso.FindProperty("mapScenes");
                var names = Enumerable.Range(0, scenes.arraySize).Select(i => scenes.GetArrayElementAtIndex(i).stringValue).ToList();
                if (names.Contains(SumoRoofScene)) continue;
                int at = names.IndexOf(SumoRoofReplaces);
                if (at >= 0) names[at] = SumoRoofScene;
                else names.Add(SumoRoofScene);
                scenes.arraySize = names.Count;
                for (int i = 0; i < names.Count; i++) scenes.GetArrayElementAtIndex(i).stringValue = names[i];
                mso.FindProperty("mapScene").stringValue = string.Empty;
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log($"[CarParty] Sumo plays Gökdelen Tepesi ({SumoRoofScene}) in place of {SumoRoofReplaces}.");
        }
    }
}
