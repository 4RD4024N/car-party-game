using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Core
{
    /// <summary>
    /// This machine's graphics settings, kept in PlayerPrefs like the rest of <see cref="GameSettings"/>: a frame rate
    /// cap, vertical sync, the render scale, anti-aliasing (MSAA), how far shadows reach and how far the detailed
    /// models (LOD) are kept. Each choice is one of a short list (the settings page shows them as chips) and takes
    /// effect at once; all of them are applied again at start-up.
    /// <para>
    /// The render scale, MSAA and the shadow distance live on the render pipeline asset. In the editor the values it
    /// had are put back when play stops, so trying the settings never changes the project's asset.
    /// </para>
    /// </summary>
    public static class GraphicsOptions
    {
        const string Prefix = "carparty.gfx.";

        public readonly struct Option
        {
            // A key of the tables ("gfx.off"), a share ("%50", written as the language writes percentages) or as is ("60").
            readonly string label;
            public readonly float Value;
            public Option(string label, float value) { this.label = label; Value = value; }

            public string Label => label.StartsWith("gfx.") ? Localization.Loc.T(label)
                : label.StartsWith("%") ? Localization.Loc.T("unit.percent", ("v", label.Substring(1))) : label;
        }

        /// <summary>One setting: its name, its choices and the one picked by default.</summary>
        public sealed class Setting
        {
            public readonly string Key;
            readonly string nameKey;
            /// <summary>The setting's name in this machine's language.</summary>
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

        /// <summary>Frames a second at most (0: no cap). Ignored while vertical sync is on.</summary>
        public static readonly Setting FrameCap = new("gfx.fpscap", "fpsCap", 5,
            new Option("30", 30), new Option("60", 60), new Option("120", 120), new Option("144", 144),
            new Option("240", 240), new Option("gfx.unlimited", 0));

        /// <summary>Vertical sync: off, or every refresh of the screen.</summary>
        public static readonly Setting VSync = new("gfx.vsync", "vsync", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        /// <summary>The share of the screen's resolution the 3D is drawn at.</summary>
        public static readonly Setting RenderScale = new("gfx.renderscale", "renderScale", 4,
            new Option("%50", 0.5f), new Option("%67", 0.67f), new Option("%75", 0.75f), new Option("%85", 0.85f), new Option("%100", 1f));

        /// <summary>MSAA samples (1: off).</summary>
        public static readonly Setting AntiAliasing = new("gfx.msaa", "msaa", 0,
            new Option("gfx.off", 1), new Option("2x", 2), new Option("4x", 4), new Option("8x", 8));

        /// <summary>How far (m) shadows are drawn (0: none).</summary>
        public static readonly Setting Shadows = new("gfx.shadows", "shadows", 3,
            new Option("gfx.off", 0), new Option("gfx.low", 50), new Option("gfx.medium", 100), new Option("gfx.high", 145));

        /// <summary>The LOD bias: how far away models keep their detailed versions.</summary>
        public static readonly Setting Detail = new("gfx.lod", "lodBias", 2,
            new Option("gfx.low", 0.6f), new Option("gfx.medium", 1f), new Option("gfx.high", 2f), new Option("gfx.ultra", 3f));

        /// <summary>The post-processing (glow, colour grade, vignette): on or off (Fx.ModeGrading applies it).</summary>
        public static readonly Setting Effects = new("gfx.postfx", "postFx", 1,
            new Option("gfx.off", 0), new Option("gfx.on", 1));

        public static readonly Setting[] All = { FrameCap, VSync, RenderScale, AntiAliasing, Shadows, Detail, Effects };

        // ---- The camera (read by the cameras as they move; nothing to apply) ----

        /// <summary>How hard hits, blasts and bumps shake the view (times the game's own; 0: never).</summary>
        public static readonly Setting Shake = new("gfx.shake", "camShake", 2,
            new Option("gfx.off", 0f), new Option("gfx.some", 0.5f), new Option("gfx.normal", 1f));

        /// <summary>The chase camera's field of view at rest, in degrees (it still widens a little with speed).</summary>
        public static readonly Setting FieldOfView = new("gfx.fov", "camFov", 1,
            new Option("55", 55f), new Option("60", 60f), new Option("70", 70f), new Option("80", 80f), new Option("90", 90f));

        /// <summary>How far the mouse turns the camera (times the game's own).</summary>
        public static readonly Setting LookSensitivity = new("gfx.sensitivity", "camSensitivity", 2,
            new Option("%50", 0.5f), new Option("%75", 0.75f), new Option("%100", 1f), new Option("%150", 1.5f), new Option("%200", 2f));

        /// <summary>The mouse's up and down: moving it up looks up (normal), or down (inverted).</summary>
        public static readonly Setting InvertLook = new("gfx.invert", "camInvert", 0,
            new Option("gfx.normal", 0f), new Option("gfx.inverted", 1f));

        public static readonly Setting[] Camera = { Shake, FieldOfView, LookSensitivity, InvertLook };

        /// <summary>How hard the gamepad rumbles on hits and scrapes (times the game's own; 0: never). See Controls.Rumble.</summary>
        public static readonly Setting Rumble = new("gfx.rumble", "rumble", 2,
            new Option("gfx.off", 0f), new Option("gfx.light", 0.5f), new Option("gfx.full", 1f));

        public static event Action Changed;

        /// <summary>At start-up: every graphics setting back in force.</summary>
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
        // The project's own values (the quality level's and the asset's), put back when play stops.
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
