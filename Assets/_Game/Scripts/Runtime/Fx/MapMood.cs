using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// What an hour does to the picture, in one table for every map: the tone of shade and light, bloom, haze, the rim on walls,
    /// how far lamps stand out. The hour is the map's own (<see cref="MapLook.Style"/>); whatever changes with it reads it here,
    /// so nothing keeps a list of skies for itself. A mode's <see cref="Modes.ScreenGrade"/> goes on top.
    /// </summary>
    public struct MapMood
    {
        /// <summary>Split toning: the colour leaned on in shade and in light (grey: none).</summary>
        public Color shade, light;
        /// <summary>Over PartyAtmosphere's base.</summary>
        public float contrast, saturation, exposure, vignette;
        public float bloomThreshold, bloomIntensity, bloomScatter;
        /// <summary>Haze: how thick, how much of it on the sky, how much the sun lights it.</summary>
        public float hazeDensity, hazeSky, hazeSun;
        /// <summary>How fast the haze thins with height, and the most of anything it covers.</summary>
        public float hazeFalloff, hazeMost;
        /// <summary>How deep (m) in it the camera may be (below 0: always that far over its thickest): a road down in a valley is not
        /// drowned.</summary>
        public float hazeDeep;
        /// <summary>Share of the sun's and of a lamp's light the air shows, a metre of it (Fx.AirLight).</summary>
        public float shafts, beams;
        /// <summary>Rim light on what stands up, and the sun's share of its colour (the rest is the sky's).</summary>
        public float rim, rimSun;
        /// <summary>A wall's dusty foot: tint and strength.</summary>
        public Color dust;
        /// <summary>How hard leaves move.</summary>
        public float wind;
        /// <summary>How far cars' lamps stand out (1: night), how strong the glare on their glass, the light of a nitro flame.</summary>
        public float lamps, glare, flame;
        /// <summary>The map's small lamps light the ground, bots drive with their lights on, a player's come on by themselves.</summary>
        public bool lampsLight, headlightsDue;
        /// <summary>Share of the sky's light the far mountains keep.</summary>
        public float horizon;
        /// <summary>Under an open sky: haze and wind.</summary>
        public bool open;

        static readonly Color Grey = new(0.5f, 0.5f, 0.5f);

        static MapMood Base => new()
        {
            shade = Grey, light = Grey,
            bloomThreshold = PartyAtmosphere.BloomThreshold, bloomIntensity = PartyAtmosphere.BloomIntensity, bloomScatter = PartyAtmosphere.BloomScatter,
            hazeDensity = 0.0006f, hazeSky = 0.22f, hazeSun = 0.45f, hazeFalloff = 0.07f, hazeMost = 0.22f, hazeDeep = 1000f,
            shafts = 0.003f, beams = 0.0004f,
            rim = 0.3f, rimSun = 0.15f, dust = new Color(0.8f, 0.72f, 0.62f, 0.5f), wind = 1f,
            lamps = 0.12f, flame = 0.7f, horizon = 1f, open = true,
        };

        public static MapMood For(SkyStyle style)
        {
            var m = Base;
            switch (style)
            {
                // cool shade, warm sun
                case SkyStyle.Day:
                    m.shade = new Color(0.47f, 0.5f, 0.56f); m.light = new Color(0.54f, 0.51f, 0.47f);
                    break;
                case SkyStyle.GoldenHour:
                    m.shade = new Color(0.45f, 0.47f, 0.58f); m.light = new Color(0.6f, 0.51f, 0.42f);
                    m.shafts = 0.0045f;
                    m.hazeDensity = 0.0008f; m.hazeSky = 0.28f; m.hazeSun = 0.8f;
                    m.rim = 0.45f; m.rimSun = 0.45f;
                    m.lamps = 0.35f; m.glare = 0.25f; m.flame = 0.9f;
                    break;
                // peach over blue, lamps coming up
                case SkyStyle.Dusk:
                    m.shade = new Color(0.44f, 0.45f, 0.6f); m.light = new Color(0.59f, 0.5f, 0.45f);
                    m.bloomThreshold = 0.9f; m.bloomIntensity = 0.85f; m.bloomScatter = 0.68f;
                    m.shafts = 0.0045f; m.beams = 0.0008f;
                    m.hazeDensity = 0.0009f; m.hazeSky = 0.26f; m.hazeSun = 0.7f;
                    m.rim = 0.45f; m.rimSun = 0.45f;
                    m.lamps = 0.75f; m.glare = 0.6f; m.flame = 1.1f; m.headlightsDue = true;
                    break;
                // blue shade, lamps carry it; the rim parts shapes from the dark
                case SkyStyle.Night:
                    m.shade = new Color(0.43f, 0.47f, 0.6f); m.light = new Color(0.52f, 0.5f, 0.48f);
                    m.contrast = -14f; m.saturation = 0f; m.vignette = 0.04f; m.exposure = 0.75f; // the film curve must not cost the road
                    m.bloomThreshold = 0.9f; m.bloomIntensity = 0.95f; m.bloomScatter = 0.7f;
                    m.shafts = 0.003f; m.beams = 0.001f;
                    m.hazeDensity = 0.0007f; m.hazeSky = 0.2f; m.hazeSun = 0.15f;
                    m.rim = 0.55f; m.dust = new Color(0.7f, 0.68f, 0.66f, 0.35f); m.wind = 1.2f;
                    m.lamps = 1f; m.glare = 1f; m.flame = 1.4f; m.lampsLight = m.headlightsDue = true; m.horizon = 0.6f;
                    break;
                case SkyStyle.Overcast:
                    m.shade = new Color(0.48f, 0.5f, 0.53f); m.light = new Color(0.52f, 0.51f, 0.49f);
                    m.shafts = 0.0005f;
                    m.hazeDensity = 0.0011f; m.hazeSky = 0.3f; m.hazeSun = 0.2f;
                    m.wind = 1.2f; m.lamps = 0.35f;
                    break;
                case SkyStyle.Indoor:
                    m.exposure = 0.12f; m.contrast = -4f;
                    m.shafts = 0f; m.beams = 0.0008f;
                    m.open = false; m.wind = 0f; m.rim = 0.2f; m.lamps = 0.6f; m.glare = 0.5f; m.flame = 0.9f;
                    break;
                case SkyStyle.Underwater:
                    m.shafts = m.beams = 0f;
                    m.open = false; m.wind = 0f; m.lamps = 0.6f; m.glare = 0.5f; m.flame = 0.9f;
                    break;
                case SkyStyle.Space:
                    m.exposure = 0.25f; m.contrast = -6f;
                    m.shafts = m.beams = 0f; // no air
                    m.open = false; m.wind = 0f; m.lamps = 0.6f;
                    break;
            }
            return m;
        }

        /// <summary>The hour's table over the map the camera is in, with that map's own glow.</summary>
        public static MapMood Now
        {
            get
            {
                var mood = For(MapLook.Style).Glowing(Mathf.Max(DriftAtmosphere.GlowShown, MapHours.GlowShown));
                return MapHours.Shown == MapHour.Evening ? mood.Misty() : mood;
            }
        }

        /// <summary>A light mist lying low over the ground: an evening's air.</summary>
        public MapMood Misty()
        {
            var m = this;
            m.hazeDensity = 0.0026f;
            m.hazeFalloff = 0.11f;
            m.hazeMost = 0.3f; // more greys what it lies over, worst on open flat ground
            m.hazeDeep = -1.5f;
            return m;
        }

        /// <summary>Lamps bloom this much (0..1) of the way to a floodlit night's (<see cref="DriftAtmosphere.Glow"/>).</summary>
        public MapMood Glowing(float glow)
        {
            var m = this;
            m.bloomThreshold = Mathf.Lerp(m.bloomThreshold, PartyAtmosphere.NightBloomThreshold, glow);
            m.bloomIntensity = Mathf.Lerp(m.bloomIntensity, PartyAtmosphere.NightBloomIntensity, glow);
            m.bloomScatter = Mathf.Lerp(m.bloomScatter, PartyAtmosphere.NightBloomScatter, glow);
            return m;
        }

        /// <summary>The part the camera's grade shows, eased from one hour to another; the rest is <paramref name="b"/>'s.</summary>
        public static MapMood Lerp(in MapMood a, in MapMood b, float t)
        {
            var m = b;
            m.shade = Color.Lerp(a.shade, b.shade, t);
            m.light = Color.Lerp(a.light, b.light, t);
            m.contrast = Mathf.Lerp(a.contrast, b.contrast, t);
            m.saturation = Mathf.Lerp(a.saturation, b.saturation, t);
            m.exposure = Mathf.Lerp(a.exposure, b.exposure, t);
            m.vignette = Mathf.Lerp(a.vignette, b.vignette, t);
            m.bloomThreshold = Mathf.Lerp(a.bloomThreshold, b.bloomThreshold, t);
            m.bloomIntensity = Mathf.Lerp(a.bloomIntensity, b.bloomIntensity, t);
            m.bloomScatter = Mathf.Lerp(a.bloomScatter, b.bloomScatter, t);
            return m;
        }
    }
}
