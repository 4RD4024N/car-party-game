using CarParty.Core;
using CarParty.Players;
using UnityEngine;

namespace CarParty.Modes
{
    /// <summary>Every machine: a crown over the match leader's car through a round (from the replicated scores; the point for knocking them out is the host's, GameManager.Bounty)</summary>
    public class LeaderCrown : MonoBehaviour
    {
        NetworkPlayer wearer;
        GameObject crown;

        void Update()
        {
            var gm = GameManager.Instance;
            var leader = gm && gm.IsSpawned && gm.State is GameState.Countdown or GameState.Playing && !gm.IsFinalRound
                // the king car round has crowns of its own
                && gm.Mode && gm.Mode is not KingCarMode ? gm.MatchLeader : null;
            if (leader && !leader.IsInWorld) leader = null;
            if (leader != wearer || leader && !crown)
            {
                if (crown) Destroy(crown);
                crown = leader ? KingCarMode.Crown(leader) : null;
                wearer = leader;
            }
            if (crown) crown.transform.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
        }

        void OnDisable()
        {
            if (crown) Destroy(crown);
            crown = null;
            wearer = null;
        }
    }
}
