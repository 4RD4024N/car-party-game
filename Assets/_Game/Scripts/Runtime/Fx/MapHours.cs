using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>The hour a race or drift map is played at, tossed by the host with the map (Own: the map as it was lit).</summary>
    public enum MapHour { Own, Sunny, Sunset, Evening }

    /// <summary>
    /// Other hours over a map than the one it was lit for: sun, air and sky of each, put where the map's own light would be
    /// (its rig, or the table of maps without one). A map already lit for the hour keeps its own light, and any other keeps the
    /// side its sun comes from and a little of its air's colour.
    /// </summary>
    public static class MapHours
    {
        static MapHour shown;

        /// <summary>The hour of the map that is up, the same on every machine (GameManager sets it with the map).</summary>
        public static MapHour Shown
        {
            get => shown;
            set
            {
                if (shown == value) return;
                shown = value;
                PartyAtmosphere.Relight();
            }
        }

        /// <summary>The light of a map without a rig while an hour is tossed: its sky and glow. A rig states its own.</summary>
        public static SkyStyle? StyleShown { get; internal set; }
        public static float GlowShown { get; internal set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            shown = MapHour.Own;
            StyleShown = null;
            GlowShown = 0f;
        }

        static readonly MapLighting Sunny = new()
        {
            sunAngles = new Vector3(47f, 0f, 0f), sunColour = new Color(1f, 0.96f, 0.88f), sunIntensity = 1.45f,
            ambientSky = new Color(0.52f, 0.65f, 0.88f), ambientEquator = new Color(0.76f, 0.75f, 0.7f), ambientGround = new Color(0.31f, 0.32f, 0.33f),
            fog = new Color(0.78f, 0.86f, 0.94f), fogDensity = 0.0009f, zenith = new Color(0.22f, 0.47f, 0.85f), sky = SkyStyle.Day,
        };

        static readonly MapLighting Sunset = new()
        {
            sunAngles = new Vector3(15f, 0f, 0f), sunColour = new Color(1f, 0.74f, 0.46f), sunIntensity = 1.5f,
            ambientSky = new Color(0.42f, 0.47f, 0.68f), ambientEquator = new Color(0.8f, 0.62f, 0.5f), ambientGround = new Color(0.26f, 0.23f, 0.26f),
            fog = new Color(0.95f, 0.7f, 0.52f), fogDensity = 0.0013f, zenith = new Color(0.27f, 0.38f, 0.68f), sky = SkyStyle.GoldenHour, glow = 0.15f,
        };

        // the last light on the horizon under a blue night, a thin fog in it; bright enough to race where no lamp stands
        static readonly MapLighting Evening = new()
        {
            sunAngles = new Vector3(34f, 0f, 0f), sunColour = new Color(0.62f, 0.72f, 1f), sunIntensity = 0.55f,
            ambientSky = new Color(0.24f, 0.33f, 0.54f), ambientEquator = new Color(0.28f, 0.32f, 0.43f), ambientGround = new Color(0.13f, 0.15f, 0.2f),
            fog = new Color(0.27f, 0.33f, 0.45f), fogDensity = 0.0048f, zenith = new Color(0.04f, 0.09f, 0.22f), sky = SkyStyle.Night, glow = 0.7f,
        };

        // a dusk with the sun still up is the map's sunset; a low sun in an air that is not warm (a jungle's) is only its day
        static MapHour HourOf(in MapLighting light) => light.sky switch
        {
            SkyStyle.Night => MapHour.Evening,
            SkyStyle.Dusk => MapHour.Sunset,
            SkyStyle.GoldenHour when light.fog.r > light.fog.b * 1.05f => MapHour.Sunset,
            _ => MapHour.Sunny,
        };

        /// <summary>This map's light at the hour: <paramref name="own"/> itself where that is its hour already.</summary>
        public static MapLighting At(MapHour hour, MapLighting own)
        {
            if (hour == MapHour.Own) return own;
            if (HourOf(own) == hour)
            {
                // its own night, with the thin fog every evening gets
                if (hour == MapHour.Evening) own.fogDensity = Mathf.Max(own.fogDensity, 0.0034f);
                return own;
            }
            var light = hour switch { MapHour.Sunset => Sunset, MapHour.Evening => Evening, _ => Sunny };
            light.sunAngles.y = own.sunAngles.y;
            // a desert's air stays dusty and a jungle's green
            float luma = own.fog.r * 0.3f + own.fog.g * 0.55f + own.fog.b * 0.15f;
            if (HourOf(own) == MapHour.Sunny && luma > 0.05f)
                for (int i = 0; i < 3; i++) light.fog[i] *= Mathf.Lerp(1f, own.fog[i] / luma, 0.3f);
            // air kept clear for a map's own reasons (a high pass) stays clearer than others at every hour
            light.fogDensity *= Mathf.Clamp(own.fogDensity / 0.001f, 0.4f, 1f);
            return light;
        }
    }
}
