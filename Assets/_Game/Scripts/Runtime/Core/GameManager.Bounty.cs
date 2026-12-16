using System;
using CarParty.Modes;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // the match leader wears a crown; whoever knocks them out of a round gets a point (LeaderCrown draws it)
    public partial class GameManager
    {
        const float BountyCreditSeconds = 6f;   // hit and out within this long counts

        /// <summary>Any machine: a point for knocking the leader out; (who, the leader).</summary>
        public static event Action<NetworkPlayer, NetworkPlayer> BountyScored;

        /// <summary>Any machine: the one player ahead on points (none at 0 or when level at the top).</summary>
        public NetworkPlayer MatchLeader
        {
            get
            {
                NetworkPlayer top = null;
                int best = 0;
                bool level = false;
                foreach (var p in Players)
                {
                    if (!p) continue;
                    if (p.Score > best)
                    {
                        best = p.Score;
                        top = p;
                        level = false;
                    }
                    else if (p.Score == best && best > 0) level = true;
                }
                return level ? null : top;
            }
        }

        /// <summary>Rounds where going out is final: the drone modes that score (not race, not the king of the hill's respawns).</summary>
        bool BountyOpen => IsSpawned && State == GameState.Playing && Mode && Mode.Chaos != ChaosKind.None && Mode.ChaosScores
            && !finalRound.Value && !Mode.PlaysInTeams;

        // Server
        NetworkPlayer bountyLeader;
        bool bountyLeaderIn, bountyPaid, bountyHooked;
        NetworkPlayer bountyHitBy;
        float bountyHitAt = float.NegativeInfinity;

        void HookBounty()
        {
            if (bountyHooked) return;
            bountyHooked = true;
            NetworkPlayer.CarsCollided += OnBountyCollision;
        }

        void OnBountyCollision(NetworkPlayer victim, NetworkPlayer by, float byInto, float victimInto)
        {
            if (!BountyOpen || !victim || victim != bountyLeader || !by || by == victim) return;
            bountyHitBy = by;
            bountyHitAt = Time.time;
        }

        void TickBounty()
        {
            HookBounty();
            if (!BountyOpen || bountyPaid) return;
            var leader = MatchLeader;
            if (leader != bountyLeader)
            {
                bountyLeader = leader;
                bountyLeaderIn = leader && leader.IsInWorld;
                bountyHitBy = null;
                return;
            }
            if (!leader) return;
            bool inNow = leader.IsInWorld;
            bool wentOut = bountyLeaderIn && !inNow;
            bountyLeaderIn = inNow;
            if (!wentOut) return;
            var by = bountyHitBy;
            bountyHitBy = null;
            if (!by || Time.time - bountyHitAt > BountyCreditSeconds || !Mode.PlayedRound(by)) return;
            bountyPaid = true;
            by.SetScore(by.Score + 1);
            BountyScoredRpc(by.NetworkObjectId, leader.NetworkObjectId);
        }

        void ClearBounty()
        {
            bountyLeader = null;
            bountyLeaderIn = bountyPaid = false;
            bountyHitBy = null;
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BountyScoredRpc(ulong by, ulong leader)
        {
            var hunter = FindPlayer(by);
            if (hunter) BountyScored?.Invoke(hunter, FindPlayer(leader));
        }
    }
}
