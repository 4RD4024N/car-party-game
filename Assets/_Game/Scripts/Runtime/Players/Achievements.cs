using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Localization;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>How hard an achievement is: what its trophy is made of and where it stands on the shelf.</summary>
    public enum TrophyTier { Bronze, Silver, Gold, Diamond }

    /// <summary>Trophy shapes on the garage shelf (Trophies.fbx: Trophy_&lt;kind&gt;_&lt;tier&gt;).</summary>
    public enum TrophyKind { Cone, Bowl, Urn, Cup, Flag, Star, Wheel, Bolt, Plate, Helmet, Piston, Gear, Crown, Gem }

    /// <summary>Local achievements worked out from <see cref="PlayerStats"/> and <see cref="Progression"/>, kept in PlayerPrefs once
    /// earned. Each has a Steam API name (<see cref="Achievement.SteamId"/>) so they can be reported there once the game has its
    /// own AppId: listen to <see cref="Earned"/>, or walk <see cref="All"/> with <see cref="IsEarned"/> on start.</summary>
    public static class Achievements
    {
        const string Prefix = "carparty.ach.";

        public sealed class Achievement
        {
            public readonly string Id;
            public readonly TrophyTier Tier;
            public readonly TrophyKind Kind;
            readonly Func<int> progress, target;

            public Achievement(string id, TrophyTier tier, TrophyKind kind, int target, Func<int> progress)
                : this(id, tier, kind, () => target, progress) { }

            public Achievement(string id, TrophyTier tier, TrophyKind kind, Func<int> target, Func<int> progress)
            {
                Id = id;
                Tier = tier;
                Kind = kind;
                this.target = target;
                this.progress = progress;
            }

            public int Target => Mathf.Max(1, target());

            public string SteamId => "ACH_" + Id.ToUpperInvariant();
            public string Name => Loc.T("ach." + Id);
            public string TierName => Loc.T(TierKey(Tier));
            public string Description => Loc.T("ach." + Id + ".desc", ("a", Target));
            public int Progress => Mathf.Clamp(progress(), 0, Target);
            public bool Done => progress() >= Target;
        }

        /// <summary>The modes' class names (set by the UI from the GameManager; every GameMode type until then).</summary>
        public static IReadOnlyList<string> ModeKeys
        {
            get
            {
                if (modeKeys == null || modeKeys.Count == 0)
                    modeKeys = typeof(Modes.GameMode).Assembly.GetTypes()
                        .Where(t => t.IsSubclassOf(typeof(Modes.GameMode)) && !t.IsAbstract).Select(t => t.Name).ToList();
                return modeKeys;
            }
            set => modeKeys = value?.ToList();
        }

        static List<string> modeKeys;

        static int ModesPlayed() => ModeKeys.Count(m => PlayerStats.ModeRounds(m) > 0);
        static int ModesWon() => ModeKeys.Count(m => PlayerStats.ModeWins(m) > 0);
        static int MostInOneMode() => ModeKeys.Count == 0 ? 0 : ModeKeys.Max(PlayerStats.ModeRounds);
        static int Records() => (PlayerStats.Best("drift") > 0 ? 1 : 0) + (PlayerStats.Best("dyno") > 0 ? 1 : 0);

        public static string TierKey(TrophyTier tier) => "ui.trophy.tier." + tier.ToString().ToLowerInvariant();

        // In shelf order: the garage stands them bottom row first, left to right, so the tiers climb the wall and the
        // diamonds end up on the top shelf. A shape comes back in a better metal further along the same line of goals.
        public static readonly Achievement[] All =
        {
            // first steps
            new("first_round", TrophyTier.Bronze, TrophyKind.Cone, 1, () => PlayerStats.RoundsPlayed),
            new("round_win", TrophyTier.Bronze, TrophyKind.Bowl, 1, () => PlayerStats.RoundsWon),
            new("first_match", TrophyTier.Bronze, TrophyKind.Flag, 1, () => PlayerStats.MatchesPlayed),
            new("match_win", TrophyTier.Bronze, TrophyKind.Star, 1, () => PlayerStats.MatchesWon),
            new("level_5", TrophyTier.Bronze, TrophyKind.Wheel, 5, () => Progression.Level),
            new("record", TrophyTier.Bronze, TrophyKind.Bolt, 1, Records),
            new("title", TrophyTier.Bronze, TrophyKind.Plate, 1, () => PlayerStats.Titles),

            // volume
            new("modes_5", TrophyTier.Silver, TrophyKind.Gear, 5, ModesPlayed),
            new("rounds_50", TrophyTier.Silver, TrophyKind.Cone, 50, () => PlayerStats.RoundsPlayed),
            new("round_wins_25", TrophyTier.Silver, TrophyKind.Urn, 25, () => PlayerStats.RoundsWon),
            new("matches_25", TrophyTier.Silver, TrophyKind.Flag, 25, () => PlayerStats.MatchesPlayed),
            new("match_wins_10", TrophyTier.Silver, TrophyKind.Helmet, 10, () => PlayerStats.MatchesWon),
            new("level_10", TrophyTier.Silver, TrophyKind.Wheel, 10, () => Progression.Level),

            // longer goals
            new("records_both", TrophyTier.Gold, TrophyKind.Bolt, 2, Records),
            new("titles_10", TrophyTier.Gold, TrophyKind.Plate, 10, () => PlayerStats.Titles),
            new("mode_wins_5", TrophyTier.Gold, TrophyKind.Gear, 5, ModesWon),
            new("rounds_250", TrophyTier.Gold, TrophyKind.Piston, 250, () => PlayerStats.RoundsPlayed),
            new("one_mode_25", TrophyTier.Gold, TrophyKind.Helmet, 25, MostInOneMode),
            new("match_wins_50", TrophyTier.Gold, TrophyKind.Urn, 50, () => PlayerStats.MatchesWon),
            new("round_wins_100", TrophyTier.Gold, TrophyKind.Cup, 100, () => PlayerStats.RoundsWon),
            new("level_25", TrophyTier.Gold, TrophyKind.Star, 25, () => Progression.Level),

            // the top end
            new("modes_all", TrophyTier.Diamond, TrophyKind.Gem, () => ModeKeys.Count, ModesPlayed),
            new("mode_wins_all", TrophyTier.Diamond, TrophyKind.Cup, () => ModeKeys.Count, ModesWon),
            new("level_50", TrophyTier.Diamond, TrophyKind.Crown, Progression.MaxLevel, () => Progression.Level),
        };

        /// <summary>Raised once for each achievement as it is earned (not for those already earned before).</summary>
        public static event Action<Achievement> Earned;

        public static bool IsEarned(Achievement a) => PlayerPrefs.GetInt(Prefix + a.Id, 0) == 1;

        /// <summary>Earned since the shelf last showed it.</summary>
        public static bool IsNew(Achievement a) => IsEarned(a) && PlayerPrefs.GetInt(Prefix + "seen." + a.Id, 0) == 0;

        public static void MarkSeen(Achievement a)
        {
            PlayerPrefs.SetInt(Prefix + "seen." + a.Id, 1);
            PlayerPrefs.Save();
        }

        /// <summary>Shown progress: the target once earned (counts can be reset, an earned one stays).</summary>
        public static int ShownProgress(Achievement a) => IsEarned(a) ? a.Target : a.Progress;

        static bool hooked;

        public static void Hook()
        {
            if (hooked) return;
            hooked = true;
            PlayerStats.Changed += Check;
            Progression.Changed += Check;
        }

        /// <summary>Marks the ones reached since the last check as earned.</summary>
        public static void Check()
        {
            bool any = false;
            foreach (var a in All)
            {
                if (IsEarned(a) || !a.Done) continue;
                PlayerPrefs.SetInt(Prefix + a.Id, 1);
                any = true;
                Earned?.Invoke(a);
            }
            if (any) PlayerPrefs.Save();
        }

        public static int EarnedCount => All.Count(IsEarned);
    }
}
