using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>A drift map's own sun, fog, sky and ambient while the camera is there; restored on leaving. The sky kind (<see cref="SkyStyle"/>) is read from the light unless set.</summary>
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
        [Tooltip("Lamps bloom this much over the everyday measure: a floodlit night.")]
        [Range(0f, 1f)] [SerializeField] float glow;
        [Tooltip("The map builds its own sun (a disc, a striped retro sun): the sky draws none over it.")]
        [SerializeField] bool ownSun;

        /// <summary>The camera shows this map's sky while it is here, whatever it cleared to before.</summary>
        public DriftAtmosphere ClearToSky()
        {
            clearToSky = true;
            return this;
        }

        /// <summary>The low mist lies at this height (world), not on what the map's floor is taken for: a deck high over the sea stays clear</summary>
        public DriftAtmosphere MistAt(float height)
        {
            mist = height;
            return this;
        }

        float? mist;

        /// <summary>Where the mist of the map the camera is in now lies, as its own rig says; null: on the ground</summary>
        public static float? MistShown { get; private set; }

        /// <summary>The kind of sky over this map, instead of the one read from its light.</summary>
        public DriftAtmosphere Sky(SkyStyle style)
        {
            sky = style;
            return this;
        }

        /// <summary>Lamps bloom this much (0..1) over the everyday measure.</summary>
        public DriftAtmosphere Glow(float amount)
        {
            glow = amount;
            return this;
        }

        /// <summary>The glow of the map the camera is in now (<see cref="ModeGrading"/>'s bloom).</summary>
        public static float GlowShown { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShown()
        {
            GlowShown = 0f;
            StyleShown = null;
            MistShown = null;
        }

        /// <summary>The kind of sky of the map the camera is in now, as its own rig has it; null where no rig is up.</summary>
        public static SkyStyle? StyleShown { get; private set; }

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

        bool applied;
        readonly List<(Light light, float intensity, Color color, Quaternion rotation)> suns = new();
        bool savedFogOn;
        FogMode savedFogMode;
        Color savedFog, savedSky, savedEquator, savedGround, savedBackground;
        CameraClearFlags savedClear;
        float savedDensity, savedAmbient;
        Material savedSkybox;
        bool ownSky;
        Camera camera;
        SkyLook look;
        // its light at the hour it shows now (MapHours)
        MapLighting now;
        MapHour hour;

        MapLighting Own => new()
        {
            sunAngles = sunAngles, sunColour = sunColour, sunIntensity = sunIntensity, ambientSky = ambientSky, ambientEquator = ambientEquator,
            ambientGround = ambientGround, fog = fogColour, fogDensity = fogDensity, zenith = skyColour, glow = glow,
            sky = MapSky.Resolve(sky != SkyStyle.Auto ? sky : MapSky.StyleFor(gameObject.scene.name), sunAngles, sunColour, sunIntensity,
                fogColour, fogDensity, skyColour),
        };

        void Update()
        {
            var cam = Camera.main;
            bool here = cam && (cam.transform.position - transform.position).sqrMagnitude < reach * reach;
            if (here && (!applied || cam != camera || hour != MapHours.Shown))
            {
                if (applied) Restore();
                Save(cam);
                Apply();
            }
            else if (!here && applied) Restore();
            else if (here) Apply();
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
            savedFogOn = RenderSettings.fog;
            savedFogMode = RenderSettings.fogMode;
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

            savedSkybox = RenderSettings.skybox;
            var partySky = PartyAtmosphere.SkyMaterial;
            ownSky = partySky && (!savedSkybox || savedSkybox == partySky);
            if (ownSky) RenderSettings.skybox = partySky;
            hour = MapHours.Shown;
            now = MapHours.At(hour, Own);
            StyleShown = now.sky;
            MistShown = mist;
            look = MapSky.Build(now);
            if (ownSun)
            {
                look.sunDisc = 0f;
                look.sunGlow *= 0.5f;
                // its sky is styled with its sun: the clouds stay as they were drawn for it
                look.cloudEdge = 0f;
            }
        }

        void Apply()
        {
            GlowShown = now.glow;
            var rotation = Quaternion.Euler(now.sunAngles);
            bool lit = false; // the first one still there: another map's scene going away may take its sun with it
            for (int i = 0; i < suns.Count; i++)
            {
                var light = suns[i].light;
                if (!light) continue;
                light.transform.rotation = rotation;
                light.color = now.sunColour;
                light.intensity = lit ? 0f : now.sunIntensity;
                lit = true;
            }
            Air();
            bool skyUp = ownSky && RenderSettings.skybox && RenderSettings.skybox == PartyAtmosphere.SkyMaterial;
            if (skyUp) PartyAtmosphere.HoldSky(this, look);
            if (camera)
            {
                camera.backgroundColor = now.zenith;
                if (clearToSky) camera.clearFlags = skyUp ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            }
        }

        void Air()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = now.fog;
            RenderSettings.fogDensity = now.fogDensity * MapSky.FogScale;
            RenderSettings.ambientSkyColor = now.ambientSky;
            RenderSettings.ambientEquatorColor = now.ambientEquator;
            RenderSettings.ambientGroundColor = now.ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
        }

#if UNITY_EDITOR
        /// <summary>This map's light put on a scene in the editor as the game would (<see cref="MapStill"/>): its hour, sky and glow.</summary>
        internal (SkyStyle style, SkyLook look, float glow) Light(Light sun, MapHour at)
        {
            now = MapHours.At(at, Own);
            sun.transform.rotation = Quaternion.Euler(now.sunAngles);
            sun.color = now.sunColour;
            sun.intensity = now.sunIntensity;
            MistShown = mist;
            Air();
            return (now.sky, MapSky.Themed(MapSky.Build(now), gameObject.scene.name), now.glow);
        }
#endif

        void Restore()
        {
            applied = false;
            GlowShown = 0f;
            StyleShown = null;
            MistShown = null;
            foreach (var (light, intensity, color, rotation) in suns)
            {
                if (!light) continue;
                light.intensity = intensity;
                light.color = color;
                light.transform.rotation = rotation;
            }
            suns.Clear();
            RenderSettings.fog = savedFogOn;
            RenderSettings.fogMode = savedFogMode;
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
            PartyAtmosphere.Relight();
        }
    }
}
