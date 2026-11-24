using CarParty.Modes;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The map revision's shared look (docs/MapRevision/ART_BIBLE.md): a handful of lighting presets every flagship map
    /// picks one of, so the maps read as one game. A preset sets the sun, the ambient, the fog, the sky's colours and a
    /// small colour grade on top of <see cref="PartyAtmosphere"/>'s base look; a map may shift it a little
    /// (<see cref="MapLookTweak"/>), never replace it. A map that applies no preset looks as it did.
    /// <para>
    /// A map takes a preset through its <see cref="DriftAtmosphere"/> (the per-map light every arena and scene map already
    /// has): <c>atmosphere.UsePreset(MapLookPreset.Day)</c> in place of <c>Configure(...)</c>.
    /// </para>
    /// </summary>
    public static class MapLook
    {
        /// <summary>Whether a preset is on now (a flagship map's <see cref="DriftAtmosphere"/> is showing it).</summary>
        public static bool Active => owner;

        /// <summary>The grade the preset on now adds to the mode's own (<see cref="ModeGrading"/>); neutral while none is.</summary>
        public static ScreenGrade ActiveGrade => owner ? activeGrade : ScreenGrade.Neutral;

        static Object owner;
        static ScreenGrade activeGrade = ScreenGrade.Neutral;
        static Material sky;

        static readonly int Zenith = Shader.PropertyToID("_ZenithColor");
        static readonly int MidSky = Shader.PropertyToID("_MidSkyColor");
        static readonly int Horizon = Shader.PropertyToID("_HorizonColor");
        static readonly int SkyGround = Shader.PropertyToID("_GroundColor");
        static readonly int SkySun = Shader.PropertyToID("_SunColor");
        static readonly int Clouds = Shader.PropertyToID("_CloudCoverage");
        static readonly int CloudLit = Shader.PropertyToID("_CloudColor");
        static readonly int CloudShade = Shader.PropertyToID("_CloudShadowColor");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            owner = null;
            activeGrade = ScreenGrade.Neutral;
            sky = null;
        }

        /// <summary>The preset's numbers (the art bible's table), shifted by the map's <paramref name="tweak"/>.</summary>
        public static MapLookSettings Resolve(MapLookPreset preset, MapLookTweak tweak = default)
        {
            var s = Settings(preset);
            tweak.ApplyTo(ref s);
            return s;
        }

        /// <summary>The preset's own numbers (the art bible's table).</summary>
        public static MapLookSettings Settings(MapLookPreset preset) => preset switch
        {
            MapLookPreset.GoldenHour => new MapLookSettings
            {
                SunColor = Hex("FFC98A"), SunIntensity = 1.25f, SunPitch = 24f, SunYaw = -35f, ShadowStrength = 0.78f,
                AmbientSky = Hex("8FA9D6"), AmbientEquator = Hex("E8B98C"), AmbientGround = Hex("4A4660"),
                FogColor = Hex("F2C9A0"), FogDensity = 0.0014f,
                Zenith = Hex("3E6FC2"), MidSky = Hex("8FB4E6"), Horizon = Hex("FFC48F"), SkyGround = Hex("5A5068"), CloudCoverage = 0.38f,
                Grade = new ScreenGrade { Temperature = 8f, Saturation = 2f, Filter = Color.white },
            },
            MapLookPreset.Night => new MapLookSettings
            {
                SunColor = Hex("9DB4FF"), SunIntensity = 0.35f, SunPitch = 38f, SunYaw = -35f, ShadowStrength = 0.6f,
                AmbientSky = Hex("2B3A66"), AmbientEquator = Hex("33405E"), AmbientGround = Hex("161B2C"),
                FogColor = Hex("1C2440"), FogDensity = 0.0045f,
                Zenith = Hex("070B1C"), MidSky = Hex("142046"), Horizon = Hex("2E3C6E"), SkyGround = Hex("0B0E18"), CloudCoverage = 0.25f,
                Grade = new ScreenGrade { Temperature = -6f, Saturation = -4f, Exposure = 0.1f, Filter = Color.white },
            },
            MapLookPreset.Interior => new MapLookSettings
            {
                SunColor = Hex("FFF1DC"), SunIntensity = 0.6f, SunPitch = 55f, SunYaw = -35f, ShadowStrength = 0.55f,
                AmbientSky = Hex("C9CFD8"), AmbientEquator = Hex("B5AE9F"), AmbientGround = Hex("4C4A50"),
                FogColor = Hex("8E8A84"), FogDensity = 0.0008f,
                Zenith = Hex("6C7A90"), MidSky = Hex("9AA8BC"), Horizon = Hex("D8D0C2"), SkyGround = Hex("4C4A50"), CloudCoverage = 0.4f,
                Grade = new ScreenGrade { Filter = Color.white },
            },
            _ => new MapLookSettings // Day
            {
                SunColor = Hex("FFF2D6"), SunIntensity = 1.35f, SunPitch = 42f, SunYaw = -35f, ShadowStrength = 0.82f,
                AmbientSky = Hex("70B8FF"), AmbientEquator = Hex("FFE8CC"), AmbientGround = Hex("52669E"),
                FogColor = Hex("C2E6FF"), FogDensity = 0.0012f,
                Zenith = Hex("247AF5"), MidSky = Hex("5CBDFF"), Horizon = Hex("FAE0BD"), SkyGround = Hex("576B8F"), CloudCoverage = 0.46f,
                Grade = new ScreenGrade { Filter = Color.white },
            },
        };

        /// <summary>
        /// <paramref name="who"/> (a map's atmosphere) shows <paramref name="s"/> now: its sky colours on the shared preset
        /// sky, its grade under the mode's. Returns the sky to put up.
        /// </summary>
        public static Material Show(Object who, in MapLookSettings s)
        {
            owner = who;
            activeGrade = s.Grade;
            var skybox = Sky();
            if (!skybox) return null;
            skybox.SetColor(Zenith, s.Zenith);
            skybox.SetColor(MidSky, s.MidSky);
            skybox.SetColor(Horizon, s.Horizon);
            skybox.SetColor(SkyGround, s.SkyGround);
            skybox.SetColor(SkySun, s.SunColor);
            skybox.SetFloat(Clouds, s.CloudCoverage);
            skybox.SetColor(CloudLit, Color.Lerp(Color.white, s.SunColor, 0.25f));
            skybox.SetColor(CloudShade, Color.Lerp(s.MidSky, s.AmbientGround, 0.35f));
            return skybox;
        }

        /// <summary><paramref name="who"/> no longer shows a preset (its map went, or the camera left it).</summary>
        public static void Hide(Object who)
        {
            if (owner != who) return;
            owner = null;
            activeGrade = ScreenGrade.Neutral;
        }

        // The preset's own copy of the party sky (the base one stays as PartyAtmosphere left it).
        static Material Sky()
        {
            if (sky) return sky;
            var shader = Resources.Load<Shader>("Shaders/PartySkybox");
            if (!shader) shader = Shader.Find("CarParty/PartySkybox");
            if (!shader) return null;
            sky = new Material(shader) { name = "MapLookSky", hideFlags = HideFlags.DontSave };
            return sky;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;
    }

    /// <summary>The shared lighting presets (docs/MapRevision/ART_BIBLE.md §1).</summary>
    public enum MapLookPreset
    {
        Day,
        GoldenHour,
        Night,
        Interior,
    }

    /// <summary>One preset's numbers.</summary>
    public struct MapLookSettings
    {
        public Color SunColor;
        public float SunIntensity, SunPitch, SunYaw, ShadowStrength;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color FogColor;
        public float FogDensity;
        public Color Zenith, MidSky, Horizon, SkyGround;
        public float CloudCoverage;
        public ScreenGrade Grade;
    }

    /// <summary>
    /// The little a map may change of its preset (ART_BIBLE §1): where the sun stands (for its composition), how thick the
    /// fog is, and a tint towards the map's own colour on the horizon, fog and ambient. Zero / default: the preset as it is.
    /// </summary>
    [System.Serializable]
    public struct MapLookTweak
    {
        /// <summary>The sun's compass direction in degrees, used when <see cref="OverrideSunYaw"/> is set.</summary>
        public float SunYaw;
        public bool OverrideSunYaw;

        /// <summary>
        /// The sun's height in degrees, used when <see cref="OverrideSunPitch"/> is set: only where the game itself works
        /// from the sun's direction (the greenhouse's sunbeam), never for looks (ART_BIBLE §1).
        /// </summary>
        public float SunPitch;
        public bool OverrideSunPitch;

        /// <summary>The fog's density times this (0: unchanged). Clamped to 0.5..2.</summary>
        public float FogScale;

        /// <summary>The map's identity colour, and how far (0..0.3) the horizon, fog and ambient lean towards it.</summary>
        public Color Tint;
        public float TintAmount;

        internal void ApplyTo(ref MapLookSettings s)
        {
            if (OverrideSunYaw) s.SunYaw = SunYaw;
            if (OverrideSunPitch) s.SunPitch = SunPitch;
            if (FogScale > 0f) s.FogDensity *= Mathf.Clamp(FogScale, 0.5f, 2f);
            float t = Mathf.Clamp(TintAmount, 0f, 0.3f);
            if (t > 0f)
            {
                s.Horizon = Color.Lerp(s.Horizon, Tint, t);
                s.FogColor = Color.Lerp(s.FogColor, Tint, t);
                s.AmbientEquator = Color.Lerp(s.AmbientEquator, Tint, t * 0.5f);
            }
        }
    }
}
