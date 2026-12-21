using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// A hard crash of the player's own car rings in the ears: everything heard (music, engines, the rest) goes dull for a
    /// moment through a low-pass on the listener and opens up again, while a faint high whine fades out over it. The whine
    /// skips the listener's filter, so it stays clear while the world is muffled.
    /// </summary>
    public class CrashDeafen : MonoBehaviour
    {
        // equivalent speed (m/s, ImpactEvent) where it starts (a solid smash) and where it is as strong as it gets (a wreck)
        const float From = 9f, Full = 28f;
        // cutoff (Hz) at the dullest: a smash only takes the top off, a wreck leaves a thud; open again above Open
        const float LightCutoff = 6000f, HardCutoff = 380f, Open = 21000f;
        // seconds held dull, then seconds to open back up: a blink for a smash, a few seconds for a wreck
        const float LightHold = 0.05f, HardHold = 0.35f, LightRecover = 0.45f, HardRecover = 3.2f;
        // the whine only past this share of the scale (the hard ones), then louder and longer the harder it was
        const float RingFrom = 0.35f;
        const float LightRing = 0.03f, HardRing = 0.12f, LightFade = 1.2f, HardFade = 3.6f;
        // a second hard crash within this long does not ring again unless it is harder
        const float RingAgain = 2.5f;

        static CrashDeafen instance;
        AudioSource ring;
        AudioLowPassFilter muffle;
        AudioListener ear;
        float weight, hitAt = float.NegativeInfinity, hold, recover = 1f, ringFade = 1f, ringLevel;

        /// <summary>The player's own car hit something this hard (ImpactEvent.equivalent, m/s).</summary>
        public static void Crash(float equivalent)
        {
            if (!float.IsFinite(equivalent) || equivalent < From) return;
            // a film keeps the game's own sound
            if (Cameras.Studio.StudioCam.Active) return;
            if (!instance)
            {
                var go = new GameObject("CrashDeafen");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CrashDeafen>();
            }
            // eased in: the middle of the range stays mild, the top end comes on strong
            float w = Mathf.InverseLerp(From, Full, equivalent);
            instance.Hit(w * w * (3f - 2f * w) * (0.4f + 0.6f * w));
        }

        void Hit(float w)
        {
            float now = Time.unscaledTime;
            bool ringing = now - hitAt < RingAgain;
            // a softer one while a harder one still sounds changes nothing
            if (ringing && w <= weight) return;
            weight = w;
            hitAt = now;
            hold = Mathf.Lerp(LightHold, HardHold, w);
            recover = Mathf.Lerp(LightRecover, HardRecover, w);
            float r = Mathf.InverseLerp(RingFrom, 1f, w);
            ringFade = Mathf.Lerp(LightFade, HardFade, r);
            ringLevel = w > RingFrom ? Mathf.Lerp(LightRing, HardRing, r) : 0f;
            if (ringLevel > 0f)
            {
                if (!ring) ring = MakeRing();
                if (!ring.isPlaying) ring.Play();
            }
            Attach();
        }

        // the filter sits on whichever ear is listening now (the camera may have changed since the last crash)
        void Attach()
        {
            if (ear && ear.isActiveAndEnabled) return;
            if (muffle) muffle.enabled = false;
            ear = null;
            muffle = null;
            foreach (var l in FindObjectsByType<AudioListener>())
                if (l.isActiveAndEnabled) { ear = l; break; }
            if (!ear) return;
            if (!ear.TryGetComponent(out muffle)) muffle = ear.gameObject.AddComponent<AudioLowPassFilter>();
            muffle.lowpassResonanceQ = 1f;
        }

        void Update()
        {
            float t = Time.unscaledTime - hitAt;
            if (muffle)
            {
                // dull straight away, then opening up, slowly at first as hearing comes back
                float back = Mathf.Clamp01((t - hold) / recover);
                back *= back;
                float dull;
                // in octaves, so the opening sounds even (and so the scale between a smash and a wreck)
                dull = Mathf.Exp(Mathf.Lerp(Mathf.Log(LightCutoff), Mathf.Log(HardCutoff), weight));
                float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(dull), Mathf.Log(Open), back));
                muffle.enabled = back < 1f;
                muffle.cutoffFrequency = cutoff;
            }
            if (ring)
            {
                float rise = Mathf.Clamp01(t / 0.04f);
                float fade = Mathf.Clamp01(1f - t / ringFade);
                ring.volume = ringLevel * rise * fade * fade * GameSettings.EffectsVolume;
                if (fade <= 0f && ring.isPlaying) ring.Stop();
            }
        }

        AudioSource MakeRing()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = RingClip();
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 0f;
            // stays clear while the listener's filter dulls the rest
            source.bypassListenerEffects = true;
            source.priority = 0;
            return source;
        }

        // one second of two tones three hertz apart (a whole number of cycles each, so it loops without a click): a high
        // whine that wavers slowly as a real ringing does
        static AudioClip RingClip()
        {
            const int rate = 44100;
            var data = new float[rate];
            for (int i = 0; i < rate; i++)
            {
                float s = (float)i / rate;
                data[i] = 0.6f * Mathf.Sin(2f * Mathf.PI * 3800f * s) + 0.4f * Mathf.Sin(2f * Mathf.PI * 3803f * s);
            }
            var clip = AudioClip.Create("CrashRing", rate, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
