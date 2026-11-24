using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CarParty.Fx
{
    /// <summary>
    /// Self-contained, conflict-free visual enhancer for Car Party: sets up the stylized procedural skybox,
    /// warm golden-hour sunlight with cool indigo trilight shadows, horizon fog, URP camera post-processing
    /// (ACES tonemapping, bloom, vibrant color grading, split toning, vignette), and non-destructive lobby polish
    /// without modifying any shared scene (.unity) or prefab (.prefab) files.
    /// </summary>
    public sealed class PartyAtmosphere : MonoBehaviour
    {
        static PartyAtmosphere instance;
        static Material skyboxMaterial;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        // Vibrant party-game lighting palette
        static readonly Color SunColor = new(1.0f, 0.95f, 0.84f, 1f);
        static readonly Color AmbientSky = new(0.44f, 0.72f, 1.0f, 1f);
        static readonly Color AmbientEquator = new(1.0f, 0.91f, 0.80f, 1f);
        static readonly Color AmbientGround = new(0.32f, 0.40f, 0.62f, 1f);
        static readonly Color HorizonFogColor = new(0.76f, 0.90f, 1.0f, 1f);

        readonly List<Transform> ferrisWheels = new();
        readonly List<(Transform transform, Vector3 basePos)> balloons = new();
        Camera lastMainCamera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            instance = null;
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

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyAll();
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            ApplyAll();
        }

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

            // If NightHuntMode restored AmbientMode.Trilight after a night round, keep equator/ground colors rich.
            if (RenderSettings.ambientMode == AmbientMode.Trilight && !MapLook.Active)
            {
                RenderSettings.ambientEquatorColor = AmbientEquator;
                RenderSettings.ambientGroundColor = AmbientGround;
            }

            // Subtle lively motion for Lobby background props (ferris wheel & hot air balloons).
            float dt = Time.deltaTime;
            float t = Time.time;
            for (int i = ferrisWheels.Count - 1; i >= 0; i--)
            {
                var wheel = ferrisWheels[i];
                if (!wheel) { ferrisWheels.RemoveAt(i); continue; }
                wheel.Rotate(Vector3.forward, 8f * dt, Space.Self);
            }
            for (int i = balloons.Count - 1; i >= 0; i--)
            {
                var (balloon, basePos) = balloons[i];
                if (!balloon) { balloons.RemoveAt(i); continue; }
                balloon.localPosition = basePos + Vector3.up * (Mathf.Sin(t * 0.9f + i * 1.7f) * 1.2f);
            }
        }

        static bool IsVehicleShowcase() => SceneManager.GetActiveScene().path == "Assets/_Game/Scenes/VehicleShowcase.unity";

        public static void ApplyAll()
        {
            if (Application.isBatchMode || IsVehicleShowcase()) return;
            ApplySkyboxAndLighting();
            ApplyPipelineShadowSettings();
            if (Application.isPlaying)
            {
                EnsurePostProcessingVolume();
                PolishSceneVisuals();
            }
            if (Camera.main)
                EnableCameraPostProcessing(Camera.main);
        }

        static void ApplySkyboxAndLighting()
        {
            // 1. Procedural Stylized Skybox
            if (!skyboxMaterial)
            {
                var shader = Resources.Load<Shader>("Shaders/PartySkybox");
                if (!shader) shader = Shader.Find("CarParty/PartySkybox");
                if (shader)
                {
                    skyboxMaterial = new Material(shader)
                    {
                        name = "PartySkybox_Runtime",
                        hideFlags = HideFlags.DontSave
                    };
                }
            }
            if (skyboxMaterial)
                RenderSettings.skybox = skyboxMaterial;

            // 2. Warm Sun Directional Light + Soft Shadows
            foreach (var light in FindObjectsByType<Light>())
            {
                if (light.type != LightType.Directional) continue;
                light.color = SunColor;
                light.intensity = 1.35f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.82f;
                light.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
                RenderSettings.sun = light;
                break;
            }

            // 3. Trilight Ambient (Warm Sky + Cream Equator + Cool Indigo Shadow Bounce)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = AmbientSky;
            RenderSettings.ambientEquatorColor = AmbientEquator;
            RenderSettings.ambientGroundColor = AmbientGround;
            RenderSettings.reflectionIntensity = 1.0f;

            // 4. Atmospheric Horizon Fog
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = HorizonFogColor;
            RenderSettings.fogDensity = 0.0012f;

            DynamicGI.UpdateEnvironment();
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
            if (!instance) return;
            var volumeType = Type.GetType("UnityEngine.Rendering.Volume, Unity.RenderPipelines.Core.Runtime");
            var profileType = Type.GetType("UnityEngine.Rendering.VolumeProfile, Unity.RenderPipelines.Core.Runtime");
            if (volumeType == null || profileType == null) return;

            var volume = instance.GetComponent(volumeType);
            if (!volume) volume = instance.gameObject.AddComponent(volumeType);

            SetMember(volume, "isGlobal", true);
            SetMember(volume, "priority", 10f);
            SetMember(volume, "weight", 1f);

            var profile = ScriptableObject.CreateInstance(profileType);
            profile.name = "PartyAtmosphereProfile";
            profile.hideFlags = HideFlags.DontSave;
            SetMember(volume, "sharedProfile", profile);

            // 1. Tonemapping (ACES = 2)
            var tonemapping = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Tonemapping, Unity.RenderPipelines.Universal.Runtime");
            if (tonemapping != null)
                OverrideEnumParameter(tonemapping, "mode", 2);

            // 2. ColorAdjustments (Vibrant party contrast & saturation)
            var colorAdj = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.ColorAdjustments, Unity.RenderPipelines.Universal.Runtime");
            if (colorAdj != null)
            {
                // Exposure and contrast kept moderate: stacked with the 1.35 sun they pushed every light surface
                // (chrome, rims, white paint) up against the clip and into the bloom.
                OverrideParameter(colorAdj, "postExposure", 0.12f);
                OverrideParameter(colorAdj, "contrast", 10f);
                OverrideParameter(colorAdj, "saturation", 20f);
            }

            // 3. Bloom (Glowing headlights, sparks, CAR PARTY sign, and sun)
            var bloom = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Bloom, Unity.RenderPipelines.Universal.Runtime");
            if (bloom != null)
            {
                // Reflected HDR highlights can bloom too; keep the halo subtle as cars turn under the sun.
                OverrideParameter(bloom, "threshold", 1.4f);
                OverrideParameter(bloom, "intensity", 0f);
                OverrideParameter(bloom, "scatter", 0.5f);
                OverrideParameter(bloom, "highQualityFiltering", true);
            }

            // 4. SplitToning (Cool shadows + Warm golden highlights)
            var splitToning = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.SplitToning, Unity.RenderPipelines.Universal.Runtime");
            if (splitToning != null)
            {
                OverrideParameter(splitToning, "shadows", new Color(0.44f, 0.48f, 0.58f, 1f));
                OverrideParameter(splitToning, "highlights", new Color(0.56f, 0.52f, 0.45f, 1f));
                OverrideParameter(splitToning, "balance", 10f);
            }

            // 5. Vignette (Subtle framing)
            var vignette = AddVolumeComponent(profile, "UnityEngine.Rendering.Universal.Vignette, Unity.RenderPipelines.Universal.Runtime");
            if (vignette != null)
            {
                OverrideParameter(vignette, "intensity", 0.16f);
                OverrideParameter(vignette, "smoothness", 0.35f);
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

        static void PolishSceneVisuals()
        {
            if (instance)
            {
                instance.ferrisWheels.Clear();
                instance.balloons.Clear();
            }

            var signBlock = new MaterialPropertyBlock();
            // HDR multiplier (> 1.0) makes the CAR PARTY sign letters vibrant and triggers subtle URP Bloom!
            signBlock.SetColor(BaseColorId, new Color(1.55f, 1.55f, 1.55f, 1f));

            var cloudBlock = new MaterialPropertyBlock();
            cloudBlock.SetColor(BaseColorId, new Color(1.18f, 1.20f, 1.24f, 1f));

            var waterBlock = new MaterialPropertyBlock();
            waterBlock.SetColor(BaseColorId, new Color(0.22f, 0.78f, 0.96f, 1f));
            waterBlock.SetFloat(SmoothnessId, 0.88f);

            var grassBlock = new MaterialPropertyBlock();
            grassBlock.SetColor(BaseColorId, new Color(0.32f, 0.72f, 0.28f, 1f));
            grassBlock.SetFloat(SmoothnessId, 0.15f);

            var asphaltBlock = new MaterialPropertyBlock();
            asphaltBlock.SetColor(BaseColorId, new Color(0.19f, 0.21f, 0.26f, 1f));
            asphaltBlock.SetFloat(SmoothnessId, 0.36f);

            foreach (var renderer in FindObjectsByType<Renderer>())
            {
                string objName = renderer.gameObject.name;

                if (objName == "DECO_sign_letters")
                {
                    renderer.SetPropertyBlock(signBlock);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                }
                else if (objName == "DECO_clouds")
                {
                    renderer.SetPropertyBlock(cloudBlock);
                }
                else if (objName == "WATER_pool")
                {
                    renderer.SetPropertyBlock(waterBlock);
                }
                else if (objName == "Ground")
                {
                    renderer.SetPropertyBlock(grassBlock);
                }
                else if (objName == "AsphaltPad")
                {
                    renderer.SetPropertyBlock(asphaltBlock);
                }
                else if (objName == "DECO_ferris_wheel" && instance)
                {
                    instance.ferrisWheels.Add(renderer.transform);
                }
                else if (objName == "DECO_balloons" && instance)
                {
                    instance.balloons.Add((renderer.transform, renderer.transform.localPosition));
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
                if (!Application.isPlaying)
                {
                    ApplySkyboxAndLighting();
                    ApplyPipelineShadowSettings();
                    if (Camera.main) EnableCameraPostProcessing(Camera.main);
                }
            };
        }
#endif
    }
}
