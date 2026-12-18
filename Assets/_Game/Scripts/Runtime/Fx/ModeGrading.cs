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
    /// <summary>Per-mode colour grade, the boost's vignette and fringe, and the menus' depth of field on a global volume above
    /// PartyAtmosphere's base look; off with graphics Effects.</summary>
    public sealed class ModeGrading : MonoBehaviour
    {
        const float BaseExposure = PartyAtmosphere.BaseExposure, BaseContrast = PartyAtmosphere.BaseContrast,
            BaseSaturation = PartyAtmosphere.BaseSaturation, BaseVignette = PartyAtmosphere.BaseVignette;
        const float BoostVignette = 0.12f, BoostFringe = 0.16f;
        const float EaseSeconds = 0.8f;
        // menu shots (garage, lobby room, showroom): the car sharp, what is behind it soft. A 45 mm lens at f/5.6 blurs the
        // far wall of a room but not the car's own ends
        const float FocusLens = 45f, FocusAperture = 5.6f, FocusFar = 60f;

        static ModeGrading instance;

        Volume volume;
        WhiteBalance white;
        ColorAdjustments colour;
        Vignette corners;
        Bloom bloom;
        float glowShown;
        ChromaticAberration fringe;
        DepthOfField focus;
        SplitToning toning;
        Color shadowsShown = Grey, highlightsShown = Grey;
        static readonly Color Grey = new(0.5f, 0.5f, 0.5f);
        float focusAmount, focusDistance = 8f, focusWanted = 8f;
        int focusFrame = -10;
        bool focusAuto;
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
            // restrained bloom everywhere, only what is brighter than white, never a map volume's strong halo
            bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(PartyAtmosphere.BloomThreshold);
            bloom.intensity.Override(PartyAtmosphere.BloomIntensity);
            bloom.scatter.Override(PartyAtmosphere.BloomScatter);
            bloom.highQualityFiltering.Override(true);
            // a single NaN/Inf or extreme HDR pixel (glancing specular on a car) must not swell into a screen-wide flash
            bloom.clamp.Override(PartyAtmosphere.BloomClamp);
            corners.smoothness.Override(0.4f);
            fringe = profile.Add<ChromaticAberration>(true);
            toning = profile.Add<SplitToning>(true);
            focus = profile.Add<DepthOfField>(true);
            focus.mode.Override(DepthOfFieldMode.Off);
            focus.focalLength.Override(FocusLens);
            focus.aperture.Override(FocusAperture);
            focus.bladeCount.Override(6);
            focus.bladeCurvature.Override(0.8f);
            Apply(ScreenGrade.Neutral, 0f);
        }

        /// <summary>This frame's shot is a menu one looking at <paramref name="point"/>: it stays sharp, the rest softens.</summary>
        public static void FocusOn(Vector3 point)
        {
            if (!instance) return;
            var cam = Camera.main;
            if (!cam) return;
            instance.focusWanted = Mathf.Max(0.5f, Vector3.Dot(point - cam.transform.position, cam.transform.forward));
            instance.focusAuto = false;
            instance.focusFrame = Time.frameCount;
        }

        /// <summary>This frame's shot is a menu one: sharp on whatever lies in the middle of the screen.</summary>
        public static void FocusMiddle()
        {
            if (!instance) return;
            instance.focusAuto = true;
            instance.focusFrame = Time.frameCount;
        }

        void StepFocus()
        {
            float dt = Time.unscaledDeltaTime;
            bool wanted = Time.frameCount - focusFrame <= 1;
            var cam = Camera.main;
            if (wanted && focusAuto && cam)
            {
                var ray = new Ray(cam.transform.position, cam.transform.forward);
                focusWanted = Physics.Raycast(ray, out var hit, FocusFar, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : FocusFar;
            }
            focusAmount = Mathf.MoveTowards(focusAmount, wanted ? 1f : 0f, dt * (wanted ? 1.5f : 4f));
            // the first frame of a shot takes its distance outright, a moving one eases (no pumping as the camera glides)
            focusDistance = focusAmount <= 0.01f ? focusWanted : Mathf.Lerp(focusDistance, focusWanted, 1f - Mathf.Exp(-dt / 0.15f));
            bool on = focusAmount > 0.01f;
            focus.mode.Override(on ? DepthOfFieldMode.Bokeh : DepthOfFieldMode.Off);
            if (!on) return;
            focus.focusDistance.Override(focusDistance);
            // fades in by the lens: a 1 mm lens blurs nothing
            focus.focalLength.Override(Mathf.Lerp(1f, FocusLens, focusAmount));
        }

        void LateUpdate()
        {
            var gm = GameManager.Instance;
            bool round = gm && gm.IsSpawned && gm.Mode && gm.State is GameState.Countdown or GameState.Playing or GameState.RoundEnd;
            var target = round ? gm.Mode.Grade : ScreenGrade.Neutral;
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / (EaseSeconds * 0.35f));
            shown = ScreenGrade.Lerp(shown, target, k);

            if (!chase) chase = FindAnyObjectByType<ChaseCamera>();
            var followed = chase && chase.Target ? chase.Target.GetComponent<CarController>() : null;
            bool boosting = followed && followed.IsInWorld && followed.IsBoosting;
            boost = Mathf.MoveTowards(boost, boosting ? 1f : 0f, Time.unscaledDeltaTime * (boosting ? 4f : 2f));
            Apply(shown, boost);
            Tone(k);
            glowShown = Mathf.Lerp(glowShown, DriftAtmosphere.GlowShown, k);
            bloom.threshold.Override(Mathf.Lerp(PartyAtmosphere.BloomThreshold, PartyAtmosphere.NightBloomThreshold, glowShown));
            bloom.intensity.Override(Mathf.Lerp(PartyAtmosphere.BloomIntensity, PartyAtmosphere.NightBloomIntensity, glowShown));
            bloom.scatter.Override(Mathf.Lerp(PartyAtmosphere.BloomScatter, PartyAtmosphere.NightBloomScatter, glowShown));
            StepFocus();

            var cam = Camera.main;
            if (cam && cam.TryGetComponent(out UniversalAdditionalCameraData data))
            {
                bool on = GraphicsOptions.Effects.Value > 0f;
                if (data.renderPostProcessing != on) data.renderPostProcessing = on;
                var smoothing = GraphicsOptions.CameraAntialiasing;
                if (data.antialiasing != smoothing)
                {
                    data.antialiasing = smoothing;
                    data.antialiasingQuality = AntialiasingQuality.High;
                }
                if (!data.stopNaN) data.stopNaN = true;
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
            fringe.intensity.Override(BoostFringe * boosting);
        }

        // the map's hour in its shadows and lights: cool shade and warm sun by day, peach over blue at dusk, blue nights
        void Tone(float k)
        {
            var (shadows, highlights) = MapLook.Style switch
            {
                SkyStyle.Day => (new Color(0.47f, 0.5f, 0.56f), new Color(0.54f, 0.51f, 0.47f)),
                SkyStyle.GoldenHour => (new Color(0.45f, 0.47f, 0.58f), new Color(0.6f, 0.51f, 0.42f)),
                SkyStyle.Dusk => (new Color(0.44f, 0.45f, 0.6f), new Color(0.59f, 0.5f, 0.45f)),
                SkyStyle.Night => (new Color(0.43f, 0.47f, 0.6f), new Color(0.52f, 0.5f, 0.48f)),
                SkyStyle.Overcast => (new Color(0.48f, 0.5f, 0.53f), new Color(0.52f, 0.51f, 0.49f)),
                _ => (Grey, Grey),
            };
            shadowsShown = Color.Lerp(shadowsShown, shadows, k);
            highlightsShown = Color.Lerp(highlightsShown, highlights, k);
            toning.shadows.Override(shadowsShown);
            toning.highlights.Override(highlightsShown);
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
        }
    }
}
