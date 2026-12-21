using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// While the player's nitro burns, everything heard goes brighter and thinner: a high-pass on the listener takes the low
    /// end away (CarAudio also raises the wind and the engine's pitch). The burn opens with a thump and a rising rush of air,
    /// both past the filter so they keep their weight.
    /// </summary>
    public class BoostHearing : MonoBehaviour
    {
        // cutoff (Hz) at rest (nothing taken) and at full boost; a touch of resonance lifts what is just above it
        const float Rest = 10f, Boosting = 560f, Resonance = 1.6f;
        // the kick at the start: how loud, and how long after one before another may play
        const float KickLevel = 0.5f, KickAgain = 0.6f;
        // seconds to come in and to go: eased both ways, so it swells and settles rather than switching
        const float In = 0.5f, Out = 0.9f;

        static BoostHearing instance;
        static float wanted;
        AudioListener ear;
        AudioHighPassFilter thin;
        AudioSource kick;
        float level, kickedAt = float.NegativeInfinity;
        bool wasOn;

        /// <summary>Per frame from the HUD: how much the player's car is boosting now (0..1).</summary>
        public static void Drive(float boosting)
        {
            wanted = Mathf.Clamp01(boosting);
            if (instance || wanted <= 0f) return;
            var go = new GameObject("BoostHearing");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BoostHearing>();
        }

        void Update()
        {
            float target = Cameras.Studio.StudioCam.Active ? 0f : wanted;
            bool on = target > 0.25f;
            if (on && !wasOn && Time.unscaledTime - kickedAt > KickAgain) Kick(target);
            wasOn = on;
            float rate = Time.unscaledDeltaTime / (target > level ? In : Out);
            level = Mathf.MoveTowards(level, target, rate);
            // the HUD stops calling when it is not up (menus, loading): let go then
            wanted = Mathf.MoveTowards(wanted, 0f, Time.unscaledDeltaTime * 4f);
            if (level <= 0.001f)
            {
                if (thin) thin.enabled = false;
                return;
            }
            if (!ear || !ear.isActiveAndEnabled)
            {
                if (thin) thin.enabled = false;
                thin = null;
                ear = null;
                foreach (var l in FindObjectsByType<AudioListener>())
                    if (l.isActiveAndEnabled) { ear = l; break; }
                if (!ear) return;
                if (!ear.TryGetComponent(out thin)) thin = ear.gameObject.AddComponent<AudioHighPassFilter>();
            }
            thin.enabled = true;
            float eased = level * level * (3f - 2f * level);
            // in octaves, so it moves evenly
            thin.cutoffFrequency = Mathf.Exp(Mathf.Lerp(Mathf.Log(Rest), Mathf.Log(Boosting), eased));
            thin.highpassResonanceQ = Mathf.Lerp(1f, Resonance, eased);
        }

        void Kick(float strength)
        {
            kickedAt = Time.unscaledTime;
            if (!kick)
            {
                kick = gameObject.AddComponent<AudioSource>();
                kick.clip = KickClip();
                kick.playOnAwake = false;
                kick.spatialBlend = 0f;
                kick.bypassListenerEffects = true;
                kick.priority = 0;
            }
            kick.volume = KickLevel * Mathf.Lerp(0.6f, 1f, strength) * Core.GameSettings.EffectsVolume;
            kick.pitch = Random.Range(0.95f, 1.05f);
            kick.Play();
        }

        // a low thump that dies in a fifth of a second, under a rush of air whose band sweeps up as it swells and fades
        static AudioClip KickClip()
        {
            const int rate = 44100;
            const float seconds = 0.9f;
            int n = (int)(rate * seconds);
            var data = new float[n];
            var random = new System.Random(7);
            float low = 0f, band = 0f, phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / rate;
                float thumpHz = Mathf.Lerp(90f, 45f, Mathf.Clamp01(t / 0.2f));
                phase += thumpHz / rate;
                float thump = Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Exp(-t / 0.07f);
                float noise = (float)(random.NextDouble() * 2.0 - 1.0);
                float hz = Mathf.Lerp(500f, 4200f, Mathf.Clamp01(t / 0.55f));
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / rate);
                low += (noise - low) * a;
                band += (low - band) * 0.03f;
                float swell = Mathf.Clamp01(t / 0.06f) * Mathf.Exp(-Mathf.Max(0f, t - 0.15f) / 0.28f);
                data[i] = thump * 0.8f + (low - band) * 1.4f * swell;
            }
            var clip = AudioClip.Create("BoostKick", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
