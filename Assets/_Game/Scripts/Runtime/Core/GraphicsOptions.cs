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
                    PlayerPrefs.SetInt(Key, Mathf.Clamp(value, 0, Options.Length - 1));
                    PlayerPrefs.Save();
                    Apply();
                    Changed?.Invoke();
                }
            }

            public float Value => Options[Index].Value;
        }

        public static readonly Setting FrameCap = new("gfx.fpscap", "fpsCap", 5,
            new Option("30", 30), new Option("60", 60), new Option("120", 120), new Option("144", 144),
            new Option("240", 240), new Option("gfx.unlimited", 0));

        public static readonly Setting VSync = new("gfx.vsync", "vsync", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        public static readonly Setting RenderScale = new("gfx.renderscale", "renderScale", 4,
            new Option("%50", 0.5f), new Option("%67", 0.67f), new Option("%75", 0.75f), new Option("%85", 0.85f), new Option("%100", 1f));

        public static readonly Setting AntiAliasing = new("gfx.msaa", "msaa", 0,
            new Option("gfx.off", 1), new Option("2x", 2), new Option("4x", 4), new Option("8x", 8));

        public static readonly Setting Shadows = new("gfx.shadows", "shadows", 3,
            new Option("gfx.off", 0), new Option("gfx.low", 50), new Option("gfx.medium", 100), new Option("gfx.high", 145));

        public static readonly Setting Detail = new("gfx.lod", "lodBias", 2,
            new Option("gfx.low", 0.6f), new Option("gfx.medium", 1f), new Option("gfx.high", 2f), new Option("gfx.ultra", 3f));

        public static readonly Setting Effects = new("gfx.postfx", "postFx", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        public static readonly Setting[] All = { FrameCap, VSync, RenderScale, AntiAliasing, Shadows, Detail, Effects };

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

        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply()
        {
            var pipeline = (QualitySettings.renderPipeline ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline)
                as UniversalRenderPipelineAsset;
            Remember(pipeline);

            bool vsync = VSync.Value > 0f;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            Application.targetFrameRate = vsync || FrameCap.Value <= 0f ? -1 : (int)FrameCap.Value;
            QualitySettings.lodBias = Detail.Value;

            if (!pipeline) return;
            pipeline.renderScale = RenderScale.Value;
            pipeline.msaaSampleCount = (int)AntiAliasing.Value;
            pipeline.shadowDistance = Shadows.Value;
        }

#if UNITY_EDITOR
        // the project's own values, put back when play stops
        static bool remembering;
        static UniversalRenderPipelineAsset remembered;
        static float originalScale, originalShadows, originalLodBias;
        static int originalMsaa, originalVSync;

        static void Remember(UniversalRenderPipelineAsset pipeline)
        {
            if (remembering && remembered == pipeline) return;
            Restore();
            remembering = true;
            originalVSync = QualitySettings.vSyncCount;
            originalLodBias = QualitySettings.lodBias;
            remembered = pipeline;
            if (pipeline)
            {
                originalScale = pipeline.renderScale;
                originalMsaa = pipeline.msaaSampleCount;
                originalShadows = pipeline.shadowDistance;
            }
            Application.quitting -= Restore;
            Application.quitting += Restore;
        }

        static void Restore()
        {
            if (!remembering) return;
            remembering = false;
            QualitySettings.vSyncCount = originalVSync;
            QualitySettings.lodBias = originalLodBias;
            if (remembered)
            {
                remembered.renderScale = originalScale;
                remembered.msaaSampleCount = originalMsaa;
                remembered.shadowDistance = originalShadows;
            }
            remembered = null;
        }
#else
        static void Remember(UniversalRenderPipelineAsset pipeline) { }
#endif
    }
}
