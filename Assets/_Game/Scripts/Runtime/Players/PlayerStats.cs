using System;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Local player's record, kept in the signed save (<see cref="SecureSave"/>); bots never count.</summary>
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

        /// <summary>Driving, counted on this machine for the local car (see <see cref="DriveLog"/>).</summary>
        public static float DistanceKm => SecureSave.GetFloat(Prefix + "distance") / 1000f;
        public static int TopSpeedKmh => Get("topSpeed");
        public static float LongestAirSeconds => Get("longestAir") / 1000f;
        public static float LongestJumpMetres => Get("longestJump") / 10f;
        public static int Crashes => Get("crashes");
        public static int CleanLandings => Get("cleanLandings");
        public static float PlayHours => Get("playSeconds") / 3600f;

        // many a second: kept in memory, written with the next save (Flush or a round's)
        public static void AddDistance(float metres)
        {
            if (metres > 0f && float.IsFinite(metres)) SecureSave.SetFloat(Prefix + "distance", SecureSave.GetFloat(Prefix + "distance") + metres);
        }

        public static void AddCrash() => Add("crashes", 1);
        public static void AddCleanLanding() => Add("cleanLandings", 1);
        public static void AddPlaySeconds(int seconds) => Add("playSeconds", Mathf.Max(0, seconds));
        public static void OfferTopSpeed(int kmh) => Raise("topSpeed", kmh);
        public static void OfferAir(float seconds, float metres)
        {
            Raise("longestAir", Mathf.RoundToInt(seconds * 1000f));
            Raise("longestJump", Mathf.RoundToInt(metres * 10f));
        }

        static void Raise(string key, int value)
        {
            if (value > Get(key)) SecureSave.SetInt(Prefix + key, value);
        }

        /// <summary>Writes what was kept in memory and tells listeners (Steam stats).</summary>
        public static void Flush() => Save();

        public static int ModeRounds(string mode) => Get("mode." + mode + ".rounds");
        public static int ModeWins(string mode) => Get("mode." + mode + ".wins");

        public static int Best(string key) => Get("best." + key);

        /// <summary>True (and remembered) when the value beats the stored best (a time: when it is lower).</summary>
        public static bool OfferRecord(string key, string name, int value, bool lowerIsBetter = false)
        {
            if (string.IsNullOrEmpty(key) || value <= 0) return false;
            int best = Best(key);
            if (best > 0 && (lowerIsBetter ? value >= best : value <= best)) return false;
            SecureSave.SetInt(Prefix + "best." + key, value);
            Save();
            LastRecord = name;
            LastRecordAt = Time.unscaledTime;
            return true;
        }

        static int Get(string key) => SecureSave.GetInt(Prefix + key);
        static void Add(string key, int amount) => SecureSave.AddInt(Prefix + key, amount);

        static void Save()
        {
            SecureSave.Save();
            Changed?.Invoke();
        }
    }
}
