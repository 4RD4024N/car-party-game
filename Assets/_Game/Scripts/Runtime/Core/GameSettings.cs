using System;
using UnityEngine;

namespace CarParty.Core
{
    public enum LimiterSound
    {
        Limiter,
        EndlessShift,
    }

    /// <summary>This player's own settings, kept on this machine only (PlayerPrefs), never sent to anyone.</summary>
    public static class GameSettings
    {
        const string Prefix = "carparty.";
        const string MasterKey = Prefix + "volume";
        const string CarsKey = Prefix + "volume.cars";
        const string EffectsKey = Prefix + "volume.effects";
        const string MusicKey = Prefix + "volume.music";
        const string UiKey = Prefix + "volume.ui";
        const string LimiterKey = Prefix + "limiterSound";
        const string PlayerCarKey = Prefix + "volume.car.";
        const string LanguageKey = Prefix + "language";
        const string ChatOpacityKey = Prefix + "chat.opacity";

        public static event Action Changed;

        public static float MasterVolume
        {
            get => PlayerPrefs.GetFloat(MasterKey, 1f);
            set
            {
                Set(MasterKey, value);
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static float CarVolume
        {
            get => PlayerPrefs.GetFloat(CarsKey, 1f);
            set => Set(CarsKey, value);
        }

        public static float EffectsVolume
        {
            get => PlayerPrefs.GetFloat(EffectsKey, 1f);
            set => Set(EffectsKey, value);
        }

        public static float MusicVolume
        {
            get => PlayerPrefs.GetFloat(MusicKey, 0.7f);
            set => Set(MusicKey, value);
        }

        /// <summary>How solid the room chat is while it is open (with Enter, or for a few seconds when someone writes).</summary>
        public static float ChatOpacity
        {
            get => Mathf.Clamp(PlayerPrefs.GetFloat(ChatOpacityKey, 0.7f), 0.2f, 1f);
            set => Set(ChatOpacityKey, Mathf.Clamp(value, 0.2f, 1f));
        }

        public static float UiVolume
        {
            get => PlayerPrefs.GetFloat(UiKey, 0.8f);
            set => Set(UiKey, value);
        }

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

        /// <summary>The language code (see Loc.All), empty until picked or taken from Steam. Switch with Loc.SetLanguage, which redraws.</summary>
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

        public static float PlayerCarVolume(string playerKey) =>
            string.IsNullOrEmpty(playerKey) ? 1f : PlayerPrefs.GetFloat(PlayerCarKey + playerKey, 1f);

        public static void SetPlayerCarVolume(string playerKey, float value)
        {
            if (!string.IsNullOrEmpty(playerKey)) Set(PlayerCarKey + playerKey, value);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void Apply() => AudioListener.volume = Mathf.Clamp01(MasterVolume);

        static void Set(string key, float value)
        {
            PlayerPrefs.SetFloat(key, Mathf.Clamp01(value));
            saveAt = Time.unscaledTime + 0.5f;
            Changed?.Invoke();
        }

        static float saveAt = -1f;

        /// <summary>Per frame. A dragged slider sets its value every frame; the disk is written once, after it rests.</summary>
        public static void SaveWhenSettled()
        {
            if (saveAt < 0f || Time.unscaledTime < saveAt) return;
            saveAt = -1f;
            PlayerPrefs.Save();
        }
    }
}
