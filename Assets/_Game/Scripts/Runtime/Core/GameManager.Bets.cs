using System;
using System.Collections.Generic;
using CarParty.Modes;
using CarParty.Players;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    // out of a round: back the car you watch to win it; right is XP, more for an early call (cars still in when backed)
    public partial class GameManager
    {
        public const int BetXpPerCar = 10;

        /// <summary>Any machine: (who backed, whom).</summary>
        public static event Action<NetworkPlayer, NetworkPlayer> BetPlaced;
        /// <summary>Any machine: (who called it right, the XP it earns).</summary>
        public static event Action<NetworkPlayer, int> BetWon;

        /// <summary>Any machine: rounds that knock cars out for good, where watching is long enough to call a winner.</summary>
        public bool BetsOpen => IsSpawned && State == GameState.Playing && Mode && Mode.Chaos != ChaosKind.None && Mode.ChaosScores;

        /// <summary>This machine's call this round; null before one.</summary>
        public NetworkPlayer LocalBet { get; private set; }
        int localBetRound = -1;

        public bool CanBet(NetworkPlayer target)
        {
            var local = NetworkPlayer.Local;
            return BetsOpen && local && !local.IsInWorld && LocalBet == null && target && target != local && target.IsInWorld && CarsStillIn() >= 2;
        }

        public void PlaceBet(NetworkPlayer target)
        {
            if (!CanBet(target)) return;
            BetRpc(target.NetworkObjectId);
        }

        int CarsStillIn()
        {
            int n = 0;
            foreach (var p in Players)
                if (p && p.IsInWorld && Mode.PlayedRound(p)) n++;
            return n;
        }

        // Server: who backed whom this round, and how many were still in then
        readonly Dictionary<ulong, (ulong target, int carsIn)> bets = new();

        [Rpc(SendTo.Server)]
        void BetRpc(ulong targetId, RpcParams rpcParams = default)
        {
            var by = HumanOf(rpcParams.Receive.SenderClientId);
            var target = FindPlayer(targetId);
            if (!BetsOpen || !by || by.IsInWorld || bets.ContainsKey(by.NetworkObjectId)) return;
            if (!target || target == by || !target.IsInWorld || !Mode.PlayedRound(target)) return;
            int carsIn = CarsStillIn();
            if (carsIn < 2) return;
            bets[by.NetworkObjectId] = (targetId, carsIn);
            BetPlacedRpc(by.NetworkObjectId, targetId);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BetPlacedRpc(ulong by, ulong target)
        {
            var who = FindPlayer(by);
            var whom = FindPlayer(target);
            if (who && who == NetworkPlayer.Local)
            {
                LocalBet = whom;
                localBetRound = roundNumber.Value;
            }
            if (who && whom) BetPlaced?.Invoke(who, whom);
        }

        // after the round's winners are in
        void PayBets(List<NetworkPlayer> winners)
        {
            foreach (var (by, bet) in bets)
            {
                bool right = false;
                foreach (var w in winners)
                    if (w && w.NetworkObjectId == bet.target) right = true;
                if (right) BetWonRpc(by, bet.carsIn * BetXpPerCar);
            }
            bets.Clear();
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        void BetWonRpc(ulong by, int xp)
        {
            var who = FindPlayer(by);
            if (!who) return;
            if (who == NetworkPlayer.Local && !who.IsBot) Progression.Add("progress.reason.bet", xp);
            BetWon?.Invoke(who, xp);
        }

        // any machine: a new round forgets the last call
        void ForgetLocalBet()
        {
            if (LocalBet != null && localBetRound != roundNumber.Value) LocalBet = null;
            if (State == GameState.Lobby) LocalBet = null;
        }
    }
}
