using CarParty.Core;
using UnityEngine;

namespace CarParty.Audio
{
    /// <summary>
    /// The music (Resources/Music, CC0 - see Resources/Sfx/CREDITS.txt): a track for the menus and the room, a quiet
    /// one under a match, and the results track at the match's end (a moment after the crowd and the fanfare). Two
    /// sources cross-fade between tracks; the level follows the music slider (<see cref="GameSettings.MusicVolume"/>).
    /// Silent during the start-up intro and headless.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        enum Track { None, Menu, Match, Results }

        static readonly string[] Paths = { null, "Music/Music_Menu", "Music/Music_Match", "Music/Music_Results" };
        // Each track's own level under the slider: the match's stays under the engines.
        static readonly float[] Gains = { 0f, 0.5f, 0.22f, 0.45f };
        const float Fade = 1.6f, ResultsDelay = 3f;

        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] levels = new float[2];
        readonly Track[] tracks = new Track[2];
        int current;
        float matchEndAt = -1f, introCheck;
        bool introPlaying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isBatchMode || FindAnyObjectByType<MusicPlayer>()) return;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            go.AddComponent<MusicPlayer>();
        }

        void Awake()
        {
            for (int i = 0; i < sources.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.spatialBlend = 0f;
                source.loop = true;
                source.playOnAwake = false;
                source.volume = 0f;
                source.priority = 32;
                sources[i] = source;
            }
        }

        void Update()
        {
            var want = Wanted();
            if (want != tracks[current])
            {
                // The other source takes the new track; the old one fades out.
                current = 1 - current;
                tracks[current] = want;
                var clip = want == Track.None ? null : Resources.Load<AudioClip>(Paths[(int)want]);
                sources[current].Stop();
                sources[current].clip = clip; // none (no track, or the file missing): silent
                levels[current] = 0f;
                if (clip) sources[current].Play();
            }

            float slider = GameSettings.MusicVolume;
            for (int i = 0; i < sources.Length; i++)
            {
                bool on = i == current && tracks[i] != Track.None && sources[i].clip;
                levels[i] = Mathf.MoveTowards(levels[i], on ? 1f : 0f, Time.unscaledDeltaTime / Fade);
                sources[i].volume = levels[i] * levels[i] * Gains[(int)tracks[i]] * slider;
                if (!on && levels[i] <= 0f && sources[i].isPlaying)
                {
                    sources[i].Stop();
                    sources[i].clip = null;
                }
            }
        }

        Track Wanted()
        {
            introCheck -= Time.unscaledDeltaTime;
            if (introCheck <= 0f)
            {
                introCheck = 0.5f;
                introPlaying = FindAnyObjectByType<UI.IntroSequence>();
            }
            if (introPlaying) return Track.None;

            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned)
            {
                matchEndAt = -1f;
                return Track.Menu;
            }
            switch (gm.State)
            {
                case GameState.Lobby:
                    matchEndAt = -1f;
                    return Track.Menu;
                case GameState.MatchEnd:
                    if (matchEndAt < 0f) matchEndAt = Time.unscaledTime;
                    return Time.unscaledTime - matchEndAt < ResultsDelay ? Track.None : Track.Results;
                case GameState.Loading:
                    return tracks[current];
                default:
                    matchEndAt = -1f;
                    return Track.Match;
            }
        }
    }
}
