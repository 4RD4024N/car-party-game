using System.Collections.Generic;
using UnityEngine;

namespace CarParty.TrackGen
{
    /// <summary>
    /// A floodlight's lamp: on when the map's sun is weak (the measure the windows and the lamp faces' shader use, so all come
    /// on together) and while the camera is near enough for its pool of light to matter. The lamp face needs nothing.
    /// The few nearest the camera cast shadows; one that joins or leaves them fades its shadow, so none pops.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrackFloodlight : MonoBehaviour
    {
        const float Step = 0.2f;
        const float ShadowDark = 0.9f, ShadowFade = 0.6f;

        const float LightFade = 0.7f;

        /// <summary>How many floodlights light the ground at once: the ones that show most from the camera. The rest glow only.</summary>
        public static int LitLamps = 10;
        /// <summary>How many floodlights cast shadows at once: each one draws what stands round it again.</summary>
        public static int ShadowLamps = 2;

        static readonly List<TrackFloodlight> all = new();
        static readonly List<TrackFloodlight> nearest = new();
        static float nextPick;

        [SerializeField] Light lamp;
        [Tooltip("As bright as this at night (at the prefab's own size; a larger copy reaches further).")]
        [SerializeField] float intensity = 100f;
        [SerializeField] float range = 25f;
        [Tooltip("The light is gone this far from the camera (m), fading over the last quarter; the lamp face still glows.")]
        [SerializeField] float seenTo = 160f;

        static Light sun;
        static float nextSun, night;
        static int nightFrame = -1;
        float next, reach;
        bool casts, chosen;
        // as bright as the night and the distance make it, and how much of that its place among the lit ones gives it
        float level, share = 1f;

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

        void OnEnable()
        {
            all.Add(this);
            share = 0f;
            next = Time.unscaledTime + Random.value * Step;
        }

        void OnDisable() => all.Remove(this);

        void Update()
        {
            FadeShadow(Time.unscaledDeltaTime / ShadowFade);
            FadeLight(Time.unscaledDeltaTime / LightFade);
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Step;
            var camera = Camera.main;
            Show(Night(), camera ? Vector3.Distance(camera.transform.position, transform.position) : 0f);
            if (camera && Time.unscaledTime >= nextPick)
            {
                nextPick = Time.unscaledTime + Step;
                PickLit(all, camera.transform);
                PickShadows(all, camera.transform);
            }
        }

        /// <summary>The lamps whose pools show most from the camera light up from now on, the others go out (<see cref="FadeLight"/>).</summary>
        public static void PickLit(IReadOnlyList<TrackFloodlight> lamps, Transform camera)
        {
            nearest.Clear();
            for (int i = 0; i < lamps.Count; i++)
            {
                var flood = lamps[i];
                if (!flood || !flood.lamp) continue;
                bool was = flood.chosen;
                flood.chosen = false;
                if (flood.level <= 0.01f || LitLamps <= 0) continue;
                float wide = Mathf.Max(1f, flood.range * flood.transform.lossyScale.y);
                // where its light lies, not where it hangs
                var to = flood.lamp.transform.position + flood.lamp.transform.forward * (wide * 0.35f) - camera.position;
                float far = to.magnitude / wide;
                // all of it behind the camera: only when there is room
                if (Vector3.Dot(to, camera.forward) < -wide * 0.5f) far += 10f;
                flood.reach = was ? far * 0.85f : far;
                int place = nearest.Count;
                while (place > 0 && nearest[place - 1].reach > flood.reach) place--;
                if (place >= LitLamps) continue;
                nearest.Insert(place, flood);
                if (nearest.Count > LitLamps) nearest.RemoveAt(LitLamps);
            }
            foreach (var flood in nearest) flood.chosen = true;
        }

        /// <summary>The light moved this share of the way to lit or out.</summary>
        public void FadeLight(float step)
        {
            float to = chosen ? 1f : 0f;
            if (share == to) return;
            share = Mathf.MoveTowards(share, to, step);
            Apply();
        }

        /// <summary>The lamps whose light falls nearest what the camera looks at cast shadows from now on.</summary>
        public static void PickShadows(IReadOnlyList<TrackFloodlight> lamps, Transform camera)
        {
            // the car is a few metres ahead of the camera
            var at = camera.position + camera.forward * 10f;
            nearest.Clear();
            for (int i = 0; i < lamps.Count; i++)
            {
                var flood = lamps[i];
                if (!flood || !flood.lamp) continue;
                float far = Vector3.Distance(flood.lamp.transform.position, at) / Mathf.Max(1f, flood.lamp.range);
                // one that casts already keeps its place over an equal one
                flood.reach = flood.casts ? far * 0.85f : far;
                flood.casts = false;
                if (!flood.lamp.enabled || flood.share < 0.5f || far > 1.2f || ShadowLamps <= 0) continue;
                int place = nearest.Count;
                while (place > 0 && nearest[place - 1].reach > flood.reach) place--;
                if (place >= ShadowLamps) continue;
                nearest.Insert(place, flood);
                if (nearest.Count > ShadowLamps) nearest.RemoveAt(ShadowLamps);
            }
            foreach (var flood in nearest) flood.casts = true;
        }

        /// <summary>The shadow's darkness moved this share of the way to what it should be.</summary>
        public void FadeShadow(float share)
        {
            if (!lamp) return;
            bool has = lamp.shadows != LightShadows.None;
            if (!casts && !has) return;
            float dark = Mathf.MoveTowards(has ? lamp.shadowStrength : 0f, casts ? ShadowDark : 0f, share * ShadowDark);
            lamp.shadowStrength = dark;
            var wanted = casts || dark > 0f ? LightShadows.Soft : LightShadows.None;
            if (lamp.shadows != wanted) lamp.shadows = wanted;
        }

        /// <summary>The lamp as it is at this much night (0..1) seen from this far (m).</summary>
        public void Show(float dark, float distance)
        {
            level = dark * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(seenTo * 0.75f, seenTo, distance)));
            Apply();
        }

        void Apply()
        {
            if (!lamp) return;
            float bright = level * share;
            bool on = bright > 0.01f;
            if (lamp.enabled != on) lamp.enabled = on;
            if (!on) return;
            float size = transform.lossyScale.y;
            lamp.range = range * size;
            lamp.intensity = intensity * size * size * bright;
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
