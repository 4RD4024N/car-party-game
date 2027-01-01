using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Core
{
    /// <summary>This machine's graphics settings in PlayerPrefs; render scale, MSAA and shadow distance live on the pipeline asset and are restored when play stops in the editor.</summary>
    public static class GraphicsOptions
    {
        const string Prefix = "carparty.gfx.";

        public readonly struct Option
        {
            readonly string label;
            public readonly float Value;
            public Option(string label, float value) { this.label = label; Value = value; }

            public string Label => label.StartsWith("gfx.") ? Localization.Loc.T(label)
                : label.StartsWith("%") ? Localization.Loc.T("unit.percent", ("v", label.Substring(1))) : label;
        }

        public sealed class Setting
        {
            public readonly string Key;
            readonly string nameKey;
            public string Name => Localization.Loc.T(nameKey);
            public readonly Option[] Options;
            readonly int fallback;

            public Setting(string name, string key, int fallback, params Option[] options)
            {
                nameKey = name;
                Key = Prefix + key;
                Options = options;
                this.fallback = fallback;
            }

            public int Index
            {
                get => Mathf.Clamp(PlayerPrefs.GetInt(Key, fallback), 0, Options.Length - 1);
                set
                {
                    Store(value);
                    PlayerPrefs.Save();
                    Apply();
                    Changed?.Invoke();
                }
            }

            internal void Restore() => Store(fallback);

            internal void Store(int value) => PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, Options.Length - 1));

            public float Value => Options[Index].Value;
        }

        public static readonly Setting FrameCap = new("gfx.fpscap", "fpsCap", 5,
            new Option("30", 30), new Option("60", 60), new Option("120", 120), new Option("144", 144),
            new Option("240", 240), new Option("gfx.unlimited", 0));

        public static readonly Setting VSync = new("gfx.vsync", "vsync", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        /// <summary>On: no frame waits for a busy graphics card, so steering shows a frame sooner, but processor and card work in
        /// turns and their times add up. Off: side by side, a frame takes only as long as the slower of the two.</summary>
        public static readonly Setting LowLatency = new("gfx.lowlatency", "lowLatency", 0,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        public static readonly Setting RenderScale = new("gfx.renderscale", "renderScale", 4,
            new Option("%50", 0.5f), new Option("%67", 0.67f), new Option("%75", 0.75f), new Option("%85", 0.85f), new Option("%100", 1f),
            new Option("%125", 1.25f), new Option("%150", 1.5f));

        // MSAA's sample count, or a post pass: -1 SMAA, -2 temporal (STP when the render scale is under 100%);
        // the post passes come last so indices saved before them still mean the same
        public static readonly Setting AntiAliasing = new("gfx.msaa", "msaa", 5,
            new Option("gfx.off", 1), new Option("MSAA 2x", 2), new Option("MSAA 4x", 4), new Option("MSAA 8x", 8),
            new Option("SMAA", -1), new Option("TAA", -2));

        /// <summary>The camera's post-process anti-aliasing for the setting (Fx.ModeGrading puts it on the main camera).</summary>
        public static AntialiasingMode CameraAntialiasing => AntiAliasing.Value switch
        {
            -1f => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
            -2f => AntialiasingMode.TemporalAntiAliasing,
            _ => AntialiasingMode.None,
        };

        public static readonly Setting Shadows = new("gfx.shadows", "shadows", 3,
            new Option("gfx.off", 0), new Option("gfx.low", 50), new Option("gfx.medium", 100), new Option("gfx.high", 145),
            new Option("gfx.ultra", 145));

        // ultra keeps high's distance and doubles the sun's shadow map
        const int UltraShadowResolution = 4096;
        static bool UltraShadows => Shadows.Index >= 4;
        static int baseShadowResolution;

        // the sun's shadow in low and medium: fewer slices of the view (each draws its casters again) and fewer reads a pixel; high and
        // ultra keep what the project's pipeline asset says
        static readonly (int cascades, SoftShadowQuality soft)[] CheapShadows =
        {
            (1, SoftShadowQuality.Low), (1, SoftShadowQuality.Low), (2, SoftShadowQuality.Medium),
        };
        // where medium's near slice ends, as a share of the shadow distance: the car and the road just ahead
        const float NearSplit = 0.22f;
        static (UniversalRenderPipelineAsset asset, int cascades, float two, SoftShadowQuality soft) ownShadows;

        // URP keeps the filter's setting internal
        static readonly System.Reflection.PropertyInfo SoftQuality = typeof(UniversalRenderPipelineAsset)
            .GetProperty("softShadowQuality", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

        static void SetShadowCost(UniversalRenderPipelineAsset pipeline, int index)
        {
            if (ownShadows.asset != pipeline)
                ownShadows = (pipeline, pipeline.shadowCascadeCount, pipeline.cascade2Split,
                    SoftQuality != null ? (SoftShadowQuality)SoftQuality.GetValue(pipeline) : SoftShadowQuality.High);
            bool cheap = index < CheapShadows.Length;
            pipeline.shadowCascadeCount = cheap ? Mathf.Min(CheapShadows[index].cascades, ownShadows.cascades) : ownShadows.cascades;
            pipeline.cascade2Split = cheap ? NearSplit : ownShadows.two;
            SoftQuality?.SetValue(pipeline, cheap ? CheapShadows[index].soft : ownShadows.soft);
        }

        public static readonly Setting Detail = new("gfx.lod", "lodBias", 2,
            new Option("gfx.low", 0.6f), new Option("gfx.medium", 1f), new Option("gfx.high", 2f), new Option("gfx.ultra", 3f));

        public static readonly Setting Effects = new("gfx.postfx", "postFx", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        // medium runs SSAO at half resolution, high at full: 1 kept its old index, so a saved "on" becomes medium
        public static readonly Setting Ambient = new("gfx.ssao", "ssao", 1,
            new Option("gfx.off", 0), new Option("gfx.medium", 1), new Option("gfx.high", 2));

        /// <summary>Paint, glass, wet ground and ice mirror the picture itself (Fx.ScreenReflections); off: the map's probe alone.</summary>
        public static readonly Setting Reflections = new("gfx.reflections", "reflections", 1,
            new Option("gfx.off", 0), new Option("gfx.medium", 1), new Option("gfx.high", 2));

        /// <summary>Light seen in the air itself: the sun's shafts, the glow before lamps (Fx.AirLight).</summary>
        public static readonly Setting AirLight = new("gfx.airlight", "airLight", 1,
            new Option("gfx.off", 0), new Option("gfx.medium", 1), new Option("gfx.high", 2));

        /// <summary>Race and drift asphalt still wet from the rain in the evening and under cloud (Fx.MapLook.Wetness).</summary>
        public static readonly Setting WetRoads = new("gfx.wetroads", "wetRoads", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        /// <summary>Ruts the tyres press into grass, sand, snow and earth (Fx.GroundPress).</summary>
        public static readonly Setting GroundRuts = new("gfx.groundruts", "groundRuts", 2,
            new Option("gfx.off", 0), new Option("gfx.medium", 1), new Option("gfx.high", 2));

        /// <summary>The open sky as the game draws it, or photographed (Fx.PhotoSky).</summary>
        public static readonly Setting Sky = new("gfx.sky", "sky", 1,
            new Option("gfx.sky.drawn", 0), new Option("gfx.sky.photo", 1));

        /// <summary>The sun's shadow resolved once for the screen, with contact shadows over it (Fx.ContactShadows).</summary>
        public static bool ScreenShadows => Shadows.Index >= 2;

        /// <summary>Share of the map grass's tufts drawn (see Fx.MapGrass).</summary>
        public static readonly Setting Grass = new("gfx.grass", "grass", 2,
            new Option("gfx.off", 0f), new Option("gfx.low", 0.5f), new Option("gfx.high", 1f));

        /// <summary>The world running past a fast camera (Fx.ScreenFeel): light, and gone with Effects off.</summary>
        public static readonly Setting MotionBlur = new("gfx.motionblur", "motionBlur", 1,
            new Option("gfx.off", 0f), new Option("gfx.light", 1f));

        /// <summary>Mip levels every texture skips: each one quarters texture memory, for machines short of it.</summary>
        public static readonly Setting Textures = new("gfx.textures", "textures", 0,
            new Option("gfx.full", 0f), new Option("gfx.half", 1f), new Option("gfx.quarter", 2f));

        public static readonly Setting[] All = { FrameCap, VSync, LowLatency, RenderScale, AntiAliasing, Shadows, Detail, Textures, Effects, MotionBlur, Ambient, Reflections, WetRoads, AirLight, Sky, Grass, GroundRuts };

        /// <summary>The ones a new player needs; the rest of <see cref="All"/> is behind "advanced".</summary>
        public static readonly Setting[] Basic = { FrameCap, VSync };

        public static readonly string[] PresetNames = { "gfx.low", "gfx.medium", "gfx.high", "gfx.ultra" };

        static readonly Setting[] PresetSettings = { RenderScale, AntiAliasing, Shadows, Detail, Effects, Ambient, Grass, Textures, Reflections, AirLight, WetRoads, GroundRuts };

        // option indices, in PresetSettings' order; the defaults are "high"
        static readonly int[][] Presets =
        {
            new[] { 2, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0 },
            new[] { 4, 4, 2, 1, 1, 0, 1, 0, 0, 0, 0, 1 },
            new[] { 4, 5, 3, 2, 1, 1, 2, 0, 1, 1, 1, 2 },
            new[] { 4, 5, 4, 3, 1, 2, 2, 0, 2, 2, 1, 2 },
        };

        /// <summary>The preset the settings match now, or -1 when they were set one by one.</summary>
        public static int Preset
        {
            get
            {
                for (int p = 0; p < Presets.Length; p++)
                {
                    bool same = true;
                    for (int i = 0; i < PresetSettings.Length && same; i++) same = PresetSettings[i].Index == Presets[p][i];
                    if (same) return p;
                }
                return -1;
            }
            set
            {
                if (value < 0 || value >= Presets.Length) return;
                Take(value);
                PlayerPrefs.Save();
                Apply();
                Changed?.Invoke();
            }
        }

        static void Take(int preset)
        {
            for (int i = 0; i < PresetSettings.Length; i++) PresetSettings[i].Store(Presets[preset][i]);
            // the blur alone needs every pixel's movement drawn first: not on a weak card. No part of the preset, so it can be put back on
            if (preset < 2) MotionBlur.Store(0);
        }

        // the card is timed for up to a second or two: only where nothing moves yet
        static int MeasuredPreset()
        {
            var since = System.Diagnostics.Stopwatch.StartNew();
            while (!CardSpeed.Step() && since.ElapsedMilliseconds < 1500) { }
            return CardSpeed.Suggested();
        }

        public static readonly Setting Shake = new("gfx.shake", "camShake", 2,
            new Option("gfx.off", 0f), new Option("gfx.some", 0.5f), new Option("gfx.normal", 1f));

        public static readonly Setting FieldOfView = new("gfx.fov", "camFov", 1,
            new Option("55", 55f), new Option("60", 60f), new Option("70", 70f), new Option("80", 80f), new Option("90", 90f));

        public static readonly Setting LookSensitivity = new("gfx.sensitivity", "camSensitivity", 2,
            new Option("%50", 0.5f), new Option("%75", 0.75f), new Option("%100", 1f), new Option("%150", 1.5f), new Option("%200", 2f));

        public static readonly Setting InvertLook = new("gfx.invert", "camInvert", 0,
            new Option("gfx.normal", 0f), new Option("gfx.inverted", 1f));

        public static readonly Setting[] Camera = { Shake, FieldOfView, LookSensitivity, InvertLook };

        public static readonly Setting Rumble = new("gfx.rumble", "rumble", 2,
            new Option("gfx.off", 0f), new Option("gfx.light", 0.5f), new Option("gfx.full", 1f));

        public static readonly Setting PadDeadzone = new("gfx.paddeadzone", "padDeadzone", 1,
            new Option("gfx.small", 0.06f), new Option("gfx.normal", 0.12f), new Option("gfx.wide", 0.22f));

        public static readonly Setting PadCurve = new("gfx.padcurve", "padCurve", 1,
            new Option("gfx.direct", 1f), new Option("gfx.normal", 1.4f), new Option("gfx.fine", 1.9f));

        public static readonly Setting[] Pad = { Rumble, PadDeadzone, PadCurve };

        public static event Action Changed;

        /// <summary>These settings back to what the game comes with.</summary>
        public static void Restore(params Setting[] settings)
        {
            foreach (var setting in settings) setting.Restore();
            PlayerPrefs.Save();
            Apply();
            Changed?.Invoke();
        }

        /// <summary>The picture back to a first start: the preset this graphics card can carry, the rest as the game comes.</summary>
        public static void RestorePicture()
        {
            foreach (var setting in All) setting.Restore();
            Preset = Mathf.Min(2, CardSpeed.Suggested());
        }

        static readonly int MapPaintDetailOff = Shader.PropertyToID("_MapPaintDetailOff");

        // a machine that never chose any picture setting starts on the preset its graphics card can carry
        static void PickFirstPreset()
        {
            const string Picked = Prefix + "picked";
            if (PlayerPrefs.HasKey(Picked)) return;
            PlayerPrefs.SetInt(Picked, 1);
            foreach (var setting in PresetSettings)
                if (PlayerPrefs.HasKey(setting.Key)) return;
            // high at most: ultra is asked for, not given
            int preset = Mathf.Min(2, MeasuredPreset());
            Take(preset);
            PlayerPrefs.Save();
            Debug.Log($"[CarParty] First start: graphics preset {PresetNames[preset]} for {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsMemorySize} MB, {CardSpeed.PassMs:0.00} ms a pass");
        }

        /// <summary>The preset (index) for a graphics card: low for those built into the processor and under 3 GB, medium under 6 GB, else high.</summary>
        public static int PresetFor(string card, int megabytes)
        {
            string name = (card ?? "").ToLowerInvariant();
            bool builtIn = name.Contains("intel") && !name.Contains("arc") || name.Contains("radeon") && name.Contains("graphics") && !name.Contains(" rx ");
            return builtIn || megabytes < 3000 ? 0 : megabytes < 5900 ? 1 : 2;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply()
        {
            if (!Application.isEditor) PickFirstPreset();
            // new with an update: a machine kept at low or medium must not start paying for it
            if (!PlayerPrefs.HasKey(AirLight.Key) && Shadows.Index < 3) AirLight.Store(0);
            if (!PlayerPrefs.HasKey(WetRoads.Key) && Shadows.Index < 3) WetRoads.Store(0);
            if (!PlayerPrefs.HasKey(GroundRuts.Key) && Shadows.Index < 3) GroundRuts.Store(Shadows.Index < 2 ? 0 : 1);
            var pipeline = (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline)
                as UniversalRenderPipelineAsset;
            Remember(pipeline);

            bool vsync = VSync.Value > 0f;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = vsync || FrameCap.Value <= 0f ? -1 : (int)FrameCap.Value;
            QualitySettings.maxQueuedFrames = LowLatency.Value > 0f ? 1 : 2;
            QualitySettings.lodBias = Detail.Value;
            QualitySettings.globalTextureMipmapLimit = (int)Textures.Value;
            // low detail drops the map surfaces' detail maps (CarParty/Map Painted)
            Shader.SetGlobalFloat(MapPaintDetailOff, Detail.Value < 0.8f ? 1f : 0f);

            if (!pipeline) return;
            pipeline.renderScale = RenderScale.Value;
            pipeline.msaaSampleCount = Mathf.Max(1, (int)AntiAliasing.Value);
            // temporal and under full size: STP upscales and smooths in one pass
            pipeline.upscalingFilter = AntiAliasing.Value < -1.5f && RenderScale.Value < 0.99f
                ? UpscalingFilterSelection.STP : UpscalingFilterSelection.Auto;
            pipeline.shadowDistance = Shadows.Value;
            if (baseShadowResolution == 0) baseShadowResolution = pipeline.mainLightShadowmapResolution;
            pipeline.mainLightShadowmapResolution = UltraShadows ? Mathf.Max(UltraShadowResolution, baseShadowResolution) : baseShadowResolution;
            SetShadowCost(pipeline, Shadows.Index);
            bool occlusion = Ambient.Value > 0f;
            foreach (var feature in AmbientOcclusion(pipeline))
            {
                feature.SetActive(occlusion);
                if (occlusion) SetHalfResolution(feature, Ambient.Value < 1.5f);
            }
            foreach (var feature in Switched(pipeline))
                feature.SetActive(feature.GetType().Name == ShadowFeature ? ScreenShadows : Reflections.Value > 0f);
        }

        // URP keeps the SSAO settings internal: reach its Downsample flag by name
        static readonly System.Reflection.FieldInfo SsaoSettings = typeof(ScreenSpaceAmbientOcclusion)
            .GetField("m_Settings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

        static bool? HalfResolution(ScriptableRendererFeature feature)
        {
            var settings = SsaoSettings?.GetValue(feature);
            var field = settings?.GetType().GetField("Downsample", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            return field != null ? (bool)field.GetValue(settings) : null;
        }

        public static void SetHalfResolution(ScriptableRendererFeature feature, bool half)
        {
            var settings = SsaoSettings?.GetValue(feature);
            var field = settings?.GetType().GetField("Downsample", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
            field?.SetValue(settings, half);
        }

        static System.Collections.Generic.IEnumerable<ScriptableRendererFeature> AmbientOcclusion(UniversalRenderPipelineAsset pipeline)
        {
            var found = new System.Collections.Generic.List<ScriptableRendererFeature>();
            foreach (var data in pipeline.rendererDataList)
            {
                if (!data) continue;
                foreach (var feature in data.rendererFeatures)
                    if (feature is ScreenSpaceAmbientOcclusion) found.Add(feature);
            }
            return found;
        }

        // both known by name: URP keeps the one internal, the other is there only with its define
        const string ShadowFeature = "ScreenSpaceShadows", ReflectionFeature = "ScreenSpaceReflectionRendererFeature";

        static System.Collections.Generic.List<ScriptableRendererFeature> Switched(UniversalRenderPipelineAsset pipeline)
        {
            var found = new System.Collections.Generic.List<ScriptableRendererFeature>();
            foreach (var data in pipeline.rendererDataList)
            {
                if (!data) continue;
                foreach (var feature in data.rendererFeatures)
                    if (feature && feature.GetType().Name is (ShadowFeature or ReflectionFeature)) found.Add(feature);
            }
            return found;
        }

#if UNITY_EDITOR
        // the project's own values, put back when play stops
        static bool remembering;
        static UniversalRenderPipelineAsset remembered;
        static float originalScale, originalShadows, originalLodBias;
        static UpscalingFilterSelection originalUpscaling;
        static int originalMsaa, originalVSync, originalQueue, originalMipLimit;
        static readonly System.Collections.Generic.List<(ScriptableRendererFeature feature, bool active, bool? half)> originalFeatures = new();

        static void Remember(UniversalRenderPipelineAsset pipeline)
        {
            if (remembering && remembered == pipeline) return;
            Restore();
            remembering = true;
            originalVSync = QualitySettings.vSyncCount;
            originalQueue = QualitySettings.maxQueuedFrames;
            originalLodBias = QualitySettings.lodBias;
            originalMipLimit = QualitySettings.globalTextureMipmapLimit;
            remembered = pipeline;
            if (pipeline)
            {
                originalScale = pipeline.renderScale;
                originalMsaa = pipeline.msaaSampleCount;
                originalUpscaling = pipeline.upscalingFilter;
                originalShadows = pipeline.shadowDistance;
                foreach (var feature in AmbientOcclusion(pipeline)) originalFeatures.Add((feature, feature.isActive, HalfResolution(feature)));
                foreach (var feature in Switched(pipeline)) originalFeatures.Add((feature, feature.isActive, null));
            }
            Application.quitting -= Restore;
            Application.quitting += Restore;
        }

        /// <summary>For the editor's own measuring: the project's values as they were before Apply.</summary>
        public static void PutBack() => Restore();

        static void Restore()
        {
            if (!remembering) return;
            remembering = false;
            QualitySettings.vSyncCount = originalVSync;
            QualitySettings.maxQueuedFrames = originalQueue;
            QualitySettings.lodBias = originalLodBias;
            QualitySettings.globalTextureMipmapLimit = originalMipLimit;
            if (remembered)
            {
                remembered.renderScale = originalScale;
                remembered.msaaSampleCount = originalMsaa;
                remembered.upscalingFilter = originalUpscaling;
                remembered.shadowDistance = originalShadows;
                if (ownShadows.asset == remembered) SetShadowCost(remembered, int.MaxValue);
                ownShadows = default;
                if (baseShadowResolution != 0) remembered.mainLightShadowmapResolution = baseShadowResolution;
            }
            foreach (var (feature, active, half) in originalFeatures)
            {
                if (!feature) continue;
                feature.SetActive(active);
                if (half.HasValue) SetHalfResolution(feature, half.Value);
            }
            originalFeatures.Clear();
            remembered = null;
            baseShadowResolution = 0;
        }
#else
        static void Remember(UniversalRenderPipelineAsset pipeline) { }
#endif
    }
}
