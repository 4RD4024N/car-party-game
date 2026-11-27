using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>What kind of sky a map has (see <see cref="MapSky"/>). Auto: read from the map's own light.</summary>
    public enum SkyStyle { Auto, Day, GoldenHour, Dusk, Night, Overcast, Indoor, Space, Underwater }

    /// <summary>The colours and amounts the procedural sky (Shaders/PartySkybox) is drawn with.</summary>
    public struct SkyLook
    {
        public Color zenith, mid, horizon, ground, sun, cloudLit, cloudShade;
        public float clouds, stars, sunGlow, sunDisc, haze;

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
        };

        /// <summary>How far apart two looks are (for deciding when the reflections need redoing).</summary>
        public static float Distance(in SkyLook a, in SkyLook b)
        {
            static float D(Color x, Color y) => Mathf.Abs(x.r - y.r) + Mathf.Abs(x.g - y.g) + Mathf.Abs(x.b - y.b);
            return D(a.zenith, b.zenith) + D(a.horizon, b.horizon) + D(a.sun, b.sun) * 0.5f
                   + Mathf.Abs(a.clouds - b.clouds) + Mathf.Abs(a.stars - b.stars) * 0.5f;
        }
    }

    /// <summary>The whole light of a map that brings no light rig of its own (sun, ambient, fog, sky).</summary>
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
    }

    /// <summary>
    /// Every map's sky and, for the maps without their own light rig (<see cref="DriftAtmosphere"/>, ParkingLighting,
    /// WorkshopLighting), its whole light: a table by map scene name (or the "code:Mode" key of an arena built in code).
    /// A map with a DriftAtmosphere keeps its own sun, ambient and fog; only the kind of sky over it comes from here,
    /// <see cref="SkyStyle.Auto"/> (read from the rig's light) unless the table names one (an indoor hall, space).
    /// </summary>
    public static class MapSky
    {
        // ---- Full light, for maps that bring none of their own --------------------------------------------------

        /// <summary>The room's park: a clear, warm afternoon.</summary>
        public static readonly MapLighting Lobby = new()
        {
            sunAngles = new Vector3(40f, -35f, 0f), sunColour = new Color(1f, 0.94f, 0.83f), sunIntensity = 1.3f,
            ambientSky = new Color(0.5f, 0.62f, 0.82f), ambientEquator = new Color(0.78f, 0.74f, 0.66f), ambientGround = new Color(0.3f, 0.3f, 0.33f),
            fog = new Color(0.8f, 0.86f, 0.92f), fogDensity = 0.0011f, zenith = new Color(0.27f, 0.5f, 0.84f), sky = SkyStyle.Day,
        };

        /// <summary>Plain midday.</summary>
        public static readonly MapLighting Day = new()
        {
            sunAngles = new Vector3(52f, -30f, 0f), sunColour = new Color(1f, 0.96f, 0.9f), sunIntensity = 1.35f,
            ambientSky = new Color(0.52f, 0.64f, 0.84f), ambientEquator = new Color(0.74f, 0.74f, 0.7f), ambientGround = new Color(0.3f, 0.31f, 0.33f),
            fog = new Color(0.78f, 0.85f, 0.92f), fogDensity = 0.001f, zenith = new Color(0.24f, 0.47f, 0.82f), sky = SkyStyle.Day,
        };

        /// <summary>High, thin mountain air: crisper and bluer than <see cref="Day"/>, little haze.</summary>
        public static readonly MapLighting Alpine = new()
        {
            sunAngles = new Vector3(46f, -55f, 0f), sunColour = new Color(1f, 0.97f, 0.93f), sunIntensity = 1.4f,
            ambientSky = new Color(0.5f, 0.64f, 0.88f), ambientEquator = new Color(0.7f, 0.73f, 0.74f), ambientGround = new Color(0.28f, 0.3f, 0.32f),
            fog = new Color(0.8f, 0.87f, 0.94f), fogDensity = 0.0007f, zenith = new Color(0.18f, 0.4f, 0.8f), sky = SkyStyle.Day,
        };

        /// <summary>A hazy city day.</summary>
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

        /// <summary>Early evening (a stadium's): the sun almost down, still bright enough to play without lamps.</summary>
        public static readonly MapLighting Evening = new()
        {
            sunAngles = new Vector3(11f, -50f, 0f), sunColour = new Color(1f, 0.7f, 0.48f), sunIntensity = 1.25f,
            ambientSky = new Color(0.42f, 0.46f, 0.62f), ambientEquator = new Color(0.72f, 0.6f, 0.52f), ambientGround = new Color(0.22f, 0.2f, 0.22f),
            fog = new Color(0.84f, 0.64f, 0.54f), fogDensity = 0.001f, zenith = new Color(0.2f, 0.28f, 0.54f), sky = SkyStyle.Dusk,
        };

        /// <summary>The whole light of map <paramref name="mapKey"/> when it brings none of its own.</summary>
        public static MapLighting LightingFor(string mapKey) => mapKey switch
        {
            "Map_Lobby" or "" or null => Lobby,
            "Map_Football" => Evening,
            "Map_Race_CoastalRoad" => GoldenHour,
            "Map_Race_MountainPass" => Alpine,
            "Map_City" => CityHaze,
            _ => Day,
        };

        // ---- The sky over a map with its own light rig ------------------------------------------------------------

        /// <summary>The kind of sky the table names for a map with its own light (Auto: read from that light).</summary>
        public static SkyStyle StyleFor(string sceneName) => sceneName switch
        {
            "Map_Sumo_01_dohyo" or "Map_Sumo_Pinball" or "Map_Hill_01" or "Map_Dyno" => SkyStyle.Indoor, // club, arcade, big top, workshop
            "Map_Sumo_Station" => SkyStyle.Space,
            "Map_Football_Volcano" => SkyStyle.Dusk,
            _ => SkyStyle.Auto,
        };

        /// <summary>Reads what kind of sky a rig's light means (<paramref name="style"/> unless it is Auto).</summary>
        public static SkyStyle Resolve(SkyStyle style, Vector3 sunAngles, Color sun, float sunIntensity, Color fog, float fogDensity, Color sky)
        {
            if (style != SkyStyle.Auto) return style;
            float fogLum = Luma(fog), skyLum = Luma(sky);
            float elevation = Elevation(sunAngles);
            if (Mathf.Max(fogLum, skyLum) < 0.09f || elevation < -2f) return SkyStyle.Night;
            // Dim, but not night: an evening (no white daytime clouds over a dark map).
            if (Mathf.Max(fogLum, skyLum) < 0.2f) return sunIntensity < 0.7f ? SkyStyle.Night : SkyStyle.Dusk;
            if (fogDensity >= 0.0045f) return SkyStyle.Overcast;
            if (elevation <= 12f) return fogLum < 0.35f || sunIntensity < 1f ? SkyStyle.Dusk : SkyStyle.GoldenHour;
            if (elevation <= 30f && sun.r - sun.b > 0.3f) return SkyStyle.GoldenHour;
            Color.RGBToHSV(fog, out _, out float saturation, out _);
            if (saturation < 0.08f && sunIntensity < 1f) return SkyStyle.Overcast;
            return SkyStyle.Day;
        }

        /// <summary>
        /// The sky of kind <paramref name="style"/> (resolved, not Auto) whose horizon is <paramref name="horizon"/> (the
        /// map's fog, so the two meet) and whose top is <paramref name="zenith"/> (deepened from the horizon when the
        /// two are the same colour), lit by a sun of <paramref name="sun"/>.
        /// </summary>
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
            // Daylight clouds are white only under a bright sky; under a dim one they take its colour.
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
                    // A hall's ceiling, a little darker than its haze: no sun, no clouds, no stars.
                    look.zenith = horizon * 0.65f;
                    look.mid = horizon * 0.82f;
                    look.ground = horizon * 0.6f;
                    look.haze = 0.2f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                case SkyStyle.Space:
                    // Stars all round; the map's own sun object is the sun (no disc drawn over it).
                    look.zenith = look.mid = horizon;
                    look.stars = 1f; look.sunGlow = 0.12f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                case SkyStyle.Underwater:
                    // Brighter toward the surface, murky below, nothing in it.
                    look.zenith = Color.Lerp(horizon, sun, 0.25f) * 1.25f;
                    look.mid = Color.Lerp(horizon, look.zenith, 0.4f);
                    look.ground = horizon * 0.45f;
                    look.sunGlow = 0.2f; look.haze = 0.8f;
                    look.cloudLit = look.cloudShade = horizon;
                    break;
                default: // Day
                    look.clouds = 0.42f; look.sunGlow = 0.5f; look.sunDisc = 2.2f; look.haze = 0.45f;
                    look.cloudLit = white;
                    look.cloudShade = Color.Lerp(Color.Lerp(horizon, zenith, 0.5f), new Color(0.6f, 0.64f, 0.7f), 0.5f);
                    break;
            }
            look.zenith.a = look.mid.a = look.cloudLit.a = look.cloudShade.a = look.ground.a = 1f;
            return look;
        }

        /// <summary>The sky of a full <see cref="MapLighting"/>.</summary>
        public static SkyLook Build(in MapLighting lighting) =>
            Build(Resolve(lighting.sky, lighting.sunAngles, lighting.sunColour, lighting.sunIntensity, lighting.fog, lighting.fogDensity, lighting.zenith),
                lighting.zenith, lighting.fog, lighting.sunColour);

        // How high the sun of these Euler angles stands, in degrees (negative: under the horizon).
        static float Elevation(Vector3 sunAngles) => Mathf.Asin(Mathf.Clamp(-(Quaternion.Euler(sunAngles) * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static float Spread(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        // A top of the sky for a map whose rig gave the same colour for the sky and the fog.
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
