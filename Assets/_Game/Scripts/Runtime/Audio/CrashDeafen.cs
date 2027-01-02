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

        static CrashDeafen instance;
        AudioSource ring;
        AudioLowPassFilter muffle;
        AudioListener ear;
        readonly HearingShock shock = new();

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
            shock.Hit(w);
            if (shock.Ringing)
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
            shock.Step(Time.unscaledDeltaTime);
            if (muffle)
            {
                muffle.enabled = shock.Dull;
                muffle.cutoffFrequency = Mathf.Min(shock.Cutoff, AudioSettings.outputSampleRate * 0.45f);
            }
            if (ring)
            {
                ring.volume = shock.Ring * GameSettings.EffectsVolume;
                if (!shock.Ringing && ring.isPlaying) ring.Stop();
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
