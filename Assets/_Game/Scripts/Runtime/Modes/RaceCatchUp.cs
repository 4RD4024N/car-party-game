using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>The room's catch-up help in the races, by top speed alone: a leader that gets away loses some, a car that falls behind the one before it gains some. A close fight is left as it is.</summary>
    public static class RaceCatchUp
    {
        /// <summary>Metres between two cars in a row where the help begins and where it is full.</summary>
        public const float Start = 20f, Full = 100f;
        /// <summary>Shares of the top speed at full help: taken from the leader, given to a car behind.</summary>
        public const float LeaderLoses = 0.17f, BehindGains = 0.1f;

        /// <summary>0..1 help for that many metres between two cars, eased in.</summary>
        public static float Help(float metres) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Start, Full, metres));

        /// <summary>The top speed as a share of the car's own, for help from -1 (a leader far ahead) to 1 (far behind the car before it).</summary>
        public static float TopSpeedShare(float help)
        {
            help = Mathf.Clamp(help, -1f, 1f);
            return 1f + help * (help < 0f ? LeaderLoses : BehindGains);
        }

        /// <summary>Everybody's help from their metres behind the lead: the leader's by the second car (negative), the others' by the car right before them.</summary>
        public static void Of(Dictionary<NetworkPlayer, float> behindLead, Dictionary<NetworkPlayer, float> into)
        {
            into.Clear();
            Row.Clear();
            foreach (var (player, metres) in behindLead) Row.Add((player, metres));
            Row.Sort(static (a, b) => a.metres.CompareTo(b.metres));
            for (int i = 0; i < Row.Count; i++)
                into[Row[i].player] = i > 0 ? Help(Row[i].metres - Row[i - 1].metres)
                    : Row.Count > 1 ? -Help(Row[1].metres - Row[0].metres) : 0f;
            Row.Clear();
        }

        static readonly List<(NetworkPlayer player, float metres)> Row = new();
    }
}
