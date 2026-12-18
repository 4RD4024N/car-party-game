using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// A floodlight's lamp: on when the map's sun is weak (the measure the windows and the lamp faces' shader use, so all come
    /// on together) and while the camera is near enough for its pool of light to matter. The lamp face needs nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackFloodlight : MonoBehaviour
    {
        const float Step = 0.2f;

        [SerializeField] Light lamp;
        [Tooltip("As bright as this at night (at the prefab's own size; a larger copy reaches further).")]
        [SerializeField] float intensity = 100f;
        [SerializeField] float range = 25f;
        [Tooltip("The light is gone this far from the camera (m), fading over the last quarter; the lamp face still glows.")]
        [SerializeField] float seenTo = 160f;

        static Light sun;
        static float nextSun, night;
        static int nightFrame = -1;
        float next;

        public Light Lamp => lamp;

        public void Set(Light light, float brightness, float reach, float seen)
        {
            lamp = light;
            intensity = brightness;
            range = reach;
            seenTo = seen;
        }

        /// <summary>The lamp taken away: the face glows alone.</summary>
        public void FaceOnly()
        {
            if (lamp) lamp.gameObject.SetActive(false);
            enabled = false;
        }

        void OnEnable() => next = Time.unscaledTime + Random.value * Step;

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Step;
            var camera = Camera.main;
            Show(Night(), camera ? Vector3.Distance(camera.transform.position, transform.position) : 0f);
        }

        /// <summary>The lamp as it is at this much night (0..1) seen from this far (m).</summary>
        public void Show(float dark, float distance)
        {
            if (!lamp) return;
            float level = dark * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(seenTo * 0.75f, seenTo, distance)));
            bool on = level > 0.01f;
            if (lamp.enabled != on) lamp.enabled = on;
            if (!on) return;
            float size = transform.lossyScale.y;
            lamp.range = range * size;
            lamp.intensity = intensity * size * size * level;
        }

        /// <summary>0 in daylight, 1 at night, by the sun over the map.</summary>
        public static float Night()
        {
            if (nightFrame == Time.frameCount) return night;
            nightFrame = Time.frameCount;
            if ((!sun || !sun.isActiveAndEnabled) && Time.unscaledTime >= nextSun)
            {
                nextSun = Time.unscaledTime + 1f;
                sun = RenderSettings.sun;
                if (!sun || !sun.isActiveAndEnabled)
                    foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                        if (light.type == LightType.Directional && light.enabled) sun = light;
            }
            return night = sun ? Darkness(sun.color, sun.intensity) : 0f;
        }

        public static float Darkness(Color colour, float strength)
        {
            var c = colour.linear * strength;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, c.r * 0.3f + c.g * 0.55f + c.b * 0.15f));
        }
    }
}
