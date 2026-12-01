using CarParty.Cameras;
using CarParty.Cars;
using CarParty.Core;
using CarParty.Modes;
using CarParty.Players;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CarParty.Fx
{
    /// <summary>
    /// Every machine: the mode's colour grade (<see cref="GameMode.Grade"/>) and the boost's vignette, on a global
    /// post-processing volume above <see cref="PartyAtmosphere"/>'s base look. It eases from one mode's look to the next,
    /// back to the base in the room. The corners darken a little while the followed car boosts. The graphics settings
    /// can turn the post-processing off (<see cref="GraphicsOptions.Effects"/>).
    /// </summary>
    public sealed class ModeGrading : MonoBehaviour
    {
        // The base look's own values (PartyAtmosphere): this volume overrides them, so it starts from them.
        const float BaseExposure = PartyAtmosphere.BaseExposure, BaseContrast = PartyAtmosphere.BaseContrast,
            BaseSaturation = PartyAtmosphere.BaseSaturation, BaseVignette = PartyAtmosphere.BaseVignette;
        const float BoostVignette = 0.12f;
        const float EaseSeconds = 0.8f;

        static ModeGrading instance;

        Volume volume;
        WhiteBalance white;
        ColorAdjustments colour;
        Vignette corners;
        ScreenGrade shown = ScreenGrade.Neutral;
        float boost;
        ChaseCamera chase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Application.isBatchMode || instance) return;
            var go = new GameObject("ModeGrading") { hideFlags = HideFlags.DontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<ModeGrading>();
        }

        void Awake()
        {
            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "ModeGrading";
            profile.hideFlags = HideFlags.DontSave;
            volume.sharedProfile = profile;
            white = profile.Add<WhiteBalance>(true);
            colour = profile.Add<ColorAdjustments>(true);
            corners = profile.Add<Vignette>(true);
            // Over the map volumes too: one restrained bloom everywhere (lamps, neon, sparks, the sun disc - only what
            // is brighter than white), never the strong halo a map's own volume may ask for.
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(PartyAtmosphere.BloomThreshold);
            bloom.intensity.Override(PartyAtmosphere.BloomIntensity);
            bloom.scatter.Override(PartyAtmosphere.BloomScatter);
            bloom.highQualityFiltering.Override(true);
            corners.smoothness.Override(0.4f);
            Apply(ScreenGrade.Neutral, 0f);
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            bool round = gm && gm.IsSpawned && gm.Mode && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            var target = round ? gm.Mode.Grade : ScreenGrade.Neutral;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / (EaseSeconds * 0.35f));
            shown = ScreenGrade.Lerp(shown, target, k);

            // The boost of the car the camera follows (yours, or the one you watch).
            if (!chase) chase = FindAnyObjectByType<ChaseCamera>();
            var followed = chase && chase.Target ? chase.Target.GetComponent<CarController>() : null;
            bool boosting = followed && followed.IsInWorld && followed.IsBoosting;
            boost = Mathf.MoveTowards(boost, boosting ? 1f : 0f, Time.unscaledDeltaTime * (boosting ? 4f : 2f));
            Apply(shown, boost);

            // The graphics settings can switch the post-processing off on the camera.
            var cam = Camera.main;
            if (cam && cam.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                bool on = GraphicsOptions.Effects.Value > 0f;
                if (data.renderPostProcessing != on) data.renderPostProcessing = on;
            }
        }

        void Apply(ScreenGrade grade, float boosting)
        {
            white.temperature.Override(grade.Temperature);
            white.tint.Override(grade.Tint);
            colour.postExposure.Override(BaseExposure + grade.Exposure);
            colour.contrast.Override(Mathf.Clamp(BaseContrast + grade.Contrast, -100f, 100f));
            colour.saturation.Override(Mathf.Clamp(BaseSaturation + grade.Saturation, -100f, 100f));
            colour.colorFilter.Override(grade.Filter);
            corners.intensity.Override(Mathf.Clamp01(BaseVignette + grade.Vignette + BoostVignette * boosting));
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
