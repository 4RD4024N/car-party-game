using System;
using System.Collections.Generic;
using CarParty.Cars;
using UnityEngine;

namespace CarParty.Players
{
    /// <summary>Local player's XP and level, kept in the signed save (<see cref="SecureSave"/>); levels open paints and finishes (<see cref="Unlocks"/>) and give a turn at the prize wheel, which gives the cars (<see cref="WheelTickets"/>). Bots earn none.</summary>
    public static class Progression
    {
        const string XpKey = "carparty.progress.xp";

        public const int RoundXp = 20;
        public const int PointXp = 15;
        public const int MatchXp = 50;
        public const int ChampionXp = 150;
        public const int TitleXp = 40;
        public const int RecordXp = 50;

        public const int MaxLevel = 50;

        public static int XpToNext(int level) => 200 + 75 * (Mathf.Max(1, level) - 1);

        public static int XpAtLevel(int level)
        {
            int total = 0;
            for (int l = 1; l < Mathf.Clamp(level, 1, MaxLevel); l++) total += XpToNext(l);
            return total;
        }

        public static int LevelAt(int xp)
        {
            int level = 1;
            while (level < MaxLevel && xp >= XpAtLevel(level + 1)) level++;
            return level;
        }

        public static int Xp => Mathf.Max(0, SecureSave.GetInt(XpKey));
        public static int Level => LevelAt(Xp);

        /// <summary>0 to 1 within the level; 1 at max level.</summary>
        public static float LevelProgress(int xp)
        {
            int level = LevelAt(xp);
            if (level >= MaxLevel) return 1f;
            return Mathf.Clamp01((xp - XpAtLevel(level)) / (float)XpToNext(level));
        }

        public enum UnlockKind { Paint, Finish }

        /// <summary>A paint (by index) or a <see cref="PaintFinish"/> opened at a level.</summary>
        public readonly struct Unlock
        {
            public readonly int Level;
            public readonly UnlockKind Kind;
            public readonly int Paint;

            public Unlock(int level, int paint) { Level = level; Kind = UnlockKind.Paint; Paint = paint; }
            public Unlock(int level, PaintFinish finish) { Level = level; Kind = UnlockKind.Finish; Paint = (int)finish; }

            public string Name => Kind switch
            {
                UnlockKind.Finish => Localization.Loc.T("progress.unlock.finish", ("finish", PlayerProfile.FinishName(Paint))),
                _ => Localization.Loc.T("progress.unlock.paint", ("color", PlayerProfile.ColorName(Paint))),
            };
        }

        // the eight room colours and the rest of the catalogue (PaintCatalog) are open from the start
        public static readonly Unlock[] Unlocks =
        {
            new(4, 8), new(4, 9), // midnight navy, purple
            new(7, 10), // pink
            new(9, 11), // carmine
            new(11, 12), // cobalt
            new(13, 13), // emerald
            new(14, 14), // lime
            new(20, 15), // gold
            new(22, PaintFinish.Metallic),
            new(28, PaintFinish.Matte),
            new(35, PaintFinish.Pearl),
        };

        public static int PaintLevel(int paint)
        {
            foreach (var u in Unlocks) if (u.Kind == UnlockKind.Paint && u.Paint == paint) return u.Level;
            return 1;
        }

        public static int FinishLevel(int finish)
        {
            foreach (var u in Unlocks) if (u.Kind == UnlockKind.Finish && u.Paint == finish) return u.Level;
            return 1;
        }

        public static bool IsFinishOpen(int finish) => finish <= 0 || FinishLevel(finish) <= Level;

        public static int OpenFinish(int finish) => IsFinishOpen(finish) ? finish : 0;

        /// <summary>Until the game is closed.</summary>
        public static bool ExtraCar { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ForgetExtraCar() => ExtraCar = false;

        public static bool IsCarOpen(CarModelLibrary library, int model) =>
            model == CarModelLibrary.Extra ? ExtraCar : !library || model < 0 || model >= library.Count || WheelTickets.Owned(library[model].displayName);

        public static bool IsPaintOpen(int paint) => paint < 0 || PaintLevel(paint) <= Level;

        /// <summary>Falls back to the first open selectable car (e.g. a save from a higher level).</summary>
        public static int OpenModel(CarModelLibrary library, int model)
        {
            if (!library) return model;
            model = library.Selectable(model);
            if (IsCarOpen(library, model)) return model;
            for (int i = 0; i < library.Count; i++)
                if (library.IsSelectable(i) && IsCarOpen(library, i)) return i;
            return model;
        }

        public static int OpenPaint(int paint) => IsPaintOpen(paint) ? paint : PlayerProfile.AutoColor;

        public static CarModelLibrary FindLibrary()
        {
            var local = NetworkPlayer.Local;
            if (local && local.TryGetComponent(out CarVisuals own) && own.Library) return own.Library;
            var any = UnityEngine.Object.FindAnyObjectByType<CarVisuals>();
            return any ? any.Library : null;
        }

        public static event Action<int, List<Unlock>> LeveledUp;
        public static event Action Changed;

        /// <summary>XP this match per reason, in the order first earned.</summary>
        public static readonly List<(string reason, int xp)> MatchGains = new();
        public static int MatchStartXp { get; private set; }

        public static void BeginMatch()
        {
            MatchGains.Clear();
            MatchStartXp = Xp;
        }

        /// <summary>Adds XP; returns what was added.</summary>
        public static int Add(string reason, int xp)
        {
            if (xp <= 0) return 0;
            // reason may be a localization key
            if (Localization.Loc.Has(reason)) reason = Localization.Loc.T(reason);
            WheelTickets.BringOver(); // by the level before this
            int before = Xp;
            int after = before + xp;
            SecureSave.SetInt(XpKey, after);
            SecureSave.Save();

            int i = MatchGains.FindIndex(g => g.reason == reason);
            if (i >= 0) MatchGains[i] = (reason, MatchGains[i].xp + xp);
            else MatchGains.Add((reason, xp));

            Changed?.Invoke();
            int from = LevelAt(before), to = LevelAt(after);
            for (int level = from + 1; level <= to; level++) LeveledUp?.Invoke(level, OpenedAt(level));
            return xp;
        }

        /// <summary>XP that can be lost without dropping a level (and relocking what it opened).</summary>
        public static int Spendable => Mathf.Max(0, Xp - XpAtLevel(Level));

        /// <summary>Takes up to <paramref name="xp"/>, never below the current level; returns what was taken.</summary>
        public static int Spend(string reason, int xp)
        {
            int taken = Mathf.Min(xp, Spendable);
            if (taken <= 0) return 0;
            if (Localization.Loc.Has(reason)) reason = Localization.Loc.T(reason);
            SecureSave.SetInt(XpKey, Xp - taken);
            SecureSave.Save();

            int i = MatchGains.FindIndex(g => g.reason == reason);
            if (i >= 0) MatchGains[i] = (reason, MatchGains[i].xp - taken);
            else MatchGains.Add((reason, -taken));

            Changed?.Invoke();
            return taken;
        }

        /// <summary>What this level opens.</summary>
        public static List<Unlock> OpenedAt(int level)
        {
            var opened = new List<Unlock>();
            foreach (var u in Unlocks) if (u.Level == level) opened.Add(u);
            return opened;
        }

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

        /// <summary>Test only (garage dev button): max level and every car, no level-up toasts.</summary>
        public static void SetMaxLevel()
        {
            SecureSave.SetInt(XpKey, XpAtLevel(MaxLevel));
            WheelTickets.GiveAll();
            Changed?.Invoke();
        }

        /// <summary>Test only (garage dev button): level 1, no wheel turns used, none of the wheel's cars. What the car wears goes back
        /// to what is open.</summary>
        public static void ResetLevel()
        {
            SecureSave.SetInt(XpKey, 0);
            WheelTickets.Forget();
            PlayerProfile.CarModel = OpenModel(FindLibrary(), PlayerProfile.CarModel);
            PlayerProfile.ColorIndex = OpenPaint(PlayerProfile.ColorIndex);
            PlayerProfile.Finish = OpenFinish(PlayerProfile.Finish);
            Changed?.Invoke();
        }

        /// <summary>Test only (lobby dev button): as if the next level had been earned, with its toast and its turn at the wheel. False at the top.</summary>
        public static bool AddLevel()
        {
            if (Level >= MaxLevel) return false;
            Add("Debug", XpAtLevel(Level + 1) - Xp);
            return true;
        }

#if UNITY_EDITOR
        [UnityEditor.MenuItem("Car Party/Debug/Progression/Unlock Everything")]
        static void UnlockEverything() => SetMaxLevel();

        // a turn at the prize wheel to try it with
        [UnityEditor.MenuItem("Car Party/Debug/Progression/One Level Up")]
        static void OneLevelUp() => AddLevel();

        [UnityEditor.MenuItem("Car Party/Debug/Progression/Reset To Level 1")]
        static void ResetProgress() => ResetLevel();
#endif
    }
}
