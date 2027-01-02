using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Kind of sky a map has; Auto reads it from the map's own light.</summary>
    public enum SkyStyle { Auto, Day, GoldenHour, Dusk, Night, Overcast, Indoor, Space, Underwater }

    /// <summary>Colours and amounts the procedural sky is drawn with.</summary>
    public struct SkyLook
    {
        public Color zenith, mid, horizon, ground, sun, cloudLit, cloudShade;
        public float clouds, stars, sunGlow, sunDisc, haze;
        /// <summary>0: soft frayed clouds; 1: crisp two-tone ones (see PartySkybox's _CloudEdge).</summary>
        public float cloudEdge;

        public static SkyLook Lerp(in SkyLook a, in SkyLook b, float t) => new()
        {
            zenith = Color.Lerp(a.zenith, b.zenith, t),
            mid = Color.Lerp(a.mid, b.mid, t),
            horizon = Color.Lerp(a.horizon, b.horizon, t),
            ground = Color.Lerp(a.ground, b.ground, t),
            sun = Color.Lerp(a.sun, b.sun, t),
            cloudLit = Color.Lerp(a.cloudLit, b.cloudLit, t),
            cloudShade = Color.Lerp(a.cloudShade, b.cloudShade, t),
            clouds = Mathf.Lerp(a.clouds, b.clouds, t),
            stars = Mathf.Lerp(a.stars, b.stars, t),
            sunGlow = Mathf.Lerp(a.sunGlow, b.sunGlow, t),
            sunDisc = Mathf.Lerp(a.sunDisc, b.sunDisc, t),
            haze = Mathf.Lerp(a.haze, b.haze, t),
            cloudEdge = Mathf.Lerp(a.cloudEdge, b.cloudEdge, t),
        };

        /// <summary>How far apart two looks are, to decide when reflections need redoing.</summary>
        public static float Distance(in SkyLook a, in SkyLook b)
        {
            static float D(Color x, Color y) => Mathf.Abs(x.r - y.r) + Mathf.Abs(x.g - y.g) + Mathf.Abs(x.b - y.b);
            return D(a.zenith, b.zenith) + D(a.horizon, b.horizon) + D(a.sun, b.sun) * 0.5f
                   + Mathf.Abs(a.clouds - b.clouds) + Mathf.Abs(a.stars - b.stars) * 0.5f;
        }
    }

    /// <summary>Full light of a map with no light rig of its own.</summary>
    public struct MapLighting
    {
        public Vector3 sunAngles;
        public Color sunColour;
        public float sunIntensity;
        public Color ambientSky, ambientEquator, ambientGround;
        public Color fog;
        public float fogDensity;
        public Color zenith;
        public SkyStyle sky;
        /// <summary>Lamps bloom this much (0..1) over the hour's measure.</summary>
        public float glow;
    }

    /// <summary>Per-map sky, and full light for maps without a rig, keyed by scene name or "code:Mode".</summary>
    public static class MapSky
    {

        /// <summary>The room's park: clear, warm afternoon.</summary>
        public static readonly MapLighting Lobby = new()
        {
            sunAngles = new Vector3(40f, -35f, 0f), sunColour = new Color(1f, 0.94f, 0.83f), sunIntensity = 1.3f,
            ambientSky = new Color(0.5f, 0.62f, 0.82f), ambientEquator = new Color(0.78f, 0.74f, 0.66f), ambientGround = new Color(0.3f, 0.3f, 0.33f),
            fog = new Color(0.8f, 0.86f, 0.92f), fogDensity = 0.00035f, zenith = new Color(0.27f, 0.5f, 0.84f), sky = SkyStyle.Day,
            // almost clear (owner, 2026-12-16): about 2 % at the far mountains, 400 m off
        };

        /// <summary>Plain midday.</summary>
        public static readonly MapLighting Day = new()
        {
            sunAngles = new Vector3(52f, -30f, 0f), sunColour = new Color(1f, 0.96f, 0.9f), sunIntensity = 1.35f,
            ambientSky = new Color(0.52f, 0.64f, 0.84f), ambientEquator = new Color(0.74f, 0.74f, 0.7f), ambientGround = new Color(0.3f, 0.31f, 0.33f),
            fog = new Color(0.78f, 0.85f, 0.92f), fogDensity = 0.001f, zenith = new Color(0.24f, 0.47f, 0.82f), sky = SkyStyle.Day,
        };

        /// <summary>High thin mountain air: crisper and bluer than Day, little haze.</summary>
        public static readonly MapLighting Alpine = new()
        {
            sunAngles = new Vector3(46f, -55f, 0f), sunColour = new Color(1f, 0.97f, 0.93f), sunIntensity = 1.4f,
            ambientSky = new Color(0.5f, 0.64f, 0.88f), ambientEquator = new Color(0.7f, 0.73f, 0.74f), ambientGround = new Color(0.28f, 0.3f, 0.32f),
            fog = new Color(0.8f, 0.87f, 0.94f), fogDensity = 0.0007f, zenith = new Color(0.18f, 0.4f, 0.8f), sky = SkyStyle.Day,
        };

        /// <summary>Combat Summit: clear high mountain air so deep valleys stay readable at speed.</summary>
        public static readonly MapLighting CombatSummit = new()
        {
            sunAngles = new Vector3(46f, -55f, 0f), sunColour = new Color(1f, 0.97f, 0.93f), sunIntensity = 1.45f,
            ambientSky = new Color(0.5f, 0.64f, 0.88f), ambientEquator = new Color(0.7f, 0.73f, 0.74f), ambientGround = new Color(0.28f, 0.3f, 0.32f),
            fog = new Color(0.8f, 0.87f, 0.94f), fogDensity = 0.0003f, zenith = new Color(0.18f, 0.4f, 0.8f), sky = SkyStyle.Day,
        };

        /// <summary>Hazy city day.</summary>
        public static readonly MapLighting CityHaze = new()
        {
            sunAngles = new Vector3(48f, 25f, 0f), sunColour = new Color(1f, 0.95f, 0.88f), sunIntensity = 1.3f,
            ambientSky = new Color(0.52f, 0.6f, 0.74f), ambientEquator = new Color(0.72f, 0.7f, 0.66f), ambientGround = new Color(0.3f, 0.29f, 0.3f),
            fog = new Color(0.8f, 0.82f, 0.84f), fogDensity = 0.0014f, zenith = new Color(0.36f, 0.52f, 0.76f), sky = SkyStyle.Day,
        };

        /// <summary>Low warm sun, long shadows.</summary>
        public static readonly MapLighting GoldenHour = new()
        {
            sunAngles = new Vector3(18f, -40f, 0f), sunColour = new Color(1f, 0.8f, 0.56f), sunIntensity = 1.45f,
            ambientSky = new Color(0.44f, 0.5f, 0.66f), ambientEquator = new Color(0.8f, 0.66f, 0.52f), ambientGround = new Color(0.26f, 0.23f, 0.24f),
            fog = new Color(0.92f, 0.76f, 0.6f), fogDensity = 0.0009f, zenith = new Color(0.3f, 0.42f, 0.68f), sky = SkyStyle.GoldenHour,
        };

        /// <summary>The red desert's late afternoon, as on its drift map: long shadows off the rock, warm sun, blue in the shade.</summary>
        public static readonly MapLighting DesertLate = new()
        {
            sunAngles = new Vector3(21f, 118f, 0f), sunColour = new Color(1f, 0.8f, 0.58f), sunIntensity = 1.65f,
            ambientSky = new Color(0.52f, 0.62f, 0.86f), ambientEquator = new Color(0.95f, 0.74f, 0.58f), ambientGround = new Color(0.5f, 0.34f, 0.26f),
            fog = new Color(0.93f, 0.74f, 0.57f), fogDensity = 0.0012f, zenith = new Color(0.45f, 0.62f, 0.88f), sky = SkyStyle.GoldenHour,
        };

        /// <summary>Open sand under a high white sun, low enough to draw the dunes' crests.</summary>
        public static readonly MapLighting DesertNoon = new()
        {
            sunAngles = new Vector3(38f, -62f, 0f), sunColour = new Color(1f, 0.94f, 0.82f), sunIntensity = 1.45f,
            ambientSky = new Color(0.5f, 0.63f, 0.86f), ambientEquator = new Color(0.86f, 0.77f, 0.63f), ambientGround = new Color(0.44f, 0.35f, 0.25f),
            fog = new Color(0.9f, 0.83f, 0.72f), fogDensity = 0.001f, zenith = new Color(0.24f, 0.48f, 0.82f), sky = SkyStyle.Day,
        };

        /// <summary>Early evening: sun almost down, still bright enough to play without lamps.</summary>
        public static readonly MapLighting Evening = new()
        {
            sunAngles = new Vector3(11f, -50f, 0f), sunColour = new Color(1f, 0.7f, 0.48f), sunIntensity = 1.25f,
            ambientSky = new Color(0.42f, 0.46f, 0.62f), ambientEquator = new Color(0.72f, 0.6f, 0.52f), ambientGround = new Color(0.22f, 0.2f, 0.22f),
            fog = new Color(0.84f, 0.64f, 0.54f), fogDensity = 0.001f, zenith = new Color(0.2f, 0.28f, 0.54f), sky = SkyStyle.Dusk,
        };

        /// <summary>Share of a map's own fog density that is used (presets and DriftAtmosphere alike; a mode's gameplay fog,
        /// night hunt or the haunt, keeps its own). Turned well down on 2026-12-16: the owner found the air thick everywhere.</summary>
        public const float FogScale = 0.35f;

        /// <summary>Whole light of a map that brings none of its own.</summary>
        public static MapLighting LightingFor(string mapKey) => mapKey switch
        {
            "Map_Lobby" or "" or null => Lobby,
            "Map_Race_Forest" => GoldenHour,
            "Map_Race_Summit" => Alpine,
            "Map_Race_DesertCanyon" => DesertLate,
            "Map_Race_DesertDunes" => DesertNoon,
            "Map_Race_AirportTerminal" => GoldenHour,
            "Map_Combat_Gen_Summit" => CombatSummit,
            _ => Day,
        };


        /// <summary>Sky the table names for a map with its own light (Auto: read from that light).</summary>
        public static SkyStyle StyleFor(string sceneName) => sceneName switch
        {
            "Map_Hill_01" or "Map_Dyno" => SkyStyle.Indoor,
            _ => SkyStyle.Auto,
        };

        /// <summary>Reads what kind of sky a rig's light means; style wins unless it is Auto.</summary>
        public static SkyStyle Resolve(SkyStyle style, Vector3 sunAngles, Color sun, float sunIntensity, Color fog, float fogDensity, Color sky)
        {
            if (style != SkyStyle.Auto) return style;
            float fogLum = Luma(fog), skyLum = Luma(sky);
            float elevation = Elevation(sunAngles);
            if (Mathf.Max(fogLum, skyLum) < 0.09f || elevation < -2f) return SkyStyle.Night;
            if (Mathf.Max(fogLum, skyLum) < 0.2f) return sunIntensity < 0.7f ? SkyStyle.Night : SkyStyle.Dusk;
            if (fogDensity >= 0.0045f) return SkyStyle.Overcast;
            if (elevation <= 12f) return fogLum < 0.35f || sunIntensity < 1f ? SkyStyle.Dusk : SkyStyle.GoldenHour;
            if (elevation <= 30f && sun.r - sun.b > 0.3f) return SkyStyle.GoldenHour;
            Color.RGBToHSV(fog, out _, out float saturation, out _);
            if (saturation < 0.08f && sunIntensity < 1f) return SkyStyle.Overcast;
            return SkyStyle.Day;
        }

        /// <summary>Sky of a resolved style: horizon is the map's fog, zenith deepened from it if the same colour, lit by sun.</summary>
        public static SkyLook Build(SkyStyle style, Color zenith, Color horizon, Color sun)
        {
            horizon.a = zenith.a = sun.a = 1f;
            if (Spread(zenith, horizon) < 0.08f) zenith = Deepen(style, horizon);
            var look = new SkyLook
            {
                zenith = zenith,
                horizon = horizon,
                mid = Color.Lerp(horizon, zenith, 0.55f),
                ground = horizon * 0.55f,
                sun = sun,
            };
            look.ground.a = 1f;
            // clouds are white only under a bright sky, else they take its colour
            var white = Color.Lerp(horizon * 1.1f, new Color(0.97f, 0.97f, 0.96f), Mathf.Clamp01(Luma(horizon) / 0.55f));
            switch (style)
            {
                case SkyStyle.GoldenHour:
                    look.clouds = 0.36f; look.sunGlow = 0.75f; look.sunDisc = 2.4f; look.haze = 0.6f;
                    look.cloudLit = Color.Lerp(white, sun, 0.45f);
                    look.cloudShade = Color.Lerp(zenith, horizon, 0.3f) * 0.85f;
                    break;
                case SkyStyle.Dusk:
                    look.clouds = 0.3f; look.sunGlow = 0.8f; look.sunDisc = 1.8f; look.haze = 0.65f; look.stars = 0.2f;
                    look.cloudLit = Color.Lerp(horizon, sun, 0.5f) * 1.1f;
                    look.cloudShade = zenith * 0.9f;
                    break;
                case SkyStyle.Night:
                    look.clouds = 0.18f; look.sunGlow = 0.12f; look.sunDisc = 0.5f; look.haze = 0.3f; look.stars = 0.85f;
                    look.cloudLit = zenith * 1.6f + new Color(0.03f, 0.03f, 0.04f);
                    look.cloudShade = zenith * 0.8f;
                    look.ground = horizon * 0.4f;
                    break;
                case SkyStyle.Overcast:
                    look.clouds = 0.86f; look.sunGlow = 0.15f; look.sunDisc = 0.35f; look.haze = 0.7f;
                    look.cloudLit = horizon * 1.06f;
                    look.cloudShade = horizon * 0.74f;
                    break;
                case SkyStyle.Indoor:
                    look.zenith = horizon * 0.65f;
                    look.mid = horizon * 0.82f;
                    look.ground = horizon * 0.6f;
                    look.haze = 0.2f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                case SkyStyle.Space:
                    look.zenith = look.mid = horizon;
                    look.stars = 1f; look.sunGlow = 0.12f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                case SkyStyle.Underwater:
                    look.zenith = Color.Lerp(horizon, sun, 0.25f) * 1.25f;
                    look.mid = Color.Lerp(horizon, look.zenith, 0.4f);
                    look.ground = horizon * 0.45f;
                    look.sunGlow = 0.2f; look.haze = 0.8f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                default:
                    look.clouds = 0.42f; look.sunGlow = 0.65f; look.sunDisc = 2.6f; look.haze = 0.45f;
                    look.cloudLit = white;
                    look.cloudShade = Color.Lerp(Color.Lerp(horizon, zenith, 0.5f), new Color(0.6f, 0.64f, 0.7f), 0.5f);
                    break;
            }
            // the open skies get the world's bold forms; the enclosed ones have no clouds to shape
            look.cloudEdge = style switch
            {
                SkyStyle.Overcast => 0.35f,
                SkyStyle.Night => 0.6f,
                SkyStyle.Indoor or SkyStyle.Space or SkyStyle.Underwater => 0f,
                _ => 0.75f,
            };
            look.zenith.a = look.mid.a = look.cloudLit.a = look.cloudShade.a = look.ground.a = 1f;
            return look;
        }

        enum SkyTheme { None, Arid, Cold, Sea }

        static string themeKey;
        static SkyTheme theme;

        static readonly string[] AridWords = { "desert", "wadi", "mars", "savanna", "west", "canyon", "salt", "dune" };
        static readonly string[] ColdWords = { "ski", "icelake", "_ice", "snow", "summit", "fjord", "alpine", "frost" };
        static readonly string[] SeaWords = { "beach", "pirate", "marina", "_port", "ferry", "bayou", "island", "lighthouse", "harbor", "kiyi", "coast" };

        static SkyTheme ThemeOf(string mapKey)
        {
            if (mapKey == themeKey) return theme;
            themeKey = mapKey;
            string key = (mapKey ?? string.Empty).ToLowerInvariant();
            static bool Any(string key, string[] words)
            {
                foreach (var w in words)
                    if (key.Contains(w)) return true;
                return false;
            }
            theme = Any(key, AridWords) ? SkyTheme.Arid : Any(key, ColdWords) ? SkyTheme.Cold : Any(key, SeaWords) ? SkyTheme.Sea : SkyTheme.None;
            return theme;
        }

        public static bool IsAridMap(string mapKey) => ThemeOf(mapKey) == SkyTheme.Arid;
        public static bool IsColdMap(string mapKey) => ThemeOf(mapKey) == SkyTheme.Cold;

        /// <summary>The map's theme read from its name in its open sky: a dry one clear and warm at the horizon, a cold one
        /// pale and soft, a seaside one with big crisp clouds. Enclosed skies and maps that draw their own sun stay as they are</summary>
        public static SkyLook Themed(SkyLook look, string mapKey)
        {
            if (look.cloudEdge <= 0f) return look;
            switch (ThemeOf(mapKey))
            {
                case SkyTheme.Arid:
                    look.clouds *= 0.35f;
                    look.haze = Mathf.Min(1f, look.haze + 0.15f);
                    look.horizon = Color.Lerp(look.horizon, new Color(0.98f, 0.86f, 0.66f), 0.18f);
                    look.mid = Color.Lerp(look.mid, look.horizon, 0.1f);
                    break;
                case SkyTheme.Cold:
                    look.zenith = Color.Lerp(look.zenith, new Color(0.32f, 0.55f, 0.9f), 0.2f);
                    look.horizon = Color.Lerp(look.horizon, new Color(0.9f, 0.95f, 1f), 0.2f);
                    look.clouds = Mathf.Min(0.6f, look.clouds * 1.15f);
                    look.cloudEdge = Mathf.Max(0.05f, look.cloudEdge - 0.15f);
                    look.cloudLit = Color.Lerp(look.cloudLit, Color.white, 0.2f);
                    break;
                case SkyTheme.Sea:
                    look.clouds = Mathf.Max(look.clouds, 0.48f);
                    look.cloudEdge = Mathf.Min(1f, look.cloudEdge + 0.15f);
                    look.zenith = Color.Lerp(look.zenith, new Color(0.18f, 0.45f, 0.85f), 0.15f);
                    break;
            }
            look.zenith.a = look.mid.a = look.horizon.a = look.cloudLit.a = 1f;
            return look;
        }

        /// <summary>Sky of a full MapLighting.</summary>
        public static SkyLook Build(in MapLighting lighting) =>
            Build(Resolve(lighting.sky, lighting.sunAngles, lighting.sunColour, lighting.sunIntensity, lighting.fog, lighting.fogDensity, lighting.zenith),
                lighting.zenith, lighting.fog, lighting.sunColour);

        static float Elevation(Vector3 sunAngles) => Mathf.Asin(Mathf.Clamp(-(Quaternion.Euler(sunAngles) * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static float Spread(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        // top of the sky for a map whose rig gave the same colour for sky and fog
        static Color Deepen(SkyStyle style, Color horizon) => style switch
        {
            SkyStyle.Day => Color.Lerp(horizon, new Color(0.24f, 0.46f, 0.82f), 0.55f),
            SkyStyle.GoldenHour => Color.Lerp(horizon, new Color(0.3f, 0.4f, 0.66f), 0.5f),
            SkyStyle.Dusk => Color.Lerp(horizon, new Color(0.16f, 0.16f, 0.34f), 0.55f),
            SkyStyle.Overcast => horizon * 0.86f,
            _ => horizon * 0.5f,
        };
    }
}
