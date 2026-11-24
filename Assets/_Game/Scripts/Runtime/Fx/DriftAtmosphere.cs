using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A drift map's own light and air (the mountain pass's golden hour, the canyon's hot haze): while the camera is at
    /// the map the sun takes its angle, colour and strength, and the fog, the sky behind it and the ambient light take
    /// the map's colours. Everything it changed goes back as it was when the camera leaves or the map goes (as the
    /// port's night does, see <see cref="PortDaylight"/>).
    /// </summary>
    public class DriftAtmosphere : MonoBehaviour
    {
        [Tooltip("The camera this near (m): the map's light shows.")]
        [SerializeField] float reach = 900f;

        [SerializeField] Vector3 sunAngles = new(30f, -40f, 0f);
        [SerializeField] Color sunColour = Color.white;
        [SerializeField] float sunIntensity = 1.5f;
        [SerializeField] Color fogColour = new(0.76f, 0.9f, 1f);
        [SerializeField] float fogDensity = 0.0012f;
        [SerializeField] Color skyColour = new(0.5f, 0.7f, 0.95f);
        [SerializeField] Color ambientSky = new(0.44f, 0.72f, 1f), ambientEquator = new(1f, 0.91f, 0.8f), ambientGround = new(0.32f, 0.4f, 0.62f);
        [SerializeField] float ambientIntensity = 1f;
        [Tooltip("The camera clears to the sky colour while here (an arena out in the Playground's sky, whose own skybox is dark).")]
        [SerializeField] bool clearToSky;

        [Tooltip("The map revision's shared look (MapLook, docs/MapRevision/ART_BIBLE.md): a preset in place of the numbers above.")]
        [SerializeField] bool usePreset;
        [SerializeField] MapLookPreset preset;
        [SerializeField] MapLookTweak tweak;
        float shadowStrength = 0.82f;

        /// <summary>The camera clears to this map's sky colour while it is here, not to the skybox.</summary>
        public DriftAtmosphere ClearToSky()
        {
            clearToSky = true;
            return this;
        }

        /// <summary>Shows within <paramref name="metres"/> of here only (maps laid out close together).</summary>
        public DriftAtmosphere Within(float metres)
        {
            reach = metres;
            return this;
        }

        /// <summary>
        /// The map's light from a shared preset (ART_BIBLE §1) rather than numbers of its own: sun, ambient, fog, the sky's
        /// colours and the preset's grade, nudged only as far as <paramref name="mapTweak"/> allows.
        /// </summary>
        public DriftAtmosphere UsePreset(MapLookPreset look, MapLookTweak mapTweak = default)
        {
            usePreset = true;
            preset = look;
            tweak = mapTweak;
            FromPreset();
            return this;
        }

        void FromPreset()
        {
            var s = MapLook.Resolve(preset, tweak);
            Configure(new Vector3(s.SunPitch, s.SunYaw, 0f), s.SunColor, s.SunIntensity, s.FogColor, s.FogDensity, s.MidSky,
                s.AmbientSky, s.AmbientEquator, s.AmbientGround, 1f);
            shadowStrength = s.ShadowStrength;
        }

        void Awake()
        {
            if (usePreset) FromPreset(); // a scene map's saved choice
        }

        public void Configure(Vector3 sunAngles, Color sunColour, float sunIntensity, Color fogColour, float fogDensity, Color skyColour,
            Color ambientSky, Color ambientEquator, Color ambientGround, float ambientIntensity)
        {
            this.sunAngles = sunAngles;
            this.sunColour = sunColour;
            this.sunIntensity = sunIntensity;
            this.fogColour = fogColour;
            this.fogDensity = fogDensity;
            this.skyColour = skyColour;
            this.ambientSky = ambientSky;
            this.ambientEquator = ambientEquator;
            this.ambientGround = ambientGround;
            this.ambientIntensity = ambientIntensity;
        }

        // What it changed, as it was.
        bool applied;
        readonly List<(Light light, float intensity, Color color, Quaternion rotation)> suns = new();
        Color savedFog, savedSky, savedEquator, savedGround, savedBackground;
        Material savedSkybox;
        float savedShadow = 0.82f;
        CameraClearFlags savedClear;
        float savedDensity, savedAmbient;
        Camera camera;

        void Update()
        {
            var cam = Camera.main;
            bool here = cam && (cam.transform.position - transform.position).sqrMagnitude < reach * reach;
            if (here && (!applied || cam != camera))
            {
                if (applied) Restore();
                Save(cam);
                Apply();
            }
            else if (!here && applied) Restore();
            else if (here) Apply(); // kept up against anything else that sets the light while the map is up
        }

        void OnDisable()
        {
            if (applied) Restore();
        }

        void Save(Camera cam)
        {
            applied = true;
            camera = cam;
            suns.Clear();
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.enabled)
                    suns.Add((light, light.intensity, light.color, light.transform.rotation));
            savedFog = RenderSettings.fogColor;
            savedDensity = RenderSettings.fogDensity;
            savedSky = RenderSettings.ambientSkyColor;
            savedEquator = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor;
            savedAmbient = RenderSettings.ambientIntensity;
            savedSkybox = RenderSettings.skybox;
            if (suns.Count > 0 && suns[0].light) savedShadow = suns[0].light.shadowStrength;
            if (camera)
            {
                savedBackground = camera.backgroundColor;
                savedClear = camera.clearFlags;
            }
        }

        void Apply()
        {
            var rotation = Quaternion.Euler(sunAngles);
            bool lit = false; // the first one still there: another map's scene going away may take its sun with it
            for (int i = 0; i < suns.Count; i++)
            {
                var light = suns[i].light;
                if (!light) continue;
                light.transform.rotation = rotation;
                light.color = sunColour;
                // One sun's worth of light, however many directional lights the scenes bring.
                light.intensity = lit ? 0f : sunIntensity;
                if (usePreset && !lit) light.shadowStrength = shadowStrength;
                lit = true;
            }
            RenderSettings.fogColor = fogColour;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            if (usePreset)
            {
                // The preset's sky in place of a flat colour: the camera draws the skybox again.
                var skybox = MapLook.Show(this, MapLook.Resolve(preset, tweak));
                if (skybox && RenderSettings.skybox != skybox)
                {
                    RenderSettings.skybox = skybox;
                    DynamicGI.UpdateEnvironment();
                }
                if (camera)
                {
                    camera.backgroundColor = skyColour;
                    camera.clearFlags = skybox ? CameraClearFlags.Skybox : clearToSky ? CameraClearFlags.SolidColor : camera.clearFlags;
                }
                return;
            }
            if (camera)
            {
                camera.backgroundColor = skyColour;
                if (clearToSky) camera.clearFlags = CameraClearFlags.SolidColor;
            }
        }

        void Restore()
        {
            applied = false;
            bool first = true;
            foreach (var (light, intensity, color, rotation) in suns)
            {
                if (!light) continue;
                if (usePreset && first) light.shadowStrength = savedShadow;
                first = false;
                light.intensity = intensity;
                light.color = color;
                light.transform.rotation = rotation;
            }
            suns.Clear();
            RenderSettings.fogColor = savedFog;
            RenderSettings.fogDensity = savedDensity;
            RenderSettings.ambientSkyColor = savedSky;
            RenderSettings.ambientEquatorColor = savedEquator;
            RenderSettings.ambientGroundColor = savedGround;
            RenderSettings.ambientIntensity = savedAmbient;
            if (usePreset)
            {
                MapLook.Hide(this);
                if (savedSkybox && RenderSettings.skybox != savedSkybox)
                {
                    RenderSettings.skybox = savedSkybox;
                    DynamicGI.UpdateEnvironment();
                }
            }
            if (camera)
            {
                camera.backgroundColor = savedBackground;
                camera.clearFlags = savedClear;
            }
            camera = null;
        }
    }
}
