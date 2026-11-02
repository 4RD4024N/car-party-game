using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>
    /// The drift port by day or by night: the drift mode tosses a coin each time the port comes up (every machine told
    /// the same, see DriftMode.PickMapChoice) and it stays so until the port goes. At night the sun is a dim blue moon,
    /// the sky, fog and ambient light are dark, and the harbour's lights are on - the floodlights, the lamps along the
    /// course, the lighthouse's beam sweeping round (on the shared clock, <see cref="PortClock"/>). Only while the camera
    /// is at the port; everything it changed goes back as it was when the camera leaves or the map goes (as the night
    /// hunt's darkness does).
    /// </summary>
    public class PortDaylight : MonoBehaviour
    {
        /// <summary>Every machine: the port is at night this time (set by the drift mode as its map comes up).</summary>
        public static bool Night { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNight() => Night = false;

        const float Reach = 600f; // the camera this near: the port's night shows

        static readonly Color DuskSun = new(1f, 0.55f, 0.3f), MoonSun = new(0.55f, 0.65f, 0.95f);
        static readonly Color NightFog = new(0.035f, 0.05f, 0.09f), DuskFog = new(0.85f, 0.55f, 0.42f);
        static readonly Color NightZenith = new(0.02f, 0.04f, 0.09f);
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ZenithId = Shader.PropertyToID("_SkyZenith");

        [SerializeField] Light[] lamps = System.Array.Empty<Light>();
        [SerializeField] Renderer[] glows = System.Array.Empty<Renderer>();
        [SerializeField] Color glowColour = new(1f, 0.8f, 0.5f);
        [SerializeField] float glowBrightness = 6f;
        [SerializeField] Transform beam;
        [SerializeField] Renderer[] beamRenderers = System.Array.Empty<Renderer>();
        [SerializeField] Color beamColour = new(1f, 0.92f, 0.7f);
        [SerializeField] Renderer[] sea = System.Array.Empty<Renderer>();
        [SerializeField] Color seaZenith = new(0.33f, 0.56f, 0.86f);

        public void Configure(Light[] lamps, Renderer[] glows, Transform beam, Renderer[] beamRenderers, Renderer[] sea)
        {
            this.lamps = lamps;
            this.glows = glows;
            this.beam = beam;
            this.beamRenderers = beamRenderers;
            this.sea = sea;
        }

        float[] lampIntensity;
        Material glow, beamMaterial;
        MaterialPropertyBlock seaBlock;

        // What the day changes, as it was.
        bool applied;
        readonly List<(Light light, float intensity, Color color)> suns = new();
        Color fogColor, ambientSky, ambientEquator, ambientGround, background;
        float ambientIntensity, reflections;
        Material skybox, skyboxCopy;
        Camera camera;
        readonly List<(int id, Color color)> skyColours = new();
        readonly List<(int id, float value)> skyExposure = new();


        void Awake()
        {
            lampIntensity = new float[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) lampIntensity[i] = lamps[i] ? lamps[i].intensity : 0f;
            // Instances: the shared materials (assets) are left as they are.
            if (glows.Length > 0 && glows[0])
            {
                glow = new Material(glows[0].sharedMaterial);
                glow.EnableKeyword("_EMISSION");
                foreach (var r in glows) if (r) r.sharedMaterial = glow;
            }
            if (beamRenderers.Length > 0 && beamRenderers[0])
            {
                beamMaterial = new Material(beamRenderers[0].sharedMaterial);
                foreach (var r in beamRenderers) if (r) r.sharedMaterial = beamMaterial;
            }
            seaBlock = new MaterialPropertyBlock();
        }

        void Update()
        {
            var cam = Camera.main;
            bool here = cam && (cam.transform.position - transform.position).sqrMagnitude < Reach * Reach;
            Show(Night && here, cam);
        }

        /// <summary>The port by night (<paramref name="night"/>) or by day, seen by <paramref name="cam"/>.</summary>
        public void Show(bool night, Camera cam)
        {
            if (lampIntensity == null) Awake();
            float now = PortClock.Now;
            float dark = night && cam ? 1f : 0f;
            Apply(dark, cam);

            // The harbour's lights: on at night, off by day.
            float on = dark;
            for (int i = 0; i < lamps.Length; i++)
            {
                var lamp = lamps[i];
                if (!lamp) continue;
                lamp.enabled = on > 0.01f;
                lamp.intensity = lampIntensity[i] * on;
            }
            if (glow) glow.SetColor(EmissionId, glowColour * (glowBrightness * on));
            if (beam)
            {
                beam.localRotation = Quaternion.Euler(0f, now * 24f, 0f); // once round every 15 s, the same on every machine
                beam.gameObject.SetActive(on > 0.01f);
                if (beamMaterial) beamMaterial.SetColor(BaseColorId, beamColour * (0.35f * on));
            }
            foreach (var r in sea)
            {
                if (!r) continue;
                r.GetPropertyBlock(seaBlock);
                seaBlock.SetColor(ZenithId, Color.Lerp(seaZenith, NightZenith, dark));
                r.SetPropertyBlock(seaBlock);
            }
        }

        void OnDisable() => Apply(0f, null);

        void OnDestroy()
        {
            Apply(0f, null);
            Discard(glow);
            Discard(beamMaterial);
        }

        static void Discard(Object made)
        {
            if (!made) return;
            if (Application.isPlaying) Destroy(made);
            else DestroyImmediate(made);
        }

        void Apply(float dark, Camera cam)
        {
            if (dark <= 0f)
            {
                if (applied) Restore();
                return;
            }
            if (!applied) Save(cam);

            // Warm through dusk and dawn, a dim moon at night.
            float warm = 4f * dark * (1f - dark);
            foreach (var (light, intensity, color) in suns)
            {
                if (!light) continue;
                light.intensity = intensity * Mathf.Lerp(1f, 0.12f, dark);
                light.color = Color.Lerp(Color.Lerp(color, DuskSun, warm * 0.8f), MoonSun, dark * dark);
            }
            float ambient = Mathf.Lerp(1f, 0.22f, dark);
            RenderSettings.ambientIntensity = ambientIntensity * ambient;
            RenderSettings.ambientSkyColor = Tint(ambientSky, ambient, warm);
            RenderSettings.ambientEquatorColor = Tint(ambientEquator, ambient, warm);
            RenderSettings.ambientGroundColor = Tint(ambientGround, ambient, warm);
            RenderSettings.reflectionIntensity = reflections * Mathf.Lerp(1f, 0.25f, dark);
            var fog = Color.Lerp(Color.Lerp(fogColor, DuskFog, warm * 0.6f), NightFog, dark * dark);
            RenderSettings.fogColor = fog;
            if (camera) camera.backgroundColor = fog;
            if (skyboxCopy)
            {
                float sky = Mathf.Lerp(1f, 0.08f, dark);
                foreach (var (id, color) in skyColours) skyboxCopy.SetColor(id, Tint(color, sky, warm));
                foreach (var (id, value) in skyExposure) skyboxCopy.SetFloat(id, value * sky);
            }
        }

        static Color Tint(Color c, float brightness, float warm)
        {
            var warmed = Color.Lerp(c, new Color(c.r * 1.15f, c.g * 0.8f, c.b * 0.65f, c.a), warm * 0.6f);
            return new Color(warmed.r * brightness, warmed.g * brightness, warmed.b * brightness, c.a);
        }

        void Save(Camera cam)
        {
            applied = true;
            suns.Clear();
            foreach (var light in FindObjectsByType<Light>())
                if (light.type == LightType.Directional && light.enabled) suns.Add((light, light.intensity, light.color));
            fogColor = RenderSettings.fogColor;
            ambientSky = RenderSettings.ambientSkyColor;
            ambientEquator = RenderSettings.ambientEquatorColor;
            ambientGround = RenderSettings.ambientGroundColor;
            ambientIntensity = RenderSettings.ambientIntensity;
            reflections = RenderSettings.reflectionIntensity;
            camera = cam;
            if (camera) background = camera.backgroundColor;
            skybox = RenderSettings.skybox;
            skyColours.Clear();
            skyExposure.Clear();
            if (skybox)
            {
                // A copy darkened in its stead: every colour of the sky's shader, and its exposure if it has one.
                skyboxCopy = new Material(skybox);
                var shader = skybox.shader;
                for (int i = 0; i < shader.GetPropertyCount(); i++)
                {
                    int id = shader.GetPropertyNameId(i);
                    var type = shader.GetPropertyType(i);
                    if (type == UnityEngine.Rendering.ShaderPropertyType.Color) skyColours.Add((id, skybox.GetColor(id)));
                    else if (type is UnityEngine.Rendering.ShaderPropertyType.Float or UnityEngine.Rendering.ShaderPropertyType.Range
                             && shader.GetPropertyName(i).ToLowerInvariant().Contains("exposure")) skyExposure.Add((id, skybox.GetFloat(id)));
                }
                RenderSettings.skybox = skyboxCopy;
            }
        }

        void Restore()
        {
            applied = false;
            foreach (var (light, intensity, color) in suns)
            {
                if (!light) continue;
                light.intensity = intensity;
                light.color = color;
            }
            suns.Clear();
            RenderSettings.fogColor = fogColor;
            RenderSettings.ambientSkyColor = ambientSky;
            RenderSettings.ambientEquatorColor = ambientEquator;
            RenderSettings.ambientGroundColor = ambientGround;
            RenderSettings.ambientIntensity = ambientIntensity;
            RenderSettings.reflectionIntensity = reflections;
            if (camera) camera.backgroundColor = background;
            camera = null;
            if (skyboxCopy)
            {
                if (RenderSettings.skybox == skyboxCopy) RenderSettings.skybox = skybox;
                Discard(skyboxCopy);
                skyboxCopy = null;
            }
        }
    }
}
