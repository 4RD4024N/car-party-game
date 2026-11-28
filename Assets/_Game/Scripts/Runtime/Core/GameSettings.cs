using System;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>What a car at the rev limiter sounds like on this machine (see CarAudio).</summary>
    public enum LimiterSound
    {
        /// <summary>The limiter: the revs bounce off the redline with the fuel cut's stutter.</summary>
        Limiter,
        /// <summary>A gearbox that never runs out of gears: it shifts up, the revs drop and climb again, endlessly.</summary>
        EndlessShift,
    }

    /// <summary>
    /// This player's own settings, kept on this machine only (PlayerPrefs): the volumes - master, car sounds (all cars,
    /// and each player's car on its own), sound effects, music - and how a car on the rev limiter sounds. Nothing here
    /// is sent to anyone: every player hears the game the way they set it.
    /// </summary>
    public static class GameSettings
    {
        const string Prefix = "carparty.";
        const string MasterKey = Prefix + "volume"; // the key the first settings page used
        const string CarsKey = Prefix + "volume.cars";
        const string EffectsKey = Prefix + "volume.effects";
        const string MusicKey = Prefix + "volume.music";
        const string UiKey = Prefix + "volume.ui";
        const string LimiterKey = Prefix + "limiterSound";
        const string PlayerCarKey = Prefix + "volume.car.";
        const string LanguageKey = Prefix + "language";

        /// <summary>Raised whenever a setting changes (the music, say, follows its volume).</summary>
        public static event Action Changed;

        /// <summary>Everything the game plays (the audio listener's volume).</summary>
        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(MasterKey, 1f);
            set
            {
                Set(MasterKey, value);
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        /// <summary>Every car's engine, tyres, turbo and horn.</summary>
        public static float CarVolume
        {
            get => PlayerPrefs.GetFloat(CarsKey, 1f);
            set => Set(CarsKey, value);
        }

        /// <summary>Hits, weapons, power-ups, the countdown and the other one-off sounds.</summary>
        public static float EffectsVolume
        {
            get => PlayerPrefs.GetFloat(EffectsKey, 1f);
            set => Set(EffectsKey, value);
        }

        /// <summary>Music: the menus', the match's and the results' tracks (Audio.MusicPlayer).</summary>
        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat(MusicKey, 0.7f);
            set => Set(MusicKey, value);
        }

        /// <summary>The menus' own sounds: hover, click, ticks, the ready chime, the vote and card swooshes.</summary>
        public static float UiVolume
        {
            get => PlayerPrefs.GetFloat(UiKey, 0.8f);
            set => Set(UiKey, value);
        }

        /// <summary>How a car at the rev limiter sounds - yours and everyone else's - on this machine.</summary>
        public static LimiterSound Limiter
        {
            get => (LimiterSound)PlayerPrefs.GetInt(LimiterKey, (int)LimiterSound.EndlessShift);
            set
            {
                PlayerPrefs.SetInt(LimiterKey, (int)value);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>
        /// The language the game is shown in (a code of <see cref="CarParty.Localization.Loc.All"/>), empty until the
        /// player picks one or Steam's is taken at the first launch. Switch it with Loc.SetLanguage, which redraws the
        /// screen; this only keeps it.
        /// </summary>
        public static string Language
        {
            get => PlayerPrefs.GetString(LanguageKey, string.Empty);
            set
            {
                if (Language == (value ?? string.Empty)) return;
                PlayerPrefs.SetString(LanguageKey, value ?? string.Empty);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>One player's car on its own (1 = as loud as the rest), by the player's key (NetworkPlayer.SettingsKey).</summary>
        public static float PlayerCarVolume(string playerKey) =>
            string.IsNullOrEmpty(playerKey) ? 1f : PlayerPrefs.GetFloat(PlayerCarKey + playerKey, 1f);

        public static void SetPlayerCarVolume(string playerKey, float value)
        {
            if (!string.IsNullOrEmpty(playerKey)) Set(PlayerCarKey + playerKey, value);
        }

        /// <summary>At start-up: the master volume back on the listener.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply() => AudioListener.volume = Mathf.Clamp01(MasterVolume);

        static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
