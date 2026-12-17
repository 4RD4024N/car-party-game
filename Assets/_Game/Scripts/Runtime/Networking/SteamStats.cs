using CarParty.Players;
using Steamworks;
using UnityEngine;

namespace CarParty.Networking
{
    /// <summary>Hands earned achievements and the player's counts to Steam. Spacewar (480) is every developer's test app, so
    /// nothing is sent until the game has its own App ID; the names to set up on Steamworks are in docs/STEAM_ACHIEVEMENTS.md</summary>
    public static class SteamStats
    {
        const uint SharedTestApp = 480;

        static readonly (string name, System.Func<int> value)[] Counts =
        {
            ("rounds", () => PlayerStats.RoundsPlayed),
            ("round_wins", () => PlayerStats.RoundsWon),
            ("matches", () => PlayerStats.MatchesPlayed),
            ("match_wins", () => PlayerStats.MatchesWon),
            ("titles", () => PlayerStats.Titles),
            ("level", () => Progression.Level),
            ("panels_lost", () => PlayerStats.PanelsLost),
            ("wheels_lost", () => PlayerStats.WheelsLost),
            ("decor_smashed", () => PlayerStats.DecorSmashed),
            ("distance_km", () => Mathf.FloorToInt(PlayerStats.DistanceKm)),
            ("top_speed", () => PlayerStats.TopSpeedKmh),
            ("crashes", () => PlayerStats.Crashes),
            ("clean_landings", () => PlayerStats.CleanLandings),
            ("daily_days", () => Core.DailyChallenge.DaysPlayed),
            ("daily_best_streak", () => Core.DailyChallenge.BestStreak),
        };

        static bool Enabled => SteamBootstrap.IsReady && SteamUtils.GetAppID().m_AppId != SharedTestApp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            PlayerStats.Changed -= Push;
            PlayerStats.Changed += Push;
            Progression.Changed -= Push;
            Progression.Changed += Push;
            Achievements.Earned -= OnEarned;
            Achievements.Earned += OnEarned;
            Achievements.Hook();
            // earned before Steam knew of them (offline, or before this build)
            Push();
        }

        static void OnEarned(Achievements.Achievement achievement) => Push();

        static void Push()
        {
            if (!Enabled) return;
            bool changed = false;
            foreach (var a in Achievements.All)
            {
                if (!Achievements.IsEarned(a)) continue;
                if (SteamUserStats.GetAchievement(a.SteamId, out bool has) && has) continue;
                changed |= SteamUserStats.SetAchievement(a.SteamId);
            }
            foreach (var (name, value) in Counts)
            {
                int now = value();
                if (SteamUserStats.GetStat(name, out int had) && had >= now) continue;
                changed |= SteamUserStats.SetStat(name, now);
            }
            if (changed) SteamUserStats.StoreStats();
        }
    }
}
