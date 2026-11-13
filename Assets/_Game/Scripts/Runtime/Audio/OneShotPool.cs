using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// A fixed set of 3D audio sources made once, for every one-shot sound (<see cref="SoundBank.PlayAt"/>,
    /// <see cref="SoundBank.PlayBig"/>, <see cref="SoundBank.PlayImpact"/>): playing a sound makes no GameObject.
    /// When every voice is busy, the least audible one (quietest, furthest from the listener) gives way, unless the
    /// new sound would be even less audible, then the new one is dropped. Hit sounds get at most
    /// <see cref="ImpactVoices"/> of the voices, so a pile-up can not drown out everything else.
    /// </summary>
    public static class OneShotPool
    {
        /// <summary>Voices in the pool. Read when the pool is first made.</summary>
        public static int Size = 24;

        /// <summary>The most voices hit sounds may hold at once.</summary>
        public static int ImpactVoices = 16;

        class Voice
        {
            public AudioSource source;
            public float volume;      // as asked (before the effects volume): how loud it is meant to be
            public float near, far;   // the distance fall-off it was played with
            public bool logarithmic;
            public bool impact;
            public int group;         // the hit event it belongs to (0: none)
        }

        static GameObject root;
        static Voice[] voices;
        static AudioListener listener;
        static float nextListenerSearch;

        /// <summary>How many voices are playing now (all, and hit sounds alone).</summary>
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

        /// <summary>
        /// A one-shot at <paramref name="position"/> with the short, straight fall-off of
        /// <see cref="SoundBank.Configure3D"/>, gone at <paramref name="far"/> m (90 by default). Returns the source
        /// playing it, or null when it was dropped.
        /// </summary>
        public static AudioSource Play(AudioClip clip, Vector3 position, float volume, float pitch, bool impact = false, int group = 0,
            float far = 90f)
            => Play(clip, position, volume, pitch, false, Mathf.Min(6f, far * 0.5f), far, impact, group);

        /// <summary>A one-shot heard far: full out to <paramref name="near"/> m, then falling off like real sound.</summary>
        public static AudioSource PlayFar(AudioClip clip, Vector3 position, float volume, float pitch, float near, float far)
            => Play(clip, position, volume, pitch, true, near, far, false, 0);

        /// <summary>Stops every voice still playing a sound of hit event <paramref name="group"/>.</summary>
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

        /// <summary>
        /// A free voice, else the least audible busy one - among the hit sounds only, when they already hold all the
        /// voices they may. Null when everything that could give way is louder than the new sound.
        /// </summary>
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
            // What is left of it counts too: a sound nearly over gives way before one just begun.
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
