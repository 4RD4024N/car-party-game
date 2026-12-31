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
    /// <summary>Visual base: sky, per-map light, URP post. Map scenes load additively, so maps with a light rig set their own; others use MapSky's table.</summary>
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
        static readonly int CloudEdgeId = Shader.PropertyToID("_CloudEdge");
        static readonly int StarsId = Shader.PropertyToID("_Stars");

        public const float BloomThreshold = 0.95f, BloomIntensity = 0.75f, BloomScatter = 0.65f, BloomClamp = 8f;
        public static readonly Vector4 BaseShadows = new(0.98f, 1.0f, 1.06f, 0.06f);
        /// <summary>Bloom of a floodlit night (<see cref="DriftAtmosphere.Glow"/> 1): the lamps stand out of the dark.</summary>
        public const float NightBloomThreshold = 0.85f, NightBloomIntensity = 1.1f, NightBloomScatter = 0.72f;
        /// <summary>The film curve (ACES) deepens shade and dulls the middle by itself: more light, little contrast and more colour go in with it.</summary>
        public const float BaseExposure = 0.35f, BaseContrast = 2f, BaseSaturation = 21f, BaseVignette = 0.1f;

        static SkyLook mapLook = MapSky.Build(MapSky.Lobby), shownLook = mapLook, refreshedLook = mapLook;
        static object skyHolder;
        // a loaded scene can bring reflections without this sky in them: drawn again even when the look is the one drawn last
        static bool skyReflected;
        static SkyLook heldLook;
        static bool snapSky = true;
        float nextReflections;

        string litKey;
        bool relight;

        readonly List<Transform> ferrisWheels = new();
        readonly List<(Transform transform, Vector3 basePos, float seed, float amplitude)> balloons = new();
        Camera lastMainCamera;
        bool volumeMade;

        /// <summary>The procedural sky's material; null before it is made or if its shader is missing.</summary>
        public static Material SkyMaterial => skyboxMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
            skyHolder = null;
            mapLook = shownLook = refreshedLook = MapSky.Build(MapSky.Lobby);
            snapSky = true;
            skyReflected = false;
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

        /// <summary>A light rig shows its own sky while its light is up (see DriftAtmosphere); ReleaseSky gives the map's back.</summary>
        public static void HoldSky(object holder, in SkyLook look)
        {
            skyHolder = holder;
            heldLook = look;
        }

        public static void ReleaseSky(object holder)
        {
            if (skyHolder != holder) return;
            skyHolder = null;
            if (instance) instance.relight = true;
        }

        /// <summary>Re-applies the active map's baseline sun, ambient and fog on the next frame (after a mode's own dark/fog override ends).</summary>
        public static void Relight()
        {
            if (instance) instance.relight = true;
        }

        void Awake() => instance = this;

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            RenderPipelineManager.beginContextRendering += OnFrame;
            ApplyAll();
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            RenderPipelineManager.beginContextRendering -= OnFrame;
        }

        static void OnFrame(ScriptableRenderContext context, List<Camera> cameras) => SkyAmbient.Keep(shownLook);

        // before the new map's rigs first update (they save the light they find, to restore it)
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            skyReflected = false;
            ApplyAll();
        }

        void LateUpdate()
        {
            var mainCam = Camera.main;
            if (mainCam && mainCam != lastMainCamera)
            {
                EnableCameraPostProcessing(mainCam);
                lastMainCamera = mainCam;
            }

            string key = CurrentMapKey();
            if (relight || key != litKey) ApplyMapLighting(key);
            UpdateSky();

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

        public static void ApplyAll()
        {
            if (Application.isBatchMode) return;
            EnsureSkyMaterial();
            ApplyPipelineShadowSettings();
            // put the sky back where nothing has its own (night rounds take it down and restore it)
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

        /// <summary>Scene name of the loaded map, or "code:Mode" for a map built in code; empty in the room's own.</summary>
        public static string MapKey => CurrentMapKey();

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
            GroundTones.Use(key);
            relight = false;
            var lighting = MapHours.At(MapHours.Shown, MapSky.LightingFor(key));
            MapHours.StyleShown = MapHours.Shown != MapHour.Own ? lighting.sky : null;
            MapHours.GlowShown = lighting.glow;
            // rigs that set light once at scene load (parking, workshop) keep it
            bool rigLit = FindAnyObjectByType<ParkingLighting>() || FindAnyObjectByType<WorkshopLighting>();
            ApplyLighting(lighting, !rigLit);
            SkyAmbient.Enabled = !rigLit;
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
            RenderSettings.fogDensity = lighting.fogDensity * MapSky.FogScale;
            snapSky = true;
        }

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

        string themeKey = string.Empty;
        float themeKeyAt;

        void UpdateSky()
        {
            if (!skyboxMaterial) return;
            bool held = skyHolder is UnityEngine.Object o ? o : skyHolder != null;
            if (!held) skyHolder = null;
            if (Time.unscaledTime >= themeKeyAt)
            {
                themeKeyAt = Time.unscaledTime + 1f;
                themeKey = MapKey;
            }
            var target = MapSky.Themed(held ? heldLook : mapLook, themeKey);
            float k = snapSky ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime / 0.35f);
            snapSky = false;
            shownLook = SkyLook.Lerp(shownLook, target, k);
            PushSky(shownLook);
            if (PhotoSky.Keep(skyboxMaterial, MapLook.Style, shownLook))
            {
                skyReflected = false;
                MapLook.SkyChanged();
            }

            // reflections follow the sky (night map must not mirror a day sky), redone on enough change, max twice a second
            if (RenderSettings.skybox == skyboxMaterial && Time.unscaledTime >= nextReflections
                && (!skyReflected || SkyLook.Distance(shownLook, refreshedLook) > 0.05f))
            {
                skyReflected = true;
                refreshedLook = shownLook;
                nextReflections = Time.unscaledTime + 0.5f;
                DynamicGI.UpdateEnvironment();
            }
        }

#if UNITY_EDITOR
        /// <summary>The game's sky over a scene in the editor (<see cref="MapStill"/>).</summary>
        internal static void PreviewSky(in SkyLook look, SkyStyle style, bool photo)
        {
            EnsureSkyMaterial();
            PushSky(look);
            PhotoSky.Preview(skyboxMaterial, style, look, photo);
            RenderSettings.skybox = skyboxMaterial;
        }
#endif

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
            m.SetFloat(CloudEdgeId, look.cloudEdge);
        }

        static void ApplyPipelineShadowSettings()
        {
            // boost URP shadow distance 50m -> 145m so the sign, distant cars and hills cast shadows; in play the player's setting says how far
            var asset = QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.currentRenderPipeline;
            if (!asset) return;
            var prop = asset.GetType().GetProperty("shadowDistance", BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
                prop.SetValue(asset, Application.isPlaying ? Core.GraphicsOptions.Shadows.Value : 145f);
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
            // NaN/Inf pixels otherwise get spread by bloom into a huge white blob
            SetMember(data, "stopNaN", true);
            // SMAA = 2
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

            // ACES alone crushed the midtones and greyed the palette: BaseExposure and its neighbours, and MapMood's night, answer it
            var tonemapping = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Tonemapping, Unity.RenderPipelines.Universal.Runtime");
            if (tonemapping != null)
                OverrideEnumParameter(tonemapping, "mode", 2);

            var colorAdj = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.ColorAdjustments, Unity.RenderPipelines.Universal.Runtime");
            if (colorAdj != null)
            {
                OverrideParameter(colorAdj, "postExposure", BaseExposure);
                OverrideParameter(colorAdj, "contrast", BaseContrast);
                OverrideParameter(colorAdj, "saturation", BaseSaturation);
            }

            var bloom = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime");
            if (bloom != null)
            {
                OverrideParameter(bloom, "threshold", BloomThreshold);
                OverrideParameter(bloom, "intensity", BloomIntensity);
                OverrideParameter(bloom, "scatter", BloomScatter);
                OverrideParameter(bloom, "highQualityFiltering", true);
                OverrideParameter(bloom, "clamp", BloomClamp);
            }

            var smh = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.ShadowsMidtonesHighlights, Unity.RenderPipelines.Universal.Runtime");
            if (smh != null)
                OverrideParameter(smh, "shadows", BaseShadows);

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

        // room park props (Map_Lobby) and lawn (Map_Ground), by name, those scenes only: other arenas name floors "Ground" too
        static void PolishSceneVisuals()
        {
            if (instance)
            {
                instance.ferrisWheels.Clear();
                instance.balloons.Clear();
            }

            var signBlock = new MaterialPropertyBlock();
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
                // Playground only: a map scene open alone shows its own settings, and builders save them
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
