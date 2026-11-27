using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// A drift map's own light and air (the mountain pass's golden hour, the canyon's hot haze): while the camera is at
    /// the map the sun takes its angle, colour and strength, and the fog, the sky behind it and the ambient light take
    /// the map's colours. Everything it changed goes back as it was when the camera leaves or the map goes (as the
    /// port's night does, see <see cref="PortDaylight"/>).
    /// <para>
    /// The sky is PartyAtmosphere's procedural one, drawn in this map's colours: the sky colour at the top, the fog's at
    /// the horizon, this sun's in the corona, and a kind of sky (<see cref="SkyStyle"/>: stars at night, a dark ceiling
    /// in a hall) that is read from the light unless set (<see cref="Sky"/>, or <see cref="MapSky.StyleFor"/> by scene).
    /// </para>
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
        [Tooltip("The camera shows this map's sky while here, whatever it cleared to before (the procedural sky in this map's " +
                 "colours; a flat sky colour where that sky is missing).")]
        [SerializeField] bool clearToSky;
        [Tooltip("The kind of sky over this map. Auto: read from the light above (or named for the scene, see MapSky).")]
        [SerializeField] SkyStyle sky = SkyStyle.Auto;
        [Tooltip("The map builds its own sun (a disc, a striped retro sun): the sky draws none over it.")]
        [SerializeField] bool ownSun;

        /// <summary>The camera shows this map's sky while it is here, whatever it cleared to before.</summary>
        public DriftAtmosphere ClearToSky()
        {
            clearToSky = true;
            return this;
        }

        /// <summary>The kind of sky over this map, instead of the one read from its light.</summary>
        public DriftAtmosphere Sky(SkyStyle style)
        {
            sky = style;
            return this;
        }

        /// <summary>The map builds its own sun: the sky draws no disc over it.</summary>
        public DriftAtmosphere OwnSun()
        {
            ownSun = true;
            return this;
        }

        /// <summary>Shows within <paramref name="metres"/> of here only (maps laid out close together).</summary>
        public DriftAtmosphere Within(float metres)
        {
            reach = metres;
            return this;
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
        CameraClearFlags savedClear;
        float savedDensity, savedAmbient;
        Material savedSkybox;
        bool ownSky; // the procedural sky put up by this map
        Camera camera;
        SkyLook look;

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
            if (camera)
            {
                savedBackground = camera.backgroundColor;
                savedClear = camera.clearFlags;
            }

            // The procedural sky, unless another rig has a skybox of its own up.
            savedSkybox = RenderSettings.skybox;
            var partySky = PartyAtmosphere.SkyMaterial;
            ownSky = partySky && (!savedSkybox || savedSkybox == partySky);
            if (ownSky) RenderSettings.skybox = partySky;
            var style = sky != SkyStyle.Auto ? sky : MapSky.StyleFor(gameObject.scene.name);
            look = MapSky.Build(MapSky.Resolve(style, sunAngles, sunColour, sunIntensity, fogColour, fogDensity, skyColour),
                skyColour, fogColour, sunColour);
            if (ownSun)
            {
                look.sunDisc = 0f;
                look.sunGlow *= 0.5f;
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
                lit = true;
            }
            RenderSettings.fogColor = fogColour;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            bool skyUp = ownSky && RenderSettings.skybox && RenderSettings.skybox == PartyAtmosphere.SkyMaterial;
            if (skyUp) PartyAtmosphere.HoldSky(this, look);
            if (camera)
            {
                camera.backgroundColor = skyColour;
                if (clearToSky) camera.clearFlags = skyUp ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            }
        }

        void Restore()
        {
            applied = false;
            foreach (var (light, intensity, color, rotation) in suns)
            {
                if (!light) continue;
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
            // None before: the procedural sky stays up (it is the room's own; a rig that wants none takes it down itself).
            if (ownSky && savedSkybox && RenderSettings.skybox == PartyAtmosphere.SkyMaterial) RenderSettings.skybox = savedSkybox;
            ownSky = false;
            if (camera)
            {
                camera.backgroundColor = savedBackground;
                camera.clearFlags = savedClear;
            }
            camera = null;
            PartyAtmosphere.ReleaseSky(this);
        }
    }
}
