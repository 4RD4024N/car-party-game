using System;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// This machine's player's record, kept in PlayerPrefs like <see cref="PlayerProfile"/>: matches and rounds played
    /// and won, and the best score in the modes that keep one (<see cref="Modes.GameMode.RecordName"/>). Bots never
    /// count. <see cref="Core.GameManager"/> writes it on every machine as rounds and matches end.
    /// </summary>
    public static class PlayerStats
    {
        const string Prefix = "carparty.stats.";

        public static int MatchesPlayed => Get("matches");
        public static int MatchesWon => Get("matchWins");
        public static int RoundsPlayed => Get("rounds");
        public static int RoundsWon => Get("roundWins");

        /// <summary>The last new best and when it was set (unscaled time), for the HUD's "new record" line.</summary>
        public static string LastRecord { get; private set; }
        public static float LastRecordAt { get; private set; } = float.NegativeInfinity;

        /// <summary>Raised whenever any of it changes (the stats page redraws).</summary>
        public static event Action Changed;

        public static void AddRound(bool won)
        {
            Add("rounds", 1);
            if (won) Add("roundWins", 1);
            Save();
        }

        public static void AddMatch(bool won)
        {
            Add("matches", 1);
            if (won) Add("matchWins", 1);
            Save();
        }

        /// <summary>A round of mode <paramref name="mode"/> (its class name) played, and won or not: the stats page's mode cards.</summary>
        public static void AddModeRound(string mode, bool won)
        {
            if (string.IsNullOrEmpty(mode)) return;
            Add("mode." + mode + ".rounds", 1);
            if (won) Add("mode." + mode + ".wins", 1);
            Save();
        }

        public static int ModeRounds(string mode) => Get("mode." + mode + ".rounds");
        public static int ModeWins(string mode) => Get("mode." + mode + ".wins");

        /// <summary>The best <paramref name="key"/> so far (0: none yet).</summary>
        public static int Best(string key) => Get("best." + key);

        /// <summary>A score in a mode that keeps a best: true (and remembered) when it beats the one before.</summary>
        public static bool OfferRecord(string key, string name, int value)
        {
            if (string.IsNullOrEmpty(key) || value <= 0 || value <= Best(key)) return false;
            PlayerPrefs.SetInt(Prefix + "best." + key, value);
            Save();
            LastRecord = name;
            LastRecordAt = Time.unscaledTime;
            return true;
        }

        static int Get(string key) => PlayerPrefs.GetInt(Prefix + key, 0);
        static void Add(string key, int amount) => PlayerPrefs.SetInt(Prefix + key, Get(key) + amount);

        static void Save()
        {
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
