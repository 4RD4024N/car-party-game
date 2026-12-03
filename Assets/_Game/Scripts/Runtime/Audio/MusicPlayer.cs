using System.Collections.Generic;
using CarParty.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace CarParty.Audio
{
    /// <summary>
    /// The music (Resources/Music, CC0 - see Resources/Sfx/CREDITS.txt): a track for the menus and the room, a quiet
    /// one under each round picked from the pool that fits its mode (races, arena brawls, party games, the night and
    /// maze hunts), and the results track at the match's end (a moment after the crowd and the fanfare). Never the same
    /// track twice in a row. Two sources cross-fade between tracks; the level follows the music slider
    /// (<see cref="GameSettings.MusicVolume"/>). Silent during the start-up intro and headless.
    /// </summary>
    public class MusicPlayer : MonoBehaviour
    {
        readonly struct Song
        {
            public readonly string Path;
            public readonly float Gain; // under the slider: the base level times the file's own trim
            public Song(string file, float level, float trim = 1f) { Path = "Music/" + file; Gain = level * trim; }
        }

        // Base levels: the match's stays under the engines. The trims even the files out (measured after the
        // importer's peak normalise, see MusicImport in the editor scripts) against Music_Match / Music_Menu.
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
        static readonly Song[] Brawl =
        {
            new("Music_Match", MatchLevel),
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

        // A mode (its class name) -> its pool; a mode not listed here plays the brawl pool.
        static readonly Dictionary<string, Song[]> PoolOf = new()
        {
            ["RaceMode"] = Race, ["CombatRaceMode"] = Race, ["StuntRaceMode"] = Race, ["MineRaceMode"] = Race,
            ["DriftMode"] = Race,
            ["SpleefMode"] = Party, ["PaintMode"] = Party, ["NumberFloorMode"] = Party, ["RedLightMode"] = Party,
            ["ParkingMode"] = Party, ["DynoMode"] = Party,
            ["NightHuntMode"] = Night, ["LabyrinthMode"] = Night,
        };

        const float Fade = 1.6f, ResultsDelay = 3f;
        // What is wanted now: silence, the menus, the results, or round n (0 and up).
        const int Silence = -1, MenuSlot = -2, ResultsSlot = -3;

        readonly AudioSource[] sources = new AudioSource[2];
        readonly float[] levels = new float[2];
        readonly float[] gains = new float[2];
        int current;
        int slot = Silence;
        string lastPath;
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
                var song = pool == null ? Fallback : Pick(pool);
                var clip = pool == null ? null : Load(ref song);
                // The same file already playing (a one-track pool): it carries on.
                if (!clip || clip != sources[current].clip)
                {
                    // The other source takes the new track; the old one fades out.
                    current = 1 - current;
                    sources[current].Stop();
                    sources[current].clip = clip; // none (no track, or every file missing): silent
                    levels[current] = 0f;
                    if (clip) sources[current].Play();
                }
                if (clip)
                {
                    gains[current] = song.Gain;
                    lastPath = song.Path;
                }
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

        // A random song of the pool, not the one just played (while the pool has another).
        Song Pick(Song[] pool)
        {
            int count = 0;
            foreach (var s in pool) if (s.Path != lastPath) count++;
            if (count == 0) return pool[0];
            int n = Random.Range(0, count);
            foreach (var s in pool)
                if (s.Path != lastPath && n-- == 0) return s;
            return pool[0];
        }

        // The song's clip; a missing file falls back to Music_Match.
        static AudioClip Load(ref Song song)
        {
            var clip = Resources.Load<AudioClip>(song.Path);
            if (clip) return clip;
            song = Fallback;
            return Resources.Load<AudioClip>(Fallback.Path);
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
                    return slot; // what was playing carries on behind the loading screen
                default:
                    matchEndAt = -1f;
                    var mode = gm.Mode;
                    pool = mode && PoolOf.TryGetValue(mode.GetType().Name, out var p) ? p : Brawl;
                    return Mathf.Max(0, gm.RoundNumber);
            }
        }
    }
}
