using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>
    /// This machine's player's level, kept in PlayerPrefs like <see cref="PlayerStats"/>: every round and match played
    /// earns XP (<see cref="Core.GameManager"/> hands it out on every machine as rounds and matches end), XP makes
    /// levels, and levels open the garage's cars and paints (<see cref="Unlocks"/>). Bots never earn any.
    /// <para>
    /// What the match earned so far is kept apart (<see cref="MatchGains"/>, from <see cref="MatchStartXp"/>) for the
    /// results' XP bar.
    /// </para>
    /// </summary>
    public static class Progression
    {
        const string XpKey = "carparty.progress.xp";

        // ================= What earns XP =================

        /// <summary>Every round played.</summary>
        public const int RoundXp = 20;
        /// <summary>Every match point earned in a round.</summary>
        public const int PointXp = 15;
        /// <summary>Every match played to its end.</summary>
        public const int MatchXp = 50;
        /// <summary>Winning the match.</summary>
        public const int ChampionXp = 150;
        /// <summary>Each of the match's titles won.</summary>
        public const int TitleXp = 40;
        /// <summary>A new best in a mode that keeps one.</summary>
        public const int RecordXp = 50;

        // ================= Levels =================

        public const int MaxLevel = 50;

        /// <summary>The XP from <paramref name="level"/> to the next: a little more every level.</summary>
        public static int XpToNext(int level) => 200 + 75 * (Mathf.Max(1, level) - 1);

        /// <summary>The total XP <paramref name="level"/> starts at (level 1: 0).</summary>
        public static int XpAtLevel(int level)
        {
            int total = 0;
            for (int l = 1; l < Mathf.Clamp(level, 1, MaxLevel); l++) total += XpToNext(l);
            return total;
        }

        /// <summary>The level <paramref name="xp"/> in all makes.</summary>
        public static int LevelAt(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpAtLevel(level + 1)) level++;
            return level;
        }

        public static int Xp => Mathf.Max(0, PlayerPrefs.GetInt(XpKey, 0));
        public static int Level => LevelAt(Xp);

        /// <summary>How far into its level <paramref name="xp"/> is, 0 .. 1 (1 at the last level).</summary>
        public static float LevelProgress(int xp)
        {
            int level = LevelAt(xp);
            if (level >= MaxLevel) return 1f;
            return Mathf.Clamp01((xp - XpAtLevel(level)) / (float)XpToNext(level));
        }

        // ================= What levels open =================

        public enum UnlockKind { Car, Paint, Finish }

        /// <summary>One thing the garage gives at a level: a car (by its name in the library), a paint (by its index) or a
        /// paint finish (<see cref="PaintFinish"/>).</summary>
        public readonly struct Unlock
        {
            public readonly int Level;
            public readonly UnlockKind Kind;
            public readonly string Car;
            public readonly int Paint;

            public Unlock(int level, string car) { Level = level; Kind = UnlockKind.Car; Car = car; Paint = -1; }
            public Unlock(int level, int paint) { Level = level; Kind = UnlockKind.Paint; Car = null; Paint = paint; }
            public Unlock(int level, PaintFinish finish) { Level = level; Kind = UnlockKind.Finish; Car = null; Paint = (int)finish; }

            public string Name => Kind switch
            {
                UnlockKind.Car => CarModelLibrary.ShownName(Car),
                UnlockKind.Finish => Localization.Loc.T("progress.unlock.finish", ("finish", PlayerProfile.FinishName(Paint))),
                _ => Localization.Loc.T("progress.unlock.paint", ("color", PlayerProfile.ColorName(Paint))),
            };
        }

        /// <summary>
        /// Everything a level opens, lowest first. The cars not named here (the plain ones) and the eight room colours
        /// are open from the start.
        /// </summary>
        public static readonly Unlock[] Unlocks =
        {
            new(2, "Spor Sedan"),
            new(3, "Mercedes W124"),
            new(4, 8), new(4, 9), // black, white
            new(5, "L300"),
            new(6, "Charger"),
            new(7, 10), // silver
            new(8, "Delta Integrale"),
            new(9, 11), // claret
            new(10, "Formula"),
            new(11, 12), // midnight blue
            new(12, "Fütüristik"),
            new(13, 13), // racing green
            new(14, 14), // lime
            new(15, "Countach"),
            new(20, 15), // gold
            new(22, PaintFinish.Metallic),
            new(28, PaintFinish.Matte),
            new(35, PaintFinish.Pearl),
        };

        /// <summary>The level car <paramref name="name"/> opens at (1: from the start).</summary>
        public static int CarLevel(string name)
        {
            foreach (var u in Unlocks) if (u.Kind == UnlockKind.Car && u.Car == name) return u.Level;
            return 1;
        }

        /// <summary>The level paint <paramref name="paint"/> opens at (1: from the start; the automatic one too).</summary>
        public static int PaintLevel(int paint)
        {
            foreach (var u in Unlocks) if (u.Kind == UnlockKind.Paint && u.Paint == paint) return u.Level;
            return 1;
        }

        /// <summary>The level finish <paramref name="finish"/> opens at (gloss: from the start).</summary>
        public static int FinishLevel(int finish)
        {
            foreach (var u in Unlocks) if (u.Kind == UnlockKind.Finish && u.Paint == finish) return u.Level;
            return 1;
        }

        public static bool IsFinishOpen(int finish) => finish <= 0 || FinishLevel(finish) <= Level;

        /// <summary><paramref name="finish"/> if this player has it open, else gloss.</summary>
        public static int OpenFinish(int finish) => IsFinishOpen(finish) ? finish : 0;

        public static bool IsCarOpen(CarModelLibrary library, int model) =>
            !library || model < 0 || model >= library.Count || CarLevel(library[model].displayName) <= Level;

        public static bool IsPaintOpen(int paint) => paint < 0 || PaintLevel(paint) <= Level;

        /// <summary>
        /// <paramref name="model"/> if this player has it open, else the first open one players may pick (a car saved
        /// before it was locked, or picked on another level's save).
        /// </summary>
        public static int OpenModel(CarModelLibrary library, int model)
        {
            if (!library) return model;
            model = library.Selectable(model);
            if (IsCarOpen(library, model)) return model;
            for (int i = 0; i < library.Count; i++)
                if (library.IsSelectable(i) && IsCarOpen(library, i)) return i;
            return model;
        }

        /// <summary><paramref name="paint"/> if this player has it open, else the room slot's colour.</summary>
        public static int OpenPaint(int paint) => IsPaintOpen(paint) ? paint : PlayerProfile.AutoColor;

        /// <summary>The garage's car library, from any car in the scene (null where there is none).</summary>
        public static CarModelLibrary FindLibrary()
        {
            var local = NetworkPlayer.Local;
            if (local && local.TryGetComponent(out CarVisuals own) && own.Library) return own.Library;
            var any = UnityEngine.Object.FindAnyObjectByType<CarVisuals>();
            return any ? any.Library : null;
        }

        // ================= Earning =================

        /// <summary>A level reached: the new level and what it opened (maybe nothing).</summary>
        public static event Action<int, List<Unlock>> LeveledUp;
        /// <summary>Raised whenever the XP changes.</summary>
        public static event Action Changed;

        /// <summary>The match's XP so far, a line per reason ("Tur puanı", +45), in the order first earned.</summary>
        public static readonly List<(string reason, int xp)> MatchGains = new();
        /// <summary>The XP this machine's player had when the match began.</summary>
        public static int MatchStartXp { get; private set; }

        /// <summary>A new match: what it earns is counted from here.</summary>
        public static void BeginMatch()
        {
            MatchGains.Clear();
            MatchStartXp = Xp;
        }

        /// <summary><paramref name="xp"/> earned for <paramref name="reason"/>: kept, and a level reached is told.</summary>
        public static void Add(string reason, int xp)
        {
            if (xp <= 0) return;
            // A reason is a key of the tables ("progress.reason.rounds"): kept as this machine's language writes it.
            if (Localization.Loc.Has(reason)) reason = Localization.Loc.T(reason);
            int before = Xp;
            int after = before + xp;
            PlayerPrefs.SetInt(XpKey, after);
            PlayerPrefs.Save();

            int i = MatchGains.FindIndex(g => g.reason == reason);
            if (i >= 0) MatchGains[i] = (reason, MatchGains[i].xp + xp);
            else MatchGains.Add((reason, xp));

            Changed?.Invoke();
            int from = LevelAt(before), to = LevelAt(after);
            for (int level = from + 1; level <= to; level++) LeveledUp?.Invoke(level, OpenedAt(level));
        }

        /// <summary>What <paramref name="level"/> opens.</summary>
        public static List<Unlock> OpenedAt(int level)
        {
            var opened = new List<Unlock>();
            foreach (var u in Unlocks) if (u.Level == level) opened.Add(u);
            return opened;
        }

        /// <summary>The next level that opens something, and what (none past the last).</summary>
        public static (int level, List<Unlock> opens) NextUnlock()
        {
            int level = Level;
            for (int l = level + 1; l <= MaxLevel; l++)
            {
                var opens = OpenedAt(l);
                if (opens.Count > 0) return (l, opens);
            }
            return (0, new List<Unlock>());
        }

        /// <summary>Test only (the garage's dev button): straight to the last level, every car and paint open. No level-up toasts.</summary>
        public static void SetMaxLevel()
        {
            PlayerPrefs.SetInt(XpKey, XpAtLevel(MaxLevel));
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Car Party/Debug/Progression/Unlock Everything")]
        static void UnlockEverything() => SetMaxLevel();

        [UnityEditor.MenuItem("Car Party/Debug/Progression/Reset To Level 1")]
        static void ResetProgress()
        {
            PlayerPrefs.DeleteKey(XpKey);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
#endif
    }
}
