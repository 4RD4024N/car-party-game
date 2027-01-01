using CarParty.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CarParty.Fx
{
    /// <summary>The sun of a map in daylight: a little harder (a touch more light, darker shadows) and a faint lens flare when
    /// the camera looks into it, a warm glow and a few pale ghosts across the screen. Off at dusk, at night, under cloud, under a
    /// roof, in space and under water; the flare also goes with the Effects setting. Looks only.</summary>
    public sealed class MapSun : MonoBehaviour
    {
        // on top of whatever the map or its hour set: the light a step stronger, its shadows nearer black
        const float SunBoost = 1.1f, ShadowStrength = 0.9f;
        const int CloudsFromDetail = 1; // medium
        const float DayFlare = 0.4f, GoldenFlare = 0.55f;

        static LensFlareDataSRP flareData;

        Light sun;
        LensFlareComponentSRP flare;
        // what the map had before this touched it, and what this left, so a relight by the map is taken as its new own
        float ownIntensity, ownShadow, setIntensity, setShadow;
        bool touched;

        void LateUpdate()
        {
            var style = MapLook.Style;
            bool day = MapLook.Ready && style is SkyStyle.Day or SkyStyle.GoldenHour;
            var light = day ? FindSun() : null;

            if (light != sun)
            {
                Release();
                sun = light;
            }
            bool clouds = sun && GraphicsOptions.Detail.Index >= CloudsFromDetail && CloudShade.Wanted(PartyAtmosphere.MapKey, style);
            CloudShade.Wear(clouds ? sun : null, Time.time);
            if (!sun) return;

            Harden();
            ShowFlare(GraphicsOptions.Effects.Value > 0f ? (style == SkyStyle.GoldenHour ? GoldenFlare : DayFlare) : 0f);
        }

        // the scene's sun as the renderer knows it; a map whose rig never named one: its directional light, looked for now and then
        Light FindSun()
        {
            var light = RenderSettings.sun;
            if (Usable(light)) return light;
            if (Usable(sun)) return sun;
            if (Time.unscaledTime < nextSearch) return null;
            nextSearch = Time.unscaledTime + 1f;
            foreach (var any in FindObjectsByType<Light>())
                if (Usable(any)) return any;
            return null;
        }

        static bool Usable(Light light) => light && light.type == LightType.Directional && light.isActiveAndEnabled;

        float nextSearch;

        void Harden()
        {
            if (!touched || !Mathf.Approximately(sun.intensity, setIntensity) || !Mathf.Approximately(sun.shadowStrength, setShadow))
            {
                ownIntensity = sun.intensity;
                ownShadow = sun.shadowStrength;
                touched = true;
            }
            setIntensity = ownIntensity * SunBoost;
            setShadow = Mathf.Max(ownShadow, ShadowStrength);
            sun.intensity = setIntensity;
            sun.shadowStrength = setShadow;
        }

        void ShowFlare(float intensity)
        {
            if (intensity <= 0f)
            {
                if (flare) flare.enabled = false;
                return;
            }
            if (!flare)
            {
                flare = sun.GetComponent<LensFlareComponentSRP>();
                if (!flare) flare = sun.gameObject.AddComponent<LensFlareComponentSRP>();
                flare.lensFlareData = FlareData();
                // a car or a building in front of the sun takes the flare away
                flare.useOcclusion = true;
                flare.sampleCount = 16;
                flare.allowOffScreen = false;
            }
            flare.intensity = intensity;
            flare.enabled = true;
        }

        void Release()
        {
            if (sun && touched)
            {
                // only what this left: a map that relit since keeps its own
                if (Mathf.Approximately(sun.intensity, setIntensity)) sun.intensity = ownIntensity;
                if (Mathf.Approximately(sun.shadowStrength, setShadow)) sun.shadowStrength = ownShadow;
            }
            if (flare) Destroy(flare);
            flare = null;
            touched = false;
        }

        void OnDisable()
        {
            CloudShade.Wear(null, 0f);
            Release();
        }

        // drawn, not a texture: a soft warm glow on the sun, a thin halo round it and pale ghosts along the line through the
        // middle of the screen (position 0 is the sun, 1 the screen's middle, 2 the sun's mirror)
        static LensFlareDataSRP FlareData()
        {
            if (flareData) return flareData;
            flareData = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            flareData.name = "MapSunFlare";
            flareData.hideFlags = HideFlags.DontSave;
            flareData.elements = new[]
            {
                Element(SRPLensFlareType.Circle, 0f, 2.6f, 0.55f, new Color(1f, 0.93f, 0.78f), fallOff: 0.12f, light: true),
                Element(SRPLensFlareType.Circle, 0f, 0.7f, 0.5f, new Color(1f, 0.98f, 0.92f), fallOff: 0.5f, light: true),
                Ring(0f, 3.4f, 0.06f, new Color(1f, 0.9f, 0.75f)),
                Element(SRPLensFlareType.Polygon, 0.55f, 0.32f, 0.14f, new Color(0.75f, 1f, 0.8f), fallOff: 0.7f),
                Element(SRPLensFlareType.Polygon, 0.85f, 0.18f, 0.18f, new Color(1f, 0.85f, 0.55f), fallOff: 0.6f),
                Element(SRPLensFlareType.Circle, 1.25f, 0.5f, 0.09f, new Color(0.6f, 0.8f, 1f), fallOff: 0.85f),
                Element(SRPLensFlareType.Polygon, 1.6f, 0.42f, 0.12f, new Color(0.8f, 0.75f, 1f), fallOff: 0.75f),
                Element(SRPLensFlareType.Circle, 1.9f, 0.9f, 0.06f, new Color(1f, 0.8f, 0.6f), fallOff: 0.9f),
            };
            return flareData;
        }

        static LensFlareDataElementSRP Element(SRPLensFlareType type, float position, float scale, float intensity, Color tint,
            float fallOff, bool light = false) => new()
        {
            flareType = type,
            position = position,
            uniformScale = scale,
            localIntensity = intensity,
            tint = tint,
            fallOff = fallOff,
            edgeOffset = 0f,
            sideCount = 6,
            sdfRoundness = 0.35f,
            modulateByLightColor = light,
        };

        static LensFlareDataElementSRP Ring(float position, float scale, float intensity, Color tint) => new()
        {
            flareType = SRPLensFlareType.Ring,
            position = position,
            uniformScale = scale,
            localIntensity = intensity,
            tint = tint,
            ringThickness = 0.04f,
            fallOff = 0.5f,
            edgeOffset = 0.1f,
            modulateByLightColor = true,
        };
    }
}
