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
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>PARK USTASI's Map_Park_Ferry: car-ferry terminal at dusk, built from ParkFerry.fbx with hall view, rig and map links</summary>
    public static partial class PrototypeBuilder
    {
        const int ParkFerryVersion = 2;
        public const string ParkFerryScene = "Map_Park_Ferry";
        const string ParkFerryModelPath = Root + "/Art/Arenas/ParkFerry.fbx";
        const string ParkFerryTugPath = Root + "/Art/Arenas/ParkFerryTug.fbx";
        const string ParkFerryTugTankPath = Root + "/Art/Arenas/ParkFerryTugTank.fbx";
        const string ParkFerryStampPrefix = "ParkFerry #";

        // ParkingMode.center: its fall check and every map work round it
        static readonly Vector3 ParkFerryOrigin = new(-1200f, 300f, 2400f);

        // ParkFerry.py RAMP_HALF, KERB_W
        const float ParkFerryRampHalf = 4.5f, ParkFerryKerb = 0.6f;

        // dusk: the sun low in the west, behind the container cranes
        static readonly Vector3 ParkFerrySun = new(7f, -73f, 0f);
        static readonly Color ParkFerrySky = new(0.1f, 0.14f, 0.36f);

        static string ParkFerryPath => $"{MapsFolder}/{ParkFerryScene}.unity";

        static string ParkFerryStamp()
        {
            string hash = "";
            foreach (var path in new[] { ParkFerryModelPath, ParkFerryTugPath, ParkFerryTugTankPath })
            {
                var bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                hash += System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            }
            return Hash128.Compute(hash + "|v" + ParkFerryVersion).ToString().Substring(0, 10);
        }

        /// <summary>Models present, scene missing or built from others / another version</summary>
        public static bool ParkFerryOutOfDate()
        {
            if (!File.Exists(ParkFerryModelPath) || !File.Exists(ParkFerryTugPath) || !File.Exists(ParkFerryTugTankPath)) return false;
            return !File.Exists(ParkFerryPath) || !File.ReadAllText(ParkFerryPath).Contains("m_Name: " + ParkFerryStampPrefix + ParkFerryStamp());
        }

        public static void BuildParkFerryIfOutOfDate()
        {
            if (!ParkFerryOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkFerryScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Feribot İskelesi")]
        public static void BuildParkFerry()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildParkFerryScene();
        }

        static void BuildParkFerryScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(ParkFerryModelPath, "ParkFerry", ParkFerryOrigin);
            new GameObject(ParkFerryStampPrefix + ParkFerryStamp());

            var hall = root.AddComponent<ParkingHallView>();
            ParkFerryHall(hall);
            ParkFerryCage(root.transform);
            var tugs = new[]
            {
                ParkFerryTugShell(root.transform, ParkFerryTugPath, "Terminal tractor"),
                ParkFerryTugShell(root.transform, ParkFerryTugTankPath, "Terminal tractor, tank"),
            };

            ParkFerryLook(root);
            ParkFerryLights(root.transform, out var warnLights, out var goLights, out var lighthouse);

            Transform Marker(string name) => FindPrefixed(root.transform, name);
            Transform[] Moving(Transform[] list)
            {
                foreach (var t in list)
                foreach (var child in t.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
                return list;
            }
            Renderer Lamps(string name) => Moving(FindAllPrefixed(root.transform, name)).Select(t => t.GetComponent<Renderer>()).FirstOrDefault();

            var rig = new GameObject("ParkFerryRig").AddComponent<ParkFerryRig>();
            rig.transform.SetParent(root.transform, false);
            rig.Configure(hall, tugs, Marker("MK_LANE_IN").position, Marker("MK_LANE_OUT").position,
                Marker("MK_RAMP_LO").position, Marker("MK_RAMP_HI").position, Marker("MK_GATE_S").position, Marker("MK_GATE_N").position,
                Lamps("DECO_ParkFerry_glow_warn"), Lamps("DECO_ParkFerry_glow_go"), warnLights, goLights,
                Moving(FindAllPrefixed(root.transform, "DECO_ParkFerry_spin_radar")).FirstOrDefault(),
                Moving(FindAllPrefixed(root.transform, "DECO_ParkFerry_spin_beam")).FirstOrDefault(),
                lighthouse, Moving(FindAllPrefixed(root.transform, "DECO_ParkFerry_bob_")));
            EditorUtility.SetDirty(rig);

            // floor of the world: big trigger far below
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root.transform, false);
            kill.transform.position = ParkFerryOrigin + Vector3.down * 30f;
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

            ParkFerryValidate(hall);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int bays = hall.Bays.Length, starts = hall.Starts.Length;
            AssetDatabase.SaveAssets();
            SaveWithNetworkIds(scene, ParkFerryPath);
            Debug.Log($"[CarParty] {ParkFerryScene} built: {bays} bays, {starts} starts.");
        }

        // bays and starts from markers, one unbatched lamp a bay
        static void ParkFerryHall(ParkingHallView hall)
        {
            var root = hall.transform;
            // white under the hall view's property block: its _BaseColor is the lamp's colour
            var lampMaterial = MapGlowMaterial("ParkFerry_BayLamp", 2.2f, 0f, Color.white);
            var bays = FindAllPrefixed(root, "MK_BAY_");
            var lamps = FindAllPrefixed(root, "DECO_ParkFerryBayLamp_");
            if (bays.Length == 0 || bays.Length != lamps.Length)
                throw new System.InvalidOperationException($"ParkFerry: {bays.Length} bays, {lamps.Length} lamps.");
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

        // keeps everyone in: slabs under quay and deck, a shell round both and along the ramp, sky lid
        // (the sea's edges have only a kerb and a rail to look at: the shell is their wall; it shuts the tractors' doors too, kinematic bodies ignore it)
        static void ParkFerryCage(Transform root)
        {
            void Box(string name, float x0, float x1, float y0, float y1, float z0, float z1, bool seen = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
                go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(x1 - x0), Mathf.Abs(y1 - y0), Mathf.Abs(z1 - z0));
                if (!seen) go.AddComponent<CameraPassThrough>();
            }
            Vector3 Local(string marker) => root.InverseTransformPoint(FindPrefixed(root, marker).position);

            // Unity x = Blender -x, z = -y: the quay's walled sides are +x (west) and +z (south), the sea is at -x and -z, the ferry beyond -z
            Vector3 qa = Local("MK_QUAY_A"), qb = Local("MK_QUAY_B"), da = Local("MK_DECK_A"), db = Local("MK_DECK_B");
            float qx0 = Mathf.Min(qa.x, qb.x), qx1 = Mathf.Max(qa.x, qb.x), qz0 = Mathf.Min(qa.z, qb.z), qz1 = Mathf.Max(qa.z, qb.z);
            float dx0 = Mathf.Min(da.x, db.x), dx1 = Mathf.Max(da.x, db.x), dz0 = Mathf.Min(da.z, db.z), dz1 = Mathf.Max(da.z, db.z);
            float deck = da.y;
            const float T = 2f, Low = -1f, High = 39f, R = ParkFerryRampHalf;

            // tops just under the mesh floors, only matter to what got through them
            Box("FloorSlab quay", qx0 - 1f, qx1 + 1f, -4.03f, -0.03f, qz0 - 1f, qz1 + 1f, seen: true);
            Box("FloorSlab deck", dx0 - 1f, dx1 + 1f, deck - 4.03f, deck - 0.03f, dz0 - 1f, dz1 + 1f, seen: true);

            // quay: walls' inner faces, the kerbs' inner faces at the sea
            float seaX = qx0 + ParkFerryKerb, seaZ = qz0 + ParkFerryKerb;
            Box("Shell west", qx1, qx1 + T, Low, High, qz0 - T, qz1 + T);
            Box("Shell south", qx0 - T, qx1 + T, Low, High, qz1, qz1 + T);
            Box("Shell east", seaX - T, seaX, Low, High, qz0 - T, qz1 + T);
            Box("Shell north A", R, qx1 + T, Low, High, seaZ - T, seaZ);
            Box("Shell north B", qx0 - T, -R, Low, High, seaZ - T, seaZ);
            // the ramp's sides, the stern beside it, the deck's bulwarks, the superstructure's wall
            Box("Shell ramp A", R, R + T, Low, High, dz1, seaZ);
            Box("Shell ramp B", -R - T, -R, Low, High, dz1, seaZ);
            Box("Shell stern A", R, dx1 + T, Low, High, dz1, dz1 + T);
            Box("Shell stern B", dx0 - T, -R, Low, High, dz1, dz1 + T);
            Box("Shell deck A", dx1, dx1 + T, Low, High, dz0 - T, dz1);
            Box("Shell deck B", dx0 - T, dx0, Low, High, dz0 - T, dz1);
            Box("Shell hold", dx0 - T, dx1 + T, Low, High, dz0 - T, dz0);
            // named so the hall view adds no 5.2 m garage ceiling
            Box("CeilingCollision", qx0 - T, qx1 + T, 25f, 27f, dz0 - T, qz1 + T);
        }

        // tractor and trailer are one kinematic body; the model under it so importer changes stay relative to heading
        static ParkFerryRig.Tug ParkFerryTugShell(Transform root, string path, string name)
        {
            var marker = FindPrefixed(root, "MK_LANE_IN");
            var forward = Vector3.ProjectOnPlane(marker.forward, Vector3.up).normalized;
            var shell = new GameObject(name);
            shell.transform.SetParent(root, false);
            shell.transform.SetPositionAndRotation(marker.position, Quaternion.LookRotation(forward));
            var model = InstantiatePrefixedModel(path, "Model", marker.position);
            model.transform.SetParent(shell.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // ParkFerry.py TUG_W, TUG_H, TUG_L
            var box = shell.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.95f, 0f);
            box.size = new Vector3(3f, 3.9f, 12.5f);
            foreach (var t in shell.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
            var body = shell.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var parts = shell.GetComponentsInChildren<Transform>(true);
            return new ParkFerryRig.Tug
            {
                body = body,
                wheels = parts.Where(t => t.name.Contains("_wheel_")).ToArray(),
                beacon = parts.Where(t => t.name.EndsWith("_beacon_glow")).Select(t => t.GetComponent<Renderer>()).FirstOrDefault(),
            };
        }

        // a shader of this map's own, or null (logged) when it is missing or does not compile: the caller then takes the project's nearest
        static Shader ParkFerryShader(string name)
        {
            var shader = Shader.Find(name);
            if (shader && !ShaderUtil.ShaderHasError(shader)) return shader;
            Debug.LogError($"[CarParty] {ParkFerryScene}: shader {name} is {(shader ? "broken" : "missing")}, falling back.");
            return null;
        }

        // wet concrete and paint, or the same shader dry of puddles for painted steel; the plain palette if the shader is out
        static Material ParkFerryWetMaterial(string file, bool steel)
        {
            if (!ParkFerryShader("CarParty/ParkFerry Wet")) return PaletteMaterial();
            var m = MapShaderMaterial(file, "CarParty/ParkFerry Wet");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", steel ? 0.52f : 0.3f);
            m.SetFloat("_Puddles", steel ? 0f : 0.5f);
            m.SetFloat("_Darken", steel ? 0.25f : 0.4f);
            m.SetFloat("_Wear", steel ? 0.1f : 0.18f);
            m.SetFloat("_Cracks", steel ? 0f : 0.3f);
            m.SetFloat("_Streaks", steel ? 0.45f : 0.3f);
            m.SetFloat("_Bump", steel ? 0f : 0.12f);
            return m;
        }

        static Material ParkFerryWaterMaterial()
        {
            Material m;
            if (ParkFerryShader("CarParty/ParkFerry Water"))
            {
                m = MapShaderMaterial("ParkFerry_Water", "CarParty/ParkFerry Water");
                m.SetTexture("_RippleNormal", FootballTex("Water_N", normal: true));
                m.SetTexture("_FoamNoise", FootballTex("Water_Foam", linear: true));
                m.SetFloat("_Reflection", 0.75f);
                m.SetFloat("_RippleSize", 7f);
                m.SetFloat("_RippleStrength", 0.42f);
                m.SetFloat("_LampGlint", 3f);
            }
            else
            {
                m = MapWaterMaterial("ParkFerry_WaterPlain", false);
                m.SetFloat("_VertexFoam", 0f);
            }
            // the mirror overhead bluer than the sky's own zenith: the basin stays indigo under the pink haze
            m.SetColor("_ShallowColor", new Color(0.16f, 0.42f, 0.5f));
            m.SetColor("_DeepColor", new Color(0.06f, 0.2f, 0.36f));
            m.SetColor("_SkyZenith", new Color(0.2f, 0.26f, 0.6f));
            return m;
        }

        // additive sheets with Football Beam's falloff (ParkFerry.py falloff_uv)
        static Material ParkFerryBeamMaterial(string file, Color colour)
        {
            var m = MapShaderMaterial(file, "CarParty/Football Beam");
            m.SetTexture("_MainTex", FootballTex("Beam", linear: true, clamp: true));
            m.SetColor("_Color", colour);
            return m;
        }

        static void ParkFerryLook(GameObject root)
        {
            var wet = ParkFerryWetMaterial("ParkFerry_Wet", false);
            var steel = ParkFerryWetMaterial("ParkFerry_Steel", true);
            var water = ParkFerryWaterMaterial();
            var glow = MapGlowMaterial("ParkFerry_Glow", 2.4f);
            var beam = ParkFerryBeamMaterial("ParkFerry_Beam", new Color(1.5f, 1.3f, 0.9f));
            var cone = ParkFerryBeamMaterial("ParkFerry_Cone", new Color(0.42f, 0.36f, 0.24f));
            // the ground a car is on, and what is painted or stood on it
            string[] ground =
            {
                "ROAD_ParkFerry_quay", "ROAD_ParkFerry_ramp", "ROAD_ParkFerry_deck", "DECO_ParkFerry_paint", "DECO_ParkFerry_deckpaint", "DECO_ParkFerry_ramppaint",
                "DECO_ParkFerry_drains", "DECO_ParkFerry_bayparts", "SOLID_ParkFerry_kerb", "SOLID_ParkFerry_isles", "SOLID_ParkFerry_walls", "SOLID_ParkFerryBooths",
                "DECO_ParkFerry_shedinside",
            };
            string[] decals = { "DECO_ParkFerry_paint", "DECO_ParkFerry_deckpaint", "DECO_ParkFerry_ramppaint", "DECO_ParkFerry_drains", "DECO_ParkFerry_ropes" };
            // far off: the palette as it is, no shadows of their own
            string[] far = { "DECO_ParkFerry_env_", "DECO_ParkFerry_cranes", "DECO_ParkFerry_harbour", "DECO_ParkFerry_yard", "DECO_ParkFerry_bob_" };
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("DECO_ParkFerryBayLamp_")) continue;
                bool shines = n.StartsWith("DECO_ParkFerry_glow_") || n.EndsWith("_glow");
                bool sheet = n.Contains("_beam");
                bool sea = n.StartsWith("WATER_");
                bool distant = far.Any(prefix => n.StartsWith(prefix));
                if (shines) r.sharedMaterial = glow;
                else if (n == "DECO_ParkFerry_spin_beam") r.sharedMaterial = beam;
                else if (sheet) r.sharedMaterial = cone;
                else if (sea) r.sharedMaterial = water;
                else if (ground.Contains(n)) r.sharedMaterial = wet;
                else if (!distant) r.sharedMaterial = steel;
                if (shines || sheet || sea || distant || decals.Contains(n)) r.shadowCastingMode = ShadowCastingMode.Off;
                if (sheet)
                {
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
            }

            root.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Sky(SkyStyle.Dusk).Configure(ParkFerrySun, new Color(1f, 0.55f, 0.38f), 1f,
                new Color(0.62f, 0.38f, 0.42f), 0.0012f, ParkFerrySky,
                new Color(0.3f, 0.3f, 0.55f), new Color(0.55f, 0.38f, 0.42f), new Color(0.12f, 0.12f, 0.2f), 0.9f);
        }

        // masts' warm pools, the deck's cold light, the terminal's amber, the lane's red and green (the rig's), the lighthouse's sweep (the rig turns it)
        static void ParkFerryLights(Transform root, out Light[] warn, out Light[] go, out Light lighthouse)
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
            var warm = new Color(1f, 0.8f, 0.55f);
            foreach (var m in FindAllPrefixed(root, "MK_LAMP_"))
            {
                // tall masts over the lot, short lanterns along the water
                bool tall = root.InverseTransformPoint(m.position).y > 6f;
                Point(tall ? "Mast" : "Lantern", m.position, warm, tall ? 32f : 14f, tall ? 60f : 18f);
            }
            foreach (var m in FindAllPrefixed(root, "MK_DECKLAMP_")) Point("Deck lamp", m.position, new Color(0.78f, 0.88f, 1f), 18f, 32f);
            foreach (var m in FindAllPrefixed(root, "MK_SHOP_")) Point("Terminal", m.position, new Color(1f, 0.7f, 0.4f), 16f, 20f);
            warn = FindAllPrefixed(root, "MK_WARN_").Select(m => Point("Lane warning", m.position, new Color(1f, 0.16f, 0.08f), 22f, 24f)).ToArray();
            go = FindAllPrefixed(root, "MK_GO_").Select(m => Point("Lane clear", m.position, new Color(0.25f, 1f, 0.45f), 16f, 12f)).ToArray();

            lighthouse = Point("Lighthouse", FindPrefixed(root, "MK_LIGHTHOUSE").position, new Color(1f, 0.92f, 0.7f), 320f, 5000f);
            lighthouse.type = LightType.Spot;
            lighthouse.spotAngle = 16f;
            lighthouse.innerSpotAngle = 8f;
            lighthouse.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
        }

        // numbers once more in the built scene: floor under starts and bays (the deck's at the deck's height), lamps at the bays' heads
        static void ParkFerryValidate(ParkingHallView hall)
        {
            Physics.SyncTransforms();
            var root = hall.transform;
            int problems = 0;
            void Bad(string what)
            {
                problems++;
                Debug.LogError("[CarParty] " + ParkFerryScene + ": " + what);
            }
            foreach (var s in hall.Starts)
                if (!Physics.Raycast(root.TransformPoint(s.position) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"start {s.position} has no floor");
            foreach (var b in hall.Bays)
            {
                if (!Physics.Raycast(root.TransformPoint(b.position) + Vector3.up * 0.5f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.TransformPoint(b.position).y) > 0.06f)
                    Bad($"bay {b.position} has no floor");
                if (Mathf.Abs(b.into.y) > 0.01f || b.into.sqrMagnitude < 0.9f) Bad($"bay {b.position} leans: {b.into}");
                // lamp stands at the bay's head, else the marker's forward is wrong
                Vector3 toLamp = root.InverseTransformPoint(b.indicators[0].transform.position) - b.position;
                if (Vector3.Dot(toLamp, b.into) < 2f) Bad($"bay {b.position} points away from its head: {b.into}");
            }
            // nothing of the cage where a car stands or parks
            foreach (var c in root.GetComponentsInChildren<BoxCollider>())
            {
                if (c.isTrigger || !c.name.StartsWith("Shell")) continue;
                foreach (var b in hall.Bays)
                    if (c.bounds.SqrDistance(root.TransformPoint(b.position) + Vector3.up) < 3.2f * 3.2f)
                        Bad($"bay {b.position} is within 3.2 m of {c.name}");
            }
            if (problems == 0) Debug.Log($"[CarParty] {ParkFerryScene}: starts and bays on the floor.");
        }

        /// <summary>Batch entry (-executeMethod): builds the scene whatever its stamp says</summary>
        public static void ParkFerryBatchBuild() => BuildParkFerryScene();

        /// <summary>
        /// Batch entry (-executeMethod, with the graphics device): the scene built if out of date, then three stills (overview, driver's height, the ramp with a
        /// tractor on it) under the map's own dusk as it is in play, into Recordings/ParkFerry. Nothing of it is saved.
        /// </summary>
        public static void ParkFerryBatchStills()
        {
            if (ParkFerryOutOfDate() || !File.Exists(ParkFerryPath)) BuildParkFerryScene();
            var scene = EditorSceneManager.OpenScene(ParkFerryPath, OpenSceneMode.Single);
            var air = scene.GetRootGameObjects().Select(g => g.GetComponent<DriftAtmosphere>()).FirstOrDefault(a => a);
            if (!air) throw new System.InvalidOperationException("ParkFerry: no atmosphere in the scene.");
            ParkFerryStillLight(air);
            ParkFerryStillState(air.transform);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "ParkFerry"));
            Directory.CreateDirectory(folder);
            // Blender (x, y, z) is Unity (-x, z, -y) from the origin
            static Vector3 At(float x, float y, float z) => ParkFerryOrigin + new Vector3(-x, z, -y);
            ParkFerryStill(Path.Combine(folder, "1_overview.png"), At(80f, -64f, 48f), At(-10f, 40f, 0f), 54f);
            ParkFerryStill(Path.Combine(folder, "2_driver.png"), At(2.2f, -31f, 1.8f), At(0f, 40f, 6f), 62f);
            ParkFerryStill(Path.Combine(folder, "3_ramp.png"), At(15f, 19.5f, 3f), At(-1f, 34f, 2.4f), 62f);
            Debug.Log($"[CarParty] {ParkFerryScene}: stills in {folder}.");
        }

        // what the rig and the mode would show mid-round: one tractor on the ramp under the red lamps, the bays' lamps red and a few green
        static void ParkFerryStillState(Transform root)
        {
            var hall = root.GetComponent<ParkingHallView>();
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < hall.Bays.Length; i++)
            {
                Color colour = i % 9 == 4 ? new Color(.04f, 1f, .18f) : new Color(1f, .035f, .015f);
                block.SetColor("_BaseColor", colour);
                foreach (var r in hall.Bays[i].indicators) r.SetPropertyBlock(block);
            }
            Vector3 low = FindPrefixed(root, "MK_RAMP_LO").position, high = FindPrefixed(root, "MK_RAMP_HI").position;
            var tugs = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < tugs.Length; i++)
            {
                if (i > 0) tugs[i].gameObject.SetActive(false);
                else tugs[i].transform.SetPositionAndRotation((low + high) * 0.5f, Quaternion.LookRotation(high - low, Vector3.up));
            }
            foreach (var r in FindAllPrefixed(root, "DECO_ParkFerry_glow_go")) r.gameObject.SetActive(false);
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.name == "Lane clear") l.enabled = false;
        }

        // the map's light as DriftAtmosphere and PartyAtmosphere put it up in play
        static void ParkFerryStillLight(DriftAtmosphere air)
        {
            var so = new SerializedObject(air);
            Vector3 angles = so.FindProperty("sunAngles").vector3Value;
            Color sunColour = so.FindProperty("sunColour").colorValue, fog = so.FindProperty("fogColour").colorValue, sky = so.FindProperty("skyColour").colorValue;
            float intensity = so.FindProperty("sunIntensity").floatValue, density = so.FindProperty("fogDensity").floatValue;
            var style = (SkyStyle)so.FindProperty("sky").enumValueIndex;

            var sun = new GameObject("StillSun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(angles);
            sun.color = sunColour;
            sun.intensity = intensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = density;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = so.FindProperty("ambientSky").colorValue;
            RenderSettings.ambientEquatorColor = so.FindProperty("ambientEquator").colorValue;
            RenderSettings.ambientGroundColor = so.FindProperty("ambientGround").colorValue;
            RenderSettings.ambientIntensity = so.FindProperty("ambientIntensity").floatValue;
            RenderSettings.reflectionIntensity = 1f;

            var shader = Shader.Find("CarParty/PartySkybox");
            if (shader)
            {
                var look = MapSky.Build(MapSky.Resolve(style, angles, sunColour, intensity, fog, density, sky), sky, fog, sunColour);
                var m = new Material(shader);
                m.SetColor("_ZenithColor", look.zenith);
                m.SetColor("_MidSkyColor", look.mid);
                m.SetColor("_HorizonColor", look.horizon);
                m.SetColor("_GroundColor", look.ground);
                m.SetColor("_SunColor", look.sun);
                m.SetColor("_CloudColor", look.cloudLit);
                m.SetColor("_CloudShadowColor", look.cloudShade);
                m.SetFloat("_CloudCoverage", look.clouds);
                m.SetFloat("_Stars", look.stars);
                m.SetFloat("_SunGlow", look.sunGlow);
                m.SetFloat("_SunDisc", look.sunDisc);
                m.SetFloat("_HorizonGlow", look.haze);
                RenderSettings.skybox = m;
            }
            // what the puddles mirror (in play the sky's own reflection, redone by PartyAtmosphere): haze at the horizon, the sky above, the dark below
            const int size = 16;
            var mirror = new Cubemap(size, TextureFormat.RGBA32, false);
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float up = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? -1f : 1f - 2f * (y + 0.5f) / size;
                    pixels[y * size + x] = up >= 0f ? Color.Lerp(fog, sky, Mathf.Sqrt(up)) : Color.Lerp(fog, new Color(0.08f, 0.08f, 0.12f), -up);
                }
                mirror.SetPixels(pixels, face);
            }
            mirror.Apply();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = mirror;
            DynamicGI.UpdateEnvironment();

            var volume = new GameObject("StillGrading").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.Neutral);
            var grade = profile.Add<ColorAdjustments>(true);
            grade.postExposure.Override(PartyAtmosphere.BaseExposure);
            grade.contrast.Override(PartyAtmosphere.BaseContrast);
            grade.saturation.Override(PartyAtmosphere.BaseSaturation);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(PartyAtmosphere.BloomThreshold);
            bloom.intensity.Override(PartyAtmosphere.BloomIntensity);
            bloom.scatter.Override(PartyAtmosphere.BloomScatter);
            bloom.clamp.Override(PartyAtmosphere.BloomClamp);
            bloom.highQualityFiltering.Override(true);
        }

        static void ParkFerryStill(string file, Vector3 from, Vector3 at, float fov)
        {
            const int Width = 960, Height = 540;
            var go = new GameObject("StillCamera") { tag = "MainCamera" };
            var camera = go.AddComponent<Camera>();
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 3000f;
            camera.clearFlags = RenderSettings.skybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = RenderSettings.fogColor;
            camera.allowHDR = true;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.stopNaN = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            File.WriteAllBytes(file, image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(go);
        }
    }
}
