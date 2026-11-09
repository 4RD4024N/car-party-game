using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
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
    /// PARK USTASI's <b>Otoyol Dinlenme Tesisi</b> (Map_Park_Stop): a highway rest stop at dusk, open air. The scene holds
    /// the whole-scene model (ArtSource/Maps/_build/ParkStop.py, Art/Arenas/ParkStop.fbx: floor, walls, fuel islands under
    /// their canopy, the chrome diner, the world round it, a marker for everything) at the mode's centre, its
    /// <see cref="ParkingHallView"/> (bays and starts from the markers, one lamp per bay), the
    /// <see cref="ParkStopRig"/> (trucks on the fixed lane, booms, warnings, beams, neon, traffic) and the
    /// <see cref="MapLinks"/> pointing the Playground's ParkingMode at it.
    /// <para>
    /// Fall safety: the 3 m wall, an invisible shell 12 m tall round it (the lane's gates shut by an invisible barrier
    /// trucks pass, being kinematic), a ceiling at +25 m (named so the hall view adds no low one of its own), a thick floor
    /// slab under the mesh floor, a KillVolume trigger, and ParkingMode's own fall check under that.
    /// </para>
    /// Built again when a model changes (<see cref="BuildParkStopIfOutOfDate"/>); <see cref="RegisterParkStop"/> adds it to
    /// the mode's map list and the build.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int ParkStopVersion = 1;
        public const string ParkStopScene = "Map_Park_Stop";
        const string ParkStopModelPath = Root + "/Art/Arenas/ParkStop.fbx";
        const string ParkStopTruckPath = Root + "/Art/Arenas/ParkStopTruck.fbx";
        const string ParkStopTankerPath = Root + "/Art/Arenas/ParkStopTanker.fbx";
        const string ParkStopStampPrefix = "ParkStop #";

        // ParkingMode.center (the Playground's value): its fall check and every other map of the mode work round it.
        static readonly Vector3 ParkStopOrigin = new(-1200f, 300f, 2400f);

        // The lot's extent from its middle (the wall's outer face + a little; ParkStop.py XW, YW, WALL_T). Unity x is
        // Blender -x and Unity z is Blender -y, so these symmetric boxes need no flip.
        const float ParkStopHalfX = 84.7f, ParkStopHalfZ = 54.7f;

        // Dusk: the low sun behind the diner (the model's sun disc: ParkStop.py SUN_EL, SUN_YAW).
        static readonly Vector3 ParkStopSun = new(9f, -30f, 0f);

        static string ParkStopPath => $"{MapsFolder}/{ParkStopScene}.unity";

        static string ParkStopStamp()
        {
            string hash = "";
            foreach (var path in new[] { ParkStopModelPath, ParkStopTruckPath, ParkStopTankerPath })
            {
                var bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                hash += System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            }
            return Hash128.Compute(hash + "|v" + ParkStopVersion).ToString().Substring(0, 10);
        }

        /// <summary>The models are there and the scene is missing or was built from others / another version.</summary>
        public static bool ParkStopOutOfDate()
        {
            if (!File.Exists(ParkStopModelPath) || !File.Exists(ParkStopTruckPath) || !File.Exists(ParkStopTankerPath)) return false;
            return !File.Exists(ParkStopPath) || !File.ReadAllText(ParkStopPath).Contains("m_Name: " + ParkStopStampPrefix + ParkStopStamp());
        }

        /// <summary>The upkeep's hook: the scene built again if its models changed (the open scenes put back after).</summary>
        public static void BuildParkStopIfOutOfDate()
        {
            if (!ParkStopOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkStopScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Otoyol Dinlenme Tesisi")]
        public static void BuildParkStop()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildParkStopScene();
        }

        static void BuildParkStopScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(ParkStopModelPath, "ParkStop", ParkStopOrigin);
            new GameObject(ParkStopStampPrefix + ParkStopStamp());

            var hall = root.AddComponent<ParkingHallView>();
            ParkStopHall(hall);
            ParkStopCage(root.transform);
            var parked = ParkStopParkedTrucks(root.transform);
            var rigTrucks = new[]
            {
                ParkStopMovingTruck(root.transform, ParkStopTruckPath, "Lane truck"),
                ParkStopMovingTruck(root.transform, ParkStopTankerPath, "Lane tanker"),
            };

            ParkStopLook(root);
            var warnLights = ParkStopLights(root.transform);

            Transform Marker(string name) => FindPrefixed(root.transform, name);
            Transform[] Named(string prefix) => FindAllPrefixed(root.transform, prefix);
            Transform[] Moving(Transform[] list)
            {
                foreach (var t in list) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                return list;
            }
            Vector3 laneIn = Marker("MK_LANE_IN").position, laneOut = Marker("MK_LANE_OUT").position;
            // The model's run goes from Blender +x (the "E" gate) to -x ("W").
            Vector3 gateIn = Marker("MK_GATE_E").position, gateOut = Marker("MK_GATE_W").position;
            var boomIn = Marker("DECO_ParkStop_boom_E");
            var boomOut = Marker("DECO_ParkStop_boom_W");
            Moving(new[] { boomIn, boomOut });

            var rig = new GameObject("ParkStopRig").AddComponent<ParkStopRig>();
            rig.transform.SetParent(root.transform, false);
            rig.Configure(hall, rigTrucks, laneIn, laneOut, gateIn, gateOut, boomIn, boomOut,
                Moving(Named("DECO_ParkStop_glow_warn")).Select(t => t.GetComponent<Renderer>()).FirstOrDefault(),
                warnLights,
                Moving(Named("DECO_ParkStop_glow_neonword")).Select(t => t.GetComponent<Renderer>()).FirstOrDefault(),
                Moving(Named("DECO_ParkStop_glow_arrow_")).Select(t => t.GetComponent<Renderer>()).ToArray(),
                Moving(Named("DECO_ParkStop_glow_spin")).FirstOrDefault(),
                Moving(Named("DECO_ParkStop_crown_")),
                // Blender's -x way is Unity's +x.
                Moving(Named("DECO_ParkStop_glow_hwN_")),
                Moving(Named("DECO_ParkStop_glow_hwP_")));

            // The floor of the world: a big trigger far below (ParkingMode's own check puts a car back at center.y - 10).
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root.transform, false);
            kill.transform.position = ParkStopOrigin + Vector3.down * 30f;
            kill.layer = 2; // Ignore Raycast
            var killBox = kill.AddComponent<BoxCollider>();
            killBox.isTrigger = true;
            killBox.size = new Vector3(900f, 10f, 900f);

            string component = $"{typeof(ParkingMode).FullName}, {typeof(ParkingMode).Assembly.GetName().Name}";
            var links = new GameObject("MapLinks").AddComponent<MapLinks>();
            links.SetLinks(new List<MapLinks.Link>
            {
                new() { target = "GameSystems", component = component, field = "hall", values = new Object[] { hall } },
            });
            EditorUtility.SetDirty(links);

            ParkStopValidate(hall);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int bays = hall.Bays.Length, starts = hall.Starts.Length;
            SaveWithNetworkIds(scene, ParkStopPath);
            Debug.Log($"[CarParty] {ParkStopScene} built: {bays} bays, {starts} starts, {parked} parked trucks.");
        }

        // The bays and starts from their markers; one lamp a bay, unbatched (the hall view tints each with a property block).
        static void ParkStopHall(ParkingHallView hall)
        {
            var root = hall.transform;
            var lampMaterial = ParkStopMaterial("BayLamp", "Universal Render Pipeline/Lit", 2f, false);
            var bays = FindAllPrefixed(root, "MK_BAY_");
            var lamps = FindAllPrefixed(root, "DECO_ParkStopBayLamp_");
            if (bays.Length == 0 || bays.Length != lamps.Length)
                throw new System.InvalidOperationException($"ParkStop: {bays.Length} bays, {lamps.Length} lamps.");
            hall.Bays = new ParkingHallView.Bay[bays.Length];
            for (int i = 0; i < bays.Length; i++)
            {
                var renderer = lamps[i].GetComponent<Renderer>();
                renderer.sharedMaterial = lampMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(lamps[i].gameObject, 0);
                hall.Bays[i] = new ParkingHallView.Bay
                {
                    position = root.InverseTransformPoint(bays[i].position),
                    into = root.InverseTransformDirection(Vector3.ProjectOnPlane(bays[i].forward, Vector3.up).normalized),
                    indicators = new[] { renderer },
                };
            }
            var starts = FindAllPrefixed(root, "MK_SPAWN_");
            hall.Starts = starts.Select(s => new ParkingHallView.StartPose
            {
                position = root.InverseTransformPoint(s.position),
                forward = root.InverseTransformDirection(Vector3.ProjectOnPlane(s.forward, Vector3.up).normalized),
            }).ToArray();
            EditorUtility.SetDirty(hall);
        }

        // What keeps everyone in: a slab under the floor, the shell over the wall, a barrier in each truck gate, the sky lid.
        static void ParkStopCage(Transform root)
        {
            void Box(string name, Vector3 local, Vector3 size, bool seen = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = local;
                go.AddComponent<BoxCollider>().size = size;
                if (!seen) go.AddComponent<CameraPassThrough>();
            }

            // Top just under the mesh floor: it only ever matters to something that got through the mesh.
            Box("FloorSlab", new Vector3(0f, -2.03f, 0f), new Vector3(ParkStopHalfX * 2f + 2f, 4f, ParkStopHalfZ * 2f + 2f), seen: true);
            const float T = 2f, H = 40f;
            float y = H * 0.5f - 1f;
            Box("Shell +X", new Vector3(ParkStopHalfX + T * 0.5f, y, 0f), new Vector3(T, H, ParkStopHalfZ * 2f + T * 2f));
            Box("Shell -X", new Vector3(-ParkStopHalfX - T * 0.5f, y, 0f), new Vector3(T, H, ParkStopHalfZ * 2f + T * 2f));
            Box("Shell +Z", new Vector3(0f, y, ParkStopHalfZ + T * 0.5f), new Vector3(ParkStopHalfX * 2f, H, T));
            Box("Shell -Z", new Vector3(0f, y, -ParkStopHalfZ - T * 0.5f), new Vector3(ParkStopHalfX * 2f, H, T));
            // The cut corners (ParkStop.py CH = 12: wall from (84, 42) to (72, 54)): nobody lands in the triangle behind them.
            foreach (var (sx, sz) in new[] { (1f, 1f), (1f, -1f), (-1f, 1f), (-1f, -1f) })
            {
                var corner = new GameObject("Shell corner");
                corner.transform.SetParent(root, false);
                corner.transform.localPosition = new Vector3(sx * 79.2f, y, sz * 49.2f);
                corner.transform.localRotation = Quaternion.LookRotation(new Vector3(-sx, 0f, sz));
                corner.AddComponent<BoxCollider>().size = new Vector3(T, H, 19f);
                corner.AddComponent<CameraPassThrough>();
            }
            // The gaps the lane goes through, shut at the wall's line (cars only: kinematic trucks ignore static colliders).
            foreach (string gate in new[] { "MK_GATE_E", "MK_GATE_W" })
            {
                var marker = FindPrefixed(root, gate);
                Vector3 local = root.InverseTransformPoint(marker.position);
                Box("Gate barrier", new Vector3(local.x + Mathf.Sign(local.x) * 0.35f, 6f, local.z), new Vector3(0.7f, 12f, 7.2f));
            }
            // The ceiling ParkingHallView looks for by this name: without it the hall view would add its garage ceiling at 5.2 m.
            Box("CeilingCollision", new Vector3(0f, 26f, 0f), new Vector3(ParkStopHalfX * 2f + 4f, 2f, ParkStopHalfZ * 2f + 4f));
        }

        // A truck model under a body of its own (so whatever the importer gives the model stays relative to its heading).
        static GameObject ParkStopTruckShell(Transform root, string path, string name, Vector3 at, Quaternion heading)
        {
            var shell = new GameObject(name);
            shell.transform.SetParent(root, false);
            shell.transform.SetPositionAndRotation(at, heading);
            var model = InstantiatePrefixedModel(path, "Model", at);
            model.transform.SetParent(shell.transform, false);
            model.transform.localPosition = Vector3.zero;
            var box = shell.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 2f, 0f);
            box.size = new Vector3(3f, 4f, 16f);
            return shell;
        }

        static int ParkStopParkedTrucks(Transform root)
        {
            int count = 0;
            void Place(string prefix, string path)
            {
                foreach (var marker in FindAllPrefixed(root, prefix))
                {
                    var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
                    ParkStopTruckShell(root, path, "Parked truck", marker.position, Quaternion.LookRotation(forward));
                    count++;
                }
            }
            Place("MK_PARKED_", ParkStopTruckPath);
            Place("MK_PARKEDT_", ParkStopTankerPath);
            return count;
        }

        static ParkStopRig.Truck ParkStopMovingTruck(Transform root, string path, string name)
        {
            var marker = FindPrefixed(root, "MK_LANE_IN");
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
            var shell = ParkStopTruckShell(root, path, name, marker.position, Quaternion.LookRotation(forward));
            foreach (var t in shell.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            var body = shell.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            return new ParkStopRig.Truck
            {
                body = body,
                wheels = shell.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("_wheel_")).ToArray(),
            };
        }

        // A palette material of this map's: glowing (the palette as its emission map, so only bright cells shine), or plain
        // unlit for the sky; without a map at all for the bay lamps (whose colour is the hall view's property block).
        static Material ParkStopMaterial(string name, string shader, float emission, bool palette)
        {
            string path = $"{Root}/Art/Arenas/Palette_ParkStop_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != Shader.Find(shader)) m.shader = Shader.Find(shader);
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            if (palette) m.SetTexture("_BaseMap", map);
            m.SetColor("_BaseColor", Color.white);
            if (emission > 0f)
            {
                m.SetFloat("_Smoothness", 0.2f);
                m.EnableKeyword("_EMISSION");
                if (palette) m.SetTexture("_EmissionMap", map);
                m.SetColor("_EmissionColor", Color.white * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ParkStopLook(GameObject root)
        {
            var glow = ParkStopMaterial("Glow", "Universal Render Pipeline/Lit", 2.2f, true);
            var sky = ParkStopMaterial("Sky", "Universal Render Pipeline/Unlit", 0f, true);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool shines = n.StartsWith("DECO_ParkStop_glow_") || (n.StartsWith("DECO_ParkStopT") && n.EndsWith("_glow"));
                if (shines) r.sharedMaterial = glow;
                else if (n == "DECO_ParkStop_env_sky") r.sharedMaterial = sky;

                bool far = n.StartsWith("DECO_ParkStop_env_") || n == "DECO_ParkStop_highway" || n == "DECO_ParkStop_outside"
                           || n == "DECO_ParkStop_portals" || n == "DECO_ParkStop_paint" || n == "DECO_ParkStop_laneroad" || n == "DECO_ParkStop_lanepaint";
                if (shines || far) r.shadowCastingMode = ShadowCastingMode.Off;
                if (n == "DECO_ParkStop_env_sky" || n == "DECO_ParkStop_glow_sun")
                {
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }

            root.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Configure(ParkStopSun, new Color(1f, 0.6f, 0.36f), 1.3f,
                new Color(0.78f, 0.5f, 0.48f), 0.0008f, new Color(0.5f, 0.33f, 0.56f),
                new Color(0.42f, 0.36f, 0.64f), new Color(0.86f, 0.52f, 0.44f), new Color(0.2f, 0.18f, 0.26f), 0.95f);
        }

        // The masts' warm pools, the canopy's cold light, the diner's pink and the gates' red. Returns the gates' (the rig's).
        static Light[] ParkStopLights(Transform root)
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
            foreach (var m in FindAllPrefixed(root, "MK_LAMP_")) Point("Mast", m.position, new Color(1f, 0.8f, 0.55f), 26f, 28f);
            foreach (var m in FindAllPrefixed(root, "MK_CANOPY_")) Point("Canopy", m.position, new Color(0.78f, 0.88f, 1f), 18f, 22f);
            foreach (var m in FindAllPrefixed(root, "MK_NEON_")) Point("Diner neon", m.position, new Color(1f, 0.42f, 0.78f), 14f, 14f);
            return new[] { "MK_WARN_E", "MK_WARN_W" }
                .Select(n => Point("Gate warning", FindPrefixed(root, n).position, new Color(1f, 0.16f, 0.08f), 24f, 26f)).ToArray();
        }

        // The numbers once more, in the built scene: floor under every start and bay, the aisle open, nothing on the lane.
        static void ParkStopValidate(ParkingHallView hall)
        {
            Physics.SyncTransforms();
            var root = hall.transform;
            int problems = 0;
            void Bad(string what)
            {
                problems++;
                Debug.LogError("[CarParty] " + ParkStopScene + ": " + what);
            }
            foreach (var s in hall.Starts)
                if (!Physics.Raycast(root.TransformPoint(s.position) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"start {s.position} has no floor");
            foreach (var b in hall.Bays)
            {
                if (!Physics.Raycast(root.TransformPoint(b.position) + Vector3.up * 0.5f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore))
                    Bad($"bay {b.position} has no floor");
                if (Mathf.Abs(b.into.y) > 0.01f || b.into.sqrMagnitude < 0.9f) Bad($"bay {b.position} leans: {b.into}");
                // Its lamp stands at the bay's head: if not, the marker's forward is not what the model meant.
                Vector3 toLamp = root.InverseTransformPoint(b.indicators[0].transform.position) - b.position;
                if (Vector3.Dot(toLamp, b.into) < 2f) Bad($"bay {b.position} points away from its head: {b.into}");
            }
            if (problems == 0) Debug.Log($"[CarParty] {ParkStopScene}: starts and bays on the floor.");
        }

        /// <summary>
        /// The rest stop joins the mode's maps: ParkingMode's map list gets Map_Park_Stop at its end (the list starts with
        /// the single mapScene it had, the mall), and the scene goes into the build. For the integrator to call once the
        /// scene exists.
        /// </summary>
        public static void RegisterParkStop()
        {
            if (!File.Exists(ParkStopPath)) return;
            bool inBuild = EditorBuildSettings.scenes.Any(b => b.path == ParkStopPath && b.enabled);
            bool inMode = !File.Exists(PlaygroundScenePath) || File.ReadAllText(PlaygroundScenePath).Contains("- " + ParkStopScene);
            if (inBuild && inMode) return;
            var builds = EditorBuildSettings.scenes.ToList();
            var entry = builds.FirstOrDefault(b => b.path == ParkStopPath);
            if (entry == null) builds.Add(new EditorBuildSettingsScene(ParkStopPath, true));
            else entry.enabled = true;
            EditorBuildSettings.scenes = builds.ToArray();

            var playground = EditorSceneManager.OpenScene(PlaygroundScenePath, OpenSceneMode.Single);
            foreach (var root in playground.GetRootGameObjects())
            foreach (var mode in root.GetComponentsInChildren<ParkingMode>(true))
            {
                var so = new SerializedObject(mode);
                var scenes = so.FindProperty("mapScenes");
                var names = Enumerable.Range(0, scenes.arraySize).Select(i => scenes.GetArrayElementAtIndex(i).stringValue).ToList();
                string single = so.FindProperty("mapScene").stringValue;
                if (names.Count == 0 && !string.IsNullOrEmpty(single)) names.Add(single);
                if (names.Contains(ParkStopScene)) continue;
                names.Add(ParkStopScene);
                scenes.arraySize = names.Count;
                for (int i = 0; i < names.Count; i++) scenes.GetArrayElementAtIndex(i).stringValue = names[i];
                so.FindProperty("mapScene").stringValue = string.Empty;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(playground);
            EditorSceneManager.SaveScene(playground);
            Debug.Log($"[CarParty] Park Ustası plays {ParkStopScene} too.");
        }
    }
}
