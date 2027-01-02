using System.Collections.Generic;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Hırsız Polis' rules as plain numbers (docs/CopsAndRobbers.md): the sides, the arrest gauge, the bags to deliver and who wins. No scene, no network: tested as they are.</summary>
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
        /// <summary>A round's length: well over what its bags take with nobody behind.</summary>
        public const float RoundSeconds = 480f;
        /// <summary>The ring round a bag (m, to the car's middle): driven through at any speed, the bag is taken.</summary>
        public const float BagReach = 4f;
        /// <summary>Bags put out for one robber, and for each further one: each is a trip of its own, there and back to the robbers' start (some 30 s in the city).</summary>
        public const int BagsForOne = 10, BagsPerExtraRobber = 3;

        /// <summary>Everyone's part in the round, kept in the robber's replicated value.</summary>
        public enum Fate { Free, Busted }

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

        /// <summary>Bags on the streets at the start: 1 robber 10, 2 → 13, 3 → 16, as far as the map has places.</summary>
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

        /// <summary>Every bag of the round has been brought to the robbers' start: the robbers have won.</summary>
        public static bool AllDelivered(int delivered, int bags) => bags > 0 && delivered >= bags;

        /// <summary>Nobody is left to chase, or the time is up.</summary>
        public static bool Over(int robbersFree, float timeLeft) => robbersFree <= 0 || timeLeft <= 0f;

        /// <summary>The cops win when the round ends with a bag not delivered.</summary>
        public static bool CopsWin(int cops, bool allDelivered) => cops > 0 && !allDelivered;

        // a robber's replicated value: the bags it has delivered, a hundred for one on board, its fate in the two hundreds
        const int CarryUnit = 100, FateUnit = 200;
        public static int Pack(int delivered, bool carrying, Fate fate) =>
            Mathf.Clamp(delivered, 0, CarryUnit - 1) + (carrying ? CarryUnit : 0) + FateUnit * (int)fate;
        public static int DeliveredOf(int value) => value % CarryUnit;
        public static bool CarryingOf(int value) => value % FateUnit >= CarryUnit;
        public static Fate FateOf(int value) => (Fate)(value / FateUnit);
    }
}
