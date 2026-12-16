using System;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Local player's record in PlayerPrefs; bots never count.</summary>
    public static class PlayerStats
    {
        const string Prefix = "carparty.stats.";

        public static int MatchesPlayed => Get("matches");
        public static int MatchesWon => Get("matchWins");
        public static int RoundsPlayed => Get("rounds");
        public static int RoundsWon => Get("roundWins");
        /// <summary>End-of-match titles (awards) given to the local player.</summary>
        public static int Titles => Get("titles");

        /// <summary>Last new best and when it was set (unscaled time), for the HUD's record line.</summary>
        public static string LastRecord { get; private set; }
        public static float LastRecordAt { get; private set; } = float.NegativeInfinity;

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

        public static void AddTitles(int count)
        {
            if (count <= 0) return;
            Add("titles", count);
            Save();
        }

        /// <summary><paramref name="mode"/> is the mode's class name.</summary>
        public static void AddModeRound(string mode, bool won)
        {
            if (string.IsNullOrEmpty(mode)) return;
            Add("mode." + mode + ".rounds", 1);
            if (won) Add("mode." + mode + ".wins", 1);
            Save();
        }

        /// <summary>Panels and wheels knocked off the local player's own car, and the loose decor it smashed.</summary>
        public static int PanelsLost => Get("panelsLost");
        public static int WheelsLost => Get("wheelsLost");
        public static int DecorSmashed => Get("smashed");

        // these come many to a round: kept in memory and written with the round's own save
        public static void AddLostPiece(bool wheel) => Add(wheel ? "wheelsLost" : "panelsLost", 1);
        public static void AddSmashed() => Add("smashed", 1);

        public static int ModeRounds(string mode) => Get("mode." + mode + ".rounds");
        public static int ModeWins(string mode) => Get("mode." + mode + ".wins");

        public static int Best(string key) => Get("best." + key);

        /// <summary>True (and remembered) when the value beats the stored best (a time: when it is lower).</summary>
        public static bool OfferRecord(string key, string name, int value, bool lowerIsBetter = false)
        {
            if (string.IsNullOrEmpty(key) || value <= 0) return false;
            int best = Best(key);
            if (best > 0 && (lowerIsBetter ? value >= best : value <= best)) return false;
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
