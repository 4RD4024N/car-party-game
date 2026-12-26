using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Hırsız Polis' rules as plain numbers (docs/CopsAndRobbers.md): the sides, the arrest gauge, when the getaway opens and who wins. No scene, no network: tested as they are.</summary>
    public static class CopsRules
    {
        /// <summary>Seconds one cop needs to arrest a robber who stays put.</summary>
        public const float BustSeconds = 3.5f;
        /// <summary>Each further cop round the robber adds this much of the first one's pace, up to twice it.</summary>
        public const float BustPerExtraCop = 0.5f, BustMostPace = 2f;
        /// <summary>Seconds a full gauge takes to run out once the robber is moving or alone again.</summary>
        public const float BustDrainSeconds = 2.5f;
        /// <summary>Under this speed (m/s, 18 km/h) a robber counts as stopped.</summary>
        public const float BustSpeed = 5f;
        /// <summary>A cop this near (m, middle to middle: under a car's length between them) holds the robber.</summary>
        public const float BustReach = 8f;
        /// <summary>A round's length: time to stop at every bag of the round with cops behind.</summary>
        public const float RoundSeconds = 300f;
        /// <summary>Seconds a robber has to stand by a bag to load it: longer than two cops need to arrest it, shorter than one does.</summary>
        public const float LoadSeconds = 2.5f;
        /// <summary>Seconds a full load takes to be lost once the robber is off the ring or pushed along.</summary>
        public const float LoadDrainSeconds = 1.5f;
        /// <summary>The ring round a bag (m, to the car's middle), and the speed (m/s, 9 km/h) under which a car in it counts as standing.</summary>
        public const float LoadReach = 4f, LoadSpeed = 2.5f;
        /// <summary>Bags put out for one robber, and for each further one: what a side has the time to stop for.</summary>
        public const int BagsForOne = 12, BagsPerExtraRobber = 6;
        /// <summary>Bags a soaked or reset robber loses at the most (an arrested one loses all).</summary>
        public const int BagsSpilled = 3;

        /// <summary>Everyone's part in the round, kept in the robber's replicated value.</summary>
        public enum Fate { Free, Busted, Away }

        /// <summary>One robber for every three players, at least one: 2 → 1-1, 3 → 2-1, 4 → 3-1, 5 → 4-1, 6 → 4-2, 7 → 5-2, 8 → 6-2, 9 → 6-3.
        /// Two cops or more to a robber, as it takes more than one car to box another in.</summary>
        public static int Cops(int players) => players < 2 ? 0 : players - Mathf.Max(1, players / 3);

        /// <summary>The fewest cops a host may set: still more of them than robbers (two players: one each).</summary>
        public static int FewestCops(int players) => players < 2 ? 0 : players == 2 ? 1 : players / 2 + 1;

        /// <summary>The cops for a host's setting (0: automatic).</summary>
        public static int Cops(int setting, int players) =>
            players < 2 ? 0 : setting == 0 ? Cops(players) : Mathf.Clamp(setting, FewestCops(players), players - 1);

        /// <summary>The arrest gauge (0..1) after <paramref name="delta"/> seconds: up while the robber is stopped with cops round it, down otherwise.</summary>
        public static float Bust(float gauge, float speed, int copsRound, float delta)
        {
            if (copsRound <= 0 || speed >= BustSpeed) return Mathf.Max(0f, gauge - delta / BustDrainSeconds);
            float pace = Mathf.Min(BustMostPace, 1f + BustPerExtraCop * (copsRound - 1));
            return Mathf.Min(1f, gauge + pace * delta / BustSeconds);
        }

        /// <summary>A bag's loading (0..1) after <paramref name="delta"/> seconds: up while the robber stands in its ring, down otherwise.</summary>
        public static float Load(float load, bool inRing, float speed, float delta) =>
            inRing && speed < LoadSpeed ? Mathf.Min(1f, load + delta / LoadSeconds) : Mathf.Max(0f, load - delta / LoadDrainSeconds);

        /// <summary>Bags on the streets at the start: 1 robber 12, 2 → 18, 3 → 24, as far as the map has places.</summary>
        public static int BagsOut(int robbers, int places) => Mathf.Min(places, BagsForOne + BagsPerExtraRobber * (Mathf.Max(1, robbers) - 1));

        /// <summary>Which of a map's places get a bag: others each round, but always spread over the whole of it.</summary>
        public static List<int> SpreadBags(IReadOnlyList<Vector3> places, int count, System.Random random)
        {
            const int tries = 4;
            var left = new List<int>();
            for (int i = 0; i < places.Count; i++) left.Add(i);
            var picked = new List<int>();
            while (picked.Count < count && left.Count > 0)
            {
                int best = -1;
                float room = -1f;
                for (int t = 0; t < tries; t++)
                {
                    int at = random.Next(left.Count);
                    float nearest = float.MaxValue;
                    foreach (int p in picked) nearest = Mathf.Min(nearest, (places[p] - places[left[at]]).sqrMagnitude);
                    if (nearest <= room) continue;
                    room = nearest;
                    best = at;
                }
                picked.Add(left[best]);
                left.RemoveAt(best);
            }
            return picked;
        }

        /// <summary>The getaway opens once the last bag is off the streets: every one is on a robber still in play.</summary>
        public static bool GetawayOpens(int bagsInTown, int robbersFree) => robbersFree > 0 && bagsInTown <= 0;

        /// <summary>Nobody is left to chase, or the time is up: whoever has not got away by then is caught.</summary>
        public static bool Over(int robbersFree, float timeLeft) => robbersFree <= 0 || timeLeft <= 0f;

        /// <summary>The cops win only when no robber got away; otherwise the round goes to the robbers who did.</summary>
        public static bool CopsWin(int cops, int gotAway) => cops > 0 && gotAway <= 0;

        // a robber's replicated value: the bags on board, and its fate in the hundreds
        const int FateUnit = 100;
        public static int Pack(int bags, Fate fate) => Mathf.Clamp(bags, 0, FateUnit - 1) + FateUnit * (int)fate;
        public static int BagsOf(int value) => value % FateUnit;
        public static Fate FateOf(int value) => (Fate)(value / FateUnit);
    }
}
