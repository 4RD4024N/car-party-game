using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Audio
{
    /// <summary>Music (Resources/Music, CC0, see Resources/Sfx/CREDITS.txt): menu, per-mode round pools, results; cross-fades two sources</summary>
    public class MusicPlayer : MonoBehaviour
    {
        readonly struct Song
        {
            public readonly string Path;
            public readonly float Gain;
            public Song(string file, float level, float trim = 1f) { Path = "Music/" + file; Gain = level * trim; }
        }

        // match level stays under the engines; trims even the files out after the importer's peak normalise
        const float MenuLevel = 0.5f, MatchLevel = 0.22f, ResultsLevel = 0.45f;

        static readonly Song[] Menu = { new("Music_Menu", MenuLevel), new("Music_Menu_2", MenuLevel, 0.92f) };
        static readonly Song[] Results = { new("Music_Results", ResultsLevel) };
        static readonly Song Fallback = new("Music_Match", MatchLevel);

        static readonly Song[] Race =
        {
            new("Music_Match", MatchLevel),
            new("Music_Race_1", MatchLevel, 0.82f), new("Music_Race_2", MatchLevel, 0.78f),
            new("Music_Race_3", MatchLevel, 1.20f), new("Music_Race_4", MatchLevel, 1.14f),
            new("Music_Race_5", MatchLevel, 1.24f),
        };
        // Music_Match is Fever Stadium too (Brawl_4 is its climax): only the one here
        static readonly Song[] Brawl =
        {
            new("Music_Brawl_1", MatchLevel, 1.00f), new("Music_Brawl_2", MatchLevel, 1.13f),
            new("Music_Brawl_3", MatchLevel, 1.07f), new("Music_Brawl_4", MatchLevel, 0.91f),
        };
        static readonly Song[] Party =
        {
            new("Music_Party_1", MatchLevel, 0.87f), new("Music_Party_2", MatchLevel, 1.02f),
            new("Music_Party_3", MatchLevel, 1.02f), new("Music_Party_4", MatchLevel, 0.94f),
        };
        static readonly Song[] Night =
        {
            new("Music_Night_1", MatchLevel, 0.86f), new("Music_Night_2", MatchLevel, 1.05f),
            new("Music_Brawl_2", MatchLevel, 1.13f),
        };

        // mode class name to pool; unlisted modes play the brawl pool
        static readonly Dictionary<string, Song[]> PoolOf = new()
        {
            ["RaceMode"] = Race, ["CombatRaceMode"] = Race, ["StuntRaceMode"] = Race, ["MineRaceMode"] = Race,
            ["DriftMode"] = Race,
            ["SpleefMode"] = Party, ["PaintMode"] = Party, ["NumberFloorMode"] = Party, ["RedLightMode"] = Party,
            ["ParkingMode"] = Party, ["DynoMode"] = Party,
            ["NightHuntMode"] = Night, ["LabyrinthMode"] = Night,
        };

        const float Fade = 1.6f, ResultsDelay = 3f;
        const int Silence = -1, MenuSlot = -2, ResultsSlot = -3;

        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] levels = new float[2];
        readonly float[] gains = new float[2];
        int current;
        int slot = Silence;
        Song[] playingPool;
        // the songs heard last, newest at the end: a pick keeps away from them (pools share songs)
        readonly List<string> recent = new();
        const int RecentKept = 8;
        // the next song on its way from the disk: read in the frame it was wanted in, it held the game up for 60 ms
        ResourceRequest coming;
        Song comingSong;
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
            var want = Wanted(out var pool);
            if (want != slot)
            {
                slot = want;
                StartPool(pool);
            }
            else if (coming != null) Arrive();
            // a long round goes on to another song of its pool instead of looping the one (results stay on theirs)
            else if (playingPool != null && playingPool.Length > 1 && slot != ResultsSlot && slot != Silence)
            {
                var playing = sources[current];
                if (playing.clip && playing.isPlaying && playing.clip.length > Fade * 4f && playing.time > playing.clip.length - Fade)
                    StartPool(playingPool);
            }

            float slider = GameSettings.MusicVolume;
            for (int i = 0; i < sources.Length; i++)
            {
                bool on = i == current && slot != Silence && sources[i].clip;
                levels[i] = Mathf.MoveTowards(levels[i], on ? 1f : 0f, Time.unscaledDeltaTime / Fade);
                sources[i].volume = levels[i] * levels[i] * gains[i] * slider;
                if (!on && levels[i] <= 0f && sources[i].isPlaying)
                {
                    sources[i].Stop();
                    sources[i].clip = null;
                }
            }
        }

        void StartPool(Song[] pool)
        {
            playingPool = pool;
            coming = null;
            if (pool == null) Play(Fallback, null);
            else Ask(Pick(pool));
        }

        void Ask(Song song) => (comingSong, coming) = (song, Resources.LoadAsync<AudioClip>(song.Path));

        void Arrive()
        {
            if (!coming.isDone) return;
            var clip = coming.asset as AudioClip;
            coming = null;
            // a missing file falls back to Music_Match
            if (!clip && comingSong.Path != Fallback.Path) Ask(Fallback);
            else Play(comingSong, clip);
        }

        void Play(Song song, AudioClip clip)
        {
            // same file already playing (a one-track pool) carries on
            if (!clip || clip != sources[current].clip)
            {
                current = 1 - current;
                sources[current].Stop();
                sources[current].clip = clip;
                // the results loop; a round's songs play through and hand over to the next
                sources[current].loop = slot == ResultsSlot || playingPool == null || playingPool.Length < 2;
                levels[current] = 0f;
                if (clip) sources[current].Play();
            }
            if (clip)
            {
                gains[current] = song.Gain;
                recent.Remove(song.Path);
                recent.Add(song.Path);
                if (recent.Count > RecentKept) recent.RemoveAt(0);
            }
        }

        // one not heard lately, at random; when all of them were, the one heard longest ago
        Song Pick(Song[] pool)
        {
            var fresh = new List<Song>();
            foreach (var s in pool) if (!recent.Contains(s.Path)) fresh.Add(s);
            if (fresh.Count > 0) return fresh[Random.Range(0, fresh.Count)];
            Song oldest = pool[0];
            int oldestAt = int.MaxValue;
            foreach (var s in pool)
            {
                int at = recent.IndexOf(s.Path);
                if (at < oldestAt)
                {
                    oldestAt = at;
                    oldest = s;
                }
            }
            return oldest;
        }

        int Wanted(out Song[] pool)
        {
            pool = null;
            introCheck -= Time.unscaledDeltaTime;
            if (introCheck <= 0f)
            {
                introCheck = 0.5f;
                introPlaying = FindAnyObjectByType<UI.IntroSequence>();
            }
            if (introPlaying) return Silence;

            var gm = GameManager.Instance;
            if (!gm || !gm.IsSpawned || gm.State == GameState.Lobby)
            {
                matchEndAt = -1f;
                pool = Menu;
                return MenuSlot;
            }
            switch (gm.State)
            {
                case GameState.MatchEnd:
                    if (matchEndAt < 0f) matchEndAt = Time.unscaledTime;
                    if (Time.unscaledTime - matchEndAt < ResultsDelay) return Silence;
                    pool = Results;
                    return ResultsSlot;
                case GameState.Loading:
                    return slot;
                default:
                    matchEndAt = -1f;
                    var mode = gm.Mode;
                    pool = mode && PoolOf.TryGetValue(mode.GetType().Name, out var p) ? p : Brawl;
                    return Mathf.Max(0, gm.RoundNumber);
            }
        }
    }
}
