using System;
using System.Collections.Generic;
using System.Linq;
using CarParty.Players;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CarParty.Core
{
    /// <summary>
    /// The vote between two rounds: up to three modes for everyone, and for the one furthest behind (the
    /// <see cref="Picker"/>) three twists to put on the next round instead of a vote. Replicated whole; its numbers are
    /// read through <see cref="ModeAt"/>, <see cref="VotesAt"/> and <see cref="TwistAt"/>.
    /// </summary>
    public struct RoundVote : INetworkSerializeByMemcpy, IEquatable<RoundVote>
    {
        public const int Choices = 3;

        public bool Active;
        /// <summary>The round this vote came after: a new number is a new vote.</summary>
        public int Round;
        public int ModeA, ModeB, ModeC;
        public byte VotesA, VotesB, VotesC;
        public RoundMutator TwistA, TwistB, TwistC;
        /// <summary>Who picks the twist (<see cref="GameManager.NoPlayer"/>: nobody this time).</summary>
        public ulong Picker;
        /// <summary>The twist picked, plus one (0: none yet).</summary>
        public byte Picked;

        public int ModeAt(int i) => i switch { 0 => ModeA, 1 => ModeB, 2 => ModeC, _ => -1 };
        public int VotesAt(int i) => i switch { 0 => VotesA, 1 => VotesB, 2 => VotesC, _ => 0 };
        public RoundMutator TwistAt(int i) => i switch { 0 => TwistA, 1 => TwistB, 2 => TwistC, _ => RoundMutator.None };
        /// <summary>There are modes to vote on (with fewer than two to choose from, there is no vote on them).</summary>
        public bool HasModes => ModeA >= 0;

        public bool Equals(RoundVote other) =>
            Active == other.Active && Round == other.Round && ModeA == other.ModeA && ModeB == other.ModeB && ModeC == other.ModeC
            && VotesA == other.VotesA && VotesB == other.VotesB && VotesC == other.VotesC
            && TwistA == other.TwistA && TwistB == other.TwistB && TwistC == other.TwistC
            && Picker == other.Picker && Picked == other.Picked;

        public override bool Equals(object obj) => obj is RoundVote other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Active, Round, ModeA, VotesA, VotesB, VotesC, Picker, Picked);
    }

    // The vote is the last part of the round's end, not a state of its own: everything that shows the finished round
    // (the arenas, the winner's shot, the standings) just goes on showing it a little longer.
    public partial class GameManager
    {
        /// <summary>Seconds the vote stays open (less once everyone has voted).</summary>
        public const float VoteSeconds = 5f;
        const float VoteCloseAfterAll = 0.8f;

        readonly NetworkVariable<RoundVote> vote = new();
        // Who picked this round's twist (empty: it came by chance).
        readonly NetworkVariable<FixedString64Bytes> twistBy = new();

        // Server: this vote's ballots by player, when each bot votes, and what the last vote decided for the next round.
        readonly Dictionary<ulong, int> ballots = new();
        readonly Dictionary<ulong, float> botVoteAt = new();
        int votedMode = -1;
        RoundMutator pendingTwist;
        string pendingTwistBy;

        /// <summary>The vote between rounds, as it stands.</summary>
        public RoundVote Vote => vote.Value;
        /// <summary>The vote is open now: 1-2-3 are its keys, not the emotes'.</summary>
        public bool VoteOpen => IsSpawned && State == GameState.RoundEnd && vote.Value.Active;
        /// <summary>Who picked this round's twist; empty when it came by chance or there is none.</summary>
        public string TwistBy => twistBy.Value.ToString();

        /// <summary>Any machine: this machine's player chooses card <paramref name="index"/> of the open vote.</summary>
        public void CastVote(int index)
        {
            if (VoteOpen && index >= 0 && index < RoundVote.Choices) CastVoteRpc((byte)index);
        }

        [Rpc(SendTo.Server)]
        void CastVoteRpc(byte index, RpcParams rpcParams = default)
        {
            var player = HumanOf(rpcParams.Receive.SenderClientId);
            if (player) ServerCastVote(player, index);
        }

        NetworkPlayer HumanOf(ulong clientId)
        {
            foreach (var p in Players)
                if (p && !p.IsBot && p.OwnerClientId == clientId) return p;
            return null;
        }

        void ServerCastVote(NetworkPlayer player, int index)
        {
            var open = vote.Value;
            if (!open.Active || index < 0 || index >= RoundVote.Choices) return;
            ulong id = player.NetworkObjectId;
            if (id == open.Picker)
            {
                if (open.TwistAt(index) == RoundMutator.None) return;
                open.Picked = (byte)(index + 1);
                vote.Value = open;
                return;
            }
            if (open.ModeAt(index) < 0) return;
            ballots[id] = index;
            open.VotesA = (byte)ballots.Values.Count(v => v == 0);
            open.VotesB = (byte)ballots.Values.Count(v => v == 1);
            open.VotesC = (byte)ballots.Values.Count(v => v == 2);
            vote.Value = open;
        }

        // Server, when the round's end is over and no match or final is due: opens the vote; false when there is nothing
        // to vote on.
        bool TryBeginVote()
        {
            var rule = Rules.Votes;
            if (finalists.Count > 0 || rule == MatchRules.RoundVoteRule.Off) return false;
            var open = new RoundVote { Active = true, Round = roundNumber.Value, ModeA = -1, ModeB = -1, ModeC = -1, Picker = NoPlayer };

            var offers = VoteOffers();
            if (offers.Count >= 2)
            {
                open.ModeA = offers[0];
                open.ModeB = offers[1];
                open.ModeC = offers.Count > 2 ? offers[2] : -1;
            }

            var picker = rule == MatchRules.RoundVoteRule.ModesAndRevenge ? RevengePicker() : null;
            bool twistsPlayable = Enumerable.Range(0, modes.Length).Any(i => IsModeEnabled(i) && modes[i].AllowsMutators);
            if (picker && twistsPlayable)
            {
                var twists = Enumerable.Range(1, MutatorCount).Select(i => (RoundMutator)i)
                    .Where(t => t != lastMutator).OrderBy(_ => UnityEngine.Random.value).Take(RoundVote.Choices).ToList();
                if (twists.Count == RoundVote.Choices)
                {
                    open.TwistA = twists[0];
                    open.TwistB = twists[1];
                    open.TwistC = twists[2];
                    open.Picker = picker.NetworkObjectId;
                }
            }
            if (!open.HasModes && open.Picker == NoPlayer) return false;

            ballots.Clear();
            botVoteAt.Clear();
            vote.Value = open;
            stateEndsAt.Value = ServerNow + VoteSeconds;
            return true;
        }

        // The modes on offer: the next ones the shuffled list would have played, so every mode still comes round.
        List<int> VoteOffers()
        {
            var enabled = Enumerable.Range(0, modes.Length).Where(IsModeEnabled).ToList();
            if (enabled.Count < 2) return new List<int>();
            RefillPlaylist(enabled);
            var offers = playlist.Where(i => i != currentMode.Value).Take(RoundVote.Choices).ToList();
            foreach (int i in enabled.OrderBy(_ => UnityEngine.Random.value))
                if (offers.Count < RoundVote.Choices && i != currentMode.Value && !offers.Contains(i)) offers.Add(i);
            return offers;
        }

        // Furthest behind on match points; level, a player before a bot.
        NetworkPlayer RevengePicker()
        {
            if (Players.Count(p => p) < 2) return null;
            return Players.Where(p => p).OrderBy(p => p.Score).ThenBy(p => p.IsBot ? 1 : 0)
                .ThenBy(_ => UnityEngine.Random.value).FirstOrDefault();
        }

        // Server, every frame of an open vote: the bots vote in their own time; once everyone has, it closes.
        void TickVote()
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p || !p.IsBot) continue;
                ulong id = p.NetworkObjectId;
                if (!botVoteAt.TryGetValue(id, out float at)) botVoteAt[id] = at = now + UnityEngine.Random.Range(0.7f, 3f);
                bool waiting = id == vote.Value.Picker ? vote.Value.Picked == 0 : vote.Value.HasModes && !ballots.ContainsKey(id);
                if (waiting && now >= at) ServerCastVote(p, RandomChoiceFor(id));
            }
            if (StateTimeRemaining > VoteCloseAfterAll && EveryoneVoted()) stateEndsAt.Value = ServerNow + VoteCloseAfterAll;
        }

        int RandomChoiceFor(ulong id)
        {
            var open = vote.Value;
            if (id == open.Picker) return UnityEngine.Random.Range(0, RoundVote.Choices);
            var cards = Enumerable.Range(0, RoundVote.Choices).Where(i => open.ModeAt(i) >= 0).ToList();
            return cards.Count > 0 ? cards[UnityEngine.Random.Range(0, cards.Count)] : 0;
        }

        bool EveryoneVoted()
        {
            var open = vote.Value;
            foreach (var p in Players)
            {
                if (!p) continue;
                ulong id = p.NetworkObjectId;
                if (id == open.Picker ? open.Picked == 0 : open.HasModes && !ballots.ContainsKey(id)) return false;
            }
            return true;
        }

        // Server: the vote is over. The most voted mode (level: by lot, nobody voting: any) plays next; the picker's
        // twist (none picked: one of the three) waits for the next round that can take one.
        void CloseVote()
        {
            var open = vote.Value;
            vote.Value = default;
            if (open.HasModes)
            {
                var cards = Enumerable.Range(0, RoundVote.Choices).Where(i => open.ModeAt(i) >= 0).ToList();
                int most = cards.Max(i => open.VotesAt(i));
                var top = cards.Where(i => open.VotesAt(i) == most).ToList();
                votedMode = open.ModeAt(top[UnityEngine.Random.Range(0, top.Count)]);
            }
            if (open.Picker != NoPlayer)
            {
                int card = open.Picked > 0 ? open.Picked - 1 : UnityEngine.Random.Range(0, RoundVote.Choices);
                pendingTwist = open.TwistAt(card);
                var picker = FindPlayer(open.Picker);
                pendingTwistBy = picker ? picker.DisplayName : string.Empty;
            }
        }

        // Server: the mode the vote chose, once (-1: none, the shuffled list goes on).
        int TakeVotedMode()
        {
            int pick = votedMode;
            votedMode = -1;
            if (pick < 0 || !IsModeEnabled(pick)) return -1;
            playlist.Remove(pick);
            return pick;
        }

        // Server: a new match or back to the room, nothing carried over.
        void ResetVote()
        {
            vote.Value = default;
            twistBy.Value = default;
            ballots.Clear();
            botVoteAt.Clear();
            votedMode = -1;
            pendingTwist = RoundMutator.None;
            pendingTwistBy = null;
        }
    }
}
