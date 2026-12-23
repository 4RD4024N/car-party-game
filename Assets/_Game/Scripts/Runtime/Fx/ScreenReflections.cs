using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;
#if URP_SCREEN_SPACE_REFLECTION
using UnityEngine.Rendering.Universal;
#endif

namespace CarParty.Fx
{
    /// <summary>What the smooth surfaces (paint, glass, wet ground, ice, polished floors) mirror of the picture itself, by URP's Screen Space
    /// Reflection: where a ray finds nothing on the screen, the map's reflection probe shows as before. Measured for the setting.</summary>
    public static class ScreenReflections
    {
        static Volume volume;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isBatchMode) return;
            var go = new GameObject("ScreenReflections") { hideFlags = HideFlags.DontSave };
            Object.DontDestroyOnLoad(go);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.hideFlags = HideFlags.DontSave;
            volume.sharedProfile = profile;
            Apply();
            GraphicsOptions.Changed -= Apply;
            GraphicsOptions.Changed += Apply;
        }

        static void Apply()
        {
            if (volume) Fill(volume.sharedProfile, (int)GraphicsOptions.Reflections.Value);
        }

        /// <summary>Sets a profile's reflections: 0 none, 1 half size, 2 full size.</summary>
        internal static void Fill(VolumeProfile profile, int quality)
        {
#if URP_SCREEN_SPACE_REFLECTION
            if (!profile.TryGet(out ScreenSpaceReflectionVolumeSettings settings)) settings = profile.Add<ScreenSpaceReflectionVolumeSettings>(true);
            settings.mode.Override(quality > 0 ? ScreenSpaceReflectionVolumeSettings.ReflectionMode.OpaquesOnly : ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
            settings.resolution.Override(quality > 1 ? ScreenSpaceReflectionVolumeSettings.Resolution.Full : ScreenSpaceReflectionVolumeSettings.Resolution.Half);
            settings.upscalingMethod.Override(ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilateral);
            settings.marchingMethod.Override(ScreenSpaceReflectionVolumeSettings.MarchingMethod.Hierarchical);
            settings.maxRaySteps.Override(quality > 1 ? 64 : 48);
            settings.maxRayLength.Override(60f);
            // rough ground does not mirror: no ray for it
            settings.minimumSmoothness.Override(0.5f);
            settings.smoothnessFadeStart.Override(0.65f);
            // a lamp or the sun's glint in the mirror does not flicker as white dots
            settings.clampReflectedColor.Override(true);
            settings.maxColorValue.Override(4f);
            settings.reflectSky.Override(false);
#endif
        }
    }
}
