using System;
using System.Collections.Generic;
using System.Reflection;
using CarParty.Core;
using CarParty.Modes;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>
    /// Self-contained visual base for Car Party, without modifying any shared scene (.unity) or prefab (.prefab):
    /// the procedural sky (Shaders/PartySkybox), each map's light, URP camera post-processing (ACES tonemapping, a
    /// restrained bloom, colour grading, split toning, vignette) and the room park's small polish.
    /// <para>
    /// Light per map: map scenes are loaded additively and never made active, so their own lighting settings never
    /// apply. A map that brings a light rig (<see cref="DriftAtmosphere"/>, ParkingLighting, WorkshopLighting,
    /// <see cref="PortDaylight"/>) sets its own; every other map gets its light from <see cref="MapSky"/>'s table, by
    /// scene name. The sky is drawn from the map's look either way: a DriftAtmosphere hands its own (<see cref="HoldSky"/>).
    /// </para>
    /// </summary>
    public sealed class PartyAtmosphere : MonoBehaviour
    {
        static PartyAtmosphere instance;
        static Material skyboxMaterial;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int ZenithId = Shader.PropertyToID("_ZenithColor");
        static readonly int MidId = Shader.PropertyToID("_MidSkyColor");
        static readonly int HorizonId = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundId = Shader.PropertyToID("_GroundColor");
        static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        static readonly int SunGlowId = Shader.PropertyToID("_SunGlow");
        static readonly int SunDiscId = Shader.PropertyToID("_SunDisc");
        static readonly int HazeId = Shader.PropertyToID("_HorizonGlow");
        static readonly int CloudLitId = Shader.PropertyToID("_CloudColor");
        static readonly int CloudShadeId = Shader.PropertyToID("_CloudShadowColor");
        static readonly int CloudsId = Shader.PropertyToID("_CloudCoverage");
        static readonly int StarsId = Shader.PropertyToID("_Stars");

        // Bloom: only what is really brighter than white (lamps, neon, the sun disc, sparks) glows, and softly.
        public const float BloomThreshold = 1.1f, BloomIntensity = 0.4f, BloomScatter = 0.6f;
        // The base grade (stylised low-poly: bright, clean, colourful). ModeGrading's volume starts from these too.
        public const float BaseExposure = 0.05f, BaseContrast = 5f, BaseSaturation = 15f, BaseVignette = 0.1f;

        // The sky: the map's own look, or the one a light rig holds over it while the camera is there.
        static SkyLook mapLook = MapSky.Build(MapSky.Lobby), shownLook = mapLook, refreshedLook = mapLook;
        static object skyHolder;
        static SkyLook heldLook;
        static bool snapSky = true;
        float nextReflections;

        // The map whose light is up, and a rig's restore that may have put an older map's light back.
        string litKey;
        bool relight;

        readonly List<Transform> ferrisWheels = new();
        readonly List<(Transform transform, Vector3 basePos, float seed, float amplitude)> balloons = new();
        Camera lastMainCamera;
        bool volumeMade;

        /// <summary>The procedural sky's material (null before it is made, or when its shader is missing).</summary>
        public static Material SkyMaterial => skyboxMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            skyHolder = null;
            mapLook = shownLook = refreshedLook = MapSky.Build(MapSky.Lobby);
            snapSky = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isBatchMode) return;
            EnsureInstance();
        }

        static void EnsureInstance()
        {
            if (instance) return;
            var go = new GameObject("PartyAtmosphere")
            {
                hideFlags = HideFlags.DontSave
            };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PartyAtmosphere>();
        }

        /// <summary>
        /// A light rig (<paramref name="holder"/>) shows its own sky while its light is up (see DriftAtmosphere);
        /// <see cref="ReleaseSky"/> gives the map's back.
        /// </summary>
        public static void HoldSky(object holder, in SkyLook look)
        {
            skyHolder = holder;
            heldLook = look;
        }

        /// <summary>The rig <paramref name="holder"/> has put the light back: the map's own sky and light return.</summary>
        public static void ReleaseSky(object holder)
        {
            if (skyHolder != holder) return;
            skyHolder = null;
            if (instance) instance.relight = true;
        }

        void Awake() => instance = this;

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyAll();
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // Before the new map's rigs first update (they save the light they find, to put it back when they go).
        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => ApplyAll();

        void LateUpdate()
        {
            if (IsVehicleShowcase()) return;
            // Ensure Camera.main always has post-processing enabled even if cameras are recreated.
            var mainCam = Camera.main;
            if (mainCam && mainCam != lastMainCamera)
            {
                EnableCameraPostProcessing(mainCam);
                lastMainCamera = mainCam;
            }

            // An arena built in code comes and goes without a scene: its key changes all the same.
            string key = CurrentMapKey();
            if (relight || key != litKey) ApplyMapLighting(key);
            UpdateSky();

            // The room park's ferris wheel turns, and its balloons drift - each at its own pace and height.
            float dt = Time.deltaTime;
            float t = Time.time;
            for (int i = ferrisWheels.Count - 1; i >= 0; i--)
            {
                var wheel = ferrisWheels[i];
                if (!wheel) { ferrisWheels.RemoveAt(i); continue; }
                wheel.Rotate(Vector3.forward, 6f * dt, Space.Self);
            }
            for (int i = balloons.Count - 1; i >= 0; i--)
            {
                var (balloon, basePos, seed, amplitude) = balloons[i];
                if (!balloon) { balloons.RemoveAt(i); continue; }
                float rise = (Mathf.PerlinNoise(seed, t * 0.07f) - 0.5f) * 2f * amplitude;
                float sway = (Mathf.PerlinNoise(t * 0.05f, seed) - 0.5f) * amplitude * 0.8f;
                balloon.localPosition = basePos + new Vector3(sway, rise, sway * 0.6f);
            }
        }

        static bool IsVehicleShowcase() => SceneManager.GetActiveScene().path == "Assets/_Game/Scenes/VehicleShowcase.unity";

        public static void ApplyAll()
        {
            if (Application.isBatchMode || IsVehicleShowcase()) return;
            EnsureSkyMaterial();
            ApplyPipelineShadowSettings();
            // The sky goes back up where nothing has its own (a night round takes it down, and puts it back itself).
            bool rigLit = FindAnyObjectByType<ParkingLighting>() || FindAnyObjectByType<WorkshopLighting>();
            if (skyboxMaterial && !rigLit && !RenderSettings.skybox) RenderSettings.skybox = skyboxMaterial;
            if (instance) instance.ApplyMapLighting(CurrentMapKey());
            else ApplyLighting(MapSky.Lobby, true);
            if (Application.isPlaying)
            {
                EnsurePostProcessingVolume();
                PolishSceneVisuals();
            }
            if (Camera.main)
                EnableCameraPostProcessing(Camera.main);
        }

        // ---- Light per map ---------------------------------------------------------------------------------------

        // The map up now: the loaded map scene, else the arena the round's mode builds in code, else the room.
        static string CurrentMapKey()
        {
            string scene = null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.isLoaded && s.name.StartsWith("Map_", StringComparison.Ordinal)) scene = s.name;
            }
            if (scene != null) return scene;
            var gm = GameManager.Instance;
            if (gm && gm.IsSpawned && gm.State is GameState.Loading or GameState.Countdown or GameState.Playing or GameState.RoundEnd)
            {
                var mode = gm.Mode;
                if (mode) return mode.MapKey;
            }
            return string.Empty;
        }

        void ApplyMapLighting(string key)
        {
            litKey = key;
            relight = false;
            var lighting = MapSky.LightingFor(key);
            // A rig that set its light once when its scene came (the parking garage, the workshop) keeps it.
            bool rigLit = FindAnyObjectByType<ParkingLighting>() || FindAnyObjectByType<WorkshopLighting>();
            ApplyLighting(lighting, !rigLit);
            mapLook = MapSky.Build(lighting);
        }

        static void EnsureSkyMaterial()
        {
            if (skyboxMaterial) return;
            var shader = Resources.Load<Shader>("Shaders/PartySkybox");
            if (!shader) shader = Shader.Find("CarParty/PartySkybox");
            if (!shader) return;
            skyboxMaterial = new Material(shader)
            {
                name = "PartySkybox_Runtime",
                hideFlags = HideFlags.DontSave
            };
            PushSky(shownLook);
        }

        // The sun, ambient light, fog and sky of a map without a light rig of its own (lights: false - only the sky).
        static void ApplyLighting(in MapLighting lighting, bool lights)
        {
            if (!lights) return;

            var sun = FindSun();
            if (sun)
            {
                sun.color = lighting.sunColour;
                sun.intensity = lighting.sunIntensity;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.75f;
                sun.transform.rotation = Quaternion.Euler(lighting.sunAngles);
                RenderSettings.sun = sun;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = lighting.ambientSky;
            RenderSettings.ambientEquatorColor = lighting.ambientEquator;
            RenderSettings.ambientGroundColor = lighting.ambientGround;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1.0f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = lighting.fog;
            RenderSettings.fogDensity = lighting.fogDensity;
            snapSky = true;
        }

        // The Playground's sun (the active scene's directional light), else any.
        static Light FindSun()
        {
            Light any = null;
            var active = SceneManager.GetActiveScene();
            foreach (var light in FindObjectsByType<Light>())
            {
                if (light.type != LightType.Directional) continue;
                if (light.gameObject.scene == active) return light;
                if (!any) any = light;
            }
            return any;
        }

        void UpdateSky()
        {
            if (!skyboxMaterial) return;
            bool held = skyHolder is UnityEngine.Object o ? o : skyHolder != null;
            if (!held) skyHolder = null;
            var target = held ? heldLook : mapLook;
            float k = snapSky ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.35f);
            snapSky = false;
            shownLook = SkyLook.Lerp(shownLook, target, k);
            PushSky(shownLook);

            // The reflections on paint and glass follow the sky (a night map must not mirror a day sky), redone
            // when it has changed enough and not more than twice a second.
            if (RenderSettings.skybox == skyboxMaterial && Time.unscaledTime >= nextReflections
                && SkyLook.Distance(shownLook, refreshedLook) > 0.05f)
            {
                refreshedLook = shownLook;
                nextReflections = Time.unscaledTime + 0.5f;
                DynamicGI.UpdateEnvironment();
            }
        }

        static void PushSky(in SkyLook look)
        {
            var m = skyboxMaterial;
            if (!m) return;
            m.SetColor(ZenithId, look.zenith);
            m.SetColor(MidId, look.mid);
            m.SetColor(HorizonId, look.horizon);
            m.SetColor(GroundId, look.ground);
            m.SetColor(SunColorId, look.sun);
            m.SetColor(CloudLitId, look.cloudLit);
            m.SetColor(CloudShadeId, look.cloudShade);
            m.SetFloat(CloudsId, look.clouds);
            m.SetFloat(StarsId, look.stars);
            m.SetFloat(SunGlowId, look.sunGlow);
            m.SetFloat(SunDiscId, look.sunDisc);
            m.SetFloat(HazeId, look.haze);
        }

        static void ApplyPipelineShadowSettings()
        {
            // Boost URP shadow distance from 50m -> 145m so the CAR PARTY sign, distant cars, and hills cast shadows.
            var asset = QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.currentRenderPipeline;
            if (!asset) return;
            var prop = asset.GetType().GetProperty("shadowDistance", BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
                prop.SetValue(asset, 145f);
        }

        static void EnableCameraPostProcessing(Camera cam)
        {
            if (!cam) return;
            cam.allowHDR = true;
            cam.allowMSAA = true;

            var dataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (dataType == null) return;

            var data = cam.GetComponent(dataType) ?? cam.gameObject.AddComponent(dataType);
            SetMember(data, "renderPostProcessing", true);
            // AntialiasingMode.SubpixelMorphologicalAntiAliasing = 2
            var aaProp = dataType.GetProperty("antialiasing", BindingFlags.Public | BindingFlags.Instance);
            if (aaProp != null && aaProp.PropertyType.IsEnum)
                aaProp.SetValue(data, Enum.ToObject(aaProp.PropertyType, 2));
        }

        static void EnsurePostProcessingVolume()
        {
            if (!instance || instance.volumeMade) return;
            var volumeType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
            var profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime");
            if (volumeType == null || profileType == null) return;
            instance.volumeMade = true;

            var volume = instance.GetComponent(volumeType);
            if (!volume) volume = instance.gameObject.AddComponent(volumeType);

            SetMember(volume, "isGlobal", true);
            SetMember(volume, "priority", 10f);
            SetMember(volume, "weight", 1f);

            var profile = ScriptableObject.CreateInstance(profileType);
            profile.name = "PartyAtmosphereProfile";
            profile.hideFlags = HideFlags.DontSave;
            SetMember(volume, "sharedProfile", profile);

            // The look is stylised low-poly: flat, bright, clean colours. ACES and a split tone crushed the midtones
            // and greyed the palette, so the grade stays light: neutral tonemapping, a little lift, punchier colour,
            // no extra contrast and barely any corner darkening.

            // 1. Tonemapping (Neutral = 1): keeps the palette's hues and brightness, only tames what is over white.
            var tonemapping = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Tonemapping, Unity.RenderPipelines.Universal.Runtime");
            if (tonemapping != null)
                OverrideEnumParameter(tonemapping, "mode", 1);

            // 2. ColorAdjustments (ModeGrading starts from the same values).
            var colorAdj = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.ColorAdjustments, Unity.RenderPipelines.Universal.Runtime");
            if (colorAdj != null)
            {
                OverrideParameter(colorAdj, "postExposure", BaseExposure);
                OverrideParameter(colorAdj, "contrast", BaseContrast);
                OverrideParameter(colorAdj, "saturation", BaseSaturation);
            }

            // 3. Bloom: lamps, neon, sparks and the sun disc - over the threshold only, a soft halo (ModeGrading keeps
            // the same values over the map volumes).
            var bloom = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime");
            if (bloom != null)
            {
                OverrideParameter(bloom, "threshold", BloomThreshold);
                OverrideParameter(bloom, "intensity", BloomIntensity);
                OverrideParameter(bloom, "scatter", BloomScatter);
                OverrideParameter(bloom, "highQualityFiltering", true);
            }

            // 4. Shadows a touch lifted and cool, so shaded sides read as colour, not as black.
            var smh = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.ShadowsMidtonesHighlights, Unity.RenderPipelines.Universal.Runtime");
            if (smh != null)
                OverrideParameter(smh, "shadows", new Vector4(0.98f, 1.0f, 1.06f, 0.06f));

            // 5. Vignette: just a hint of framing.
            var vignette = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Vignette, Unity.RenderPipelines.Universal.Runtime");
            if (vignette != null)
            {
                OverrideParameter(vignette, "intensity", BaseVignette);
                OverrideParameter(vignette, "smoothness", 0.4f);
            }
        }

        static object AddVolumeComponent(ScriptableObject profile, string assemblyQualifiedTypeName)
        {
            var compType = Type.GetType(assemblyQualifiedTypeName);
            if (compType == null) return null;

            foreach (var m in profile.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name == "Add" && !m.IsGenericMethod && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(Type))
                {
                    var comp = m.Invoke(profile, new object[] { compType, true });
                    SetMember(comp, "active", true);
                    return comp;
                }
            }
            return null;
        }

        static void OverrideParameter(object volumeComponent, string fieldName, object value)
        {
            var field = volumeComponent.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            var param = field?.GetValue(volumeComponent);
            if (param == null) return;

            SetMember(param, "overrideState", true);
            SetMember(param, "value", value);
        }

        static void OverrideEnumParameter(object volumeComponent, string fieldName, int enumIntValue)
        {
            var field = volumeComponent.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
            var param = field?.GetValue(volumeComponent);
            if (param == null) return;

            SetMember(param, "overrideState", true);
            var valProp = param.GetType().GetProperty("value", BindingFlags.Public | BindingFlags.Instance);
            if (valProp != null && valProp.PropertyType.IsEnum)
                valProp.SetValue(param, Enum.ToObject(valProp.PropertyType, enumIntValue));
        }

        static void SetMember(object target, string name, object value)
        {
            if (target == null) return;
            var type = target.GetType();
            var prop = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(target, value);
                return;
            }
            var field = type.GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
                field.SetValue(target, value);
        }

        // The room park's props (Map_Lobby) and the open ground's lawn (Map_Ground), by name - in those scenes only:
        // arenas elsewhere name their own floors "Ground" too (sand, dust, moss) and keep their colours.
        static void PolishSceneVisuals()
        {
            if (instance)
            {
                instance.ferrisWheels.Clear();
                instance.balloons.Clear();
            }

            var signBlock = new MaterialPropertyBlock();
            // A touch over white: the CAR PARTY letters catch the bloom faintly in the sun.
            signBlock.SetColor(BaseColorId, new Color(1.25f, 1.25f, 1.25f, 1f));

            var cloudBlock = new MaterialPropertyBlock();
            cloudBlock.SetColor(BaseColorId, new Color(1.08f, 1.08f, 1.1f, 1f));

            var waterBlock = new MaterialPropertyBlock();
            waterBlock.SetColor(BaseColorId, new Color(0.17f, 0.52f, 0.66f, 1f));
            waterBlock.SetFloat(SmoothnessId, 0.88f);

            var grassBlock = new MaterialPropertyBlock();
            grassBlock.SetColor(BaseColorId, new Color(0.36f, 0.55f, 0.27f, 1f));
            grassBlock.SetFloat(SmoothnessId, 0.15f);

            var asphaltBlock = new MaterialPropertyBlock();
            asphaltBlock.SetColor(BaseColorId, new Color(0.19f, 0.2f, 0.23f, 1f));
            asphaltBlock.SetFloat(SmoothnessId, 0.36f);

            var rng = new System.Random(7);
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded || scene.name is not ("Map_Lobby" or "Map_Ground")) continue;
                bool lawn = scene.name == "Map_Ground";
                foreach (var root in scene.GetRootGameObjects())
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                {
                    string objName = renderer.gameObject.name;
                    if (objName == "DECO_sign_letters")
                    {
                        renderer.SetPropertyBlock(signBlock);
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    else if (objName == "DECO_clouds")
                        renderer.SetPropertyBlock(cloudBlock);
                    else if (objName == "WATER_pool")
                        renderer.SetPropertyBlock(waterBlock);
                    else if (lawn && objName == "Ground")
                        renderer.SetPropertyBlock(grassBlock);
                    else if (objName == "AsphaltPad")
                        renderer.SetPropertyBlock(asphaltBlock);
                    else if (objName == "DECO_ferris_wheel" && instance)
                        instance.ferrisWheels.Add(renderer.transform);
                    else if (objName == "DECO_balloons" && instance)
                        instance.balloons.Add((renderer.transform, renderer.transform.localPosition,
                            (float)rng.NextDouble() * 100f, 0.6f + (float)rng.NextDouble() * 1.1f));
                }
            }
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void EditorPreviewHook()
        {
            if (Application.isBatchMode) return;
            UnityEditor.EditorApplication.delayCall += () =>
            {
                // The Playground only: a map scene open on its own shows its own settings, and builders save them.
                if (!Application.isPlaying && SceneManager.GetActiveScene().name == "Playground")
                {
                    EnsureSkyMaterial();
                    if (!RenderSettings.skybox) RenderSettings.skybox = skyboxMaterial;
                    ApplyLighting(MapSky.Lobby, true);
                    ApplyPipelineShadowSettings();
                    if (Camera.main) EnableCameraPostProcessing(Camera.main);
                }
            };
        }
#endif
    }
}
