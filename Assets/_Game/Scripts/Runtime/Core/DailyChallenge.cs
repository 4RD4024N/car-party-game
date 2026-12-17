using System;
using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Networking;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>One run a day, the same for everyone: a record mode, its map, a twist and a car, all drawn from the UTC date.
    /// Played alone in practice; the best of the day goes on a Steam board of its own ("daily_yyyymmdd")</summary>
    public static class DailyChallenge
    {
        const string Prefix = "carparty.daily.";
        public const int FirstRunXp = 120;

        public readonly struct Plan
        {
            public readonly int Day, ModeIndex, MapOption, Car;
            public readonly RoundMutator Twist;
            public readonly GameMode Mode;

            public Plan(int day, int modeIndex, GameMode mode, int mapOption, RoundMutator twist, int car)
            {
                Day = day;
                ModeIndex = modeIndex;
                Mode = mode;
                MapOption = mapOption;
                Twist = twist;
                Car = car;
            }

            public bool Valid => Mode;
            public string BoardKey => "daily_" + Day;
            public bool LowerIsBetter => Mode && Mode.RecordLowerIsBetter;
            public string Format(int value) => Mode ? Mode.FormatRecord(value) : value.ToString();
        }

        /// <summary>Today as a number, yyyymmdd in UTC, so every player's day turns over at once.</summary>
        public static int Today
        {
            get
            {
                var d = DateTime.UtcNow.Date;
                return d.Year * 10000 + d.Month * 100 + d.Day;
            }
        }

        static int DayBefore(int day)
        {
            var d = new DateTime(day / 10000, day / 100 % 100, day % 100).AddDays(-1);
            return d.Year * 10000 + d.Month * 100 + d.Day;
        }

        // twists that leave the record fair to compare within the day (no bumper cars: nobody to bump)
        static readonly RoundMutator[] Twists =
        {
            RoundMutator.None, RoundMutator.Ice, RoundMutator.LowGravity, RoundMutator.Turbo,
            RoundMutator.MirrorSteer, RoundMutator.DriftPhysics, RoundMutator.EndlessBoost,
        };

        static bool IsRecordMode(GameMode mode) =>
            mode && (mode.GetType() == typeof(RaceMode) || mode is DriftMode || mode is ParkingMode || mode is DynoMode);

        /// <summary>Today's run among the given modes; not valid when none keeps a record.</summary>
        public static Plan For(IReadOnlyList<GameMode> modes, Cars.CarModelLibrary library, int day)
        {
            if (modes == null) return default;
            var picks = new List<int>();
            for (int i = 0; i < modes.Count && i < 31; i++)
                if (IsRecordMode(modes[i])) picks.Add(i);
            if (picks.Count == 0) return default;
            // the same draws on every machine for the day
            var rng = new System.Random(day * 7919 + 17);
            int index = picks[rng.Next(picks.Count)];
            var mode = modes[index];
            int map = rng.Next(Mathf.Max(1, mode.MapOptionCount));
            var twist = Twists[rng.Next(Twists.Length)];
            if (!mode.AllowsMutators) twist = RoundMutator.None;
            int car = -1;
            if (library)
            {
                var cars = new List<int>();
                for (int i = 0; i < library.Count; i++)
                    if (library.IsSelectable(i)) cars.Add(i);
                if (cars.Count > 0) car = cars[rng.Next(cars.Count)];
            }
            return new Plan(day, index, mode, map, twist, car);
        }

        public static Plan Current
        {
            get
            {
                var gm = GameManager.Instance ? GameManager.Instance : UnityEngine.Object.FindAnyObjectByType<GameManager>();
                if (!gm) return default;
                var visuals = UnityEngine.Object.FindAnyObjectByType<Cars.CarVisuals>();
                return For(gm.Modes, visuals ? visuals.Library : null, Today);
            }
        }

        /// <summary>This practice session is the daily run (set from the title, cleared when the session ends).</summary>
        public static bool Active { get; private set; }
        /// <summary>Host: the room still has to be set up and the run started.</summary>
        public static bool Pending { get; private set; }
        /// <summary>The plan the session was started with (the day may turn over while it runs).</summary>
        public static Plan Running { get; private set; }

        public static void Begin()
        {
            var plan = Current;
            if (!plan.Valid || !SessionManager.Instance) return;
            Running = plan;
            Active = Pending = true;
            SessionManager.Instance.StartSolo();
            // not started (already in a session, or leaving one)
            if (SessionManager.Instance.Status == SessionStatus.Offline) End();
        }

        public static void End()
        {
            Active = Pending = false;
            Running = default;
        }

        /// <summary>Host, in the practice room: picks the mode and map and starts the run, once.</summary>
        public static void SetUpRoom(GameManager gm)
        {
            if (!Pending || !gm || !gm.IsServer) return;
            if (gm.Players.Count == 0) return;
            Pending = false;
            var plan = Running;
            if (!plan.Valid || plan.ModeIndex >= gm.Modes.Count || gm.Modes[plan.ModeIndex] != plan.Mode)
            {
                End();
                return;
            }
            gm.SelectMode(plan.ModeIndex);
            gm.ToggleMapPick(plan.ModeIndex, -1);
            if (plan.Mode.MapOptionCount > 1) gm.ToggleMapPick(plan.ModeIndex, plan.MapOption);
            gm.RequestStartMatch();
        }

        /// <summary>The round is the daily run: its mode, while the session is the daily one.</summary>
        public static bool Applies(GameMode mode) => Active && mode && Running.Valid && Running.Mode == mode;

        public static int Best(int day) => PlayerPrefs.GetInt(Prefix + day + ".best", 0);
        public static int Tries(int day) => PlayerPrefs.GetInt(Prefix + day + ".tries", 0);
        public static int Streak => PlayerPrefs.GetInt(Prefix + "streak", 0);
        public static int BestStreak => PlayerPrefs.GetInt(Prefix + "bestStreak", 0);
        public static int DaysPlayed => PlayerPrefs.GetInt(Prefix + "days", 0);
        static int LastDay => PlayerPrefs.GetInt(Prefix + "last", 0);

        /// <summary>The streak still standing: played today or yesterday.</summary>
        public static int LiveStreak
        {
            get
            {
                int last = LastDay, today = Today;
                return last == today || last == DayBefore(today) ? Streak : 0;
            }
        }

        public static bool PlayedToday => LastDay == Today;

        public static event Action Changed;

        /// <summary>A daily round ended with this value (0: no result). Returns true on a new best of the day.</summary>
        public static bool Offer(int value)
        {
            var plan = Running;
            if (!plan.Valid) return false;
            int day = plan.Day;
            PlayerPrefs.SetInt(Prefix + day + ".tries", Tries(day) + 1);
            if (value <= 0)
            {
                PlayerPrefs.Save();
                Changed?.Invoke();
                return false;
            }

            // the first finished run of the day keeps the streak going
            if (LastDay != day)
            {
                int streak = LastDay == DayBefore(day) ? Streak + 1 : 1;
                PlayerPrefs.SetInt(Prefix + "streak", streak);
                PlayerPrefs.SetInt(Prefix + "bestStreak", Mathf.Max(BestStreak, streak));
                PlayerPrefs.SetInt(Prefix + "days", DaysPlayed + 1);
                PlayerPrefs.SetInt(Prefix + "last", day);
                Progression.Add("progress.reason.daily", FirstRunXp);
            }

            int best = Best(day);
            bool better = best <= 0 || (plan.LowerIsBetter ? value < best : value > best);
            if (better) PlayerPrefs.SetInt(Prefix + day + ".best", value);
            PlayerPrefs.Save();
            SteamLeaderboards.Upload(plan.BoardKey, value, plan.LowerIsBetter);
            Changed?.Invoke();
            return better;
        }

        /// <summary>"Drift · Ice · Charger": what today's run is.</summary>
        public static string Describe(Plan plan)
        {
            if (!plan.Valid) return string.Empty;
            var parts = new List<string> { plan.Mode.DisplayName };
            if (plan.Mode.MapOptionCount > 1) parts.Add(plan.Mode.MapOptionName(plan.MapOption));
            if (plan.Twist != RoundMutator.None) parts.Add(GameManager.MutatorName(plan.Twist));
            var visuals = UnityEngine.Object.FindAnyObjectByType<Cars.CarVisuals>();
            var library = visuals ? visuals.Library : null;
            if (library && plan.Car >= 0 && plan.Car < library.Count) parts.Add(Cars.CarModelLibrary.ShownName(library[plan.Car].displayName));
            return string.Join("  ·  ", parts);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init() => End();

    }
}
