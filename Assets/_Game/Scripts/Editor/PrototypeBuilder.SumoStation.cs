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
    /// Sumo's <b>Yörünge İstasyonu</b> (Map_Sumo_Station), made again from scratch: the top deck of a wheel-shaped
    /// orbital station, from its own model (Art/Arenas/SumoStation.fbx, ArtSource/Maps/_build/SumoStation.py) in a
    /// scene of its own. It takes the place of the donut it used to be a retheme of (ARENA_04 of SumoArenas.fbx,
    /// Map_Sumo_04_donut - retired, see <see cref="SumoRetiredScenes"/>).
    /// <list type="bullet">
    /// <item>The ring (r 16.5 .. 30 m) is the main deck, a loop to joust round; the hub (r 10.5 m) sits in the middle under
    /// the antenna tower; four gangways cross the pits between them. Each gangway is two door leaves that swing down
    /// like bay doors, an opposite pair at a time (<see cref="SumoStationRig"/>): the map's twist.</item>
    /// <item>Four airlock gates stand across the ring on the diagonals (something to be shoved into instead of off),
    /// each the root of a solar wing reaching out over the rim. Oxygen canisters and cargo pods are the breakables.</item>
    /// <item>Round it: the Earth standing over the horizon on one side and turning, its clouds a little faster, its
    /// air a thin glow past the limb; a hard white sun in a black sky; stars and the Milky Way; the Moon; a shuttle
    /// keeping station; a satellite; someone out on a wing's boom.</item>
    /// </list>
    /// The scene holds the model where the donut stood, its <see cref="SumoArenaSet"/> (one arena, eight starts) and
    /// the <see cref="MapLinks"/> pointing the Playground's SumoMode at it. Built again by the upkeep when the model
    /// changes (<see cref="BuildSumoStationIfOutOfDate"/>); PrototypeBuilder.SumoMaps lists it for the mode.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int SumoStationVersion = 1;
        public const string SumoStationScene = "Map_Sumo_Station";
        const string SumoStationModelPath = Root + "/Art/Arenas/SumoStation.fbx";
        const string SumoStationStampPrefix = "SumoStation #";
        const float SumoStationGangwayHalfWidth = 4f;     // SumoStation.py GW
        static readonly string[] SumoStationGangways = { "E", "N", "W", "S" };

        // Where the donut stood (ARENA_04 of SumoArenas: 450 m along the set from the Playground's arena top).
        static Vector3 SumoStationOrigin => PlaygroundArenaTop + new Vector3(-450f, 0f, 0f);

        // The sun: 27 degrees up, on the bearing the model's Earth is lit from (SumoStation.py SUN_DIR).
        static readonly Vector3 SumoStationSun = new(27f, -53.1f, 0f);

        static string SumoStationPath => $"{MapsFolder}/{SumoStationScene}.unity";

        static string SumoStationStamp()
        {
            var bytes = File.Exists(SumoStationModelPath) ? File.ReadAllBytes(SumoStationModelPath) : new byte[0];
            using var md5 = System.Security.Cryptography.MD5.Create();
            return Hash128.Compute(System.Convert.ToBase64String(md5.ComputeHash(bytes)) + "|v" + SumoStationVersion).ToString().Substring(0, 10);
        }

        /// <summary>The model is there and the scene is missing or was built from another model / version.</summary>
        public static bool SumoStationOutOfDate()
        {
            if (!File.Exists(SumoStationModelPath)) return false;
            return !File.Exists(SumoStationPath) || !File.ReadAllText(SumoStationPath).Contains("m_Name: " + SumoStationStampPrefix + SumoStationStamp());
        }

        /// <summary>The upkeep's hook: the scene built again if its model changed (the open scenes put back after).</summary>
        public static void BuildSumoStationIfOutOfDate()
        {
            if (!SumoStationOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildSumoStationScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Sumo/Rebuild Yörünge İstasyonu")]
        public static void BuildSumoStation()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildSumoStationScene();
            RegisterSumoMaps();
        }

        static void BuildSumoStationScene()
        {
            if (!File.Exists(SumoStationModelPath))
            {
                Debug.LogError($"[CarParty] {SumoStationModelPath} is missing: run ArtSource/Maps/_build/SumoStation.py first.");
                return;
            }
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(SumoStationModelPath, "SumoStation", SumoStationOrigin);
            // A lone ARENA_ node is folded into the model's root on import (as with the pinball table).
            var arena = FindPrefixed(root.transform, "ARENA_") ?? root.transform;
            new GameObject(SumoStationStampPrefix + SumoStationStamp());
            var centre = FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena;

            // The sumo's arena: one, eight starts, no King of the Hill ring.
            var set = root.AddComponent<SumoArenaSet>();
            var so = new SerializedObject(set);
            var list = so.FindProperty("arenas");
            list.arraySize = 1;
            var entry = list.GetArrayElementAtIndex(0);
            var starts = FindAllPrefixed(arena, "MK_SPAWN_");
            entry.FindPropertyRelative("name").stringValue = arena.name;
            entry.FindPropertyRelative("center").objectReferenceValue = centre;
            AssignArray(entry.FindPropertyRelative("spawns"), starts);
            entry.FindPropertyRelative("hill").objectReferenceValue = null;
            entry.FindPropertyRelative("hillRadius").floatValue = 4.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (starts.Length != 8) Debug.LogWarning($"[CarParty] {SumoStationScene}: {starts.Length} starts (8 expected).");

            var lights = new GameObject("Lights").transform;
            lights.SetParent(root.transform, false);
            int gangways = SumoStationGangwayRig(root, arena, lights);
            SumoStationProps(arena);
            SumoStationLook(root.transform, arena);
            SumoStationLife(arena);
            SumoStationLights(arena, centre, lights);

            // The map's link into the Playground's sumo: this arena set.
            string component = $"{typeof(SumoMode).FullName}, {typeof(SumoMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "arenas", values = new Object[] { set } },
            });
            EditorUtility.SetDirty(links);

            int breakables = root.GetComponentsInChildren<Rigidbody>().Count(b => !b.isKinematic); // counted before the save (it reopens the scene)
            SaveWithNetworkIds(scene, SumoStationPath);
            Debug.Log($"[CarParty] {SumoStationScene} built from {SumoStationModelPath}: {starts.Length} starts, {gangways} gangways, {breakables} breakables.");
        }

        // The gangways: each one's two leaves given colliders (no Rigidbody: the bots take only fixed ground for
        // floor), its threshold lights their own material, a warning light over its middle; opposite ones a pair.
        static int SumoStationGangwayRig(GameObject root, Transform arena, Transform lights)
        {
            var lamp = SumoStationLampMaterial();
            var gangways = new List<SumoStationRig.Gangway>();
            for (int i = 0; i < SumoStationGangways.Length; i++)
            {
                string d = SumoStationGangways[i];
                var hub = FindPrefixed(arena, $"GATE_SumoStationGangway_{d}_hub");
                var ring = FindPrefixed(arena, $"GATE_SumoStationGangway_{d}_ring");
                if (!hub || !ring)
                {
                    Debug.LogWarning($"[CarParty] {SumoStationScene}: gangway {d} has no leaves in the model.");
                    continue;
                }
                foreach (var leaf in new[] { hub, ring })
                {
                    if (leaf.TryGetComponent(out MeshFilter filter) && filter.sharedMesh)
                        leaf.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                    GameObjectUtility.SetStaticEditorFlags(leaf.gameObject, 0);
                }
                var bars = FindAllPrefixed(arena, $"LAMP_SumoStationGangway_{d}_").Select(t => t.GetComponent<Renderer>()).Where(r => r).ToArray();
                foreach (var bar in bars)
                {
                    bar.sharedMaterial = lamp;
                    bar.shadowCastingMode = ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(bar.gameObject, 0);
                }
                var middle = FindPrefixed(arena, "MK_GANGWAY_" + d);
                var warning = new GameObject($"Gangway {d} warning").AddComponent<Light>();
                warning.transform.SetParent(lights, false);
                warning.transform.position = (middle ? middle.position : (hub.position + ring.position) * 0.5f) + Vector3.up * 2.4f;
                warning.type = LightType.Point;
                warning.color = new Color(1f, 0.14f, 0.08f);
                warning.range = 13f;
                warning.intensity = 34f;
                warning.shadows = LightShadows.None;
                warning.enabled = false;
                gangways.Add(new SumoStationRig.Gangway { hubLeaf = hub, ringLeaf = ring, lamps = bars, warning = warning, pair = i % 2 });
            }
            var rig = root.AddComponent<SumoStationRig>();
            rig.Configure(gangways.ToArray(), SumoStationGangwayHalfWidth);
            EditorUtility.SetDirty(rig);
            return gangways.Count;
        }

        // The breakables' weight: a full oxygen canister shoves aside, a cargo pod takes a proper hit.
        static void SumoStationProps(Transform arena)
        {
            foreach (var body in arena.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body.isKinematic) continue;
                if (body.name.StartsWith("BRK_oxygen_")) body.mass = 45f;
                else if (body.name.StartsWith("BRK_cargo_")) body.mass = 90f;
            }
        }

        // What shines and what is far: the glowing parts their emissive palette, the Earth's air added to what is
        // behind it, a sun disc where the light comes from; nothing far away casts or takes a shadow, and whatever
        // moves is kept out of static batching.
        static void SumoStationLook(Transform root, Transform arena)
        {
            var glow = StationGlow();
            var air = SumoStationAirMaterial();
            var earth = SumoStationEarthMaterial();
            foreach (var r in arena.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool glows = n.StartsWith("DECO_SumoStationGlow_") || n.StartsWith("DECO_SumoStationBeacon_");
                if (glows) r.sharedMaterial = glow;
                if (n == "DECO_SumoStationEarthAir") r.sharedMaterial = air;
                else if (n == "DECO_SumoStationEarth" || n == "DECO_SumoStationEarthClouds") r.sharedMaterial = earth;

                bool far = n.StartsWith("DECO_SumoStationEarth") || n == "DECO_SumoStationMoon" || n == "DECO_SumoStationGlow_stars"
                           || n.StartsWith("DECO_SumoStationShuttle") || n == "DECO_SumoStationGlow_shuttle" || n == "DECO_SumoStationSat";
                if (far || glows || n.StartsWith("DECO_SumoStationMarks_")) r.shadowCastingMode = ShadowCastingMode.Off;
                if (far)
                {
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                bool moves = n == "DECO_SumoStationEarth" || n == "DECO_SumoStationEarthClouds" || n == "DECO_SumoStationDish"
                             || n.StartsWith("DECO_SumoStationBeacon_") || n.StartsWith("DECO_SumoStationWing_") || n == "DECO_SumoStationShuttle"
                             || n == "DECO_SumoStationGlow_shuttle" || n == "DECO_SumoStationSat" || n == "DECO_SumoStationAstronaut";
                if (moves) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            }

            // The sun's disc, far off where the light comes from (no collider, no shadow).
            var sun = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sun.name = "Station sun";
            Object.DestroyImmediate(sun.GetComponent<Collider>());
            sun.transform.SetParent(root, false);
            sun.transform.position = arena.position - Quaternion.Euler(SumoStationSun) * Vector3.forward * 1300f;
            sun.transform.localScale = Vector3.one * 72f;
            var sunRenderer = sun.GetComponent<Renderer>();
            sunRenderer.sharedMaterial = StationSunMaterial();
            sunRenderer.shadowCastingMode = ShadowCastingMode.Off;
            sunRenderer.receiveShadows = false;

            // Black space and a hard white sun while the camera is here; earthshine from below.
            root.gameObject.AddComponent<DriftAtmosphere>().Within(260f).ClearToSky().Configure(SumoStationSun, new Color(1f, 0.97f, 0.92f), 2f,
                new Color(0.01f, 0.012f, 0.02f), 0.0002f, new Color(0.004f, 0.005f, 0.012f),
                new Color(0.2f, 0.24f, 0.34f), new Color(0.14f, 0.17f, 0.24f), new Color(0.14f, 0.26f, 0.46f), 1f);
        }

        // What moves by itself: the Earth and its clouds turning about its axis, the radar dish about the mast, the
        // beacons on the gates, the wings tracking the sun a little, the shuttle and the spacewalker drifting, the
        // satellite tumbling slowly.
        static void SumoStationLife(Transform arena)
        {
            var all = arena.GetComponentsInChildren<Transform>(true);
            Transform Named(string name) => all.FirstOrDefault(t => t.name == name);
            Vector3 centre = (FindPrefixed(arena, "MK_ARENA_CENTER") ?? arena).position;

            var earth = Named("DECO_SumoStationEarth");
            var pole = Named("MK_EARTH_AXIS");
            if (earth)
            {
                Vector3 axis = pole ? (pole.position - earth.position).normalized : Vector3.up;
                StationSpin(earth, earth.InverseTransformDirection(axis), 0.25f, 0f);
                var clouds = Named("DECO_SumoStationEarthClouds");
                if (clouds) StationSpin(clouds, clouds.InverseTransformDirection(axis), 0.4f, 0f);
            }
            var dish = Named("DECO_SumoStationDish");
            if (dish) StationSpin(dish, dish.InverseTransformDirection(Vector3.up), 22f, 0f);
            var satellite = Named("DECO_SumoStationSat");
            if (satellite) StationSpin(satellite, new Vector3(0.3f, 1f, 0.2f).normalized, 9f, 0f);

            foreach (var (wing, i) in FindAllPrefixed(arena, "DECO_SumoStationWing_").Select((w, i) => (w, i)))
            {
                // About its own spar (the radius it lies along): a few degrees to and fro, each out of step with the next.
                Vector3 spar = Vector3.ProjectOnPlane(wing.position - centre, Vector3.up).normalized;
                wing.gameObject.AddComponent<DriftWave>().Configure(wing.InverseTransformDirection(spar), 7f, 46f, i * 11f);
            }

            var shuttle = Named("DECO_SumoStationShuttle");
            if (shuttle)
            {
                var shuttleGlow = Named("DECO_SumoStationGlow_shuttle");
                if (shuttleGlow) shuttleGlow.SetParent(shuttle, true);
                shuttle.gameObject.AddComponent<PortSway>().Configure(1.2f, 2.5f, 1.2f, 17f, 3f);
            }
            var astronaut = Named("DECO_SumoStationAstronaut");
            if (astronaut) astronaut.gameObject.AddComponent<PortSway>().Configure(0.25f, 7f, 5f, 9.5f, 1f);
        }

        // The lamps: a cool pool of light under the tower's halo, a glow under each gate, the gates' amber beacons
        // sweeping round, the mast's red light blinking.
        static void SumoStationLights(Transform arena, Transform centre, Transform lights)
        {
            Light Add(string name, LightType type, Vector3 position, Color colour, float intensity, float range)
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(lights, false);
                light.transform.position = position;
                light.type = type;
                light.color = colour;
                light.intensity = intensity;
                light.range = range;
                light.shadows = LightShadows.None;
                return light;
            }

            var haloAt = FindPrefixed(arena, "MK_STATION_HALO");
            var halo = Add("Halo", LightType.Spot, haloAt ? haloAt.position : centre.position + Vector3.up * 6f, new Color(0.78f, 0.95f, 1f), 60f, 16f);
            halo.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            halo.spotAngle = 120f;
            halo.innerSpotAngle = 80f;

            var beacons = FindAllPrefixed(arena, "DECO_SumoStationBeacon_");
            for (int i = 0; i < beacons.Length; i++)
            {
                var beacon = beacons[i];
                Vector3 under = beacon.position;
                under.y = centre.position.y + 3.4f;
                Add("Gate glow", LightType.Point, under, new Color(0.7f, 0.95f, 1f), 10f, 9f);

                StationSpin(beacon, beacon.InverseTransformDirection(Vector3.up), 200f + 20f * i, i * 0.37f);
                var sweep = new GameObject("Beacon light").AddComponent<Light>();
                sweep.transform.SetParent(beacon, false);
                sweep.transform.position = beacon.position + Vector3.up * 0.25f;
                sweep.transform.rotation = Quaternion.Euler(14f, i * 90f, 0f);
                sweep.type = LightType.Spot;
                sweep.spotAngle = 36f;
                sweep.innerSpotAngle = 12f;
                sweep.range = 24f;
                sweep.intensity = 26f;
                sweep.color = new Color(1f, 0.6f, 0.15f);
                sweep.shadows = LightShadows.None;
            }

            var top = FindPrefixed(arena, "DECO_SumoStationGlow_topbeacon");
            var topAt = FindPrefixed(arena, "MK_STATION_TOP");
            if (top)
            {
                var red = Add("Mast light", LightType.Point, topAt ? topAt.position : top.position + Vector3.up * 0.6f, new Color(1f, 0.12f, 0.08f), 30f, 30f);
                top.gameObject.AddComponent<SumoRoofBlink>().Configure(1.6f, 0.55f, 0f, red);
            }
        }

        static void StationSpin(Transform t, Vector3 axis, float degreesPerSecond, float phase)
        {
            if (!t) return;
            var spin = t.GetComponent<DriftSpin>();
            if (!spin) spin = t.gameObject.AddComponent<DriftSpin>();
            spin.Configure(axis, degreesPerSecond, phase);
        }

        // The palette lit by itself: stars, windows, edge lights, the gates' bars, the halo, the beacons' lenses.
        static Material StationGlow()
        {
            string path = $"{Root}/Art/Arenas/Palette_Glow_Station.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            m.SetTexture("_BaseMap", palette);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", palette);
            m.SetColor("_EmissionColor", Color.white * 1.8f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material StationSunMaterial()
        {
            string path = $"{Root}/Art/Arenas/Station_Sun.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(1f, 0.97f, 0.9f) * 9f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // The Earth and its clouds: the palette a little dimmed and cooled (far off, seen through its own air) so the
        // white of its clouds does not glare under the station's hard sun; a soft glint off the sea.
        static Material SumoStationEarthMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoStation_Earth.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", new Color(0.78f, 0.83f, 0.9f));
            m.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // A gangway's threshold light: white, lit by itself; SumoStationRig colours each bar (green, red) as it goes.
        static Material SumoStationLampMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoStation_Lamp.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // The Earth's air: the shell round it is drawn from inside (its faces look inward), unlit and added to what
        // is behind it - so the near half is not drawn at all and the far half shows only past the limb: a thin glow.
        static Material SumoStationAirMaterial()
        {
            string path = $"{Root}/Art/Arenas/SumoStation_Air.mat";
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.6f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
