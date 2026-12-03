using UnityEngine;

namespace CarParty.Fx
{
    /// <summary>Blinking warning light (Gökdelen Tepesi beacons): renderers and optional light on for `on` seconds of every `period`; decoration on local clock.</summary>
    public class SumoRoofBlink : MonoBehaviour
    {
        [SerializeField] float period = 1.5f, on = 0.45f, phase;
        [SerializeField] Light glow;
        [SerializeField] float glowIntensity = 1f;

        Renderer[] renderers;
        bool lit = true;

        public void Configure(float period, float on, float phase, Light light)
        {
            this.period = Mathf.Max(0.1f, period);
            this.on = Mathf.Clamp(on, 0.02f, this.period);
            this.phase = phase;
            glow = light;
            if (light) glowIntensity = light.intensity;
        }

        void Awake() => renderers = GetComponents<Renderer>();

        void Update()
        {
            bool now = Mathf.Repeat(Time.time + phase, period) < on;
            if (now == lit) return;
            lit = now;
            foreach (var r in renderers)
                if (r) r.enabled = now;
            if (glow) glow.intensity = now ? glowIntensity : 0f;
        }
    }
}
