using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>Fixed pool of 3D one-shot voices; when busy the least audible gives way, hit sounds capped at ImpactVoices</summary>
    public static class OneShotPool
    {
        public static int Size = 24;

        public static int ImpactVoices = 16;

        class Voice
        {
            public AudioSource source;
            public float volume;
            public float near, far;
            public bool logarithmic;
            public bool impact;
            public int group;
        }

        static GameObject root;
        static Voice[] voices;
        static AudioListener listener;
        static float nextListenerSearch;

        public static int Playing(out int impacts)
        {
            impacts = 0;
            if (!Ready()) return 0;
            int playing = 0;
            foreach (var v in voices)
            {
                if (!v.source.isPlaying) continue;
                playing++;
                if (v.impact) impacts++;
            }
            return playing;
        }

        /// <summary>One-shot at a position with short straight fall-off, gone at far m; null when dropped</summary>
        public static AudioSource Play(AudioClip clip, Vector3 position, float volume, float pitch, bool impact = false, int group = 0,
            float far = 90f)
            => Play(clip, position, volume, pitch, false, Mathf.Min(6f, far * 0.5f), far, impact, group);

        public static AudioSource PlayFar(AudioClip clip, Vector3 position, float volume, float pitch, float near, float far)
            => Play(clip, position, volume, pitch, true, near, far, false, 0);

        public static void StopGroup(int group)
        {
            if (group == 0 || !Ready()) return;
            foreach (var v in voices)
                if (v.group == group && v.source.isPlaying) v.source.Stop();
        }

        static AudioSource Play(AudioClip clip, Vector3 position, float volume, float pitch, bool logarithmic, float near,
            float far, bool impact, int group)
        {
            if (!clip || !Ready()) return null;
            Vector3 ear = ListenerPosition(position);
            var voice = PickVoice(Audibility(volume, logarithmic, near, far, Vector3.Distance(position, ear)), impact, ear);
            if (voice == null) return null;

            var source = voice.source;
            if (source.isPlaying) source.Stop();
            source.transform.position = position;
            SoundBank.Configure3D(source);
            source.minDistance = near;
            source.maxDistance = far;
            if (logarithmic)
            {
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = near;
                source.maxDistance = far;
                source.dopplerLevel = 0f;
            }
            source.clip = clip;
            source.volume = volume * GameSettings.EffectsVolume;
            source.pitch = pitch;
            source.Play();

            voice.volume = volume;
            voice.near = near;
            voice.far = far;
            voice.logarithmic = logarithmic;
            voice.impact = impact;
            voice.group = group;
            return source;
        }

        static Voice PickVoice(float audibility, bool impact, Vector3 ear)
        {
            int impacts = 0;
            Voice free = null;
            foreach (var v in voices)
            {
                if (!v.source.isPlaying) { free ??= v; continue; }
                if (v.impact) impacts++;
            }
            bool impactsFull = impact && impacts >= ImpactVoices;
            if (free != null && !impactsFull) return free;

            Voice quietest = null;
            float lowest = float.MaxValue;
            foreach (var v in voices)
            {
                if (!v.source.isPlaying || (impactsFull && !v.impact)) continue;
                float a = Audibility(v, ear);
                if (a < lowest) { lowest = a; quietest = v; }
            }
            return quietest != null && lowest <= audibility ? quietest : null;
        }

        static float Audibility(Voice v, Vector3 ear)
        {
            // a sound nearly over gives way before one just begun
            var s = v.source;
            float left = s.clip ? 1f - Mathf.Clamp01(s.time / Mathf.Max(0.01f, s.clip.length)) : 0f;
            float d = Vector3.Distance(s.transform.position, ear);
            return Audibility(v.volume, v.logarithmic, v.near, v.far, d) * (0.25f + 0.75f * left);
        }

        static float Audibility(float volume, bool logarithmic, float near, float far, float distance)
        {
            if (distance >= far) return 0f;
            float fall = logarithmic
                ? near / Mathf.Max(near, distance)
                : 1f - Mathf.Clamp01((distance - near) / Mathf.Max(0.01f, far - near));
            return volume * fall;
        }

        static Vector3 ListenerPosition(Vector3 fallback)
        {
            if (!listener || !listener.isActiveAndEnabled)
            {
                listener = null;
                if (Time.unscaledTime >= nextListenerSearch)
                {
                    nextListenerSearch = Time.unscaledTime + 1f;
                    listener = Object.FindAnyObjectByType<AudioListener>();
                }
            }
            return listener ? listener.transform.position : fallback;
        }

        static bool Ready()
        {
            if (root) return true;
            if (!Application.isPlaying) return false;
            root = new GameObject("OneShotPool");
            Object.DontDestroyOnLoad(root);
            int size = Mathf.Max(1, Size);
            voices = new Voice[size];
            for (int i = 0; i < size; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(root.transform, false);
                var source = go.AddComponent<AudioSource>();
                SoundBank.Configure3D(source);
                voices[i] = new Voice { source = source };
            }
            return true;
        }
    }
}
