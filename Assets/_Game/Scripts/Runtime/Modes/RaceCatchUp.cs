using System.Collections.Generic;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>A leader far out in front runs into thicker air, so the others can come back to it: less top speed only, and none of it in a fight for the lead.</summary>
    public static class RaceCatchUp
    {
        /// <summary>Metres the leader is ahead of the second car where the hold begins and where it is full.</summary>
        public const float LeadStart = 40f, LeadFull = 100f;
        /// <summary>Share of the top speed taken at full hold.</summary>
        public const float Most = 0.17f;

        /// <summary>0..1 hold for a leader that far ahead of the second car, eased in.</summary>
        public static float Hold(float leadMetres) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LeadStart, LeadFull, leadMetres));

        /// <summary>The top speed a hold leaves, as a share of the car's own.</summary>
        public static float TopSpeedShare(float hold) => 1f - Most * Mathf.Clamp01(hold);

        /// <summary>The leader and its metres to the next car, from everybody's gap to the lead; null while alone.</summary>
        public static NetworkPlayer Leader(Dictionary<NetworkPlayer, float> gaps, out float lead)
        {
            NetworkPlayer leader = null;
            float first = float.MaxValue, second = float.MaxValue;
            foreach (var (player, gap) in gaps)
                if (gap < first)
                {
                    second = first;
                    first = gap;
                    leader = player;
                }
                else if (gap < second) second = gap;
            lead = gaps.Count > 1 ? second - first : 0f;
            return gaps.Count > 1 ? leader : null;
        }
    }
}
