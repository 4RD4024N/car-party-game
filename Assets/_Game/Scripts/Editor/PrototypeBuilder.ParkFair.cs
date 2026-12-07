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
    /// <summary>PARK USTASI's Map_Park_Fair: a fairground's car park at night, built from ParkFair.fbx with hall view, train rig and map links</summary>
    public static partial class PrototypeBuilder
    {
        const int ParkFairVersion = 1;
        public const string ParkFairScene = "Map_Park_Fair";
        const string ParkFairModelPath = Root + "/Art/Arenas/ParkFair.fbx";
        const string ParkFairLocoPath = Root + "/Art/Arenas/ParkFairLoco.fbx";
        const string ParkFairWagonPath = Root + "/Art/Arenas/ParkFairWagon.fbx";
        const string ParkFairStampPrefix = "ParkFair #";
        const int ParkFairWagons = 3;

        // ParkingMode.center: its fall check and every map work round it
        static readonly Vector3 ParkFairOrigin = new(-1200f, 300f, 2400f);

        // ParkFair.py: fence's inner face (FENCE_R cos(pi / FENCE_N)), its sides, the field's edge, the roads a run-over car is put on, carriage spacing
        const float ParkFairFence = 53.94f, ParkFairField = 57f, ParkFairInnerRoad = 16.6f, ParkFairOuterRoad = 43f, ParkFairPitch = 5.2f;
        const int ParkFairFenceSides = 32;
        // where the train stands in the saved scene (degrees round the track; the rig takes over in play)
        const float ParkFairTrainAt = -5f;

        // moonlight from behind the big wheel's shoulder
        static readonly Vector3 ParkFairMoon = new(40f, 150f, 0f);

        static string ParkFairPath => $"{MapsFolder}/{ParkFairScene}.unity";

        static string ParkFairStamp()
        {
            string hash = "";
            foreach (var path in new[] { ParkFairModelPath, ParkFairLocoPath, ParkFairWagonPath })
            {
                var bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                hash += System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            }
            return Hash128.Compute(hash + "|v" + ParkFairVersion).ToString().Substring(0, 10);
        }

        /// <summary>Models present, scene missing or built from others / another version</summary>
        public static bool ParkFairOutOfDate()
        {
            if (!File.Exists(ParkFairModelPath) || !File.Exists(ParkFairLocoPath) || !File.Exists(ParkFairWagonPath)) return false;
            return !File.Exists(ParkFairPath) || !File.ReadAllText(ParkFairPath).Contains("m_Name: " + ParkFairStampPrefix + ParkFairStamp());
        }

        public static void BuildParkFairIfOutOfDate()
        {
            if (!ParkFairOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkFairScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Lunapark")]
        public static void BuildParkFair()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildParkFairScene();
        }

        static void BuildParkFairScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(ParkFairModelPath, "ParkFair", ParkFairOrigin);
            new GameObject(ParkFairStampPrefix + ParkFairStamp());

            var hall = root.AddComponent<ParkingHallView>();
            ParkFairHall(hall);
            ParkFairCage(root.transform);

            Transform Marker(string name) => FindPrefixed(root.transform, name);
            Transform Exact(string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            Transform[] Named(string prefix) => FindAllPrefixed(root.transform, prefix);
            Transform[] Moving(IEnumerable<Transform> list)
            {
                var kept = list.Where(t => t).ToArray();
                foreach (var t in kept) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                return kept;
            }

            Vector3 centre = Marker("MK_TRACK_C").position, trackA = Marker("MK_TRACK_A").position, trackB = Marker("MK_TRACK_B").position;
            var train = ParkFairTrain(root.transform, centre, trackA, trackB);
            Vector3 hub = Marker("MK_WHEEL").position, carousel = Marker("MK_CAROUSEL").position;
            Vector3 axle = Vector3.ProjectOnPlane(Marker("MK_WHEEL").forward, Vector3.up).normalized;

            ParkFairLook(root, hub, axle, carousel);
            var warnLights = ParkFairLights(root.transform);

            var rig = new GameObject("ParkFairRig").AddComponent<ParkFairRig>();
            rig.transform.SetParent(root.transform, false);
            rig.Configure(hall, train, centre, trackA, trackB,
                Named("MK_CROSS_").Select(t => t.position).ToArray(),
                Moving(Named("DECO_ParkFair_glow_warn_")).Select(t => t.GetComponent<Renderer>()).ToArray(),
                warnLights, ParkFairInnerRoad, ParkFairOuterRoad,
                Moving(new[] { Exact("DECO_ParkFair_wheel"), Exact("DECO_ParkFair_bulbs_wheel") }),
                Moving(Named("DECO_ParkFair_gondola_")), hub, axle,
                Moving(new[] { Exact("DECO_ParkFair_carousel"), Exact("DECO_ParkFair_cloth_carousel"), Exact("DECO_ParkFair_bulbs_carousel") }),
                carousel);
            EditorUtility.SetDirty(rig);

            // floor of the world: big trigger far below
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root.transform, false);
            kill.transform.position = ParkFairOrigin + Vector3.down * 30f;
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

            ParkFairValidate(hall);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int bays = hall.Bays.Length, starts = hall.Starts.Length;
            SaveWithNetworkIds(scene, ParkFairPath);
            Debug.Log($"[CarParty] {ParkFairScene} built: {bays} bays, {starts} starts, a train of {train.Length}.");
        }

        // bays and starts from markers, one unbatched lamp a bay
        static void ParkFairHall(ParkingHallView hall)
        {
            var root = hall.transform;
            var lampMaterial = ParkFairLampMaterial();
            var bays = FindAllPrefixed(root, "MK_BAY_");
            var lamps = FindAllPrefixed(root, "DECO_ParkFairBayLamp_");
            if (bays.Length == 0 || bays.Length != lamps.Length)
                throw new System.InvalidOperationException($"ParkFair: {bays.Length} bays, {lamps.Length} lamps.");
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

        // keeps everyone in: floor slab, a shell behind every side of the fence, sky lid
        static void ParkFairCage(Transform root)
        {
            GameObject Box(string name, Vector3 local, Vector3 size, bool seen = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = local;
                go.AddComponent<BoxCollider>().size = size;
                if (!seen) go.AddComponent<CameraPassThrough>();
                return go;
            }

            // top just under the mesh floor, only matters to what got through it
            Box("FloorSlab", new Vector3(0f, -2.03f, 0f), new Vector3(ParkFairField * 2f + 2f, 4f, ParkFairField * 2f + 2f), seen: true);
            const float T = 2f, H = 40f;
            float side = 2f * ParkFairFence * Mathf.Tan(Mathf.PI / ParkFairFenceSides) + 1.2f;
            for (int k = 0; k < ParkFairFenceSides; k++)
            {
                // sides lie across every 11.25 degrees from the east: the same set mirrored, so Blender's handedness does not matter
                float a = k * 2f * Mathf.PI / ParkFairFenceSides;
                var outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var shell = Box("Shell", outward * (ParkFairFence + 0.05f + T * 0.5f) + Vector3.up * (H * 0.5f - 1f), new Vector3(side, H, T));
                shell.transform.localRotation = Quaternion.LookRotation(outward);
            }
            // named so the hall view adds no 5.2 m garage ceiling
            Box("CeilingCollision", new Vector3(0f, 26f, 0f), new Vector3(ParkFairField * 2f + 4f, 2f, ParkFairField * 2f + 4f));
        }

        // engine and carriages, each a kinematic body with its model under it, standing round the track from ParkFairTrainAt back
        static ParkFairRig.Car[] ParkFairTrain(Transform root, Vector3 centre, Vector3 trackA, Vector3 trackB)
        {
            float radius = (trackA - centre).magnitude;
            Vector3 u = (trackA - centre) / radius, v = (trackB - centre).normalized;
            var cars = new ParkFairRig.Car[1 + ParkFairWagons];
            for (int i = 0; i < cars.Length; i++)
            {
                float angle = ParkFairTrainAt * Mathf.Deg2Rad - i * ParkFairPitch / radius;
                Vector3 at = centre + (u * Mathf.Cos(angle) + v * Mathf.Sin(angle)) * radius;
                var heading = Quaternion.LookRotation(v * Mathf.Cos(angle) - u * Mathf.Sin(angle), Vector3.up);
                var shell = new GameObject(i == 0 ? "Train engine" : $"Train carriage {i}");
                shell.transform.SetParent(root, false);
                shell.transform.SetPositionAndRotation(at, heading);
                var model = InstantiatePrefixedModel(i == 0 ? ParkFairLocoPath : ParkFairWagonPath, "Model", at);
                model.transform.SetParent(shell.transform, false);
                model.transform.localPosition = Vector3.zero;
                var box = shell.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.5f, 0f);
                box.size = new Vector3(2.2f, 3f, 4.6f);
                foreach (var t in shell.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                var body = shell.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                cars[i] = new ParkFairRig.Car
                {
                    body = body,
                    wheels = shell.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("_wheel_")).ToArray(),
                };
            }
            return cars;
        }

        // bay lamp: plain lit and glowing, the hall view colours it by property block
        static Material ParkFairLampMaterial()
        {
            const string path = Root + "/Art/Arenas/Palette_ParkFair_BayLamp.mat";
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.2f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // CarParty/ParkFair Bulbs: where its wave starts, what it turns about, how it runs
        static Material ParkFairBulbs(string name, float glow, Vector3 centre, Vector3 axis, float radial, float swirl, float speed, float duty, float dim)
        {
            var m = MapShaderMaterial("ParkFair_Bulbs" + name, "CarParty/ParkFair Bulbs");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Glow", glow);
            m.SetVector("_Centre", centre);
            m.SetVector("_Axis", axis);
            m.SetFloat("_Radial", radial);
            m.SetFloat("_Swirl", swirl);
            m.SetFloat("_Speed", speed);
            m.SetFloat("_Duty", duty);
            m.SetFloat("_Dim", dim);
            return m;
        }

        static Material ParkFairCloth(string name, float innerGlow)
        {
            var m = MapShaderMaterial("ParkFair_Cloth" + name, "CarParty/ParkFair Cloth");
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_InnerGlow", innerGlow);
            return m;
        }

        static void ParkFairLook(GameObject root, Vector3 hub, Vector3 axle, Vector3 carousel)
        {
            var ground = MapShaderMaterial("ParkFair_Ground", "CarParty/ParkFair Ground");
            ground.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath));
            ground.SetColor("_BaseColor", Color.white);
            var glow = MapGlowMaterial("Palette_ParkFair_Glow", 2.2f);
            var cloth = ParkFairCloth("", 0.5f);
            var clothFar = ParkFairCloth("Far", 0.85f);
            Vector3 mast = ParkFairOrigin + Vector3.up * 12.5f, star = ParkFairOrigin + new Vector3(0f, 6.05f, -52.9f);
            var bulbs = new Dictionary<string, Material>
            {
                // out from the mast along the strings; round the fence; out along the spokes and round the rim; round the canopy; out from the gate's star
                ["strings"] = ParkFairBulbs("Strings", 5f, mast, Vector3.up, 0.085f, 0f, 0.45f, 0.5f, 0.3f),
                ["fence"] = ParkFairBulbs("Fence", 3.8f, ParkFairOrigin, Vector3.up, 0f, 16f, 0.5f, 0.6f, 0.45f),
                ["wheel"] = ParkFairBulbs("Wheel", 5f, hub, axle, 0.07f, 3f, 0.4f, 0.5f, 0.2f),
                ["carousel"] = ParkFairBulbs("Carousel", 4.5f, carousel, Vector3.up, 0f, 4f, 0.8f, 0.5f, 0.25f),
                ["gate"] = ParkFairBulbs("Gate", 4.5f, star, Vector3.back, 0.22f, 0f, 0.7f, 0.5f, 0.25f),
                ["coaster"] = ParkFairBulbs("Coaster", 4.5f, ParkFairOrigin, Vector3.up, 0f, 24f, 0.6f, 0.45f, 0.2f),
            };

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                bool shines = n.StartsWith("DECO_ParkFair_glow_") || n.EndsWith("_glow");
                bool lamps = n.StartsWith("DECO_ParkFair_bulbs_");
                bool tent = n.StartsWith("DECO_ParkFair_cloth_") || n.EndsWith("_cloth");
                if (n == "ROAD_ParkFair_floor") r.sharedMaterial = ground;
                else if (shines) r.sharedMaterial = glow;
                else if (lamps) r.sharedMaterial = bulbs.TryGetValue(n.Substring("DECO_ParkFair_bulbs_".Length), out var m) ? m : bulbs["strings"];
                else if (tent) r.sharedMaterial = n is "DECO_ParkFair_cloth_tents" or "DECO_ParkFair_cloth_carousel" ? clothFar : cloth;

                bool flat = n is "DECO_ParkFair_paint" or "DECO_ParkFair_edging" or "DECO_ParkFair_track" or "DECO_ParkFair_crossings";
                bool far = n.StartsWith("DECO_ParkFair_env_") || n is "DECO_ParkFair_outside" or "DECO_ParkFair_wires" or "DECO_ParkFair_bunting";
                if (shines || lamps || flat || far) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // clear night after rain: a faint blue moon, violet haze, the fair's own lamps do the rest
            root.AddComponent<DriftAtmosphere>().Within(650f).ClearToSky().Sky(SkyStyle.Night).Configure(ParkFairMoon, new Color(0.56f, 0.64f, 1f), 0.32f,
                new Color(0.045f, 0.04f, 0.095f), 0.0019f, new Color(0.02f, 0.028f, 0.085f),
                new Color(0.21f, 0.25f, 0.46f), new Color(0.25f, 0.21f, 0.34f), new Color(0.1f, 0.09f, 0.15f), 1f);
        }

        // lanterns' warm pools, the strings' and the fence's softer light, coloured light off the booths and rides; returns the crossings' red (the rig's)
        static Light[] ParkFairLights(Transform root)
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
            foreach (var m in FindAllPrefixed(root, "MK_LAMP_")) Point("Lantern", m.position, new Color(1f, 0.78f, 0.5f), 24f, 55f);
            foreach (var m in FindAllPrefixed(root, "MK_STRING_")) Point("String", m.position, new Color(1f, 0.85f, 0.62f), 20f, 32f);
            foreach (var m in FindAllPrefixed(root, "MK_FENCE_")) Point("Fence globe", m.position, new Color(1f, 0.8f, 0.55f), 16f, 22f);
            foreach (var m in FindAllPrefixed(root, "MK_GOLD_")) Point("Gold", m.position, new Color(1f, 0.72f, 0.35f), 22f, 50f);
            foreach (var m in FindAllPrefixed(root, "MK_PINK_")) Point("Pink", m.position, new Color(1f, 0.3f, 0.7f), 20f, 40f);
            foreach (var m in FindAllPrefixed(root, "MK_CYAN_")) Point("Cyan", m.position, new Color(0.3f, 0.9f, 1f), 20f, 40f);
            return FindAllPrefixed(root, "MK_WARN_")
                .Select(m => Point("Crossing warning", m.position, new Color(1f, 0.16f, 0.08f), 18f, 24f)).ToArray();
        }

        // numbers once more in the built scene: floor under starts and bays, lamps at the bays' heads, nothing but the train on the track
        static void ParkFairValidate(ParkingHallView hall)
        {
            Physics.SyncTransforms();
            var root = hall.transform;
            int problems = 0;
            void Bad(string what)
            {
                problems++;
                Debug.LogError("[CarParty] " + ParkFairScene + ": " + what);
            }
            foreach (var s in hall.Starts)
                if (!Physics.Raycast(root.TransformPoint(s.position) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"start {s.position} has no floor");
            foreach (var b in hall.Bays)
            {
                if (!Physics.Raycast(root.TransformPoint(b.position) + Vector3.up * 0.5f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"bay {b.position} has no floor");
                if (Mathf.Abs(b.into.y) > 0.01f || b.into.sqrMagnitude < 0.9f) Bad($"bay {b.position} leans: {b.into}");
                // lamp stands at the bay's head, else the marker's forward is wrong
                Vector3 toLamp = root.InverseTransformPoint(b.indicators[0].transform.position) - b.position;
                if (Vector3.Dot(toLamp, b.into) < 2f) Bad($"bay {b.position} points away from its head: {b.into}");
            }
            if (problems == 0) Debug.Log($"[CarParty] {ParkFairScene}: starts and bays on the floor.");
        }

        /// <summary>Batch entry (-executeMethod): builds the scene whatever its stamp says</summary>
        public static void ParkFairBatchBuild() => BuildParkFairScene();

        /// <summary>
        /// Batch entry (-executeMethod, with the graphics device): the scene built if out of date, then three stills (overview, driver's height, the crossing)
        /// under the map's own night as it is in play, into Recordings/ParkFair. Nothing of it is saved.
        /// </summary>
        public static void ParkFairBatchStills()
        {
            if (ParkFairOutOfDate() || !File.Exists(ParkFairPath)) BuildParkFairScene();
            var scene = EditorSceneManager.OpenScene(ParkFairPath, OpenSceneMode.Single);
            var air = scene.GetRootGameObjects().Select(g => g.GetComponent<DriftAtmosphere>()).FirstOrDefault(a => a);
            if (!air) throw new System.InvalidOperationException("ParkFair: no atmosphere in the scene.");
            ParkFairStillLight(air);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings", "ParkFair"));
            Directory.CreateDirectory(folder);
            // Blender (x, y, z) is Unity (-x, z, -y) from the origin
            static Vector3 At(float x, float y, float z) => ParkFairOrigin + new Vector3(-x, z, -y);
            ParkFairStill(Path.Combine(folder, "1_overview.png"), At(0f, -98f, 50f), At(0f, 6f, 4f), 52f);
            ParkFairStill(Path.Combine(folder, "2_driver.png"), At(12f, -45f, 1.9f), At(0f, 20f, 10f), 62f);
            ParkFairStill(Path.Combine(folder, "3_crossing.png"), At(16f, -6f, 2.4f), At(31f, -3.5f, 1.8f), 58f);
            Debug.Log($"[CarParty] {ParkFairScene}: stills in {folder}.");
        }

        // the map's light as DriftAtmosphere and PartyAtmosphere put it up in play (ShaderShots does the same for its shots)
        static void ParkFairStillLight(DriftAtmosphere air)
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

        static void ParkFairStill(string file, Vector3 from, Vector3 at, float fov)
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
