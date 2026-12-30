using System.Collections.Generic;
using CarParty.Cars;

namespace CarParty.Players
{
    /// <summary>
    /// The local player's turns at the prize wheel and what they won there, in the signed save. Every level reached gives one turn;
    /// they are counted from the level, so none can be missed. The wheel is the only way to these cars; all others are open from the start.
    /// </summary>
    public static class WheelTickets
    {
        const string SpentKey = "carparty.wheel.spent";
        const string WonKey = "carparty.wheel.won.";
        const string BroughtKey = "carparty.wheel.brought";

        static readonly System.Random random = new();

        /// <summary>The cars only the wheel gives, in this order on every machine. The wheel itself has a slice for every car of the game.</summary>
        public static readonly string[] Cars =
        {
            "Spor Sedan", "Mercedes W124", "L300", "Charger", "Delta Integrale", "Formula", "Fütüristik", "Countach", "S13", "911",
        };

        // the level that opened each before the wheel gave them
        static readonly int[] OldLevels = { 2, 3, 5, 6, 8, 10, 12, 15, 16, 18 };

        public static int Spent
        {
            get
            {
                BringOver();
                return SecureSave.GetInt(SpentKey);
            }
        }

        public static int Left => TurnsLeft(Progression.Level, Spent);

        public static int TurnsLeft(int level, int spent) => System.Math.Max(0, level - 1 - System.Math.Max(0, spent));

        public static bool Owned(string car)
        {
            if (System.Array.IndexOf(Cars, car) < 0) return true;
            BringOver();
            return SecureSave.GetInt(WonKey + CarModelLibrary.Slug(car)) != 0;
        }

        /// <summary>How many of the wheel's cars a player of this level had, from when levels opened them.</summary>
        public static int HadAt(int level)
        {
            int had = 0;
            while (had < OldLevels.Length && OldLevels[had] <= level) had++;
            return had;
        }

        /// <summary>Once per save: the cars its level had opened stay the player's, a turn spent on each.</summary>
        public static void BringOver()
        {
            if (SecureSave.GetInt(BroughtKey) != 0) return;
            SecureSave.SetInt(BroughtKey, 1);
            int had = HadAt(Progression.Level), given = 0;
            for (int i = 0; i < had; i++)
            {
                string key = WonKey + CarModelLibrary.Slug(Cars[i]);
                if (SecureSave.GetInt(key) != 0) continue;
                SecureSave.SetInt(key, 1);
                given++;
            }
            SecureSave.SetInt(SpentKey, System.Math.Min(SecureSave.GetInt(SpentKey) + given, Progression.Level - 1));
            SecureSave.Save();
        }

        /// <summary>Test only: every car, no turns used up.</summary>
        public static void GiveAll()
        {
            SecureSave.SetInt(BroughtKey, 1);
            foreach (var car in Cars) SecureSave.SetInt(WonKey + CarModelLibrary.Slug(car), 1);
            SecureSave.Save();
        }

        /// <summary>The cars, by index, that can still come up for this player.</summary>
        public static List<int> Pool()
        {
            var pool = new List<int>();
            for (int i = 0; i < Cars.Length; i++) if (!Owned(Cars[i])) pool.Add(i);
            return pool;
        }

        /// <summary>One of <see cref="Pool"/>, all alike; -1 when every car is owned.</summary>
        public static int Draw()
        {
            var pool = Pool();
            return pool.Count == 0 ? -1 : pool[random.Next(pool.Count)];
        }

        /// <summary>Spends a turn on this car and keeps the car; false (nothing changed) without a turn or for a car already owned.</summary>
        public static bool Take(int slice)
        {
            if (slice < 0 || slice >= Cars.Length || Left <= 0 || Owned(Cars[slice])) return false;
            SecureSave.AddInt(SpentKey, 1);
            SecureSave.SetInt(WonKey + CarModelLibrary.Slug(Cars[slice]), 1);
            SecureSave.Save();
            return true;
        }

        /// <summary>With the level set back to 1: no turns used, nothing won.</summary>
        public static void Forget()
        {
            SecureSave.SetInt(BroughtKey, 1);
            SecureSave.SetInt(SpentKey, 0);
            foreach (var car in Cars) SecureSave.SetInt(WonKey + CarModelLibrary.Slug(car), 0);
            SecureSave.Save();
        }
    }
}
