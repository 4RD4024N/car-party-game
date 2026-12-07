using System.Collections.Generic;
using System.IO;
using System.Linq;
using CarParty.Cameras;
using CarParty.Core;
using CarParty.Fx;
using CarParty.Modes;
using CarParty.Surfaces;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.EditorTools
{
    /// <summary>
    /// PARK USTASI's Map_Park_Ski: a ski resort's car park on a clear cold day, built from ParkSki.fbx with hall view, rig and map links.
    /// Two ploughed terraces joined by a ramp; black ice lies in patches (their own DriveSurface), the chairlift runs overhead off the round clock.
    /// </summary>
    public static partial class PrototypeBuilder
    {
        const int ParkSkiVersion = 1;
        public const string ParkSkiScene = "Map_Park_Ski";
        const string ParkSkiModelPath = Root + "/Art/Arenas/ParkSki.fbx";
        const string ParkSkiChairPath = Root + "/Art/Arenas/ParkSkiChair.fbx";
        const string ParkSkiStampPrefix = "ParkSki #";

        // ParkingMode.center: its fall check and every map work round it
        static readonly Vector3 ParkSkiOrigin = new(-1200f, 300f, 2400f);

        // ParkSki.py: XL, XU (half widths of the lower and upper terrace), Y0, YS, Y1, H, the ramp's cut, the edge's thickness
        // Unity x = Blender -x, z = -y: the lower terrace is the +z half
        const float ParkSkiLowerX = 68.8f, ParkSkiUpperX = 60.8f, ParkSkiSouthZ = 50.8f, ParkSkiStepZ = -2f, ParkSkiNorthZ = -52.8f;
        const float ParkSkiRise = 2.4f, ParkSkiRampHalf = 8f, ParkSkiRampTopZ = -16f;

        // metres of cable between chairs
        const float ParkSkiChairGap = 24f;

        // a low winter sun from beside the lodge: long blue shadows across the lot
        static readonly Vector3 ParkSkiSun = new(28f, -128f, 0f);
        static readonly Color ParkSkiSunColour = new(1f, 0.95f, 0.86f);
        const float ParkSkiSunIntensity = 1.2f, ParkSkiFogDensity = 0.001f;
        static readonly Color ParkSkiFog = new(0.8f, 0.88f, 0.97f), ParkSkiSky = new(0.22f, 0.46f, 0.86f);
        static readonly Color ParkSkiAmbientSky = new(0.55f, 0.72f, 1f), ParkSkiAmbientEquator = new(0.78f, 0.85f, 0.95f), ParkSkiAmbientGround = new(0.55f, 0.62f, 0.78f);

        static string ParkSkiPath => $"{MapsFolder}/{ParkSkiScene}.unity";

        static string ParkSkiStamp()
        {
            string hash = "";
            foreach (var path in new[] { ParkSkiModelPath, ParkSkiChairPath })
            {
                var bytes = File.Exists(path) ? File.ReadAllBytes(path) : new byte[0];
                hash += System.Convert.ToBase64String(System.Security.Cryptography.MD5.Create().ComputeHash(bytes));
            }
            return Hash128.Compute(hash + "|v" + ParkSkiVersion).ToString().Substring(0, 10);
        }

        /// <summary>Models present, scene missing or built from others / another version</summary>
        public static bool ParkSkiOutOfDate()
        {
            if (!File.Exists(ParkSkiModelPath) || !File.Exists(ParkSkiChairPath)) return false;
            return !File.Exists(ParkSkiPath) || !File.ReadAllText(ParkSkiPath).Contains("m_Name: " + ParkSkiStampPrefix + ParkSkiStamp());
        }

        public static void BuildParkSkiIfOutOfDate()
        {
            if (!ParkSkiOutOfDate()) return;
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                BuildParkSkiScene();
            }
            finally
            {
                setup = setup.Where(s => File.Exists(s.path)).ToArray();
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [MenuItem("Car Party/Maps/Parking/Rebuild Kayak Merkezi")]
        public static void BuildParkSki()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildParkSkiScene();
        }

        /// <summary>Command line: builds the scene and renders its stills into PARKSKI_SHOTS (or Recordings/ParkSki)</summary>
        public static void ParkSkiBatchLook()
        {
            BuildParkSkiScene();
            string folder = System.Environment.GetEnvironmentVariable("PARKSKI_SHOTS");
            if (string.IsNullOrEmpty(folder)) folder = "Recordings/ParkSki";
            ParkSkiStills(folder);
        }

        static void BuildParkSkiScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = InstantiatePrefixedModel(ParkSkiModelPath, "ParkSki", ParkSkiOrigin);
            new GameObject(ParkSkiStampPrefix + ParkSkiStamp());

            var hall = root.AddComponent<ParkingHallView>();
            ParkSkiHall(hall);
            ParkSkiCage(root.transform);
            int chairs = ParkSkiLift(root.transform, hall);
            ParkSkiLook(root);
            int patches = ParkSkiIce(root.transform);
            ParkSkiAir(root.transform);
            ParkSkiGrade(root.transform);

            // floor of the world: big trigger far below
            var kill = new GameObject("KillVolume");
            kill.transform.SetParent(root.transform, false);
            kill.transform.position = ParkSkiOrigin + Vector3.down * 30f;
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

            ParkSkiValidate(hall, patches);
            if (!AssetDatabase.IsValidFolder(MapsFolder)) AssetDatabase.CreateFolder(Root + "/Scenes", "Maps");
            int bays = hall.Bays.Length, starts = hall.Starts.Length;
            AssetDatabase.SaveAssets();
            SaveWithNetworkIds(scene, ParkSkiPath);
            Debug.Log($"[CarParty] {ParkSkiScene} built: {bays} bays, {starts} starts, {patches} ice patches, {chairs} chairs.");
        }

        // bays and starts from markers, one unbatched lamp a bay
        static void ParkSkiHall(ParkingHallView hall)
        {
            var root = hall.transform;
            var lampMaterial = MapShaderMaterial("Palette_ParkSki_BayLamp", "Universal Render Pipeline/Lit");
            lampMaterial.SetColor("_BaseColor", Color.white);
            lampMaterial.SetFloat("_Smoothness", 0.2f);
            lampMaterial.EnableKeyword("_EMISSION");
            lampMaterial.SetColor("_EmissionColor", Color.white * 2f);
            lampMaterial.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;

            var bays = FindAllPrefixed(root, "MK_BAY_");
            var lamps = FindAllPrefixed(root, "DECO_ParkSkiBayLamp_");
            if (bays.Length == 0 || bays.Length != lamps.Length)
                throw new System.InvalidOperationException($"ParkSki: {bays.Length} bays, {lamps.Length} lamps.");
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

        // keeps everyone in: slabs under both terraces (none in the ramp's cut), a shell round the stepped outline, sky lid
        static void ParkSkiCage(Transform root)
        {
            void Box(string name, float x0, float x1, float y0, float y1, float z0, float z1, bool seen = false)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
                go.AddComponent<BoxCollider>().size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
                if (!seen) go.AddComponent<CameraPassThrough>();
            }

            // tops just under the mesh floors, only matter to what got through them
            float lx = ParkSkiLowerX, ux = ParkSkiUpperX, top = ParkSkiRise - 0.03f;
            Box("FloorSlab lower", -lx, lx, -4.03f, -0.03f, ParkSkiStepZ, ParkSkiSouthZ, seen: true);
            Box("FloorSlab upper", -ux, ux, top - 4f, top, ParkSkiNorthZ, ParkSkiRampTopZ, seen: true);
            Box("FloorSlab upper +X", ParkSkiRampHalf, ux, top - 4f, top, ParkSkiRampTopZ, ParkSkiStepZ, seen: true);
            Box("FloorSlab upper -X", -ux, -ParkSkiRampHalf, top - 4f, top, ParkSkiRampTopZ, ParkSkiStepZ, seen: true);

            const float T = 2f, Lo = -1f, Hi = 39f;
            Box("Shell +Z", -lx - T, lx + T, Lo, Hi, ParkSkiSouthZ, ParkSkiSouthZ + T);
            Box("Shell -Z", -ux - T, ux + T, Lo, Hi, ParkSkiNorthZ - T, ParkSkiNorthZ);
            foreach (float s in new[] { 1f, -1f })
            {
                string side = s > 0f ? "+X" : "-X";
                float Lower(float d) => s * (lx + d);
                float Upper(float d) => s * (ux + d);
                // the lower terrace's sides, the notch where the upper one is narrower, the upper one's sides
                Box("Shell lower " + side, Mathf.Min(Lower(0f), Lower(T)), Mathf.Max(Lower(0f), Lower(T)), Lo, Hi, ParkSkiStepZ - 0.8f, ParkSkiSouthZ);
                Box("Shell step " + side, Mathf.Min(Upper(0f), Lower(T)), Mathf.Max(Upper(0f), Lower(T)), Lo, Hi, ParkSkiStepZ - 0.8f - T, ParkSkiStepZ - 0.8f);
                Box("Shell upper " + side, Mathf.Min(Upper(0f), Upper(T)), Mathf.Max(Upper(0f), Upper(T)), Lo, Hi, ParkSkiNorthZ, ParkSkiStepZ - 0.8f - T);
            }
            // named so the hall view adds no 5.2 m garage ceiling
            Box("CeilingCollision", -lx - T, lx + T, 27f, 29f, ParkSkiNorthZ - T, ParkSkiSouthZ + T);
        }

        // the chairs on their carriers along the cable's loop (MK_LIFT_), and the rig that moves them
        static int ParkSkiLift(Transform root, ParkingHallView hall)
        {
            var corners = FindAllPrefixed(root, "MK_LIFT_").Select(m => root.InverseTransformPoint(m.position)).ToArray();
            if (corners.Length < 3) throw new System.InvalidOperationException($"ParkSki: {corners.Length} lift markers.");
            float total = 0f;
            for (int i = 0; i < corners.Length; i++) total += Vector3.Distance(corners[i], corners[(i + 1) % corners.Length]);

            var line = new GameObject("Chairlift").transform;
            line.SetParent(root, false);
            var carriers = new Transform[Mathf.Max(1, Mathf.RoundToInt(total / ParkSkiChairGap))];
            for (int i = 0; i < carriers.Length; i++)
            {
                var carrier = new GameObject($"Chair {i + 1:00}").transform;
                carrier.SetParent(line, false);
                var model = InstantiatePrefixedModel(ParkSkiChairPath, "Model", root.position);
                model.transform.SetParent(carrier, false);
                model.transform.localPosition = Vector3.zero;
                foreach (var t in carrier.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                carriers[i] = carrier;
            }

            var crowns = FindAllPrefixed(root, "DECO_ParkSki_crown_");
            foreach (var crown in crowns)
            foreach (var t in crown.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            var rig = new GameObject("ParkSkiRig").AddComponent<ParkSkiRig>();
            rig.transform.SetParent(root, false);
            rig.Configure(hall, carriers, corners, crowns);
            rig.Place(0.0);
            EditorUtility.SetDirty(rig);
            return carriers.Length;
        }

        // snow, wet asphalt, ice and lit glass by name; what is far or flat throws no shadow
        static void ParkSkiLook(GameObject root)
        {
            var palette = AssetDatabase.LoadAssetAtPath<Texture2D>(CityPalettePath);
            Material Own(string file, string shader)
            {
                var m = MapShaderMaterial(file, shader);
                m.SetTexture("_BaseMap", palette);
                m.SetColor("_BaseColor", Color.white);
                return m;
            }
            var snow = Own("Palette_ParkSki_Snow", "CarParty/ParkSki Snow");
            // the land and the peaks: broad swells, no grit, glints seen from afar
            var snowFar = Own("Palette_ParkSki_SnowFar", "CarParty/ParkSki Snow");
            snowFar.SetFloat("_Grit", 0f);
            snowFar.SetFloat("_Drift", 0.8f);
            snowFar.SetFloat("_DriftSize", 22f);
            snowFar.SetFloat("_Sparkle", 1.2f);
            snowFar.SetFloat("_SparkleSize", 0.12f);
            snowFar.SetFloat("_SparkleFar", 120f);
            var asphalt = Own("Palette_ParkSki_Asphalt", "CarParty/ParkSki Asphalt");
            asphalt.SetFloat("_DrySmoothness", 0.28f);
            asphalt.SetFloat("_DampSmoothness", 0.42f);
            asphalt.SetFloat("_WetSmoothness", 0.84f);
            asphalt.SetFloat("_Puddles", 0.8f);
            // black ice: thin, dark and mirror-smooth, fine cracks, frost at its edges
            var ice = MapIceMaterial("Palette_ParkSki_Ice", new Color(0.6f, 0.75f, 0.9f));
            ice.SetColor("_DeepColor", new Color(0.05f, 0.12f, 0.2f));
            ice.SetFloat("_Look", 0.8f);
            ice.SetFloat("_Smoothness", 0.94f);
            ice.SetFloat("_CrackSize", 1.7f);
            ice.SetFloat("_Cracks", 0.4f);
            ice.SetFloat("_CrackDepth", 0.08f);
            ice.SetFloat("_Frost", 0.4f);
            ice.SetFloat("_FrostSize", 4f);
            ice.SetFloat("_Runs", 0f);
            ice.SetFloat("_Backlight", 0.15f);
            var glow = MapGlowMaterial("Palette_ParkSki_Glow", 2.4f, 0.04f);

            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                if (n.StartsWith("DECO_ParkSkiBayLamp_")) continue;
                bool land = n == "DECO_ParkSki_snow_terrain" || n == "DECO_ParkSki_snow_peaks";
                bool shines = n.Contains("_glow_");
                bool frozen = n.StartsWith("ROAD_ParkSki_ice_");
                if (shines) r.sharedMaterial = glow;
                else if (frozen) r.sharedMaterial = ice;
                else if (land) r.sharedMaterial = snowFar;
                else if (n.Contains("_snow_")) r.sharedMaterial = snow;
                else if (n == "ROAD_ParkSki_asphalt" || n == "DECO_ParkSki_env_road") r.sharedMaterial = asphalt;

                bool flat = n == "DECO_ParkSki_paint" || n == "DECO_ParkSki_icepaint" || n == "DECO_ParkSki_snow_patches";
                if (shines || frozen || land || flat || n.Contains("_env_")) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            root.AddComponent<DriftAtmosphere>().Within(1100f).ClearToSky().Sky(SkyStyle.Day).Configure(ParkSkiSun, ParkSkiSunColour, ParkSkiSunIntensity,
                ParkSkiFog, ParkSkiFogDensity, ParkSkiSky, ParkSkiAmbientSky, ParkSkiAmbientEquator, ParkSkiAmbientGround, 1f);
        }

        // the patches' ground: the tyres let go on it, on every machine alike (the tag is in the scene)
        static int ParkSkiIce(Transform root)
        {
            const string path = Root + "/Art/Arenas/ParkSki_Ice.asset";
            var surface = AssetDatabase.LoadAssetAtPath<DriveSurface>(path);
            if (!surface)
            {
                surface = ScriptableObject.CreateInstance<DriveSurface>();
                AssetDatabase.CreateAsset(surface, path);
            }
            surface.keywords = System.Array.Empty<string>();
            surface.grip = 0.28f;
            surface.slipAngleScale = 1.7f;
            surface.rollingDrag = 0f;
            surface.bumpHeight = 0f;
            surface.smokeColor = new Color(0.92f, 0.96f, 1f, 0.22f);
            surface.smokeAmount = 0.45f;
            surface.drivingDust = 0f;
            surface.debrisAmount = 0f;
            surface.skidColor = new Color(0.86f, 0.93f, 1f, 0.3f);
            surface.skidWidth = 0.8f;
            surface.rollingMarks = 0f;
            surface.tireSqueal = 0.2f;
            surface.rollSound = SurfaceRollSound.None;
            surface.rollVolume = 0f;
            surface.slideVolume = 0f;
            surface.vibration = 0f;
            EditorUtility.SetDirty(surface);

            var patches = FindAllPrefixed(root, "ROAD_ParkSki_ice_");
            foreach (var patch in patches) EditorUtility.SetDirty(DriveSurfaceTag.Set(patch.gameObject, surface));
            return patches.Length;
        }

        // chimney smoke (MK_SMOKE_), ice crystals hanging in the sun, the porch's warm lamps (MK_LAMP_)
        static void ParkSkiAir(Transform root)
        {
            var air = new GameObject("Air").transform;
            air.SetParent(root, false);
            var soft = SoftParticleTexture();

            ParticleSystem Particles(string name, Vector3 at, Material material, int most)
            {
                var go = new GameObject(name);
                go.transform.SetParent(air, false);
                go.transform.position = at;
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var m = ps.main;
                m.loop = true;
                m.prewarm = true;
                m.duration = 10f;
                m.startColor = Color.white;
                m.maxParticles = most;
                m.simulationSpace = ParticleSystemSimulationSpace.World;
                var renderer = go.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                return ps;
            }
            void Fade(ParticleSystem ps, float full, float hold)
            {
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, full), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
            }

            var dust = CreateFxMaterial("ParkSkiDust", additive: true, soft);
            dust.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.55f));
            EditorUtility.SetDirty(dust);
            var crystals = Particles("Ice crystals", root.position + Vector3.up * 9f, dust, 420);
            var main = crystals.main;
            main.startLifetime = 14f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            var emission = crystals.emission;
            emission.rateOverTime = 28f;
            var shape = crystals.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(150f, 12f, 116f);
            var fall = crystals.velocityOverLifetime;
            fall.enabled = true;
            fall.space = ParticleSystemSimulationSpace.World;
            fall.x = new ParticleSystem.MinMaxCurve(-0.5f, -0.15f);
            fall.y = new ParticleSystem.MinMaxCurve(-0.5f, -0.2f);
            fall.z = new ParticleSystem.MinMaxCurve(-0.3f, 0f);
            var flutter = crystals.noise;
            flutter.enabled = true;
            flutter.strength = 0.35f;
            flutter.frequency = 0.2f;
            flutter.scrollSpeed = 0.1f;
            Fade(crystals, 0.15f, 0.7f);
            crystals.Play(true);

            var puff = CreateFxMaterial("ParkSkiSmoke", additive: false, soft);
            puff.SetColor("_BaseColor", new Color(0.93f, 0.94f, 0.97f, 0.4f));
            EditorUtility.SetDirty(puff);
            foreach (var mark in FindAllPrefixed(root, "MK_SMOKE_"))
            {
                var smoke = Particles("Smoke " + mark.name, mark.position, puff, 40);
                smoke.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                main = smoke.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                emission = smoke.emission;
                emission.rateOverTime = 2.6f;
                shape = smoke.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 5f;
                shape.radius = 0.22f;
                var drift = smoke.velocityOverLifetime;
                drift.enabled = true;
                drift.space = ParticleSystemSimulationSpace.World;
                drift.x = new ParticleSystem.MinMaxCurve(-0.75f, -0.35f);
                drift.y = new ParticleSystem.MinMaxCurve(0f, 0f);
                drift.z = new ParticleSystem.MinMaxCurve(-0.5f, -0.2f);
                var grow = smoke.sizeOverLifetime;
                grow.enabled = true;
                grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.4f));
                Fade(smoke, 0.12f, 0.55f);
                smoke.Play(true);
            }

            foreach (var mark in FindAllPrefixed(root, "MK_LAMP_"))
            {
                var light = new GameObject("Porch lamp").AddComponent<Light>();
                light.transform.SetParent(air, false);
                light.transform.position = mark.position;
                light.type = LightType.Point;
                light.color = new Color(1f, 0.74f, 0.42f);
                light.range = 11f;
                light.intensity = 14f;
                light.shadows = LightShadows.None;
            }
        }

        // the map's own grade on top of the game's: a little bloom for the glints and the windows, cold and clear
        static void ParkSkiGrade(Transform root)
        {
            const string path = Root + "/Art/Arenas/ParkSki_Grade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            T Part<T>() where T : VolumeComponent
            {
                if (profile.TryGet<T>(out var part)) return part;
                part = profile.Add<T>(true);
                part.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(part, profile);
                return part;
            }
            Part<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var glow = Part<Bloom>();
            glow.intensity.Override(0.45f);
            glow.threshold.Override(1.05f);
            glow.scatter.Override(0.68f);
            var colour = Part<ColorAdjustments>();
            colour.postExposure.Override(-0.1f);
            colour.contrast.Override(10f);
            colour.saturation.Override(6f);
            colour.colorFilter.Override(new Color(0.97f, 0.99f, 1f));
            Part<WhiteBalance>().temperature.Override(-6f);
            var corners = Part<Vignette>();
            corners.intensity.Override(0.2f);
            corners.smoothness.Override(0.45f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Grade").AddComponent<Volume>();
            volume.transform.SetParent(root, false);
            volume.isGlobal = true;
            volume.priority = 20f;
            volume.sharedProfile = profile;
        }

        // numbers once more in the built scene: floor under starts and bays at their own terrace's height, lamps at the heads, the ice tagged
        static void ParkSkiValidate(ParkingHallView hall, int patches)
        {
            Physics.SyncTransforms();
            var root = hall.transform;
            int problems = 0;
            void Bad(string what)
            {
                problems++;
                Debug.LogError("[CarParty] " + ParkSkiScene + ": " + what);
            }
            foreach (var s in hall.Starts)
                if (!Physics.Raycast(root.TransformPoint(s.position) + Vector3.up, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y) > 0.06f)
                    Bad($"start {s.position} has no floor");
            int upper = 0;
            foreach (var b in hall.Bays)
            {
                if (!Physics.Raycast(root.TransformPoint(b.position) + Vector3.up * 0.5f, Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)
                    || Mathf.Abs(hit.point.y - root.position.y - b.position.y) > 0.06f)
                    Bad($"bay {b.position} has no floor");
                if (Mathf.Abs(b.position.y) > 0.01f && Mathf.Abs(b.position.y - ParkSkiRise) > 0.01f) Bad($"bay {b.position} is on neither terrace");
                if (b.position.y > 1f) upper++;
                if (Mathf.Abs(b.into.y) > 0.01f || b.into.sqrMagnitude < 0.9f) Bad($"bay {b.position} leans: {b.into}");
                // lamp stands at the bay's head, else the marker's forward is wrong
                Vector3 toLamp = root.InverseTransformPoint(b.indicators[0].transform.position) - b.position;
                if (Vector3.Dot(toLamp, b.into) < 2f) Bad($"bay {b.position} points away from its head: {b.into}");
            }
            if (patches == 0) Bad("no ice patches");
            foreach (var patch in FindAllPrefixed(root, "ROAD_ParkSki_ice_"))
                if (!patch.GetComponent<MeshCollider>() || !patch.GetComponent<DriveSurfaceTag>() || !patch.GetComponent<DriveSurfaceTag>().Surface)
                    Bad($"{patch.name} is not ice to the tyres");
            if (problems == 0) Debug.Log($"[CarParty] {ParkSkiScene}: starts and bays on the floor ({hall.Bays.Length - upper} lower, {upper} upper), {patches} patches tagged.");
        }

        // three views of the built scene under its own light (the game's sun and sky are the Playground's: stood in for here)
        static void ParkSkiStills(string folder)
        {
            Directory.CreateDirectory(folder);
            var root = EditorSceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "ParkSki");
            Vector3 o = root.transform.position;

            var sun = new GameObject("Still sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(ParkSkiSun);
            sun.color = ParkSkiSunColour;
            sun.intensity = ParkSkiSunIntensity;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ParkSkiFog;
            RenderSettings.fogDensity = ParkSkiFogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ParkSkiAmbientSky;
            RenderSettings.ambientEquatorColor = ParkSkiAmbientEquator;
            RenderSettings.ambientGroundColor = ParkSkiAmbientGround;
            RenderSettings.skybox = null;

            // what the wet ground and the ice mirror: the sky above, the haze at the horizon, snow below
            const int size = 16;
            var mirror = new Cubemap(size, TextureFormat.RGBA32, false);
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float up = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? -1f : 1f - 2f * (y + 0.5f) / size;
                    pixels[y * size + x] = up >= 0f ? Color.Lerp(ParkSkiFog, ParkSkiSky, Mathf.Sqrt(up)) : Color.Lerp(ParkSkiFog, new Color(0.7f, 0.76f, 0.86f), -up);
                }
                mirror.SetPixels(pixels, face);
            }
            mirror.Apply();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = mirror;
            DynamicGI.UpdateEnvironment();

            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Simulate(9f, true, true);

            var camera = new GameObject("Still camera").AddComponent<Camera>();
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 1500f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ParkSkiSky;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            void Shot(string name, Vector3 from, Vector3 at, float fov)
            {
                camera.transform.position = o + from;
                camera.transform.LookAt(o + at);
                camera.fieldOfView = fov;
                const int w = 960, h = 540;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                camera.targetTexture = rt;
                camera.Render();
                if (name != null)
                {
                    RenderTexture.active = rt;
                    var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                }
                camera.targetTexture = null;
                RenderTexture.active = null;
                Object.DestroyImmediate(rt);
            }

            // twice unsaved: a material's first frame and the ambient's can come out wrong
            Shot(null, new Vector3(70f, 55f, 110f), new Vector3(-5f, 0f, -5f), 55f);
            Shot(null, new Vector3(70f, 55f, 110f), new Vector3(-5f, 0f, -5f), 55f);
            Shot("1_overview", new Vector3(70f, 55f, 110f), new Vector3(-5f, 0f, -5f), 55f);
            Shot("2_driver", new Vector3(6f, 2.3f, 27f), new Vector3(-3f, 4f, -30f), 62f);
            Shot("3_ice", new Vector3(-44f, 2.4f, 32f), new Vector3(-28f, 0f, 41f), 58f);

            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(sun.gameObject);
            Object.DestroyImmediate(mirror);
            Debug.Log($"[CarParty] {ParkSkiScene}: stills in {folder}.");
        }
    }
}
