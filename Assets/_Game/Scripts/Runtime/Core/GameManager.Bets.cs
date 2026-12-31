using System;
using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // out of a round: stake your own XP on the car you watch; a right call pays stake x odds, a wrong one loses the stake.
    // Odds come from each car's record (past round and match wins, level) against the cars still in.
    public partial class GameManager
    {
        public static readonly int[] BetStakes = { 25, 50, 100, 250, 500 };
        public const int MinStake = 10;
        public const float MinOdds = 1.2f;
        public const float MaxOdds = 12f;
        // what the odds keep back, so backing every car is not a sure gain
        const float OddsMargin = 0.9f;
        const string StakeKey = "carparty.bet.stake";

        /// <summary>Any machine: (who backed, whom, XP staked, odds).</summary>
        public static event Action<NetworkPlayer, NetworkPlayer, int, float> BetPlaced;
        /// <summary>Any machine: (who called it right, the XP won on top of the stake).</summary>
        public static event Action<NetworkPlayer, int> BetWon;
        /// <summary>Any machine: (who called it wrong, the XP staked).</summary>
        public static event Action<NetworkPlayer, int> BetLost;

        /// <summary>Any machine: rounds that knock cars out for good, where watching is long enough to call a winner.</summary>
        public bool BetsOpen => IsSpawned && State == GameState.Playing && Mode && Mode.Chaos != ChaosKind.None && Mode.ChaosScores;

        /// <summary>This machine's call this round; null before one.</summary>
        public NetworkPlayer LocalBet { get; private set; }
        public int LocalBetStake { get; private set; }
        public float LocalBetOdds { get; private set; }
        int localBetRound = -1, lostBetRound = -1;
        // what this machine asked to stake: a host cannot raise it
        int askedStake;

        static int stakeChoice = -1;

        /// <summary>The stake picked from <see cref="BetStakes"/>, kept between games.</summary>
        public static int StakeChoice
        {
            get
            {
                if (stakeChoice < 0) stakeChoice = Mathf.Clamp(PlayerPrefs.GetInt(StakeKey, 1), 0, BetStakes.Length - 1);
                return stakeChoice;
            }
        }

        public static void NextStake()
        {
            stakeChoice = (StakeChoice + 1) % BetStakes.Length;
            PlayerPrefs.SetInt(StakeKey, stakeChoice);
            PlayerPrefs.Save();
        }

        /// <summary>What a bet would put down now: the picked stake, or all that can be lost without dropping a level.</summary>
        public static int LocalStake => Mathf.Min(BetStakes[StakeChoice], Progression.Spendable);

        public static bool CanAffordBet => LocalStake >= MinStake;

        public bool CanBet(NetworkPlayer target)
        {
            var local = NetworkPlayer.Local;
            return BetsOpen && local && !local.IsInWorld && LocalBet == null && target && target != local && target.IsInWorld
                   && CarsStillIn() >= 2 && CanAffordBet;
        }

        public void PlaceBet(NetworkPlayer target)
        {
            if (!CanBet(target)) return;
            askedStake = LocalStake;
            BetRpc(target.NetworkObjectId, askedStake);
        }

        int CarsStillIn()
        {
            int n = 0;
            foreach (var p in Players)
                if (p && p.IsInWorld && Mode.PlayedRound(p)) n++;
            return n;
        }

        /// <summary>How strong a record is: round and match win rates pulled toward a newcomer's, a little more with level.</summary>
        public static float Skill(BetRecord r)
        {
            float rounds = (r.RoundWins + 3f) / (r.Rounds + 15f);
            float matches = (r.MatchWins + 1f) / (r.Matches + 5f);
            float level = 1f + Mathf.Min(r.Level, Progression.MaxLevel) / 100f;
            return Mathf.Max(0.01f, (0.7f * rounds + 0.3f * matches) * level);
        }

        /// <summary>Any machine: what backing <paramref name="target"/> pays now, 0 if it cannot be backed. In a team round its team's.</summary>
        public float OddsFor(NetworkPlayer target)
        {
            if (!Mode || !target || !target.IsInWorld) return 0f;
            bool teams = Mode.PlaysInTeams;
            Color32 team = target.Color;
            float all = 0f, side = 0f;
            foreach (var p in Players)
            {
                if (!p || !p.IsInWorld || !Mode.PlayedRound(p)) continue;
                float s = Skill(p.Record);
                all += s;
                if (p == target || (teams && p.TeamColorIs(team))) side += s;
            }
            if (side <= 0f || all <= 0f) return 0f;
            float odds = OddsMargin * all / side;
            return Mathf.Clamp(Mathf.Round(odds * 10f) / 10f, MinOdds, MaxOdds);
        }

        public static int Winnings(int stake, float odds) => Mathf.RoundToInt(stake * (odds - 1f));

        // Server: who backed whom this round, with what and at what odds
        readonly Dictionary<ulong, (ulong target, int stake, float odds)> bets = new();

        [Rpc(SendTo.Server)]
        void BetRpc(ulong targetId, int stake, RpcParams rpcParams = default)
        {
            var by = HumanOf(rpcParams.Receive.SenderClientId);
            var target = FindPlayer(targetId);
            if (!BetsOpen || !by || by.IsInWorld || bets.ContainsKey(by.NetworkObjectId)) return;
            if (!target || target == by || !target.IsInWorld || !Mode.PlayedRound(target)) return;
            if (CarsStillIn() < 2) return;
            stake = Mathf.Clamp(stake, MinStake, BetStakes[BetStakes.Length - 1]);
            float odds = OddsFor(target);
            if (odds <= 0f) return;
            bets[by.NetworkObjectId] = (targetId, stake, odds);
            BetPlacedRpc(by.NetworkObjectId, targetId, stake, odds);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BetPlacedRpc(ulong by, ulong target, int stake, float odds)
        {
            var who = FindPlayer(by);
            var whom = FindPlayer(target);
            if (who && who == NetworkPlayer.Local)
            {
                LocalBet = whom;
                LocalBetStake = Mathf.Min(stake, askedStake);
                LocalBetOdds = Mathf.Clamp(odds, MinOdds, MaxOdds);
                localBetRound = roundNumber.Value;
            }
            if (who && whom) BetPlaced?.Invoke(who, whom, stake, odds);
        }

        // after the round's winners are in; a round nobody won gives every stake back (nothing was taken yet)
        void PayBets(List<NetworkPlayer> winners)
        {
            bool anyWinner = false;
            foreach (var w in winners) if (w) anyWinner = true;
            if (anyWinner)
                foreach (var (by, bet) in bets)
                {
                    bool right = false;
                    foreach (var w in winners)
                        if (w && w.NetworkObjectId == bet.target) right = true;
                    if (right) BetWonRpc(by, Winnings(bet.stake, bet.odds));
                    else BetLostRpc(by, bet.stake);
                }
            bets.Clear();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BetWonRpc(ulong by, int xp)
        {
            var who = FindPlayer(by);
            if (!who) return;
            // the host says how much; this machine pays itself no more than its own bet can win
            if (who == NetworkPlayer.Local && !who.IsBot)
                xp = Progression.Add("progress.reason.bet", LocalBet ? Mathf.Min(xp, Winnings(LocalBetStake, LocalBetOdds)) : 0);
            BetWon?.Invoke(who, xp);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BetLostRpc(ulong by, int stake)
        {
            var who = FindPlayer(by);
            if (!who) return;
            if (who == NetworkPlayer.Local && !who.IsBot)
            {
                // no more than this machine put down, and once a round, whatever the host says
                if (localBetRound != roundNumber.Value || lostBetRound == localBetRound) return;
                lostBetRound = localBetRound;
                stake = Progression.Spend("progress.reason.betlost", Mathf.Min(stake, LocalBetStake));
            }
            BetLost?.Invoke(who, stake);
        }

        // any machine: a new round forgets the last call
        void ForgetLocalBet()
        {
            if (LocalBet != null && localBetRound != roundNumber.Value) LocalBet = null;
            if (State == GameState.Lobby) LocalBet = null;
        }

        float nextRecordShare;

        // any machine: keeps this player's record (for the odds) current, a few times a minute at most
        void ShareLocalRecord()
        {
            if (Time.unscaledTime < nextRecordShare) return;
            nextRecordShare = Time.unscaledTime + 2f;
            var local = NetworkPlayer.Local;
            if (local) local.ShareRecord();
        }
    }
}
